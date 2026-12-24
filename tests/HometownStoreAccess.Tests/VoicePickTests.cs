using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class VoicePickTests
    {
        private static readonly List<SpeechVoice> OneCore = new List<SpeechVoice>
        {
            new SpeechVoice("Microsoft David", "en-US"), new SpeechVoice("Microsoft Zira", "en-US"), new SpeechVoice("Microsoft Huihui", "zh-CN"),
            new SpeechVoice("Microsoft Tracy", "zh-HK"), new SpeechVoice("Microsoft Pattara", "th-TH"),
        };

        [Theory]
        [InlineData("en", 0, 0)]
        [InlineData("en", 1, 1)]
        [InlineData("th", 0, 4)]
        [InlineData("zh", 0, 3)]
        [InlineData("zh", 2, 2)]
        [InlineData("ja", 1, 1)]
        [InlineData("", 1, 1)]
        public void AutomaticSpeaksTheModsLanguage(string language, int own, int expected)
        {
            Assert.Equal(expected, VoicePick.Choose(OneCore, own, "Auto", language));
        }

        [Fact]
        public void TheChosenVoiceWins()
        {
            Assert.Equal(1, VoicePick.Choose(OneCore, 0, "microsoft zira", "th"));
            Assert.Equal(4, VoicePick.Choose(OneCore, 0, "No longer installed", "th"));
            Assert.Equal(-1, VoicePick.Choose(new List<SpeechVoice>(), -1, "Auto", "th"));
        }

        [Fact]
        public void ASapiNameTellsTheLanguageWhenTheTagIsWrong()
        {
            var huihui = new SpeechVoice("Microsoft Huihui Desktop - Chinese (Simplified)", "en-us");
            Assert.True(VoicePick.Speaks(huihui, "zh"));
            Assert.False(VoicePick.Speaks(huihui, "en"));
            Assert.True(VoicePick.Speaks(new SpeechVoice("Microsoft David Desktop - English (United States)", "en-us"), "en"));
        }

        [Fact]
        public void ASapiNameTellsAnAddedLanguageToo()
        {
            var helena = new SpeechVoice("Microsoft Helena Desktop - Spanish (Spain)", "en-us");
            Assert.True(VoicePick.Speaks(helena, "es"));
            Assert.True(VoicePick.Speaks(helena, "es-MX"));
            Assert.False(VoicePick.Speaks(helena, "en"));
            Assert.False(VoicePick.Speaks(helena, "fr"));
            Assert.True(VoicePick.Speaks(new SpeechVoice("Microsoft Jon Desktop - Norwegian (Bokm\u00E5l)", "en-us"), "nb"));
            // A name that tells no language: the tag decides.
            Assert.True(VoicePick.Speaks(new SpeechVoice("Voice - My own", "es-ES"), "es"));
            var voices = new List<SpeechVoice> { new SpeechVoice("Microsoft David Desktop - English (United States)", "en-us"), helena };
            Assert.Equal(1, VoicePick.Choose(voices, 0, "Auto", "es"));
            Assert.Equal(0, VoicePick.Choose(voices, 1, "Auto", "en"));
        }

        [Fact]
        public void PercentsAndSeconds()
        {
            Assert.Null(VoicePick.Percent("Auto"));
            Assert.Null(VoicePick.Percent("150"));
            Assert.Equal(0.7f, VoicePick.Percent("70"));
            Assert.Equal(0.5f, SettingNumber.Read("0.5", "1", 0f, 5f));
            Assert.Equal(0.5f, SettingNumber.Read("0,5", "1", 0f, 5f));
            Assert.Equal(5f, SettingNumber.Read("99", "1", 0f, 5f));
            Assert.Equal(1f, SettingNumber.Read("abc", "1", 0f, 5f));
        }

        [Fact]
        public void HoldTimeAndRepeatFollowTheSettings()
        {
            var m = new ControllerMapping { HoldTime = 1.5 };
            var x = new PadState { Buttons = PadButtons.X };
            m.Update(x, 0);
            Assert.Empty(m.Update(x, 1.4));
            Assert.Equal(new[] { PadAction.ActivateThird }, m.Update(x, 1.6));

            int Moves(string speed)
            {
                var r = new ControllerMapping();
                r.SetRepeat(speed);
                return Enumerable.Range(0, 200).Sum(i => r.Update(new PadState { Buttons = PadButtons.DPadDown }, i * 0.01).Count);
            }
            Assert.Equal(1, Moves("Off"));
            Assert.True(Moves("Slow") < Moves("Normal") && Moves("Normal") < Moves("Fast"));
            Assert.Equal(Moves("Normal"), Moves("nonsense"));
        }

        [Theory]
        [InlineData("th", "Thai")]
        [InlineData("es", "Spanish")]
        [InlineData("es-MX", "Spanish")]
        [InlineData("qqq", "qqq")]
        public void LanguagesAreNamedInEnglish(string code, string name)
        {
            Assert.Equal(name, VoicePick.EnglishName(code));
        }
    }
}
