using System;
using System.Collections.Generic;

namespace HometownStoreAccess.Core
{
    public enum CellKind
    {
        /// <summary>Not buildable (wall, gap between rooms).</summary>
        None,
        /// <summary>White tiles: shelves, cashier and decorations.</summary>
        ShopFloor,
        /// <summary>Yellow tiles: storage and manufacturing.</summary>
        BackRoom,
        /// <summary>Point of interest outside the grid (the delivery truck).</summary>
        Special,
    }

    public sealed class FloorCell
    {
        public int X;
        public CellKind Kind;
        /// <summary>Identity of the building covering this cell, or null when free.</summary>
        public string Occupant;
        /// <summary>
        /// A not-buildable cell that is an end of the stairs between the two rows (the game's brown tiles,
        /// shop levels 3 to 5), not a wall.
        /// </summary>
        public bool Stairs;

        public FloorCell(int x, CellKind kind, string occupant = null)
        {
            X = x;
            Kind = kind;
            Occupant = occupant;
        }
    }

    /// <summary>One horizontal row of the shop, cells sorted by X without gaps.</summary>
    public sealed class FloorRow
    {
        public readonly int Y;
        public readonly List<FloorCell> Cells = new List<FloorCell>();

        public FloorRow(int y) { Y = y; }

        public int MinX => Cells.Count > 0 ? Cells[0].X : 0;
        public int MaxX => Cells.Count > 0 ? Cells[Cells.Count - 1].X : 0;

        public FloorCell At(int x)
        {
            int i = x - MinX;
            return i >= 0 && i < Cells.Count ? Cells[i] : null;
        }
    }

    /// <summary>Where a thing the scanner goes to is: its cell and its row.</summary>
    public struct ScanSpot
    {
        public readonly int X;
        public readonly int Y;

