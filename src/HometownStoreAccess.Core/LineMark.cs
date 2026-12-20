using System;
using System.Collections.Generic;
using System.Text;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// Tells whether a line of the game is still the one a shipped translation was made for. A game update can
    /// put other text under an old key (0.8.0 did so with most of the tutorial), and the old translation would
    /// then say something the game does not. The mod keeps a short mark of each English line instead of the line
    /// itself: three hex digits for every different word in it, so a corrected word changes little of it.
    /// </summary>
    public static class LineMark
    {
        /// <summary>The mark of a line without any word in it ("....", "!?").</summary>
        public const string NoWords = "-";

        private const int Digits = 3;

        public static string Of(string text)
        {
            var words = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string w in Words(text)) words.Add(Hash(w));
            return words.Count == 0 ? NoWords : string.Concat(words);
        }

        /// <summary>The text still is the marked line, give or take a few words.</summary>
        public static bool Fits(string mark, string text)
        {
            string now = Of(text);
            if (mark == now) return true;
            if (string.IsNullOrEmpty(mark) || mark == NoWords || now == NoWords) return false;
            var old = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i + Digits <= mark.Length; i += Digits) old.Add(mark.Substring(i, Digits));
            int shared = 0, count = now.Length / Digits;
            for (int i = 0; i < now.Length; i += Digits) if (old.Contains(now.Substring(i, Digits))) shared++;
            // At least three of five of all the words the two lines have.
            return shared * 5 >= (old.Count + count - shared) * 3;
        }

        /// <summary>The line is the game's own line with mistakes put right, not another line (or a newer one of the game's).</summary>
        public static bool IsCorrectionOf(string line, string gamesLine)
        {
            string a = line ?? string.Empty, b = gamesLine ?? string.Empty;
            int longer = Math.Max(a.Length, b.Length), allowed = longer * 2 / 5;
            if (Math.Abs(a.Length - b.Length) > allowed) return false;
            var row = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) row[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int diagonal = row[0], best = row[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int above = row[j];
                    row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                    diagonal = above;
                    if (row[j] < best) best = row[j];
                }
                if (best > allowed) return false;
            }
            return row[b.Length] <= allowed;
        }

        private static IEnumerable<string> Words(string text)
        {
            var word = new StringBuilder();
            // Line breaks may come as the two characters of the translation files.
            foreach (char c in LangFile.Unescape(text ?? string.Empty))
            {
                if (char.IsLetterOrDigit(c)) word.Append(char.ToLowerInvariant(c));
                else if (word.Length > 0)
                {
                    yield return word.ToString();
                    word.Length = 0;
                }
            }
            if (word.Length > 0) yield return word.ToString();
        }

        private static string Hash(string word)
        {
            uint h = 2166136261;
            foreach (char c in word)
            {
                h = unchecked((h ^ (byte)c) * 16777619);
                h = unchecked((h ^ (byte)(c >> 8)) * 16777619);
            }
            return ((h ^ (h >> 12) ^ (h >> 24)) & 0xFFF).ToString("x3");
        }
    }
}
