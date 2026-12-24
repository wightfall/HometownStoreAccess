using System;
using System.Collections.Generic;
using System.Linq;

namespace HometownStoreAccess.Core
{
    /// <summary>One slot of a shelf: the goods in it (or locked to it), how many, and its lock.</summary>
    public struct ShelfSlot
    {
        public string Item;
        public int Amount;
        public bool Locked;

        public ShelfSlot(string item, int amount, bool locked = false)
        {
            Item = item;
            Amount = amount;
            Locked = locked;
        }
    }

    /// <summary>What a shelf has room for, and the goods at hand that it can hold.</summary>
    public sealed class ShelfNeed
    {
        /// <summary>Slots with nothing in them: free ones and locked ones whose goods ran out.</summary>
        public int EmptySlots;
        public int SlotLimit;
        /// <summary>The goods of locked slots that ran out (only those goods go back there).</summary>
        public List<string> SoldOut = new List<string>();
        /// <summary>Goods the shelf can hold that are in storage or on the truck, with how many.</summary>
        public List<KeyValuePair<string, int>> Have = new List<KeyValuePair<string, int>>();

        public bool HasRoom => EmptySlots > 0;
    }

    /// <summary>The restock check: which shelves have empty slots, and what there is to fill them with.</summary>
    public static class Restock
    {
        /// <param name="slotLimit">How many slots the shelf has.</param>
        /// <param name="slots">Its slots as the game keeps them (locked ones stay with nothing in them).</param>
        /// <param name="canHold">The goods it can hold, in the shelf's own order.</param>
        /// <param name="stock">Goods in storage and on the truck, by name.</param>
        public static ShelfNeed Check(int slotLimit, IList<ShelfSlot> slots, IList<string> canHold, IDictionary<string, int> stock)
        {
            var need = new ShelfNeed { SlotLimit = Math.Max(0, slotLimit) };
            slots = slots ?? new List<ShelfSlot>();
            int filled = slots.Count(s => s.Amount > 0);
            need.EmptySlots = Math.Max(0, need.SlotLimit - filled);
            need.SoldOut = slots.Where(s => s.Locked && s.Amount <= 0 && !string.IsNullOrEmpty(s.Item)).Select(s => s.Item).Distinct().ToList();
            if (stock == null) return need;
            // The goods a locked slot waits for first, then the rest the shelf can hold: those only fit a slot that is
            // not locked to other goods.
            bool open = need.SlotLimit > slots.Count(s => s.Amount > 0 || s.Locked);
            foreach (string item in need.SoldOut.Concat(open && canHold != null ? canHold : new List<string>()).Distinct())
            {
                if (item != null && stock.TryGetValue(item, out int n) && n > 0) need.Have.Add(new KeyValuePair<string, int>(item, n));
            }
            return need;
        }
    }
}
