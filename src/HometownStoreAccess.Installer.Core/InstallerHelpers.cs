using System;
using System.Collections.Generic;

namespace HometownStoreAccess.Installer
{
    /// <summary>Parsed command-line options for the installer.</summary>
    public sealed class CliOptions
    {
        public bool Install;
        public bool Uninstall;
        public bool RemoveBepInEx;
        public bool Quiet;
        public bool Launch;
        public bool GameLanguage;
        public bool Help;
        public string Lang;
        public string Folder;
        public string Error;
    }

    /// <summary>Pure helper methods shared by the installer UI, CLI, and unit tests.</summary>
    public static class InstallerHelpers
    {
        /// <summary>
        /// Quotes a path for Windows command-line arguments. A drive root like "C:\" is quoted as "\"C:\\\""
        /// so CommandLineToArgvW decodes it back to "C:\" rather than "C:" (current directory on C:).
        /// </summary>
        public static string QuotePath(string path)
        {
            string p = (path ?? string.Empty).Trim();
            string trimmed = p.TrimEnd('\\');
            if (trimmed.Length == 2 && char.IsLetter(trimmed[0]) && trimmed[1] == ':')
            {
                return "\"" + trimmed + "\\\\\"";
            }
            return "\"" + trimmed + "\"";
        }

        /// <summary>The newer of <paramref name="payload"/> and <paramref name="installed"/>, falling back to whichever parses.</summary>
        public static string PickNewerVersion(string payload, string installed)
        {
            if (string.IsNullOrEmpty(installed)) return payload;
            if (string.IsNullOrEmpty(payload)) return installed;
            int? cmp = UpdateInfo.Compare(payload, installed);
            if (cmp.HasValue) return cmp.Value > 0 ? payload : installed;
            if (UpdateInfo.Compare(payload, "0") != null) return payload;
            if (UpdateInfo.Compare(installed, "0") != null) return installed;
            return payload;
        }

        /// <summary>Strips unsafe characters from a version string before placing it in a temp filename.</summary>
        public static string SanitizeFileToken(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "latest";
            var chars = new List<char>(s.Length);
            foreach (char c in s)
            {
                if (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_') chars.Add(c);
            }
            return chars.Count > 0 ? new string(chars.ToArray()) : "latest";
        }

        /// <summary>
        /// Inserts a WinForms Alt+key mnemonic (&amp;) cleanly: on the first matching ASCII letter if present,
        /// otherwise appends " (&amp;X)" (standard Windows convention for Thai, Japanese, and Chinese UIs).
        /// Escapes any literal '&amp;' in the original text first.
        /// </summary>
        public static string WithMnemonic(string text, char key)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string escaped = text.Replace("&", "&&");
            char upper = char.ToUpperInvariant(key);
            char lower = char.ToLowerInvariant(key);
            for (int i = 0; i < escaped.Length; i++)
            {
                if (escaped[i] == '&') { i++; continue; }
                if (escaped[i] == upper || escaped[i] == lower)
                {
                    return escaped.Insert(i, "&");
                }
            }
            if (escaped.EndsWith(":", StringComparison.Ordinal))
            {
                return escaped.Substring(0, escaped.Length - 1) + " (&" + upper + "):";
            }
            return escaped + " (&" + upper + ")";
        }

        /// <summary>Parses installer command-line arguments (supports /flag and -flag/--flag switches).</summary>
        public static CliOptions ParseArgs(string[] args)
        {
            var opts = new CliOptions();
            if (args == null) return opts;
            foreach (string raw in args)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string a = raw.Trim();
                bool isSwitch = a.StartsWith("/", StringComparison.Ordinal) || a.StartsWith("-", StringComparison.Ordinal);
                if (!isSwitch)
                {
                    if (opts.Folder == null) opts.Folder = a.Trim('"');
                    continue;
                }
                string norm = a.TrimStart('/', '-');
                if (norm.Equals("?", StringComparison.Ordinal) || norm.Equals("h", StringComparison.OrdinalIgnoreCase) || norm.Equals("help", StringComparison.OrdinalIgnoreCase))
                {
                    opts.Help = true;
                }
                else if (norm.Equals("install", StringComparison.OrdinalIgnoreCase)) opts.Install = true;
                else if (norm.Equals("uninstall", StringComparison.OrdinalIgnoreCase)) opts.Uninstall = true;
                else if (norm.Equals("removebepinex", StringComparison.OrdinalIgnoreCase)) opts.RemoveBepInEx = true;
                else if (norm.Equals("quiet", StringComparison.OrdinalIgnoreCase)) opts.Quiet = true;
                else if (norm.Equals("launch", StringComparison.OrdinalIgnoreCase)) opts.Launch = true;
                else if (norm.Equals("gamelang", StringComparison.OrdinalIgnoreCase)) opts.GameLanguage = true;
                else if (norm.StartsWith("lang:", StringComparison.OrdinalIgnoreCase) || norm.StartsWith("lang=", StringComparison.OrdinalIgnoreCase))
                {
                    opts.Lang = norm.Substring(5).Trim();
                }
                else
                {
                    opts.Error = "Unknown option: " + a;
                }
            }
            if (opts.Install && opts.Uninstall)
            {
                opts.Error = "Cannot combine /install and /uninstall.";
            }
            return opts;
        }
    }
}
