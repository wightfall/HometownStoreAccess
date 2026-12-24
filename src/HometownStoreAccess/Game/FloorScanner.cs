using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Speech;
using UnityEngine;

namespace HometownStoreAccess.Game
{
    /// <summary>
    /// Shop-floor scanner. Things on the floor are grouped in categories (everything, shelves,
    /// storage and machines, cashiers, decorations, customers, free spots, delivery truck).
    /// Up/Down select the previous/next thing of the category and walk the cursor to it;
    /// Ctrl+Up/Down change category. Left/Right still walk one cell at a time.
    /// </summary>
    internal static class FloorScanner
    {
        public enum Category { All, Shelves, ShelvesWithRoom, StorageAndMachines, Cashiers, Decorations, Customers, Employees, FreeSpots, Delivery }

        private static readonly Category[] Order = (Category[])System.Enum.GetValues(typeof(Category));
        private static Category _category = Category.All;
        private static string _lastKey;
        // Where the scanner last put the cursor: tells a cursor moved by hand from a customer who walked on.
        private static int _lastX, _lastY;
        // The Customers category's order at the last step (to go on after a customer who has left).
        private static List<string> _lastOrder = new List<string>();

        public static void Reset()
        {
            _category = Category.All;
            _lastKey = null;
            _lastX = _lastY = 0;
            _lastOrder.Clear();
        }

        private struct Target
        {
            public string Key;
            public int X;
            public int Y;
            public string Label;
        }

        /// <summary>The customer or employee the scanner went to last, while the cursor has not been moved since; else null.</summary>
        public static Component PersonAtScan()
        {
            if (_lastKey == null || FloorCursor.Row == null || FloorCursor.X != _lastX || FloorCursor.Row.Y != _lastY) return null;
            foreach (EmployeeObject e in StoreFloor.EmployeesOnScreen())
            {
                if (_lastKey == "emp:" + e.GetInstanceID()) return e;
            }
            foreach (CustomerObject c in Contexts.CustomerInfo.InOrderOfArrival())
            {
                if (_lastKey == "cust:" + c.GetInstanceID()) return c;
            }
            return null;
        }

        public static string CategoryName(Category c) => Loc.Get("scan_" + c.ToString().ToLowerInvariant());

        public static void ChangeCategory(int direction)
        {
            FloorCursor.Refresh();
            int i = System.Array.IndexOf(Order, _category);
            int next = ChoiceStep.Step(i, Order.Length, direction, UI.NavSettings.Wrap, out bool atEdge);
            if (atEdge)
            {
                // "Wrap around" is off: the category stays at the end, as a choice does.
                AudioCues.Play(Cue.Edge);
                SpeechService.Say(TextCleaner.Join(", ", CategoryName(_category), Loc.Get("scan_count", Targets().Count)), true);
                return;
            }
            _category = Order[next];
            _lastKey = null;
            List<Target> t = Targets();
            AudioCues.Play(Cue.Wrap);
            SpeechService.Say(TextCleaner.Join(", ", CategoryName(_category), Loc.Get("scan_count", t.Count)), true);
        }

