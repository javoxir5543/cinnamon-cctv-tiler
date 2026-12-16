#!/usr/bin/env python3
"""CCTV Oyna Boshqaruvi — a small GTK3 front end for the greenTile extension.

Controls three things, all backed by the same files Cinnamon itself uses:

* On/off      ->  gsettings org.cinnamon enabled-extensions
* Layout      ->  the preset assigned to each monitor in the greenTile settings
* Never tile  ->  the greenTile "exclusions" list

Everything is written directly to greenTile's settings file, so the extension
picks the change up on its next retile without a Cinnamon restart.
"""

import gettext
import json
import locale
import os
import subprocess
import sys

import gi

gi.require_version("Gtk", "3.0")
from gi.repository import Gtk, Gdk, GLib, Pango, Gio  # noqa: E402

DOMAIN = "cinnamon-cctv-tiler"
# Without this the window is classed "main.py.Main.py" and the taskbar shows a
# second icon next to the launcher instead of matching its StartupWMClass.
GLib.set_prgname(DOMAIN)
Gdk.set_program_class(DOMAIN)
UUID = "greenTile@carsteneu"
SETTINGS = os.path.expanduser(
    "~/.config/cinnamon/spices/greenTile@carsteneu/greenTile@carsteneu.json"
)
# Captured before anything can point the module at a throwaway copy (tests do),
# so only writes to the real file wake Cinnamon up.
_REAL_SETTINGS = SETTINGS
CONFIG_DIR = os.path.expanduser("~/.config/cinnamon-cctv-tiler")
CONFIG = os.path.join(CONFIG_DIR, "config.json")

# Where the .mo catalogues may live, most specific first:
#   * next to the installed app      ~/.local/share/cinnamon-cctv-tiler/locale
#   * a source checkout              <repo>/locale
#   * the system-wide share dir      /usr/share/locale, /usr/local/share/locale
_LOCAL_DIR = os.path.dirname(os.path.abspath(__file__))
LOCALE_DIRS = [
    os.path.join(_LOCAL_DIR, "locale"),
    os.path.normpath(os.path.join(_LOCAL_DIR, os.pardir, "locale")),
    os.path.expanduser("~/.local/share/locale"),
    "/usr/local/share/locale",
    "/usr/share/locale",
]

# gettext falls back to the msgid when a catalogue is missing, so the strings
# authored below double as the English source text.
_ = gettext.gettext


def detect_language():
    """The user's preferred language code, e.g. 'ru' or 'uz'.

    Honours the standard search order — LANGUAGE, LC_ALL, LC_MESSAGES, LANG —
    so an explicit `LANG=ru_RU.UTF-8 app` wins, exactly like other GTK tools.
    A missing or C/POSIX locale yields '' meaning "no translation, use source".
    """
    for var in ("LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG"):
        raw = os.environ.get(var)
        if not raw:
            continue
        # LANGUAGE may be a colon-separated priority list: ru_RU:ru:en
        for candidate in raw.split(":"):
            code = candidate.split(".")[0].split("@")[0].strip()
            if code and code not in ("C", "POSIX", "c", "posix"):
                return code
    return ""


def install_translations():
    """Load the catalogue for the detected language, if one exists.

    Returns the language code that was applied ('' when the source text is
    used). Safe to call before any GTK import side effects.
    """
    lang = detect_language()
    if not lang:
        return ""
    try:
        # locale.setlocale can fail on a half-configured system; the .mo
        # lookup below does not depend on it, but binding the locale keeps
        # strftime/number formatting sane.
        locale.setlocale(locale.LC_ALL, "")
    except locale.Error:
        pass

    # gettext.translation() takes ONE localedir, so walk the candidates and
    # use the first that actually holds our catalogue. `ru_RU.UTF-8` names the
    # country too, but catalogues ship per language ("ru"), so try the full
    # code and then its language part.
    codes = [lang] + ([lang.split("_")[0]] if "_" in lang else [])
    for base in LOCALE_DIRS:
        for code in codes:
            path = os.path.join(base, code, "LC_MESSAGES", DOMAIN + ".mo")
            if not os.path.isfile(path):
                continue
            try:
                trans = gettext.translation(DOMAIN, localedir=base, languages=[code])
            except Exception:
                continue
            global _
            _ = trans.gettext
            return code
    return ""


