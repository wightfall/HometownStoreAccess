using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class TimeWindowTests
    {
        [Fact]
        public void AWindowLapsesOnItsOwn()
        {
            // The evening's message at 100 s: the map that opens right after queues behind it; a screen
            // opened later interrupts as usual.
            var w = new TimeWindow(6f);
            Assert.False(w.IsOpen(100f));
            w.Open(100f);
            Assert.True(w.IsOpen(100.1f));
            Assert.True(w.IsOpen(106f));
            Assert.False(w.IsOpen(106.5f));
            w.Open(200f);
            w.Close();
            Assert.False(w.IsOpen(200.1f));
        }
    }

    public class TextCleanerTests
    {
        [Theory]
        // A key hint after a message is a sentence of its own, with one full stop between them.
        [InlineData("Your shop", "You go back to it when the evening ends.", "Your shop. You go back to it when the evening ends.")]
        [InlineData("Toolbar.", "Tab returns to the shop floor.", "Toolbar. Tab returns to the shop floor.")]
        [InlineData("ร้านปิดแล้ว", "กด N เพื่อไปที่แผนที่", "ร้านปิดแล้ว. กด N เพื่อไปที่แผนที่")]
        [InlineData("ツールバー。", "Tab で売り場に戻ります。", "ツールバー。 Tab で売り場に戻ります。")]
        [InlineData("Your shop", null, "Your shop")]
        public void Join_PutsOneFullStopBetweenSentences(string message, string hint, string expected)
        {
            Assert.Equal(expected, TextCleaner.Join(". ", message, hint));
        }

        [Theory]
        [InlineData("<b>Candy</b>", "Candy")]
        [InlineData("<color=#ff0000>Red</color> text", "Red text")]
        [InlineData("<size=120%>Big</size>", "Big")]
        [InlineData("a<br>b", "a b")]
        [InlineData("  many   spaces \n here ", "many spaces here")]
        [InlineData("<sprite=3> icon", "icon")]
        [InlineData("<s>-Shelf</s>", "-Shelf")]
        // (Moving text since game 0.8.1: as written in the game's tables, and as the game puts it on its labels.)
        [InlineData("Go to <wave>the shop</wave> <pulse>now</pulse>!", "Go to the shop now!")]
        [InlineData("Go to <link=\"wave\">the shop</link> <link=\"pulse\">now</link>!", "Go to the shop now!")]
        public void Clean_RemovesRichTextAndNormalisesWhitespace(string raw, string expected)
        {
            Assert.Equal(expected, TextCleaner.Clean(raw));
        }

        [Fact]
        public void Clean_KeepsAngleBracketsThatAreNotTags()
        {
            Assert.Equal("Profit < 0 baht", TextCleaner.Clean("Profit < 0 baht"));
        }

        [Fact]
        public void Clean_ConvertsLiteralNewlineEscapes()
        {
            Assert.Equal("first line second line", TextCleaner.Clean("first line\\n second line"));
        }

        [Theory]
        [InlineData("No translation found for 'Exit' in MainMenu", "Exit")]
        [InlineData("Key 'Phase Morning' not found in table 'MainInterface'", "Phase Morning")]
        public void Clean_ReplacesMissingTranslationPlaceholdersWithTheKey(string raw, string expected)
        {
            Assert.Equal(expected, TextCleaner.Clean(raw));
        }

        [Fact]
        public void Clean_NullIsEmpty()
        {
            Assert.Equal(string.Empty, TextCleaner.Clean(null));
        }

        [Theory]
        [InlineData("", true)]
        [InlineData("   ", true)]
        [InlineData("---", true)]
        [InlineData("x", false)]
        [InlineData("๑", false)]
        public void IsBlank(string s, bool blank)
        {
            Assert.Equal(blank, TextCleaner.IsBlank(s));
        }

        [Fact]
        public void Join_SkipsBlanksAndRepeats()
        {
            Assert.Equal("Shelf, Candy", TextCleaner.Join(", ", "Shelf", "", null, "shelf", "Candy"));
        }

        [Fact]
        public void ATextThePlayerTypedIsNotTakenForACaptionOfTheGame()
        {
            try
            {
                Loc.SetLanguage("th");
                foreach (string name in new[] { "Day 5", "Max", "Money", "None" })
                {
                    Assert.NotEqual(name, TextCleaner.Clean(name));
                    Assert.Equal(name, TextCleaner.CleanOwn("  <b>" + name + "</b> "));
                    // As a save is read: its name, then the rest; the line is cleaned once more before it is said.
                    string line = TextCleaner.JoinCleaned(", ", TextCleaner.CleanOwn(name), "2026");
                    Assert.Equal(name + ", 2026", line);
                    Assert.Equal(line, TextCleaner.Clean(line));
                }
            }
            finally
            {
                Loc.SetLanguage("en");
            }
        }

        [Fact]
        public void Join_DoesNotDoublePunctuation()
        {
            Assert.Equal("Dear grandchild, I have news", TextCleaner.Join(", ", "Dear grandchild,", "I have news"));
            Assert.Equal("Nothing bought today. 2 of 7", TextCleaner.Join(", ", "Nothing bought today.", "2 of 7"));
        }

        [Theory]
        [InlineData("CloseButton", "close")]
        [InlineData("Btn_NextPhase (1)", "next phase")]
        [InlineData("TC_x2", "tc x 2")]
        [InlineData("nextPhaseButton", "next phase")]
        [InlineData("Load Game", "load game")]
        public void HumanizeName(string name, string expected)
        {
            Assert.Equal(expected, TextCleaner.HumanizeName(name));
        }

        [Theory]
        [InlineData("Done.", true)]
        [InlineData("Done", false)]
        [InlineData("เสร็จแล้ว!", true)]
        [InlineData("終わり。", true)]
        [InlineData("", false)]
        public void EndsWithPunctuation(string s, bool expected)
        {
            Assert.Equal(expected, TextCleaner.EndsWithPunctuation(s));
        }

        [Theory]
        [InlineData("My dear grandchild, If you read this. Granny", "My dear grandchild,. If you read this, Granny.", true)]
        [InlineData("ถึงหลานรัก, ยาย", "ถึงหลานรัก. ยาย", true)]
        [InlineData("Page 1", "Page 2", false)]
        [InlineData("Page", "Page 2", false)]
        [InlineData("Page", null, false)]
        public void SameWords_IgnoresPunctuationOnly(string a, string b, bool same)
        {
            Assert.Equal(same, TextCleaner.SameWords(a, b));
        }
    }
}
