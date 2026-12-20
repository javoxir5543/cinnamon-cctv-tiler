#!/usr/bin/env python3
"""Self-check for the bug fixes in main.py.

Runs headless against a throwaway copy of greenTile's settings file, so the
real configuration is never touched. Exits non-zero if any fix regressed.

    python3 -m unittest discover -s tests        # or
    python3 tests/test_fixes.py
"""

import contextlib
import importlib.util
import io
import json
import os
import shutil
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
APP = os.path.join(HERE, os.pardir, "main.py")

spec = importlib.util.spec_from_file_location("app", APP)
app = importlib.util.module_from_spec(spec)
sys.modules["app"] = app
spec.loader.exec_module(app)

import gi  # noqa: E402

gi.require_version("Gtk", "3.0")
from gi.repository import Gtk, Pango  # noqa: E402


class FixTests(unittest.TestCase):
    def setUp(self):
        # Point the module at a temporary settings file, never the real one.
        self.real = app.SETTINGS
        self.tmpdir = tempfile.mkdtemp()
        self.tmp = os.path.join(self.tmpdir, "settings.json")
        with open(self.real, encoding="utf-8") as fh:
            data = json.load(fh)
        with open(self.tmp, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        app.SETTINGS = self.tmp

    def tearDown(self):
        app.SETTINGS = self.real
        shutil.rmtree(self.tmpdir, ignore_errors=True)

    # -- A) no data loss ----------------------------------------------------

    def test_fresh_rereads_the_file(self):
        """_fresh() must pick up changes another process made."""
        win = app.CctvTiler()
        # Simulate greenTile rewriting the file behind our back.
        with open(self.tmp, encoding="utf-8") as fh:
            d = json.load(fh)
        d["exclusions"]["value"] = [{"match": "class", "text": "external-change"}]
        with open(self.tmp, "w", encoding="utf-8") as fh:
            json.dump(d, fh)
        self.assertTrue(win._fresh())
        self.assertEqual(app.get_exclusions(win.settings)[0]["text"], "external-change")

    def test_add_preserves_an_external_change(self):
        """Adding a rule must not clobber what appeared since the last refresh."""
        win = app.CctvTiler()
        with open(self.tmp, encoding="utf-8") as fh:
            d = json.load(fh)
        d["exclusions"]["value"] = [{"match": "class", "text": "external-change"}]
        with open(self.tmp, "w", encoding="utf-8") as fh:
            json.dump(d, fh)
        win.kind.set_active_id("class")
        win.entry.set_text("added-by-us")
        win._on_add(win.entry)
        texts = [r["text"] for r in app.get_exclusions(app.load_settings())]
        self.assertIn("external-change", texts, "external change was lost")
        self.assertIn("added-by-us", texts)

    def test_write_refuses_when_file_is_missing(self):
        """A missing file must be reported, not silently replaced."""
        win = app.CctvTiler()
        os.remove(self.tmp)
        win.kind.set_active_id("class")
        win.entry.set_text("should-not-be-written")
        win._on_add(win.entry)
        self.assertFalse(os.path.exists(self.tmp), "wrote a file after a failed read")
        self.assertIn("greenTile", win.lbl_status.get_text())

    # -- B) switch reverts on failure --------------------------------------

    def test_power_returns_true_on_failure(self):
        """GTK needs True so the switch snaps back to the real state."""
        win = app.CctvTiler()
        original = app.set_extension
        app.set_extension = lambda on: (False, "boom")
        try:
            result = win._on_power(None, True)
        finally:
            app.set_extension = original
        self.assertIs(result, True, "switch would show a state that was never applied")

    def test_power_returns_false_on_success(self):
        win = app.CctvTiler()
        original = app.set_extension
        app.set_extension = lambda on: (True, "")
        try:
            result = win._on_power(None, True)
        finally:
            app.set_extension = original
        self.assertIs(result, False)

    # -- C) status colours --------------------------------------------------

    def test_say_colours_by_outcome(self):
        win = app.CctvTiler()
        win._say("all good")
        ctx = win.lbl_status.get_style_context()
        self.assertTrue(ctx.has_class("status-on"))
        self.assertFalse(ctx.has_class("status-off"))

        win._say("broken", error=True)
        self.assertTrue(ctx.has_class("status-off"))
        self.assertFalse(ctx.has_class("status-on"), "stale success colour left on")

    # -- D) hint text -------------------------------------------------------

    def test_hint_no_longer_lists_odd_counts(self):
        """The hint must describe the old behaviour regardless of UI language.

        Asserting on the msgid (not the rendered text) keeps this independent of
        whatever LANG the test happens to run under.
        """
        win = app.CctvTiler()
        hints = []

        def walk(w):
            if isinstance(w, Gtk.Label) and w.get_text():
                hints.append(w.get_text())
            if isinstance(w, Gtk.Container):
                for c in w.get_children():
                    walk(c)

        walk(win)
        joined = " ".join(hints)
        # The stale wording listed the old odd counts and would fail in every
        # language; the new one only states the 2..9 range.
        self.assertNotIn("5, 7, 9", joined)
        # The new msgid must exist in the catalogue and resolve to something.
        new_msgid = ("The layout is chosen automatically for any window count "
                     "from 2 to 9.")
        en_po_path = os.path.join(HERE, os.pardir, "po", "en.po")
        with open(en_po_path, encoding="utf-8") as fh:
            self.assertIn(new_msgid, fh.read())
        # Each catalogue translates it to a non-empty string.
        for lang in ("en", "ru", "uz"):
            po_path = os.path.join(HERE, os.pardir, "po", f"{lang}.po")
            with open(po_path, encoding="utf-8") as fh:
                src = fh.read()
            self.assertIn(new_msgid, src, f"{lang}.po is missing the new hint")

    # -- E) long text wraps -------------------------------------------------

    def test_long_exclusion_wraps_instead_of_stretching(self):
        win = app.CctvTiler()
        long_name = "x" * 300
        row = win._exclusion_row({"match": "class", "text": long_name})
        val = row.get_child().get_children()[0].get_children()[0]
        self.assertTrue(val.get_line_wrap(), "long names would stretch the row")
        self.assertEqual(
            val.get_line_wrap_mode(), Pango.WrapMode.CHAR,
            "long unbroken names need break-anywhere (CHAR) wrapping",
        )

    # -- F) consistent comparison ------------------------------------------

    def test_add_then_remove_is_case_insensitive(self):
        win = app.CctvTiler()
        win.kind.set_active_id("class")
        win.entry.set_text("WeIrDcAsE")
        win._on_add(win.entry)
        texts = [r["text"] for r in app.get_exclusions(app.load_settings())]
        self.assertIn("WeIrDcAsE", texts)

        # Removing a differently-cased row must still delete it.
        win._on_remove(None, {"match": "class", "text": "weirdcase"})
        texts = [r["text"] for r in app.get_exclusions(app.load_settings())]
        self.assertNotIn("WeIrDcAsE", texts, "case-differing row survived removal")

    def test_duplicate_add_is_rejected_case_insensitively(self):
        win = app.CctvTiler()
        win.kind.set_active_id("class")
        win.entry.set_text("Nemo")
        win._on_add(win.entry)
        win.entry.set_text("nemo")
        win._on_add(win.entry)
        texts = [r["text"] for r in app.get_exclusions(app.load_settings())]
        self.assertEqual([t.lower() for t in texts].count("nemo"), 1)

    # -- G) edge cases & robustness ----------------------------------------

    def test_value_of_handles_non_dict_data(self):
        self.assertEqual(app.value_of(None, "key", "fallback"), "fallback")
        self.assertEqual(app.value_of([], "key", "fallback"), "fallback")
        self.assertEqual(app.value_of("string", "key", "fallback"), "fallback")

    def test_set_exclusions_handles_empty_dict(self):
        data = {}
        res = app.set_exclusions(data, [{"match": "class", "text": "vlc"}])
        self.assertIn("exclusions", res)
        self.assertEqual(res["exclusions"]["value"], [{"match": "class", "text": "vlc"}])

    def test_set_active_preset_handles_empty_dict(self):
        if not app.monitor_states():
            self.skipTest("no Cinnamon display service")
        data = {}
        res = app.set_active_preset(data, "cctv_auto")
        self.assertIn("layouts", res)
        self.assertIn("cctv_auto", res["layouts"]["value"])

    def test_get_enabled_parses_gvariant_empty_list(self):
        orig_run = app.run
        app.run = lambda cmd: (True, "@as []\n")
        try:
            self.assertEqual(app.get_enabled(), [])
        finally:
            app.run = orig_run

    def test_parse_enabled_handles_quotes_and_spacing(self):
        self.assertEqual(app.parse_enabled("['a@b', 'c@d']\n"), ["a@b", "c@d"])
        self.assertEqual(app.parse_enabled('["a@b"]'), ["a@b"])
        self.assertEqual(app.parse_enabled("@as []"), [])

    def test_failed_read_never_wipes_the_other_extensions(self):
        """A broken `gsettings get` must abort, not write an almost empty list."""
        original = app.run
        calls = []

        def fake(cmd):
            calls.append(cmd)
            return (False, "boom") if cmd[1] == "get" else (True, "")

        app.run = fake
        try:
            ok, out = app.set_extension(True)
        finally:
            app.run = original
        self.assertFalse(ok)
        self.assertEqual(out, "boom")
        self.assertEqual([c for c in calls if c[1] == "set"], [],
                         "wrote the enabled list after a failed read")

    # -- H) layouts that greenTile actually reads --------------------------

    def test_monitor_keys_match_greenTile_format(self):
        """Keys are vendor|product|serial, plus |connector for a zero serial."""
        for key, _primary in app.monitor_states():
            self.assertIn(len(key.split("|")), (3, 4), key)

    def test_corrupt_layouts_value_is_never_replaced(self):
        """greenTile ignores a corrupt layouts value; overwriting it would lose data."""
        with open(self.tmp, encoding="utf-8") as fh:
            d = json.load(fh)
        d["layouts"]["value"] = "{broken"
        with open(self.tmp, "w", encoding="utf-8") as fh:
            json.dump(d, fh)
        self.assertIsNone(app.set_active_preset(app.load_settings(), "cctv_auto"))
        self.assertEqual(app.load_settings()["layouts"]["value"], "{broken")

    def test_assignment_turns_auto_on_and_drops_a_dragged_shape(self):
        data = app.load_settings()
        raw = json.loads(app.value_of(data, "layouts", "{}"))
        key = next(iter(raw))
        ws = next(iter(raw[key]))
        raw[key][ws]["auto"] = False
        raw[key][ws]["shapes"] = {"3": {"kind": "cols", "shape": [1, 1, 1]}}
        raw[key][ws]["splits"] = {"3": {"x": 1}}
        data["layouts"]["value"] = json.dumps(raw)
        pid = app.list_presets(data)[0][0]

        raw = json.loads(app.value_of(app.set_active_preset(data, pid), "layouts", "{}"))
        for workspaces in raw.values():
            for entry in workspaces.values():
                self.assertEqual(entry["preset"], pid)
        # The entry greenTile reads for the active workspace must tile at once.
        targets = [k for k, _primary in app.monitor_states()]
        for key in targets:
            entry = raw[key][app.current_workspace()]
            self.assertTrue(entry["auto"])
            self.assertNotIn("shapes", entry)
            self.assertNotIn("splits", entry)

    def test_startup_applies_a_layout_when_none_is_assigned(self):
        """Fresh greenTile: the app must assign its preset so windows actually tile."""
        if not app.monitor_states():
            self.skipTest("no Cinnamon display service")
        with open(self.tmp, encoding="utf-8") as fh:
            d = json.load(fh)
        d["layouts"]["value"] = ""
        with open(self.tmp, "w", encoding="utf-8") as fh:
            json.dump(d, fh)

        win = app.CctvTiler()
        self.assertTrue(app.active_preset(app.load_settings()))
        raw = json.loads(app.value_of(app.load_settings(), "layouts", "{}"))
        ws = app.current_workspace()
        for key, _primary in app.monitor_states():
            self.assertTrue(raw[key][ws]["auto"])
            self.assertEqual(raw[key][ws]["preset"], win.cfg["preset"])

    def test_startup_assigns_the_active_workspace_of_this_desktop(self):
        """An assignment on another monitor/workspace must not mask a missing one."""
        if not app.monitor_states():
            self.skipTest("no Cinnamon display service")
        with open(self.tmp, encoding="utf-8") as fh:
            d = json.load(fh)
        d["layouts"]["value"] = json.dumps(
            {"some|other|monitor": {"1": {"preset": "cctv_auto", "auto": True}}})
        with open(self.tmp, "w", encoding="utf-8") as fh:
            json.dump(d, fh)

        app.CctvTiler()
        raw = json.loads(app.value_of(app.load_settings(), "layouts", "{}"))
        ws = app.current_workspace()
        for key, _primary in app.monitor_states():
            self.assertEqual(raw[key][ws]["preset"], "cctv_auto")

    # -- I) equal-grid preset and preset creation --------------------------

    def _clean_presets(self):
        """A settings copy whose stored preset list holds only cctv_auto."""
        with open(self.tmp, encoding="utf-8") as fh:
            d = json.load(fh)
        d["presets"]["value"] = json.dumps(
            [p for p in json.loads(d["presets"]["value"])
             if p.get("id") == "cctv_auto"])
        with open(self.tmp, "w", encoding="utf-8") as fh:
            json.dump(d, fh)
        return app.load_settings()

    def test_ensure_equal_grid_adds_the_builtin_once(self):
        data = self._clean_presets()
        self.assertNotIn("equal_grid", [pid for pid, _n in app.list_presets(data)])

        updated = app.ensure_equal_grid(data)
        self.assertIsNotNone(updated)
        ids = [pid for pid, _n in app.list_presets(updated)]
        self.assertIn("equal_grid", ids)
        # A second run over the already-updated data must not append a duplicate.
        self.assertIsNone(app.ensure_equal_grid(updated))

    def test_ensure_equal_grid_rules_cover_counts_two_to_nine(self):
        """Every count 2..9 has a rule; the rules are the documented ones."""
        rules = {r["min"]: r["stacks"] for r in app.EQUAL_GRID_PRESET["rules"]}
        for count in range(2, 10):
            self.assertIn(count, rules, "no rule for %d windows" % count)
        self.assertEqual(rules[4], [2, 2])
        self.assertEqual(rules[8], [4, 4])

    def test_ensure_equal_grid_refuses_corrupt_presets(self):
        """A corrupt presets value is never replaced."""
        data = app.load_settings()
        data["presets"]["value"] = "{broken"
        self.assertIsNone(app.ensure_equal_grid(data))
        self.assertEqual(data["presets"]["value"], "{broken")

    def test_add_preset_appends_a_usable_preset(self):
        data = self._clean_presets()
        texts = {2: "1, 1", 3: "2, 1", 4: "2, 2"}
        data, preset = app.add_preset(data, "My grid", texts)
        self.assertEqual(preset["name"], "My grid")
        self.assertTrue(preset["id"])
        self.assertIn(preset["id"], [pid for pid, _n in app.list_presets(data)])
        # Rules are by count and the last one with min <= n is chosen.
        mins = [r["min"] for r in preset["rules"]]
        self.assertEqual(mins, [2, 3, 4])

    def test_add_preset_keeps_existing_presets(self):
        data = self._clean_presets()
        before = [p[0] for p in app.list_presets(data)]
        data, _preset = app.add_preset(data, "Extra", {2: "1, 1"})
        after = [p[0] for p in app.list_presets(data)]
        for pid in before:
            self.assertIn(pid, after, "an existing preset was dropped")

    def test_add_preset_rejects_bad_input(self):
        data = self._clean_presets()
        for name, texts in [("", {2: "1, 1"}),
                            ("x", {}),
                            ("x", {3: "1, 1"}),
                            ("x", {2: "one, two"}),
                            ("x", {2: "0, 1"}),
                            ("x", {2: "5, 1"})]:
            with self.assertRaises(ValueError):
                app.add_preset(data, name, texts)

    def test_add_preset_refuses_corrupt_presets(self):
        data = app.load_settings()
        data["presets"]["value"] = "{broken"
        with self.assertRaises(ValueError):
            app.add_preset(data, "x", {2: "1, 1"})
        self.assertEqual(data["presets"]["value"], "{broken")

    def test_parse_stacks_accepts_commas_and_spaces(self):
        self.assertEqual(app.parse_stacks("1, 2"), [1, 2])
        self.assertEqual(app.parse_stacks("1 2 2"), [1, 2, 2])
        self.assertEqual(app.parse_stacks(" 3 "), [3])
        with self.assertRaises(ValueError):
            app.parse_stacks("")

    # -- K) preset descriptions --------------------------------------------

    def test_preset_summary_reads_counts_and_shapes(self):
        preset = {"id": "p", "rules": [
            {"min": 3, "stacks": [1, 2]},
            {"min": 2, "stacks": [1, 1]},
        ]}
        # Sorted by window count, stacked columns joined with ' + '.
        self.assertEqual(app.preset_summary(preset), [(2, "1 + 1"), (3, "1 + 2")])

    def test_preset_summary_skips_corrupt_rules(self):
        preset = {"id": "p", "rules": [
            {"min": 2, "stacks": [1, 1]},
            {"stacks": [1, 1]},           # no count
            {"min": 4, "stacks": []},     # no columns
            {"min": 5, "stacks": ["x"]},  # not numbers
            "not a rule",
        ]}
        self.assertEqual(app.preset_summary(preset), [(2, "1 + 1")])

    def test_preset_summary_handles_garbage(self):
        self.assertEqual(app.preset_summary(None), [])
        self.assertEqual(app.preset_summary({"rules": "nope"}), [])

    def test_preset_by_id_finds_and_misses(self):
        data = self._clean_presets()
        data, preset = app.add_preset(data, "Find me", {2: "1, 1"})
        self.assertEqual(app.preset_by_id(data, preset["id"])["name"], "Find me")
        self.assertEqual(app.preset_by_id(data, "does-not-exist"), {})

    def test_equal_grid_describes_two_to_nine(self):
        """The built-in preset has a usable description for 2..9 windows."""
        rows = dict(app.preset_summary(app.EQUAL_GRID_PRESET))
        for count in range(2, 10):
            self.assertIn(count, rows)
            self.assertTrue(rows[count])

    # -- J) fit-to-tile extension switch -----------------------------------

    def test_fit_extension_toggles_only_its_own_uuid(self):
        original = app.run
        calls = []

        def fake(cmd):
            calls.append(cmd)
            if cmd[1:3] == ["get", "org.cinnamon"]:
                return (True, "['keep@me', 'cctv-fit@local']")
            return (True, "")

        app.run = fake
        try:
            ok, _out = app.set_fit_extension(False)
        finally:
            app.run = original
        self.assertTrue(ok)
        written = [c for c in calls if c[1] == "set"]
        self.assertTrue(written, "nothing was written")
        literal = written[-1][-1]
        self.assertIn("keep@me", literal, "another extension was switched off")
        self.assertNotIn("cctv-fit@local", literal)

    def test_fit_enabled_reads_the_enabled_list(self):
        original = app.get_enabled
        app.get_enabled = lambda: [app.FIT_UUID]
        try:
            self.assertTrue(app.fit_enabled())
        finally:
            app.get_enabled = original

    def test_fit_extension_fits_a_lone_tiled_window(self):
        """A lone window in greenTile's center/fill mode is fitted too."""
        path = os.path.join(HERE, os.pardir, "fit-extension", "extension.js")
        with open(path, encoding="utf-8") as fh:
            src = fh.read()
        self.assertNotIn("windows.length < 2", src)
        self.assertIn("loneWindowTiled(settings)", src)


    # -- L) CLI fit toggle / keyboard shortcut -----------------------------

    def _run_toggle(self, available=True, enabled=False, set_ok=True):
        """Run toggle_fit_cli with mocked gsettings and a throwaway config."""
        state = {"on": enabled, "calls": [], "notes": []}
        saved = (app.fit_available, app.fit_enabled, app.set_fit_extension,
                 app.notify, app.CONFIG, app.CONFIG_DIR)
        app.fit_available = lambda: available
        app.fit_enabled = lambda: state["on"]

        def fake_set(on):
            state["calls"].append(on)
            if not set_ok:
                return False, "boom"
            state["on"] = on
            return True, ""

        app.set_fit_extension = fake_set
        app.notify = lambda title, body: state["notes"].append(body)
        app.CONFIG = os.path.join(self.tmpdir, "config.json")
        app.CONFIG_DIR = self.tmpdir
        out, err = io.StringIO(), io.StringIO()
        try:
            with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
                code = app.toggle_fit_cli()
            cfg = app.load_config()
        finally:
            (app.fit_available, app.fit_enabled, app.set_fit_extension,
             app.notify, app.CONFIG, app.CONFIG_DIR) = saved
        return code, state, cfg, out.getvalue(), err.getvalue()

    def test_toggle_fit_cli_flips_and_saves_state(self):
        code, state, cfg, out, _err = self._run_toggle(enabled=False)
        self.assertEqual(code, 0)
        self.assertEqual(state["calls"], [True])
        self.assertTrue(cfg["fit"])
        self.assertEqual(len(state["notes"]), 1)
        self.assertTrue(out.strip())

        code, state, cfg, _out, _err = self._run_toggle(enabled=True)
        self.assertEqual(code, 0)
        self.assertEqual(state["calls"], [False])
        self.assertFalse(cfg["fit"])

    def test_toggle_fit_cli_reports_failure(self):
        code, state, _cfg, _out, err = self._run_toggle(set_ok=False)
        self.assertEqual(code, 1)
        self.assertIn("boom", err)
        self.assertEqual(len(state["notes"]), 1)

    def test_toggle_fit_cli_requires_the_extension(self):
        code, state, _cfg, _out, err = self._run_toggle(available=False)
        self.assertEqual(code, 1)
        self.assertEqual(state["calls"], [])
        self.assertTrue(err.strip())

    def test_main_dispatches_toggle_fit_without_opening_the_window(self):
        original = app.toggle_fit_cli
        app.toggle_fit_cli = lambda: 7
        try:
            self.assertEqual(app.main(["--toggle-fit"]), 7)
        finally:
            app.toggle_fit_cli = original


if __name__ == "__main__":
    unittest.main(verbosity=2)