        /// <summary>Moves to the next (+1) or previous (-1) thing of the category, relative to the cursor.</summary>
        public static void Step(int direction)
        {
            FloorCursor.Refresh();
            List<Target> targets = Targets();
            if (targets.Count == 0)
            {
                AudioCues.Play(Cue.Edge);
                SpeechService.Say(Loc.Get("scan_none", CategoryName(_category)), true);
                return;
            }
            int current = _lastKey != null ? targets.FindIndex(t => t.Key == _lastKey) : -1;
            int next;
            int cx = FloorCursor.X, cy = FloorCursor.Row != null ? FloorCursor.Row.Y : FloorCursor.Y;
            // Customers walk about, so in their own category they go in the order they came in, on from the
            // last one wherever they are now.
            bool inOrder = _category == Category.Customers;
            // Elsewhere: on from the last thing while the cursor is on it, else from the cursor (things go
            // as the screen reads: the upper row first, left to right), so nothing is skipped when a customer
            // the scanner went to walks on.
            bool fromLast = current >= 0 && (inOrder || (targets[current].X == cx && targets[current].Y == cy));
            if (!fromLast && !inOrder)
            {
                // Not where the scanner went last (another category, a building just placed, the cursor
                // walked there): go on from the thing the cursor is on, if it is one of these. (Customers
                // go by the order they came in, so whoever stands at the cursor does not count there.)
                string here = FloorCursor.Cell != null ? FloorCursor.Cell.Occupant : null;
                int atCursor = targets.FindIndex(t => t.Y == cy && (t.X == cx || (here != null && t.Key == here)));
                if (atCursor >= 0)
                {
                    current = atCursor;
                    fromLast = true;
                }
            }
            int skip = -1;
            if (inOrder && current < 0)
            {
                // The one the scanner went to last has left the shop: on with whoever came in after them
                // (before them, going back); with no last one, the first (or the last).
                int? resume = FloorNav.ResumeInOrder(_lastOrder, _lastKey, targets.Select(t => t.Key).ToList(), direction);
                next = resume ?? (direction > 0 ? 0 : targets.Count - 1);
            }
            else
            {
                // A customer or employee the scanner went to who has walked on while the cursor stayed: not them again
                // straight away (they were just said).
                if (!fromLast && _lastKey != null && (_lastKey.StartsWith("cust:", System.StringComparison.Ordinal) || _lastKey.StartsWith("emp:", System.StringComparison.Ordinal)) && cx == _lastX && cy == _lastY)
                    skip = targets.FindIndex(t => t.Key == _lastKey);
                next = FloorNav.ScanStep(targets.Select(t => new ScanSpot(t.X, t.Y)).ToList(), current, fromLast, cx, cy, direction, skip);
            }
            if (Log.DebugEnabled)
            {
                Log.Debug("[scan] " + _category + " from " + cx + "," + cy + " last " + (_lastKey ?? "-") + (fromLast ? " (on it)" : string.Empty)
                    + (skip >= 0 ? " skipping it" : string.Empty) + " -> " + (next >= 0 && next < targets.Count ? targets[next].Key + " at " + targets[next].X + "," + targets[next].Y : "end")
                    + " | " + string.Join(" ", targets.Select(t => t.Key + "@" + t.X + "," + t.Y).ToArray()));
            }
            bool wrapped = false;
            if (next < 0 || next >= targets.Count)
            {
                if (!UI.NavSettings.Wrap)
                {
                    // "Wrap around" is off: nothing further that way. Stay, with the edge sound and (as a
                    // list says its item at the end) the thing the cursor is on.
                    AudioCues.Play(Cue.Edge, FloorNav.Pan(FloorCursor.Row, FloorCursor.X));
                    if (fromLast && !Placement.Active)
                        SpeechService.Say(TextCleaner.Join(", ", targets[current].Label, Position(current, targets.Count)), true);
                    return;
                }
                next = next < 0 ? targets.Count - 1 : 0;
                wrapped = true;
            }
            Target target = targets[next];
            _lastKey = target.Key;
            if (inOrder) _lastOrder = targets.Select(t => t.Key).ToList();
            FloorRow before = FloorCursor.Row;
            FloorCursor.SetPosition(target.X, target.Y);
            _lastX = FloorCursor.X;
            _lastY = FloorCursor.Row != null ? FloorCursor.Row.Y : FloorCursor.Y;
            // Taken to the other row of a shop with two rows: which one first, as Page Up and Page Down say.
            string row = before != null && FloorCursor.Row != null && before.Y != FloorCursor.Row.Y ? StoreFloor.RowName(FloorCursor.Row) : null;
            if (Placement.Active)
            {
                // (Its own cue says whether the building fits there: one sound for one step.)
                Placement.Moved(row);
                return;
            }
            AudioCues.Play(wrapped ? Cue.Wrap : Cue.BuildingHere, FloorNav.Pan(FloorCursor.Row, FloorCursor.X));
            SpeechService.Say(TextCleaner.Join(", ", row, target.Label, Position(next, targets.Count)), true);
        }

        /// <summary>"2 of 5", as lists say it: only with the setting Announce list positions.</summary>
        private static string Position(int index, int count) =>
            Plugin.Settings.AnnouncePosition.Value ? Loc.Get("position_of", index + 1, count) : null;

