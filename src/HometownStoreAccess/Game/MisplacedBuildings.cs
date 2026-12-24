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
    /// them, it leaves the building out, with all that is in it. Here it gets the nearest free cells first.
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

        private static void Repair(BuildingSystem bs, List<BuildingObjectData> buildings)
        {
            if (buildings == null || bs.AreaTilemap == null) return;
            var taken = new HashSet<Vector3Int>();
            var astray = new List<BuildingObjectData>();
            foreach (BuildingObjectData b in buildings)
            {
                if (b == null || b.ID == null) continue;
                Vector3Int cell = CellOf(bs, b);
                Vector3 off = b.Position - PositionAt(bs, cell, b.ID.sizeX);
                if (Mathf.Abs(off.x) > 0.01f || Mathf.Abs(off.y) > 0.01f) astray.Add(b);
                else Take(taken, cell, b.ID.sizeX);
            }
            if (astray.Count == 0) return;
            BoundsInt bounds = bs.AreaTilemap.cellBounds;
            foreach (BuildingObjectData b in astray)
            {
                Vector3Int cell = CellOf(bs, b);
                TileBase floor = BuildingSystem.tileBases[bs.TileTypeBuilding(b.ID)];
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
                    Log.Warn("No room for the misplaced building " + b.ID.name + " (it was saved at " + b.Position + ").");
                    continue;
                }
                Vector3 now = PositionAt(bs, cell, b.ID.sizeX);
                Log.Info("Misplaced building " + b.ID.name + ": saved at " + b.Position + ", put at " + now);
                b.Position = now;
                Take(taken, cell, b.ID.sizeX);
            }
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
