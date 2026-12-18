/*
 * cctv-fit@local — companion for Cinnamon CCTV Tiler.
 *
 * While enabled, every tiled window of the active workspace is laid out at
 * the monitor's usable area and its compositor actor is scaled down and
 * centred inside its tile. The whole window — title bar and content — stays
 * visible inside its tile without cropping or gaps. A small helper
 * (fit-input.py) shapes the window's input region to the tile and replays
 * clicks, drags and wheel events at the logical coordinates underneath.
 */

const Main = imports.ui.main;
const Mainloop = imports.mainloop;
const GLib = imports.gi.GLib;
const Gio = imports.gi.Gio;
const Meta = imports.gi.Meta;
const Cinnamon = imports.gi.Cinnamon;
const Panel = imports.ui.panel;

const GREEN_TILE_UUID = "greenTile@carsteneu";
const SETTINGS_PATH = GLib.get_home_dir()
    + "/.config/cinnamon/spices/" + GREEN_TILE_UUID + "/" + GREEN_TILE_UUID + ".json";
const TICK_MS = 400;
const TOLERANCE = 2;
const RUNTIME_DIR = GLib.get_user_runtime_dir() || GLib.get_tmp_dir();
const STATE_PATH = RUNTIME_DIR + "/cctv-fit-input.json";
const INPUT_HELPER = GLib.get_home_dir()
    + "/.local/share/cinnamon/extensions/cctv-fit@local/fit-input.py";

function parseValue(raw, fallback) {
    if (raw === undefined || raw === null) {
        return fallback;
    }
    if (typeof raw === "string") {
        try {
            return JSON.parse(raw);
        } catch (e) {
            return fallback;
        }
    }
    return raw;
}

function readGreenTileSettings() {
    try {
        const res = GLib.file_get_contents(SETTINGS_PATH);
        if (!res[0]) {
            return null;
        }
        return JSON.parse(imports.byteArray.toString(res[1]));
    } catch (e) {
        return null;
    }
}

function valueOf(data, key, fallback) {
    if (!data || typeof data !== "object") {
        return fallback;
    }
    const entry = data[key];
    if (entry && typeof entry === "object" && "value" in entry) {
        return entry.value;
    }
    return fallback;
}

function greenTileEnabled() {
    try {
        return Gio.Settings.new("org.cinnamon")
            .get_strv("enabled-extensions").indexOf(GREEN_TILE_UUID) !== -1;
    } catch (e) {
        return false;
    }
}

function autoTilingActive(settings) {
    const layouts = parseValue(valueOf(settings, "layouts", "{}"), {});
    const wsKey = String(global.workspace_manager.get_active_workspace().index() + 1);
    if (!layouts || typeof layouts !== "object") {
        return false;
    }
    for (const mkey of Object.keys(layouts)) {
        const perWs = layouts[mkey];
        if (!perWs || typeof perWs !== "object") {
            continue;
        }
        const entry = perWs[wsKey];
        if (entry && typeof entry === "object" && entry.auto === true) {
            return true;
        }
    }
    return false;
}

function loneWindowTiled(settings) {
    // Whether greenTile tiles a lone window at all: its singleWindowMode
    // places one in 'center' (the schema default) and 'fill' modes, and
    // leaves it untouched in 'leave' (or any unknown value).
    const entry = settings ? settings.singleWindowMode : null;
    if (!entry || typeof entry !== "object") {
        return false;
    }
    const mode = "value" in entry ? entry.value : entry.default;
    return mode === "center" || mode === "fill";
}

function exclusionRows(settings) {
    let rows = parseValue(valueOf(settings, "exclusions", "[]"), []);
    if (!Array.isArray(rows)) {
        return [];
    }
    const out = [];
    for (const row of rows) {
        if (!row || typeof row !== "object") {
            continue;
        }
        const kind = row.match;
        const text = typeof row.text === "string" ? row.text.trim() : "";
        if ((kind === "class" || kind === "title" || kind === "app") && text) {
            out.push({ match: kind, text: text });
        }
    }
    return out;
}

