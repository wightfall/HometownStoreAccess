using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class WeatherWordsTests
    {
        [Theory]
        [InlineData(0, "light")]
        [InlineData(39, "light")]
        [InlineData(40, "moderate")]
        [InlineData(69, "moderate")]
        [InlineData(70, "heavy")]
        [InlineData(100, "heavy")]
        public void StrengthMatchesThresholds(int intensity, string expected)
        {
            Assert.Equal(expected, WeatherWords.Strength(intensity));
        }

        [Theory]
        [InlineData("Clear", 0, "weather_clear")]
        [InlineData("Clear", 80, "weather_clear")]
        [InlineData("Rain", 10, "weather_rain_light")]
        [InlineData("Rain", 50, "weather_rain_moderate")]
        [InlineData("Rain", 90, "weather_rain_heavy")]
        [InlineData("Fog", 25, "weather_fog_light")]
        [InlineData("Fog", 55, "weather_fog_moderate")]
        [InlineData("Fog", 75, "weather_fog_heavy")]
        [InlineData("Snow", 50, null)]
        [InlineData("", 50, null)]
        [InlineData(null, 50, null)]
        public void KeyMatchesKindAndIntensity(string kind, int intensity, string expected)
        {
            Assert.Equal(expected, WeatherWords.Key(kind, intensity));
        }

        [Fact]
        public void EveryWeatherKeyExistsInAllLanguages()
        {
            string[] keys =
            {
                WeatherWords.Key("Clear", 0),
                WeatherWords.Key("Rain", 10),
                WeatherWords.Key("Rain", 50),
                WeatherWords.Key("Rain", 80),
                WeatherWords.Key("Fog", 10),
                WeatherWords.Key("Fog", 50),
                WeatherWords.Key("Fog", 80),
            };
            foreach (string lang in Loc.SupportedLanguages)
            {
                foreach (string k in keys)
                {
                    Assert.True(Loc.Has(lang, k), "Missing " + k + " in " + lang);
                }
            }
        }
    }
}
