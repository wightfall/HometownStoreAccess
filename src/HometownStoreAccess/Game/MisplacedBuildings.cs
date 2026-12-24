using System;
using System.Collections.Generic;
using HometownStoreAccess.Core;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// Up to version 1.5.8 the mod could place a building beside its cells (see <see cref="Placement"/>), and it was
    /// saved there. As such a save loads, the game takes the cells at that point, and when another building has one of
    /// them, it leaves the building out, with all that is in it. Up to 1.5.9 a click of the mouse while the keyboard
    /// placed a building could also save it on cells that were taken, or not for it. Here such a building gets the
    /// nearest free cells first; without any, it goes back into the blueprints and its goods into the storage, or onto the truck.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(BuildingSystem), nameof(BuildingSystem.LoadData))]
    internal static class MisplacedBuildings
    {
        private static void Prefix(BuildingSystem __instance, SaveGameData data)
        {
            try
            {
                Repair(__instance, data.buildingSystemSaveData.allCurrentBuildings);
            }
            catch (Exception e)
            {
                Log.Error("Looking for misplaced buildings failed: " + e);
            }
        }

        private static readonly List<BuildingObjectData> NoRoom = new List<BuildingObjectData>();

        private static void Postfix(BuildingSystem __instance)
        {
            foreach (BuildingObjectData b in NoRoom)
            {
                try { PutAway(__instance, b); }
                catch (Exception e) { Log.Error("Putting " + b.ID.name + " into the blueprints failed: " + e); }
            }
            NoRoom.Clear();
        }

        /// <summary>
        /// Back into the blueprints, without making the building once more: the game's own way to take one away leaves
        /// goods out when a storage slot takes only some of a stack, and takes a storage's slots off twice.
        /// </summary>
        private static void PutAway(BuildingSystem bs, BuildingObjectData b)
        {
            bs.AddBlueprint(b.ID, 1, isNew: false);
            bool stored = false, onTruck = false;
            ResourceManager rm = ResourceManager.Instance;
            foreach (Inventory from in new[] { b.ShelfInventory, b.OutputInventory })
            {
                if (from?.ItemList == null) continue;
                foreach (ItemSlotData stack in from.ItemList)
                {
                    if (stack == null || stack.ID == null) continue;
                    int left = stack.currentAmount;
                    int room;
                    while (left > 0 && (room = Mathf.Min(left, rm.storage.AddableToFillExistsSlot(stack.ID))) > 0)
                    {
                        rm.storage.AddItem(stack.ID, room);
                        left -= room;
                        stored = true;
                    }
                    if (left <= 0) continue;
                    rm.delivery.AddItem(stack.ID, left);
                    onTruck = true;
                }
            }
            string goods = stored ? Loc.Get(onTruck ? "goods_put_both" : "goods_put_storage") : onTruck ? Loc.Get("goods_put_truck") : null;
            Speech.SpeechService.Say(TextCleaner.Join(". ", Loc.Get("no_room_for", GameText.Name(b.ID)), goods), false, MsgCategory.Notices);
        }

        private static void Repair(BuildingSystem bs, List<BuildingObjectData> buildings)
        {
            NoRoom.Clear();
            if (buildings == null || bs.AreaTilemap == null) return;
            var taken = new HashSet<Vector3Int>();
            var astray = new List<BuildingObjectData>();
            foreach (BuildingObjectData b in buildings)
            {
                if (b == null || b.ID == null) continue;
                Vector3Int cell = CellOf(bs, b);
                Vector3 off = b.Position - PositionAt(bs, cell, b.ID.sizeX);
                if (Mathf.Abs(off.x) > 0.01f || Mathf.Abs(off.y) > 0.01f || !Free(bs, taken, cell, b)) astray.Add(b);
                else Take(taken, cell, b.ID.sizeX);
            }
            if (astray.Count == 0) return;
            BoundsInt bounds = bs.AreaTilemap.cellBounds;
            foreach (BuildingObjectData b in astray)
            {
                Vector3Int cell = CellOf(bs, b);
                TileBase floor = FloorFor(bs, b);
                // Its own row first, then the others, the nearest one first.
                int? x = null;
                int rows = bounds.size.y + Mathf.Abs(cell.y - bounds.yMin);
                for (int away = 0; away <= rows && x == null; away++)
                {
                    for (int side = 0; side < (away == 0 ? 1 : 2) && x == null; side++)
                    {
                        int y = side == 0 ? cell.y - away : cell.y + away;
                        x = FreeSpot.Nearest(cell.x, b.ID.sizeX, bounds.xMin, bounds.xMax - 1,
                            c => bs.AreaTilemap.GetTile(new Vector3Int(c, y, 0)) == floor && !taken.Contains(new Vector3Int(c, y, 0)));
                        if (x != null) cell = new Vector3Int(x.Value, y, 0);
                    }
                }
                if (x == null)
                {
                    Log.Warn("No room for the misplaced building " + b.ID.name + " (it was saved at " + b.Position + "): back into the blueprints.");
                    buildings.Remove(b);
                    NoRoom.Add(b);
                    continue;
                }
                Vector3 now = PositionAt(bs, cell, b.ID.sizeX);
                Log.Info("Misplaced building " + b.ID.name + ": saved at " + b.Position + ", put at " + now);
                b.Position = now;
                Take(taken, cell, b.ID.sizeX);
            }
        }

        private static TileBase FloorFor(BuildingSystem bs, BuildingObjectData b) => BuildingSystem.tileBases[bs.TileTypeBuilding(b.ID)];

        /// <summary>Every cell is the right floor for the building, and no building before it in the save has it.</summary>
        private static bool Free(BuildingSystem bs, HashSet<Vector3Int> taken, Vector3Int cell, BuildingObjectData b)
        {
            TileBase floor = FloorFor(bs, b);
            for (int i = 0; i < b.ID.sizeX; i++)
            {
                var c = new Vector3Int(cell.x + i, cell.y, 0);
                if (taken.Contains(c) || bs.AreaTilemap.GetTile(c) != floor) return false;
            }
            return true;
        }

        // (Both as the game reckons in LoadData and FollowBuilding.)
        private static Vector3Int CellOf(BuildingSystem bs, BuildingObjectData b) =>
            bs.GetCellPositionOnGrid(b.Position - new Vector3(b.ID.sizeX - 1, 0f, 0f));

        private static Vector3 PositionAt(BuildingSystem bs, Vector3Int cell, int width)
        {
            Vector3 center = bs.AreaTilemap.GetCellCenterWorld(cell);
            return new Vector3(center.x + width - 1, center.y - bs.gridLayout.cellSize.y / 2f, 0f);
        }

        private static void Take(HashSet<Vector3Int> taken, Vector3Int cell, int width)
        {
            for (int i = 0; i < width; i++) taken.Add(new Vector3Int(cell.x + i, cell.y, 0));
        }
    }
}