function appClasses(rows) {
    const result = Object.create(null);
    let appSystem = null;
    try {
        appSystem = Cinnamon.AppSystem.get_default();
    } catch (e) {
        return result;
    }
    for (const row of rows) {
        if (row.match !== "app" || result[row.text] !== undefined) {
            continue;
        }
        let startup = null;
        try {
            const app = appSystem.lookup_app(row.text);
            const info = app ? app.get_app_info() : null;
            startup = info ? info.get_startup_wm_class() : null;
        } catch (e) {
            startup = null;
        }
        result[row.text] = startup;
    }
    return result;
}

function matchesExclusion(w, rows, classes) {
    if (rows.length === 0) {
        return false;
    }
    const wmClass = w.get_wm_class();
    const wmInstance = w.get_wm_class_instance();
    const title = typeof w.get_title() === "string" ? w.get_title().toLowerCase() : "";
    const app = Cinnamon.WindowTracker.get_default().get_window_app(w);
    const appId = app ? String(app.get_id()).toLowerCase() : "";
    for (const row of rows) {
        const text = row.text.toLowerCase();
        if (row.match === "class") {
            if ((typeof wmClass === "string" && wmClass.toLowerCase() === text)
                || (typeof wmInstance === "string" && wmInstance.toLowerCase() === text)) {
                return true;
            }
        } else if (row.match === "title") {
            if (title && title.indexOf(text) !== -1) {
                return true;
            }
        } else if (row.match === "app") {
            if (appId && appId === text) {
                return true;
            }
            const startup = classes[row.text];
            if (typeof startup === "string" && startup) {
                const s = startup.toLowerCase();
                if ((typeof wmClass === "string" && wmClass.toLowerCase() === s)
                    || (typeof wmInstance === "string" && wmInstance.toLowerCase() === s)) {
                    return true;
                }
            }
        }
    }
    return false;
}

function windowTileable(w) {
    if (w == null || w.minimized) {
        return false;
    }
    try {
        const tracker = Cinnamon.WindowTracker.get_default();
        const base = w.get_wm_class() != null
            && w.get_window_type() === Meta.WindowType.NORMAL
            && w.get_transient_for() == null
            && tracker.get_window_app(w) != null;
        if (!base) {
            return false;
        }
        // A maximised or fullscreen window is still one of our tiles: keep it
        // in the tracked set so its tile survives while it fills the screen
        // (returns on restore). Only a normal window must be resizable.
        if (w.get_maximized() !== 0 || w.is_fullscreen()) {
            return true;
        }
        return w.allows_resize();
    } catch (e) {
        return false;
    }
}

function panelHeight(panel) {
    return panel.height || panel.actor.get_height();
}

function usableArea(monitor) {
    let top = monitor.y;
    let bottom = monitor.y + monitor.height;
    let left = monitor.x;
    let right = monitor.x + monitor.width;
    let panels = [];
    try {
        panels = Main.panelManager.getPanelsInMonitor(monitor.index);
    } catch (e) {
        panels = [];
    }
    for (const panel of panels) {
        if (panel.isHideable && panel.isHideable()) {
            continue;
        }
        switch (panel.panelPosition) {
            case Panel.PanelLoc.top:
                top += panelHeight(panel);
                break;
            case Panel.PanelLoc.bottom:
                bottom -= panelHeight(panel);
                break;
            case Panel.PanelLoc.left:
                left += panelHeight(panel);
                break;
            case Panel.PanelLoc.right:
                right -= panelHeight(panel);
                break;
        }
    }
    return [left, top, right > left ? right - left : 0, bottom > top ? bottom - top : 0];
}

function hasTransition(actor) {
    try {
        return !!(actor.get_transition("scale-x") || actor.get_transition("scale-y")
            || actor.get_transition("translation-x") || actor.get_transition("translation-y"));
    } catch (e) {
        return false;
    }
}

