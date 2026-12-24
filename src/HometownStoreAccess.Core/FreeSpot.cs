using System;

namespace HometownStoreAccess.Core
{
    /// <summary>Looks for room for a building on a row of cells.</summary>
    public static class FreeSpot
    {
        /// <summary>
        /// The first cell nearest to <paramref name="want"/> from which <paramref name="width"/> cells are free
        /// (the left one of two that are as near), or null when there is no such place between
        /// <paramref name="min"/> and <paramref name="max"/>.
        /// </summary>
        public static int? Nearest(int want, int width, int min, int max, Func<int, bool> isFree)
        {
            int farthest = Math.Max(Math.Abs(want - min), Math.Abs(max - want));
            for (int away = 0; away <= farthest; away++)
            {
                if (Fits(want - away, width, min, max, isFree)) return want - away;
                if (away > 0 && Fits(want + away, width, min, max, isFree)) return want + away;
            }
            return null;
        }

        private static bool Fits(int start, int width, int min, int max, Func<int, bool> isFree)
        {
            if (start < min || start + width - 1 > max) return false;
            for (int i = 0; i < width; i++)
            {
                if (!isFree(start + i)) return false;
            }
            return true;
        }
    }
}