        private static List<Target> Targets()
        {
            var list = new List<Target>();
            StoreFloor floor = FloorCursor.Floor;
            foreach (FloorRow row in floor.Rows)
            {
                string lastOccupant = null;
                int freeStart = int.MinValue;
                CellKind freeKind = CellKind.None;
                foreach (FloorCell cell in row.Cells)
                {
                    if (cell.Kind == CellKind.Special)
                    {
                        if (_category == Category.All || _category == Category.Delivery)
                            list.Add(new Target { Key = "delivery", X = cell.X, Y = row.Y, Label = GameText.DeliverySummary(floor.Delivery) });
                        continue;
                    }
                    if (cell.Occupant != null)
                    {
                        freeStart = int.MinValue;
                        if (cell.Occupant == lastOccupant) continue;
                        lastOccupant = cell.Occupant;
                        BuildingObject b = floor.BuildingAt(row, cell.X);
                        if (b == null || !Matches(b)) continue;
                        list.Add(new Target { Key = cell.Occupant, X = cell.X, Y = row.Y, Label = GameText.BuildingSummary(b) });
                        continue;
                    }
                    lastOccupant = null;
                    if (_category == Category.FreeSpots && cell.Kind != CellKind.None)
                    {
                        // (Free shop floor right beside free back room is a second spot.)
                        if (freeStart == int.MinValue || cell.Kind != freeKind)
                        {
                            freeStart = cell.X;
                            freeKind = cell.Kind;
                            int length = 0;
                            for (int x = cell.X; row.At(x) != null && row.At(x).Occupant == null && row.At(x).Kind == cell.Kind; x++) length++;
                            string where = cell.Kind == CellKind.BackRoom ? Loc.Get("cell_back_room") : Loc.Get("cell_shop_floor");
                            list.Add(new Target { Key = "free:" + row.Y + ":" + cell.X, X = cell.X, Y = row.Y, Label = Loc.Get("scan_free_spot", where, length) });
                        }
                    }
                    else
                    {
                        freeStart = int.MinValue;
                    }
                }
            }
            if (_category == Category.All || _category == Category.Customers)
            {
                foreach (CustomerObject c in Contexts.CustomerInfo.InOrderOfArrival())
                {
                    int x = StoreFloor.CellXOf(c.transform.position);
                    // The customer's own row (a shop with two rows), not the cursor's.
                    FloorRow row = FloorCursor.Floor.RowOfWorld(c.transform.position) ?? FloorCursor.Row;
                    if (row == null) continue;
                    x = FloorNav.Clamp(row, x);
                    list.Add(new Target { Key = "cust:" + c.GetInstanceID(), X = x, Y = row.Y, Label = Contexts.CustomerInfo.Describe(c, false) });
                }
            }
            if (_category == Category.All || _category == Category.Employees)
            {
                foreach (EmployeeObject emp in StoreFloor.EmployeesOnScreen())
                {
                    int x = StoreFloor.CellXOf(emp.transform.position);
                    FloorRow row = FloorCursor.Floor.RowOfWorld(emp.transform.position) ?? FloorCursor.Row;
                    if (row == null) continue;
                    x = FloorNav.Clamp(row, x);
                    list.Add(new Target { Key = "emp:" + emp.GetInstanceID(), X = x, Y = row.Y, Label = GameText.EmployeeSummary(emp) });
                }
            }
            // Customers alone: in the order they came in (they walk about, see Step).
            if (_category == Category.Customers) return list;
            // As the screen reads: the upper row (the back room in a shop with two rows) first.
            return list.OrderByDescending(t => t.Y).ThenBy(t => t.X).ThenBy(t => t.Key).ToList();
        }

        private static bool Matches(BuildingObject b)
        {
            switch (_category)
            {
                case Category.All: return true;
                case Category.Shelves: return b is ShelfObject;
                case Category.ShelvesWithRoom: return b is ShelfObject room && RestockCheck.HasRoom(room);
                case Category.StorageAndMachines: return b is StorageObject || b is ManufactureObject;
                case Category.Cashiers: return b is CashierObject;
                case Category.Decorations: return !(b is ShelfObject) && !(b is StorageObject) && !(b is ManufactureObject) && !(b is CashierObject);
                default: return false;
            }
        }
    }
}
