/*
 * Dependency-free checks for the Windows port's pure model (layout maths,
 * Fit geometry, presets, exclusions, settings JSON) and PO localisation.
 * Win32 and WinForms behaviour needs a Windows desktop and is not covered here.
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CctvTiler;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static void Check(bool condition, string name)
    {
        if (condition) { _passed++; return; }
        _failed++;
        Console.WriteLine("FAIL: " + name);
    }

    private static void Eq<T>(T actual, T expected, string name)
    {
        bool ok = EqualityComparer<T>.Default.Equals(actual, expected);
        if (ok) { _passed++; return; }
        _failed++;
        Console.WriteLine("FAIL: " + name + " — expected [" + expected + "] got [" + actual + "]");
    }

    private static void EqSeq(int[] actual, int[] expected, string name)
    {
        bool ok = actual != null && expected != null && actual.Length == expected.Length;
        if (ok)
        {
            for (int i = 0; i < actual.Length; i++)
                if (actual[i] != expected[i]) { ok = false; break; }
        }
        if (ok) { _passed++; return; }
        _failed++;
        Console.WriteLine("FAIL: " + name + " — expected [" + Join(expected) + "] got [" + Join(actual) + "]");
    }

    private static string Join(int[] a)
    {
        return a == null ? "null" : string.Join(",", a.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray());
    }

    private static void EqRect(IntRect actual, int x, int y, int w, int h, string name)
    {
        if (actual.X == x && actual.Y == y && actual.W == w && actual.H == h) { _passed++; return; }
        _failed++;
        Console.WriteLine("FAIL: " + name + " — expected " + x + "," + y + " " + w + "x" + h + " got " + actual);
    }

    private static void Throws<T>(Action action, string name) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            _passed++;
            return;
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("FAIL: " + name + " — threw " + ex.GetType().Name + " instead of " + typeof(T).Name);
            return;
        }
        _failed++;
        Console.WriteLine("FAIL: " + name + " — no exception");
    }

    private static Rule RuleAt(Preset p, int min)
    {
        foreach (Rule r in p.Rules) if (r.Min == min) return r;
        return null;
    }

    private static int Main()
    {
        // Localization initialises once per process; set the language first.
        Environment.SetEnvironmentVariable("LANGUAGE", "uz");
        try
        {
            TestDefaults();
            TestFillStacks();
            TestSlots();
            TestCustomRulesAndSpans();
            TestFitRect();
            TestExclusions();
            TestPresetEditing();
            TestJson();
            TestSettingsIo();
            TestLocalization();
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("FAIL: unhandled exception: " + ex);
        }
        Console.WriteLine(_passed + " passed, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }

    // -- defaults / presets ------------------------------------------------

    private static void TestDefaults()
    {
        TilerSettings s = TilerCore.DefaultSettings();
        Check(s.Enabled, "default enabled");
        Check(s.Fit, "default fit");
        Eq(s.PresetId, "cctv_auto", "default preset");
        Eq(s.SingleWindowMode, "center", "default single mode");
        Eq(s.Presets.Count, 2, "two default presets");
        Eq(s.Exclusions.Count, 0, "no default exclusions");
        Eq(TilerCore.ActivePreset(s).Id, "cctv_auto", "active preset cctv_auto");

        Preset cctv = TilerCore.CctvAutoPreset();
        Eq(cctv.Name, "CCTV auto: 1 master + slaves", "cctv preset name");
        Rule r8 = RuleAt(cctv, 8);
        EqSeq(r8.Stacks, new[] { 1, 4, 3 }, "cctv 8 stacks");
        EqSeq(r8.Spans, new[] { 12, 4, 4 }, "cctv 8 spans");
        Rule r5 = RuleAt(cctv, 5);
        EqSeq(r5.Stacks, new[] { 1, 2, 2 }, "cctv 5 stacks");
        EqSeq(r5.Spans, new[] { 10, 5, 5 }, "cctv 5 spans");

        List<KeyValuePair<int, string>> summary = TilerCore.PresetSummary(cctv);
        Eq(summary.Count, 8, "cctv summary rows");
        Eq(summary[0].Key, 2, "cctv summary starts at 2");
        Eq(summary[0].Value, "1 + 1", "cctv summary 2 shape");
        Eq(summary[7].Key, 9, "cctv summary ends at 9");
        Eq(summary[7].Value, "1 + 4 + 4", "cctv summary 9 shape");

        Preset grid = TilerCore.EqualGridPreset();
        Eq(grid.Id, TilerCore.EqualGridId, "grid id");
        Eq(TilerCore.PresetSummary(grid).Count, 8, "grid has all counts");
        EqSeq(RuleAt(grid, 6).Stacks, new[] { 3, 3 }, "grid 6");
        EqSeq(RuleAt(grid, 7).Stacks, new[] { 1, 6 }, "grid 7");

        TilerSettings partial = new TilerSettings();
        Eq(TilerCore.PresetsWithBuiltin(partial).Count, 1, "builtin equal grid added");
        Eq(TilerCore.PresetsWithBuiltin(partial)[0].Id, TilerCore.EqualGridId, "builtin grid id");
        partial.Presets.Add(TilerCore.EqualGridPreset());
        Eq(TilerCore.PresetsWithBuiltin(partial).Count, 1, "builtin grid not duplicated");

        Eq(TilerCore.NormalizeSingleMode("center"), "center", "mode center");
        Eq(TilerCore.NormalizeSingleMode("fill"), "fill", "mode fill");
        Eq(TilerCore.NormalizeSingleMode("leave"), "leave", "mode leave");
        Eq(TilerCore.NormalizeSingleMode("bogus"), "leave", "mode unknown -> leave");
        Eq(TilerCore.NormalizeSingleMode(null), "leave", "mode null -> leave");
    }

    private static void TestFillStacks()
    {
        EqSeq(TilerCore.FillStacks(new[] { 1, 1 }, 3), new[] { 1, 2 }, "surplus extends last column");
        EqSeq(TilerCore.FillStacks(new[] { 1, 2, 2 }, 4), new[] { 1, 2, 1 }, "fewer drops highest/rightmost");
        EqSeq(TilerCore.FillStacks(new[] { 1, 2, 2 }, 3), new[] { 1, 1, 1 }, "fewer cascades");
        EqSeq(TilerCore.FillStacks(new[] { 2, 2 }, 2), new[] { 1, 1 }, "below one per column drops right");
        EqSeq(TilerCore.FillStacks(new[] { 1, 1 }, 1), new[] { 1 }, "n=1");
        EqSeq(TilerCore.FillStacks(new[] { 1, 1 }, 0), new[] { 1, 1 }, "n<1 returns painted");
        EqSeq(TilerCore.FillStacks(new[] { 5, 1 }, 6), new[] { 4, 2 }, "stack clamped then grows");
        EqSeq(TilerCore.FillStacks(new[] { 1, 1 }, 7), new[] { 1, 6 }, "two columns grow last");
        EqSeq(TilerCore.FillStacks(new int[0], 5), new int[0], "empty stacks");

        int[] wide = Enumerable.Repeat(1, 25).ToArray();
        int[] trimmed = TilerCore.FillStacks(wide, 25);
        Eq(trimmed.Length, 20, "columns clamped to 20");
        Eq(trimmed[19], 6, "surplus on clamped last column");

        int[] zeros = TilerCore.FillStacks(new[] { 0, 3 }, 3);
        EqSeq(zeros, new[] { 1, 2 }, "non-positive stack treated as 1");
    }

    // -- layout geometry ---------------------------------------------------

    private static IntRect Work(int w, int h) { return new IntRect(0, 0, w, h); }

    private static void TestSlots()
    {
        TilerSettings s = TilerCore.DefaultSettings();
        IntRect area = Work(1920, 1040);

        List<IntRect> two = TilerCore.Slots(s, area, 2);
        Eq(two.Count, 2, "2 slots count");
        EqRect(two[0], 0, 0, 960, 1040, "2 slot 0");
        EqRect(two[1], 960, 0, 960, 1040, "2 slot 1");

        List<IntRect> three = TilerCore.Slots(s, area, 3);
        Eq(three.Count, 3, "3 slots count");
        EqRect(three[0], 0, 0, 1152, 1040, "3 slot 0");
        EqRect(three[1], 1152, 0, 768, 520, "3 slot 1");
        EqRect(three[2], 1152, 520, 768, 520, "3 slot 2");

        List<IntRect> four = TilerCore.Slots(s, area, 4);
        Eq(four.Count, 4, "4 slots count");
        EqRect(four[0], 0, 0, 960, 1040, "4 slot 0");
        EqRect(four[1], 960, 0, 960, 347, "4 slot 1");
        EqRect(four[2], 960, 347, 960, 346, "4 slot 2");
        EqRect(four[3], 960, 693, 960, 347, "4 slot 3");

        List<IntRect> five = TilerCore.Slots(s, area, 5);
        Eq(five.Count, 5, "5 slots count");
        EqRect(five[0], 0, 0, 960, 1040, "5 slot 0");
        EqRect(five[1], 960, 0, 480, 520, "5 slot 1");
        EqRect(five[2], 960, 520, 480, 520, "5 slot 2");
        EqRect(five[3], 1440, 0, 480, 520, "5 slot 3");
        EqRect(five[4], 1440, 520, 480, 520, "5 slot 4");

        List<IntRect> six = TilerCore.Slots(s, area, 6);
        Eq(six.Count, 6, "6 slots count");
        EqRect(six[0], 0, 0, 960, 1040, "6 slot 0");
        EqRect(six[1], 960, 0, 480, 347, "6 slot 1");
        EqRect(six[2], 960, 347, 480, 346, "6 slot 2");
        EqRect(six[3], 960, 693, 480, 347, "6 slot 3");
        EqRect(six[4], 1440, 0, 480, 520, "6 slot 4");
        EqRect(six[5], 1440, 520, 480, 520, "6 slot 5");

        List<IntRect> eight = TilerCore.Slots(s, area, 8);
        Eq(eight.Count, 8, "8 slots count");
        EqRect(eight[0], 0, 0, 1152, 1040, "8 slot 0");
        EqRect(eight[1], 1152, 0, 384, 260, "8 slot 1");
        EqRect(eight[4], 1152, 780, 384, 260, "8 slot 4");
        EqRect(eight[5], 1536, 0, 384, 347, "8 slot 5");
        EqRect(eight[7], 1536, 693, 384, 347, "8 slot 7");

        List<IntRect> nine = TilerCore.Slots(s, area, 9);
        Eq(nine.Count, 9, "9 slots count");
        EqRect(nine[8], 1536, 780, 384, 260, "9 slot 8");

        // Equal grid built-in.
        TilerSettings grid = TilerCore.DefaultSettings();
        grid.PresetId = TilerCore.EqualGridId;
        List<IntRect> g5 = TilerCore.Slots(grid, area, 5);
        Eq(g5.Count, 5, "grid 5 slots count");
        EqRect(g5[0], 0, 0, 960, 1040, "grid 5 slot 0");
        EqRect(g5[1], 960, 0, 960, 260, "grid 5 slot 1");
        EqRect(g5[4], 960, 780, 960, 260, "grid 5 slot 4");

        // Missing active preset falls back to equal grid rather than nothing.
        TilerSettings missing = TilerCore.DefaultSettings();
        missing.PresetId = "does_not_exist";
        List<IntRect> fallback = TilerCore.Slots(missing, area, 2);
        EqRect(fallback[0], 0, 0, 960, 1040, "missing preset fallback");

        // Lone window modes.
        TilerSettings single = TilerCore.DefaultSettings();
        List<IntRect> one = TilerCore.Slots(single, area, 1);
        Eq(one.Count, 1, "lone center count");
        EqRect(one[0], 426, 52, 1068, 936, "lone center 1920x1040");
        List<IntRect> oneWide = TilerCore.Slots(single, Work(5120, 1400), 1);
        EqRect(oneWide[0], 1136, 70, 2848, 1260, "lone center 5120x1400");

        single.SingleWindowMode = "fill";
        List<IntRect> fill = TilerCore.Slots(single, area, 1);
        Eq(fill.Count, 1, "lone fill count");
        EqRect(fill[0], 0, 0, 1920, 1040, "lone fill rect");

        single.SingleWindowMode = "leave";
        Eq(TilerCore.Slots(single, area, 1).Count, 0, "lone leave count");
        single.SingleWindowMode = "bogus";
        Eq(TilerCore.Slots(single, area, 1).Count, 0, "lone unknown count");

        Eq(TilerCore.Slots(single, area, 0).Count, 0, "zero windows");
        Eq(TilerCore.Slots(single, Work(0, 100), 2).Count, 0, "zero-width area");
    }

    private static void TestCustomRulesAndSpans()
    {
        TilerSettings s = new TilerSettings();
        s.SingleWindowMode = "center";
        s.PresetId = "x";
        Preset p = new Preset();
        p.Id = "x";
        p.Name = "X";
        Rule r = new Rule();
        r.Min = 2;
        r.Stacks = new[] { 1, 2 };
        r.Spans = new[] { 10, 30 };
        p.Rules.Add(r);
        Rule later = new Rule();
        later.Min = 4;
        later.Stacks = new[] { 2, 2 };
        p.Rules.Add(later);
        s.Presets.Add(p);

        IntRect area = Work(1920, 1040);
        List<IntRect> three = TilerCore.Slots(s, area, 3);
        Eq(three.Count, 3, "custom 3 count");
        EqRect(three[0], 0, 0, 480, 1040, "custom 3 slot 0");
        EqRect(three[1], 480, 0, 1440, 520, "custom 3 slot 1");
        EqRect(three[2], 480, 520, 1440, 520, "custom 3 slot 2");

        // Last rule with min <= n wins: n=5 uses min 4 [2,2] grown to [2,3].
        List<IntRect> five = TilerCore.Slots(s, area, 5);
        Eq(five.Count, 5, "custom 5 count");
        EqRect(five[0], 0, 0, 960, 520, "custom 5 slot 0");
        EqRect(five[1], 0, 520, 960, 520, "custom 5 slot 1");
        EqRect(five[2], 960, 0, 960, 347, "custom 5 slot 2");
        EqRect(five[3], 960, 347, 960, 346, "custom 5 slot 3");
        EqRect(five[4], 960, 693, 960, 347, "custom 5 slot 4");

        EqSeq(TilerCore.ValidSpans(r, 2), new[] { 10, 30 }, "valid spans");
        r.Spans = new[] { 10, 0 };
        Check(TilerCore.ValidSpans(r, 2) == null, "zero span invalid");
        r.Spans = new[] { 10, 30, 5 };
        Check(TilerCore.ValidSpans(r, 2) == null, "span length mismatch invalid");
        r.Spans = new[] { 10, 30 };
        EqSeq(TilerCore.ValidSpans(r, 1), new[] { 10 }, "spans cut to filled columns");

        TilerSettings noSpans = new TilerSettings();
        noSpans.PresetId = "x";
        Preset p2 = new Preset();
        p2.Id = "x";
        Rule r2 = new Rule();
        r2.Min = 2;
        r2.Stacks = new[] { 1, 2 };
        r2.Spans = new[] { 10, 0 }; // ignored -> equal halves
        p2.Rules.Add(r2);
        noSpans.Presets.Add(p2);
        List<IntRect> equal = TilerCore.Slots(noSpans, area, 3);
        EqRect(equal[0], 0, 0, 960, 1040, "invalid spans fall back equal 0");
        EqRect(equal[1], 960, 0, 960, 520, "invalid spans fall back equal 1");

        // An unusable preset without any rule falls back to the built-in grid.
        TilerSettings emptyPreset = new TilerSettings();
        emptyPreset.PresetId = "empty";
        Preset ep = new Preset();
        ep.Id = "empty";
        ep.Name = "Empty";
        emptyPreset.Presets.Add(ep);
        List<IntRect> fb = TilerCore.Slots(emptyPreset, area, 2);
        EqRect(fb[0], 0, 0, 960, 1040, "empty preset fallback to grid");

        // Ordering follows sequence, not rule order.
        Preset unsorted = new Preset();
        Rule m7 = new Rule();
        m7.Min = 7;
        m7.Stacks = new[] { 1, 1 };
        Rule m3 = new Rule();
        m3.Min = 3;
        m3.Stacks = new[] { 1, 1, 1 };
        unsorted.Rules.Add(m7);
        unsorted.Rules.Add(m3);
        List<KeyValuePair<int, string>> rows = TilerCore.PresetSummary(unsorted);
        Eq(rows[0].Key, 3, "summary sorted by min first");
        Eq(rows[1].Key, 7, "summary sorted by min second");
        Eq(TilerCore.PickRule(unsorted.Rules, 5).Min, 3, "pick rule last matching");
        Check(TilerCore.PickRule(unsorted.Rules, 2) == null, "pick rule below min");
    }

    // -- Fit geometry ------------------------------------------------------

    private static void TestFitRect()
    {
        IntRect area = Work(1000, 1000);
        IntRect slot = new IntRect(10, 20, 500, 1000);

        IntRect off = TilerCore.FitRect(slot, area, false);
        EqRect(off, 10, 20, 500, 1000, "fit off returns slot");

        IntRect on = TilerCore.FitRect(slot, area, true);
        EqRect(on, 10, 270, 500, 500, "fit true on half-width");

        // Wide area in a narrow/tall slot -> width-limited, centred vertically.
        IntRect centred = TilerCore.FitRect(new IntRect(0, 0, 250, 1000), area, true);
        EqRect(centred, 0, 375, 250, 250, "contain narrow slot");

        // Wide slot -> height-limited, centred horizontally.
        IntRect wide = TilerCore.FitRect(new IntRect(0, 0, 1000, 250), area, true);
        EqRect(wide, 375, 0, 250, 250, "contain wide slot");

        // Lone centered window (1000x1000 -> 556 wide x 900 high at 222,50).
        IntRect lone = new IntRect(222, 50, 556, 900);
        EqRect(TilerCore.FitRect(lone, area, true), 222, 222, 556, 556, "contain lone centered");

        // Fit off and fit on match the Linux slot formulas for two tiles.
        IntRect work = Work(1920, 1040);
        IntRect left = new IntRect(0, 0, 960, 1040);
        EqRect(TilerCore.FitRect(left, work, true), 0, 260, 960, 520, "contain 2-up left");
        EqRect(TilerCore.FitRect(new IntRect(960, 0, 960, 1040), work, true), 960, 260, 960, 520, "contain 2-up right");
        EqRect(TilerCore.FitRect(new IntRect(0, 0, 1920, 1040), work, true), 0, 0, 1920, 1040, "contain full area");

        // Drag-to-swap picks the slot under the dropped window's centre.
        List<IntRect> slots = TilerCore.Slots(TilerCore.DefaultSettings(), work, 2);
        Eq(TilerCore.SlotIndexAtCenter(slots, new IntRect(100, 100, 400, 300)), 0, "drop centre in left slot");
        Eq(TilerCore.SlotIndexAtCenter(slots, new IntRect(1200, 100, 400, 300)), 1, "drop centre in right slot");
        Eq(TilerCore.SlotIndexAtCenter(slots, new IntRect(958, 0, 2, 2)), 0, "drop centre just left of border");
        Eq(TilerCore.SlotIndexAtCenter(slots, new IntRect(959, 0, 2, 2)), 1, "drop centre on border goes right");
        Eq(TilerCore.SlotIndexAtCenter(slots, new IntRect(-500, 0, 100, 100)), -1, "drop centre outside slots");
        Eq(TilerCore.SlotIndexAtCenter(null, new IntRect(0, 0, 10, 10)), -1, "drop centre no slots");

        // Preview drop hit-testing uses the same half-open slot rectangles.
        Eq(TilerCore.SlotIndexAtPoint(slots, 0, 0), 0, "point top-left in left slot");
        Eq(TilerCore.SlotIndexAtPoint(slots, 959, 1039), 0, "point bottom-right inside left slot");
        Eq(TilerCore.SlotIndexAtPoint(slots, 960, 1040), -1, "point on right/bottom edge outside slots");
        Eq(TilerCore.SlotIndexAtPoint(slots, 960, 0), 1, "point left edge in right slot");
        Eq(TilerCore.SlotIndexAtPoint(null, 0, 0), -1, "point no slots");
    }

    // -- exclusions --------------------------------------------------------

    private static WindowIdentity Chrome()
    {
        WindowIdentity id = new WindowIdentity();
        id.ClassName = "Chrome_WidgetWin_1";
        id.ProcessName = "chrome.exe";
        id.AppId = "Chrome";
        id.Title = "Inbox — Google Chrome";
        return id;
    }

    private static Exclusion Ex(string kind, string text)
    {
        Exclusion e = new Exclusion();
        e.Match = kind;
        e.Text = text;
        return e;
    }

    private static void TestExclusions()
    {
        WindowIdentity id = Chrome();
        Check(TilerCore.MatchesExclusion(id, Ex("class", "chrome")), "class matches process base");
        Check(TilerCore.MatchesExclusion(id, Ex("class", "CHROME.EXE")), "class matches process exe case-insensitive");
        Check(TilerCore.MatchesExclusion(id, Ex("class", "chrome_widgetwin_1")), "class matches window class");
        Check(!TilerCore.MatchesExclusion(id, Ex("class", "firefox")), "class mismatch");
        Check(!TilerCore.MatchesExclusion(id, Ex("class", "chrome.exee")), "class near miss");
        Check(TilerCore.MatchesExclusion(id, Ex("app", "Chrome")), "app matches AUMID");
        Check(TilerCore.MatchesExclusion(id, Ex("app", "chrome")), "app matches process");
        Check(!TilerCore.MatchesExclusion(id, Ex("app", "chrome_widgetwin_1")), "app does not match class");
        Check(TilerCore.MatchesExclusion(id, Ex("title", "google")), "title substring case-insensitive");
        Check(!TilerCore.MatchesExclusion(id, Ex("title", "firefox")), "title mismatch");
        Check(!TilerCore.MatchesExclusion(id, Ex("title", "")), "empty title match false");
        Check(!TilerCore.MatchesExclusion(id, Ex("other", "chrome")), "unknown kind false");
        Check(!TilerCore.MatchesExclusion(null, Ex("class", "chrome")), "null identity false");

        WindowIdentity noProc = new WindowIdentity();
        Check(!TilerCore.MatchesExclusion(noProc, Ex("class", "chrome")), "empty identity no match");
        Check(!TilerCore.MatchesExclusion(noProc, Ex("title", "chrome")), "empty title no match");

        TilerSettings s = TilerCore.DefaultSettings();
        string err;
        Check(TilerCore.AddExclusion(s, "class", "  Chrome.EXE  ", out err), "add exclusion trims");
        Eq(s.Exclusions[0].Text, "Chrome.EXE", "stored trimmed");
        Check(!TilerCore.AddExclusion(s, "class", "chrome.exe", out err), "duplicate rejected");
        Eq(err, "duplicate", "duplicate error code");
        Check(TilerCore.AddExclusion(s, "title", "chrome.exe", out err), "same text other kind allowed");
        Check(!TilerCore.AddExclusion(s, "title", "   ", out err), "empty rejected");
        Eq(err, "empty", "empty error code");
        Check(TilerCore.AddExclusion(s, "bogus", "notepad", out err), "unknown kind stored as class");
        Eq(s.Exclusions[2].Match, "class", "unknown kind mapped to class");
        s.Exclusions.Add(Ex("title", "   "));
        s.Exclusions.Add(Ex("bogus", "x"));
        s.Exclusions.Add(null);
        List<Exclusion> clean = TilerCore.CleanExclusions(s.Exclusions);
        Eq(clean.Count, 3, "clean drops invalid rows");
        Check(TilerCore.IsExcluded(Chrome(), s.Exclusions), "is excluded true");
        Check(TilerCore.RemoveExclusion(s, Ex("class", "chrome.exe")), "remove text case-insensitive");
        Check(!TilerCore.RemoveExclusion(s, Ex("class", "chrome.exe")), "remove missing false");
        Check(!TilerCore.IsExcluded(Chrome(), s.Exclusions), "is excluded after remove false");
        Check(!TilerCore.IsExcluded(Chrome(), new List<Exclusion>()), "is excluded empty false");
        Check(!TilerCore.IsExcluded(Chrome(), null), "is excluded null false");
    }

    // -- preset creation ---------------------------------------------------

    private static void TestPresetEditing()
    {
        int[] stacks;
        string err;
        Check(TilerCore.ParseStacks("1, 2", out stacks, out err), "parse comma");
        EqSeq(stacks, new[] { 1, 2 }, "parse comma value");
        Check(TilerCore.ParseStacks(" 2  1 ", out stacks, out err), "parse spaces");
        EqSeq(stacks, new[] { 2, 1 }, "parse spaces value");
        Check(TilerCore.ParseStacks("1;2\n3", out stacks, out err), "parse semicolon/newline");
        EqSeq(stacks, new[] { 1, 2, 3 }, "parse semicolon value");
        Check(!TilerCore.ParseStacks("", out stacks, out err), "parse empty fails");
        Eq(err, "empty", "parse empty code");
        Check(!TilerCore.ParseStacks("0", out stacks, out err), "parse zero fails");
        Eq(err, "number", "parse zero code");
        Check(!TilerCore.ParseStacks("5", out stacks, out err), "parse five fails");
        Check(!TilerCore.ParseStacks("1, x", out stacks, out err), "parse letter fails");
        Check(!TilerCore.ParseStacks("1,2,3,4,5,6,7,8,9,1,2,3,4,5,6,7,8,9,1,2,3", out stacks, out err), "parse >20 columns fails");
        Eq(err, "columns", "parse columns code");

        Dictionary<int, string> rows = new Dictionary<int, string>();
        Check(!TilerCore.ValidateNewPreset("   ", rows, out err), "preset empty name fails");
        Eq(err, "name", "preset empty name code");
        Check(!TilerCore.ValidateNewPreset("P", rows, out err), "preset requires rules");
        Eq(err, "rules", "preset rules code");
        rows[3] = "1,2";
        Check(!TilerCore.ValidateNewPreset("P", rows, out err), "preset requires 2-window row");
        Eq(err, "rules", "preset missing 2 code");
        rows[2] = "1,9";
        Check(!TilerCore.ValidateNewPreset("P", rows, out err), "preset rejects bad stack");
        Eq(err, "row", "preset bad row code");
        rows[2] = "1,2";
        Check(TilerCore.ValidateNewPreset("P", rows, out err), "preset valid");

        TilerSettings s = TilerCore.DefaultSettings();
        Preset made;
        Dictionary<int, string> good = new Dictionary<int, string>();
        good[2] = "1, 1";
        good[4] = "2, 2";
        Check(TilerCore.AddPreset(s, "  My Preset  ", good, out made, out err), "add preset");
        Check(made != null && made.Id.StartsWith("custom_"), "custom id prefix");
        Eq(made.Name, "My Preset", "custom name trimmed");
        Eq(made.Rules.Count, 2, "custom rules count");
        Eq(made.Rules[0].Min, 2, "custom rule min 2");
        EqSeq(made.Rules[0].Stacks, new[] { 1, 1 }, "custom rule 2 stacks");
        Eq(made.Rules[1].Min, 4, "custom rule min 4");
        EqSeq(made.Rules[1].Stacks, new[] { 2, 2 }, "custom rule 4 stacks");

        Preset made2;
        Check(TilerCore.AddPreset(s, "My Preset 2", good, out made2, out err), "add second preset");
        Check(made.Id != made2.Id, "preset ids unique");
        Eq(s.Presets.Count, 4, "presets appended");
        Eq(TilerCore.PresetById(s, made.Id), made, "preset lookup");
        Check(TilerCore.PresetById(s, "nope") == null, "preset lookup missing");
        Check(TilerCore.PresetById(null, "x") == null, "preset lookup null settings");
    }

    // -- JSON --------------------------------------------------------------

    private static void TestJson()
    {
        object parsed = Json.Parse("{\"a\":1,\"b\":-2.5,\"c\":true,\"d\":null,\"e\":[1,2],\"f\":\"x\\n\\u0416\\\"\"}");
        Dictionary<string, object> d = (Dictionary<string, object>)parsed;
        Eq(d["a"], (object)1L, "json integer long");
        Eq(d["b"], (object)-2.5, "json float");
        Eq(d["c"], (object)true, "json true");
        Check(d.ContainsKey("d") && d["d"] == null, "json null");
        List<object> arr = (List<object>)d["e"];
        Eq(arr.Count, 2, "json array count");
        Eq(arr[1], (object)2L, "json array int");
        Eq((string)d["f"], "x\nЖ\"", "json escapes");
        Eq(Json.Stringify(parsed, false), "{\"a\":1,\"b\":-2.5,\"c\":true,\"d\":null,\"e\":[1,2],\"f\":\"x\\nЖ\\\"\"}", "json stringify compact");
        Check(Json.Stringify(new Dictionary<string, object>(), true) == "{}", "json stringify empty object");
        Check(Json.Stringify(new object[0], true) == "[]", "json stringify empty array");
        Check(Json.Stringify(double.NaN, false) == "null", "json NaN becomes null");

        object pretty = Json.Parse(Json.Stringify(new Dictionary<string, object> { { "k", "v" } }, true));
        Eq((string)((Dictionary<string, object>)pretty)["k"], "v", "json pretty roundtrip");

        Throws<FormatException>(delegate { Json.Parse(""); }, "json empty");
        Throws<FormatException>(delegate { Json.Parse("{"); }, "json open brace");
        Throws<FormatException>(delegate { Json.Parse("{\"a\":}"); }, "json missing value");
        Throws<FormatException>(delegate { Json.Parse("{\"a\":1,}"); }, "json trailing comma object");
        Throws<FormatException>(delegate { Json.Parse("[1,]"); }, "json trailing comma array");
        Throws<FormatException>(delegate { Json.Parse("nul"); }, "json bad literal");
        Throws<FormatException>(delegate { Json.Parse("true false"); }, "json trailing text");
        Throws<FormatException>(delegate { Json.Parse("\"abc"); }, "json unterminated string");
        Throws<FormatException>(delegate { Json.Parse("{\"a\": \"\\u12\"}"); }, "json bad unicode escape");
    }

    // -- settings file -----------------------------------------------------

    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "cctv-tiler-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void Write(string path, string text)
    {
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    private static string Read(string path)
    {
        return File.ReadAllText(path, Encoding.UTF8);
    }

    private static void TestSettingsIo()
    {
        string dir = TempDir();
        try
        {
            string missing = Path.Combine(dir, "nested", "settings.json");
            TilerSettings loaded;
            string err;
            bool corrupt;
            Check(TilerCore.TryLoadSettings(missing, out loaded, out err, out corrupt), "missing file loads defaults");
            Check(!corrupt, "missing file not corrupt");
            Check(loaded.Enabled && loaded.Fit && loaded.PresetId == "cctv_auto", "missing file default values");
            Check(!File.Exists(missing), "loader does not create file");
            Check(!Directory.Exists(Path.GetDirectoryName(missing)), "loader does not create directory");

            TilerSettings d = TilerCore.DefaultSettings();
            TilerCore.SaveSettings(missing, d);
            Check(File.Exists(missing), "save creates parent dirs and file");
            Check(!File.Exists(missing + ".tmp"), "save leaves no temp file");
            Check(Read(missing).Contains("\"cctv_auto\""), "saved JSON mentions preset");
            Check(TilerCore.TryLoadSettings(missing, out loaded, out err, out corrupt), "save then load");
            Check(!corrupt && loaded.PresetId == "cctv_auto" && loaded.Presets.Count == 2, "default roundtrip");

            // Round-trip mutated settings with unicode, spans and exclusions.
            TilerSettings s = TilerCore.DefaultSettings();
            s.Enabled = false;
            s.Fit = false;
            s.SingleWindowMode = "fill";
            Preset custom;
            Dictionary<int, string> rows = new Dictionary<int, string>();
            rows[2] = "1, 1";
            rows[5] = "1, 2, 2";
            Check(TilerCore.AddPreset(s, "Кастом ✓", rows, out custom, out err), "add custom for save");
            s.PresetId = custom.Id;
            Preset spanned = new Preset();
            spanned.Id = "spanned";
            spanned.Name = "Spanned";
            Rule sr = new Rule();
            sr.Min = 2;
            sr.Stacks = new[] { 1, 2 };
            sr.Spans = new[] { 3, 1 };
            spanned.Rules.Add(sr);
            s.Presets.Add(spanned);
            Check(TilerCore.AddExclusion(s, "title", "Банк — O'zbekcha", out err), "add unicode exclusion");
            string path = Path.Combine(dir, "roundtrip.json");
            TilerCore.SaveSettings(path, s);

            TilerSettings back;
            Check(TilerCore.TryLoadSettings(path, out back, out err, out corrupt), "load mutated roundtrip");
            Check(!corrupt, "roundtrip not corrupt");
            Check(!back.Enabled && !back.Fit, "roundtrip booleans");
            Eq(back.SingleWindowMode, "fill", "roundtrip single mode");
            Eq(back.PresetId, custom.Id, "roundtrip preset id");
            Eq(back.Presets.Count, 4, "roundtrip presets count");
            Preset backCustom = TilerCore.PresetById(back, custom.Id);
            Check(backCustom != null, "roundtrip custom present");
            Eq(backCustom.Name, "Кастом ✓", "roundtrip unicode preset name");
            Eq(backCustom.Rules.Count, 2, "roundtrip custom rules");
            Eq(backCustom.Rules[1].Min, 5, "roundtrip custom min 5");
            EqSeq(backCustom.Rules[1].Stacks, new[] { 1, 2, 2 }, "roundtrip custom stacks");
            Check(backCustom.Rules[1].Spans == null, "roundtrip no spans when unused");
            Preset backSpanned = TilerCore.PresetById(back, "spanned");
            Check(backSpanned != null, "roundtrip spanned present");
            EqSeq(backSpanned.Rules[0].Spans, new[] { 3, 1 }, "roundtrip spans preserved");
            Eq(back.Exclusions.Count, 1, "roundtrip exclusions count");
            Eq(back.Exclusions[0].Match, "title", "roundtrip exclusion kind");
            Eq(back.Exclusions[0].Text, "Банк — O'zbekcha", "roundtrip unicode exclusion");

            // Saving over an existing file replaces it atomically and leaves no temp file.
            back.Fit = true;
            back.PresetId = TilerCore.EqualGridId;
            TilerCore.SaveSettings(path, back);
            Check(!File.Exists(path + ".tmp"), "overwrite leaves no temp file");
            TilerSettings again;
            Check(TilerCore.TryLoadSettings(path, out again, out err, out corrupt), "overwrite reloads");
            Check(!corrupt && again.Fit && again.PresetId == TilerCore.EqualGridId, "overwrite replaced values");
            Eq(again.Presets.Count, 4, "overwrite kept presets");
            Eq(again.Exclusions.Count, 1, "overwrite kept exclusions");

            // Corrupt files are reported and never modified.
            string[] badInputs = new[]
            {
                "{ broken",
                "",
                "[]",
                "{\"enabled\":\"yes\"}",
                "{\"fit\":1}",
                "{\"preset\":3}",
                "{\"singleWindowMode\":true}",
                "{\"presets\":5}",
                "{\"presets\":[{\"id\":\"x\",\"rules\":[]}]} trailing",
                "{\"exclusions\":{}}",
                "{{\"a\":1}}"
            };
            for (int i = 0; i < badInputs.Length; i++)
            {
                string badPath = Path.Combine(dir, "bad-" + i + ".json");
                Write(badPath, badInputs[i]);
                TilerSettings ignored;
                string badErr;
                bool badCorrupt;
                bool ok = TilerCore.TryLoadSettings(badPath, out ignored, out badErr, out badCorrupt);
                Check(!ok, "corrupt rejected #" + i + " [" + badInputs[i] + "]");
                Check(badCorrupt, "corrupt flag #" + i);
                Check(!string.IsNullOrEmpty(badErr), "corrupt error text #" + i);
                Check(Read(badPath) == badInputs[i], "corrupt file untouched #" + i);
                Check(!File.Exists(badPath + ".tmp"), "no temp beside corrupt #" + i);
            }

            // A partial valid file gets defaults for missing fields.
            string partialPath = Path.Combine(dir, "partial.json");
            Write(partialPath, "{\"fit\":false}");
            TilerSettings partial;
            Check(TilerCore.TryLoadSettings(partialPath, out partial, out err, out corrupt), "partial valid file");
            Check(!corrupt, "partial not corrupt");
            Check(partial.Enabled, "partial default enabled");
            Check(!partial.Fit, "partial stored fit");
            Eq(partial.PresetId, "cctv_auto", "partial default preset");
            Eq(partial.Presets.Count, 2, "partial default presets");

            // Missing built-in equal grid is added; unknown active preset falls back.
            string gridPath = Path.Combine(dir, "nogrid.json");
            Write(gridPath, "{\"preset\":\"nope\",\"presets\":[{\"id\":\"custom\",\"name\":\"C\",\"rules\":[{\"min\":2,\"stacks\":[1,1]}]}]}");
            TilerSettings gridLoaded;
            Check(TilerCore.TryLoadSettings(gridPath, out gridLoaded, out err, out corrupt), "custom-only file loads");
            Check(TilerCore.PresetById(gridLoaded, TilerCore.EqualGridId) != null, "equal grid added on load");
            Eq(gridLoaded.PresetId, TilerCore.EqualGridId, "unknown preset falls back equal grid");

            string cctvPath = Path.Combine(dir, "fallback-cctv.json");
            Write(cctvPath, "{\"preset\":\"nope\",\"presets\":[{\"id\":\"cctv_auto\",\"name\":\"C\",\"rules\":[{\"min\":2,\"stacks\":[1,1]}]}]}");
            TilerSettings cctvLoaded;
            Check(TilerCore.TryLoadSettings(cctvPath, out cctvLoaded, out err, out corrupt), "cctv-only file loads");
            Eq(cctvLoaded.PresetId, TilerCore.CctvAutoId, "unknown preset falls back cctv_auto when present");
            Check(TilerCore.PresetById(cctvLoaded, TilerCore.EqualGridId) != null, "equal grid added with cctv present");

            // Malformed preset rules are skipped/clamped instead of throwing.
            string weirdPath = Path.Combine(dir, "weird.json");
            Write(weirdPath, "{\"preset\":\"weird\",\"presets\":[{\"id\":\"weird\",\"name\":\"W\",\"rules\":[" +
                "{\"min\":2,\"stacks\":[1,\"x\"]}," +
                "{\"min\":2,\"stacks\":[0,9]}," +
                "{\"min\":\"3\",\"stacks\":[1,1]}," +
                "{\"min\":4,\"stacks\":[1,2],\"spans\":[3,0]}," +
                "{\"min\":5,\"stacks\":[]}]}]}");
            TilerSettings weird;
            Check(TilerCore.TryLoadSettings(weirdPath, out weird, out err, out corrupt), "weird rules file loads");
            Preset wp = TilerCore.PresetById(weird, "weird");
            Check(wp != null, "weird preset present");
            Eq(wp.Rules.Count, 2, "weird valid rules kept");
            Eq(wp.Rules[0].Min, 2, "weird clamped stacks min");
            EqSeq(wp.Rules[0].Stacks, new[] { 1, 4 }, "weird stacks clamped");
            Check(wp.Rules[1].Min == 4 && wp.Rules[1].Spans == null, "weird invalid spans dropped");
            Eq(weird.PresetId, "weird", "weird preset selected");

            // Missing singleWindowMode defaults to center; unknown value behaves as leave.
            string modePath = Path.Combine(dir, "mode.json");
            Write(modePath, "{\"singleWindowMode\":\"bogus\"}");
            TilerSettings modeLoaded;
            Check(TilerCore.TryLoadSettings(modePath, out modeLoaded, out err, out corrupt), "bogus mode loads");
            Eq(modeLoaded.SingleWindowMode, "bogus", "bogus mode preserved on read");
            Eq(TilerCore.Slots(modeLoaded, Work(1000, 1000), 1).Count, 0, "bogus mode leaves lone window");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    // -- localisation ------------------------------------------------------

    private static string ResourceText(string name)
    {
        Assembly asm = typeof(L).Assembly;
        using (Stream s = asm.GetManifestResourceStream(name))
        {
            if (s == null) return null;
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd();
        }
    }

    private static void TestLocalization()
    {
        Eq(L.Language, "uz", "language from LANGUAGE env");
        Eq(L.T("Fit into tiles"), "Kafel ichiga sig'dirish", "uz fit label");
        Eq(L.T("Open CCTV Tiler"), "CCTV Tiler'ni ochish", "uz open tray");
        Eq(L.T("Exit"), "Chiqish", "uz exit");
        Eq(L.T("Preset settings are corrupt; they were not changed."), "Preset sozlamalari buzilgan; ular o'zgartirilmadi.", "uz corrupt preset");
        Eq(L.F("%d windows → %s", 3, "1 + 2"), "3 oyna → 1 + 2", "uz printf two args");
        Eq(L.F("Could not read the settings file: %s", "x"), "Sozlamalar faylini o'qib bo'lmadi: x", "uz new msgid printf");
        Eq(L.T("no-such-msgid"), "no-such-msgid", "missing msgid falls back to source");
        Eq(L.T(null), "", "null msgid empty");
        Eq(L.F("100%% %s", "ok"), "100% ok", "literal percent escape");

        string uzText = ResourceText("cctv-tiler.uz.po");
        string ruText = ResourceText("cctv-tiler.ru.po");
        Check(uzText != null, "uz catalog embedded");
        Check(ruText != null, "ru catalog embedded");
        if (uzText != null && ruText != null)
        {
            Dictionary<string, string> uz = L.ParsePo(uzText);
            Dictionary<string, string> ru = L.ParsePo(ruText);
            Check(uz.Count > 50 && ru.Count > 50, "catalogs parsed");
            Check(new HashSet<string>(uz.Keys).SetEquals(ru.Keys), "ru and uz have same msgids");
            Check(uz.ContainsKey("Open CCTV Tiler") && ru["Open CCTV Tiler"] == "Открыть CCTV Tiler", "ru tray open");
            Check(ru.ContainsKey("Settings file is corrupt; it was not changed: %s"), "ru new corrupt string");
            Check(!uz.ContainsKey(""), "header entry not stored as msgid");
            Check(ru["%d windows → %s"] == "%d окон → %s", "ru plural printf");
            string fitMsg = "Fit ON shows a live preview of each window scaled into its tile. Click a preview to use that window.";
            Check(uz.ContainsKey(fitMsg), "uz fit preview note");
            Check(ru.ContainsKey(fitMsg), "ru fit preview note");
            Check(ru["Each row needs numbers from 1 to 4, e.g. 2, 2 (at most 20 columns)."]
                == "В каждой строке нужны числа от 1 до 4, например 2, 2 (не более 20 столбцов).", "ru multiline msgstr");
        }

        string sample =
            "msgid \"\"\nmsgstr \"\"\n\"Language: xx\\n\"\n\n" +
            "# comment\nmsgid \"Hello\"\nmsgstr \"Привет\"\n\n" +
            "msgid \"Multi\"\nmsgstr \"\"\n\"Line one \"\n\"Line two\\n\"\n\n" +
            "msgid \"Esc\"\nmsgstr \"a\\tb \\\"c\\\" \\\\ d\"\n\n" +
            "msgid \"No translation\"\nmsgstr \"\"\n\n" +
            "msgid \"Hello\"\nmsgstr \"Second\"\n";
        Dictionary<string, string> parsed = L.ParsePo(sample);
        Eq(parsed["Hello"], "Привет", "po simple entry; first duplicate wins");
        Eq(parsed["Multi"], "Line one Line two\n", "po multiline msgstr");
        Eq(parsed["Esc"], "a\tb \"c\" \\ d", "po escapes");
        Check(!parsed.ContainsKey("No translation"), "po empty msgstr skipped");
        Check(!parsed.ContainsKey(""), "po header skipped");
    }
}
