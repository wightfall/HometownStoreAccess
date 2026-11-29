using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Core;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// What a sighted player sees of the shelves at a glance: the restock check (S on the shop floor,
    /// Ctrl+S in lists) says every shelf with empty slots, in the order the floor goes, with the goods at
    /// hand it can hold; and All stock's Ctrl+I says which shelves hold a kind of goods.
    /// </summary>
    internal static class RestockCheck
    {
        private const int MaxGoodsSaid = 5;

        /// <summary>The shelves as the floor goes (the upper row first, left to right), with where each stands.</summary>
        private static List<KeyValuePair<ShelfObject, string>> Shelves()
        {
            var list = new List<KeyValuePair<ShelfObject, string>>();
            FloorCursor.Refresh();
            StoreFloor floor = FloorCursor.Floor;
            if (floor == null) return list;
            bool twoRows = floor.Rows.Count > 1;
            var seen = new HashSet<string>();
            foreach (FloorRow row in floor.Rows)
            {
                for (int i = 0; i < row.Cells.Count; i++)
                {
                    FloorCell cell = row.Cells[i];
                    if (cell.Occupant == null || !seen.Add(cell.Occupant)) continue;
                    if (!(floor.BuildingAt(row, cell.X) is ShelfObject shelf) || shelf.ShelfInventory == null) continue;
                    // As the cursor says it: the cell the shelf starts at (with its row, in a shop with two).
                    string where = TextCleaner.Join(", ", twoRows ? StoreFloor.RowName(row) : null, Loc.Get("cell_position", i + 1, row.Cells.Count));
                    list.Add(new KeyValuePair<ShelfObject, string>(shelf, where));
                }
            }
            return list;
        }

        /// <summary>Goods in storage and on the delivery truck, by name, with the items for their names.</summary>
        private static Dictionary<string, int> AtHand(Dictionary<string, Item> items)
        {
            var stock = new Dictionary<string, int>();
            ResourceManager rm = ResourceManager.Instance;
            if (rm == null) return stock;
            foreach (Inventory inv in new[] { rm.storage, rm.delivery })
            {
                if (inv == null) continue;
                foreach (KeyValuePair<Item, int> kv in inv.SummaryItemDictionary())
                {
                    if (kv.Key == null || kv.Value <= 0) continue;
                    items[kv.Key.name] = kv.Key;
                    stock[kv.Key.name] = (stock.TryGetValue(kv.Key.name, out int n) ? n : 0) + kv.Value;
                }
            }
            return stock;
        }

        private static string Name(Dictionary<string, Item> items, string key) => items.TryGetValue(key, out Item it) ? GameText.Name(it) : key;

        /// <summary>"Shelves with room: 2. Wooden half-shelf, cell 2 of 12: 2 of 4 slots empty, sold out: ..., you have ...".</summary>
        public static string Summary()
        {
            if (BuildingSystem.Instance == null || ResourceManager.Instance == null) return Loc.Get("not_available_now");
            var items = new Dictionary<string, Item>();
            Dictionary<string, int> stock = AtHand(items);
            var lines = new List<string>();
            foreach (KeyValuePair<ShelfObject, string> entry in Shelves())
            {
                ShelfObject shelf = entry.Key;
                Inventory inv = shelf.ShelfInventory;
                var slots = new List<ShelfSlot>();
                foreach (ItemSlotData s in inv.ItemList)
                {
                    if (s == null) continue;
                    if (s.ID != null) items[s.ID.name] = s.ID;
                    slots.Add(new ShelfSlot(s.ID != null ? s.ID.name : null, s.currentAmount, s.isLocked));
                }
                var canHold = new List<string>();
                if (shelf.ShelfID != null)
                {
                    foreach (Item it in shelf.ShelfID.storeAbleItems)
                    {
                        if (it == null) continue;
                        items[it.name] = it;
                        canHold.Add(it.name);
                    }
                }
                ShelfNeed need = Restock.Check(inv.slotLimit, slots, canHold, stock);
                if (!need.HasRoom) continue;
                string have;
                if (need.Have.Count == 0) have = Loc.Get("restock_have_none");
                else
                {
                    string goods = string.Join(", ", need.Have.Take(MaxGoodsSaid).Select(kv => Loc.Get("item_stack", Name(items, kv.Key), kv.Value)).ToArray());
                    if (need.Have.Count > MaxGoodsSaid) goods = TextCleaner.Join(", ", goods, Loc.Get("restock_more", need.Have.Count - MaxGoodsSaid));
                    have = Loc.Get("restock_have", goods);
                }
                string soldOut = need.SoldOut.Count > 0 ? Loc.Get("restock_sold_out", string.Join(", ", need.SoldOut.Select(k => Name(items, k)).ToArray())) : null;
                lines.Add(TextCleaner.Join(", ", GameText.Name(shelf.ID), entry.Value, Loc.Get("restock_empty", need.EmptySlots, need.SlotLimit), soldOut, have));
            }
            if (lines.Count == 0) return Loc.Get("restock_none");
            return TextCleaner.Join(". ", Loc.Get("restock_count", lines.Count), string.Join(". ", lines.ToArray()));
        }

        /// <summary>"On shelves: Wooden half-shelf, cell 2 of 12: 22"; null when no shelf holds it.</summary>
        public static string WhereOnShelves(Item item)
        {
            if (item == null) return null;
            var parts = new List<string>();
            foreach (KeyValuePair<ShelfObject, string> entry in Shelves())
            {
                int n = entry.Key.ShelfInventory.ItemList.Where(s => s != null && s.ID == item).Sum(s => s.currentAmount);
                if (n > 0) parts.Add(Loc.Get("shelf_holding", GameText.Name(entry.Key.ID), entry.Value, n));
            }
            return parts.Count == 0 ? null : Loc.Get("on_shelves_where", string.Join("; ", parts.ToArray()));
        }

        /// <summary>Whether a shelf has an empty slot (the scanner's "Shelves with room").</summary>
        public static bool HasRoom(ShelfObject shelf) =>
            shelf != null && shelf.ShelfInventory != null && shelf.ShelfInventory.FilledSlotCount() < shelf.ShelfInventory.slotLimit;
    }
}