        public ScanSpot(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>Cursor movement over the shop floor.</summary>
    public static class FloorNav
    {
        /// <summary>
        /// What a row is mostly made of: shop floor or back room (shops with two rows, levels 3 to 5,
        /// have the back room on a row of its own). None when it has neither.
        /// </summary>
        public static CellKind MainKind(FloorRow row)
        {
            if (row == null) return CellKind.None;
            int shop = 0, back = 0;
            foreach (FloorCell c in row.Cells)
            {
                if (c.Kind == CellKind.ShopFloor) shop++;
                else if (c.Kind == CellKind.BackRoom) back++;
            }
            if (shop == 0 && back == 0) return CellKind.None;
            return back > shop ? CellKind.BackRoom : CellKind.ShopFloor;
        }

        /// <summary>
        /// The scanner's next thing. <paramref name="spots"/> are where the things are, in reading order
        /// (the upper row first, each row from left to right). <paramref name="current"/> is the thing the
        /// scanner went to last (-1 when none or gone); <paramref name="fromLast"/> says the cursor is still
        /// where the scanner put it, so the step goes on from that thing even if it has walked on since (a
        /// customer). Otherwise the cursor was moved by hand and the step goes on from the cursor
        /// (<paramref name="cx"/>, row <paramref name="cy"/>). Returns an index, or -1 or spots.Count past
        /// either end. <paramref name="skip"/> is a thing not to land on when going on from the cursor: the
        /// customer the scanner went to, who has walked on while the cursor stayed (they were just said).
        /// </summary>
        public static int ScanStep(IList<ScanSpot> spots, int current, bool fromLast, int cx, int cy, int direction, int skip = -1)
        {
            int dir = Math.Sign(direction);
            if (spots == null || spots.Count == 0 || dir == 0) return -1;
            if (fromLast && current >= 0 && current < spots.Count) return current + dir;
            if (dir > 0)
            {
                for (int i = 0; i < spots.Count; i++)
                {
                    if (i == skip) continue;
                    if (spots[i].Y < cy || (spots[i].Y == cy && spots[i].X > cx)) return i;
                }
                return spots.Count;
            }
            for (int i = spots.Count - 1; i >= 0; i--)
            {
                if (i == skip) continue;
                if (spots[i].Y > cy || (spots[i].Y == cy && spots[i].X < cx)) return i;
            }
            return -1;
        }

        /// <summary>
        /// The scanner's Customers category goes in the order the customers came in. When the one it went
        /// to last has left the shop, it goes on with whoever came in after them (or before them, going
        /// back). <paramref name="before"/> is the order at the last step, <paramref name="now"/> the order
        /// now (those still there keep their order; newcomers come last). Returns an index into
        /// <paramref name="now"/>, or -1 or now.Count past either end; null when the last one is unknown.
        /// </summary>
        public static int? ResumeInOrder(IList<string> before, string lastKey, IList<string> now, int direction)
        {
            if (before == null || now == null || lastKey == null) return null;
            int was = before.IndexOf(lastKey);
            if (was < 0) return null;
            // Nobody from then is still there (another day, or everyone has left): start again.
            var then = new HashSet<string>(before);
            bool anyLeft = false;
            foreach (string key in now)
            {
                if (then.Contains(key)) { anyLeft = true; break; }
            }
            if (!anyLeft) return null;
            var earlier = new HashSet<string>();
            for (int i = 0; i < was; i++) earlier.Add(before[i]);
            // Those who came in before the one who left are still the first ones in the list.
            int k = 0;
            foreach (string key in now)
            {
                if (earlier.Contains(key)) k++;
            }
            return direction > 0 ? k : k - 1;
        }

        /// <summary>Moves one cell; returns the same x when already at the edge.</summary>
        public static int Step(FloorRow row, int x, int direction)
        {
            if (row == null || row.Cells.Count == 0) return x;
            int target = x + Math.Sign(direction);
            if (target < row.MinX || target > row.MaxX) return Clamp(row, x);
            return target;
        }

        public static int Clamp(FloorRow row, int x)
        {
            if (row == null || row.Cells.Count == 0) return x;
            return Math.Max(row.MinX, Math.Min(row.MaxX, x));
        }

        /// <summary>
        /// Finds the first cell of the next (direction &gt; 0) or previous building, or of a special point,
        /// skipping the building under the cursor. Returns null when there is none.
        /// </summary>
        public static int? NextPointOfInterest(FloorRow row, int x, int direction)
        {
            if (row == null || row.Cells.Count == 0) return null;
            FloorCell here = row.At(x);
            string current = here?.Occupant;
            int dir = Math.Sign(direction);
            if (dir == 0) return null;
            for (int cx = x + dir; cx >= row.MinX && cx <= row.MaxX; cx += dir)
            {
                FloorCell c = row.At(cx);
                bool interesting = c.Kind == CellKind.Special || c.Occupant != null;
                if (!interesting) continue;
                if (c.Occupant != null && c.Occupant == current) continue;
                if (dir < 0 && c.Occupant != null)
                {
                    // Land on the left edge of the previous building.
                    int start = cx;
                    while (start - 1 >= row.MinX && row.At(start - 1).Occupant == c.Occupant) start--;
                    return start;
                }
                return cx;
            }
            return null;
        }

        /// <summary>Stereo position of a cell inside the row: -1 at the left end, +1 at the right end.</summary>
        public static float Pan(FloorRow row, int x)
        {
            if (row == null || row.Cells.Count <= 1) return 0f;
            float t = (float)(x - row.MinX) / (row.MaxX - row.MinX);
            return Math.Max(-1f, Math.Min(1f, t * 2f - 1f));
        }

        /// <summary>
        /// Checks whether a building of <paramref name="size"/> cells starting at <paramref name="x"/>
        /// fits: all cells exist, have the required kind and are free (or belong to <paramref name="ignoreOccupant"/>).
        /// </summary>
        public static PlacementCheck CheckPlacement(FloorRow row, int x, int size, CellKind required, string ignoreOccupant = null)
        {
            if (row == null) return new PlacementCheck(PlacementProblem.OutOfArea, null);
            for (int i = 0; i < Math.Max(1, size); i++)
            {
                FloorCell c = row.At(x + i);
                if (c == null || c.Kind == CellKind.None || c.Kind == CellKind.Special) return new PlacementCheck(PlacementProblem.OutOfArea, null);
                if (c.Kind != required) return new PlacementCheck(PlacementProblem.WrongArea, null);
                if (c.Occupant != null && c.Occupant != ignoreOccupant) return new PlacementCheck(PlacementProblem.Occupied, c.Occupant);
            }
            return new PlacementCheck(PlacementProblem.None, null);
        }

        /// <summary>First x (scanning right from the row start) where the building fits, or null.</summary>
        public static int? FirstFit(FloorRow row, int size, CellKind required, int preferX)
        {
            if (row == null) return null;
            if (CheckPlacement(row, preferX, size, required).Ok) return preferX;
            for (int cx = row.MinX; cx <= row.MaxX; cx++)
            {
                if (CheckPlacement(row, cx, size, required).Ok) return cx;
            }
            return null;
        }
    }

    public enum PlacementProblem
    {
        None,
        OutOfArea,
        WrongArea,
        Occupied,
    }

    public struct PlacementCheck
    {
        public readonly PlacementProblem Problem;
        public readonly string BlockingOccupant;

        public PlacementCheck(PlacementProblem problem, string blocking)
        {
            Problem = problem;
            BlockingOccupant = blocking;
        }

        public bool Ok => Problem == PlacementProblem.None;
    }
}
