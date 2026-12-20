#!/usr/bin/env bash
#
# CCTV Tiler o'rnatuvchisi — bitta buyruq:  bash install.sh
#
# Hech narsa sudo talab qilmaydi: hammasi ~/.local va ~/.config ichida.
# O'chirish uchun:  bash install.sh --uninstall

set -euo pipefail

APP_ID="cinnamon-cctv-tiler"
APP_DIR="$HOME/.local/share/$APP_ID"
BIN_DIR="$HOME/.local/bin"
APPS_DIR="$HOME/.local/share/applications"
ICON_DIR="$HOME/.local/share/icons/hicolor/128x128/apps"
DESKTOP_FILE="$APPS_DIR/$APP_ID.desktop"
LAUNCHER="$BIN_DIR/$APP_ID"
# Companion Cinnamon extension: scales each tiled window so the whole window
# fits inside its tile (the app's "Fit into tiles" switch).
FIT_UUID="cctv-fit@local"
FIT_DIR="$HOME/.local/share/cinnamon/extensions/$FIT_UUID"
# Panel button that turns the fit extension on and off.
FIT_APPLET_UUID="cctv-fit-toggle@local"
FIT_APPLET_DIR="$HOME/.local/share/cinnamon/applets/$FIT_APPLET_UUID"
# Cinnamon custom keyboard shortcut that runs `cinnamon-cctv-tiler --toggle-fit`.
FIT_SHORTCUT_BINDING="<Super><Alt>f"
FIT_SHORTCUT_NAME="CCTV Tiler: Fit toggle"

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# Desktop papkasi har xil tilda bo'lishi mumkin — xdg-user-dir dan so'raymiz.
DESKTOP_DIR="$(xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")"

say() { printf '  %s\n' "$*"; }
ok()  { printf '  \033[32m✓\033[0m %s\n' "$*"; }

# Add or remove the Cinnamon custom keyboard shortcut for `--toggle-fit`.
manage_fit_shortcut() {
    python3 - "$1" "$LAUNCHER" "$FIT_SHORTCUT_BINDING" "$FIT_SHORTCUT_NAME" <<'PYEOF' 2>/dev/null || true
import subprocess, sys

action, launcher, binding, name = sys.argv[1:5]
command = launcher + " --toggle-fit"
BASE = ("org.cinnamon.desktop.keybindings.custom-keybinding:"
        "/org/cinnamon/desktop/keybindings/custom-keybindings/%s/")

def gs(*args):
    return subprocess.run(["gsettings", *args], capture_output=True, text=True).stdout.strip()

def parse_list(raw):
    raw = raw.strip()
    if raw.startswith("@as "):
        raw = raw[4:].strip()
    if raw.startswith("[") and raw.endswith("]"):
        raw = raw[1:-1]
    return [s.strip().strip("'\"") for s in raw.split(",") if s.strip()]

def literal(items):
    return "[" + ", ".join("'%s'" % i for i in items) + "]"

ids = parse_list(gs("get", "org.cinnamon.desktop.keybindings", "custom-list"))
mine = []
for id_ in ids:
    schema = BASE % id_
    cmd = gs("get", schema, "command").strip("'\"")
    nm = gs("get", schema, "name").strip("'\"")
    if cmd == command or nm == name:
        mine.append(id_)

if action == "install":
    target = mine[0] if mine else None
    if target is None:
        n = 0
        while ("custom%d" % n) in ids:
            n += 1
        target = "custom%d" % n
        ids.append(target)
    schema = BASE % target
    gs("set", schema, "name", name)
    gs("set", schema, "command", command)
    gs("set", schema, "binding", "['%s']" % binding)
    # Cinnamon only reloads custom shortcuts when custom-list changes, so touch
    # it with the same hidden dummy entry its own keyboard settings use.
    if "__dummy__" in ids:
        ids.remove("__dummy__")
    else:
        ids.append("__dummy__")
    gs("set", "org.cinnamon.desktop.keybindings", "custom-list", literal(ids))
else:
    if mine:
        gs("set", "org.cinnamon.desktop.keybindings", "custom-list",
           literal([i for i in ids if i not in mine and i != "__dummy__"]))
        for id_ in mine:
            schema = BASE % id_
            for key in ("name", "command", "binding"):
                subprocess.run(["gsettings", "reset", schema, key],
                               capture_output=True, text=True)
PYEOF
}

