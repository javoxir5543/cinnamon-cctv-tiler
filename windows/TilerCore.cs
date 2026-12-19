/*
 * CctvTiler for Windows — pure model: presets, layout geometry, fit-to-tile
 * maths, exclusions, settings JSON. No WinForms or Win32 imports here, so
 * the same rules are covered by the Linux-run test project.
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CctvTiler
{
    public struct IntRect
    {
        public int X, Y, W, H;

        public IntRect(int x, int y, int w, int h)
        {
            X = x; Y = y; W = w; H = h;
        }

        public int Right { get { return X + W; } }
        public int Bottom { get { return Y + H; } }

        public bool SameAs(IntRect other, int tolerance)
        {
            return Math.Abs(X - other.X) <= tolerance
                && Math.Abs(Y - other.Y) <= tolerance
                && Math.Abs(W - other.W) <= tolerance
                && Math.Abs(H - other.H) <= tolerance;
        }

        public override string ToString()
        {
            return X + "," + Y + " " + W + "x" + H;
        }
    }

    public class Rule
    {
        public int Min;
        public int[] Stacks;
        public int[] Spans;
    }

    public class Preset
    {
        public string Id;
        public string Name;
        public List<Rule> Rules = new List<Rule>();
    }

    public class Exclusion
    {
        public string Match;
        public string Text;
    }

    public class TilerSettings
    {
        public bool Enabled;
        public bool Fit;
        public string PresetId;
        public string SingleWindowMode;
        public List<Preset> Presets = new List<Preset>();
        public List<Exclusion> Exclusions = new List<Exclusion>();
    }

    public class WindowIdentity
    {
        public string ClassName;
        public string ProcessName;
        public string AppId;
        public string Title;
    }

    public static class TilerCore
    {
        public const int MaxStack = 4;
        public const int MaxColumns = 20;
        public const double SingleCenterWidth = 0.5562;
        public const double SingleCenterHeight = 0.9;
        public const string EqualGridId = "equal_grid";
        public const string CctvAutoId = "cctv_auto";

        // -- defaults ------------------------------------------------------

        public static Preset EqualGridPreset()
        {
            Preset p = new Preset();
            p.Id = EqualGridId;
            p.Name = "Equal grid (4/6/8)";
            p.Rules.Add(MakeRule(2, new int[] { 1, 1 }, null));
            p.Rules.Add(MakeRule(3, new int[] { 1, 2 }, null));
            p.Rules.Add(MakeRule(4, new int[] { 2, 2 }, null));
            p.Rules.Add(MakeRule(5, new int[] { 1, 4 }, null));
            p.Rules.Add(MakeRule(6, new int[] { 3, 3 }, null));
            p.Rules.Add(MakeRule(7, new int[] { 1, 6 }, null));
            p.Rules.Add(MakeRule(8, new int[] { 4, 4 }, null));
            p.Rules.Add(MakeRule(9, new int[] { 4, 5 }, null));
            return p;
        }

        public static Preset CctvAutoPreset()
        {
            // Same master-and-slaves preset the user has on the Cinnamon laptop.
            Preset p = new Preset();
            p.Id = CctvAutoId;
            p.Name = "CCTV auto: 1 master + slaves";
            p.Rules.Add(MakeRule(2, new int[] { 1, 1 }, new int[] { 10, 10 }));
            p.Rules.Add(MakeRule(3, new int[] { 1, 2 }, new int[] { 12, 8 }));
            p.Rules.Add(MakeRule(4, new int[] { 1, 3 }, new int[] { 10, 10 }));
            p.Rules.Add(MakeRule(5, new int[] { 1, 2, 2 }, new int[] { 10, 5, 5 }));
            p.Rules.Add(MakeRule(6, new int[] { 1, 3, 2 }, new int[] { 10, 5, 5 }));
            p.Rules.Add(MakeRule(7, new int[] { 1, 3, 3 }, new int[] { 10, 5, 5 }));
            p.Rules.Add(MakeRule(8, new int[] { 1, 4, 3 }, new int[] { 12, 4, 4 }));
            p.Rules.Add(MakeRule(9, new int[] { 1, 4, 4 }, new int[] { 12, 4, 4 }));
            return p;
        }

        private static Rule MakeRule(int min, int[] stacks, int[] spans)
        {
            Rule r = new Rule();
            r.Min = min;
            r.Stacks = stacks;
            r.Spans = spans;
            return r;
        }

        public static TilerSettings DefaultSettings()
        {
            TilerSettings s = new TilerSettings();
            s.Enabled = true;
            s.Fit = true;
            s.PresetId = CctvAutoId;
            s.SingleWindowMode = "center";
            s.Presets.Add(CctvAutoPreset());
            s.Presets.Add(EqualGridPreset());
            return s;
        }

        public static string NormalizeSingleMode(string raw)
        {
            return (raw == "fill" || raw == "center") ? raw : "leave";
        }

        // -- presets -------------------------------------------------------

        public static Preset PresetById(TilerSettings s, string id)
        {
            if (s == null || s.Presets == null) return null;
            for (int i = 0; i < s.Presets.Count; i++)
            {
                if (s.Presets[i] != null && s.Presets[i].Id == id) return s.Presets[i];
            }
            return null;
        }

        public static Preset ActivePreset(TilerSettings s)
        {
            Preset p = s == null ? null : PresetById(s, s.PresetId);
            if (p != null) return p;
            p = s == null ? null : PresetById(s, EqualGridId);
            if (p != null) return p;
            if (s != null && s.Presets != null && s.Presets.Count > 0) return s.Presets[0];
            return null;
        }

        public static int[] FillStacks(int[] stacks, int n)
        {
            List<int> outp = new List<int>();
            if (stacks != null)
            {
                int take = Math.Min(stacks.Length, MaxColumns);
                for (int i = 0; i < take; i++)
                {
                    int v = stacks[i];
                    outp.Add(v >= 1 ? Math.Min(v, MaxStack) : 1);
                }
            }
            if (n < 1 || outp.Count == 0) return outp.ToArray();
            if (n < outp.Count)
            {
                int[] trimmed = new int[n];
                for (int i = 0; i < n; i++) trimmed[i] = 1;
                return trimmed;
            }
            int total = 0;
            for (int i = 0; i < outp.Count; i++) total += outp[i];
            if (n >= total)
            {
                outp[outp.Count - 1] += n - total;
                return outp.ToArray();
            }
            while (total > n)
            {
                int hi = 0;
                for (int c = 1; c < outp.Count; c++)
                {
                    if (outp[c] >= outp[hi]) hi = c;
                }
                outp[hi]--;
                total--;
            }
            return outp.ToArray();
        }

        public static Rule PickRule(List<Rule> rules, int n)
        {
            Rule match = null;
            if (rules == null) return null;
            for (int i = 0; i < rules.Count; i++)
            {
                Rule r = rules[i];
                if (r != null && n >= r.Min) match = r;
            }
            return match;
        }

        public static int[] ValidSpans(Rule rule, int shapeLength)
        {
            if (rule == null || rule.Spans == null || rule.Stacks == null) return null;
            if (rule.Spans.Length != rule.Stacks.Length || rule.Spans.Length < shapeLength) return null;
            for (int i = 0; i < rule.Spans.Length; i++)
            {
                if (rule.Spans[i] <= 0) return null;
            }
            int[] result = new int[shapeLength];
            Array.Copy(rule.Spans, result, shapeLength);
            return result;
        }

        public static List<Preset> PresetsWithBuiltin(TilerSettings s)
        {
            List<Preset> list = new List<Preset>();
            if (s.Presets != null) list.AddRange(s.Presets);
            if (PresetById(s, EqualGridId) == null) list.Add(EqualGridPreset());
            return list;
        }

        public static List<KeyValuePair<int, string>> PresetSummary(Preset preset)
        {
            List<KeyValuePair<int, string>> rows = new List<KeyValuePair<int, string>>();
            if (preset == null || preset.Rules == null) return rows;
            foreach (Rule rule in preset.Rules)
            {
                if (rule == null || rule.Stacks == null || rule.Stacks.Length == 0) continue;
                string shape = string.Join(" + ", rule.Stacks.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray());
                rows.Add(new KeyValuePair<int, string>(rule.Min, shape));
            }
            rows.Sort(delegate(KeyValuePair<int, string> a, KeyValuePair<int, string> b) { return a.Key.CompareTo(b.Key); });
            return rows;
        }

        public static bool ParseStacks(string text, out int[] stacks, out string errorCode)
        {
            stacks = null;
            errorCode = null;
            string trimmed = (text ?? "").Trim();
            string[] tokens = Regex.Split(trimmed, @"[\s,;]+")
                .Where(t => t.Length > 0).ToArray();
            if (tokens.Length == 0) { errorCode = "empty"; return false; }
            if (tokens.Length > MaxColumns) { errorCode = "columns"; return false; }
            int[] values = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i];
                for (int j = 0; j < t.Length; j++)
                {
                    if (t[j] < '0' || t[j] > '9') { errorCode = "number"; return false; }
                }
                int v;
                if (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out v))
                {
                    errorCode = "number"; return false;
                }
                if (v < 1 || v > MaxStack) { errorCode = "number"; return false; }
                values[i] = v;
            }
            stacks = values;
            return true;
        }

        public static bool ValidateNewPreset(string name, Dictionary<int, string> ruleTexts, out string errorCode)
        {
            errorCode = null;
            if (string.IsNullOrWhiteSpace(name)) { errorCode = "name"; return false; }
            List<Rule> rules = new List<Rule>();
            for (int count = 2; count <= 9; count++)
            {
                string raw = null;
                if (ruleTexts != null) ruleTexts.TryGetValue(count, out raw);
                if (string.IsNullOrWhiteSpace(raw)) continue;
                int[] stacks;
                string err;
                if (!ParseStacks(raw, out stacks, out err)) { errorCode = "row"; return false; }
                rules.Add(MakeRule(count, stacks, null));
            }
            if (rules.Count == 0 || rules[0].Min != 2) { errorCode = "rules"; return false; }
            return true;
        }

        public static bool AddPreset(TilerSettings s, string name, Dictionary<int, string> ruleTexts, out Preset preset, out string errorCode)
        {
            preset = null;
            if (!ValidateNewPreset(name, ruleTexts, out errorCode)) return false;
            if (s.Presets == null) s.Presets = new List<Preset>();
            HashSet<string> existing = new HashSet<string>();
            foreach (Preset p in s.Presets)
            {
                if (p != null && p.Id != null) existing.Add(p.Id);
            }
            string baseId = "custom_" + ((long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
            string pid = baseId;
            int suffix = 1;
            while (existing.Contains(pid))
            {
                pid = baseId + "_" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }
            Preset created = new Preset();
            created.Id = pid;
            created.Name = name.Trim();
            for (int count = 2; count <= 9; count++)
            {
                string raw = null;
                if (!ruleTexts.TryGetValue(count, out raw) || string.IsNullOrWhiteSpace(raw)) continue;
                int[] stacks;
                string ignored;
                ParseStacks(raw, out stacks, out ignored);
                created.Rules.Add(MakeRule(count, stacks, null));
            }
            s.Presets.Add(created);
            preset = created;
            return true;
        }

        // -- layout geometry ----------------------------------------------

        private static int RoundHalfUp(double v)
        {
            return (int)Math.Floor(v + 0.5);
        }

        public static IntRect SingleCenterRect(IntRect area)
        {
            int w = Math.Max(1, RoundHalfUp(area.W * SingleCenterWidth));
            int h = Math.Max(1, RoundHalfUp(area.H * SingleCenterHeight));
            if (w > area.W) w = area.W;
            if (h > area.H) h = area.H;
            int x = area.X + (area.W - w) / 2;
            int y = area.Y + (area.H - h) / 2;
            return new IntRect(x, y, w, h);
        }

        public static List<IntRect> SplitCells(IntRect area, int[] shape, int[] weights)
        {
            List<IntRect> rects = new List<IntRect>();
            if (shape == null || shape.Length == 0 || area.W < 1 || area.H < 1) return rects;
            bool weighted = weights != null && weights.Length == shape.Length;
            int weightSum = 0;
            if (weighted)
            {
                for (int i = 0; i < weights.Length; i++)
                {
                    if (weights[i] <= 0) { weighted = false; break; }
                    weightSum += weights[i];
                }
                if (weightSum <= 0) weighted = false;
            }
            int cols = shape.Length;
            int[] xs = new int[cols + 1];
            xs[0] = area.X;
            double acc = 0;
            for (int i = 0; i < cols; i++)
            {
                if (weighted) acc += weights[i] / (double)weightSum;
                else acc += 1.0 / cols;
                int off;
                if (i == cols - 1) off = area.W;
                else off = Math.Max(xs[i] - area.X + 1, RoundHalfUp(area.W * acc));
                if (off > area.W) off = area.W;
                if (off < xs[i] - area.X) off = xs[i] - area.X;
                xs[i + 1] = area.X + off;
            }
            for (int c = 0; c < cols; c++)
            {
                int k = Math.Max(1, shape[c]);
                int colX = xs[c];
                int colW = Math.Max(1, xs[c + 1] - xs[c]);
                int prevOff = 0;
                for (int j = 0; j < k; j++)
                {
                    int nextOff;
                    if (j == k - 1) nextOff = area.H;
                    else nextOff = Math.Max(prevOff + 1, RoundHalfUp(area.H * (j + 1) / (double)k));
                    if (nextOff > area.H) nextOff = area.H;
                    if (nextOff < prevOff) nextOff = prevOff;
                    rects.Add(new IntRect(colX, area.Y + prevOff, colW, Math.Max(1, nextOff - prevOff)));
                    prevOff = nextOff;
                }
            }
            return rects;
        }

        public static List<IntRect> Slots(TilerSettings s, IntRect area, int count)
        {
            List<IntRect> slots = new List<IntRect>();
            if (count < 1 || area.W < 1 || area.H < 1) return slots;
            if (count == 1)
            {
                string mode = NormalizeSingleMode(s == null ? null : s.SingleWindowMode);
                if (mode == "leave") return slots;
                if (mode == "fill") { slots.Add(area); return slots; }
                slots.Add(SingleCenterRect(area));
                return slots;
            }
            Preset preset = ActivePreset(s);
            Rule rule = preset == null ? null : PickRule(preset.Rules, count);
            if (rule == null || rule.Stacks == null || rule.Stacks.Length == 0)
            {
                // A custom preset that somehow has no 2-window row falls back to
                // the built-in equal grid instead of leaving windows unplaced.
                Preset grid = EqualGridPreset();
                rule = PickRule(grid.Rules, count);
                if (rule == null) return slots;
            }
            int[] shape = FillStacks(rule.Stacks, count);
            int[] weights = ValidSpans(rule, shape.Length);
            return SplitCells(area, shape, weights);
        }

        public static IntRect FitRect(IntRect slot, IntRect area, bool fit)
        {
            if (!fit) return slot;
            if (slot.W < 1 || slot.H < 1 || area.W < 1 || area.H < 1) return slot;
            double scale = Math.Min(slot.W / (double)area.W, slot.H / (double)area.H);
            if (!(scale > 0) || double.IsInfinity(scale) || double.IsNaN(scale)) return slot;
            int vw = Math.Max(1, RoundHalfUp(area.W * scale));
            int vh = Math.Max(1, RoundHalfUp(area.H * scale));
            if (vw > slot.W) vw = slot.W;
            if (vh > slot.H) vh = slot.H;
            int vx = slot.X + (slot.W - vw) / 2;
            int vy = slot.Y + (slot.H - vh) / 2;
            return new IntRect(vx, vy, vw, vh);
        }

        /// <summary>Slot under the centre of a window frame, or -1 outside every slot.</summary>
        public static int SlotIndexAtCenter(List<IntRect> slots, IntRect frame)
        {
            if (frame.W < 1 || frame.H < 1) return -1;
            return SlotIndexAtPoint(slots, frame.X + frame.W / 2, frame.Y + frame.H / 2);
        }

        /// <summary>Slot containing a screen point, or -1 outside every slot.</summary>
        public static int SlotIndexAtPoint(List<IntRect> slots, int x, int y)
        {
            if (slots == null) return -1;
            for (int i = 0; i < slots.Count; i++)
            {
                IntRect slot = slots[i];
                if (x >= slot.X && x < slot.Right && y >= slot.Y && y < slot.Bottom)
                    return i;
            }
            return -1;
        }

        // -- exclusions ----------------------------------------------------

        public static List<Exclusion> CleanExclusions(IEnumerable<Exclusion> rows)
        {
            List<Exclusion> clean = new List<Exclusion>();
            if (rows == null) return clean;
            foreach (Exclusion row in rows)
            {
                if (row == null) continue;
                string kind = row.Match;
                string text = (row.Text ?? "").Trim();
                if ((kind == "class" || kind == "title" || kind == "app") && text.Length > 0)
                {
                    Exclusion e = new Exclusion();
                    e.Match = kind;
                    e.Text = text;
                    clean.Add(e);
                }
            }
            return clean;
        }

        private static bool MatchesProcess(WindowIdentity id, string lowerText)
        {
            if (id == null) return false;
            string proc = (id.ProcessName ?? "").ToLowerInvariant();
            if (proc.Length > 0)
            {
                string baseName = proc.EndsWith(".exe") ? proc.Substring(0, proc.Length - 4) : proc;
                if (lowerText == proc || lowerText == baseName || lowerText + ".exe" == proc) return true;
            }
            string app = (id.AppId ?? "").ToLowerInvariant();
            if (app.Length > 0 && lowerText == app) return true;
            return false;
        }

        public static bool MatchesExclusion(WindowIdentity id, Exclusion row)
        {
            if (id == null || row == null) return false;
            string text = (row.Text ?? "").Trim().ToLowerInvariant();
            if (text.Length == 0) return false;
            if (row.Match == "class")
            {
                if ((id.ClassName ?? "").ToLowerInvariant() == text) return true;
                return MatchesProcess(id, text);
            }
            if (row.Match == "title")
            {
                string title = (id.Title ?? "").ToLowerInvariant();
                return title.Length > 0 && title.IndexOf(text, StringComparison.Ordinal) >= 0;
            }
            if (row.Match == "app")
            {
                return MatchesProcess(id, text);
            }
            return false;
        }

        public static bool IsExcluded(WindowIdentity id, List<Exclusion> rows)
        {
            if (rows == null) return false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (MatchesExclusion(id, rows[i])) return true;
            }
            return false;
        }

        public static bool AddExclusion(TilerSettings s, string kind, string text, out string error)
        {
            error = null;
            text = (text ?? "").Trim();
            if (text.Length == 0) { error = "empty"; return false; }
            if (kind != "class" && kind != "title" && kind != "app") kind = "class";
            for (int i = 0; i < s.Exclusions.Count; i++)
            {
                Exclusion e = s.Exclusions[i];
                if (e != null && e.Match == kind && string.Equals(e.Text, text, StringComparison.OrdinalIgnoreCase))
                {
                    error = "duplicate"; return false;
                }
            }
            Exclusion row = new Exclusion();
            row.Match = kind;
            row.Text = text;
            s.Exclusions.Add(row);
            return true;
        }

        public static bool RemoveExclusion(TilerSettings s, Exclusion row)
        {
            if (s == null || row == null) return false;
            int before = s.Exclusions.Count;
            s.Exclusions.RemoveAll(delegate(Exclusion e)
            {
                return e != null && e.Match == row.Match && string.Equals(e.Text, row.Text, StringComparison.OrdinalIgnoreCase);
            });
            return s.Exclusions.Count < before;
        }

        // -- settings file -------------------------------------------------

        public static TilerSettings DefaultForMissingFile()
        {
            return DefaultSettings();
        }

        private static TilerSettings ParseSettingsObject(Dictionary<string, object> root, out string error)
        {
            error = null;
            TilerSettings s = new TilerSettings();
            TilerSettings d = DefaultSettings();
            object v;

            s.Enabled = d.Enabled;
            if (root.TryGetValue("enabled", out v))
            {
                if (!(v is bool)) { error = "enabled is not a boolean"; return null; }
                s.Enabled = (bool)v;
            }
            s.Fit = d.Fit;
            if (root.TryGetValue("fit", out v))
            {
                if (!(v is bool)) { error = "fit is not a boolean"; return null; }
                s.Fit = (bool)v;
            }
            s.PresetId = d.PresetId;
            if (root.TryGetValue("preset", out v))
            {
                if (!(v is string)) { error = "preset is not a string"; return null; }
                s.PresetId = (string)v;
            }
            s.SingleWindowMode = d.SingleWindowMode;
            if (root.TryGetValue("singleWindowMode", out v))
            {
                if (!(v is string)) { error = "singleWindowMode is not a string"; return null; }
                s.SingleWindowMode = (string)v;
            }

            if (root.TryGetValue("presets", out v))
            {
                List<object> list = v as List<object>;
                if (list == null) { error = "presets is not a list"; return null; }
                foreach (object item in list)
                {
                    Dictionary<string, object> pd = item as Dictionary<string, object>;
                    if (pd == null) continue;
                    object idv, namev, rulesv;
                    if (!pd.TryGetValue("id", out idv) || !(idv is string) || ((string)idv).Length == 0) continue;
                    Preset p = new Preset();
                    p.Id = (string)idv;
                    p.Name = pd.TryGetValue("name", out namev) && namev is string ? (string)namev : p.Id;
                    if (pd.TryGetValue("rules", out rulesv) && rulesv is List<object>)
                    {
                        foreach (object ro in (List<object>)rulesv)
                        {
                            Dictionary<string, object> rd = ro as Dictionary<string, object>;
                            if (rd == null) continue;
                            object minv, stacksv, spansv;
                            if (!rd.TryGetValue("min", out minv)) continue;
                            int min = ToInt(minv, int.MinValue);
                            if (min == int.MinValue) continue;
                            if (!rd.TryGetValue("stacks", out stacksv) || !(stacksv is List<object>)) continue;
                            List<object> sl = (List<object>)stacksv;
                            if (sl.Count > MaxColumns) sl = sl.Take(MaxColumns).ToList();
                            List<int> stacks = new List<int>();
                            bool bad = false;
                            foreach (object so in sl)
                            {
                                int sv = ToInt(so, -1);
                                if (sv == -1) { bad = true; break; }
                                stacks.Add(Math.Max(1, Math.Min(sv, MaxStack)));
                            }
                            if (bad || stacks.Count == 0) continue;
                            Rule r = new Rule();
                            r.Min = min;
                            r.Stacks = stacks.ToArray();
                            if (rd.TryGetValue("spans", out spansv) && spansv is List<object>)
                            {
                                List<object> wl = (List<object>)spansv;
                                if (wl.Count == r.Stacks.Length)
                                {
                                    List<int> spans = new List<int>();
                                    bool ok = true;
                                    foreach (object wo in wl)
                                    {
                                        int wv = ToInt(wo, -1);
                                        if (wv <= 0) { ok = false; break; }
                                        spans.Add(wv);
                                    }
                                    if (ok) r.Spans = spans.ToArray();
                                }
                            }
                            p.Rules.Add(r);
                        }
                    }
                    s.Presets.Add(p);
                }
            }
            else
            {
                s.Presets.Add(CctvAutoPreset());
                s.Presets.Add(EqualGridPreset());
            }

            if (root.TryGetValue("exclusions", out v))
            {
                List<object> list = v as List<object>;
                if (list == null) { error = "exclusions is not a list"; return null; }
                foreach (object item in list)
                {
                    Dictionary<string, object> ed = item as Dictionary<string, object>;
                    if (ed == null) continue;
                    object mv, tv;
                    if (!ed.TryGetValue("match", out mv) || !(mv is string)) continue;
                    if (!ed.TryGetValue("text", out tv) || !(tv is string)) continue;
                    Exclusion e = new Exclusion();
                    e.Match = (string)mv;
                    e.Text = (string)tv;
                    s.Exclusions.Add(e);
                }
            }

            if (PresetById(s, EqualGridId) == null) s.Presets.Add(EqualGridPreset());
            s.Exclusions = CleanExclusions(s.Exclusions);
            if (PresetById(s, s.PresetId) == null)
            {
                if (PresetById(s, CctvAutoId) != null) s.PresetId = CctvAutoId;
                else if (PresetById(s, EqualGridId) != null) s.PresetId = EqualGridId;
                else s.PresetId = s.Presets.Count > 0 ? s.Presets[0].Id : CctvAutoId;
            }
            return s;
        }

        private static int ToInt(object v, int fallback)
        {
            if (v is long)
            {
                long l = (long)v;
                if (l < int.MinValue || l > int.MaxValue) return fallback;
                return (int)l;
            }
            if (v is double)
            {
                double d = (double)v;
                if (double.IsNaN(d) || double.IsInfinity(d) || d < int.MinValue || d > int.MaxValue) return fallback;
                return (int)d;
            }
            return fallback;
        }

        /// <summary>
        /// Loads settings. A missing file returns defaults. A corrupt file is
        /// never overwritten: return false with corrupt=true and the error text.
        /// </summary>
        public static bool TryLoadSettings(string path, out TilerSettings settings, out string error, out bool corrupt)
        {
            settings = null;
            error = null;
            corrupt = false;
            try
            {
                if (!File.Exists(path))
                {
                    settings = DefaultSettings();
                    return true;
                }
                string text = File.ReadAllText(path, Encoding.UTF8);
                object parsed;
                try
                {
                    parsed = Json.Parse(text);
                }
                catch (Exception ex)
                {
                    corrupt = true;
                    error = ex.Message;
                    return false;
                }
                Dictionary<string, object> root = parsed as Dictionary<string, object>;
                if (root == null)
                {
                    corrupt = true;
                    error = "The settings file must contain a JSON object.";
                    return false;
                }
                string parseError;
                settings = ParseSettingsObject(root, out parseError);
                if (settings == null)
                {
                    corrupt = true;
                    error = parseError ?? "Invalid settings.";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                corrupt = true;
                error = ex.Message;
                return false;
            }
        }

        private static Dictionary<string, object> ToJsonObject(TilerSettings s)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["version"] = 1L;
            root["enabled"] = s.Enabled;
            root["fit"] = s.Fit;
            root["preset"] = s.PresetId ?? "";
            root["singleWindowMode"] = s.SingleWindowMode ?? "center";
            List<object> presets = new List<object>();
            foreach (Preset p in s.Presets)
            {
                if (p == null) continue;
                Dictionary<string, object> pd = new Dictionary<string, object>();
                pd["id"] = p.Id ?? "";
                pd["name"] = p.Name ?? "";
                List<object> rules = new List<object>();
                foreach (Rule r in p.Rules)
                {
                    if (r == null) continue;
                    Dictionary<string, object> rd = new Dictionary<string, object>();
                    rd["min"] = (long)r.Min;
                    List<object> stacks = new List<object>();
                    if (r.Stacks != null)
                    {
                        foreach (int v in r.Stacks) stacks.Add((long)v);
                    }
                    rd["stacks"] = stacks;
                    if (r.Spans != null && r.Stacks != null && r.Spans.Length == r.Stacks.Length)
                    {
                        List<object> spans = new List<object>();
                        foreach (int v in r.Spans) spans.Add((long)v);
                        rd["spans"] = spans;
                    }
                    rules.Add(rd);
                }
                pd["rules"] = rules;
                presets.Add(pd);
            }
            root["presets"] = presets;
            List<object> exclusions = new List<object>();
            foreach (Exclusion e in s.Exclusions)
            {
                if (e == null) continue;
                Dictionary<string, object> ed = new Dictionary<string, object>();
                ed["match"] = e.Match ?? "class";
                ed["text"] = e.Text ?? "";
                exclusions.Add(ed);
            }
            root["exclusions"] = exclusions;
            return root;
        }

        public static void SaveSettings(string path, TilerSettings s)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string json = Json.Stringify(ToJsonObject(s), true) + "\n";
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, null);
                }
                catch
                {
                    try
                    {
                        File.Copy(tmp, path, true);
                    }
                    finally
                    {
                        try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    }
                }
            }
            else
            {
                File.Move(tmp, path);
            }
        }
    }

    /// <summary>Small dependency-free JSON reader/writer for the settings file.</summary>
    public static class Json
    {
        private class Parser
        {
            private readonly string _s;
            private int _i;

            public Parser(string s) { _s = s; _i = 0; }

            public object ParseRoot()
            {
                SkipWs();
                object v = ParseValue();
                SkipWs();
                if (_i != _s.Length) throw new FormatException("Unexpected text after JSON value.");
                return v;
            }

            private void SkipWs()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            private object ParseValue()
            {
                SkipWs();
                if (_i >= _s.Length) throw new FormatException("Unexpected end of JSON.");
                char c = _s[_i];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') { Expect("true"); return true; }
                if (c == 'f') { Expect("false"); return false; }
                if (c == 'n') { Expect("null"); return null; }
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                throw new FormatException("Unexpected character in JSON.");
            }

            private void Expect(string word)
            {
                if (_i + word.Length > _s.Length || string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0)
                    throw new FormatException("Invalid JSON literal.");
                _i += word.Length;
            }

            private Dictionary<string, object> ParseObject()
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                _i++;
                SkipWs();
                if (_i < _s.Length && _s[_i] == '}') { _i++; return d; }
                while (true)
                {
                    SkipWs();
                    if (_i >= _s.Length || _s[_i] != '"') throw new FormatException("Expected object key.");
                    string key = ParseString();
                    SkipWs();
                    if (_i >= _s.Length || _s[_i] != ':') throw new FormatException("Expected ':'.");
                    _i++;
                    d[key] = ParseValue();
                    SkipWs();
                    if (_i >= _s.Length) throw new FormatException("Unterminated object.");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return d; }
                    throw new FormatException("Expected ',' or '}'.");
                }
            }

            private List<object> ParseArray()
            {
                List<object> list = new List<object>();
                _i++;
                SkipWs();
                if (_i < _s.Length && _s[_i] == ']') { _i++; return list; }
                while (true)
                {
                    list.Add(ParseValue());
                    SkipWs();
                    if (_i >= _s.Length) throw new FormatException("Unterminated array.");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return list; }
                    throw new FormatException("Expected ',' or ']'.");
                }
            }

            private string ParseString()
            {
                StringBuilder sb = new StringBuilder();
                _i++;
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\')
                    {
                        if (_i >= _s.Length) throw new FormatException("Unterminated escape.");
                        char e = _s[_i++];
                        switch (e)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_i + 4 > _s.Length) throw new FormatException("Bad unicode escape.");
                                int code;
                                if (!int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                    throw new FormatException("Bad unicode escape.");
                                sb.Append((char)code);
                                _i += 4;
                                break;
                            default: throw new FormatException("Bad escape.");
                        }
                    }
                    else if (c < 0x20)
                    {
                        throw new FormatException("Control character in string.");
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                throw new FormatException("Unterminated string.");
            }

            private object ParseNumber()
            {
                int start = _i;
                if (_s[_i] == '-') _i++;
                while (_i < _s.Length && _s[_i] >= '0' && _s[_i] <= '9') _i++;
                bool isFloat = false;
                if (_i < _s.Length && _s[_i] == '.')
                {
                    isFloat = true; _i++;
                    while (_i < _s.Length && _s[_i] >= '0' && _s[_i] <= '9') _i++;
                }
                if (_i < _s.Length && (_s[_i] == 'e' || _s[_i] == 'E'))
                {
                    isFloat = true; _i++;
                    if (_i < _s.Length && (_s[_i] == '+' || _s[_i] == '-')) _i++;
                    while (_i < _s.Length && _s[_i] >= '0' && _s[_i] <= '9') _i++;
                }
                string token = _s.Substring(start, _i - start);
                if (token == "-" || token.Length == 0) throw new FormatException("Bad number.");
                if (isFloat)
                {
                    double d;
                    if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw new FormatException("Bad number.");
                    return d;
                }
                long l;
                if (!long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out l)) throw new FormatException("Bad number.");
                return l;
            }
        }

        public static object Parse(string text)
        {
            return new Parser(text ?? "").ParseRoot();
        }

        private static void EscapeString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        private static void WriteValue(StringBuilder sb, object value, bool pretty, int depth)
        {
            if (value == null) { sb.Append("null"); return; }
            if (value is string) { EscapeString(sb, (string)value); return; }
            if (value is bool) { sb.Append((bool)value ? "true" : "false"); return; }
            if (value is int) { sb.Append(((int)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (value is long) { sb.Append(((long)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (value is double)
            {
                double d = (double)value;
                if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append("null");
                else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            IDictionary<string, object> dict = value as IDictionary<string, object>;
            if (dict != null)
            {
                sb.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> kv in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    if (pretty) { sb.Append('\n'); Indent(sb, depth + 1); }
                    EscapeString(sb, kv.Key);
                    sb.Append(pretty ? ": " : ":");
                    WriteValue(sb, kv.Value, pretty, depth + 1);
                }
                if (pretty && dict.Count > 0) { sb.Append('\n'); Indent(sb, depth); }
                sb.Append('}');
                return;
            }
            System.Collections.IEnumerable seq = value as System.Collections.IEnumerable;
            if (seq != null)
            {
                sb.Append('[');
                bool first = true;
                foreach (object item in seq)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    if (pretty) { sb.Append('\n'); Indent(sb, depth + 1); }
                    WriteValue(sb, item, pretty, depth + 1);
                }
                if (pretty && !first) { sb.Append('\n'); Indent(sb, depth); }
                sb.Append(']');
                return;
            }
            EscapeString(sb, value.ToString());
        }

        private static void Indent(StringBuilder sb, int depth)
        {
            sb.Append(' ', depth * 2);
        }

        public static string Stringify(object value, bool pretty)
        {
            StringBuilder sb = new StringBuilder();
            WriteValue(sb, value, pretty, 0);
            return sb.ToString();
        }
    }
}
