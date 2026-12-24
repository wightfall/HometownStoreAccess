using System;
using System.Collections.Generic;
using System.Globalization;

namespace HometownStoreAccess.Core
{
    /// <summary>A voice of a Windows speech engine: its name and language tag ("Microsoft Pattara", "th-TH").</summary>
    public struct SpeechVoice
    {
        public string Name;
        public string Language;

        public SpeechVoice(string name, string language)
        {
            Name = name ?? string.Empty;
            Language = language ?? string.Empty;
        }
    }

    /// <summary>
    /// Chooses the Windows voice (used when no screen reader runs). A voice is silent on a script it does not
    /// know: an English voice says nothing at all for Thai text.
    /// </summary>
    public static class VoicePick
    {
        private static readonly Dictionary<string, string> EnglishNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = "English", ["th"] = "Thai", ["ja"] = "Japanese", ["id"] = "Indonesian", ["zh"] = "Chinese",
        };

        /// <summary>"Thai" for "th", "Spanish" for "es"; the code itself for a language Windows does not know.</summary>
        public static string EnglishName(string language)
        {
            string code = Primary(language);
            return EnglishNames.TryGetValue(code, out string n) || WindowsNames.TryGetValue(code, out n) ? n : language;
        }

        /// <summary>"zh" for "zh-HK", "en" for "en_US".</summary>
        public static string Primary(string tag)
        {
            string t = (tag ?? string.Empty).Trim();
            int cut = t.IndexOfAny(new[] { '-', '_' });
            return (cut >= 0 ? t.Substring(0, cut) : t).ToLowerInvariant();
        }

        public static bool Speaks(SpeechVoice voice, string language)
        {
            string want = Primary(language);
            if (want.Length == 0) return false;
            // SAPI voices carry their language in the name ("Microsoft Huihui Desktop - Chinese (Simplified)");
            // the tag Prism gives for them can be the system's instead, so the name counts first.
            int dash = voice.Name.IndexOf(" - ", StringComparison.Ordinal);
            if (dash >= 0)
            {
                string said = BaseName(voice.Name.Substring(dash + 3));
                foreach (var kv in EnglishNames)
                {
                    if (SameLanguage(said, kv.Value)) return kv.Key == want;
                }
                // A language added with a translation file, or a voice for one the mod does not have.
                if (WindowsNames.TryGetValue(want, out string wanted) && SameLanguage(said, wanted)) return true;
                foreach (string name in WindowsNames.Values)
                {
                    if (SameLanguage(said, name)) return false;
                }
            }
            return Primary(voice.Language) == want;
        }

        private static Dictionary<string, string> _windowsNames;

        /// <summary>The English names Windows has for all its languages: "Spanish" for "es".</summary>
        private static Dictionary<string, string> WindowsNames
        {
            get
            {
                if (_windowsNames != null) return _windowsNames;
                var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (CultureInfo c in CultureInfo.GetCultures(CultureTypes.NeutralCultures))
                    {
                        if (c.Name.Length > 0 && c.Name.IndexOf('-') < 0) names[c.Name] = BaseName(c.EnglishName);
                    }
                }
                catch (Exception)
                {
                    // Without the list, the voice's language tag decides.
                }
                return _windowsNames = names;
            }
        }

        /// <summary>"Spanish" for "Spanish (Spain)".</summary>
        private static string BaseName(string name)
        {
            int cut = name.IndexOf('(');
            return (cut >= 0 ? name.Substring(0, cut) : name).Trim();
        }

        /// <summary>The same name, or one with a word more ("Norwegian" and "Norwegian Bokm\u00E5l").</summary>
        private static bool SameLanguage(string a, string b)
        {
            if (a.Length > b.Length) { string t = a; a = b; b = t; }
            return a.Length > 0 && b.StartsWith(a, StringComparison.OrdinalIgnoreCase) && (b.Length == a.Length || b[a.Length] == ' ');
        }

        /// <summary>
        /// The voice to use: the one chosen by name; otherwise the engine's own when it speaks the language, or
        /// the first that does. With none, the engine's own stays.
        /// </summary>
        public static int Choose(IList<SpeechVoice> voices, int own, string chosenName, string language)
        {
            for (int i = 0; i < voices.Count; i++)
            {
                if (string.Equals(voices[i].Name, chosenName, StringComparison.OrdinalIgnoreCase)) return i;
            }
            if (own >= 0 && own < voices.Count && Speaks(voices[own], language)) return own;
            int found = -1;
            for (int i = 0; i < voices.Count; i++)
            {
                if (!Speaks(voices[i], language)) continue;
                if (found < 0) found = i;
                // The mod's Chinese is written in traditional characters, as in Hong Kong.
                if (Primary(language) == "zh" && voices[i].Language.EndsWith("HK", StringComparison.OrdinalIgnoreCase)) return i;
            }
            return found >= 0 ? found : own;
        }

        /// <summary>A setting such as "70" (percent) as 0..1; null for "Auto" and anything else.</summary>
        public static float? Percent(string setting) =>
            int.TryParse(setting, out int p) && p >= 0 && p <= 100 ? p / 100f : (float?)null;
    }
}