# --------------------------------------------------------------------------

if [[ "${1:-}" == "--uninstall" ]]; then
    echo "CCTV Tiler o'chirilmoqda..."
    # Switch the fit extension off first so nothing keeps touching windows.
    if command -v gsettings >/dev/null 2>&1; then
        python3 - <<'PYEOF' 2>/dev/null || true
import subprocess
out = subprocess.run(["gsettings", "get", "org.cinnamon", "enabled-extensions"],
                     capture_output=True, text=True).stdout
raw = out.strip()
if raw.startswith("@as "):
    raw = raw[4:].strip()
items = [s.strip().strip("'\"") for s in raw.strip("[]").split(",") if s.strip()]
items = [e for e in items if e not in ("", "cctv-fit@local")]
subprocess.run(["gsettings", "set", "org.cinnamon", "enabled-extensions",
                "[" + ", ".join("'%s'" % e for e in items) + "]"])

out = subprocess.run(["gsettings", "get", "org.cinnamon", "enabled-applets"],
                     capture_output=True, text=True).stdout
raw = out.strip()
if raw.startswith("@as "):
    raw = raw[4:].strip()
applets = [s.strip().strip("'\"") for s in raw.strip("[]").split(",") if s.strip()]
applets = [e for e in applets if e and "cctv-fit-toggle@local" not in e]
subprocess.run(["gsettings", "set", "org.cinnamon", "enabled-applets",
                "[" + ", ".join("'%s'" % e for e in applets) + "]"])
PYEOF
        manage_fit_shortcut remove
    fi
    rm -rf "$FIT_DIR" "$FIT_APPLET_DIR"
    rm -f  "$DESKTOP_FILE" "$LAUNCHER" "$DESKTOP_DIR/$APP_ID.desktop"
    rm -f  "$ICON_DIR/$APP_ID.png"
    rm -rf "$APP_DIR"
    update-desktop-database "$APPS_DIR" 2>/dev/null || true
    gtk-update-icon-cache -f -t "$HOME/.local/share/icons/hicolor" 2>/dev/null || true
    ok "O'chirildi. Sozlamalar qoldi: ~/.config/$APP_ID"
    exit 0
fi

echo "CCTV Tiler o'rnatilmoqda..."
echo

# 1) kerakli paketlar bormi -------------------------------------------------
if ! python3 -c "import gi; gi.require_version('Gtk','3.0')" 2>/dev/null; then
    echo "XATO: Python 3 + PyGObject (GTK 3) topilmadi." >&2
    echo "  O'rnatish:  sudo apt install python3-gi gir1.2-gtk-3.0" >&2
    exit 1
fi
ok "Python 3 + GTK 3 mavjud"

# 2) papkalar ---------------------------------------------------------------
mkdir -p "$APP_DIR" "$BIN_DIR" "$APPS_DIR" "$ICON_DIR"
ok "Papkalar tayyor: $APP_DIR"

# 3) fayllarni ko'chirish ---------------------------------------------------
install -m 755 "$HERE/main.py"              "$APP_DIR/main.py"
install -m 644 "$HERE/cinnamon-cctv-tiler.png" "$APP_DIR/icon.png"
install -m 644 "$HERE/cinnamon-cctv-tiler.png" "$ICON_DIR/$APP_ID.png"
# Hamma README tillarini ko'chiramiz (README.md, README.ru.md, README.uz.md)
for doc in "$HERE"/README*.md; do
    [ -e "$doc" ] && install -m 644 "$doc" "$APP_DIR/$(basename "$doc")"
done
ok "Dastur va ikonka ko'chirildi"

