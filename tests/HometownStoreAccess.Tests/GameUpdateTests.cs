using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    /// <summary>
    /// What broke with game 0.8 must not come back. That version reads the keyboard through Unity's Input System
    /// package only, and every call to Unity's older Input class throws there, so one such call silences the mod.
    /// These tests read the mod's source, because the mod itself cannot be loaded without the game.
    /// </summary>
    public class GameUpdateTests
    {
        private static string Root()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Directory.Build.props"))) dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return dir;
        }

        private static List<string> Sources()
        {
            string mod = Path.Combine(Root(), "src", "HometownStoreAccess");
            char s = Path.DirectorySeparatorChar;
            var files = Directory.GetFiles(mod, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(s + "obj" + s) && !f.Contains(s + "bin" + s)).ToList();
            Assert.True(files.Count > 40, "only " + files.Count + " source files found in " + mod);
            return files;
        }

        /// <summary>The file without comments (preserving string literals so URLs like "https://" stay intact).</summary>
        private static string Code(string file) => Regex.Replace(
            File.ReadAllText(file),
            @"@""(?:""""|[^""])*""|""(?:\\.|[^""\\])*""|//[^\r\n]*|/\*.*?\*/",
            m => m.Value.StartsWith("\"") || m.Value.StartsWith("@\"") ? m.Value : string.Empty,
            RegexOptions.Singleline);

        private static readonly Regex OldInput = new Regex(
            @"(?<![\w.])(?:UnityEngine\.)?Input\.(?:GetKey\w*|GetMouse\w*|GetAxis\w*|GetButton\w*|GetJoystick\w*|GetTouch\w*|any\w+|input\w+|mouse\w+|touch\w*|compositionString|imeCompositionMode)\b");

        [Theory]
        [InlineData("if (Input.GetKeyDown(KeyCode.A)) return;", true)]
        [InlineData("string s = UnityEngine.Input.inputString;", true)]
        [InlineData("Vector3 p = Input.mousePosition;", true)]
        [InlineData("if (KeyboardState.GetKeyDown(KeyCode.A)) return;", false)]
        [InlineData("HometownStoreAccess.Input.KeyboardState.GetKeyDown(KeyCode.A)", false)]
        [InlineData("using HometownStoreAccess.Input;", false)]
        public void TheSearchFindsTheOldInputClass(string code, bool found) => Assert.Equal(found, OldInput.IsMatch(code));

        [Fact]
        public void OnlyKeyboardStateUsesTheOldInputClass()
        {
            var bad = Sources()
                .Where(f => Path.GetFileName(f) != "KeyboardState.cs")
                .SelectMany(f => OldInput.Matches(Code(f)).Cast<Match>().Select(m => Path.GetFileName(f) + ": " + m.Value))
                .ToList();
            Assert.True(bad.Count == 0, "Read keys and the pointer through KeyboardState instead: " + string.Join(", ", bad));
        }

        [Fact]
        public void EveryKeyTheModUsesExistsInTheInputSystem()
        {
            List<string> files = Sources();
            string map = Code(files.Single(f => Path.GetFileName(f) == "InputSystemKeyboard.cs"));
            var known = new HashSet<string>(Regex.Matches(map, @"case KeyCode\.(\w+)").Cast<Match>().Select(m => m.Groups[1].Value)) { "None" };
            foreach (Match range in Regex.Matches(map, @"key >= KeyCode\.(\w+) && key <= KeyCode\.(\w+)"))
            {
                foreach (string key in Range(range.Groups[1].Value, range.Groups[2].Value)) known.Add(key);
            }
            Assert.Contains("Q", known);
            Assert.Contains("F12", known);
            Assert.Contains("Alpha5", known);

            // ModInput names these only as the ends of ranges, to tell which device was used last.
            foreach (string end in new[] { "Numlock", "Menu", "Mouse0", "KeypadPlus", "KeypadEquals" }) known.Add(end);

            var missing = files
                .SelectMany(f => Regex.Matches(Code(f), @"KeyCode\.(\w+)").Cast<Match>().Select(m => m.Groups[1].Value))
                .Distinct().Where(k => !known.Contains(k)).OrderBy(k => k).ToList();
            Assert.True(missing.Count == 0, "Add to InputSystemKeyboard.Map: " + string.Join(", ", missing));
        }

        /// <summary>"A" to "Z", or "F1" to "F12".</summary>
        private static IEnumerable<string> Range(string from, string to)
        {
            if (from.Length == 1) return Enumerable.Range(from[0], to[0] - from[0] + 1).Select(c => ((char)c).ToString());
            string name = from.TrimEnd("0123456789".ToCharArray());
            int first = int.Parse(from.Substring(name.Length)), last = int.Parse(to.Substring(name.Length));
            return Enumerable.Range(first, last - first + 1).Select(n => name + n);
        }

        [Fact]
        public void EveryScreenIsRegisteredOnItsOwn()
        {
            // "Register(new X())" would lose every screen when a game update breaks one of them.
            var bad = Sources()
                .Where(f => Path.GetFileName(f) != "ContextManager.cs")
                .Where(f => Regex.IsMatch(Code(f), @"\.Register\(\s*new\s"))
                .Select(Path.GetFileName).ToList();
            Assert.True(bad.Count == 0, "Write m.Register(() => new ...) in: " + string.Join(", ", bad));
        }
    }

    public class FailureWatchTests
    {
        [Fact]
        public void OneFailureIsLoggedButNotSaid()
        {
            var w = new FailureWatch();
            Assert.True(w.Failed("events", 10));
            Assert.False(w.Due(10));
            Assert.False(w.Due(60));
        }

        [Fact]
        public void FailingEveryFrameIsSaidOnce()
        {
            var w = new FailureWatch();
            int said = 0, logged = 0;
            for (double t = 0; t < 30; t += 1 / 60.0)
            {
                if (w.Failed("events", t)) logged++;
                if (w.Due(t)) said++;
            }
            Assert.Equal(1, said);
            Assert.Equal(1, logged);
        }

        [Fact]
        public void NothingIsSaidBeforeItHasFailedForAWhile()
        {
            var w = new FailureWatch();
            for (double t = 100; t < 104.9; t += 0.3)
            {
                w.Failed("events", t);
                Assert.False(w.Due(t));
            }
        }

        [Fact]
        public void PartsThatLookOnlyNowAndThenCount()
        {
            var w = new FailureWatch();
            bool said = false;
            for (double t = 0; t < 10; t += 0.3)
            {
                w.Failed("events", t);
                said |= w.Due(t + 0.1);
            }
            Assert.True(said);
        }

        [Fact]
        public void FailuresWithPausesBetweenThemAreNotSaid()
        {
            var w = new FailureWatch();
            for (double t = 0; t < 60; t += 3)
            {
                w.Failed("activate", t);
                Assert.False(w.Due(t));
            }
        }

        [Fact]
        public void EachFailureIsLoggedAgainAfterAMinute()
        {
            var w = new FailureWatch();
            Assert.True(w.Failed("a", 0));
            Assert.True(w.Failed("b", 1));
            Assert.False(w.Failed("a", 59));
            Assert.True(w.Failed("a", 61));
        }

        [Fact]
        public void MissingForGoodIsToldOnce()
        {
            var w = new FailureWatch();
            Assert.True(w.TellNow());
            Assert.False(w.TellNow());
            for (double t = 0; t < 20; t += 0.1)
            {
                w.Failed("events", t);
                Assert.False(w.Due(t));
            }
        }

        [Fact]
        public void HandlesNullKeyAndBoundaryTimings()
        {
            var w = new FailureWatch();
            Assert.False(w.Due(0));
            Assert.True(w.Failed(null, 0));
            for (double t = 1; t < FailureWatch.SayAfterSeconds; t += 1)
            {
                Assert.False(w.Failed(null, t));
                Assert.False(w.Due(t));
            }
            Assert.False(w.Failed(null, FailureWatch.SayAfterSeconds));
            Assert.True(w.Due(FailureWatch.SayAfterSeconds));
            Assert.False(w.TellNow());
        }

        [Fact]
        public void StaleStreakResetsAfterGapAndEvictsWhenFull()
        {
            var w = new FailureWatch();
            w.Failed("x", 0);
            w.Failed("x", 1);
            w.Failed("x", 2);
            // Quiet for longer than GapSeconds resets the streak.
            Assert.False(w.Due(2 + FailureWatch.GapSeconds + 0.1));
            // Many different failures push the oldest out: it is logged again before its minute is over.
            w = new FailureWatch();
            Assert.True(w.Failed("x", 0));
            Assert.False(w.Failed("x", 0));
            for (int i = 0; i < 200; i++) Assert.True(w.Failed("k" + i, 0));
            Assert.True(w.Failed("x", 0));
        }
    }

    public class SpeechTimeTests
    {
        [Fact]
        public void NothingTakesNoTime()
        {
            Assert.Equal(0, SpeechTime.Seconds(null));
            Assert.Equal(0, SpeechTime.Seconds(string.Empty));
        }

        [Theory]
        // A line of dialogue takes some seconds, in every language.
        [InlineData("Welcome back, dear. The shop has been waiting for you.", 2.5, 5)]
        [InlineData("ยินดีต้อนรับกลับบ้านนะหลาน ร้านรอหลานอยู่", 2, 5)]
        [InlineData("おかえりなさい。お店があなたを待っていましたよ。", 2.5, 6)]
        [InlineData("歡迎回來，孩子。商店一直在等你。", 2, 5)]
        [InlineData("안녕하세요. 가게에 다시 오신 것을 환영합니다.", 2, 6)]
        [InlineData("㐀㐁㐂㐃㐄㐅㐆㐇㐈㐉㐊㐋㐌㐍㐎㐏", 1.5, 6)]
        public void ALineTakesSomeSeconds(string line, double least, double most) => Assert.InRange(SpeechTime.Seconds(line), least, most);

        [Fact]
        public void ThaiMarksAboveAndBelowTakeNoTimeOfTheirOwn() => Assert.Equal(SpeechTime.Seconds("ทน"), SpeechTime.Seconds("ที่นี้"), 5);

        [Fact]
        public void LongerTextsTakeLonger() => Assert.True(SpeechTime.Seconds("one two three four") > SpeechTime.Seconds("one two"));
    }
}