LANG = install_translations()


# Application name shown in the title bar, the launcher and notifications.
APP_NAME = _("CCTV Window Manager")

# The three exclusion kinds greenTile understands (lib/model/exclude.js).
MATCH_KINDS = [
    ("class", _("Window class")),
    ("title", _("Title contains")),
    ("app", _("Application id")),
]


# --------------------------------------------------------------------------
# backend helpers
# --------------------------------------------------------------------------

def run(cmd):
    """Run a command, return (ok, stdout+stderr). Never raises."""
    try:
        p = subprocess.run(cmd, capture_output=True, text=True, timeout=15)
        return p.returncode == 0, (p.stdout or "") + (p.stderr or "")
    except Exception as exc:  # missing binary, timeout, ...
        return False, str(exc)


def parse_enabled(out):
    """Extension UUIDs from gsettings' GVariant list, e.g. ['a@b', 'c@d']."""
    raw = out.strip()
    if raw.startswith("@as "):
        raw = raw[4:].strip()
    raw = raw.strip("[]").strip()
    if not raw:
        return []
    items = []
    for s in raw.split(","):
        item = s.strip().strip("'\"").strip()
        if item and item != "@as":
            items.append(item)
    return items


def get_enabled():
    """Extensions Cinnamon currently has loaded, [] when the read fails."""
    ok, out = run(["gsettings", "get", "org.cinnamon", "enabled-extensions"])
    return parse_enabled(out) if ok else []


def set_extension(on):
    """Add/remove our UUID from the enabled list, leaving every other entry alone."""
    # A failed read must never be mistaken for "nothing is enabled": writing the
    # list back would switch every other extension of the user off.
    ok, out = run(["gsettings", "get", "org.cinnamon", "enabled-extensions"])
    if not ok:
        return False, out
    current = parse_enabled(out)
    others = [e for e in current if e != UUID]
    target = others + ([UUID] if on else [])
    literal = "[" + ", ".join("'%s'" % e for e in target) + "]"
    return run(["gsettings", "set", "org.cinnamon", "enabled-extensions", literal])


def load_settings():
    """greenTile's settings file, or None when it is missing/unreadable."""
    try:
        with open(SETTINGS, encoding="utf-8") as fh:
            return json.load(fh)
    except Exception:
        return None


def notify_cinnamon():
    """Make Cinnamon re-read greenTile's settings file, like its own dialog does.

    Cinnamon keeps an xlet's settings in memory: a process that rewrites the
    JSON file behind its back is ignored until Cinnamon restarts. Its settings
    dialog calls org.Cinnamon.updateSetting after writing, which reloads the
    file and emits changed::<key>; without it the switch/preset would only take
    effect after a logout.
    """
    try:
        bus = Gio.bus_get_sync(Gio.BusType.SESSION, None)
        bus.call_sync(
            "org.Cinnamon", "/org/Cinnamon", "org.Cinnamon", "updateSetting",
            GLib.Variant("(ssss)", (UUID, UUID, "", "null")),
            None, Gio.DBusCallFlags.NONE, 3000, None,
        )
    except Exception:
        pass


def save_settings(data):
    """Write the settings file atomically so Cinnamon never sees a half file."""
    os.makedirs(os.path.dirname(SETTINGS), exist_ok=True)
    tmp = SETTINGS + ".tmp"
    with open(tmp, "w", encoding="utf-8") as fh:
        json.dump(data, fh, indent=1, ensure_ascii=False)
    os.chmod(tmp, 0o664)
    os.replace(tmp, SETTINGS)
    if SETTINGS == _REAL_SETTINGS:
        notify_cinnamon()


def value_of(data, key, fallback):
    """A settings entry is {type, value}; tolerate hand-edited files."""
    if not isinstance(data, dict):
        return fallback
    entry = data.get(key)
    if isinstance(entry, dict):
        return entry.get("value", fallback)
    return fallback


