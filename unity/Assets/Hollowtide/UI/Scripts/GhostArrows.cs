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

    // The colours of a belt ghost, kept here so a plain dotnet test can hold them apart.
    public static class GhostTint
    {
        public static readonly (float r, float g, float b, float a) Belt = (0.35f, 0.95f, 0.35f, 0.45f);
        public static readonly (float r, float g, float b, float a) Refused = (1f, 0.2f, 0.15f, 0.5f);
        public static readonly (float r, float g, float b, float a) Bridge = (0.8f, 0.5f, 0.1f, 0.9f);
        // FTT-384 (elevator-ghost): the tile of an elevator across a cliff, steel blue: not a belt's green, not a refusal's red, not a bridge's amber.
        public static readonly (float r, float g, float b, float a) Elevator = (0.35f, 0.6f, 0.95f, 0.8f);
        // Card gather-place-help: a spot where the gatherer being placed may stand, a soft green under the ghost's brighter one.
        public static readonly (float r, float g, float b, float a) Spot = (0.35f, 0.95f, 0.45f, 0.22f);
    }

    public static class GhostArrows
    {
        // The belts decide every building's sides. A building: one arrow per belt the game says meets it, red pointing in where it is
        // fed, blue pointing out where it feeds. No belts, no arrows.
        public static List<GhostArrow> ForLinks(IList<PlanLink> links)
        {
            var list = new List<GhostArrow>();
            if (links != null)
                foreach (var l in links) list.Add(new GhostArrow { angle = SideMath.SimToAngle(l.side), inward = !l.outFlow, color = l.outFlow ? ArrowColor.Out : ArrowColor.In });
            return list;
        }

        // A maker's fixed axis: belts in only at its back, out only at its front (8 Nov, Yassine). Sides
        // are the sim's bits at rotation 0 (north 1, east 2, south 4, west 8); the rotation turns them
        // clockwise, 90 takes north to east. Empty when either side is open (0) or any side (15).
        public static bool HasAxis(int inSides, int outSides) => inSides > 0 && inSides < 15 && outSides > 0 && outSides < 15;

        public static List<GhostArrow> ForAxis(int inSides, int outSides, int rotation)
        {
            var list = new List<GhostArrow>();
            if (!HasAxis(inSides, outSides)) return list;
            int steps = ((rotation / 90) % 4 + 4) % 4;
            for (int side = 0; side < 4; side++)
            {
                int turned = SideMath.SimToAngle((side + steps) % 4);
                if ((inSides & (1 << side)) != 0) list.Add(new GhostArrow { angle = turned, inward = true, color = ArrowColor.In });
                if ((outSides & (1 << side)) != 0) list.Add(new GhostArrow { angle = turned, inward = false, color = ArrowColor.Out });
            }
            return list;
        }

        // A junction links to whatever belt meets it. With the game's answer, one green arrow per link
        // (out where it feeds, in where it is fed). Without it yet: on a belt the two halves (red in
        // from upstream, blue out downstream), elsewhere nothing.
        // beltDown: the angle the belt under it runs toward, -1 when not on a belt.
        public static List<GhostArrow> ForFork(IList<PlanLink> links, int beltDown = -1)
        {
            var list = new List<GhostArrow>();
            if (links != null)
            {
                foreach (var l in links) list.Add(new GhostArrow { angle = SideMath.SimToAngle(l.side), inward = !l.outFlow, color = ArrowColor.Link });
                return list;
            }
            if (beltDown >= 0)
            {
                list.Add(new GhostArrow { angle = (beltDown + 180) % 360, inward = true, color = ArrowColor.In });
                list.Add(new GhostArrow { angle = beltDown, inward = false, color = ArrowColor.Out });
            }
            return list;
        }

        // A junction can give on any side: a dim arrow pointing out on each side nothing links yet, so a
        // junction on a belt reads "in from the left, out to the right, could go up or down". When something
        // takes or gives on that side the game's link replaces the dim arrow.
        public static List<GhostArrow> WithFreeSides(List<GhostArrow> live)
        {
            var list = new List<GhostArrow>(live);
            foreach (var angle in new[] { 0, 90, 180, 270 })
                if (!live.Exists(a => a.angle == angle)) list.Add(new GhostArrow { angle = angle, inward = false, color = ArrowColor.Dim });
            return list;
        }

        // "feeds the arrow tower and the fork above, fed by the belt": the links in words. A side that
        // goes both ways, a fork touching a maker, reads "linked to the forge" and not as a loop. Names
        // come from nameOf(kind, simSide).
        public static string Words(IList<PlanLink> links, IList<string> kinds, System.Func<string, int, string> nameOf)
        {
            if (links == null || links.Count == 0) return "Links nothing yet";
            var feeds = new List<string>(); var fedBy = new List<string>(); var linked = new List<string>();
            for (int i = 0; i < links.Count; i++)
            {
                bool bothWays = false;
                foreach (var other in links) if (other.side == links[i].side && other.outFlow != links[i].outFlow) bothWays = true;
                if (!bothWays) (links[i].outFlow ? feeds : fedBy).Add(nameOf(kinds[i], links[i].side));
                else if (links[i].outFlow) linked.Add(nameOf(kinds[i], links[i].side));
            }
            var parts = new List<string>();
            if (feeds.Count > 0) parts.Add("feeds " + JoinAnd(feeds));
            if (fedBy.Count > 0) parts.Add("fed by " + JoinAnd(fedBy));
            if (linked.Count > 0) parts.Add("linked to " + JoinAnd(linked));
            string s = string.Join(", ", parts);
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        // Before the game names the links, the arrows the ghost draws in words: "Linked: 1 in, 1 out".
        // Null when it draws none (dim arrows are only a side it could use).
        public static string Counted(IList<GhostArrow> arrows)
        {
            int ins = 0, outs = 0;
            foreach (var a in arrows) { if (a.color == ArrowColor.Dim) continue; if (a.inward) ins++; else outs++; }
            if (ins == 0 && outs == 0) return null;
            var parts = new List<string>();
            if (ins > 0) parts.Add(ins + " in");
            if (outs > 0) parts.Add(outs + " out");
            return "Linked: " + string.Join(", ", parts);
        }

        static string JoinAnd(List<string> parts) => parts.Count == 1 ? parts[0] : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
    }
}
