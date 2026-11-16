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
            var laneRoads = new List<List<Vec2>>();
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
                laneRoads.Add(road);
            }
            if (lanes.Count == 0) lanes.Add(fire + new Vec2(0, -9));
            Vec2 Lane(int i) => lanes[Math.Min(i, lanes.Count - 1)];
            Vec2 Side(int i) { var d = (Lane(i) - fire).Normalized; return new Vec2(-d.y, d.x) * 4f; }

            // 0. night one, the way Yassine holds it (DESIGN.md difficulty bench, 8 Nov): before anything else, an arrow tower on each lane
            // and a third on the nearest, each fed by its own camp before dusk, and a palisade across each road just outside them. A tower
            // the map already places by the lane counts. The storehouse (80 wood) comes after: saving for it first left night one bare.
            if (NearestNode("woods", fire, take: false) == null) { Log.Add("no woods on this map: the bot builds nothing"); return; }
            var g = NewGroup("night one");
            int towers = 0;
            var feed = new List<(Vec2 at, (string, int) to)>(); // each tower to feed: where it stands, and its plan step or map id
            // 13 Nov evening (the planner, Yassine's order of thought): the walls first, on the narrowest cut the enemies cross; the towers are
            // then scored on a night played with those walls standing.
            var laneWalls = new List<(Vec2, Vec2)?>();
            var firstBeyond = new List<float>();
            for (int i = 0; i < lanes.Count; i++)
            {
                float beyond = Shaped && P.Planner && P.Walls != Personality.WallDial.None ? TrafficWallBeyond(laneRoads[i], lanes[i], 2f) : -1f;
                firstBeyond.Add(beyond);
                laneWalls.Add(beyond >= 0 ? AcrossRoad(laneRoads[i], lanes[i], beyond) : null);
            }
            foreach (var lw in laneWalls) if (lw is (Vec2, Vec2) w) plannedWalls.Add(w);
            if (Shaped && P.Planner) PlanSecondLayers(laneRoads, lanes, firstBeyond);
            for (int i = 0; i < lanes.Count; i++)
            {
                int want = lanes.Count == 1 ? 3 : i == 0 ? 2 : 1;
                if (Shaped && P.Towers == Personality.TowerDial.FewStrong) want = 1;                // few towers, made strong later
                // The map's own towers by the lane count, and get a camp too: their first hopper does not last the night.
                var standing = TowerIdsNear(lanes[i], 7f);
                foreach (int id in standing)
                    if (sim.State.Buildings.TryResolve(id, out int bs)) { feed.Add((sim.State.Buildings.Items[bs].Pos, ("#" + id, 0))); handFed[id] = "wood"; }
                for (int n = standing.Count; n < want; n++)
                {
                    var tp = Shaped ? TowerSpot("arrow_tower", lanes[i], laneRoads[i], n)            // above the road, or beside it behind the wall
                                    : Spot("arrow_tower", lanes[i] + (n == 0 ? Vec2.Zero : Side(i) * (n % 2 == 1 ? 1f : -1f)));
                    reserved.Add((tp, 1f + 1f));
                    feed.Add((tp, (g.Name, Step(g, new PlaceBuilding("arrow_tower", tp, 0)))));
                    towers++;
                }
            }
            if (!(Shaped && P.Walls == Personality.WallDial.None))
                for (int i = 0; i < lanes.Count; i++)
                    if ((Shaped && P.Planner ? laneWalls[i] : AcrossRoad(laneRoads[i], lanes[i], Shaped ? 2f : 4f)) is (Vec2 wa, Vec2 wb)) Step(g, new PlaceWall(wa, wb, "palisade"));   // round 7: 2 m out, inside every lane tower's reach
            foreach (var (at, to) in feed)
            {
                var wn = NearestNode("woods", at, take: false);
                if (wn == null || Vec2.Dist(wn.Value, at) > 14f) continue; // a long belt to a lane tower gets cut: the hero feeds it instead
                wn = NearestNode("woods", at);
                int camp = Step(g, Drill("woods", wn.Value, at));
                g.Steps.Add(new PlanStep { RouteFrom = (g.Name, camp), RouteTo = to });
            }
            Log.Add($"night one: {towers} new arrow towers, palisades across {lanes.Count} roads: " + string.Join("; ", g.Steps.ConvertAll(x => x.Command != null ? Describe(x.Command) : $"belt {x.RouteFrom.Item2} to {x.RouteTo.Item1}{x.RouteTo.Item2}")));
            // (13 Nov evening: the newcomer's plan never grows its towers after night one: the wave scaling reads the lanes, which only the
            // other personalities set. Turned on for the planner it lost: 3.30 nights, 3.45 with the look-ahead choosing the spots, against 4.15,
            // its new towers dry 700 to 900 s a night on long belts from the combiner. Off until towers come with a short feed.)
            if (Newcomer) { BuildNewcomerPlan(fire, lanes, feed); return; }
            if (Shaped)
            {
                foreach (var l in lanes) nightStands.Add(l + (l - fire).Normalized * 1.5f);   // where a fighter hero stands at night
                BuildPersonalityGroups(fire, lanes, laneRoads, feed);
                return;
            }

            // 1. wood: the nearest woods into a storehouse by the fire.
            var w1 = NearestNode("woods", fire);
            if (w1 == null) { Log.Add("no woods left for the storehouse: the plan stops at night one"); return; }
            var storePos = Spot("storehouse", fire + (w1.Value - fire).Normalized * 6f);
            g = NewGroup("wood");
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
                RouteStep(g, forge, StepRef("wood", store));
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

        /// <summary>
        /// The newcomer (11 Nov, content's audit of what a new player does): after night one's towers, a camp straight into the core so the fire
        /// reaches level 2 by about minute 2; a sawmill into the core for planks; a second sawmill and a mine into a combiner by the first lane,
        /// its stone arrows belted to every tower; then a mason into the core and a catapult on its own mine (day 2); level 3 once that stands.
        /// The hero tops the towers up by hand at dusk; by night he stands just inside the busier lane and shoots.
        /// </summary>
        public bool Newcomer;
        /// <summary>Where the hero stands on each lane at night (the newcomer): 1.5 m out from the lane point toward its rift.</summary>
        readonly List<Vec2> nightStands = new List<Vec2>();

        void BuildNewcomerPlan(Vec2 fire, List<Vec2> lanes, List<(Vec2 at, (string, int) to)> towers)
        {
            WoodReserve = 10;
            foreach (var l in lanes) nightStands.Add(l + (l - fire).Normalized * 1.5f);
            var core = ("#" + sim.State.Hearthfire.Id, 0);

            var w1 = NearestNode("woods", fire);
            if (w1 == null) return;
            var g = NewGroup("fire");
            int c1 = Step(g, Drill("woods", w1.Value, fire));
            g.Steps.Add(new PlanStep { RouteFrom = (g.Name, c1), RouteTo = core });

            var w2 = NearestNode("woods", fire);
            if (w2 != null)
            {
                g = NewGroup("planks");
                if (!Sawmills)
                {
                    int cw = Step(g, Drill("woods", w2.Value, fire));                      // one wood (15 Nov): a second camp straight into the core
                    g.Steps.Add(new PlanStep { RouteFrom = (g.Name, cw), RouteTo = core });
                }
                else
                {
                    var sp = Shaped && P.Planner ? ProtectedSpot("sawmill", w2.Value + (fire - w2.Value).Normalized * 4f) : Spot("sawmill", w2.Value + (fire - w2.Value).Normalized * 4f);
                    int c2 = Step(g, Drill("woods", w2.Value, sp));
                    int saw = Step(g, new PlaceBuilding("sawmill", sp, 0));
                    RouteStep(g, c2, saw);
                    g.Steps.Add(new PlanStep { RouteFrom = (g.Name, saw), RouteTo = core });
                    if (Shaped && P.Planner) PlannerSecondCamp(g, saw, sp);
                }
            }

            var away = (fire - lanes[0]).Normalized;                                  // behind the core, off the enemies' road
            var beside = new Vec2(-away.y, away.x);
            var catPos = Spot("catapult", fire + beside * 6f);                          // reserved first, so no belt is routed across it
            var combPos = Spot("combiner", fire + away * 6f);
            var w3 = NearestNode("woods", combPos);
            var q1 = NearestNode("quarry", combPos);
            if (w3 != null && q1 != null)
            {
                g = NewGroup("stone arrows");
                int comb;
                if (!Sawmills)
                {
                    int c3 = Step(g, Drill("woods", w3.Value, combPos));                   // one wood (15 Nov): the camp straight into the combiner
                    comb = Step(g, new PlaceBuilding("combiner", combPos, 0));
                    RouteStep(g, c3, comb);
                }
                else
                {
                    var sp2 = Shaped && P.Planner ? ProtectedSpot("sawmill", w3.Value + (combPos - w3.Value).Normalized * 4f) : Spot("sawmill", w3.Value + (combPos - w3.Value).Normalized * 4f);
                    int c3 = Step(g, Drill("woods", w3.Value, sp2));
                    int saw2 = Step(g, new PlaceBuilding("sawmill", sp2, 0));
                    RouteStep(g, c3, saw2);
                    if (Shaped && P.Planner) PlannerSecondCamp(g, saw2, sp2);
                    comb = Step(g, new PlaceBuilding("combiner", combPos, 0));
                    RouteStep(g, saw2, comb);
                }
                int m1 = Step(g, Drill("quarry", q1.Value, combPos));
                RouteStep(g, m1, comb);
                foreach (var (_, to) in towers) g.Steps.Add(new PlanStep { RouteFrom = (g.Name, comb), RouteTo = to });
            }

            var q2 = NearestNode("quarry", fire);
            if (q2 != null)
            {
                g = NewGroup("blocks");
                var mp = Spot("mason", q2.Value + (fire - q2.Value).Normalized * 4f);
                int m2 = Step(g, Drill("quarry", q2.Value, mp));
                int mason = Step(g, new PlaceBuilding("mason", mp, 0));
                RouteStep(g, m2, mason);
                g.Steps.Add(new PlanStep { RouteFrom = (g.Name, mason), RouteTo = core });
            }

            var q3 = NearestNode("quarry", catPos);
            g = NewGroup("catapult");
            int cat = Step(g, new PlaceBuilding("catapult", catPos, 0));
            if (q3 != null) { int m3 = Step(g, Drill("quarry", q3.Value, catPos)); RouteStep(g, m3, cat); }
            Log.Add($"newcomer plan: fire camp {w1.Value}, combiner {combPos}, catapult {catPos}, {towers.Count} towers to arm with stone arrows");
        }

        /// <summary>The same building on the nearest free spot (an extractor: on the nearest free node of the kind under it), or null when there is none.</summary>
        PlaceBuilding Moved(PlaceBuilding pb)
        {
            if (IsExtractor(pb.Kind))
            {
                var st = sim.State;
                string kind = null;
                for (int s = 0; s < st.Nodes.High && kind == null; s++)
                    if (st.Nodes.IsAlive(s) && Vec2.DistSq(st.Nodes.Items[s].Pos, pb.Pos) < 2f) kind = st.NodeKindName(st.Nodes.Items[s].Kind);
                var n = kind == null ? null : NearestNode(kind, pb.Pos);
                return n == null ? null : new PlaceBuilding(pb.Kind, n.Value, pb.Rotation);
            }
            var p = Spot(pb.Kind, pb.Pos);
            return Vec2.DistSq(p, pb.Pos) < 0.01f ? null : new PlaceBuilding(pb.Kind, p, pb.Rotation);
        }

        /// <summary>The newcomer hero's place tonight: inside the lane with the most enemies within 30 m of it (the first lane when none).</summary>
        Vec2 NightStand()
        {
            var st = sim.State;
            int best = 0, bestN = -1;
            for (int i = 0; i < nightStands.Count; i++)
            {
                int n = 0;
                for (int s = 0; s < st.Enemies.High; s++)
                    if (st.Enemies.IsAlive(s) && Vec2.DistSq(new Vec2(st.Enemies.X[s], st.Enemies.Y[s]), nightStands[i]) < 900f) n++;
                if (n > bestN) { bestN = n; best = i; }
            }
            return nightStands[best];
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

        Group NewGroup(string name)
        {
            // Routes find their ends by group name: a second group of the same plan (a second sawmill) is numbered.
            string unique = name;
            for (int n = 2; groups.Exists(x => x.Name == unique); n++) unique = $"{name} {n}";
            var g = new Group { Name = unique }; groups.Add(g); return g;
        }

        int Step(Group g, Command c) { g.Steps.Add(new PlanStep { Command = c }); return g.Steps.Count - 1; }

        /// <summary>A step in another group, for a belt between groups.</summary>
        (string group, int index) StepRef(string group, int index) => (group, index);

        /// <summary>A belt from one planned building to another, routed at the moment it is built (both must stand).</summary>
        void RouteStep(Group g, int from, int to) => g.Steps.Add(new PlanStep { RouteFrom = (g.Name, from), RouteTo = (g.Name, to) });

        void RouteStep(Group g, int from, (string group, int index) to) => g.Steps.Add(new PlanStep { RouteFrom = (g.Name, from), RouteTo = to });

        void RouteStep(Group g, (string group, int index) from, int to) => g.Steps.Add(new PlanStep { RouteFrom = from, RouteTo = (g.Name, to) });

        /// <summary>The routed belt's points now, or null and the reason (one end not built yet, or no route).</summary>
        PlaceBelt RoutedBelt(PlanStep step, out string why)
        {
            why = null;
            int a = StepId(step.RouteFrom), b = StepId(step.RouteTo);
            if (StepDropped(step.RouteFrom) || StepDropped(step.RouteTo)) { why = "end_dropped"; return null; }
            if (a == 0 || b == 0) { why = "waiting_for_ends"; return null; }
            var r = Shaped && P.Planner ? sim.RouteBelt(a, b, ReservedCells()) : sim.RouteBelt(a, b);   // the planner's belts go round the spots its plan keeps
            // 13 Nov: the maker's output is taken. Do what the screen says: draw from the junction it names, or put one where it says and
            // route from it next time round (a combiner feeding several trunks).
            if (!r.Ok && r.Reason == "no_output" && Shaped)
            {
                if (r.FromJunction) r = sim.RouteBelt(r.OutputTo, b);
                else if (r.OutputTo != 0 && sim.Apply(new PlaceBuilding(CommandLog.Junction, r.OutputAt, 0)).Ok) { why = "waiting_for_ends"; return null; }
            }
            if (!r.Ok) { why = r.Reason; return null; }
            return new PlaceBelt(new List<Vec2>(r.Points));
        }

        bool StepDropped((string group, int index) at)
        {
            if (at.group.StartsWith("#")) return !sim.State.Buildings.TryResolve(int.Parse(at.group.Substring(1)), out _);
            var g = groups.Find(x => x.Name == at.group);
            return g == null || at.index >= g.Steps.Count || g.Steps[at.index].Abandoned;
        }

        int StepId((string group, int index) at)
        {
            if (at.group.StartsWith("#")) return int.Parse(at.group.Substring(1)); // a building the map placed, by its id
            var g = groups.Find(x => x.Name == at.group);
            if (g == null || at.index >= g.Steps.Count) return 0;
            var s = g.Steps[at.index];
            return s.Done ? s.Id : 0;
        }

        /// <summary>The ids of the towers standing within r of p.</summary>
        List<int> TowerIdsNear(Vec2 p, float r)
        {
            var st = sim.State;
            var ids = new List<int>();
            for (int s = 0; s < st.Buildings.High; s++)
                if (st.Buildings.IsAlive(s) && st.IsTower(st.Buildings.Items[s]) && Vec2.Dist(st.Buildings.Items[s].Pos, p) <= r) ids.Add(st.Buildings.IdOf(s));
            return ids;
        }

        /// <summary>Arrow towers standing within r of p (the map's own count).</summary>
        int TowersNear(Vec2 p, float r)
        {
            var st = sim.State;
            int n = 0;
            for (int s = 0; s < st.Buildings.High; s++)
                if (st.Buildings.IsAlive(s) && st.IsTower(st.Buildings.Items[s]) && Vec2.Dist(st.Buildings.Items[s].Pos, p) <= r) n++;
            return n;
        }

        /// <summary>A wall across the road, out beyond the lane point toward the rift, from rock to rock (at most 12 m each way); null without a road.</summary>
        (Vec2, Vec2)? AcrossRoad(List<Vec2> road, Vec2 lane, float beyond)
        {
            if (road == null || road.Count < 3) return null;
            int k = 0;
            for (int i = 1; i < road.Count; i++) if (Vec2.DistSq(road[i], lane) < Vec2.DistSq(road[k], lane)) k = i;
            // The road runs from the rift to the fire: earlier points are further out.
            int at = k;
            while (at > 0 && Vec2.Dist(road[at], lane) < beyond) at--;
            var dir = (road[Math.Min(road.Count - 1, at + 1)] - road[Math.Max(0, at - 1)]).Normalized;
            // Walls run along tile edges: straight across on the axis nearest to across the road.
            var across = Math.Abs(dir.x) > Math.Abs(dir.y) ? new Vec2(0, 1) : new Vec2(1, 0);
            var c = new Vec2((float)Math.Round(road[at].x), (float)Math.Round(road[at].y));
            float a1 = Math.Min(8f, Reach(c, across)), a2 = Math.Min(8f, Reach(c, across * -1f));
            var a = c + across * a1; var b = c - across * a2;
            return (new Vec2((float)Math.Round(a.x), (float)Math.Round(a.y)), new Vec2((float)Math.Round(b.x), (float)Math.Round(b.y)));
        }

        /// <summary>The nearest node of this kind not taken by the plan yet (position rounded to the lattice), or null. take false: only look.</summary>
        Vec2? NearestNode(string kind, Vec2 from, bool take = true)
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
            if (!take) return st.Nodes.Items[best].Pos;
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
                            var p = sim.SnapBuilding(near + new Vec2(dx, dy), size);
                            if (Overlaps(p, size * 0.5f + 1f)) continue;
                            if (k >= 0 && w.CheckBuilding(k, p, out _) != null) continue;
                            reserved.Add((p, size * 0.5f + 1f));
                            return p;
                        }
            }
            finally { w.Options.PlaceOnlyInRevealed = fogRule; }
            return sim.SnapBuilding(near, size);
        }

        bool Overlaps(Vec2 p, float h)
        {
            foreach (var (c, rh) in reserved)
                if (Math.Abs(p.x - c.x) < h + rh - 1f && Math.Abs(p.y - c.y) < h + rh - 1f) return true;
            return false;
        }
    }
}