def monitor_states():
    """[(key, is_primary)] for the connected monitors, [] when unknowable.

    greenTile identifies a monitor as vendor|product|serial, plus |connector
    when the serial is empty (typical laptop panels) — lib/model/monitor.js.
    Asking Muffin directly keeps our keys byte-identical to the extension's,
    so a layout written here is the layout greenTile reads back.
    """
    try:
        bus = Gio.bus_get_sync(Gio.BusType.SESSION, None)
        reply = bus.call_sync(
            "org.cinnamon.Muffin.DisplayConfig",
            "/org/cinnamon/Muffin/DisplayConfig",
            "org.cinnamon.Muffin.DisplayConfig",
            "GetCurrentState", None, None,
            Gio.DBusCallFlags.NONE, 3000, None,
        )
        out = []
        for logical in reply.unpack()[2]:
            primary = bool(logical[4])
            for connector, vendor, product, serial in logical[5]:
                key = "%s|%s|%s" % (vendor, product, serial)
                if serial.lstrip("0x") == "":
                    key += "|" + connector
                out.append((key, primary))
        return out
    except Exception:
        return []


def current_workspace():
    """1-based number of the active workspace as a string, "1" when unknowable."""
    try:
        bus = Gio.bus_get_sync(Gio.BusType.SESSION, None)
        reply = bus.call_sync(
            "org.Cinnamon", "/org/Cinnamon", "org.Cinnamon", "Eval",
            GLib.Variant("(s)", ("global.workspace_manager.get_active_workspace_index()",)),
            None, Gio.DBusCallFlags.NONE, 3000, None,
        )
        ok, out = reply.unpack()
        if ok:
            return str(int(out) + 1)
    except Exception:
        pass
    return "1"


def list_presets(data):
    """[(id, name)] for every preset greenTile has stored."""
    raw = value_of(data, "presets", "[]")
    if isinstance(raw, str):
        try:
            raw = json.loads(raw)
        except Exception:
            return []
    out = []
    for p in raw if isinstance(raw, list) else []:
        if isinstance(p, dict) and p.get("id"):
            out.append((p["id"], p.get("name") or p["id"]))
    return out


def active_preset(data):
    """The preset assigned to the primary monitor on the active workspace.

    Falls back to the first assignment found, so a file configured from
    greenTile's own panel still names its preset in the dropdown.
    """
    raw = value_of(data, "layouts", "{}")
    if isinstance(raw, str):
        try:
            raw = json.loads(raw)
        except Exception:
            return ""
    if not isinstance(raw, dict):
        return ""
    ws = current_workspace()
    for mkey, primary in monitor_states():
        if not primary:
            continue
        monitor = raw.get(mkey)
        entry = monitor.get(ws) if isinstance(monitor, dict) else None
        if isinstance(entry, dict) and entry.get("preset"):
            return entry["preset"]
    for workspaces in raw.values():
        if isinstance(workspaces, dict):
            for entry in workspaces.values():
                if isinstance(entry, dict) and entry.get("preset"):
                    return entry["preset"]
    return ""


def unassigned_workspace(data):
    """True when a connected monitor has no preset on the active workspace.

    ``_refresh`` uses this to write the dropdown's preset for the desktop the
    user is on, so opening the app on a workspace greenTile was never told
    about still makes new windows tile. No connected monitor (headless tests,
    old Cinnamon) falls back to "nothing assigned anywhere".
    """
    raw = value_of(data, "layouts", "{}")
    if isinstance(raw, str):
        try:
            raw = json.loads(raw)
        except Exception:
            return True
    if not isinstance(raw, dict):
        return True
    monitors = monitor_states()
    if not monitors:
        return not any(
            isinstance(workspaces, dict) and workspaces
            for workspaces in raw.values()
        )
    try:
        only_primary = Gio.Settings.new("org.cinnamon.muffin").get_boolean(
            "workspaces-only-on-primary")
    except Exception:
        only_primary = False
    ws = current_workspace()
    for key, primary in monitors:
        wskey = "*" if only_primary and not primary else ws
        monitor = raw.get(key)
        entry = monitor.get(wskey) if isinstance(monitor, dict) else None
        if not (isinstance(entry, dict) and entry.get("preset")):
            return True
    return False


