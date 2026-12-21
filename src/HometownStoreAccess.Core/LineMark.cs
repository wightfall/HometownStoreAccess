using System;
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
        private const string Hex = "0123456789abcdef";

        public static string Of(string text)
        {
            ulong[] bits = new ulong[64];
            int count = FillBits(text, bits);
            if (count == 0) return NoWords;
            char[] buf = new char[count * Digits];
            int pos = 0;
            for (int w = 0; w < 64; w++)
            {
                ulong v = bits[w];
                while (v != 0)
                {
                    int bit = TrailingZeroCount(v);
                    int hash = (w << 6) | bit;
                    buf[pos++] = Hex[(hash >> 8) & 0xF];
                    buf[pos++] = Hex[(hash >> 4) & 0xF];
                    buf[pos++] = Hex[hash & 0xF];
                    v &= v - 1;
                }
            }
            return new string(buf);
        }

        /// <summary>The text still is the marked line, give or take a few words.</summary>
        public static bool Fits(string mark, string text)
        {
            if (string.IsNullOrEmpty(mark)) return false;
            ulong[] nowBits = new ulong[64];
            int nowCount = FillBits(text, nowBits);
            if (mark == NoWords) return nowCount == 0;
            if (nowCount == 0 || mark.Length % Digits != 0) return false;

            ulong[] oldBits = new ulong[64];
            int oldCount = 0;
            for (int i = 0; i < mark.Length; i += Digits)
            {
                int h0 = HexValue(mark[i]);
                int h1 = HexValue(mark[i + 1]);
                int h2 = HexValue(mark[i + 2]);
                if (h0 < 0 || h1 < 0 || h2 < 0) return false;
                int hash = (h0 << 8) | (h1 << 4) | h2;
                ulong mask = 1UL << (hash & 63);
                if ((oldBits[hash >> 6] & mask) == 0)
                {
                    oldBits[hash >> 6] |= mask;
                    oldCount++;
                }
            }
            if (oldCount == 0) return false;

            int shared = 0;
            for (int w = 0; w < 64; w++)
            {
                ulong both = oldBits[w] & nowBits[w];
                if (both != 0) shared += PopCount(both);
            }
            if (shared == oldCount && shared == nowCount) return true;
            // At least three of five of all the words the two lines have.
            return shared * 5 >= (oldCount + nowCount - shared) * 3;
        }

        /// <summary>The line is the game's own line with mistakes put right, not another line (or a newer one of the game's).</summary>
        public static bool IsCorrectionOf(string line, string gamesLine)
        {
            string a = line ?? string.Empty, b = gamesLine ?? string.Empty;
            if (string.Equals(a, b, StringComparison.Ordinal)) return true;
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

        /// <summary>Hashes every distinct word in <paramref name="text"/> into a 4096-bit set, skipping TMP rich-text tags.</summary>
        private static int FillBits(string text, ulong[] bits)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int count = 0;
            uint h = 2166136261;
            bool inWord = false;
            int len = text.Length;
            for (int i = 0; i < len; i++)
            {
                char c = text[i];
                // Skip escaped \n and \t (two characters in translation files).
                if (c == '\\' && i + 1 < len && (text[i + 1] == 'n' || text[i + 1] == 't'))
                {
                    if (inWord)
                    {
                        count += RecordHash(bits, h);
                        h = 2166136261;
                        inWord = false;
                    }
                    i++;
                    continue;
                }
                // Skip TextMeshPro rich-text tags (<color=#...>, <wave>, </wave>, <br>, <b>, ...).
                if (c == '<')
                {
                    int close = text.IndexOf('>', i + 1);
                    if (close > i + 1 && IsRichTag(text, i + 1, close))
                    {
                        if (inWord)
                        {
                            count += RecordHash(bits, h);
                            h = 2166136261;
                            inWord = false;
                        }
                        i = close;
                        continue;
                    }
                }
                if (char.IsLetterOrDigit(c))
                {
                    char low = char.ToLowerInvariant(c);
                    h = unchecked((h ^ (byte)low) * 16777619);
                    h = unchecked((h ^ (byte)(low >> 8)) * 16777619);
                    inWord = true;
                }
                else if (inWord)
                {
                    count += RecordHash(bits, h);
                    h = 2166136261;
                    inWord = false;
                }
            }
            if (inWord) count += RecordHash(bits, h);
            return count;
        }

        private static bool IsRichTag(string s, int start, int end)
        {
            int p = start;
            if (p < end && s[p] == '/') p++;
            if (p >= end || !((s[p] >= 'a' && s[p] <= 'z') || (s[p] >= 'A' && s[p] <= 'Z'))) return false;
            // Disallow nested '<' inside a tag so "< 5 and > 3" is not treated as a tag.
            for (int k = p; k < end; k++)
            {
                if (s[k] == '<') return false;
            }
            return true;
        }

        private static int RecordHash(ulong[] bits, uint h)
        {
            int hash = (int)((h ^ (h >> 12) ^ (h >> 24)) & 0xFFF);
            ulong mask = 1UL << (hash & 63);
            if ((bits[hash >> 6] & mask) != 0) return 0;
            bits[hash >> 6] |= mask;
            return 1;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static int PopCount(ulong x)
        {
            x -= (x >> 1) & 0x5555555555555555UL;
            x = (x & 0x3333333333333333UL) + ((x >> 2) & 0x3333333333333333UL);
            x = (x + (x >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
            return (int)((x * 0x0101010101010101UL) >> 56);
        }

        private static int TrailingZeroCount(ulong x)
        {
            int n = 0;
            if ((x & 0xFFFFFFFFUL) == 0) { n += 32; x >>= 32; }
            if ((x & 0xFFFFUL) == 0) { n += 16; x >>= 16; }
            if ((x & 0xFFUL) == 0) { n += 8; x >>= 8; }
            if ((x & 0xFUL) == 0) { n += 4; x >>= 4; }
            if ((x & 0x3UL) == 0) { n += 2; x >>= 2; }
            if ((x & 0x1UL) == 0) n += 1;
            return n;
        }
    }
}
