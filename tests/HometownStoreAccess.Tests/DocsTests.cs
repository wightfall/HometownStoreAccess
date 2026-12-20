using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace HometownStoreAccess.Tests
{
    /// <summary>The README, the manuals and the release notes keep up with the mod: its version, the game version it is made for, and its test commands.</summary>
    public class DocsTests
    {
        private static string Root()
        {
            string dir = System.AppDomain.CurrentDomain.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "HometownStoreAccess.sln"))) dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return dir;
        }

        private static string Read(params string[] path) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(path).ToArray()));

        private static string Constant(string name)
        {
            string value = Regex.Match(Read("src", "HometownStoreAccess", "Plugin.cs"), "const string " + name + @" = ""([^""]+)""").Groups[1].Value;
            Assert.NotEqual(string.Empty, value);
            return value;
        }

        [Fact]
        public void ReadmeNamesTheVersions()
        {
            string readme = Read("README.md");
            Assert.Contains("Game version tested: Hometown Store Demo " + Constant("MadeForGame") + " ", readme);
            Assert.Contains("This installer updates it to version " + Constant("Version") + ".", readme);
            Assert.Contains("What's new in version " + Constant("Version"), readme);
        }

        [Theory]
        [InlineData("manual-en.html")]
        [InlineData("manual-th.html")]
        public void ManualsNameTheVersions(string file)
        {
            string manual = Read("docs", file);
            Assert.Contains("Hometown Store Demo <strong>" + Constant("MadeForGame") + "</strong>", manual);
            Assert.Contains("HometownStoreAccess-" + Constant("Version") + ".zip", manual);
            Assert.Contains("Hometown Store Access v" + Constant("Version"), manual);
        }

        [Fact]
        public void ReleaseNotesAreWrittenForThisVersion()
        {
            string version = Constant("Version");
            string notes = Read("docs", "release-notes", version + ".md");
            Assert.Contains("HometownStoreAccess-" + version + ".zip", notes);
            Assert.Contains("## Install", notes);
        }

        /// <summary>The commands of DebugCommands' first switch (the names inside its commands stand further right).</summary>
        private static List<string> Commands(out string source)
        {
            source = Read("src", "HometownStoreAccess", "Diagnostics", "DebugCommands.cs").Replace("\r\n", "\n");
            var commands = Regex.Matches(source, @"^ {16}case ""([a-z]+)"":", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.True(commands.Count > 40, "only " + commands.Count + " commands found");
            return commands;
        }

        [Fact]
        public void ReadmeDescribesEveryTestCommand()
        {
            string readme = Read("README.md");
            var missing = Commands(out _).Where(c => !Regex.IsMatch(readme, @"^\|[^|]*`" + c + "[` ]", RegexOptions.Multiline)).ToList();
            Assert.True(missing.Count == 0, "Add to the README's test commands: " + string.Join(", ", missing));
        }

        [Fact]
        public void TheHelpCommandListsEveryTestCommand()
        {
            var commands = Commands(out string source);
            string help = source.Substring(source.IndexOf("string[] HelpText", System.StringComparison.Ordinal));
            var missing = commands.Where(c => !Regex.IsMatch(help, @"(?<![\w])" + c + @"(?![\w])")).ToList();
            Assert.True(missing.Count == 0, "Add to HelpText in DebugCommands.cs: " + string.Join(", ", missing));
        }
    }
}
