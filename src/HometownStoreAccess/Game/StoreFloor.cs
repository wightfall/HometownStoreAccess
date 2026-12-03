using System.Collections.Generic;
using HometownStoreAccess.Core;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace HometownStoreAccess.Game
{
    /// <summary>Snapshot of the shop floor (rows of cells, buildings, delivery truck) built from the game's tilemaps.</summary>
    internal sealed class StoreFloor
    {
        public const string DeliveryKey = "delivery";

        public readonly List<FloorRow> Rows = new List<FloorRow>();
        public readonly Dictionary<string, BuildingObject> Buildings = new Dictionary<string, BuildingObject>();
        public DeliveryObject Delivery;

        public static string KeyOf(BuildingObject b) => b == null ? null : "b" + b.GetInstanceID();

        public static StoreFloor Capture()
        {
            var floor = new StoreFloor();
            BuildingSystem bs = BuildingSystem.Instance;
            if (bs == null || bs.AreaTilemap == null) return floor;
            Tilemap area = bs.AreaTilemap;
            BoundsInt bounds = area.cellBounds;

            var occupancy = new Dictionary<Vector2Int, string>();
            foreach (BuildingObject b in bs.allBuildings)
            {
                if (b == null) continue;
                string key = KeyOf(b);
                floor.Buildings[key] = b;
                BoundsInt a = b.AreaTemp;
                for (int x = a.xMin; x < a.xMax; x++)
                {
                    for (int y = a.yMin; y < a.yMax; y++) occupancy[new Vector2Int(x, y)] = key;
                }
            }

            int width = bounds.xMax - bounds.xMin;
            TileBase[] rowTiles = width > 0 ? new TileBase[width] : System.Array.Empty<TileBase>();
            for (int y = bounds.yMax - 1; y >= bounds.yMin; y--)
            {
                int minX = int.MaxValue, maxX = int.MinValue;
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    TileBase t = area.GetTile(new Vector3Int(x, y, 0));
                    rowTiles[x - bounds.xMin] = t;
                    if (t != null)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                    }
                }
                if (minX > maxX) continue;
                var row = new FloorRow(y);
                for (int x = minX; x <= maxX; x++)
                {
                    TileBase tile = rowTiles[x - bounds.xMin];
                    CellKind kind = KindOf(tile);
                    occupancy.TryGetValue(new Vector2Int(x, y), out string occ);
                    row.Cells.Add(new FloorCell(x, kind, occ) { Stairs = kind == CellKind.None && IsStairs(tile) });
                }
                floor.Rows.Add(row);
            }

            DeliveryObject d = UI.SceneCache.Get<DeliveryObject>();
            if (d != null && IsDeliveryAvailable(d) && floor.Rows.Count > 0)
            {
                floor.Delivery = d;
                FloorRow bottom = floor.Rows[floor.Rows.Count - 1];
                bottom.Cells.Insert(0, new FloorCell(bottom.MinX - 1, CellKind.Special, DeliveryKey));
            }
            return floor;
        }

        /// <summary>The truck can be opened only while it is visible and its collider is enabled, as for a mouse click.</summary>
        public static bool IsDeliveryAvailable(DeliveryObject d)
        {
            if (d == null || !d.gameObject.activeInHierarchy) return false;
            var sr = d.GetComponent<SpriteRenderer>();
            var col = d.GetComponent<BoxCollider2D>();
            return sr != null && sr.color.a > 0.5f && col != null && col.enabled;
        }

        public static CellKind KindOf(TileBase tile)
        {
            if (tile == null) return CellKind.None;
            if (BuildingSystem.tileBases != null)
            {
                foreach (KeyValuePair<TileType, TileBase> kv in BuildingSystem.tileBases)
                {
                    if (kv.Value != tile) continue;
                    switch (kv.Key)
                    {
                        case TileType.White: return CellKind.ShopFloor;
                        case TileType.Yellow: return CellKind.BackRoom;
                        default: return CellKind.None;
                    }
                }
            }
            string n = tile.name.ToLowerInvariant();
            if (n.Contains("white")) return CellKind.ShopFloor;
            if (n.Contains("yellow")) return CellKind.BackRoom;
            return CellKind.None;
        }

        /// <summary>
        /// The game's brown tiles: the ends of the stairs between the shop floor and the back room in the
        /// shops with two rows (levels 3 to 5). Nothing can be built there.
        /// </summary>
        public static bool IsStairs(TileBase tile)
        {
            if (tile == null) return false;
            if (BuildingSystem.tileBases != null && BuildingSystem.tileBases.TryGetValue(TileType.Brown, out TileBase brown) && brown != null)
                return tile == brown;
            return tile.name.ToLowerInvariant().Contains("brown");
        }

        /// <summary>The kind of floor a building needs (mirrors BuildingSystem.TileTypeBuilding).</summary>
        public static CellKind RequiredKind(Building b) => b is Storage || b is Manufacture ? CellKind.BackRoom : CellKind.ShopFloor;

        public FloorRow RowAt(int y)
        {
            foreach (FloorRow r in Rows)
            {
                if (r.Y == y) return r;
            }
            return null;
        }

        public BuildingObject BuildingAt(FloorRow row, int x)
        {
            FloorCell c = row?.At(x);
            if (c?.Occupant == null || c.Occupant == DeliveryKey) return null;
            Buildings.TryGetValue(c.Occupant, out BuildingObject b);
            return b;
        }

        public static Vector3 CellCenter(int x, int y)
        {
            BuildingSystem bs = BuildingSystem.Instance;
            if (bs == null || bs.AreaTilemap == null) return Vector3.zero;
            return bs.AreaTilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));
        }

        public static int CellXOf(Vector3 world)
        {
            BuildingSystem bs = BuildingSystem.Instance;
            if (bs == null || bs.AreaTilemap == null) return 0;
            return bs.AreaTilemap.WorldToCell(world).x;
        }

        /// <summary>
        /// The row a world position belongs to: the one nearest its cell (a customer's position can sit a
        /// little above its row). Shops with two rows (levels 3 to 5) share the columns between them.
        /// </summary>
        public FloorRow RowOfWorld(Vector3 world)
        {
            if (Rows.Count == 0 || BuildingSystem.Instance == null || BuildingSystem.Instance.AreaTilemap == null) return null;
            int y = BuildingSystem.Instance.AreaTilemap.WorldToCell(world).y;
            FloorRow best = null;
            int bestDistance = int.MaxValue;
            foreach (FloorRow r in Rows)
            {
                int d = System.Math.Abs(r.Y - y);
                if (d < bestDistance) { bestDistance = d; best = r; }
            }
            return best;
        }

        /// <summary>Customers currently standing in the given cell of the given row.</summary>
        public List<CustomerObject> CustomersAt(FloorRow row, int x)
        {
            var list = new List<CustomerObject>();
            CustomerSpawnSystem css = CustomerSpawnSystem.Instance;
            if (css == null || row == null) return list;
            foreach (CustomerObject c in css.customerOnScreen)
            {
                if (c != null && CellXOf(c.transform.position) == x && RowOfWorld(c.transform.position) == row) list.Add(c);
            }
            return list;
        }

        /// <summary>All active employees currently on the shop floor.</summary>
        public static List<EmployeeObject> EmployeesOnScreen()
        {
            var list = new List<EmployeeObject>();
            EmployeeManager em = EmployeeManager.Instance;
            if (em == null || em.employeeProfilesList == null) return list;
            foreach (EmployeeProfile profile in em.employeeProfilesList)
            {
                if (profile == null) continue;
                EmployeeObject emp = em.GetEmployeeObject(profile);
                if (emp != null && emp.gameObject.activeInHierarchy) list.Add(emp);
            }
            return list;
        }

        /// <summary>Employees currently standing in the given cell of the given row.</summary>
        public List<EmployeeObject> EmployeesAt(FloorRow row, int x)
        {
            var list = new List<EmployeeObject>();
            if (row == null) return list;
            foreach (EmployeeObject e in EmployeesOnScreen())
            {
                if (e != null && CellXOf(e.transform.position) == x && RowOfWorld(e.transform.position) == row) list.Add(e);
            }
            return list;
        }

        /// <summary>"Back room" or "Shop floor": what a row is, said when the cursor changes row.</summary>
        public static string RowName(FloorRow row)
        {
            switch (FloorNav.MainKind(row))
            {
                case CellKind.BackRoom: return Loc.Get("row_back_room");
                case CellKind.ShopFloor: return Loc.Get("row_shop_floor");
                default: return null;
            }
        }
    }
}