function rectDiffers(f, r, tol) {
    const t = tol || TOLERANCE;
    return Math.abs(f.x - r[0]) > t
        || Math.abs(f.y - r[1]) > t
        || Math.abs(f.width - r[2]) > t
        || Math.abs(f.height - r[3]) > t;
}

class CctvFitExtension {
    constructor() {
        this._timer = 0;
        this._state = new Map();
        this._proc = null;
        this._lastState = null;
    }

    enable() {
        this._lastState = null;
        this._writeState([]);
        this._startHelper();
        this._timer = Mainloop.timeout_add(TICK_MS, () => {
            this._tick();
            return true;
        });
        this._tick();
    }

    disable() {
        if (this._timer) {
            Mainloop.source_remove(this._timer);
            this._timer = 0;
        }
        this._releaseAll();
        this._writeState([]);
        this._stopHelper();
    }

    _startHelper() {
        if (this._proc) {
            return;
        }
        if (!GLib.file_test(INPUT_HELPER, GLib.FileTest.EXISTS)) {
            return;
        }
        try {
            this._proc = Gio.Subprocess.new(
                ["python3", INPUT_HELPER, STATE_PATH],
                Gio.SubprocessFlags.NONE);
        } catch (e) {
            this._proc = null;
        }
    }

    _stopHelper() {
        if (!this._proc) {
            return;
        }
        try {
            this._proc.send_signal(15);
        } catch (e) {
            // already exited
        }
        this._proc = null;
    }

    _writeState(entries) {
        const raw = JSON.stringify({ windows: entries });
        if (raw === this._lastState) {
            return;
        }
        this._lastState = raw;
        try {
            const tmp = STATE_PATH + ".tmp";
            GLib.file_set_contents(tmp, raw);
            GLib.rename(tmp, STATE_PATH);
        } catch (e) {
            // helper will keep the previous state; retry next tick
        }
    }

    _publishState() {
        const entries = [];
        for (const st of this._state.values()) {
            // A window that is maximised, fullscreen, minimised or being
            // restored is not scaled: it must NOT be in the input map, or the
            // helper would remap its clicks to the tile and the user could no
            // longer double-click its title bar to leave the fit.
            if (!st.win || !st.frame || st.pending || st.released || st.restore) {
                continue;
            }
            const w = st.win;
            try {
                if (w.minimized || w.get_maximized() !== 0 || w.is_fullscreen()) {
                    continue;
                }
            } catch (e) {
                continue;
            }
            try {
                const actor = w.get_compositor_private();
                if (!actor || (typeof actor.is_destroyed === "function" && actor.is_destroyed())) {
                    continue;
                }
                const xid = w.get_xwindow();
                if (!xid) {
                    continue;
                }
                const f = w.get_frame_rect();
                const sx = actor.scale_x || 1;
                const sy = actor.scale_y || 1;
                const tx = actor.translation_x || 0;
                const ty = actor.translation_y || 0;
                const ax = actor.x;
                const ay = actor.y;
                const lx = f.x - ax;
                const ly = f.y - ay;
                entries.push({
                    xid: xid,
                    ax: ax, ay: ay,
                    sx: sx, sy: sy,
                    tx: tx, ty: ty,
                    vx: ax + tx + lx * sx,
                    vy: ay + ty + ly * sy,
                    vw: f.width * sx,
                    vh: f.height * sy,
                });
            } catch (e) {
                // window went away mid-loop
            }
        }
        this._writeState(entries);
    }

    _tick() {
        try {
            this._tickInner();
        } catch (e) {
            if (typeof global.logError === "function") {
                global.logError("cctv-fit: " + e);
            }
        }
    }

