<div align="center">

<img src="screenshots/icon.png" alt="Cinnamon CCTV Tiler" width="128" height="128">

# Cinnamon CCTV Tiler

**A simple GUI for CCTV-style window tiling on Linux Mint / Cinnamon.**

**English** | [Русский](README.ru.md) | [O'zbekcha](README.uz.md)

Stop juggling windows by hand. Open your cameras, terminals or dashboards and
they snap into a clean master-and-slaves grid automatically.

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Python 3](https://img.shields.io/badge/python-3.8%2B-blue.svg)](https://www.python.org/)
[![GTK 3](https://img.shields.io/badge/GTK-3.24-blue.svg)](https://www.gtk.org/)
[![Platform](https://img.shields.io/badge/platform-Linux%20Mint%20Cinnamon-orange.svg)](#requirements)

</div>

---

## Screenshot

![Cinnamon CCTV Tiler main window](screenshots/main-window.png)

The single window holds three sections stacked vertically:

1. **Automatic tiling** — a labelled switch with a live status line beneath it
   ("On — windows are placed automatically", green when on, red when off).
2. **Layout (preset)** — a dropdown listing the available presets, with a hint
   line explaining that layouts are picked automatically for 2–9 windows.
3. **Never tile** — an entry row (a match-method dropdown, a text field and an
   **Add** button) above a list of existing rules. Each rule shows its text with
   the match method underneath, and a close button on the right to remove it.

At the bottom a status line reports the result of the last action, in green for
success and red for an error.

> **Want to replace this screenshot?** Capture the window and save it as
> `screenshots/main-window.png`:
>
> ```bash
> LANGUAGE=en LANG=en_US.UTF-8 cinnamon-cctv-tiler
> ```
>
> `LANGUAGE` wins over `LANG`, so set both to force the UI language.
>
> Using English for the default capture keeps the README readable to everyone.
> Additional captures can live alongside it as `main-window.ru.png` and
> `main-window.uz.png` and be linked from the translated READMEs.

---

## What it does

Cinnamon CCTV Tiler is a small control panel for the
[greenTile](https://github.com/carsteneu/greenTile) extension. It does three
things, all from one window:

| Section | Purpose |
| --- | --- |
| **Automatic tiling** (switch) | Turns the greenTile extension on or off |
| **Layout (preset)** | Picks the active tiling preset |
| **Never tile** | Manages the greenTile exclusion list — add and remove app rules |

Changes are written straight into greenTile's own settings file, so they take
effect on the next retile. **No Cinnamon restart needed.**

The interface follows your system language automatically
(English, Russian and Uzbek ship out of the box).

---

## Requirements

| Component | Version | Notes |
| --- | --- | --- |
| Linux Mint (or any Cinnamon desktop) | Cinnamon 5.6+ | X11 session |
| Python | 3.8+ | Preinstalled on Mint |
| PyGObject (GTK 3) | 3.24+ | Preinstalled on Mint |
| [greenTile](https://github.com/carsteneu/greenTile) | 2.4+ | **Must be installed first** |
| `gettext` | optional | Only to compile translations |

Verify Python and GTK are present:

```bash
python3 -c "import gi; gi.require_version('Gtk','3.0'); from gi.repository import Gtk; print('GTK OK')"
```

If that fails:

```bash
sudo apt install python3-gi gir1.2-gtk-3.0
```

### Installing greenTile first

greenTile is not in the Cinnamon Spices store. Install it from its official
repository:

```bash
git clone https://github.com/carsteneu/greenTile.git
cd greenTile && bash install.sh
```

Then restart Cinnamon: press <kbd>Alt</kbd>+<kbd>F2</kbd>, type `r`, press
<kbd>Enter</kbd>.

---

## Installation

```bash
bash install.sh
```

That is the whole thing. The script:

1. Checks that Python 3 and GTK 3 are available
2. Copies the app to `~/.local/share/cinnamon-cctv-tiler/`
3. Compiles the translations (`po/*.po` → `locale/*/LC_MESSAGES/*.mo`)
4. Creates the `cinnamon-cctv-tiler` command in `~/.local/bin/`
5. Adds a **CCTV Tiler** launcher to your applications menu and desktop

**No `sudo` required** — everything stays inside your home directory.

### Launching

- Click the **CCTV Tiler** icon on your desktop, or
- Search for **CCTV Tiler** in the applications menu, or
- Run `cinnamon-cctv-tiler` in a terminal

### Uninstalling

```bash
bash install.sh --uninstall
```

This removes the app, launcher and icon. Your own settings in
`~/.config/cinnamon-cctv-tiler/` are kept — delete that folder to remove them too.

---

## Usage

### Turning tiling on and off

Use the **Automatic tiling** switch. Turning it off removes greenTile from
Cinnamon's enabled extensions; every other extension you have enabled is left
untouched. Turning it back on restores it.

### Choosing a layout

Pick a preset from the **Layout (preset)** dropdown. Layouts are chosen
**automatically** based on how many windows are on screen — you never switch
them by hand. The bundled `cctv_auto` preset covers 2 through 9+ windows with a
master window plus a grid of slaves.

### Excluding applications

Some windows should never be tiled — a music player, a floating calculator, a
video call. Add them under **Never tile**. Three match methods are available:

| Method | Matches | Example |
| --- | --- | --- |
| **Window class** | The WM class or instance, **exactly** (case-insensitive) | `firefox`, `nemo` |
| **Title contains** | A substring anywhere in the window title | `Loading` |
| **Application id** | The app id or `StartupWMClass` | `firefox.desktop` |

> **Note:** *Window class* is an exact match, not a substring. Adding `nemo`
> matches the class `nemo` but **not** `nemo-desktop` — add that separately.

To find a window's class:

```bash
xprop WM_CLASS      # then click the window
# or
wmctrl -lx
```

### Languages

The interface follows the standard locale search order:

```
LANGUAGE  →  LC_ALL  →  LC_MESSAGES  →  LANG
```

A missing or unsupported language falls back to English and the app still runs.
To force a language for one run:

```bash
LANG=ru_RU.UTF-8 cinnamon-cctv-tiler
LANG=uz_UZ.UTF-8 cinnamon-cctv-tiler
```

Adding a new language:

```bash
cp po/cinnamon-cctv-tiler.pot po/de.po
# translate the msgstr entries in po/de.po
msgfmt --check -o locale/de/LC_MESSAGES/cinnamon-cctv-tiler.mo po/de.po
```

`install.sh` picks up every `po/*.po` automatically.

---

## Configuration files

| Path | Contents |
| --- | --- |
| `~/.config/cinnamon-cctv-tiler/config.json` | This app's UI state (last preset, on/off) |
| `~/.config/cinnamon/spices/greenTile@carsteneu/greenTile@carsteneu.json` | greenTile's own settings — the real tiling config |

Cinnamon CCTV Tiler only ever edits the `exclusions` and `layouts` keys of
greenTile's file. It writes them atomically and then asks Cinnamon to reload
the settings, exactly like greenTile's own settings dialog, so the running
extension picks the change up immediately — no Cinnamon restart needed.

---

## Packaging (optional)

### Debian / Ubuntu `.deb`

A `.deb` is the friendliest option for Mint users. The smallest working recipe:

```
cinnamon-cctv-tiler_1.0.0_all/
├── DEBIAN/
│   ├── control
│   └── postinst
└── usr/
    ├── bin/cinnamon-cctv-tiler
    ├── share/cinnamon-cctv-tiler/{main.py,icon.png,locale/}
    └── share/applications/cinnamon-cctv-tiler.desktop
```

`DEBIAN/control`:

```
Package: cinnamon-cctv-tiler
Version: 1.0.0
Architecture: all
Depends: python3, python3-gi, gir1.2-gtk-3.0
Maintainer: javoxir5543 <javoxir5543@users.noreply.github.com>
Description: GUI for CCTV-style window tiling on Cinnamon
 A small control panel for the greenTile extension.
```

Then:

```bash
dpkg-deb --build --root-owner-group cinnamon-cctv-tiler_1.0.0_all
sudo apt install ./cinnamon-cctv-tiler_1.0.0_all.deb
```

### AppImage

Bundle the app so it runs without installation:

```bash
# 1. lay out the AppDir
mkdir -p AppDir/usr/bin AppDir/usr/share/cinnamon-cctv-tiler
cp main.py cinnamon-cctv-tiler.png AppDir/usr/share/cinnamon-cctv-tiler/
cp -r locale AppDir/usr/share/cinnamon-cctv-tiler/
printf '#!/bin/sh\nexec python3 "$APPDIR/usr/share/cinnamon-cctv-tiler/main.py" "$@"\n' \
  > AppDir/AppRun && chmod +x AppDir/AppRun

# 2. download appimagetool and build
wget -q https://github.com/AppImage/AppImageKit/releases/download/continuous/appimagetool-x86_64.AppImage
chmod +x appimagetool-x86_64.AppImage
./appimagetool-x86_64.AppImage AppDir Cinnamon_CCTV_Tiler-1.0.0-x86_64.AppImage
```

> AppImage does **not** bundle PyGObject/GTK reliably — the user still needs
> `python3-gi`. For Mint users the `.deb` is usually the better choice.

Both outputs are already covered by `.gitignore`.

---

## Troubleshooting

**"greenTile settings not found"**
The extension is not installed. Check:

```bash
ls ~/.local/share/cinnamon/extensions/greenTile@carsteneu
```

**The on/off switch does nothing**

```bash
gsettings get org.cinnamon enabled-extensions
```

should list `greenTile@carsteneu` when the switch is on.

**Changes do not apply immediately**
greenTile reads its settings on the next retile. Open or close a window, or
re-trigger automatic tiling with <kbd>Super</kbd>+<kbd>Ctrl</kbd>+<kbd>a</kbd>.

**The desktop icon will not launch**
Cinnamon sometimes marks new `.desktop` files untrusted. Right-click the icon
and choose **Allow Launching**.

---

## Project layout

```
cinnamon-cctv-tiler/
├── main.py                    # GTK 3 application
├── install.sh                 # installer / uninstaller
├── cinnamon-cctv-tiler.png    # application icon (128×128)
├── po/                        # translation sources
│   ├── cinnamon-cctv-tiler.pot
│   ├── en.po
│   ├── ru.po
│   └── uz.po
├── locale/                    # compiled translations (.mo, generated)
├── screenshots/
├── tests/                     # test suite (plain unittest)
├── LICENSE
├── .gitignore
├── CONTRIBUTING.md            # how to contribute
├── README.md                  # English version (this file)
├── README.ru.md               # Russian version
└── README.uz.md               # Uzbek version
```

---

## Credits

Built on [greenTile](https://github.com/carsteneu/greenTile) by carsteneu, itself
a fork of [gTile](https://github.com/gTile/gTile) by shuairan.

## Contributing

Issues, pull requests and translations are welcome — see
[CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE) © 2026 javoxir5543
