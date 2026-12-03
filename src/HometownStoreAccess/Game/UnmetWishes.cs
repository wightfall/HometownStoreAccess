using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using HometownStoreAccess.Core;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// Goods customers asked for and did not find during the shop day, as the game's message box showed
    /// them ("why don't you have Stationery?"), gathered for the evening's shopping (setting UnmetWishes):
    /// a line on the map and "asked for" on a shop's goods. Counted again from when the shop opens.
    /// </summary>
    internal static class UnmetWishes
    {
        private static readonly WishTally Tally = new WishTally();
        private static readonly Dictionary<string, Item> Items = new Dictionary<string, Item>();

        public static bool On => Plugin.Settings != null && Plugin.Settings.ShowUnmetWishes.Value;
        public static bool Any => On && Tally.Any;

        public static void Add(Item item)
        {
            if (item == null) return;
            Items[item.name] = item;
            Tally.Add(item.name);
        }

        public static void Clear()
        {
            Tally.Clear();
            Items.Clear();
        }

        /// <summary>"Customers asked for, not found: Stationery (3), Ice (1)"; null when off or none.</summary>
        public static string Line()
        {
            if (!On || !Tally.Any) return null;
            string list = string.Join(", ", Tally.Entries().Select(kv => Loc.Get("wish_entry", Items.TryGetValue(kv.Key, out Item it) ? GameText.Name(it) : kv.Key, kv.Value)).ToArray());
            return Loc.Get("unmet_wishes", list);
        }

        /// <summary>"asked for: 3" for goods in a shop; null when off or not asked for.</summary>
        public static string ForProduct(Item item)
        {
            if (!On || item == null) return null;
            int n = Tally.Count(item.name);
            return n > 0 ? Loc.Get("wish_asked", n) : null;
        }
    }

    /// <summary>Counts a "why don't you have X?" line, only when the game showed it (not when the message box is off, full, or it repeats).</summary>
    [HarmonyPatch(typeof(MessageBoxPanel), nameof(MessageBoxPanel.SentNeedItemMessage))]
    internal static class UnmetWishPatch
    {
        private static void Prefix(MessageBoxPanel __instance, out int __state) =>
            __state = __instance != null && __instance.messageParent != null ? __instance.messageParent.childCount : int.MaxValue;

        private static void Postfix(MessageBoxPanel __instance, Item itemThatNeed, int __state)
        {
            if (itemThatNeed == null || __instance == null || __instance.messageParent == null || __instance.messageParent.childCount <= __state) return;
            UnmetWishes.Add(itemThatNeed);
        }
    }
}
