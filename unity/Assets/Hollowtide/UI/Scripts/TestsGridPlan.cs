using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The start menu's Tests row as a grid (26 Nov, FTT-266): each map is a button with its own one line (the map's "menuLine") under it, as
    // the abbey choice shows its line. Rows of up to Columns, each row centred, so any number of map files fits without a code change.
    // No Unity in here (make ui-check).
    public static class TestsGridPlan
    {
        public const int Columns = 5;
        public const float CellW = 140f, Gap = 8f, ButtonH = 34f, LineH = 46f, RowGap = 6f;
        public const float RowH = ButtonH + LineH + RowGap;

        public struct Cell { public float x, y; public int index; }   // x from the row's centre, y down from the row's top, for the button's top centre

        public static List<Cell> Cells(int count)
        {
            var cells = new List<Cell>();
            for (int i = 0; i < count; i++)
            {
                int r = i / Columns, c = i % Columns;
                int inRow = System.Math.Min(Columns, count - r * Columns);
                float x0 = -(inRow * CellW + (inRow - 1) * Gap) / 2f + CellW / 2f;
                cells.Add(new Cell { index = i, x = x0 + c * (CellW + Gap), y = r * RowH });
            }
            return cells;
        }

        // The menu's vertical spots, down from its middle: the grid's top, and the footer row (Credits, Leaderboard, Replays, Exit) under it.
        public const float TopY = 172f, FooterH = 40f, FooterGap = 14f, FooterHome = -250f;
        public static float FooterY(int count) => System.Math.Min(FooterHome, -(TopY + Height(count) + FooterGap + FooterH / 2f));

        public static float Height(int count) => count == 0 ? 0f : ((count - 1) / Columns + 1) * RowH - RowGap;

        // The ids of drawn buttons (x from the row's centre, y up the screen) in reading order: top row first, each row left to right.
        // What a proof scene uses to compare the drawing with the order the cells were given (sorting by x alone reads columns).
        public static List<string> ReadingOrder(IEnumerable<(float x, float y, string id)> drawn)
        {
            var list = new List<(float x, float y, string id)>(drawn);
            list.Sort((a, b) => System.Math.Abs(a.y - b.y) > RowH / 2f ? b.y.CompareTo(a.y) : a.x.CompareTo(b.x));
            return list.ConvertAll(d => d.id);
        }
    }
}
