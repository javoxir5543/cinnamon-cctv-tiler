# Contributing

Thanks for taking the time to improve Cinnamon CCTV Tiler. This is a small
project, so the process is kept light.

---

## Ways to help

| What | How |
| --- | --- |
| **Report a bug** | Open an issue with the details below |
| **Suggest a feature** | Open an issue describing the use case |
| **Translate** | Add a `po/<lang>.po` — see [Adding a language](#adding-a-language) |
| **Fix or improve code** | Open a pull request |
| **Improve the docs** | `README.md`, `README.ru.md` and `README.uz.md` all welcome fixes |

---

## Before you open an issue

Run these and paste the output — it saves a round trip:

```bash
# Your versions
cinnamon --version
python3 --version
python3 -c "import gi; gi.require_version('Gtk','3.0'); from gi.repository import Gtk; print(Gtk.get_major_version(), Gtk.get_minor_version())"

# Is greenTile installed and enabled?
ls ~/.local/share/cinnamon/extensions/greenTile@carsteneu
gsettings get org.cinnamon enabled-extensions
```

Also useful:

- The exact steps that reproduce the problem
- What you expected vs. what happened
- Any errors from the app, or from `~/.xsession-errors` :
  `grep -i greentile ~/.xsession-errors | tail -20`

---

## Setting up a development copy

The app runs straight from the source tree — no build step.

```bash
git clone https://github.com/<your-fork>/cinnamon-cctv-tiler.git
cd cinnamon-cctv-tiler
bash install.sh          # installs into ~/.local/share/cinnamon-cctv-tiler
```

Edit `main.py` in the checkout, then re-run `bash install.sh` to copy your
changes into place.

To develop against a throwaway settings file instead of your real greenTile
configuration, point the app at a copy:

```bash
cp ~/.config/cinnamon/spices/greenTile@carsteneu/greenTile@carsteneu.json /tmp/gt.json
python3 -c "
import main
main.SETTINGS = '/tmp/gt.json'
import gi; gi.require_version('Gtk','3.0')
w = main.CctvTiler(); w.show_all()
from gi.repository import Gtk; Gtk.main()
"
```

---

## Running the tests

```bash
python3 tests/test_fixes.py
```

The suite is plain `unittest`, with no extra dependencies. It works on a
temporary copy of the settings file and never touches your real configuration.

Please run it in all three languages before opening a pull request:

```bash
for L in en_US.UTF-8 ru_RU.UTF-8 uz_UZ.UTF-8; do
  echo "--- $L ---"; LANG=$L python3 tests/test_fixes.py
done
```

If you fix a bug, add a test that fails without your fix.

---

## Code guidelines

- **Keep it small.** This project deliberately stays close to the standard
  library and GTK. Prefer a few clear lines over a new dependency or an
  abstraction with one caller.
- **Match the surrounding style** — 4-space indent, `_`-prefixed private
  helpers, docstrings on anything non-obvious.
- **Comment the why, not the what.** Explain non-obvious decisions, especially
  where behaviour depends on Cinnamon or greenTile internals.
- **Never write to greenTile's settings file with a stale copy.** Call
  `self._fresh()` before every write — greenTile rewrites that file at runtime,
  and a stale write silently discards the user's changes.
- **Handle errors visibly.** Failures should tell the user what happened
  (`self._say(msg, error=True)`), not fail silently.

---

## Adding a language

The app uses standard `gettext`.

1. Copy the template and translate the `msgstr` entries:

   ```bash
   cp po/cinnamon-cctv-tiler.pot po/de.po
   # edit po/de.po — set Language:, Plural-Forms: and translate every msgstr
   ```

2. Leave every `msgstr` non-empty. An empty `msgstr` silently falls back to the
   English source text.

3. `install.sh` finds `po/*.po` automatically — nothing else to register.

To verify your catalogue is complete:

```bash
msgfmt --check --check-format -o /tmp/de.mo po/de.po && echo "valid"
```

If you change any user-facing string in `main.py`, refresh the template:

```bash
xgettext --language=Python --keyword=_ --from-code=UTF-8 \
         -o po/cinnamon-cctv-tiler.pot main.py
msgmerge --update po/ru.po po/cinnamon-cctv-tiler.pot
msgmerge --update po/uz.po po/cinnamon-cctv-tiler.pot
```

---

## Pull requests

1. Fork the repository and create a branch:
   `git checkout -b fix/duplicate-exclusion`
2. Make your change, run the tests, keep the diff focused.
3. Commit with a clear message:
   - `Fix: ...` for bug fixes
   - `Docs: ...` for documentation
   - `Feat: ...` for new behaviour
   - `i18n: ...` for translations
4. Push and open a pull request. Describe **what** changed and **why**.

Small, single-purpose pull requests get reviewed fastest.

---

## Reporting a security issue

Please **do not** open a public issue for anything that could damage a user's
system or data. Report it privately to the maintainer instead, and give a short
description plus reproduction steps.

---

## License

By contributing you agree that your work is released under the
[MIT License](LICENSE) that covers this project.
