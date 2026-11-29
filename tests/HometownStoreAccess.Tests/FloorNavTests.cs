using System.Collections.Generic;
using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class FloorNavTests
    {
        [Fact]
        public void ARowIsWhatMostOfItsCellsAre()
        {
            // Shop level 4: the shop floor below, with a brown (not buildable) cell at its end; the back room above.
            var shop = new FloorRow(-3);
            for (int x = 0; x < 12; x++) shop.Cells.Add(new FloorCell(x, CellKind.ShopFloor, null));
            shop.Cells.Add(new FloorCell(12, CellKind.None, null));
            var back = new FloorRow(2);
            back.Cells.Add(new FloorCell(0, CellKind.None, null));
            for (int x = 1; x < 12; x++) back.Cells.Add(new FloorCell(x, CellKind.BackRoom, null));
            Assert.Equal(CellKind.ShopFloor, FloorNav.MainKind(shop));
            Assert.Equal(CellKind.BackRoom, FloorNav.MainKind(back));
            // One row with both (shop levels 1 and 2): the shop floor.
            var both = new FloorRow(0);
            for (int x = 0; x < 8; x++) both.Cells.Add(new FloorCell(x, x < 6 ? CellKind.ShopFloor : CellKind.BackRoom, null));
            Assert.Equal(CellKind.ShopFloor, FloorNav.MainKind(both));
            Assert.Equal(CellKind.None, FloorNav.MainKind(new FloorRow(1)));
            Assert.Equal(CellKind.None, FloorNav.MainKind(null));
        }

        [Theory]
        // The screen's word for the time of day while the shop is open, at the game's own thresholds.
        [InlineData(0, 1000, "Phase Morning")]
        [InlineData(150, 1000, "Phase Morning")]
        [InlineData(151, 1000, "Phase Daylight")]
        [InlineData(899, 1000, "Phase Daylight")]
        [InlineData(900, 1000, "Phase Evening")]
        [InlineData(1200, 1000, "Phase Evening")]
        [InlineData(5, 0, "Phase Daylight")]
        public void TheTimeOfDayWordChangesWhereTheScreensDoes(int tick, int maxTick, string key)
        {
            Assert.Equal(key, DayWords.OpenDayKey(tick, maxTick));
        }

        [Fact]
        public void TheScannerGoesAsTheScreenReads()
        {
            // A shop with two rows: two things in the back room above (row 2), two on the shop floor below
            // (row -3), in reading order.
            var spots = new List<ScanSpot> { new ScanSpot(2, 2), new ScanSpot(8, 2), new ScanSpot(0, -3), new ScanSpot(4, -3) };
            // From the cursor (moved by hand): the next one to the right on its row, then the row below.
            Assert.Equal(1, FloorNav.ScanStep(spots, -1, false, 5, 2, 1));
            Assert.Equal(2, FloorNav.ScanStep(spots, -1, false, 9, 2, 1));
            Assert.Equal(4, FloorNav.ScanStep(spots, -1, false, 4, -3, 1));
            // Back: the one to the left on its row, then the end of the row above.
            Assert.Equal(2, FloorNav.ScanStep(spots, -1, false, 1, -3, -1));
            Assert.Equal(1, FloorNav.ScanStep(spots, -1, false, 0, -3, -1));
            Assert.Equal(-1, FloorNav.ScanStep(spots, -1, false, 2, 2, -1));
            Assert.Equal(-1, FloorNav.ScanStep(new List<ScanSpot>(), -1, false, 0, 0, 1));
        }

        [Fact]
        public void TheCustomersCategoryGoesOnInTheOrderTheyCameIn()
        {
            // Customers A, B, C in the order they came in, wherever they have walked: on from B (index 1).
            var spots = new List<ScanSpot> { new ScanSpot(9, -3), new ScanSpot(2, -3), new ScanSpot(5, -3) };
            Assert.Equal(0, FloorNav.ScanStep(spots, 1, true, 4, -3, -1));
            Assert.Equal(2, FloorNav.ScanStep(spots, 1, true, 4, -3, 1));
            // Past the ends.
            Assert.Equal(-1, FloorNav.ScanStep(spots, 0, true, 4, -3, -1));
            Assert.Equal(3, FloorNav.ScanStep(spots, 2, true, 4, -3, 1));
        }

        [Fact]
        public void ACustomerWhoWalkedOnDoesNotMakeTheScannerSkipAnything()
        {
            // Everything, in reading order: shelves at x 3 and 6, then customer C, who the scanner took the
            // cursor to at x 4 and who has walked on to x 8, then a shelf at x 10.
            var spots = new List<ScanSpot> { new ScanSpot(3, -3), new ScanSpot(6, -3), new ScanSpot(8, -3), new ScanSpot(10, -3) };
            // From the cursor, not from C: the shelf at 6 comes next, the shelf at 3 before.
            Assert.Equal(1, FloorNav.ScanStep(spots, 2, false, 4, -3, 1));
            Assert.Equal(0, FloorNav.ScanStep(spots, 2, false, 4, -3, -1));
            // With nothing between, C (just said) is not said again: on to the shelf at 10.
            var after = new List<ScanSpot> { new ScanSpot(3, -3), new ScanSpot(8, -3), new ScanSpot(10, -3) };
            Assert.Equal(2, FloorNav.ScanStep(after, -1, false, 4, -3, 1, skip: 1));
            Assert.Equal(1, FloorNav.ScanStep(after, -1, false, 4, -3, 1));
            // Nothing left that way at all: past the end.
            Assert.Equal(2, FloorNav.ScanStep(new List<ScanSpot> { new ScanSpot(3, -3), new ScanSpot(8, -3) }, -1, false, 4, -3, 1, skip: 1));
        }

        [Fact]
        public void AfterACustomerLeftTheScannerGoesOnWithWhoeverCameInAfterThem()
        {
            var before = new List<string> { "A", "B", "C", "D" };
            // C, the last one the scanner went to, has left: Down goes to D, Up to B.
            Assert.Equal(2, FloorNav.ResumeInOrder(before, "C", new List<string> { "A", "B", "D" }, 1));
            Assert.Equal(1, FloorNav.ResumeInOrder(before, "C", new List<string> { "A", "B", "D" }, -1));
            // A newcomer comes after everyone who was there.
            Assert.Equal(2, FloorNav.ResumeInOrder(new List<string> { "A", "B", "C" }, "C", new List<string> { "A", "B", "E" }, 1));
            // Nobody after (or before) them: past the end.
            Assert.Equal(2, FloorNav.ResumeInOrder(new List<string> { "A", "B", "C" }, "C", new List<string> { "A", "B" }, 1));
            Assert.Equal(-1, FloorNav.ResumeInOrder(new List<string> { "A", "B", "C" }, "A", new List<string> { "B", "C" }, -1));
            // Those before them left too.
            Assert.Equal(0, FloorNav.ResumeInOrder(new List<string> { "A", "B", "C" }, "B", new List<string> { "C" }, 1));
            // No last one known, or nobody from then still there (a new day): the caller starts again.
            Assert.Null(FloorNav.ResumeInOrder(before, "X", new List<string> { "A" }, 1));
            Assert.Null(FloorNav.ResumeInOrder(before, null, new List<string> { "A" }, 1));
            Assert.Null(FloorNav.ResumeInOrder(before, "C", new List<string> { "X", "Y" }, -1));
        }

        /// <summary>The level 1 shop: 6 shop-floor cells, a wall, 4 back-room cells (x = -4 .. 6).</summary>
        private static FloorRow Level1(string occupants = null)
        {
            var row = new FloorRow(-3);
            for (int x = -4; x <= 6; x++)
            {
                CellKind kind = x <= 1 ? CellKind.ShopFloor : x == 2 ? CellKind.None : CellKind.BackRoom;
                row.Cells.Add(new FloorCell(x, kind));
            }
            return row;
        }

        private static void Occupy(FloorRow row, int x, int size, string id)
        {
            for (int i = 0; i < size; i++) row.At(x + i).Occupant = id;
        }

        [Fact]
        public void Step_MovesAndStopsAtEdges()
        {
            FloorRow row = Level1();
            Assert.Equal(-3, FloorNav.Step(row, -4, 1));
            Assert.Equal(-4, FloorNav.Step(row, -4, -1));
            Assert.Equal(6, FloorNav.Step(row, 6, 1));
        }

        [Fact]
        public void NextPointOfInterest_SkipsCurrentBuildingAndLandsOnLeftEdge()
        {
            FloorRow row = Level1();
            Occupy(row, -4, 2, "shelf");
            Occupy(row, -1, 2, "cashier");
            Occupy(row, 3, 2, "storage");
            Assert.Equal(-1, FloorNav.NextPointOfInterest(row, -4, 1));
            Assert.Equal(-1, FloorNav.NextPointOfInterest(row, -3, 1));
            Assert.Equal(3, FloorNav.NextPointOfInterest(row, -1, 1));
            Assert.Null(FloorNav.NextPointOfInterest(row, 4, 1));
            // Going left from the right half of the cashier lands on the shelf's first cell.
            Assert.Equal(-4, FloorNav.NextPointOfInterest(row, 0, -1));
            Assert.Equal(3, FloorNav.NextPointOfInterest(row, 6, -1));
            Assert.Equal(-1, FloorNav.NextPointOfInterest(row, 3, -1));
        }

        [Fact]
        public void NextPointOfInterest_IncludesSpecialStops()
        {
            FloorRow row = Level1();
            row.Cells.Insert(0, new FloorCell(-5, CellKind.Special, "delivery"));
            Assert.Equal(-5, FloorNav.NextPointOfInterest(row, -4, -1));
        }

        [Fact]
        public void Pan_SpansTheRow()
        {
            FloorRow row = Level1();
            Assert.Equal(-1f, FloorNav.Pan(row, -4), 3);
            Assert.Equal(1f, FloorNav.Pan(row, 6), 3);
            Assert.Equal(0f, FloorNav.Pan(row, 1), 3);
        }

        [Fact]
        public void CheckPlacement_ReportsTheProblem()
        {
            FloorRow row = Level1();
            Occupy(row, -1, 2, "cashier");
            Assert.True(FloorNav.CheckPlacement(row, -4, 2, CellKind.ShopFloor).Ok);
            PlacementCheck blocked = FloorNav.CheckPlacement(row, -2, 2, CellKind.ShopFloor);
            Assert.Equal(PlacementProblem.Occupied, blocked.Problem);
            Assert.Equal("cashier", blocked.BlockingOccupant);
            Assert.Equal(PlacementProblem.WrongArea, FloorNav.CheckPlacement(row, 3, 2, CellKind.ShopFloor).Problem);
            Assert.Equal(PlacementProblem.OutOfArea, FloorNav.CheckPlacement(row, 1, 2, CellKind.ShopFloor).Problem);
            Assert.Equal(PlacementProblem.OutOfArea, FloorNav.CheckPlacement(row, 6, 2, CellKind.BackRoom).Problem);
            Assert.True(FloorNav.CheckPlacement(row, 5, 2, CellKind.BackRoom).Ok);
        }

        [Fact]
        public void CheckPlacement_IgnoresTheBuildingBeingMoved()
        {
            FloorRow row = Level1();
            Occupy(row, -4, 2, "shelf");
            Assert.True(FloorNav.CheckPlacement(row, -4, 2, CellKind.ShopFloor, ignoreOccupant: "shelf").Ok);
        }

        [Fact]
        public void FirstFit_PrefersCursorThenScans()
        {
            FloorRow row = Level1();
            Occupy(row, -4, 2, "shelf");
            Assert.Equal(0, FloorNav.FirstFit(row, 2, CellKind.ShopFloor, 0));
            Assert.Equal(-2, FloorNav.FirstFit(row, 2, CellKind.ShopFloor, -4));
            Assert.Equal(3, FloorNav.FirstFit(row, 2, CellKind.BackRoom, -4));
            Occupy(row, 3, 4, "big");
            Assert.Null(FloorNav.FirstFit(row, 2, CellKind.BackRoom, 3));
        }
    }
}
