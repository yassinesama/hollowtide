using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // The opening on any map other than the first (a generated map): the same groups as the first map's plan, but every spot is found
    // from the map itself (the nearest node of each kind, towers on the lines to the rifts) and every belt is routed when it is built.
    public sealed partial class Bot
    {
        /// <summary>Squares already promised to planned buildings (centre and half size, padded), so two plans never share a spot.</summary>
        readonly List<(Vec2 c, float h)> reserved = new List<(Vec2, float)>();
        readonly HashSet<int> usedNodes = new HashSet<int>();

        /// <summary>
        /// Off by default: put each lane tower just inside the gap its road goes through, with a palisade across the gap. Measured on
        /// gen-1 to gen-5 (ring 0, seeds 1 to 3) it lost every run, against 3 maps of 5 won with the towers on the road near the fire:
        /// far towers are hard to feed by hand, their long belts get cut, and a 13 m gap leaves room to slip past.
        /// </summary>
        public static bool GapTowers;

        void BuildGenericPlan()
        {
            var st = sim.State;
            var fire = sim.Map.Hearthfire;
            reserved.Add((fire, 1.5f + 2f));
            // One lane per rift, nearest rift first (at most two lanes get towers): the point 9 m out from the fire toward it.
            var rifts = new List<Vec2>();
            foreach (var r in st.Rifts) rifts.Add(r.Pos);
            rifts.Sort((a, b) => Vec2.DistSq(a, fire).CompareTo(Vec2.DistSq(b, fire)));
            // The lane point is on the road the walkers really take from that rift. Where the road goes through a gap (a pass narrower
            // than 18 m, away from both ends), the tower stands just inside it, 6 m on toward the fire, and a palisade closes the gap;
            // without a gap, the first road cell 9.5 m from the fire.
            var lanes = new List<Vec2>();
            var gapWalls = new List<(Vec2 a, Vec2 b)>();
            for (int i = 0; i < rifts.Count && i < 2; i++)
            {
                int runner = Math.Max(0, sim.Content.Tables.FindEnemy("runner"));
                // For the gaps, the road the walkers really take (their flow field: of two openings close together it knows which);
                // near the fire the plain shortest road measured better (3 maps of 5 won at ring 0, against 2).
                var road = GapTowers ? sim.World.WalkerRoad(runner, rifts[i]) : sim.World.GroundRoad(rifts[i]);
                if (road.Count < 2) road = sim.World.GroundRoad(rifts[i]);
                Vec2 at = fire + (rifts[i] - fire).Normalized * 9f;
                foreach (var p in road) if (Vec2.Dist(p, fire) <= 9.5f) { at = p; break; }
                int gap = -1;
                float narrowest = 9f;
                for (int k = 0; k < road.Count; k++)
                {
                    if (Vec2.Dist(road[k], fire) < 15f || Vec2.Dist(road[k], rifts[i]) < 8f) continue;
                    float c = sim.World.Clearance(road[k], 12f);
                    if (c < narrowest) { narrowest = c; gap = k; }
                }
                if (gap >= 0 && GapTowers)
                {
                    at = road[Math.Min(road.Count - 1, gap + 3)];
                    var dir = (road[Math.Min(road.Count - 1, gap + 1)] - road[Math.Max(0, gap - 1)]).Normalized;
                    var across = new Vec2(-dir.y, dir.x);
                    float a1 = Reach(road[gap], across), a2 = Reach(road[gap], across * -1f);
                    gapWalls.Add((road[gap] + across * a1, road[gap] - across * a2));
                    Log.Add($"lane {i + 1}: a gap {a1 + a2:0} m wide at {road[gap]}, tower inside it at {at}");
                }
                lanes.Add(at);
            }
            if (lanes.Count == 0) lanes.Add(fire + new Vec2(0, -9));
            Vec2 Lane(int i) => lanes[Math.Min(i, lanes.Count - 1)];
            Vec2 Side(int i) { var d = (Lane(i) - fire).Normalized; return new Vec2(-d.y, d.x) * 4f; }

            // 1. wood: the nearest woods into a storehouse by the fire.
            var w1 = NearestNode("woods", fire);
            if (w1 == null) { Log.Add("no woods on this map: the bot builds nothing"); return; }
            var storePos = Spot("storehouse", fire + (w1.Value - fire).Normalized * 6f);
            var g = NewGroup("wood");
            int wDrill = Step(g, Drill("woods", w1.Value, storePos));
            int store = Step(g, new PlaceBuilding("storehouse", storePos, 0));
            RouteStep(g, wDrill, store);

            // 2. arrows: the arrow tower eats wood (a log is ten arrows), so the next two woods each feed one arrow tower per lane.
            var t1 = Spot("arrow_tower", Lane(0));
            var t2 = Spot("arrow_tower", Lane(1) + (lanes.Count < 2 ? Side(1) * 2f : Vec2.Zero));
            var w2 = NearestNode("woods", t1) ?? w1.Value;
            g = NewGroup("arrows");
            int tower1 = Step(g, new PlaceBuilding("arrow_tower", t1, 0));
            int aDrill = Step(g, Drill("woods", w2, t1));
            RouteStep(g, aDrill, tower1);
            var w3 = NearestNode("woods", t2) ?? w2;
            int tower2 = Step(g, new PlaceBuilding("arrow_tower", t2, 0));
            int bDrill = Step(g, Drill("woods", w3, t2));
            RouteStep(g, bDrill, tower2);

            // Palisades across the gaps, once there is wood to spare: the walkers must break them under the towers' fire.
            if (gapWalls.Count > 0)
            {
                g = NewGroup("gaps");
                g.MinWood = 80;
                foreach (var (wa, wb) in gapWalls) Step(g, new PlaceWall(wa, wb, "palisade"));
            }

            // 3. iron: a forge by the nearest iron, its iron into the storehouse, so the pile has iron to build with.
            var iron = NearestNode("iron", fire);
            if (iron != null)
            {
                var forgePos = Spot("forge", iron.Value + (storePos - iron.Value).Normalized * 5f);
                g = NewGroup("iron");
                int forge = Step(g, new PlaceBuilding("forge", forgePos, 0));
                int iDrill = Step(g, Drill("iron", iron.Value, forgePos));
                RouteStep(g, iDrill, forge);
                if (IronArrowsAvailable()) PlanIronArrows(forgePos + (fire - forgePos).Normalized * 5f, StepRef("iron", forge), StepRef("arrows", tower1), StepRef("arrows", tower2));
                else RouteStep(g, forge, StepRef("wood", store));
            }

            // 4. frost: the nearest lapis into a frost tower beside the second lane's arrow tower.
            var lapis = NearestNode("lapis", fire);
            if (lapis != null)
            {
                var frostPos = Spot("frost_tower", Lane(1) + Side(1));
                g = NewGroup("frost");
                int frost = Step(g, new PlaceBuilding("frost_tower", frostPos, 0));
                int lDrill = Step(g, Drill("lapis", lapis.Value, frostPos));
                RouteStep(g, lDrill, frost);
            }

            // 5. flame: the nearest coal into a flame tower beside the first lane's arrow tower.
            var coal = NearestNode("coal", fire);
            if (coal != null)
            {
                var flamePos = Spot("flame_tower", Lane(0) - Side(0));
                g = NewGroup("flame");
                int flame = Step(g, new PlaceBuilding("flame_tower", flamePos, 0));
                int cDrill = Step(g, Drill("coal", coal.Value, flamePos));
                RouteStep(g, cDrill, flame);
            }
            Log.Add($"plan for {sim.Map.Key}: woods at {w1.Value}, {w2} and {w3}, store {storePos}, towers {t1} and {t2}" +
                    $"{(iron != null ? $", iron {iron.Value}" : "")}{(lapis != null ? $", lapis {lapis.Value}" : "")}{(coal != null ? $", coal {coal.Value}" : "")}");
        }

        /// <summary>How far from p, along dir, the ground stays walkable (up to 12 m), less a little so a wall ends on the rock's edge.</summary>
        float Reach(Vec2 p, Vec2 dir)
        {
            // Walk out in quarter metres while the ground under the point is open; stop just short of the first rock cell.
            var grid = sim.World.Grid;
            int lv = grid.level[grid.CellOf(p)];
            float d = 0;
            while (d < 12f)
            {
                var q = p + dir * (d + 0.25f);
                if (!grid.InMap(q)) break;
                int c = grid.CellOf(q);
                if (Grid.SolidTerrain(grid.terrain[c], false) || grid.level[c] != lv) break;
                d += 0.25f;
            }
            return Math.Max(0.5f, d - 0.05f);
        }

        Group NewGroup(string name) { var g = new Group { Name = name }; groups.Add(g); return g; }

        int Step(Group g, Command c) { g.Steps.Add(new PlanStep { Command = c }); return g.Steps.Count - 1; }

        /// <summary>A step in another group, for a belt between groups.</summary>
        (string group, int index) StepRef(string group, int index) => (group, index);

        /// <summary>A belt from one planned building to another, routed at the moment it is built (both must stand).</summary>
        void RouteStep(Group g, int from, int to) => g.Steps.Add(new PlanStep { RouteFrom = (g.Name, from), RouteTo = (g.Name, to) });

        void RouteStep(Group g, int from, (string group, int index) to) => g.Steps.Add(new PlanStep { RouteFrom = (g.Name, from), RouteTo = to });

        void RouteStep(Group g, (string group, int index) from, int to) => g.Steps.Add(new PlanStep { RouteFrom = from, RouteTo = (g.Name, to) });

        /// <summary>True when this ring has an arrow maker that turns wood and iron into iron arrows.</summary>
        bool IronArrowsAvailable()
        {
            var t = sim.Content.Tables;
            int f = t.FindBuilding("fletcher"), ia = t.Items.Find("iron_arrow");
            if (f < 0 || ia < 0) return false;
            foreach (var r in t.Buildings[f].Recipes) if (Array.IndexOf(r.Out, ia) >= 0) return true;
            return false;
        }

        /// <summary>
        /// From ring 1: husks shrug off wood arrows, so an arrow maker by the forge takes wood (its own drill) and the forge's iron, and its
        /// two outputs feed iron arrows to both arrow towers (they shoot iron arrows before wood).
        /// </summary>
        void PlanIronArrows(Vec2 near, (string group, int index) forge, (string group, int index) tower1, (string group, int index) tower2)
        {
            var fletcherPos = Spot("fletcher", near);
            var woods = NearestNode("woods", fletcherPos);
            if (woods == null) return;
            var g = NewGroup("iron arrows");
            int fletcher = Step(g, new PlaceBuilding("fletcher", fletcherPos, 0));
            int drill = Step(g, Drill("woods", woods.Value, fletcherPos));
            RouteStep(g, drill, fletcher);
            RouteStep(g, forge, fletcher);
            RouteStep(g, fletcher, tower1);
            RouteStep(g, fletcher, tower2);
            Log.Add($"iron arrows: arrow maker at {fletcherPos}, its wood from {woods.Value}");
        }

        /// <summary>The routed belt's points now, or null and the reason (one end not built yet, or no route).</summary>
        PlaceBelt RoutedBelt(PlanStep step, out string why)
        {
            why = null;
            int a = StepId(step.RouteFrom), b = StepId(step.RouteTo);
            if (a == 0 || b == 0) { why = "waiting_for_ends"; return null; }
            var r = sim.RouteBelt(a, b);
            if (!r.Ok) { why = r.Reason; return null; }
            return new PlaceBelt(new List<Vec2>(r.Points));
        }

        int StepId((string group, int index) at)
        {
            var g = groups.Find(x => x.Name == at.group);
            if (g == null || at.index >= g.Steps.Count) return 0;
            var s = g.Steps[at.index];
            return s.Done ? s.Id : 0;
        }

        /// <summary>The nearest node of this kind not taken by the plan yet (position rounded to the lattice), or null.</summary>
        Vec2? NearestNode(string kind, Vec2 from)
        {
            var st = sim.State;
            int best = -1;
            float bd = float.MaxValue;
            for (int s = 0; s < st.Nodes.High; s++)
            {
                if (!st.Nodes.IsAlive(s) || usedNodes.Contains(s) || st.NodeKindName(st.Nodes.Items[s].Kind) != kind) continue;
                var p = st.Nodes.Items[s].Pos;
                var spot = new Vec2((float)Math.Round(p.x), (float)Math.Round(p.y));
                if (Overlaps(spot, 1f)) continue;
                float d = Vec2.DistSq(p, from);
                if (d < bd) { bd = d; best = s; }
            }
            if (best < 0) return null;
            usedNodes.Add(best);
            var np = st.Nodes.Items[best].Pos;
            var at = new Vec2((float)Math.Round(np.x), (float)Math.Round(np.y));
            reserved.Add((at, 1f + 1f));
            return at;
        }

        /// <summary>A drill on that spot, turned so it gives from the side facing where its belt goes.</summary>
        PlaceBuilding Drill(string nodeKind, Vec2 at, Vec2 toward)
        {
            var d = toward - at;
            int rot = Math.Abs(d.x) > Math.Abs(d.y) ? (d.x > 0 ? 270 : 90) : (d.y > 0 ? 180 : 0); // a drill gives from its south side at 0
            return new PlaceBuilding(ExtractorFor(nodeKind), at, rot);
        }

        /// <summary>The nearest free spot to "near" where this building may stand (fog aside), kept clear of the other planned spots.</summary>
        Vec2 Spot(string kind, Vec2 near)
        {
            var t = sim.Content.Tables;
            int k = t.FindBuilding(kind);
            float size = k >= 0 ? t.Buildings[k].Size : 2f;
            var w = sim.World;
            bool fogRule = w.Options.PlaceOnlyInRevealed;
            w.Options.PlaceOnlyInRevealed = false;
            try
            {
                for (int ring = 0; ring <= 14; ring++)
                    for (int dy = -ring; dy <= ring; dy++)
                        for (int dx = -ring; dx <= ring; dx++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                            var p = Sim.SnapBuilding(near + new Vec2(dx, dy), size);
                            if (Overlaps(p, size * 0.5f + 1f)) continue;
                            if (k >= 0 && w.CheckBuilding(k, p, out _) != null) continue;
                            reserved.Add((p, size * 0.5f + 1f));
                            return p;
                        }
            }
            finally { w.Options.PlaceOnlyInRevealed = fogRule; }
            return Sim.SnapBuilding(near, size);
        }

        bool Overlaps(Vec2 p, float h)
        {
            foreach (var (c, rh) in reserved)
                if (Math.Abs(p.x - c.x) < h + rh - 1f && Math.Abs(p.y - c.y) < h + rh - 1f) return true;
            return false;
        }
    }
}
