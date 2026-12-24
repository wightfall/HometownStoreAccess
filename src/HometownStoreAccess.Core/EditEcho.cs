namespace HometownStoreAccess.Core
{
    /// <summary>Describes a change in an edit field the way a screen reader would echo typing.</summary>
    public static class EditEcho
    {
        public static string DescribeChange(string before, string after)
        {
            before = before ?? string.Empty;
            after = after ?? string.Empty;
            if (after.Length == before.Length + 1 && after.StartsWith(before, System.StringComparison.Ordinal))
            {
                return SpeakChar(after[after.Length - 1]);
            }
            if (before.Length == after.Length + 1 && before.StartsWith(after, System.StringComparison.Ordinal))
            {
                return Loc.Get("edit_deleted", SpeakChar(before[before.Length - 1]));
            }
            // (What was typed or pasted, even when it reads like one of the game's captions.)
            string t = TextCleaner.CleanOwn(after);
            return t.Length == 0 ? Loc.Get("state_empty") : t;
        }

        /// <summary>What the caret stands before after an arrow key: the character, or the end of the text.</summary>
        public static string AtCaret(string text, int caret)
        {
            if (string.IsNullOrEmpty(text)) return Loc.Get("state_empty");
            return caret < 0 || caret >= text.Length ? Loc.Get("edit_end") : SpeakChar(text[caret]);
        }

        public static string SpeakChar(char c)
        {
            return c == ' ' ? Loc.Get("char_space") : c.ToString();
        }
    }
}
