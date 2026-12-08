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
from gi.repository import Gtk, Gdk, GLib  # noqa: E402

DOMAIN = "cinnamon-cctv-tiler"
UUID = "greenTile@carsteneu"
SETTINGS = os.path.expanduser(
    "~/.config/cinnamon/spices/greenTile@carsteneu/greenTile@carsteneu.json"
)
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


def get_enabled():
    """Extensions Cinnamon currently has loaded."""
    ok, out = run(["gsettings", "get", "org.cinnamon", "enabled-extensions"])
    if not ok:
        return []
    try:
        # gsettings prints a GVariant list: ['a@b', 'c@d']
        return [s.strip().strip("'\"") for s in out.strip().strip("[]").split(",") if s.strip()]
    except Exception:
        return []


def set_extension(on):
    """Add/remove our UUID from the enabled list, leaving every other entry alone."""
    current = get_enabled()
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


def save_settings(data):
    """Write the settings file atomically so Cinnamon never sees a half file."""
    tmp = SETTINGS + ".tmp"
    with open(tmp, "w", encoding="utf-8") as fh:
        json.dump(data, fh, indent=1, ensure_ascii=False)
    os.chmod(tmp, 0o664)
    os.replace(tmp, SETTINGS)


def value_of(data, key, fallback):
    """A settings entry is {type, value}; tolerate hand-edited files."""
    entry = data.get(key)
    if isinstance(entry, dict):
        return entry.get("value", fallback)
    return fallback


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
    """The preset id assigned to the first monitor, '' when unset."""
    raw = value_of(data, "layouts", "{}")
    if isinstance(raw, str):
        try:
            raw = json.loads(raw)
        except Exception:
            return ""
    for _mon, workspaces in (raw or {}).items():
        if isinstance(workspaces, dict):
            for _ws, entry in workspaces.items():
                if isinstance(entry, dict) and entry.get("preset"):
                    return entry["preset"]
    return ""


def set_active_preset(data, preset_id):
    """Assign `preset_id` to every monitor/workspace that already has a layout."""
    raw = value_of(data, "layouts", "{}")
    if isinstance(raw, str):
        try:
            raw = json.loads(raw)
        except Exception:
            raw = {}
    if not isinstance(raw, dict) or not raw:
        # Nothing configured yet: seed the first monitor with our own key and the
        # usual fallback so the extension has something to read.
        raw = {"LGD|0x069a|0x00000000|eDP-1": {"1": {"auto": True, "preset": preset_id}}}
    for mon, workspaces in raw.items():
        if isinstance(workspaces, dict):
            for ws, entry in workspaces.items():
                if isinstance(entry, dict):
                    entry["preset"] = preset_id
    for key in data:
        if key == "layouts" and isinstance(data[key], dict):
            data[key]["value"] = json.dumps(raw, separators=(",", ":"))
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
    for key in data:
        if key == "exclusions":
            data[key]["value"] = rows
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
        self.combo.remove_all()
        for pid, pname in presets:
            self.combo.append(pid, pname)
        current = active_preset(self.settings)
        if current and current in [p[0] for p in presets]:
            self.combo.set_active_id(current)
            self.cfg["preset"] = current
        elif presets:
            self.combo.set_active(0)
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
        val.set_line_wrap_mode(2)  # Pango.WrapMode.CHAR — no spaces to break on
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
        self.cfg["preset"] = pid
        save_config(self.cfg)
        data = set_active_preset(self.settings, pid)
        save_settings(data)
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
        save_settings(set_exclusions(self.settings, rows))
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
        save_settings(set_exclusions(self.settings, rows))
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
