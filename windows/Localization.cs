/*
 * Tiny gettext-style localisation for the Windows port. The .po catalogues
 * from the repository are embedded into CctvTiler.exe, so no runtime files
 * or gettext DLLs are needed. English is the source text (msgid).
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace CctvTiler
{
    public static class L
    {
        private static readonly Dictionary<string, string> _strings = LoadCatalog();
        private static readonly string _lang = DetectLanguage();

        public static string Language { get { return _lang; } }

        private static string DetectLanguage()
        {
            string[] vars = new string[] { "LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG" };
            foreach (string name in vars)
            {
                string raw = Environment.GetEnvironmentVariable(name);
                if (string.IsNullOrEmpty(raw)) continue;
                string[] parts = raw.Split(':');
                foreach (string part in parts)
                {
                    string code = part.Trim();
                    int cut = code.IndexOfAny(new char[] { '.', '@' });
                    if (cut >= 0) code = code.Substring(0, cut);
                    if (code.Length == 0) continue;
                    if (code == "C" || code == "POSIX" || code == "c" || code == "posix") return "en";
                    string lower = code.ToLowerInvariant().Replace('-', '_');
                    int us = lower.IndexOf('_');
                    if (us > 0) lower = lower.Substring(0, us);
                    if (lower.Length >= 1 && lower != "c" && lower != "posix") return lower;
                }
            }
            try
            {
                string ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                if (!string.IsNullOrEmpty(ui)) return ui.ToLowerInvariant();
            }
            catch
            {
                // fall through
            }
            return "en";
        }

        private static Dictionary<string, string> LoadCatalog()
        {
            string lang = DetectLanguage();
            if (lang == "en") return new Dictionary<string, string>();
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                Stream stream = asm.GetManifestResourceStream("cctv-tiler." + lang + ".po");
                if (stream == null) return new Dictionary<string, string>();
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return ParsePo(reader.ReadToEnd());
                }
            }
            catch
            {
                return new Dictionary<string, string>();
            }
        }

        private static string UnescapePo(string s)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char e = s[++i];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    default: sb.Append(e); break;
                }
            }
            return sb.ToString();
        }

        private static string QuotedPart(string line)
        {
            string t = line.Trim();
            if (t.Length >= 2 && t[0] == '"' && t[t.Length - 1] == '"')
                return UnescapePo(t.Substring(1, t.Length - 2));
            return null;
        }

        /// <summary>Parses the simple msgid/msgstr entries used by this project's .po files.</summary>
        public static Dictionary<string, string> ParsePo(string text)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            string msgid = "";
            string msgstr = "";
            string field = null;
            bool stateMsgstr = false;

            Action finish = delegate
            {
                if (msgid.Length > 0 && msgstr.Length > 0 && !map.ContainsKey(msgid)) map[msgid] = msgstr;
                msgid = "";
                msgstr = "";
                field = null;
                stateMsgstr = false;
            };

            string[] lines = (text ?? "").Split('\n');
            foreach (string rawLine in lines)
            {
                string line = rawLine.TrimEnd('\r');
                string trimmed = line.Trim();
                if (trimmed.Length == 0)
                {
                    finish();
                    continue;
                }
                if (trimmed.StartsWith("#")) continue;
                if (trimmed.StartsWith("msgid "))
                {
                    if (stateMsgstr) { finish(); }
                    msgid = QuotedPart(trimmed.Substring(6)) ?? "";
                    field = "id";
                    stateMsgstr = false;
                }
                else if (trimmed.StartsWith("msgstr "))
                {
                    msgstr = QuotedPart(trimmed.Substring(7)) ?? "";
                    field = "str";
                    stateMsgstr = true;
                }
                else if (trimmed.StartsWith("msgctxt ") || trimmed.StartsWith("msgid_plural "))
                {
                    field = null;
                }
                else if (trimmed.StartsWith("\""))
                {
                    string part = QuotedPart(trimmed);
                    if (part == null) continue;
                    if (field == "id") msgid += part;
                    else if (field == "str") msgstr += part;
                }
            }
            finish();
            return map;
        }

        public static string T(string msgid)
        {
            if (msgid == null) return "";
            string translated;
            if (_strings.TryGetValue(msgid, out translated) && !string.IsNullOrEmpty(translated))
                return translated;
            return msgid;
        }

        /// <summary>Translate then substitute sequential %s / %d placeholders (printf style).</summary>
        public static string F(string msgid, params object[] args)
        {
            string fmt = T(msgid);
            if (args == null || args.Length == 0) return fmt;
            StringBuilder sb = new StringBuilder();
            int ai = 0;
            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];
                if (c == '%' && i + 1 < fmt.Length)
                {
                    char n = fmt[i + 1];
                    if (n == '%') { sb.Append('%'); i++; continue; }
                    if ((n == 's' || n == 'd') && ai < args.Length)
                    {
                        sb.Append(Convert.ToString(args[ai], CultureInfo.InvariantCulture));
                        ai++;
                        i++;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