def set_active_preset(data, preset_id):
    """Assign `preset_id` like a click in greenTile's own preset panel.

    Every existing entry switches to the preset; the connected monitors on the
    active workspace get an entry when they have none, with automatic tiling on
    and a stale dragged shape/split dropped so the preset itself is placed.
    Returns None for a corrupt layouts value: greenTile reads such a value as
    empty and refuses to write it, and replacing it would throw the user's
    layout away.
    """
    if not isinstance(data, dict):
        return None
    raw = value_of(data, "layouts", "{}")
    if isinstance(raw, str):
        if not raw.strip():
            raw = {}
        else:
            try:
                raw = json.loads(raw)
            except Exception:
                return None
    if not isinstance(raw, dict):
        return None

    for workspaces in list(raw.values()):
        if isinstance(workspaces, dict):
            for entry in workspaces.values():
                if isinstance(entry, dict):
                    entry["preset"] = preset_id

    try:
        only_primary = Gio.Settings.new("org.cinnamon.muffin").get_boolean(
            "workspaces-only-on-primary")
    except Exception:
        only_primary = False
    ws = current_workspace()
    targets = [
        (key, "*" if only_primary and not primary else ws)
        for key, primary in monitor_states()
    ]
    if not targets and not raw:
        return None
    for key, ws_key in targets:
        workspaces = raw.get(key)
        if not isinstance(workspaces, dict):
            workspaces = raw[key] = {}
        entry = workspaces.get(ws_key)
        if not isinstance(entry, dict):
            entry = workspaces[ws_key] = {}
        entry["preset"] = preset_id
        entry["auto"] = True
        entry.pop("shapes", None)
        entry.pop("splits", None)

    if "layouts" not in data or not isinstance(data["layouts"], dict):
        data["layouts"] = {"type": "generic", "value": ""}
    data["layouts"]["value"] = json.dumps(raw, separators=(",", ":"))
    return data


def get_exclusions(data):
    """Normalised [{match, text}] rows."""
    raw = value_of(data, "exclusions", [])
    if isinstance(raw, str):
        try:
            raw = json.loads(raw)
        except Exception:
            return []
    out = []
    for row in raw if isinstance(raw, list) else []:
        if not isinstance(row, dict):
            continue
        kind = row.get("match")
        text = (row.get("text") or "").strip()
        if kind in ("class", "title", "app") and text:
            out.append({"match": kind, "text": text})
    return out


def set_exclusions(data, rows):
    if not isinstance(data, dict):
        return data
    if "exclusions" not in data or not isinstance(data["exclusions"], dict):
        data["exclusions"] = {"type": "list", "value": []}
    data["exclusions"]["value"] = rows
    return data


def notify(title, body):
    """Best-effort desktop notification; silence is fine if it is unavailable."""
    run(["notify-send", "-i", "cinnamon-cctv-tiler", title, body])


# --------------------------------------------------------------------------
# app config (our own small file, separate from greenTile's)
# --------------------------------------------------------------------------

def load_config():
    try:
        with open(CONFIG, encoding="utf-8") as fh:
            return json.load(fh)
    except Exception:
        return {"preset": "cctv_auto", "last_enabled": True}


def save_config(cfg):
    os.makedirs(CONFIG_DIR, exist_ok=True)
    tmp = CONFIG + ".tmp"
    with open(tmp, "w", encoding="utf-8") as fh:
        json.dump(cfg, fh, indent=2, ensure_ascii=False)
    os.replace(tmp, CONFIG)


# --------------------------------------------------------------------------
# GUI
# --------------------------------------------------------------------------

CSS = """
.win-title  { font-size: 17px; font-weight: bold; }
.win-sub    { font-size: 11px; opacity: 0.65; }
.card       { background: alpha(currentColor, 0.05); border-radius: 9px; padding: 12px; }
.status-on  { color: #4caf50; font-weight: bold; }
.status-off { color: #e57373; font-weight: bold; }
.row-kind   { font-size: 10px; opacity: 0.6; }
"""


