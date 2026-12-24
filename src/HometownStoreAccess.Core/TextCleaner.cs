using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// Turns raw UI strings (TextMeshPro rich text, typing placeholders, odd whitespace) into
    /// something a screen reader can speak cleanly.
    /// </summary>
    public static class TextCleaner
    {
        // TextMeshPro / Unity rich-text tags: <b>, </color>, <color=#fff>, <sprite=3>, <size=120%>, <br> ...
        private static readonly Regex TagRegex = new Regex(
            @"<\s*/?\s*(b|i|u|s|color|size|sprite|font|mark|sup|sub|align|alpha|cspace|indent|line-height|line-indent|link|lowercase|uppercase|smallcaps|margin|mspace|noparse|nobr|page|pos|rotate|style|voffset|width|gradient|material|quad|space|br|strikethrough|underline|wave|pulse)\b[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex WhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        // Unity Localization's placeholder for entries missing from a language's table, and the game's own
        // LocalizationManager fallbacks. The key itself is the English text, which is the best we can say.
        private static readonly Regex MissingTranslation = new Regex(@"No translation found for '([^']*)' in \S+", RegexOptions.Compiled);
        private static readonly Regex MissingKey = new Regex(@"Key '([^']*)' not found in table '[^']*'", RegexOptions.Compiled);

        private static readonly Regex ParensNum = new Regex(@"\(\d+\)", RegexOptions.Compiled);
        private static readonly Regex NoiseWords1 = new Regex(@"(?i)\b(btn|button|bt|txt|text|img|image|obj|go|ui|panel|prefab|clone)\b", RegexOptions.Compiled);
        private static readonly Regex CamelSplit1 = new Regex(@"(?<=[a-z])(?=[A-Z])", RegexOptions.Compiled);
        private static readonly Regex CamelSplit2 = new Regex(@"(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.Compiled);
        private static readonly Regex LetterDigitSplit = new Regex(@"(?<=[A-Za-z])(?=\d)", RegexOptions.Compiled);
        private static readonly Regex NoiseWords2 = new Regex(@"(?i)\b(btn|button|bt|txt|text|img|image|obj|go|ui|clone)\b", RegexOptions.Compiled);

        /// <summary>
        /// Removes rich-text markup and normalises whitespace; the game's fixed English captions are said in the
        /// mod's language. Returns "" for null.
        /// </summary>
        public static string Clean(string raw) => FixedText.Translate(CleanOwn(raw));

        /// <summary>
        /// As <see cref="Clean"/>, for a text the player typed (a save called "Day 5" or "Max"): the words stay
        /// theirs. Put it into a longer text before that is cleaned, as a text of its own would be a caption again.
        /// </summary>
        public static string CleanOwn(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string s = raw;
            // TextMeshPro renders the two-character escapes "\n" and "\t" found in some localized strings.
            if (s.IndexOf('\\') >= 0) s = s.Replace("\\n", " ").Replace("\\t", " ");
            if (s.IndexOf('<') >= 0)
            {
                s = s.Replace("<br>", " ").Replace("<BR>", " ");
                s = TagRegex.Replace(s, string.Empty);
            }
            if (s.IndexOf("No translation found", StringComparison.Ordinal) >= 0) s = MissingTranslation.Replace(s, "$1");
            if (s.IndexOf("not found in table", StringComparison.Ordinal) >= 0) s = MissingKey.Replace(s, "$1");
            // Zero-width and other invisible characters some fonts use for spacing.
            s = s.Replace("\u200B", string.Empty).Replace("\u200C", string.Empty).Replace("\u200D", string.Empty).Replace("\uFEFF", string.Empty);
            s = s.Replace('\u00A0', ' ');
            s = WhitespaceRegex.Replace(s, " ").Trim();
            return s;
        }

        /// <summary>True when an already-cleaned string carries no speakable information.</summary>
        public static bool IsBlankCleaned(string cleaned)
        {
            if (string.IsNullOrEmpty(cleaned)) return true;
            for (int i = 0; i < cleaned.Length; i++)
            {
                if (char.IsLetterOrDigit(cleaned[i])) return false;
            }
            return true;
        }

        /// <summary>True when the cleaned text carries no speakable information.</summary>
        public static bool IsBlank(string raw) => IsBlankCleaned(Clean(raw));

        /// <summary>True when two texts have the same letters and digits in the same order (only spaces and punctuation differ).</summary>
        public static bool SameWords(string a, string b)
        {
            if (a == null || b == null) return false;
            int i = 0, j = 0;
            while (true)
            {
                while (i < a.Length && !char.IsLetterOrDigit(a[i])) i++;
                while (j < b.Length && !char.IsLetterOrDigit(b[j])) j++;
                if (i == a.Length || j == b.Length) return i == a.Length && j == b.Length;
                if (a[i++] != b[j++]) return false;
            }
        }

        /// <summary>
        /// Joins non-blank parts with a separator, skipping duplicates of the previous part
        /// (UI often shows the same text twice, e.g. a shadow label).
        /// </summary>
        public static string Join(string separator, params string[] parts)
        {
            var cleaned = new string[parts.Length];
            for (int i = 0; i < parts.Length; i++) cleaned[i] = Clean(parts[i]);
            return JoinCleaned(separator, cleaned);
        }

        /// <summary>As <see cref="Join"/>, for parts that are clean already (some with <see cref="CleanOwn"/>).</summary>
        public static string JoinCleaned(string separator, params string[] parts)
        {
            var sb = new StringBuilder();
            string last = null;
            foreach (string c in parts)
            {
                if (IsBlankCleaned(c)) continue;
                if (last != null && string.Equals(last, c, StringComparison.OrdinalIgnoreCase)) continue;
                if (sb.Length > 0)
                {
                    // "Dear grandchild," + ", " would read as a double comma: keep the text's own punctuation.
                    char end = sb[sb.Length - 1];
                    string trimmedSep = separator.Trim();
                    if (trimmedSep.Length > 0 && IsSentencePunctuation(end)) sb.Append(' ');
                    else sb.Append(separator);
                }
                sb.Append(c);
                last = c;
            }
            return sb.ToString();
        }

        /// <summary>True when the text already ends with a sentence or clause mark.</summary>
        public static bool EndsWithPunctuation(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            char c = s[s.Length - 1];
            return IsSentencePunctuation(c) || c == '…' || c == '~' || c == ')' && s.Length > 1 && IsSentencePunctuation(s[s.Length - 2]);
        }

        /// <summary>True when the builder already ends with a sentence or clause mark (avoids ToString).</summary>
        public static bool EndsWithPunctuation(StringBuilder sb)
        {
            if (sb == null || sb.Length == 0) return false;
            char c = sb[sb.Length - 1];
            return IsSentencePunctuation(c) || c == '…' || c == '~' || c == ')' && sb.Length > 1 && IsSentencePunctuation(sb[sb.Length - 2]);
        }

        private static bool IsSentencePunctuation(char c)
        {
            switch (c)
            {
                case '.':
                case ',':
                case ';':
                case ':':
                case '!':
                case '?':
                case '。':
                case '、':
                case '，':
                case '！':
                case '？':
                case '：':
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Converts a Unity GameObject name such as "Btn_CloseButton (1)" or "nextPhaseButton"
        /// into words ("close button", "next phase button"). Used only as a last resort label.
        /// </summary>
        public static string HumanizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string s = ParensNum.Replace(name, string.Empty);
            s = NoiseWords1.Replace(s, " ");
            s = s.Replace('_', ' ').Replace('-', ' ').Replace('.', ' ');
            // Split camelCase and PascalCase, and letters from digits.
            s = CamelSplit1.Replace(s, " ");
            s = CamelSplit2.Replace(s, " ");
            s = LetterDigitSplit.Replace(s, " ");
            s = NoiseWords2.Replace(s, " ");
            s = WhitespaceRegex.Replace(s, " ").Trim();
            if (s.Length == 0) return string.Empty;
            return CultureInfo.InvariantCulture.TextInfo.ToLower(s);
        }
    }
}
