namespace HometownStoreAccess.Core
{
    /// <summary>
    /// How long a voice takes to say a text, for speech outputs that cannot tell whether they are still
    /// talking (NVDA among them). Only a judgement from the length: scripts differ in how much one character says.
    /// </summary>
    public static class SpeechTime
    {
        public static double Seconds(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            double seconds = 0.3;
            foreach (char c in text)
            {
                // Chinese characters and Korean syllables are a syllable each, kana nearly one.
                if (c >= '\u4E00' && c <= '\u9FFF' || c >= '\u3400' && c <= '\u4DBF' || c >= '\uAC00' && c <= '\uD7A3') seconds += 0.2;
                else if (c >= '\u3040' && c <= '\u30FF') seconds += 0.13;
                // Thai vowel signs and tone marks above and below belong to their consonant.
                else if (c == '\u0E31' || c >= '\u0E34' && c <= '\u0E3A' || c >= '\u0E47' && c <= '\u0E4E') continue;
                else if (c >= '\u0E01' && c <= '\u0E5B') seconds += 0.08;
                else seconds += 0.06;
            }
            return seconds;
        }
    }
}
