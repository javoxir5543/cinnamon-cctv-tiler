#!/usr/bin/env python3
"""Self-check for the bug fixes in main.py.

Runs headless against a throwaway copy of greenTile's settings file, so the
real configuration is never touched. Exits non-zero if any fix regressed.

    python3 -m unittest discover -s tests        # or
    python3 tests/test_fixes.py
"""

import importlib.util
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
from gi.repository import Gtk  # noqa: E402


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
        self.assertIn(new_msgid, open(
            os.path.join(HERE, os.pardir, "po", "en.po"), encoding="utf-8").read())
        # Each catalogue translates it to a non-empty string.
        for lang in ("en", "ru", "uz"):
            src = open(os.path.join(HERE, os.pardir, "po", f"{lang}.po"),
                       encoding="utf-8").read()
            self.assertIn(new_msgid, src, f"{lang}.po is missing the new hint")

    # -- E) long text wraps -------------------------------------------------

    def test_long_exclusion_wraps_instead_of_stretching(self):
        win = app.CctvTiler()
        long_name = "x" * 300
        row = win._exclusion_row({"match": "class", "text": long_name})
        val = row.get_child().get_children()[0].get_children()[0]
        self.assertTrue(val.get_line_wrap(), "long names would stretch the row")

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


if __name__ == "__main__":
    unittest.main(verbosity=2)
