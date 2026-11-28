using System;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// The task lines of the game's event journal. The game strikes a task through (&lt;s&gt;) once it is
    /// done; the strike-through is invisible to speech, so the mod says "done" instead.
    /// </summary>
    public static class JournalTasks
    {
        /// <summary>True when the game marked the task as done (struck through).</summary>
        public static bool IsDone(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            return raw.IndexOf("<s>", StringComparison.OrdinalIgnoreCase) >= 0 || raw.IndexOf("<strikethrough>", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// The tutorial's build list: one "-Cashier" line per building, struck through once it is built.
        /// True when every line is such an item (not "-5", an amount).
        /// </summary>
        public static bool IsChecklist(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            bool any = false;
            foreach (string line in raw.Split('\n'))
            {
                string clean = TextCleaner.Clean(line);
                if (clean.Length == 0) continue;
                if (clean.Length < 2 || clean[0] != '-' || char.IsDigit(clean[1]) || char.IsWhiteSpace(clean[1])) return false;
                any = true;
            }
            return any;
        }

        /// <summary>
        /// A build list as spoken: "Cashier, done, Shelf" (the dashes left out: a voice may read them as
        /// "minus"; struck-through lines are done).
        /// </summary>
        public static string DescribeChecklist(string raw)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (string line in (raw ?? string.Empty).Split('\n'))
            {
                string clean = TextCleaner.Clean(line).TrimStart('-', ' ');
                if (clean.Length == 0) continue;
                parts.Add(IsDone(line) ? Loc.Get("task_done", clean) : clean);
            }
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>The task as spoken: the text without markup, with "done" when <paramref name="markDone"/> and it is done.</summary>
        public static string Describe(string raw, bool markDone)
        {
            string clean = TextCleaner.Clean(raw ?? string.Empty);
            if (clean.Length == 0) return clean;
            return markDone && IsDone(raw) ? Loc.Get("task_done", clean) : clean;
        }
    }
}
