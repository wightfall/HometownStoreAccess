using System.Globalization;

namespace HometownStoreAccess.Core
{
    /// <summary>Number settings kept as text, so the settings screen can offer a few values and the file any.</summary>
    public static class SettingNumber
    {
        /// <summary>The number in <paramref name="text"/> ("0.5", also "0,5"), kept within the limits; the default when it is none.</summary>
        public static float Read(string text, string fallback, float min, float max)
        {
            if (!TryRead(text, out float v) && !TryRead(fallback, out v)) v = min;
            return v < min ? min : v > max ? max : v;
        }

        private static bool TryRead(string text, out float value) =>
            float.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value);
    }
}