    _tickInner() {
        const settings = readGreenTileSettings();
        if (!settings || !greenTileEnabled() || !autoTilingActive(settings)) {
            this._releaseAll();
            return;
        }
        const rows = exclusionRows(settings);
        const classes = appClasses(rows);
        const activeRows = global.workspace_manager.get_active_workspace().list_windows();
        const windows = [];
        for (const w of activeRows) {
            try {
                if (!windowTileable(w) || matchesExclusion(w, rows, classes)) {
                    continue;
                }
                windows.push(w);
            } catch (e) {
                // wrapper disappeared mid-tick
            }
        }
        if (windows.length === 0
            || (windows.length === 1 && !loneWindowTiled(settings))) {
            this._releaseAll();
            return;
        }
        const live = new Set(windows.map(w => w.get_stable_sequence()));
        for (const [seq, st] of Array.from(this._state.entries())) {
            if (!live.has(seq)) {
                this._release(seq, st);
            }
        }
        for (const w of windows) {
            this._manage(w);
        }
        this._publishState();
    }

    _monitorForRect(f) {
        for (const m of Main.layoutManager.monitors) {
            if (f.x >= m.x && f.y >= m.y
                && f.x < m.x + m.width && f.y < m.y + m.height) {
                return m;
            }
        }
        return Main.layoutManager.monitors[Main.layoutManager.primaryIndex] || null;
    }

    _manage(w) {
        const seq = w.get_stable_sequence();
        let st = this._state.get(seq);
        const actor = w.get_compositor_private();
        if (!actor || (typeof actor.is_destroyed === "function" && actor.is_destroyed())) {
            // Window closed or its actor is already gone: forget it without
            // touching the wrapper (a finalized window aborts Muffin).
            this._state.delete(seq);
            return;
        }
        if (w.minimized === true || w.get_maximized() !== 0 || w.is_fullscreen()) {
            if (st) {
                // Maximised or fullscreen: let the window grow to the whole
                // monitor so the user can see the edges the tile was hiding,
                // but KEEP its tile so returning restores the fit.
                st.released = true;
                this._releaseTransform(st);
            }
            return;
        }
        let f = w.get_frame_rect();
        const monitor = this._monitorForRect(f);
        if (!monitor) {
            return;
        }
        const area = usableArea(monitor);
        if (area[2] < 1 || area[3] < 1) {
            return;
        }
        if (!st) {
            // Wait one tick for the window to settle (greenTile retiles fresh
            // windows asynchronously) before treating its rect as a tile slot.
            st = {
                win: w,
                slot: [f.x, f.y, f.width, f.height],
                frame: null,
                pending: true,
            };
            this._state.set(seq, st);
            return;
        }
        st.win = w;
        if (st.released) {
            // Back from maximise/fullscreen. The window returns to the geometry
            // it had before maximising — which is fit's full-area frame, not its
            // tile. move_resize_frame is asynchronous and the window manager may
            // override it for a frame or two, so re-place on every tick until
            // the frame matches the tile, then fit normally.
            st.released = false;
            st.frame = null;
            st.restore = [st.slot[0], st.slot[1], st.slot[2], st.slot[3]];
            this._placeInSlot(w, st);
        }
        if (st.restore) {
            if (rectDiffers(f, st.restore, 4)) {
                // The frame has not settled on the tile yet: ask again.
                this._placeInSlot(w, st);
                return;
            }
            st.restore = null;
            this._fit(w, st, area, actor);
            return;
        }
        if (st.pending) {
            if (rectDiffers(f, st.slot)) {
                st.slot = [f.x, f.y, f.width, f.height];
                return;
            }
            if (hasTransition(actor)) {
                return;
            }
            st.pending = false;
            this._fit(w, st, area, actor);
            return;
        }
        if (hasTransition(actor)) {
            // greenTile is animating this window; wait for its ease to finish.
            return;
        }
        // greenTile retiled this window: its frame no longer matches the
        // full-area frame we assigned in _fit(), so the new rect is the slot.
        if (st.frame && rectDiffers(f, st.frame)) {
            st.slot = [f.x, f.y, f.width, f.height];
        }
        this._fit(w, st, area, actor);
    }

