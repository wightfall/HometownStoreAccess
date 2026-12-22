using System;
using System.Collections.Generic;

namespace HometownStoreAccess.Core
{
    /// <summary>Save names as Windows sees them: "Day1" and "day1" are the same file.</summary>
    public static class SaveNames
    {
        /// <summary>The existing name that is the same file as the given one, or null.</summary>
        public static string Existing(IEnumerable<string> names, string name)
        {
            string found = null;
            foreach (string n in names ?? Array.Empty<string>())
            {
                if (n == name) return n;
                if (found == null && string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) found = n;
            }
            return found;
        }

        /// <summary>The name itself when it is free, otherwise with the first free number after it (as the game does).</summary>
        public static string Unique(ICollection<string> names, string name)
        {
            string text = name;
            for (int i = 0; Existing(names, text) != null; i++) text = name + i;
            return text;
        }
    }
}
