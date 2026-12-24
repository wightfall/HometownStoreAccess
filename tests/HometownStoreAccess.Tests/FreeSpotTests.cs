using System.Collections.Generic;
using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class FreeSpotTests
    {
        private static int? Find(int want, int width, params int[] taken)
        {
            var set = new HashSet<int>(taken);
            return FreeSpot.Nearest(want, width, 0, 11, c => !set.Contains(c));
        }

        [Fact]
        public void AFreePlaceIsKept() => Assert.Equal(4, Find(4, 2));

        // The save this was found in: the shelf stood at cell 9, the next building begins at cell 10.
        [Fact]
        public void TheNearestFreePlaceIsTaken() => Assert.Equal(8, Find(9, 2, 6, 7, 10, 11));

        [Fact]
        public void RightOfItWhenThatIsNearer() => Assert.Equal(6, Find(5, 2, 0, 1, 2, 3, 4, 5));

        [Fact]
        public void NeverOverTheEdge()
        {
            Assert.Equal(10, Find(11, 2));
            Assert.Equal(0, Find(-7, 3));
        }

        [Fact]
        public void NoRoomIsNull() => Assert.Null(Find(4, 2, 1, 3, 5, 7, 9, 11));
    }
}
