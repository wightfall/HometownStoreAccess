using System;
using System.IO;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// Checks whether a save name can be written safely as a Windows file name ("&lt;name&gt;.save").
    /// The game passes user text straight to File.WriteAllText / File.Move without checking it.
    /// </summary>
    public static class SaveNameValidator
    {
        public const int MaxLength = 100;

        private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

        private static readonly string[] ReservedNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>
        /// Whether a save of this name can be read, given whether its file exists. The rules for new names do not
        /// count here: a save made without the mod can have a name such as "Day 5.", and its file is good.
        /// </summary>
        public static bool CanLoad(string name, Func<string, bool> fileExists) => !string.IsNullOrWhiteSpace(name) && fileExists(name);

        /// <summary>
        /// Whether the game may write a save of this name: a good new name, or the name of a save that is there
        /// already ("Day 5." made without the mod can be saved over). Never a path out of the saves folder.
        /// </summary>
        public static bool CanSave(string name, Func<string, bool> fileExists) =>
            IsValid(name) || (CanLoad(name, fileExists) && name.IndexOfAny(new[] { '/', '\\', ':' }) < 0);

        /// <summary>True when <paramref name="name"/> is a safe single file stem on Windows.</summary>
        public static bool IsValid(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string trimmed = name.Trim();
            if (trimmed.Length == 0 || trimmed.Length > MaxLength) return false;
            if (trimmed == "." || trimmed == "..") return false;
            if (trimmed[trimmed.Length - 1] == '.') return false;
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c < 32 || c == '/' || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
                {
                    return false;
                }
                if (Array.IndexOf(InvalidChars, c) >= 0) return false;
            }
            int dot = trimmed.IndexOf('.');
            string stem = (dot >= 0 ? trimmed.Substring(0, dot) : trimmed).TrimEnd();
            for (int i = 0; i < ReservedNames.Length; i++)
            {
                if (string.Equals(stem, ReservedNames[i], StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }
    }
}
