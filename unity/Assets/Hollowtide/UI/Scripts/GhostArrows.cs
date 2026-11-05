using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Which arrows a ghost shows, worked out with no Unity in it, so a plain dotnet test can check
    // every building (make ui-check). Angles count counter clockwise from east, in degrees: 0 east,
    // 90 north, 180 west, 270 south. A building's rotation turns clockwise seen from above, so 90
    // takes its north side to the east. The sim numbers sides 0 north, 1 east, 2 south, 3 west.
    public enum ArrowColor { In, Out, Link, Dim }   // red pointing in, blue pointing out, a link the game will make, dim grey for a side it could use

    public struct GhostArrow
    {
        public int angle;        // the side the arrow sits on
        public bool inward;      // points into the piece (items enter there)
        public ArrowColor color;
        public override string ToString() => (inward ? "in " : "out ") + angle + " " + color;
    }

    // One link the game says the placement will make (the sim's PieceLink).
    public struct PlanLink
    {
        public int side;         // the sim's side: 0 north, 1 east, 2 south, 3 west
        public bool outFlow;     // this piece feeds the other
        public PlanLink(int side, bool outFlow) { this.side = side; this.outFlow = outFlow; }
    }

    public static class GhostArrows
    {
        public static int SideAngle(string side) => side == "east" ? 0 : side == "north" ? 90 : side == "west" ? 180 : 270;
        public static int Turned(string side, int rotation) => ((SideAngle(side) - rotation) % 360 + 360) % 360;
        public static int SimSideToAngle(int side) => side == 0 ? 90 : side == 1 ? 0 : side == 2 ? 270 : 180;
        public static int AngleToSimSide(int angle) { angle = ((angle % 360) + 360) % 360; return angle == 90 ? 0 : angle == 0 ? 1 : angle == 270 ? 2 : 3; }

        // A building, the merge included: one red arrow pointing in on each taking side and one blue
        // arrow pointing out on each giving side, turned with the building. A side the game says
        // links (a merge's Check answer) turns green, same direction.
        public static List<GhostArrow> ForBuilding(IList<string> inputs, IList<string> outputs, int rotation, IList<PlanLink> links = null)
        {
            var list = new List<GhostArrow>();
            foreach (var s in inputs) list.Add(new GhostArrow { angle = Turned(s, rotation), inward = true, color = ArrowColor.In });
            foreach (var s in outputs) list.Add(new GhostArrow { angle = Turned(s, rotation), inward = false, color = ArrowColor.Out });
            if (links != null)
                for (int i = 0; i < list.Count; i++)
                    foreach (var l in links)
                        if (SimSideToAngle(l.side) == list[i].angle && l.outFlow == !list[i].inward)
                        { var a = list[i]; a.color = ArrowColor.Link; list[i] = a; }
            return list;
        }

        // A fork has no sides of its own: it links to whatever meets it. With the game's answer, one
        // green arrow per link (out where it feeds, in where it is fed). Without it yet: on a belt the
        // two halves (red in from upstream, blue out downstream), on a building's socket one arrow
        // (blue into an entrance, red out of an exit), on empty ground nothing.
        // beltDown: the angle the belt under it runs toward, -1 when not on a belt. socketSide: the
        // angle of the socket's own side (pointing out of its building), -1 when not on one.
        public static List<GhostArrow> ForFork(IList<PlanLink> links, int beltDown = -1, int socketSide = -1, bool socketIsEntrance = false)
        {
            var list = new List<GhostArrow>();
            if (links != null)
            {
                foreach (var l in links) list.Add(new GhostArrow { angle = SimSideToAngle(l.side), inward = !l.outFlow, color = ArrowColor.Link });
                return list;
            }
            if (beltDown >= 0)
            {
                list.Add(new GhostArrow { angle = (beltDown + 180) % 360, inward = true, color = ArrowColor.In });
                list.Add(new GhostArrow { angle = beltDown, inward = false, color = ArrowColor.Out });
                return list;
            }
            if (socketSide >= 0)
                list.Add(new GhostArrow { angle = (socketSide + 180) % 360, inward = !socketIsEntrance, color = socketIsEntrance ? ArrowColor.Out : ArrowColor.In });
            return list;
        }

        // A fork can split to any side: a dim arrow pointing out on each side nothing links yet, so a
        // fork on a belt reads "in from the left, out to the right, could go up or down". When something
        // takes or gives on that side the game's link replaces the dim arrow.
        public static List<GhostArrow> WithFreeSides(List<GhostArrow> live)
        {
            var list = new List<GhostArrow>(live);
            foreach (var angle in new[] { 0, 90, 180, 270 })
                if (!live.Exists(a => a.angle == angle)) list.Add(new GhostArrow { angle = angle, inward = false, color = ArrowColor.Dim });
            return list;
        }

        // "feeds the arrow tower and the fork above, fed by the belt": the links in words. Names come
        // from nameOf(kind, simSide).
        public static string Words(IList<PlanLink> links, IList<string> kinds, System.Func<string, int, string> nameOf)
        {
            if (links == null || links.Count == 0) return "Links nothing yet";
            var feeds = new List<string>(); var fedBy = new List<string>();
            for (int i = 0; i < links.Count; i++) (links[i].outFlow ? feeds : fedBy).Add(nameOf(kinds[i], links[i].side));
            string s = "";
            if (feeds.Count > 0) s = "feeds " + JoinAnd(feeds);
            if (fedBy.Count > 0) s += (s.Length > 0 ? ", fed by " : "fed by ") + JoinAnd(fedBy);
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        static string JoinAnd(List<string> parts) => parts.Count == 1 ? parts[0] : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
    }
}
