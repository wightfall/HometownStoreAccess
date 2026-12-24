using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class RestockTests
    {
        [Fact]
        public void AShelfWithEmptyAndSoldOutSlotsSaysWhatFitsIt()
        {
            // A wooden half-shelf: 4 slots, candy in one, instant noodles locked and sold out.
            var slots = new List<ShelfSlot> { new ShelfSlot("Candy", 22), new ShelfSlot("Noodles", 0, locked: true) };
            var canHold = new List<string> { "Candy", "Bread", "Noodles", "Rice" };
            var stock = new Dictionary<string, int> { ["Bread"] = 10, ["Noodles"] = 5, ["Water"] = 3 };
            ShelfNeed need = Restock.Check(4, slots, canHold, stock);
            Assert.True(need.HasRoom);
            Assert.Equal(3, need.EmptySlots);
            Assert.Equal(new[] { "Noodles" }, need.SoldOut.ToArray());
            // The sold out goods first, then the others it can hold; the water does not go on it.
            Assert.Equal(new[] { "Noodles:5", "Bread:10" }, need.Have.Select(kv => kv.Key + ":" + kv.Value).ToArray());
        }

        [Fact]
        public void ASlotLockedToOtherGoodsIsNoRoomForTheRest()
        {
            var slots = new List<ShelfSlot> { new ShelfSlot("Candy", 22), new ShelfSlot("Noodles", 0, locked: true) };
            var canHold = new List<string> { "Candy", "Bread", "Noodles" };
            ShelfNeed need = Restock.Check(2, slots, canHold, new Dictionary<string, int> { ["Bread"] = 10 });
            Assert.True(need.HasRoom);
            Assert.Empty(need.Have);
            need = Restock.Check(2, slots, canHold, new Dictionary<string, int> { ["Bread"] = 10, ["Noodles"] = 5 });
            Assert.Equal(new[] { "Noodles" }, need.Have.Select(kv => kv.Key).ToArray());
        }

        [Fact]
        public void AFullShelfHasNoRoom()
        {
            var slots = new List<ShelfSlot> { new ShelfSlot("Candy", 1), new ShelfSlot("Bread", 3) };
            ShelfNeed need = Restock.Check(2, slots, new List<string> { "Candy" }, new Dictionary<string, int> { ["Candy"] = 9 });
            Assert.False(need.HasRoom);
            Assert.Equal(0, need.EmptySlots);
            Assert.Empty(need.SoldOut);
        }

        [Fact]
        public void NothingAtHandForAnEmptyShelf()
        {
            ShelfNeed need = Restock.Check(3, new List<ShelfSlot>(), new List<string> { "Ice" }, new Dictionary<string, int> { ["Candy"] = 4, ["Ice"] = 0 });
            Assert.Equal(3, need.EmptySlots);
            Assert.Empty(need.Have);
            Assert.True(Restock.Check(1, null, null, null).HasRoom);
        }
    }

    public class WishTallyTests
    {
        [Fact]
        public void TheMostAskedForComeFirst()
        {
            var t = new WishTally();
            Assert.False(t.Any);
            foreach (string wish in new[] { "Ice", "Stationery", "Stationery", "Bread", "Stationery", "Bread", null }) t.Add(wish);
            Assert.Equal(new[] { "Stationery:3", "Bread:2", "Ice:1" }, t.Entries().Select(kv => kv.Key + ":" + kv.Value).ToArray());
            Assert.Equal(2, t.Count("Bread"));
            Assert.Equal(0, t.Count("Candy"));
            // Asked for as often: the one asked for first comes first.
            var u = new WishTally();
            u.Add("B");
            u.Add("A");
            Assert.Equal(new[] { "B", "A" }, u.Entries().Select(kv => kv.Key).ToArray());
            t.Clear();
            Assert.False(t.Any);
            Assert.Empty(t.Entries());
        }
    }
}
