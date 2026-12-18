/*
 * cctv-fit-toggle@local — panel button for the CCTV Tiler's fit-to-tile mode.
 *
 * One click adds or removes cctv-fit@local from Cinnamon's enabled
 * extensions (exactly what the app's big Fit button does) and shows the
 * current state as FIT ON / FIT OFF. It follows changes made in the app.
 */

const Applet = imports.ui.applet;
const Gio = imports.gi.Gio;
const Main = imports.ui.main;

const FIT_UUID = "cctv-fit@local";

class CctvFitToggleApplet extends Applet.TextIconApplet {
    constructor(metadata, orientation, panelHeight, instanceId) {
        super(orientation, panelHeight, instanceId);
        this._settings = new Gio.Settings({ schema_id: "org.cinnamon" });
        this._signalId = this._settings.connect(
            "changed::enabled-extensions", () => this._sync());
        this.setAllowedLayout(Applet.AllowedLayout.BOTH);
        this._sync();
    }

    _enabled() {
        return this._settings.get_strv("enabled-extensions").indexOf(FIT_UUID) !== -1;
    }

    _sync() {
        const on = this._enabled();
        this.set_applet_label(on ? "FIT ON" : "FIT OFF");
        this.set_applet_icon_symbolic_name(
            on ? "zoom-fit-best-symbolic" : "view-fullscreen-symbolic");
        this.set_applet_tooltip(on
            ? "Fit into tiles: ON — click to turn off"
            : "Fit into tiles: OFF — click to turn on");
    }

    on_applet_clicked(event) {
        const current = this._settings.get_strv("enabled-extensions");
        const on = current.indexOf(FIT_UUID) === -1;
        const next = current.filter(uuid => uuid !== FIT_UUID);
        if (on) {
            next.push(FIT_UUID);
        }
        this._settings.set_strv("enabled-extensions", next);
        this._sync();
        Main.notify("CCTV Tiler", on
            ? "Fit into tiles: ON — every window shrinks to fit its tile"
            : "Fit into tiles: OFF — windows fill their tile at normal size");
    }

    on_applet_removed_from_panel() {
        if (this._signalId) {
            this._settings.disconnect(this._signalId);
            this._signalId = 0;
        }
    }
}

function main(metadata, orientation, panelHeight, instanceId) {
    return new CctvFitToggleApplet(metadata, orientation, panelHeight, instanceId);
}