class CctvTiler(Gtk.Window):
    def __init__(self):
        super().__init__(title=APP_NAME)
        self.set_default_size(560, 640)
        self.set_border_width(0)
        self.set_icon_name("cinnamon-cctv-tiler")

        self.cfg = load_config()
        self.settings = load_settings()
        self._loading = False

        self._apply_css()
        self._build()
        self._refresh()

        self.connect("delete-event", self._on_close)

    # -- presentation ------------------------------------------------------

    def _apply_css(self):
        provider = Gtk.CssProvider()
        provider.load_from_data(CSS.encode())
        Gtk.StyleContext.add_provider_for_screen(
            Gdk.Screen.get_default(), provider, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION
        )

    def _build(self):
        header = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=2)
        header.set_margin_top(18)
        header.set_margin_bottom(12)
        header.set_margin_start(18)
        header.set_margin_end(18)
        title = Gtk.Label(label=APP_NAME, xalign=0)
        title.get_style_context().add_class("win-title")
        sub = Gtk.Label(label=_("CCTV-style window layout powered by greenTile"), xalign=0)
        sub.get_style_context().add_class("win-sub")
        header.pack_start(title, False, False, 0)
        header.pack_start(sub, False, False, 0)

        box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=16)
        box.set_margin_start(18)
        box.set_margin_end(18)
        box.set_margin_bottom(18)

        box.pack_start(self._power_card(), False, False, 0)
        box.pack_start(self._preset_card(), False, False, 0)
        box.pack_start(self._exclusion_card(), True, True, 0)
        box.pack_start(self._status_bar(), False, False, 0)

        scroller = Gtk.ScrolledWindow()
        scroller.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.AUTOMATIC)
        scroller.add(box)

        root = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
        root.pack_start(header, False, False, 0)
        root.pack_start(scroller, True, True, 0)
        self.add(root)

    def _power_card(self):
        frame = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=10)
        frame.get_style_context().add_class("card")

        row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=12)
        labels = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=2)
        name = Gtk.Label(label=_("Automatic tiling"), xalign=0)
        name.get_style_context().add_class("win-title")
        self.lbl_power = Gtk.Label(xalign=0)
        self.lbl_power.get_style_context().add_class("win-sub")
        labels.pack_start(name, False, False, 0)
        labels.pack_start(self.lbl_power, False, False, 0)

        self.switch = Gtk.Switch()
        self.switch.set_valign(Gtk.Align.CENTER)
        self.switch.connect("state-set", self._on_power)

        row.pack_start(labels, True, True, 0)
        row.pack_start(self.switch, False, False, 0)
        frame.pack_start(row, False, False, 0)
        return frame

    def _preset_card(self):
        frame = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=10)
        frame.get_style_context().add_class("card")

        name = Gtk.Label(label=_("Layout (preset)"), xalign=0)
        name.get_style_context().add_class("win-title")

        self.combo = Gtk.ComboBoxText()
        self.combo.connect("changed", self._on_preset)

        hint = Gtk.Label(
            label=_("The layout is chosen automatically for any window count from 2 to 9."),
            xalign=0, wrap=True,
        )
        hint.get_style_context().add_class("win-sub")

        frame.pack_start(name, False, False, 0)
        frame.pack_start(self.combo, False, False, 0)
        frame.pack_start(hint, False, False, 0)
        return frame

    def _exclusion_card(self):
        frame = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=10)
        frame.get_style_context().add_class("card")

        name = Gtk.Label(label=_("Never tile"), xalign=0)
        name.get_style_context().add_class("win-title")
        hint = Gtk.Label(
            label=_("These windows are never placed by greenTile."),
            xalign=0, wrap=True,
        )
        hint.get_style_context().add_class("win-sub")

        entry_row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=8)
        self.kind = Gtk.ComboBoxText()
        for kind, label in MATCH_KINDS:
            self.kind.append(kind, label)
        self.kind.set_active(0)
        self.kind.set_tooltip_text(_("Match method"))
        self.entry = Gtk.Entry()
        self.entry.set_placeholder_text(_("for example: firefox, nemo, xterm"))
        self.entry.connect("activate", self._on_add)
        self.entry.set_hexpand(True)
        add = Gtk.Button(label=_("Add"))
        add.connect("clicked", self._on_add)

        entry_row.pack_start(self.kind, False, False, 0)
        entry_row.pack_start(self.entry, True, True, 0)
        entry_row.pack_start(add, False, False, 0)

        self.listbox = Gtk.ListBox()
        self.listbox.set_selection_mode(Gtk.SelectionMode.NONE)
        self.listbox.get_style_context().add_class("card")

        list_scroll = Gtk.ScrolledWindow()
        list_scroll.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.AUTOMATIC)
        list_scroll.set_min_content_height(150)
        list_scroll.add(self.listbox)

        self.lbl_empty = Gtk.Label(label=_("The list is empty — every window is tiled."))
        self.lbl_empty.get_style_context().add_class("win-sub")

        frame.pack_start(name, False, False, 0)
        frame.pack_start(hint, False, False, 0)
        frame.pack_start(entry_row, False, False, 0)
        frame.pack_start(list_scroll, True, True, 0)
        frame.pack_start(self.lbl_empty, False, False, 0)
        return frame

    def _status_bar(self):
        self.lbl_status = Gtk.Label(label="", xalign=0, wrap=True)
        self.lbl_status.get_style_context().add_class("win-sub")
        return self.lbl_status

    # -- state -> widgets --------------------------------------------------

    def _refresh(self):
        """Re-read greenTile's file and sync every widget with it."""
        self._loading = True
        self.settings = load_settings()

        if self.settings is None:
            self.lbl_status.set_markup(
                _("<b>greenTile settings not found.</b>\nThe extension may not be installed.")
            )
            self.switch.set_sensitive(False)
            self.combo.set_sensitive(False)
            self._loading = False
            return

        self.switch.set_sensitive(True)
        enabled = UUID in get_enabled()
        self.switch.set_active(enabled)
        ctx = self.lbl_power.get_style_context()
        if enabled:
            self.lbl_power.set_text(_("On — windows are placed automatically"))
            ctx.remove_class("status-off")
            ctx.add_class("status-on")
        else:
            self.lbl_power.set_text(_("Off — place windows by hand"))
            ctx.remove_class("status-on")
            ctx.add_class("status-off")

        presets = list_presets(self.settings)
        ids = [p[0] for p in presets]
        self.combo.remove_all()
        for pid, pname in presets:
            self.combo.append(pid, pname)
        current = active_preset(self.settings)
        if current and current in ids:
            self.combo.set_active_id(current)
            self.cfg["preset"] = current
        elif presets:
            # Nothing assigned anywhere in greenTile yet: apply the saved (or the
            # first) preset, otherwise turning tiling on would never place a
            # window — the combo would name a layout greenTile has never seen.
            pid = self.cfg.get("preset")
            if pid not in ids:
                pid = ids[0]
            self.combo.set_active_id(pid)
            self.cfg["preset"] = pid
        if presets and unassigned_workspace(self.settings):
            pid = self.combo.get_active_id()
            data = set_active_preset(self.settings, pid)
            if data is None:
                self._say(_("Could not update greenTile's layouts."), error=True)
            else:
                self._save(data)
        self.combo.set_sensitive(bool(presets))

        self._rebuild_exclusions()
        self._loading = False

    def _fresh(self):
        """Reload greenTile's file before every write so we never overwrite newer changes.

        greenTile itself writes this file at runtime (seeding starter presets,
        normalising exclusions) and so does its own settings dialog. Between our
        last _refresh() and a write, any of them may have changed it — writing
        back our cached copy would silently discard their change.
        """
        self.settings = load_settings()
        return self.settings is not None

    def _save(self, data):
        """Persist greenTile's settings, reporting a failed write instead of a traceback."""
        try:
            save_settings(data)
            return True
        except Exception as exc:
            self._say(_("Could not write greenTile's settings file: %s") % exc, error=True)
            return False

    def _rebuild_exclusions(self):
        for child in self.listbox.get_children():
            self.listbox.remove(child)

        rows = get_exclusions(self.settings)
        for row in rows:
            self.listbox.add(self._exclusion_row(row))
        self.lbl_empty.set_visible(not rows)
        self.listbox.show_all()

    def _exclusion_row(self, row):
        item = Gtk.ListBoxRow()
        box = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=10)
        box.set_margin_top(6)
        box.set_margin_bottom(6)
        box.set_margin_start(10)
        box.set_margin_end(6)

        text = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=1)
        kind_label = dict(MATCH_KINDS).get(row["match"], row["match"])
        kind = Gtk.Label(label=kind_label, xalign=0)
        kind.get_style_context().add_class("row-kind")
        val = Gtk.Label(label=row["text"], xalign=0)
        # A long class/title (or a window edge case) must not stretch the row
        # and push the Remove button off the dialog.
        val.set_line_wrap(True)
        val.set_line_wrap_mode(Pango.WrapMode.CHAR)  # break anywhere; no spaces to break on
        val.set_max_width_chars(38)
        val.set_selectable(True)
        text.pack_start(val, False, False, 0)
        text.pack_start(kind, False, False, 0)

        remove = Gtk.Button.new_from_icon_name("window-close-symbolic", Gtk.IconSize.BUTTON)
        remove.set_relief(Gtk.ReliefStyle.NONE)
        remove.set_tooltip_text(_("Remove"))
        remove.connect("clicked", self._on_remove, row)

        box.pack_start(text, True, True, 0)
        box.pack_start(remove, False, False, 0)
        item.add(box)
        return item

    def _say(self, msg, error=False):
        """Show a status message, colouring it by outcome.

        The CSS classes carry the colour (`.status-off` is red, `.status-on`
        green) so the theme decides the exact shade, not this code.
        """
        ctx = self.lbl_status.get_style_context()
        ctx.remove_class("status-on")
        ctx.remove_class("status-off")
        ctx.add_class("status-off" if error else "status-on")
        self.lbl_status.set_markup("<b>%s</b>" % GLib.markup_escape_text(msg))

    # -- widget -> state ---------------------------------------------------

    def _on_power(self, _switch, state):
        if self._loading:
            return False
        ok, out = set_extension(state)
        if not ok:
            self._say(_("Error: %s") % out.strip(), error=True)
            # Returning True tells GTK "reject the new state and revert the
            # switch", so the widget keeps showing what is really configured.
            return True
        self.cfg["last_enabled"] = state
        save_config(self.cfg)
        GLib.timeout_add(700, self._refresh)
        self._say(_("Enabled") if state else _("Disabled"))
        notify(APP_NAME, _("Automatic tiling enabled") if state
                   else _("Automatic tiling disabled"))
        return False

    def _on_preset(self, combo):
        if self._loading:
            return
        pid = combo.get_active_id()
        if not pid:
            return
        if not self._fresh():
            self._say(_("Could not read greenTile's settings file."), error=True)
            return
        data = set_active_preset(self.settings, pid)
        if data is None:
            self._say(_("Could not update greenTile's layouts."), error=True)
            return
        if not self._save(data):
            return
        self.cfg["preset"] = pid
        save_config(self.cfg)
        label = dict(list_presets(self.settings)).get(pid, pid)
        self._say(_("Layout: %s") % label)
        notify(APP_NAME, _("Layout selected: %s") % label)

    def _on_add(self, _widget):
        text = self.entry.get_text().strip()
        if not text:
            self._say(_("Enter some text."), error=True)
            return
        kind = self.kind.get_active_id() or "class"
        if not self._fresh():
            self._say(_("Could not read greenTile's settings file."), error=True)
            return
        rows = get_exclusions(self.settings)
        if any(r["match"] == kind and r["text"].lower() == text.lower() for r in rows):
            self._say(_("That entry is already in the list."), error=True)
            return
        rows.append({"match": kind, "text": text})
        if not self._save(set_exclusions(self.settings, rows)):
            return
        self.entry.set_text("")
        self._refresh()
        self._say(_("Added: %s") % text)

    def _on_remove(self, _button, row):
        if not self._fresh():
            self._say(_("Could not read greenTile's settings file."), error=True)
            return
        # Compare the same way _on_add does: same kind, case-insensitive text.
        rows = [
            r for r in get_exclusions(self.settings)
            if not (r["match"] == row["match"]
                    and r["text"].lower() == row["text"].lower())
        ]
        if not self._save(set_exclusions(self.settings, rows)):
            return
        self._refresh()
        self._say(_("Removed: %s") % row["text"])

    def _on_close(self, *_args):
        save_config(self.cfg)
        Gtk.main_quit()
        return False


def main():
    win = CctvTiler()
    win.show_all()
    win.lbl_empty.set_visible(not win.listbox.get_children())
    Gtk.main()
    return 0


if __name__ == "__main__":
    sys.exit(main())