    _fit(w, st, area, actor) {
        const slot = st.slot;
        if (slot[2] < 1 || slot[3] < 1 || area[2] < 1 || area[3] < 1) {
            return;
        }
        // Logical window is the full usable work area; scale it down uniformly
        // until the whole window fits inside its tile, centred (contain).
        const s = Math.min(slot[2] / area[2], slot[3] / area[3]);
        if (!(s > 0) || !isFinite(s)) {
            return;
        }
        const lw = Math.max(1, Math.round(area[2]));
        const lh = Math.max(1, Math.round(area[3]));
        let f = w.get_frame_rect();
        const needMove = Math.abs(f.x - area[0]) > TOLERANCE
            || Math.abs(f.y - area[1]) > TOLERANCE
            || Math.abs(f.width - lw) > TOLERANCE
            || Math.abs(f.height - lh) > TOLERANCE;
        if (needMove) {
            w.move_resize_frame(false, area[0], area[1], lw, lh);
            w.move_frame(false, area[0], area[1]);
            f = w.get_frame_rect();
        }
        if (f.width < 1 || f.height < 1) {
            return;
        }
        st.frame = [f.x, f.y, f.width, f.height];
        if (hasTransition(actor)) {
            return;
        }
        const insetsX = f.x - actor.x;
        const insetsY = f.y - actor.y;
        const vw = f.width * s;
        const vh = f.height * s;
        const vx = slot[0] + (slot[2] - vw) / 2;
        const vy = slot[1] + (slot[3] - vh) / 2;
        const tx = vx - actor.x - insetsX * s;
        const ty = vy - actor.y - insetsY * s;
        if (Math.abs(actor.scale_x - s) > 0.0005 || Math.abs(actor.scale_y - s) > 0.0005
            || Math.abs(actor.translation_x - tx) > 0.5 || Math.abs(actor.translation_y - ty) > 0.5) {
            actor.scale_x = s;
            actor.scale_y = s;
            actor.translation_x = tx;
            actor.translation_y = ty;
            actor.queue_redraw();
        }
    }

    _releaseTransform(st) {
        // Reset the actor scale/translation (so the window shows at its real
        // size while maximised) but keep its tile in _state for later.
        const w = st.win;
        if (!w) {
            return;
        }
        try {
            const actor = w.get_compositor_private();
            if (!actor || (typeof actor.is_destroyed === "function" && actor.is_destroyed())) {
                return;
            }
            actor.scale_x = 1;
            actor.scale_y = 1;
            actor.translation_x = 0;
            actor.translation_y = 0;
            actor.queue_redraw();
        } catch (e) {
            // window closed
        }
    }

    _placeInSlot(w, st) {
        const slot = st.slot;
        if (!slot || slot[2] < 1 || slot[3] < 1) {
            return;
        }
        try {
            w.move_resize_frame(false, slot[0], slot[1], slot[2], slot[3]);
            w.move_frame(false, slot[0], slot[1]);
        } catch (e) {
            // window went away
        }
    }

    _release(seq, st) {
        this._state.delete(seq);
        const w = st.win;
        if (!w) {
            return;
        }
        try {
            const actor = w.get_compositor_private();
            if (!actor || (typeof actor.is_destroyed === "function" && actor.is_destroyed())) {
                return;
            }
            actor.scale_x = 1;
            actor.scale_y = 1;
            actor.translation_x = 0;
            actor.translation_y = 0;
            actor.queue_redraw();
            if (st.slot && st.frame && !w.minimized && !w.is_fullscreen()
                && w.get_maximized() === 0) {
                const f = w.get_frame_rect();
                if (!rectDiffers(f, st.frame)) {
                    w.move_resize_frame(false, st.slot[0], st.slot[1], st.slot[2], st.slot[3]);
                    w.move_frame(false, st.slot[0], st.slot[1]);
                }
            }
        } catch (e) {
            // window closed during release
        }
    }

    _releaseAll() {
        for (const [seq, st] of Array.from(this._state.entries())) {
            this._release(seq, st);
        }
        this._state.clear();
        this._publishState();
    }
}

let extension = null;

function init() {
    extension = new CctvFitExtension();
}

function enable() {
    extension.enable();
}

function disable() {
    extension.disable();
    extension = null;
}
