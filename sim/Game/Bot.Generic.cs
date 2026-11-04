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

        void BuildGenericPlan()
        {
            var st = sim.State;
            var fire = sim.Map.Hearthfire;
            reserved.Add((fire, 1.5f + 2f));
            // One lane per rift, nearest rift first (at most two lanes get towers): the point 9 m out from the fire toward it.
            var rifts = new List<Vec2>();
            foreach (var r in st.Rifts) rifts.Add(r.Pos);
            rifts.Sort((a, b) => Vec2.DistSq(a, fire).CompareTo(Vec2.DistSq(b, fire)));
            // The lane point is on the road the walkers really take from that rift: the first road cell 9 m or less from the fire.
            var lanes = new List<Vec2>();
            for (int i = 0; i < rifts.Count && i < 2; i++)
            {
                var road = sim.World.GroundRoad(rifts[i]);
                Vec2 at = fire + (rifts[i] - fire).Normalized * 9f;
                foreach (var p in road) if (Vec2.Dist(p, fire) <= 9.5f) { at = p; break; }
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
            int wDrill = Step(g, Drill(w1.Value, storePos));
            int store = Step(g, new PlaceBuilding("storehouse", storePos, 0));
            RouteStep(g, wDrill, store);

            // 2. arrows: the next woods into a fletcher, its two outputs to one arrow tower per lane.
            var w2 = NearestNode("woods", fire) ?? w1.Value;
            var fletcherPos = Spot("fletcher", w2 + (fire - w2).Normalized * 5f);
            var t1 = Spot("arrow_tower", Lane(0));
            var t2 = Spot("arrow_tower", Lane(1) + (lanes.Count < 2 ? Side(1) * 2f : Vec2.Zero));
            g = NewGroup("arrows");
            int aDrill = Step(g, Drill(w2, fletcherPos));
            int fletcher = Step(g, new PlaceBuilding("fletcher", fletcherPos, 0));
            RouteStep(g, aDrill, fletcher);
            int tower1 = Step(g, new PlaceBuilding("arrow_tower", t1, 0));
            int tower2 = Step(g, new PlaceBuilding("arrow_tower", t2, 0));
            RouteStep(g, fletcher, tower1);
            RouteStep(g, fletcher, tower2);

            // 3. iron: a forge by the nearest iron, its iron into the fletcher's second input (iron arrows).
            var iron = NearestNode("iron", fire);
            if (iron != null)
            {
                var forgePos = Spot("forge", iron.Value + (fletcherPos - iron.Value).Normalized * 5f);
                g = NewGroup("iron");
                int forge = Step(g, new PlaceBuilding("forge", forgePos, 0));
                int iDrill = Step(g, Drill(iron.Value, forgePos));
                RouteStep(g, iDrill, forge);
                RouteStep(g, forge, StepRef("arrows", fletcher));
            }

            // 4. frost: the nearest lapis into a frost tower beside the second lane's arrow tower.
            var lapis = NearestNode("lapis", fire);
            if (lapis != null)
            {
                var frostPos = Spot("frost_tower", Lane(1) + Side(1));
                g = NewGroup("frost");
                int frost = Step(g, new PlaceBuilding("frost_tower", frostPos, 0));
                int lDrill = Step(g, Drill(lapis.Value, frostPos));
                RouteStep(g, lDrill, frost);
            }

            // 5. flame: the nearest coal into a flame tower beside the first lane's arrow tower.
            var coal = NearestNode("coal", fire);
            if (coal != null)
            {
                var flamePos = Spot("flame_tower", Lane(0) - Side(0));
                g = NewGroup("flame");
                int flame = Step(g, new PlaceBuilding("flame_tower", flamePos, 0));
                int cDrill = Step(g, Drill(coal.Value, flamePos));
                RouteStep(g, cDrill, flame);
            }
            Log.Add($"plan for {sim.Map.Key}: woods at {w1.Value} and {w2}, store {storePos}, fletcher {fletcherPos}, towers {t1} and {t2}" +
                    $"{(iron != null ? $", iron {iron.Value}" : "")}{(lapis != null ? $", lapis {lapis.Value}" : "")}{(coal != null ? $", coal {coal.Value}" : "")}");
        }

        Group NewGroup(string name) { var g = new Group { Name = name }; groups.Add(g); return g; }

        int Step(Group g, Command c) { g.Steps.Add(new PlanStep { Command = c }); return g.Steps.Count - 1; }

        /// <summary>A step in another group, for a belt between groups.</summary>
        (string group, int index) StepRef(string group, int index) => (group, index);

        /// <summary>A belt from one planned building to another, routed at the moment it is built (both must stand).</summary>
        void RouteStep(Group g, int from, int to) => g.Steps.Add(new PlanStep { RouteFrom = (g.Name, from), RouteTo = (g.Name, to) });

        void RouteStep(Group g, int from, (string group, int index) to) => g.Steps.Add(new PlanStep { RouteFrom = (g.Name, from), RouteTo = to });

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
        static PlaceBuilding Drill(Vec2 at, Vec2 toward)
        {
            var d = toward - at;
            int rot = Math.Abs(d.x) > Math.Abs(d.y) ? (d.x > 0 ? 270 : 90) : (d.y > 0 ? 180 : 0); // a drill gives from its south side at 0
            return new PlaceBuilding("drill", at, rot);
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
