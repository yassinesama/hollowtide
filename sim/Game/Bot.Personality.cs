using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 13 Nov, the bot family (Yassine through shift-game-design): one bot whose way of playing is a set of dials, so the tournament can run any
    /// mix. A named personality is one setting of every dial. "optimiser" is the generic bot exactly as it played before (the reference).
    /// </summary>
    public sealed class Personality
    {
        public enum WallDial { None, Bit, Lot }
        public enum TowerDial { Normal, Many, FewStrong }
        public enum AmmoDial { Wood, StoneArrows, Best }
        public enum MixDial { ArrowOnly, PlusCatapult, All }
        public enum HeroDial { Gatherer, Carrier, Fighter }
        public enum TechDial { None, Towers, Hero, Works, Balanced }
        public enum UnitDial { None, Some, Cap }

        public string Name = "optimiser";
        public WallDial Walls = WallDial.Bit;
        public TowerDial Towers = TowerDial.Normal;
        public AmmoDial Ammo = AmmoDial.Wood;
        public MixDial Mix = MixDial.All;
        /// <summary>Economy against defence: true builds the works (planks, blocks, storehouse) before any tower past night one, and grows the fire whenever it can.</summary>
        public bool EconomyFirst;
        /// <summary>Wood kept in the pile before the fire grows (the bot's WoodReserve).</summary>
        public int Bank = 60;
        public HeroDial Hero = HeroDial.Carrier;
        public TechDial Tech = TechDial.None;
        public UnitDial Units = UnitDial.None;
        /// <summary>Upgrades its towers to stone (the reinforce) whenever the pile has the blocks, by day.</summary>
        public bool Reinforce;
        /// <summary>Plays the newcomer's plan (fire camp, sawmill, combiner, mason, catapult).</summary>
        public bool NewcomerPlan;
        /// <summary>The generic bot of before, untouched: towers on the road, its own walls and groups. Every other personality uses the placement rule.</summary>
        public bool Reference;
        /// <summary>
        /// Family-2 (13 Nov, after the first tournament: every bot under built). Each day it reads tonight's announced wave, weighs its hit points
        /// against what its fed towers shoot in a night, and adds a fed tower (with its camp, and stone arrows when a combiner stands) until they
        /// match; with wood to spare it adds a camp into the core. Stone arrows for every personality (the best ammo a rule bot makes).
        /// </summary>
        public bool ScaleToWave;
        /// <summary>
        /// Above 0 (the yassine bot, 13 Nov, from his 11 Nov valley log): on each lane two columns of arrow towers this many pairs long, across
        /// the road, a trunk belt of junctions between them so each junction feeds the tower on either side, stone arrows from the combiner
        /// at its head and its tail running on into the Hearthfire (arrows made by day are stored, not lost).
        /// </summary>
        public int Columns;
        /// <summary>
        /// 13 Nov evening (Yassine's review of the yassine bot: "play like in chess and guess what's next"; DESIGN.md, the planner): the
        /// newcomer's dials, but towers and walls are placed from a traffic map, the coming night played on a copy of the game.
        /// </summary>
        public bool Planner;

        /// <summary>The dials in one line, for the data file and the replay index.</summary>
        public string Dials() =>
            $"walls={Walls} towers={Towers} ammo={Ammo} mix={Mix} economyFirst={EconomyFirst} bank={Bank} hero={Hero} tech={Tech} units={Units} reinforce={Reinforce} newcomer={NewcomerPlan} reference={Reference} scale={ScaleToWave} columns={Columns}" + (Planner ? " planner=True" : "");

        public Personality Copy() => (Personality)MemberwiseClone();

        /// <summary>The same personality as family-2: scaled to the wave, stone arrows. The reference stays as it was.</summary>
        public Personality Scaled()
        {
            var c = Copy();
            if (c.Reference) return c;
            c.ScaleToWave = true;
            if (c.Ammo == AmmoDial.Wood) c.Ammo = AmmoDial.StoneArrows;
            return c;
        }

        /// <summary>The named personalities, in the order they are reported.</summary>
        public static readonly string[] Names = { "optimiser", "newcomer", "turtle", "greedy", "hero_carry", "many_towers", "few_strong", "combiner", "upgrader", "yassine", "planner" };

        public static Personality Named(string name)
        {
            switch (name)
            {
                case "optimiser": return new Personality { Name = name, Reference = true };
                case "newcomer": return new Personality { Name = name, NewcomerPlan = true, Walls = WallDial.Bit, Ammo = AmmoDial.StoneArrows, Mix = MixDial.PlusCatapult, Bank = 10, Hero = HeroDial.Fighter };
                case "turtle": return new Personality { Name = name, Walls = WallDial.Lot, Towers = TowerDial.Many, Mix = MixDial.PlusCatapult, Bank = 120, Hero = HeroDial.Carrier, Tech = TechDial.Towers, Reinforce = true };
                case "greedy": return new Personality { Name = name, Walls = WallDial.None, EconomyFirst = true, Bank = 0, Hero = HeroDial.Gatherer, Tech = TechDial.Works, Mix = MixDial.All };
                case "hero_carry": return new Personality { Name = name, Walls = WallDial.Bit, Towers = TowerDial.FewStrong, Mix = MixDial.ArrowOnly, Hero = HeroDial.Fighter, Tech = TechDial.Hero, Units = UnitDial.Some };
                case "many_towers": return new Personality { Name = name, Walls = WallDial.Bit, Towers = TowerDial.Many, Mix = MixDial.All, Hero = HeroDial.Carrier, Tech = TechDial.Balanced };
                case "few_strong": return new Personality { Name = name, Walls = WallDial.Bit, Towers = TowerDial.FewStrong, Ammo = AmmoDial.Best, Mix = MixDial.All, Hero = HeroDial.Carrier, Tech = TechDial.Towers, Reinforce = true };
                case "combiner": return new Personality { Name = name, Walls = WallDial.Bit, Ammo = AmmoDial.StoneArrows, Mix = MixDial.ArrowOnly, Hero = HeroDial.Carrier, Tech = TechDial.Towers };
                case "upgrader": return new Personality { Name = name, Walls = WallDial.Bit, Towers = TowerDial.FewStrong, Mix = MixDial.All, Hero = HeroDial.Carrier, Tech = TechDial.Balanced, Reinforce = true, Units = UnitDial.Some };
                case "yassine": return new Personality { Name = name, EconomyFirst = true, Bank = 20, Walls = WallDial.Lot, Ammo = AmmoDial.StoneArrows, Mix = MixDial.PlusCatapult, Hero = HeroDial.Fighter, Tech = TechDial.Towers, Columns = 5 };
                case "planner": return new Personality { Name = name, NewcomerPlan = true, Walls = WallDial.Bit, Ammo = AmmoDial.StoneArrows, Mix = MixDial.PlusCatapult, Bank = 10, Hero = HeroDial.Fighter, Planner = true };
                default: throw new ArgumentException("no personality " + name);
            }
        }
    }

    public sealed partial class Bot
    {
        /// <summary>Which bot played a row of tournament data: reference (the generic bot of before), family-1 (the first dials, 13 Nov), family-2 (scaled to the wave), or none.</summary>
        public string Version => P == null ? "none" : P.Reference ? "reference" : P.Planner ? "planner-1" : P.ScaleToWave ? "family-2" : "family-1";

        /// <summary>The personality playing, or null for the bots of before (first map plan, newcomer hook, benches).</summary>
        public readonly Personality P;
        /// <summary>Seeded variation (13 Nov): small shifts in timing and spots so many seeds of one personality are not one game repeated.</summary>
        System.Random jitter;
        int startDelaySeconds;
        /// <summary>The techs bought, each with the night it was bought on.</summary>
        public readonly List<(string tech, int night)> Bought = new List<(string, int)>();
        /// <summary>Wood the bot spent putting lost things back (ruins rebuilt, walls and belts laid again).</summary>
        public int WoodSpentRebuilding;

        bool Shaped => P != null && !P.Reference;

        void SetUpJitter(ulong seed)
        {
            if (P == null) return;
            ulong h = seed * 0x9E3779B97F4A7C15UL;
            foreach (char c in P.Name) h = (h ^ c) * 1099511628211UL;
            jitter = new System.Random((int)(h ^ (h >> 32)));
            if (P.Reference) return;                                                        // the reference plays exactly as before
            startDelaySeconds = jitter.Next(0, 16);
            WoodReserve = Math.Max(0, P.Bank + jitter.Next(-10, 11));
        }

        /// <summary>The strongest wall kind this wall can be built in now, level, ring and pile allowing (stone, then plank, then palisade); its own kind when none can.</summary>
        string WallKindFor(PlaceWall w)
        {
            foreach (var k in new[] { "stone", "plank", "palisade" })
                if (sim.Check(w with { Kind = k }).Ok) return k;
            return w.Kind;
        }

        /// <summary>
        /// Yassine's placement rule (13 Nov): a tower stands where it shoots the road from safety. High ground above the road within its range
        /// first (shots cross cliffs, melee does not); else beside the road, off it, on the fire's side (behind the lane wall).
        /// </summary>
        Vec2 TowerSpot(string kind, Vec2 lane, List<Vec2> road, int nth)
        {
            if (Shaped && P.Planner && TrafficSpot(kind) is Vec2 planned) return planned;
            var t = sim.Content.Tables;
            int k = t.FindBuilding(kind);
            float range = k >= 0 ? t.Buildings[k].Range + sim.World.TowerRangeAdd : 12f;
            var grid = sim.World.Grid;
            var onRoad = new HashSet<int>();
            if (road != null) foreach (var p in road) { int c = grid.CellOf(p); onRoad.Add(c); for (int s = 0; s < 4; s++) { int n = sim.World.Neighbour(c, s); if (n >= 0) onRoad.Add(n); } }
            int roadLevel = grid.level[grid.CellOf(lane)];
            float reach = Math.Max(4f, range - 3f);
            var shift = jitter != null ? new Vec2(jitter.Next(-1, 2), jitter.Next(-1, 2)) : Vec2.Zero;
            // High ground: a cell on a higher plateau, within reach of the lane point, nearest the lane first; the nth tower takes the nth spot.
            var high = new List<(float d, Vec2 p)>();
            for (float dy = -reach; dy <= reach; dy += 1f)
                for (float dx = -reach; dx <= reach; dx += 1f)
                {
                    var q = lane + new Vec2(dx, dy);
                    if (!grid.InMap(q)) continue;
                    int c = grid.CellOf(q);
                    if (grid.level[c] <= roadLevel || onRoad.Contains(c)) continue;
                    float d = Vec2.Dist(q, lane);
                    if (d > reach) continue;
                    high.Add((d, q));
                }
            high.Sort((a, b) => a.d.CompareTo(b.d));
            int skip = nth;
            foreach (var (_, q) in high)
            {
                var p = sim.SnapBuilding(q + shift, k >= 0 ? t.Buildings[k].Size : 2f);
                if (Overlaps(p, (k >= 0 ? t.Buildings[k].Size : 2f) * 0.5f + 1f) || (k >= 0 && sim.World.CheckBuilding(k, p, out _) != null)) continue;
                if (skip-- > 0) continue;
                float size = k >= 0 ? t.Buildings[k].Size : 2f;
                reserved.Add((p, size * 0.5f + 1f));
                return p;
            }
            // Beside the road: 4 m off it, on alternate sides, pulled 2 m toward the fire so the lane wall in front covers it.
            var fire = sim.Map.Hearthfire;
            var toFire = (fire - lane).Normalized;
            var side = new Vec2(-toFire.y, toFire.x) * (nth % 2 == 0 ? 4f : -4f);
            var want = lane + side + toFire * (2f + 2f * (nth / 2)) + shift;
            var spot = Spot(kind, want);
            if (onRoad.Contains(grid.CellOf(spot))) spot = Spot(kind, want + side * 0.5f);
            return spot;
        }

        /// <summary>
        /// The personality's own groups after night one: the works and the defence in the order its economy dial says, with its tower count,
        /// ammo and mix.
        /// </summary>
        void BuildPersonalityGroups(Vec2 fire, List<Vec2> lanes, List<List<Vec2>> roads, List<(Vec2 at, (string, int) to)> feed)
        {
            var core = ("#" + sim.State.Hearthfire.Id, 0);
            var works = new List<Action>();
            var defence = new List<Action>();

            works.Add(() => PlanFireWood(fire, core));
            works.Add(() => PlanPlanks(fire, core));
            works.Add(() => PlanBlocks(fire, core));

            if (P.Columns > 0)
            {
                // His economy (11 Nov log, by day 2): about 6 camps and 3 sawmills, a mason, mines for the combiner. Two more sawmills and two
                // more camps into the core on top of the works above.
                for (int extra = 0; extra < 2; extra++) works.Add(works[1]);
                works.Add(works[0]); works.Add(works[0]);
            }

            // More plain towers: two more on each lane, each with its own camp when woods are near (else the hero feeds it).
            if (P.Towers == Personality.TowerDial.Many)
                defence.Add(() => PlanMoreTowers(lanes, roads, feed));

            // Stone arrows: a sawmill and a mine into a combiner behind the fire, its arrows belted to every tower fed so far.
            Action stoneArrows = null;
            if (P.Ammo != Personality.AmmoDial.Wood)
                defence.Add(stoneArrows = () => PlanStoneArrows(fire, lanes, feed));

            Action columns = null;
            if (P.Columns > 0)
                defence.Add(columns = () => { for (int i = 0; i < lanes.Count; i++) ColumnsOn(i, LaneAt(lanes, i), core); });

            if (P.Mix != Personality.MixDial.ArrowOnly)
                defence.Add(() => PlanCatapult(lanes, roads));

            if (P.Mix == Personality.MixDial.All)
                defence.Add(() => PlanFrostAndFlame(fire, lanes, roads));

            if (P.Units != Personality.UnitDial.None)
                defence.Add(() => PlanBarracks(fire, lanes));

            if (P.Walls == Personality.WallDial.Lot)
                defence.Add(() => PlanMoreWalls(lanes, roads));

            planLanes = lanes; planRoads = roads;
            if (P.Columns > 0 && stoneArrows != null && columns != null)
            {
                // His pace (round 4: the bot built too slowly): the fire camp and one sawmill, then the combiner (a second one for a second
                // lane) and the columns at once, then the rest of the works and the defence.
                var order = new List<Action> { works[0], works[1], stoneArrows };
                if (lanes.Count > 1) order.Add(stoneArrows);
                order.Add(columns);
                foreach (var a in defence) if (a != stoneArrows && a != columns) order.Add(a);
                for (int i = 2; i < works.Count; i++) order.Add(works[i]);
                foreach (var a in order) a();
                return;
            }
            foreach (var a in P.EconomyFirst ? works : defence) a();
            foreach (var a in P.EconomyFirst ? defence : works) a();
        }

        /// <summary>A camp on these woods feeding a sawmill on this spot, belted: the sawmill's step.</summary>
        int SawmillChain(Group g, Vec2 woods, Vec2 spot)
        {
            int camp = Step(g, Drill("woods", woods, spot));
            int saw = Step(g, new PlaceBuilding("sawmill", spot, 0));
            RouteStep(g, camp, saw);
            return saw;
        }

        /// <summary>A mine on this quarry, belted into a step already planned.</summary>
        void QuarryInto(Group g, Vec2 quarry, Vec2 near, int into)
        {
            int mine = Step(g, Drill("quarry", quarry, near));
            RouteStep(g, mine, into);
        }

        // The parts of the personality's plan, one group each, as BuildPersonalityGroups orders them.
        static Vec2 LaneAt(List<Vec2> lanes, int i) => lanes[Math.Min(i, lanes.Count - 1)];
        static List<Vec2> RoadAt(List<List<Vec2>> roads, int i) => roads.Count == 0 ? null : roads[Math.Min(i, roads.Count - 1)];

        void PlanFireWood(Vec2 fire, (string, int) core)
        {
            var w1 = NearestNode("woods", fire);
            if (w1 == null) return;
            var g = NewGroup("fire wood");
            int c1 = Step(g, Drill("woods", w1.Value, fire));
            g.Steps.Add(new PlanStep { RouteFrom = (g.Name, c1), RouteTo = core });
        }

        void PlanPlanks(Vec2 fire, (string, int) core)
        {
            var w2 = NearestNode("woods", fire);
            if (w2 == null) return;
            var g = NewGroup("planks");
            if (!Sawmills)
            {
                int cw = Step(g, Drill("woods", w2.Value, fire));                          // one wood (15 Nov): another camp straight into the core
                g.Steps.Add(new PlanStep { RouteFrom = (g.Name, cw), RouteTo = core });
                return;
            }
            var sp = Spot("sawmill", w2.Value + (fire - w2.Value).Normalized * 4f);
            int saw = SawmillChain(g, w2.Value, sp);
            g.Steps.Add(new PlanStep { RouteFrom = (g.Name, saw), RouteTo = core });
        }

        void PlanBlocks(Vec2 fire, (string, int) core)
        {
            var q = NearestNode("quarry", fire);
            if (q == null) return;
            var g = NewGroup("blocks");
            var mp = Spot("mason", q.Value + (fire - q.Value).Normalized * 4f);
            int m = Step(g, Drill("quarry", q.Value, mp));
            int mason = Step(g, new PlaceBuilding("mason", mp, 0));
            RouteStep(g, m, mason);
            g.Steps.Add(new PlanStep { RouteFrom = (g.Name, mason), RouteTo = core });
        }

        void PlanMoreTowers(List<Vec2> lanes, List<List<Vec2>> roads, List<(Vec2 at, (string, int) to)> feed)
        {
            Vec2 Lane(int i) => LaneAt(lanes, i);
            List<Vec2> Road(int i) => RoadAt(roads, i);
            var g = NewGroup("more towers");
            for (int i = 0; i < lanes.Count; i++)
                for (int n = 0; n < 2; n++)
                {
                    var tp = TowerSpot("arrow_tower", Lane(i), Road(i), 3 + n);
                    int tw = Step(g, new PlaceBuilding("arrow_tower", tp, 0));
                    feed.Add((tp, (g.Name, tw)));
                    var wn = NearestNode("woods", tp, take: false);
                    if (wn == null || Vec2.Dist(wn.Value, tp) > 14f) continue;
                    wn = NearestNode("woods", tp);
                    int camp = Step(g, Drill("woods", wn.Value, tp));
                    RouteStep(g, camp, tw);
                }
        }

        void PlanStoneArrows(Vec2 fire, List<Vec2> lanes, List<(Vec2 at, (string, int) to)> feed)
        {
            Vec2 Lane(int i) => LaneAt(lanes, i);
            var away = (fire - Lane(0)).Normalized;
            var combPos = Spot("combiner", fire + away * 6f);
            var w3 = NearestNode("woods", combPos);
            var q1 = NearestNode("quarry", combPos);
            if (w3 == null || q1 == null) return;
            var g = NewGroup("stone arrows");
            int comb;
            if (!Sawmills)
            {
                int cw = Step(g, Drill("woods", w3.Value, combPos));                   // one wood (15 Nov): the camp straight into the combiner
                comb = Step(g, new PlaceBuilding("combiner", combPos, 0));
                RouteStep(g, cw, comb);
            }
            else
            {
                var sp2 = Spot("sawmill", w3.Value + (combPos - w3.Value).Normalized * 4f);
                int saw2 = SawmillChain(g, w3.Value, sp2);
                comb = Step(g, new PlaceBuilding("combiner", combPos, 0));
                RouteStep(g, saw2, comb);
            }
            QuarryInto(g, q1.Value, combPos, comb);
            if (P.Columns > 0) return;                                                     // the columns' trunk takes the arrows
            foreach (var (_, to) in feed.ToArray()) g.Steps.Add(new PlanStep { RouteFrom = (g.Name, comb), RouteTo = to });
        }

        void PlanCatapult(List<Vec2> lanes, List<List<Vec2>> roads)
        {
            Vec2 Lane(int i) => LaneAt(lanes, i);
            List<Vec2> Road(int i) => RoadAt(roads, i);
            var g = NewGroup("catapult");
            var cp = TowerSpot("catapult", Lane(0), Road(0), 5);
            int cat = Step(g, new PlaceBuilding("catapult", cp, 0));
            var q3 = NearestNode("quarry", cp);
            if (q3 != null) { int m3 = Step(g, Drill("quarry", q3.Value, cp)); RouteStep(g, m3, cat); }
        }

        void PlanFrostAndFlame(Vec2 fire, List<Vec2> lanes, List<List<Vec2>> roads)
        {
            Vec2 Lane(int i) => LaneAt(lanes, i);
            List<Vec2> Road(int i) => RoadAt(roads, i);
            var lapis = NearestNode("lapis", fire);
            if (lapis != null)
            {
                var g = NewGroup("frost");
                var fp = TowerSpot("frost_tower", Lane(1), Road(1), 6);
                int frost = Step(g, new PlaceBuilding("frost_tower", fp, 0));
                int d = Step(g, Drill("lapis", lapis.Value, fp));
                RouteStep(g, d, frost);
            }
            var coal = NearestNode("coal", fire);
            if (coal != null)
            {
                var g = NewGroup("flame");
                var fp = TowerSpot("flame_tower", Lane(0), Road(0), 7);
                int flame = Step(g, new PlaceBuilding("flame_tower", fp, 0));
                int d = Step(g, Drill("coal", coal.Value, fp));
                RouteStep(g, d, flame);
            }
        }

        void PlanBarracks(Vec2 fire, List<Vec2> lanes)
        {
            Vec2 Lane(int i) => LaneAt(lanes, i);
            var g = NewGroup("barracks");
            var bp = Spot("barracks", fire + (fire - Lane(0)).Normalized * 7f);
            barracksStep = (g.Name, Step(g, new PlaceBuilding("barracks", bp, 0)));
        }

        void PlanMoreWalls(List<Vec2> lanes, List<List<Vec2>> roads)
        {
            Vec2 Lane(int i) => LaneAt(lanes, i);
            List<Vec2> Road(int i) => RoadAt(roads, i);
            var g = NewGroup("more walls");
            g.MinWood = 60;
            for (int i = 0; i < lanes.Count; i++)
            {
                // Round 7 (runners broke every wall themselves, 14 to 25 m out): layers close in front of the towers, where they all reach.
                if (AcrossRoad(Road(i), Lane(i), 5f) is (Vec2 a, Vec2 b)) Step(g, new PlaceWall(a, b, "palisade"));
                if (AcrossRoad(Road(i), Lane(i), 8f) is (Vec2 c, Vec2 d)) Step(g, new PlaceWall(c, d, "palisade"));
            }
        }

        (string group, int index) barracksStep;

        /// <summary>Every tower and trunk tile of a block of columns is free ground with nothing standing or planned on it.</summary>
        bool BlockFits(Vec2 a, bool alongY, float tx, float ty, int pairs)
        {
            var t = sim.Content.Tables;
            int tower = t.FindBuilding("arrow_tower");
            var w = sim.World;
            bool fog = w.Options.PlaceOnlyInRevealed;
            w.Options.PlaceOnlyInRevealed = false;
            try
            {
                for (int k = 0; k < pairs; k++)
                {
                    var j = alongY ? new Vec2(tx, a.y + 2 * k) : new Vec2(a.x + 2 * k, ty);
                    foreach (float side in new[] { -1.5f, 1.5f })
                    {
                        var tp = alongY ? new Vec2(tx + side, j.y + 0.5f) : new Vec2(j.x + 0.5f, ty + side);
                        if (Overlaps(tp, 1f) || w.CheckBuilding(tower, tp, out _) != null) return false;
                    }
                }
                for (int i = 0; i <= 2 * pairs; i++)
                {
                    var p = alongY ? new Vec2(tx, a.y + i) : new Vec2(a.x + i, ty);
                    int cell = w.Grid.CellOf(p);
                    if (!w.TileEmpty(cell) || Overlaps(p, 0.5f)) return false;
                }
                return true;
            }
            finally { w.Options.PlaceOnlyInRevealed = fog; }
        }

        /// <summary>A free spot for an unloader touching the fire (it takes from the pile only beside it), or null.</summary>
        Vec2? UnloaderSpot(Vec2 toward)
        {
            var t = sim.Content.Tables;
            int k = t.FindBuilding("unloader"), f = t.FindBuilding("hearthfire");
            float reach = (t.Buildings[f].Size + t.Buildings[k].Size) * 0.5f;
            var fire = sim.State.Hearthfire.Pos;
            Vec2? best = null; float bd = float.MaxValue;
            for (float dy = -reach; dy <= reach; dy += 1f)
                for (float dx = -reach; dx <= reach; dx += 1f)
                {
                    if (Math.Abs(dx) < reach && Math.Abs(dy) < reach) continue;                     // round the fire's edge only
                    var p = sim.SnapBuilding(fire + new Vec2(dx, dy), t.Buildings[k].Size);
                    if (!sim.Check(new PlaceBuilding("unloader", p, 0)).Ok && !sim.Check(new PlaceBuilding("unloader", p, 0)).Reason.StartsWith("not_enough")) continue;
                    float d = Vec2.DistSq(p, toward);
                    if (d < bd) { bd = d; best = p; }
                }
            return best;
        }
        readonly HashSet<int> unloaderOn = new HashSet<int>();

        /// <summary>
        /// Two columns of arrow towers across the road at this lane, his way: a straight trunk belt along the line, a junction on it at each
        /// pair (it feeds the tower on either side), the combiner's arrows routed into its head and its tail routed on into the Hearthfire.
        /// </summary>
        void ColumnsOn(int lane, Vec2 at, (string, int) core) => ColumnsOn(lane, at, core, P.Columns);

        void ColumnsOn(int lane, Vec2 at, (string, int) core, int pairs)
        {
            var fire = sim.Map.Hearthfire;
            var toFire = (fire - at).Normalized;
            bool alongY = Math.Abs(toFire.x) >= Math.Abs(toFire.y);                               // the road runs east to west: the line runs north to south
            // Round 5: the whole block must fit (every tower and trunk tile free, nothing planned there): else it moves out toward its rift,
            // 3 m at a time, up to 24 m; no fit, no block.
            float tx = 0, ty = 0;
            Vec2 a = default, b = default;
            bool fits = false;
            for (int step = 0; step <= 8 && !fits; step++)
            {
                var c = at - toFire * (3f * step);
                tx = (float)Math.Floor(c.x) + 0.5f; ty = (float)Math.Floor(c.y) + 0.5f;
                a = alongY ? new Vec2(tx, ty - pairs) : new Vec2(tx - pairs, ty);
                b = alongY ? new Vec2(tx, ty + pairs) : new Vec2(tx + pairs, ty);
                fits = BlockFits(a, alongY, tx, ty, pairs);
            }
            if (!fits) { Log.Add($"no room for a block of columns near {at} on lane {lane + 1}"); return; }
            int unloaderAfter = -1;
            var g = NewGroup($"columns {lane + 1}");
            var towersGroup = NewGroup($"column towers {lane + 1}");
            // The trunk (cheap: a belt and junctions) goes right after night one, before other belts can cross its line; the towers wait for wood.
            groups.Remove(g);
            groups.Insert(Math.Min(1, groups.Count), g);
            Step(g, new PlaceBelt(new List<Vec2> { a, b }));
            reserved.Add(((a + b) * 0.5f, pairs + 0.5f));
            int first = -1, last = -1;
            int campsAt = towersGroup.Steps.Count;                                                // round 8: the trunk's wood comes first, before its towers
            for (int k = 0; k < pairs; k++)
            {
                // Trunk tiles are on tile centres (halves); a junction on one, the 2 by 2 towers (on whole numbers) beside it covering it and the next.
                var j = alongY ? new Vec2(tx, a.y + 2 * k) : new Vec2(a.x + 2 * k, ty);
                int js = Step(g, new PlaceBuilding(CommandLog.Junction, j, 0));
                if (first < 0) first = js;
                last = js;
                foreach (float side in new[] { -1.5f, 1.5f })
                {
                    var tp = alongY ? new Vec2(tx + side, j.y + 0.5f) : new Vec2(j.x + 0.5f, ty + side);
                    reserved.Add((tp, 2f));
                    Step(towersGroup, new PlaceBuilding("arrow_tower", tp, 0));
                }
                if (k == (pairs - 1) / 2) unloaderAfter = towersGroup.Steps.Count;                 // round 5: the source comes after half the towers, not all
            }
            // Round 8 (yassine's worst valley games: 11 to 15 towers at night 2's dusk, no combiner, no unloader, the towers dry for 800 to 1300
            // tower-seconds): two lumber camps belted into the trunk's head, before its towers, so the columns shoot wood (10 arrows a log) from day 1.
            for (int c = 0; c < 2; c++)
            {
                var woods = NearestNode("woods", at, take: false);
                if (woods == null || Vec2.Dist(woods.Value, at) > 30f) break;
                woods = NearestNode("woods", at);
                towersGroup.Steps.Insert(campsAt, new PlanStep { Command = Drill("woods", woods.Value, at) });
                towersGroup.Steps.Insert(campsAt + 1, new PlanStep { RouteFrom = (towersGroup.Name, campsAt), RouteTo = (g.Name, first) });
                campsAt += 2;
                if (unloaderAfter >= 0) unloaderAfter += 2;
            }
            // Round 5: a group waits at its first step that cannot be done yet, so what works without the combiner comes first: the tail into
            // the fire, then the unloader; the combiner's belt (it needs core level 2) last.
            if (last >= 0) g.Steps.Add(new PlanStep { RouteFrom = (g.Name, last), RouteTo = core });   // the tail runs on into the fire: arrows are stored
            if (!unloaderOn.Contains(lane))
            {
                // His stockpile trick: an unloader beside the fire pours the pile's best ammo onto this trunk (stone arrows once stocked, planks
                // before), so the columns are fed from day 1 and at night the belt carries the day's stock, not only the combiner's pace.
                unloaderOn.Add(lane);
                var up = Spot("unloader", fire + (at - fire).Normalized * 3f);
                int at0 = unloaderAfter >= 0 ? unloaderAfter : towersGroup.Steps.Count;
                towersGroup.Steps.Insert(at0, new PlanStep { Command = new PlaceBuilding("unloader", up, 0) });   // planks: in the towers group, so the cheap trunk never waits for them
                towersGroup.Steps.Insert(at0 + 1, new PlanStep { RouteFrom = (towersGroup.Name, at0), RouteTo = (g.Name, first) });
            }
            string combName = lane > 0 && groups.Exists(x => x.Name == "stone arrows 2") ? "stone arrows 2" : "stone arrows";   // a second lane has its own combiner
            var comb = groups.Find(x => x.Name == combName);
            if (comb != null && comb.Steps.Count > 3) towersGroup.Steps.Add(new PlanStep { RouteFrom = (combName, 3), RouteTo = (g.Name, first) });
        }
        List<Vec2> planLanes = new List<Vec2>();
        List<List<Vec2>> planRoads = new List<List<Vec2>>();
        int scaleCooldown, scaled, scaledCamps;
        readonly Dictionary<int, int> blocksOn = new Dictionary<int, int>();
        /// <summary>Family-2's last judgement, for the log: tonight's hit points against a night of the towers' shots.</summary>
        float lastNeed, lastHave;

        /// <summary>The lanes the wave preview shows tonight (a rift with a next wave), by index in planLanes; empty before dusk or with none shown.</summary>
        List<int> TonightLanes()
        {
            var st = sim.State;
            var lanes = new List<int>();
            foreach (var r in st.Rifts)
            {
                if (!r.Open || r.NextWave.Count == 0) continue;
                int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < planLanes.Count; i++) { float d = Vec2.Dist(planLanes[i], r.Pos); if (d < bd) { bd = d; best = i; } }
                if (best >= 0 && !lanes.Contains(best)) lanes.Add(best);
            }
            return lanes;
        }

        int emergencyCooldown;

        /// <summary>The hero at night: bow range of the enemy nearest the fire, between it and the fire; nothing near: the stand of tonight's lane.</summary>
        void EngageAtNight()
        {
            var st = sim.State;
            var h = st.Hero;
            var fire = st.Hearthfire.Pos;
            float bow = sim.Content.Hero.BowRange;
            int target = -1; float td = 45f;
            for (int s = 0; s < st.Enemies.High; s++)
            {
                if (!st.Enemies.IsAlive(s)) continue;
                float d = Vec2.Dist(new Vec2(st.Enemies.X[s], st.Enemies.Y[s]), fire);
                if (d < td) { td = d; target = s; }
            }
            if (target >= 0)
            {
                var e = new Vec2(st.Enemies.X[target], st.Enemies.Y[target]);
                if (Vec2.Dist(h.Pos, e) > bow - 1f)
                {
                    var stand = e + (fire - e).Normalized * Math.Min(bow - 2f, Vec2.Dist(e, fire));
                    sim.Apply(new HeroMove(stand));
                }
                return;
            }
            var lanes = TonightLanes();
            Vec2 wait = nightStands.Count == 0 ? fire : nightStands[Math.Min(lanes.Count > 0 ? lanes[0] : 0, nightStands.Count - 1)];
            if (Vec2.Dist(h.Pos, wait) > 1.5f) sim.Apply(new HeroMove(wait));
        }

        /// <summary>
        /// At night (every personality but the reference), when 5 or more enemies are within 12 m of the fire: an arrow tower on the nearest free spot between them and the
        /// fire, fed by the hero from the pile (one every 15 seconds, while 10 wood is left).
        /// </summary>
        void EmergencyTower()
        {
            var st = sim.State;
            if (--emergencyCooldown > 0) return;
            var fire = st.Hearthfire.Pos;
            int n = 0; var sum = Vec2.Zero;
            for (int s = 0; s < st.Enemies.High; s++)
            {
                if (!st.Enemies.IsAlive(s)) continue;
                var p = new Vec2(st.Enemies.X[s], st.Enemies.Y[s]);
                if (Vec2.Dist(p, fire) < 12f) { n++; sum = sum + p; }
            }
            if (n < 5 || st.PileByItem[st.ItemIndex("wood")] < 10) return;
            var at = sum * (1f / n);
            var spot = Spot("arrow_tower", fire + (at - fire).Normalized * 4f);
            var r = sim.Apply(new PlaceBuilding("arrow_tower", spot, 0));
            emergencyCooldown = 15;
            if (!r.Ok) return;
            handFed[r.Id] = "wood";
            sim.Apply(new SetFocus(new List<int> { r.Id }, "ranged"));
            Log.Add($"t={st.Clock.Tick / 20,4}s {n} enemies at the fire: an arrow tower at {spot}");
        }

        /// <summary>Tonight's announced wave in hit points: each entry's count times its groups times its hit points, on every rift.</summary>
        float WaveHitPoints()
        {
            var t = sim.Content.Tables;
            float shown = 0;
            foreach (var r in sim.State.Rifts) foreach (var w in r.NextWave) shown += t.Enemies[w.Enemy].Hp * w.Count * Math.Max(1, w.Groups);
            if (shown > 0) return shown;                                                         // at dusk: what the preview shows
            var wave = new List<WaveEntry>();
            sim.WaveFor(sim.State.Clock.Day, wave, out int boss, out _);
            float hp = 0;
            foreach (var w in wave) hp += t.Enemies[w.Enemy].Hp * w.Count * Math.Max(1, w.Groups);
            if (boss >= 0) hp += t.Enemies[boss].Hp;
            return hp * Math.Max(1, sim.State.Rifts.Count);
        }

        /// <summary>What the standing towers shoot in a night: each one's best feed it can be given (stone arrows once a combiner stands), damage times shots a second, times the night's seconds.</summary>
        float NightOfShots()
        {
            var st = sim.State;
            var t = sim.Content.Tables;
            bool stone = groups.Exists(g => g.Name == "stone arrows" && g.Steps.Count > 3 && g.Steps[3].Done);
            int stoneItem = st.ItemIndex("stone_arrow"), wood = st.ItemIndex("wood");
            float dps = 0;
            foreach (var b in StandingTowers())
            {
                var feeds = t.Buildings[b.Kind].FeedByItem;
                if (feeds == null) continue;
                ShotKind best = null;
                if (stone && stoneItem >= 0 && stoneItem < feeds.Length) best = feeds[stoneItem];
                if (best == null && wood >= 0 && wood < feeds.Length) best = feeds[wood];
                if (best == null) foreach (var f in feeds) if (f != null) { best = f; break; }
                if (best != null) dps += best.Damage * best.ShotsPerSecond;
            }
            return dps * sim.Content.Calendar.NightSeconds;
        }

        /// <summary>
        /// Family-2, every 5 seconds by day and dusk: when a night of shots is short of tonight's hit points (a tower lands about a third of
        /// its shots), one more fed tower on the next lane; else, with 200 wood spare, one more camp into the core (two a day at most).
        /// </summary>
        void ScaleStep()
        {
            if (!Shaped || !P.ScaleToWave) return;
            var st = sim.State;
            if (planLanes.Count == 0) return;
            if (st.Clock.Phase == Phase.Night) return;
            if (--scaleCooldown > 0) return;
            scaleCooldown = 5;
            foreach (var g in groups)
                if (g.Name.StartsWith("scale") && !g.Skipped)
                    foreach (var step in g.Steps) if (!step.Done && !step.Abandoned) return;   // the last one first
            int wood = st.PileByItem[st.ItemIndex("wood")];
            lastNeed = WaveHitPoints();
            lastHave = NightOfShots() * 0.35f;
            if (lastHave < lastNeed && wood >= 25 && P.Columns > 0)
            {
                // His way: the defence grows by blocks. Every third step a catapult on its own mine; else one more block of columns on the
                // next lane, beside the last one across the road (the line gets longer), fed from the combiner by a junction where it says.
                var lanesNow = TonightLanes();
                int li = lanesNow.Count > 0 ? lanesNow[scaled % lanesNow.Count] : scaled % planLanes.Count;
                var lane = planLanes[li];
                scaled++;
                if (scaled % 3 == 0)
                {
                    var g = NewGroup($"scale catapult {scaled}");
                    var cp = TowerSpot("catapult", lane, planRoads.Count > li ? planRoads[li] : null, 20 + scaled);
                    int cat = Step(g, new PlaceBuilding("catapult", cp, 0));
                    var q = NearestNode("quarry", cp);
                    if (q != null) { int m = Step(g, Drill("quarry", q.Value, cp)); RouteStep(g, m, cat); }
                    Log.Add($"t={st.Clock.Tick / 20,4}s tonight {lastNeed:0} hit points against {lastHave:0} landed: a catapult at {cp}");
                    return;
                }
                var toFire = (sim.Map.Hearthfire - lane).Normalized;
                var across = Math.Abs(toFire.x) >= Math.Abs(toFire.y) ? new Vec2(0, 1) : new Vec2(1, 0);
                int block = blocksOn.TryGetValue(li, out int bn) ? bn + 1 : 1;
                blocksOn[li] = block;
                float shift = (2 * P.Columns + 2) * ((block + 1) / 2) * (block % 2 == 1 ? 1f : -1f);
                ColumnsOn(li, lane + across * shift, ("#" + st.Hearthfire.Id, 0), P.Columns);
                Log.Add($"t={st.Clock.Tick / 20,4}s tonight {lastNeed:0} hit points against {lastHave:0} landed: block {block + 1} of columns on lane {li + 1}");
                return;
            }
            if (lastHave < lastNeed && wood >= 25)
            {
                var tonight = TonightLanes();
                int i = tonight.Count > 0 ? tonight[scaled % tonight.Count] : scaled % planLanes.Count;   // at dusk: the side the preview shows
                var g = NewGroup($"scale tower {++scaled}");
                var tp = TowerSpot("arrow_tower", planLanes[i], planRoads.Count > i ? planRoads[i] : null, 8 + scaled);
                int tw = Step(g, new PlaceBuilding("arrow_tower", tp, 0));
                var wn = NearestNode("woods", tp, take: false);
                if (wn != null && Vec2.Dist(wn.Value, tp) <= 14f) { wn = NearestNode("woods", tp); int camp = Step(g, Drill("woods", wn.Value, tp)); RouteStep(g, camp, tw); }
                var comb = groups.Find(x => x.Name == "stone arrows");
                if (comb != null && comb.Steps.Count > 3) RouteStep(g, ("stone arrows", 3), tw);
                Log.Add($"t={st.Clock.Tick / 20,4}s tonight {lastNeed:0} hit points against {lastHave:0} landed: one more tower at {tp}");
                return;
            }
            if (st.Clock.Phase == Phase.Day && wood > 200 && scaledCamps < 2 * st.Clock.Day)
            {
                var w = NearestNode("woods", sim.Map.Hearthfire);
                if (w == null) return;
                var g = NewGroup($"scale camp {++scaledCamps}");
                int c = Step(g, Drill("woods", w.Value, sim.Map.Hearthfire));
                g.Steps.Add(new PlanStep { RouteFrom = (g.Name, c), RouteTo = ("#" + st.Hearthfire.Id, 0) });
                Log.Add($"t={st.Clock.Tick / 20,4}s {wood} wood spare: one more camp into the core at {w.Value}");
            }
        }

        /// <summary>Once a second, by day: research, reinforce, walls to the strongest kind as they come back. Returns nothing; each is one command at most.</summary>
        void PersonalityStep()
        {
            if (!Shaped) return;
            var st = sim.State;
            if (!heroFocusSet) { heroFocusSet = sim.Apply(new SetFocus(new List<int> { st.Hero.Id }, "ranged")).Ok; }   // the hero takes archers first too
            // Research: every ember as it comes, down the dial's column (balanced: round the three columns in turn).
            if (P.Tech != Personality.TechDial.None && sim.Embers > 0)
            {
                var order = P.Tech switch
                {
                    Personality.TechDial.Towers => new[] { "towers" },
                    Personality.TechDial.Hero => new[] { "hero" },
                    Personality.TechDial.Works => new[] { "works" },
                    _ => new[] { "towers", "hero", "works" },
                };
                int start = P.Tech == Personality.TechDial.Balanced ? Bought.Count % 3 : 0;
                for (int i = 0; i < order.Length; i++)
                {
                    string col = order[(start + i) % order.Length];
                    string pick = null;
                    foreach (var tech in sim.Content.Techs)
                        if (tech.Column == col && sim.ResearchWhy(tech.Id) == null && (pick == null || tech.Tier < TierOf(pick))) pick = tech.Id;
                    if (pick != null && sim.Apply(new Research(pick)).Ok) { Bought.Add((pick, st.Clock.Day)); Log.Add($"t={st.Clock.Tick / 20,4}s researched {pick}"); break; }
                }
            }
            if (st.Clock.Phase == Phase.Night) EmergencyTower();                                // every personality builds where they get through
            else SetUnloaders();
            if (st.Clock.Phase != Phase.Day) return;
            // (Round 5 tried growing the fire to level 2 at once for the combiner; round 6 showed it took day 1's wood from the towers: removed.)
            // Reinforce: one tower a second to stone, while the pile keeps 10 blocks for walls and rebuilding.
            if (P.Reinforce && st.PileByItem[st.ItemIndex("block")] > 15)
                foreach (var b in StandingTowers())
                {
                    if (!(sim.World.NextTier(b)?.Material > 0)) continue;   // the step that reinforces only (stone, iron), as before the ladders were one
                    if (sim.Check(new UpgradeBuilding(b.Id)).Ok) { sim.Apply(new UpgradeBuilding(b.Id)); Log.Add($"t={st.Clock.Tick / 20,4}s reinforced the {st.BuildingKindName(b.Kind)} at {b.Pos}"); break; }
                }
        }

        bool heroFocusSet;
        int unloaderItemSet = -1, unloaderCount;

        /// <summary>The unloaders pour the pile's best ammo for arrow towers: stone arrows once 30 are stocked, else planks (above 40), else wood.</summary>
        void SetUnloaders()
        {
            var st = sim.State;
            int stone = st.ItemIndex("stone_arrow"), plank = st.ItemIndex("plank"), wood = st.ItemIndex("wood");
            int want = stone >= 0 && st.PileByItem[stone] >= 30 ? stone : plank >= 0 && st.PileByItem[plank] > 40 ? plank : wood;
            int n = 0;
            for (int s = 0; s < st.Buildings.High; s++) if (st.Buildings.IsAlive(s) && st.BuildingKindName(st.Buildings.Items[s].Kind) == "unloader") n++;
            if (want == unloaderItemSet && n == unloaderCount) return;
            for (int s = 0; s < st.Buildings.High; s++)
                if (st.Buildings.IsAlive(s) && st.BuildingKindName(st.Buildings.Items[s].Kind) == "unloader") sim.Apply(new SetUnloaderItem(st.Buildings.Items[s].Id, want));
            unloaderItemSet = want; unloaderCount = n;
        }

        int TierOf(string id) { foreach (var t in sim.Content.Techs) if (t.Id == id) return t.Tier; return int.MaxValue; }

        int unitsWanted => P == null ? 0 : P.Units == Personality.UnitDial.Cap ? 99 : P.Units == Personality.UnitDial.Some ? 4 : 0;

        /// <summary>
        /// By day, units: the hero brings the barracks what a recipe needs from the pile (wood and iron for archers, iron and stone for knights),
        /// while there are fewer units than the dial wants. True while he is busy with it.
        /// </summary>
        bool UnitChore()
        {
            if (!Shaped || unitsWanted == 0 || barracksStep.group == null) return false;
            var st = sim.State;
            int bid = StepId(barracksStep);
            if (bid == 0 || !st.Buildings.TryResolve(bid, out int bs) || st.Buildings.Items[bs].Wrecked) return false;
            if (st.Units.Count >= unitsWanted) return false;
            int source = storehouseId != 0 ? storehouseId : st.Hearthfire.Id;
            var h = st.Hero;
            var b = st.Buildings.Items[bs];
            string want = null;
            foreach (var item in new[] { "iron", "wood", "stone" })
            {
                int ix = st.ItemIndex(item);
                if (ix < 0 || st.PileByItem[ix] < 5) continue;
                if (b.Stock != null && b.Stock[ix] >= 5) continue;
                if (!sim.World.Accepts(b, ix)) continue;
                want = item; break;
            }
            if (h.StackCount > 0)
            {
                if (want != null && st.ItemName(h.StackItem) == want) return sim.Apply(new HeroUnload(bid)).Ok;
                return false;
            }
            if (want == null) return false;
            return sim.Apply(new HeroLoad(source, want)).Ok;
        }

        /// <summary>The fighter takes the sword in a crowd (4 or more enemies within 3 m) and goes back to the bow when it thins (Tab).</summary>
        void SwordOrBow()
        {
            if (!Shaped || P.Hero != Personality.HeroDial.Fighter) return;
            var st = sim.State;
            var h = st.Hero;
            if (h.State == HeroState.Dead) return;
            int near = 0;
            for (int s = 0; s < st.Enemies.High; s++)
                if (st.Enemies.IsAlive(s) && Vec2.DistSq(new Vec2(st.Enemies.X[s], st.Enemies.Y[s]), h.Pos) < 9f) near++;
            bool crowd = near >= 4;
            if (crowd != (h.Weapon == Weapon.Sword)) sim.Apply(new HeroToggleWeapon());
        }
    }
}
