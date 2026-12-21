using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    /// <summary>The marks that tell whether a game line is still the one a translation was made for.</summary>
    public class LineMarkTests
    {
        private const string Line = "Put the new shelf next to the door, then open the shop.";

        [Theory]
        [InlineData(Line)]
        [InlineData("put the new shelf next to the door - then OPEN the shop!")]
        [InlineData("Put the new shelf next to the door,\\nthen open the shop.")]
        [InlineData("Put the new shelf next to the door,\nthen open the shop.")]
        public void CaseMarksAndLineBreaksDoNotMatter(string now) => Assert.Equal(LineMark.Of(Line), LineMark.Of(now));

        [Theory]
        [InlineData("Put the new shelves next to the door, then open the shop.")]
        [InlineData("Put the new shelf close to the door, then open the shop.")]
        public void ACorrectedWordKeepsTheTranslation(string now)
        {
            Assert.NotEqual(LineMark.Of(Line), LineMark.Of(now));
            Assert.True(LineMark.Fits(LineMark.Of(Line), now));
        }

        [Theory]
        [InlineData("The customers pay here.")]
        [InlineData("Close the shop, then go to the map.")]
        [InlineData("....")]
        [InlineData("")]
        public void AnotherLineUnderTheSameKeyDoesNot(string now) => Assert.False(LineMark.Fits(LineMark.Of(Line), now));

        [Fact]
        public void LinesWithoutWordsFitOnlyEachOther()
        {
            Assert.Equal(LineMark.NoWords, LineMark.Of("....."));
            Assert.Equal(LineMark.NoWords, LineMark.Of(null));
            Assert.True(LineMark.Fits(LineMark.NoWords, "!!!"));
            Assert.False(LineMark.Fits(LineMark.NoWords, "Great!"));
        }

        [Theory]
        [InlineData("Great!", "Great", true)]
        [InlineData("Great!", "Wait", false)]
        [InlineData("Go home", "Go away", false)]
        public void ShortLinesAreComparedToo(string was, string now, bool fits) => Assert.Equal(fits, LineMark.Fits(LineMark.Of(was), now));

        [Theory]
        [InlineData("สถานีตำรวจ", "สถาณีตำรวจ")]
        [InlineData("ของฝาก (พวงกุญแจช้าง)", "ของฝาก (พกจช้าง)")]
        [InlineData("ที่เก็บของ", "ที่่เก็บของ")]
        [InlineData("ที่เก็บของ", "ที่เก็บของ")]
        public void ASpellingFixIsACorrection(string fix, string games) => Assert.True(LineMark.IsCorrectionOf(fix, games));

        [Theory]
        [InlineData("ที่เก็บของ", "ชั้นวางสินค้าในร้าน")]
        [InlineData("お客さんを迎える前に、話しておくことがある。", "お客様を呼ぶボタンを押してください。")]
        [InlineData("Storage", "")]
        [InlineData(null, "Storage")]
        [InlineData("a", "b")]
        public void AnotherTextIsNot(string line, string games) => Assert.False(LineMark.IsCorrectionOf(line, games));

        [Fact]
        public void IgnoresRichTextTagsAndHandlesMalformedMarks()
        {
            string plain = "Open the shop now!";
            string tagged = "<wave><color=#fff>Open</color> <pulse>the</pulse> <b>shop</b> now!</wave>";
            Assert.Equal(LineMark.Of(plain), LineMark.Of(tagged));
            Assert.True(LineMark.Fits(LineMark.Of(plain), tagged));
            Assert.True(LineMark.Fits(LineMark.Of("candy candy shelf"), "candy shelf"));
            Assert.False(LineMark.Fits(null, plain));
            Assert.False(LineMark.Fits(string.Empty, plain));
            Assert.False(LineMark.Fits("ab", plain));
            Assert.False(LineMark.Fits("zzz", plain));
            Assert.True(LineMark.IsCorrectionOf("same", "same"));
        }

        [Fact]
        public void JaccardThresholdAcceptsThreeOfFiveAndRejectsHalf()
        {
            // 4 shared words / 6 union -> 2/3 >= 3/5 (fits); 2 shared / 4 union -> 1/2 < 3/5 (does not fit).
            string mark4 = LineMark.Of("alpha beta gamma delta");
            Assert.True(LineMark.Fits(mark4, "alpha beta gamma epsilon"));
            Assert.False(LineMark.Fits(mark4, "alpha beta epsilon zeta"));
        }
    }
}
