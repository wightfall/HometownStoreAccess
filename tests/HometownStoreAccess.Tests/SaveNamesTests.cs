using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class SaveNamesTests
    {
        private static readonly string[] Saves = { "AutoSave", "Day1", "Day10" };

        [Theory]
        [InlineData("autosave", "AutoSave")]
        [InlineData("Day1", "Day1")]
        [InlineData("DAY10", "Day10")]
        [InlineData("Day2", null)]
        public void FindsTheSameFile(string typed, string expected) => Assert.Equal(expected, SaveNames.Existing(Saves, typed));

        [Fact]
        public void NoSavesYet() => Assert.Null(SaveNames.Existing(null, "Day1"));

        [Theory]
        [InlineData("Day2", "Day2")]
        [InlineData("autosave", "autosave0")]
        [InlineData("day1", "day11")] // day10 is taken by Day10
        public void UniqueIgnoresCase(string typed, string expected) => Assert.Equal(expected, SaveNames.Unique(Saves, typed));

        [Theory]
        [InlineData(7.5f, "7.5")]
        [InlineData(8f, "8")]
        [InlineData(12.25f, "12.25")]
        [InlineData(1000f, "1000")]
        public void PricesKeepTheirDecimals(float price, string expected) => Assert.Equal(expected, PriceText.Each(price));
    }
}
