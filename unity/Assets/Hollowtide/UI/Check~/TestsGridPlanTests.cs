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

        // FTT-266, build 61efc70c: the proof scene sorted the drawn buttons by x alone, which reads a grid column by column. A grid is
        // read row by row (top to bottom), each row left to right, which is the order the cells were given.
        [Fact]
        public void The_cells_read_back_in_the_order_they_were_given()
        {
            var cells = TestsGridPlan.Cells(8);
            var drawn = new System.Collections.Generic.List<(float x, float y, string id)>();
            for (int i = cells.Count - 1; i >= 0; i--) drawn.Add((cells[i].x, -cells[i].y, "m" + i));   // drawn y runs down: minus
            var order = TestsGridPlan.ReadingOrder(drawn);
            Assert.Equal(new[] { "m0", "m1", "m2", "m3", "m4", "m5", "m6", "m7" }, order);
        }

        // FTT-266, build bc2be991 (his picture): the second Tests row sat under Credits, Leaderboard, Replays and Exit, which stood at a fixed
        // spot. The footer row now sits below the grid whatever the map count, and the whole menu stays inside the 1080 high reference.
        [Fact]
        public void The_footer_buttons_sit_below_the_grid_and_the_menu_fits_the_screen()
        {
            for (int n = 0; n <= 15; n++)
            {
                float gridBottom = TestsGridPlan.TopY + TestsGridPlan.Height(n);   // down from the menu's middle
                float footTop = -TestsGridPlan.FooterY(n) - TestsGridPlan.FooterH / 2f;
                Assert.True(footTop >= gridBottom + TestsGridPlan.FooterGap - 0.01f, n + " maps: the footer clears the grid and its lines");
                Assert.True(-TestsGridPlan.FooterY(n) + TestsGridPlan.FooterH / 2f <= 520f, n + " maps: the footer is on the 1080 high screen");
            }
            Assert.Equal(-250f, TestsGridPlan.FooterY(0));   // no maps: where it always stood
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
