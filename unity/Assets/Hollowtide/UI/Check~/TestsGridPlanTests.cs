using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-266: the Tests row lists every map file with its line under it, as many as there are, with no overlap and inside the menu's width.
    public class TestsGridPlanTests
    {
        [Fact]
        public void Eight_maps_make_two_centred_rows_each_cell_with_room_for_its_line()
        {
            var cells = TestsGridPlan.Cells(8);
            Assert.Equal(8, cells.Count);
            Assert.Equal(0f, cells[0].y);
            Assert.Equal(TestsGridPlan.RowH, cells[5].y);   // the sixth starts the second row
            Assert.Equal(-(5 * TestsGridPlan.CellW + 4 * TestsGridPlan.Gap) / 2f + TestsGridPlan.CellW / 2f, cells[0].x, 3);
            Assert.Equal(-(3 * TestsGridPlan.CellW + 2 * TestsGridPlan.Gap) / 2f + TestsGridPlan.CellW / 2f, cells[5].x, 3);   // the short row is centred
            Assert.True(TestsGridPlan.ButtonH + TestsGridPlan.LineH <= TestsGridPlan.RowH, "a button and its line fit in a row");
        }

        [Fact]
        public void No_two_cells_overlap_and_the_widest_row_fits_the_menu()
        {
            for (int n = 1; n <= 14; n++)
            {
                var cells = TestsGridPlan.Cells(n);
                foreach (var a in cells)
                {
                    Assert.True(System.Math.Abs(a.x) + TestsGridPlan.CellW / 2f <= 760f / 2f, n + " maps: a cell is inside the row's 760 width");
                    foreach (var b in cells)
                        if (a.index < b.index)
                            Assert.True(a.y != b.y ? System.Math.Abs(a.y - b.y) >= TestsGridPlan.ButtonH + TestsGridPlan.LineH : System.Math.Abs(a.x - b.x) >= TestsGridPlan.CellW, n + " maps: cells " + a.index + " and " + b.index + " overlap");
                }
                Assert.Equal(n == 0 ? 0f : ((n - 1) / TestsGridPlan.Columns + 1) * TestsGridPlan.RowH - TestsGridPlan.RowGap, TestsGridPlan.Height(n), 3);
            }
        }
    }
}