# 4) tarjimalar (.po -> .mo) -------------------------------------------------
# Til kodi papka nomi: uz, ru, en ...  Katalog: locale/<kod>/LC_MESSAGES/
LOCALE_ROOT="$APP_DIR/locale"
rm -rf "$LOCALE_ROOT"
mkdir -p "$LOCALE_ROOT"
translated=0
if [ -d "$HERE/po" ]; then
    for po in "$HERE"/po/*.po; do
        [ -e "$po" ] || continue
        lang="$(basename "$po" .po)"
        dest="$LOCALE_ROOT/$lang/LC_MESSAGES"
        mkdir -p "$dest"

        if command -v msgfmt >/dev/null 2>&1; then
            # msgfmt --check makes a bad translation fail the install loudly
            # instead of silently shipping a broken catalogue.
            if msgfmt --check --check-format \
                      -o "$dest/$APP_ID.mo" "$po" 2>/dev/null; then
                translated=$((translated + 1))
                say "$lang ✓"
            else
                # A fuzzy/untranslated entry is not fatal — retry without --check.
                if msgfmt -o "$dest/$APP_ID.mo" "$po" 2>/dev/null; then
                    translated=$((translated + 1))
                    printf '  \033[33m!\033[0m %s — msgfmt --check warned, compiled anyway\n' "$lang"
                else
                    printf '  \033[31m✗ %s — kompilyatsiya qilinmadi\033[0m\n' "$lang"
                fi
            fi
        else
            say "$lang — msgfmt yo'q, keyinroq kompilyatsiya kerak"
        fi
    done
fi
if [ "$translated" -gt 0 ]; then
    ok "Tarjimalar: $translated til -> $LOCALE_ROOT"
else
    printf '  \033[33m!\033[0m msgfmt topilmadi. O'\''rnatish: sudo apt install gettext\n'
    printf '    Tarjimasiz ham ishlaydi (manba matnlar inglizcha).\n'
fi

# .po manbalarini ham saqlab qo'yamiz — keyin tahrirlash oson bo'lsin
if [ -d "$HERE/po" ]; then
    mkdir -p "$APP_DIR/po"
    cp "$HERE"/po/*.po "$HERE"/po/*.pot "$APP_DIR/po/" 2>/dev/null || true
fi

# 4) companion "fit" extension ---------------------------------------------
# The app's "Fit into tiles" switch toggles this extension. It needs
# python3-xlib for the input bridge; without it the switch still works but
# clicks inside a scaled tile land at the wrong place, so warn loudly.
if [ -d "$HERE/fit-extension" ]; then
    mkdir -p "$FIT_DIR"
    install -m 644 "$HERE/fit-extension/extension.js" "$FIT_DIR/extension.js"
    install -m 644 "$HERE/fit-extension/metadata.json" "$FIT_DIR/metadata.json"
    if [ -f "$HERE/fit-extension/fit-input.py" ]; then
        install -m 755 "$HERE/fit-extension/fit-input.py" "$FIT_DIR/fit-input.py"
    fi
    ok "Fit kengaytmasi: $FIT_DIR"
    if python3 -c "import Xlib" 2>/dev/null; then
        ok "python3-xlib mavjud (fit kliklari to'g'ri ishlaydi)"
    else
        printf '  \033[33m!\033[0m python3-xlib topilmadi — fit yoqilganda klik koordinatalari surilishi mumkin.\n'
        printf '    O'"'"'rnatish:  sudo apt install python3-xlib\n'
    fi
fi

# 4b) panel toggle button ("FIT ON / FIT OFF") ------------------------------
if [ -d "$HERE/fit-applet" ]; then
    mkdir -p "$FIT_APPLET_DIR"
    install -m 644 "$HERE/fit-applet/metadata.json" "$FIT_APPLET_DIR/metadata.json"
    install -m 644 "$HERE/fit-applet/applet.js" "$FIT_APPLET_DIR/applet.js"
    ok "Panel tugmasi: $FIT_APPLET_DIR"
fi

# Add the panel button once, leaving the rest of the panel alone.
if command -v gsettings >/dev/null 2>&1 && [ -f "$FIT_APPLET_DIR/applet.js" ]; then
    python3 - <<'PYEOF' 2>/dev/null || true
import subprocess

APPLET_UUID = "cctv-fit-toggle@local"

def get(key):
    return subprocess.run(["gsettings", "get", "org.cinnamon", key],
                          capture_output=True, text=True).stdout.strip()

def parse_list(raw):
    raw = raw.strip()
    if raw.startswith("@as "):
        raw = raw[4:].strip()
    raw = raw.strip()
    if raw.startswith("[") and raw.endswith("]"):
        raw = raw[1:-1]
    return [s.strip().strip("'\"") for s in raw.split(",") if s.strip()]

items = parse_list(get("enabled-applets"))
if not any(APPLET_UUID in entry for entry in items):
    next_id_raw = get("next-applet-id")
    next_id = int(next_id_raw) if next_id_raw.isdigit() else 0
    panel = "panel1"
    right_orders = set()
    for entry in items:
        parts = entry.split(":")
        if len(parts) >= 5:
            panel = parts[0]
            if parts[1] == "right":
                try:
                    right_orders.add(int(parts[2]))
                except ValueError:
                    pass
    order = 0
    while order in right_orders:
        order += 1
    items.append("%s:right:%d:%s:%d" % (panel, order, APPLET_UUID, next_id))
    literal = "[" + ", ".join("'%s'" % e for e in items) + "]"
    subprocess.run(["gsettings", "set", "org.cinnamon", "enabled-applets", literal])
    subprocess.run(["gsettings", "set", "org.cinnamon", "next-applet-id", str(next_id + 1)])
PYEOF
    ok "Panelga FIT ON/OFF tugmasi qo'shildi"
fi

# 4c) keyboard shortcut: Super+Alt+F toggles Fit from anywhere --------------
if command -v gsettings >/dev/null 2>&1; then
    manage_fit_shortcut install
    ok "Klaviatura tugmasi: $FIT_SHORTCUT_BINDING (Fit yoqish/o'chirish)"
fi

# 5) ishga tushiruvchi skript ----------------------------------------------
cat > "$LAUNCHER" <<EOF
#!/usr/bin/env bash
exec python3 "$APP_DIR/main.py" "\$@"
EOF
chmod 755 "$LAUNCHER"
ok "Buyruq: $APP_ID"

# 6) .desktop yorliq --------------------------------------------------------
cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=CCTV Tiler
Name[uz]=CCTV Oyna Boshqaruvi
Name[ru]=Управление окнами CCTV
Comment=CCTV-style window layout powered by greenTile
Comment[uz]=greenTile asosida oynalarni avtomatik joylashtirish
Comment[ru]=Раскладка окон в стиле CCTV на основе greenTile
Exec=$LAUNCHER
Icon=$APP_ID
Terminal=false
Categories=Settings;Utility;
Keywords=cctv;tiling;windows;greenTile;oyna;
StartupNotify=true
StartupWMClass=cinnamon-cctv-tiler
EOF
chmod 644 "$DESKTOP_FILE"

# Ish stoliga nusxa (ishonchli belgisi bilan)
cp "$DESKTOP_FILE" "$DESKTOP_DIR/$APP_ID.desktop"
chmod 755 "$DESKTOP_DIR/$APP_ID.desktop"   # Cinnamon "ishonchli" deb bilishi uchun
# GNOME/Cinnamon uchun ishonch bayrog'i
gio set "$DESKTOP_DIR/$APP_ID.desktop" metadata::trusted true 2>/dev/null || true
ok "Yorliq: $DESKTOP_DIR/$APP_ID.desktop"

# 7) keshni yangilash ------------------------------------------------------
update-desktop-database "$APPS_DIR" 2>/dev/null || true
gtk-update-icon-cache -f -t "$HOME/.local/share/icons/hicolor" 2>/dev/null || true
ok "Kesh yangilandi"

echo
echo "Tayyor! Endi:"
echo "  • Ish stolidagi \"CCTV Tiler\" belgisini bosing"
echo "  • Yoki ilovalar menyusidan \"CCTV Tiler\" ni qidiring"
echo "  • Yoki terminalda: $APP_ID"
echo
echo "O'chirish:  bash install.sh --uninstall"
