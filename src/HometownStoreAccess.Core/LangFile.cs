using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// The plain-text translation format. One entry per line: <c>key = text</c>. Lines starting with
    /// <c>#</c> are comments, <c>@name = ...</c> and <c>@base = ...</c> are settings. In texts,
    /// <c>\n</c> is a line break and <c>{0}</c>, <c>{1}</c> are values the mod fills in.
    /// Mod text files use the mod's keys; game text files use <c>Table/Key</c> from the game's tables.
    /// </summary>
    public sealed class LangFile
    {
        public readonly Dictionary<string, string> Entries = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly Dictionary<string, string> Settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Errors = new List<string>();

        /// <summary>The file could not be read (to its end): another program has it open, say.</summary>
        public bool ReadFailed { get; private set; }

        public string Name => Settings.TryGetValue("name", out string n) ? n : null;

        /// <summary>The game language whose text is shown underneath a game text translation (default English).</summary>
        public string BaseLocale => Settings.TryGetValue("base", out string b) && b.Length > 0 ? b : "en";

        public static LangFile Parse(string text)
        {
            var f = new LangFile();
            if (string.IsNullOrEmpty(text)) return f;
            int lineNum = 0;
            int pos = 0;
            int len = text.Length;
            while (pos <= len)
            {
                int end = pos;
                while (end < len && text[end] != '\n' && text[end] != '\r') end++;
                ParseLine(f, text, pos, end - pos, ++lineNum);
                if (end >= len) break;
                if (text[end] == '\r' && end + 1 < len && text[end + 1] == '\n') pos = end + 2;
                else pos = end + 1;
            }
            return f;
        }

        private static void ParseLine(LangFile f, string src, int start, int count, int lineNum)
        {
            int s = start;
            int e = start + count;
            if (lineNum == 1 && s < e && src[s] == '\uFEFF') s++;
            while (s < e && char.IsWhiteSpace(src[s])) s++;
            while (e > s && char.IsWhiteSpace(src[e - 1])) e--;
            if (s >= e || src[s] == '#') return;
            int eq = src.IndexOf('=', s, e - s);
            if (eq <= s)
            {
                f.Errors.Add("line " + lineNum + ": missing '='");
                return;
            }
            int ks = s, ke = eq;
            while (ke > ks && char.IsWhiteSpace(src[ke - 1])) ke--;
            int vs = eq + 1, ve = e;
            while (vs < ve && char.IsWhiteSpace(src[vs])) vs++;
            string key = src.Substring(ks, ke - ks);
            string value = Unescape(src.Substring(vs, ve - vs));
            if (key.Length > 0 && key[0] == '@') f.Settings[key.Substring(1)] = value;
            else if (value.Length > 0) f.Entries[key] = value;
        }

        public static string Unescape(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0) return s ?? string.Empty;
            return s.Replace("\\n", "\n").Replace("\\t", "\t");
        }

        public static string Escape(string s) => (s ?? string.Empty).Replace("\r", string.Empty).Replace("\n", "\\n").Replace("\t", "\\t");

        /// <summary>A template listing every key with the English text as a comment and an empty value.</summary>
        public static string BuildTemplate(string header, IEnumerable<KeyValuePair<string, string>> englishEntries)
        {
            var sb = new StringBuilder();
            foreach (string h in header.Replace("\r", string.Empty).Split('\n')) sb.Append("# ").AppendLine(h);
            sb.AppendLine("@name = ");
            sb.AppendLine();
            foreach (var kv in englishEntries)
            {
                sb.Append("# ").AppendLine(Escape(kv.Value));
                sb.Append(kv.Key).AppendLine(" = ");
            }
            return sb.ToString();
        }

        /// <summary>A new file with every entry and setting of <paramref name="under"/>, then those of <paramref name="over"/> on top.</summary>
        public static LangFile Merge(LangFile under, LangFile over)
        {
            var f = new LangFile();
            foreach (LangFile src in new[] { under, over })
            {
                if (src == null) continue;
                foreach (var kv in src.Entries) f.Entries[kv.Key] = kv.Value;
                foreach (var kv in src.Settings)
                {
                    if (!string.IsNullOrEmpty(kv.Value)) f.Settings[kv.Key] = kv.Value;
                }
                f.Errors.AddRange(src.Errors);
            }
            return f;
        }

        /// <summary>
        /// The language a game text file is for: one of the mod's built-in languages when the code is that
        /// language or a regional form of it ("zh-HK" is "zh"), otherwise the code itself in lower case.
        /// </summary>
        public static string GameTextLanguage(string code)
        {
            string c = (code ?? string.Empty).Trim().ToLowerInvariant().Replace('_', '-');
            foreach (string lang in Loc.SupportedLanguages)
            {
                if (c == lang || c.StartsWith(lang + "-", StringComparison.Ordinal)) return lang;
            }
            return c;
        }

        // (Also while an editor has it open, when that lets others read.)
        private static FileStream Open(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        public static bool CanRead(string path)
        {
            try
            {
                using (Open(path)) return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static LangFile Load(string path)
        {
            var f = new LangFile();
            try
            {
                using (var reader = new StreamReader(Open(path), Encoding.UTF8))
                {
                    int lineNum = 0;
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        ParseLine(f, line, 0, line.Length, ++lineNum);
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                f.Errors.Add(e.Message);
                f.ReadFailed = true;
            }
            return f;
        }
    }
}
