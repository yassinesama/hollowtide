using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The way a belt runs, shown quietly (18 Nov, Yassine: white arrows on every belt were "horrible"): only on the belt line under
    // the pointer, one small chevron every few pieces, never on the whole map. A line is the pieces joined end to start.
    public static class BeltFlowPlan
    {
        public struct Piece { public float fx, fy, tx, ty; public Piece(float fx, float fy, float tx, float ty) { this.fx = fx; this.fy = fy; this.tx = tx; this.ty = ty; } }

        static bool Same(float ax, float ay, float bx, float by) => (ax - bx) * (ax - bx) + (ay - by) * (ay - by) < 0.01f;

        // The piece whose middle is nearest (px, py) within reach, -1 none.
        public static int Under(IList<Piece> pieces, float px, float py, float reach)
        {
            int best = -1; float bestD = reach * reach;
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                float mx = (p.fx + p.tx) / 2f - px, my = (p.fy + p.ty) / 2f - py, d = mx * mx + my * my;
                if (d <= bestD) { bestD = d; best = i; }
            }
            return best;
        }

        // The line through piece start, first piece to last (indexes), following joins both ways; a fork takes the first join.
        public static List<int> Line(IList<Piece> pieces, int start)
        {
            var line = new List<int>();
            if (start < 0 || start >= pieces.Count) return line;
            var seen = new HashSet<int> { start };
            int head = start;
            for (bool more = true; more; )
            {
                more = false;
                for (int i = 0; i < pieces.Count; i++)
                    if (!seen.Contains(i) && Same(pieces[i].tx, pieces[i].ty, pieces[head].fx, pieces[head].fy)) { seen.Add(i); head = i; more = true; break; }
            }
            seen.Clear(); seen.Add(head); line.Add(head);
            for (int cur = head, next = 0; next >= 0; )
            {
                next = -1;
                for (int i = 0; i < pieces.Count; i++)
                    if (!seen.Contains(i) && Same(pieces[i].fx, pieces[i].fy, pieces[cur].tx, pieces[cur].ty)) { next = i; break; }
                if (next >= 0) { seen.Add(next); line.Add(next); cur = next; }
            }
            return line;
        }

        // Which pieces of a line carry a chevron: one every `every` pieces, the first half a step in; a short line gets one in its middle.
        public static List<int> Marked(List<int> line, int every)
        {
            var marked = new List<int>();
            if (line.Count == 0) return marked;
            if (line.Count < every) { marked.Add(line[line.Count / 2]); return marked; }
            for (int i = every / 2; i < line.Count; i += every) marked.Add(line[i]);
            return marked;
        }
    }
}
