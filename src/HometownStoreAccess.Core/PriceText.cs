using System.Globalization;

namespace HometownStoreAccess.Core
{
    /// <summary>A price for one piece, as the game shows it: "7.5" stays 7.5, "8" has no decimals.</summary>
    public static class PriceText
    {
        public static string Each(float price) => price.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
