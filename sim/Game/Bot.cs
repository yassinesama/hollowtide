using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// A simple computer player for the first map, used by tools/headless and by the app for playtesting (call Step() once per tick, before Tick()).
    /// A simple player for the first map. It only reads State and sends commands, like the screen would, so two runs with the same seed match.
    /// It builds in groups, in order; a group whose first piece is above the build's ring (unknown_kind) is skipped for good:
    ///   1. wood: a drill on the north woods into a storehouse, so the pile grows
    ///   2. arrows: a drill on the north east woods, a belt fork, wood straight into two arrow towers (one per lane; a log is ten arrows)
    ///   3. palisades on three sides of both wood drills
    ///   4. iron: a drill on the near iron seam and a forge feeding the fire, so the pile has iron to build with
    ///   5. frost: a drill on the lapis by the lake feeding a frost tower on the east lane
    ///   6. flame: a drill on the coal seam feeding a flame tower on the west lane
    /// Anything the Hollow destroy is rebuilt when the pile allows. By day the hero loots the ruins, gathers what the next build lacks
    /// and pours spare wood from the pile into the Hearthfire; at night he stands by the busier tower so his aura speeds it up.
    /// </summary>
    public sealed partial class Bot
    {
        internal sealed class PlanStep
        {
            public Command Command; public int Id; public bool Done; public int BlockedSeconds; public bool Abandoned; public int LostDay; public int LostToday; public int WaitNoteDay; public string WaitNoteWhy;
            /// <summary>Round 10: how often this building moved to a free spot because something stood on its planned one.</summary>
            public int Moves;
            /// <summary>A belt routed when it is built, between two planned buildings (group name, step index); Command is set then.</summary>
            public (string group, int index) RouteFrom, RouteTo;
            public bool Routed => RouteFrom.group != null;
        }
        internal sealed class Group
        {
            public string Name;
            public readonly List<PlanStep> Steps = new List<PlanStep>();
            public bool Skipped;
            /// <summary>Built (and rebuilt) only when the pile holds at least this much wood: walls are a luxury, ammo is not.</summary>
            public int MinWood;
        }

        readonly Sim sim;
        readonly List<Group> groups = new List<Group>();
        /// <summary>15 Nov (one wood): the sawmill can still be built here; false once it is retired (rules 14) or gone, and every plan belts its camps straight on.</summary>
        bool Sawmills { get { int k = sim.Content.Tables.FindBuilding("sawmill"); return k >= 0 && !(sim.Content.Tables.Buildings[k].Retired && sim.World.Rules >= World.RulesOneWood); } }
        int storehouseId, westTowerId, eastTowerId;
        int heroCooldown;
        string lacking;
        /// <summary>What the bot did, one line per decision, oldest first. The caller may clear it.</summary>
        public readonly List<string> Log = new List<string>();

        /// <summary>
        /// On the day before a boss night, add the tower kind the boss lane lacks next to it (frost on the west lane, flame on the east)
        /// and have the hero keep its hopper full by hand from the pile through dusk and the night.
        /// </summary>
        public bool BossLane;
        /// <summary>When false, the hero never carries ammo to a tower by hand (the boss lane tower then only gets its first hopper).</summary>
        public bool FeedByHand = true;
        int laneTowerId;
        string lackingNoted;
        bool laneBeltTried;
        /// <summary>Wood the bot always keeps in the pile for rebuilding before it grows the fire.</summary>
        public int WoodReserve = 60;
        /// <summary>Towers the hero feeds by hand from the pile, with their ammo (the east flame tower, the boss lane tower).</summary>
        readonly SortedDictionary<int, string> handFed = new SortedDictionary<int, string>();
        string lastFeedProblem;
        string laneAmmo;

        /// <summary>
        /// False on a prebuilt map (the equilibrium map): the bot places nothing and the hero only mends walls and stands by a lane.
        /// </summary>
        public readonly bool BuildPlan = true;

        /// <summary>Playing the generic plan: at night the hero fights at the core, with any units called to him.</summary>
        bool genericPlan;
        bool onNodes;   // FTT-397: camps and mines stand on their node (rules 146)
        int calledOnDay;

        /// <param name="keepBuildCircle">12 Nov, the newcomer bot: leave the build circle as a player has it (no DebugBuildRadius), so a screen driven bot that asks this one for a step plays under the player's rules.</param>
        /// <param name="personality">13 Nov, the bot family: the dials it plays by (generic plan); null for the bots of before.</param>
        /// <param name="jitterSeed">The seed of the small variation in timing and spots a personality adds (the game's seed, so a game replays).</param>
        public Bot(Sim sim, bool bossLane = false, bool feedByHand = true, bool buildPlan = true, bool generic = false, bool newcomer = false, bool keepBuildCircle = false, Personality personality = null, ulong jitterSeed = 0)
        {
            this.sim = sim;
            P = personality;
            if (P != null)
            {
                generic = true;
                newcomer = P.NewcomerPlan;
                if (!P.Reference && P.Hero == Personality.HeroDial.Gatherer) feedByHand = false;
                SetUpJitter(jitterSeed);
            }
            Newcomer = newcomer;
            BossLane = bossLane;
            FeedByHand = feedByHand;
            BuildPlan = buildPlan;
            if (!keepBuildCircle) sim.Apply(new DebugBuildRadius(0)); // a bot has no hand on the map: it places from anywhere, but what it places takes its time. A command, so a save of it replays.
            if (!buildPlan) return;
            // The first map has its own tuned layout; any other map (a generated one) gets one found from the map itself.
            onNodes = GatherersOnNodes();   // FTT-397: from rules 146 the hand layout puts each camp and mine on its node (OnNodeAt)
            if (generic || sim.Map.Key != "maps/first") { genericPlan = true; BuildGenericPlan(); return; } // generic: the difficulty bench plays every map alike
            // A tile is a metre (DESIGN.md, 7 Nov night). Belt points and one tile pieces stand on tile centres (halves), 2 by 2 and 4 by 4
            // buildings on tile corners (whole numbers), 3 by 3 ones on tile centres; walls run along tile edges. A camp or mine gives on
            // any side a belt leads away from.
            var woodCamp = OnNodeAt("woods", V(-7, 9), 0, out var shift);
            G("wood",                                                                      // a storehouse costs 80 now: the first wood goes straight into the core
                woodCamp,                                                                  // tiles -8..-7 by 8..9, the north west trees above it
                new PlaceBelt(Shifted(shift, V(-7.5f, 7.5f), V(-7.5f, 3.5f), V(-2.5f, 3.5f), V(-2.5f, 2.5f))));   // into the core's north side, its door 0 (18 Nov: doors only)
            // Planks before the arrows (19 Nov night: content's material ladder prices the junction in a plank), and so the core can grow and the forge and the block towers come.
            var plankCamp = OnNodeAt("woods", V(1, 15), 0, out shift);
            if (Sawmills)
                G("planks",                                                                // a camp on the light wood north of the core, its sawmill touching it
                    plankCamp,                                                             // tiles 0..1 by 14..15
                    new PlaceBuilding("sawmill", V(0.5f, 12.5f) + shift, 0),               // under the camp, moved with it
                    new PlaceBelt(Shifted(shift, V(0.5f, 10.5f), V(0.5f, 3.5f), V(1.5f, 3.5f), V(1.5f, 2.5f))));     // into the core's north side, over the arrow belt
            else
                G("planks",                                                                // one wood (15 Nov): the same camp straight into the core
                    plankCamp,
                    new PlaceBelt(Shifted(shift, V(0.5f, 13.5f), V(0.5f, 3.5f), V(1.5f, 3.5f), V(1.5f, 2.5f))));
            var arrowCamp = OnNodeAt("woods", V(9, 11), 0, out shift);
            G("arrows",
                arrowCamp,                                                                 // tiles 8..9 by 10..11
                new PlaceBelt(Shifted(shift, V(8.5f, 9.5f), V(8.5f, 6.5f))),
                new PlaceBuilding(CommandLog.Junction, V(8.5f, 5.5f), 0),                  // the arrow tower eats wood: one camp, a junction, two towers
                new PlaceBuilding("arrow_tower", V(-3, -1), 0),                            // beside the core's west side; before its belt: an end with no taker ahead turns into it
                new PlaceBelt(L(V(7.5f, 5.5f), V(-3.5f, 5.5f), V(-3.5f, 0.5f))),
                new PlaceBuilding("arrow_tower", V(11, 1), 0),                             // tiles 10..11 by 0..1
                new PlaceBelt(L(V(9.5f, 5.5f), V(10.5f, 5.5f), V(10.5f, 2.5f))));
            G("stone",                                                                     // a mine on the rocks by the west lane, into the core's west side
                OnNodeAt("quarry", V(-13, 3), 270, out shift),
                new PlaceBelt(Shifted(shift, V(-12.5f, 2.5f), V(-3.5f, 2.5f), V(-3.5f, 1.5f), V(-2.5f, 1.5f))));   // the west side's door 4
            G("blocks",                                                                    // a mine on the east rocks, its mason touching it
                OnNodeAt("quarry", V(13, -3), 0, out shift),                               // tiles 12..13 by -4..-3
                new PlaceBuilding("mason", V(10.5f, -3.5f) + shift, 90),                   // 3 by 3 on tiles 9..11 by -5..-3, turned: in east from the mine, out west; moved with it
                new PlaceBelt(Shifted(shift, V(8.5f, -3.5f), V(2.5f, -3.5f), V(2.5f, -1.5f))));        // into the core's east side
            var walls = new List<Command>();
            foreach (var d in new[] { woodCamp.Pos, arrowCamp.Pos })
            {
                // North, west and east sides of the 2 by 2 camp, a tile out; the south stays open for the belt.
                walls.Add(new PlaceWall(d + V(-3, 3), d + V(3, 3), "palisade"));
                walls.Add(new PlaceWall(d + V(-3, -1), d + V(-3, 3), "palisade"));
                walls.Add(new PlaceWall(d + V(3, -1), d + V(3, 3), "palisade"));
            }
            G("palisades", walls.ToArray());
            groups[groups.Count - 1].MinWood = 100;
            G("coal",                                                                      // the forge burns coal: the coal comes before the iron
                OnNodeAt("coal", V(-15, 13), 0, out _),
                new PlaceBelt(L(V(-15.5f, 11.5f), V(-15.5f, 6.5f))),
                new PlaceBuilding(CommandLog.Junction, V(-15.5f, 5.5f), 0),
                new PlaceBelt(L(V(-16.5f, 5.5f), V(-16.5f, -14.5f), V(-4.5f, -14.5f))),  // down the west side, under the south west trees, to the junction under the forge
                new PlaceBelt(L(V(-14.5f, 5.5f), V(-8.5f, 5.5f))),                       // coal onto the wood belt's tile needs a junction: see below
                new PlaceBuilding(CommandLog.Junction, V(-7.5f, 5.5f), 0));
            // The forge takes at its back only (DESIGN.md, 8 Nov): turned 180, its back is south, where a junction joins the coal from the
            // west and the iron from the south.
            G("iron",
                new PlaceBuilding("forge", V(-3.5f, -12.5f), 180),                         // 3 by 3 on tiles -5..-3 by -14..-12, in south, out north
                new PlaceBuilding(CommandLog.Junction, V(-3.5f, -14.5f), 0),
                OnNodeAt("iron", V(-3, -17), 180, out _),
                new PlaceBelt(L(V(-3.5f, -15.5f), V(-3.5f, -14.5f))));
            // The iron goes up into the core's south side, west of the trees south of it.
            groups[groups.Count - 1].Steps.Add(new PlanStep { Command = new PlaceBelt(L(V(-3.5f, -10.5f), V(0.5f, -10.5f), V(0.5f, -2.5f))) });
            G("frost",
                new PlaceBuilding("frost_tower", V(19, 1), 0),
                OnNodeAt("lapis", V(19, 7), 0, out _),
                new PlaceBelt(L(V(18.5f, 5.5f), V(18.5f, 2.5f))));
            G("flame",                                                                     // both lanes, fed by hand from the pile
                new PlaceBuilding("flame_tower", V(-11, -3), 0),                           // tiles -12..-11 by -4..-3
                new PlaceBuilding("flame_tower", V(15, 3), 0));                            // east lane, fed by hand from the pile
        }

        /// <summary>The extractor row that works this node kind (a lumber camp on woods, a mine on rock and ores), or the old "drill".</summary>
        string ExtractorFor(string nodeKind)
        {
            var t = sim.Content.Tables;
            int nk = t.NodeKinds.Find(nodeKind);
            foreach (var b in t.Buildings) if (b.Role == BuildingRole.Extractor && b.NodeKinds != null && b.Works(nk)) return b.Name;
            return "drill";
        }

        /// <summary>
        /// FTT-397: the gatherer of a node kind at its typed spot; from rules 146 (onNode) moved the least so the nearest free node of that
        /// kind lies under its footprint. shift says how far it moved, for the pieces that touch it (a sawmill, a mason, its belt's start).
        /// </summary>
        PlaceBuilding OnNodeAt(string nodeKind, Vec2 at, int rotation, out Vec2 shift)
        {
            string kind = ExtractorFor(nodeKind);
            shift = V(0, 0);
            if (!onNodes) return new PlaceBuilding(kind, at, rotation);
            var st = sim.State;
            int best = -1; float bestD = float.MaxValue;
            for (int s = 0; s < st.Nodes.High; s++)
            {
                if (!st.Nodes.IsAlive(s) || usedNodes.Contains(s) || st.NodeKindName(st.Nodes.Items[s].Kind) != nodeKind) continue;
                float d = Vec2.DistSq(st.Nodes.Items[s].Pos, at);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best < 0) return new PlaceBuilding(kind, at, rotation);
            usedNodes.Add(best);
            var n = st.Nodes.Items[best].Pos;
            var h = sim.World.FootHalf(sim.Content.Tables.FindBuilding(kind), rotation);
            var p = V(Math.Clamp(at.x, n.x - h.x, n.x + h.x), Math.Clamp(at.y, n.y - h.y, n.y + h.y));
            shift = p - at;
            return new PlaceBuilding(kind, p, rotation);
        }

        /// <summary>FTT-397: a belt from a gatherer that moved by shift: it starts where its start moved to, then joins the typed path (a corner when the move was both ways).</summary>
        static List<Vec2> Shifted(Vec2 shift, params Vec2[] path)
        {
            var l = L(path);
            if (shift.x == 0 && shift.y == 0) return l;
            var start = path[0] + shift;
            if (start.x != path[0].x && start.y != path[0].y) l.Insert(0, V(start.x, path[0].y));
            l.Insert(0, start);
            return l;
        }

        bool IsExtractor(string kind) { int k = sim.Content.Tables.FindBuilding(kind); return k >= 0 && sim.Content.Tables.Buildings[k].Role == BuildingRole.Extractor; }

        void G(string name, params Command[] cmds)
        {
            var g = new Group { Name = name };
            foreach (var c in cmds) g.Steps.Add(new PlanStep { Command = c });
            groups.Add(g);
        }

        static Vec2 V(float x, float y) => new Vec2(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        bool PlanDone
        {
            get
            {
                foreach (var g in groups)
                {
                    if (g.Skipped) continue;
                    foreach (var s in g.Steps) if (!s.Done && !s.Abandoned) return false;
                }
                return true;
            }
        }

        /// <summary>One decision step. Call once per tick, before sim.Tick().</summary>
        public void Step()
        {
            if (!BuildPlan) { MendStep(); return; }
            var st0 = sim.State;
            if (Shaped && st0.Clock.Tick < startDelaySeconds * SimTime.TicksPerSecond) { HeroStep(); return; }   // seeded: a player does not start on the first tick
            if (st0.Clock.Tick % SimTime.TicksPerSecond == 0)
            {
                PersonalityStep();
                ScaleStep();
                BuildStep();
                if (Shaped && P.Planner) { RepairStep(); ProveStep(); if (st0.Clock.Day == 1 && st0.Clock.Phase == Phase.Dusk && !dusk1Counted) { dusk1Counted = true; foreach (var b in blocks) if (b.Proven == 1) BlocksDeliveringDusk1++; } }
                GrowStep();
                if (BossLane) BossLaneBuild();
                if (st0.Clock.Phase == Phase.Day)
                {
                    // Moving drills and laying long belts is building: by day only, never with the wave at the door.
                    MoveDryExtractors();
                    AddLumberCamp();
                }
                BeltCoalToEastFlame();
                if (lacking != lackingNoted) { lackingNoted = lacking; if (lacking != null) Log.Add($"t={st0.Clock.Tick / 20,4}s waiting for {lacking}"); }
                if (BossLane) BeltToLaneTower();
                if (st0.Clock.Phase == Phase.Day) GuardLaneBelts();
            }
            HeroStep();
        }

        /// <summary>
        /// Tonight's wave holds ghosts (they walk through walls; fire hurts them). A player reads this from an outpost's dusk preview;
        /// the bot reads the same wave the preview would show.
        /// </summary>
        bool GhostsTonight()
        {
            var wave = new List<WaveEntry>();
            sim.WaveFor(sim.State.Clock.Day, wave, out _, out _);
            foreach (var w in wave) if (sim.Content.Tables.Enemies[w.Enemy].Ethereal) return true;
            return false;
        }

        /// <summary>An ammo a hand-fed tower eats and the pile holds less than 30 of, or null.</summary>
        string HandAmmoShort()
        {
            var st = sim.State;
            foreach (var kv in handFed)
                if (st.Buildings.TryResolve(kv.Key, out _) && st.PileByItem[st.ItemIndex(kv.Value)] < 30) return kv.Value;
            return null;
        }

        // ----- a prebuilt map: the hero keeps the walls standing -----

        int mendCooldown;
        int mendWallId;

        /// <summary>
        /// The hero mends the most damaged wall below 70 percent with its own material from the pile (loaded at the Hearthfire, which
        /// counts as a storehouse), and stands by the fire otherwise.
        /// </summary>
        void MendStep()
        {
            var st = sim.State;
            var h = st.Hero;
            if (h.State == HeroState.Dead) return;
            if (mendCooldown > 0) { mendCooldown--; return; }
            mendCooldown = 10;
            if (h.State == HeroState.Loading || h.State == HeroState.Unloading || h.State == HeroState.Walking) return;

            // Carrying: put it on the wall being mended, or back on the pile if that wall is whole again.
            if (h.StackCount > 0)
            {
                if (mendWallId != 0 && sim.Apply(new HeroUnload(mendWallId)).Ok) return;
                sim.Apply(new HeroUnload(st.Hearthfire.Id));
                mendWallId = 0;
                return;
            }
            int worst = 0;
            float worstShare = 0.7f;
            var w = st.Walls;
            for (int s = 0; s < w.High; s++)
            {
                if (!w.IsAlive(s)) continue;
                float share = w.Items[s].Hp / w.Items[s].MaxHp;
                if (share < worstShare) { worstShare = share; worst = w.Items[s].Id; }
            }
            if (worst != 0)
            {
                st.Walls.TryResolve(worst, out int ws);
                var kind = sim.Content.Tables.Walls[w.Items[ws].Kind];
                if (kind.RepairItem >= 0 && st.PileByItem[kind.RepairItem] > 0
                    && sim.Apply(new HeroLoad(st.Hearthfire.Id, st.ItemName(kind.RepairItem))).Ok)
                {
                    mendWallId = worst;
                    return;
                }
            }
            var home = st.Hearthfire.Pos + new Vec2(0, -3);
            if (Vec2.Dist(h.Pos, home) > 2) sim.Apply(new HeroMove(home));
        }

        /// <summary>Tonight's boss rift index, or -1 when tonight has no boss.</summary>
        int BossRiftTonight() => BossRiftOn(sim.State.Clock.Day);

        /// <summary>The boss rift of tonight or, failing that, of tomorrow night: the lane tower goes up a day early so the hero can stock its ammo.</summary>
        int BossRiftSoon() { int r = BossRiftOn(sim.State.Clock.Day); return r >= 0 ? r : BossRiftOn(sim.State.Clock.Day + 1); }

        int BossRiftOn(int night)
        {
            foreach (var n in sim.Waves.Nights) if (n.Night == night && n.Boss >= 0) return n.BossRift;
            return -1;
        }

        void BossLaneBuild()
        {
            var st = sim.State;
            int rift = BossRiftSoon();
            if (rift < 0 || rift >= st.Rifts.Count || storehouseId == 0) return;
            if (laneTowerId != 0 && st.Buildings.TryResolve(laneTowerId, out int ls) && st.BuildingKindName(st.Buildings.Items[ls].Kind) == (st.Rifts[rift].Pos.x < 0 ? "frost_tower" : "flame_tower")) return;
            bool west = st.Rifts[rift].Pos.x < 0;
            string kind = west ? "frost_tower" : "flame_tower";
            var pos = west ? V(-7, -4) : V(14, 2);
            // The east lane may already have its hand-fed flame tower on that spot: use it.
            foreach (var kv in handFed)
                if (st.Buildings.TryResolve(kv.Key, out int hs) && Vec2.DistSq(st.Buildings.Items[hs].Pos, pos) < 0.01f && st.BuildingKindName(st.Buildings.Items[hs].Kind) == kind)
                { laneTowerId = kv.Key; laneAmmo = kv.Value; return; }
            var r = sim.Apply(new PlaceBuilding(kind, pos, 0));
            if (r.Ok)
            {
                laneTowerId = r.Id;
                laneAmmo = west ? "lapis" : "coal";
                handFed[r.Id] = laneAmmo;    // fed every night, not only on the boss night
                laneBeltTried = false;
                sim.Apply(new SetTargetRule(r.Id, TargetRule.Strongest)); // save the shots for the big one
                Log.Add($"t={st.Clock.Tick / 20,4}s boss lane: built {kind} at {pos}, the hero will feed it {laneAmmo}");
            }
            else if (r.Reason.StartsWith("not_enough_") && lacking == null) lacking = r.Reason.Substring("not_enough_".Length);
        }

        /// <summary>The hero keeps the boss lane tower fed. True when he is busy with it.</summary>
        /// <summary>
        /// The hero keeps the hand-fed towers going from the pile: the boss lane tower on a boss night, and the east flame tower.
        /// He serves the emptiest one first. True when he is busy with it.
        /// </summary>
        bool FeedLaneTower()
        {
            var st = sim.State;
            var h = st.Hero;
            // The generic plan feeds from the core while no storehouse stands (night one: the core's pile is all there is).
            int source = storehouseId != 0 ? storehouseId : genericPlan ? st.Hearthfire.Id : 0;
            if (!FeedByHand || source == 0) return false;
            int bestId = 0, bestHopper = int.MaxValue;
            string bestAmmo = null;
            void Consider(int id, string ammoName)
            {
                if (id == 0 || ammoName == null || !st.Buildings.TryResolve(id, out int bs) || st.Buildings.Items[bs].Wrecked) return;
                int hopper = st.Buildings.Items[bs].StockTotal;
                int ammoItem = st.ItemIndex(ammoName);
                bool carrying = h.StackCount > 0 && h.StackItem == ammoItem;
                int refillBelow = ammoName == "coal" && GhostsTonight() ? 10 : 6; // ghosts: every flame tower full
                if (hopper >= 10 || (!carrying && (hopper >= refillBelow || st.PileByItem[ammoItem] <= 0))) return;
                if (Shaped && st.Clock.Phase == Phase.Night)                                          // 13 Nov: at night only a tower that has run dry is worth leaving the fight for
                {
                    var shots = st.Buildings.Items[bs].Shots;
                    int left = hopper; if (shots != null) foreach (int n in shots) left += n;
                    if (left > 0) return;
                }
                if (genericPlan && !sim.World.Accepts(st.Buildings.Items[bs], ammoItem)) return; // full of arrows already: an empty hopper is not hunger
                int rank = ammoName == "coal" && hopper == 0 ? -1 : hopper; // an empty flame tower comes before anything else
                if (rank < bestHopper) { bestHopper = rank; bestId = id; bestAmmo = ammoName; }
            }
            // (the boss lane tower is among the hand-fed towers once built)
            foreach (var kv in handFed) Consider(kv.Key, kv.Value);
            if (bestId == 0) return false;

            int ammo = st.ItemIndex(bestAmmo);
            if (h.StackCount > 0 && h.StackItem == ammo)
            {
                var r = sim.Apply(new HeroUnload(bestId));
                if (!r.Ok && lastFeedProblem != r.Reason) { lastFeedProblem = r.Reason; Log.Add($"t={st.Clock.Tick / 20,4}s cannot unload {bestAmmo}: {r.Reason}"); }
                else if (r.Ok && h.State != HeroState.Walking) Log.Add($"t={st.Clock.Tick / 20,4}s the hero feeds a tower {bestAmmo} by hand (hopper {bestHopper}, carrying {h.StackCount})");
                return r.Ok;
            }
            if (h.StackCount > 0) { sim.Apply(new HeroUnload(source)); return true; }
            var l = sim.Apply(new HeroLoad(source, bestAmmo));
            if (!l.Ok && lastFeedProblem != l.Reason) { lastFeedProblem = l.Reason; Log.Add($"t={st.Clock.Tick / 20,4}s cannot load {bestAmmo}: {l.Reason}"); }
            return l.Ok;
        }

        /// <summary>A planned step waits for a higher core level.</summary>
        bool wantsLevel;

        /// <summary>
        /// The core grows when the plan waits for it, or when the plan is done and wood is spare, and never with anything in ruins. What
        /// the bill lacks is what the hero gathers next.
        /// </summary>
        void GrowStep()
        {
            var st = sim.State;
            if (st.Wrecks.Count > 0 || st.Clock.Phase != Phase.Day || (!wantsLevel && !PlanDone)) return;
            var grow = sim.Check(new GrowHearthfire());
            if (!grow.Ok)
            {
                if (lacking == null && grow.Missing != null) foreach (var kv in grow.Missing) { lacking = kv.Key; break; }
                return;
            }
            int wood = st.ItemIndex("wood"), billWood = st.Hearthfire.WoodToNext;
            foreach (var line in st.Hearthfire.Bill) if (line.Item == wood) billWood = line.Count;
            if (st.PileByItem[wood] < billWood + (wantsLevel ? 10 : WoodReserve)) { if (lacking == null) lacking = "wood"; return; }
            sim.Apply(new GrowHearthfire());
            Log.Add($"t={st.Clock.Tick / 20,4}s grew the Hearthfire to level {st.Hearthfire.Level}");
        }

        void BuildStep()
        {
            var st = sim.State;
            lacking = null;
            wantsLevel = false;
            RebuildLost();
            if (lacking != null) return; // rebuilding comes before anything new
            // 2. Then the plan, in order.
            foreach (var g in groups)
            {
                if (g.Skipped) continue;
                for (int i = 0; i < g.Steps.Count; i++)
                {
                    var step = g.Steps[i];
                    var go = PrepareStep(g, step);
                    if (go == Go.On) go = ApplyStep(g, step);
                    if (go == Go.Stop) return;
                    if (go == Go.Wait) break;
                }
            }
        }

        /// <summary>What a step of the plan says after its turn: go on with it, next step, this group waits, or the whole build step stops.</summary>
        enum Go { On, Next, Wait, Stop }

        // 1. Everything lost comes back first, on the same spot: ruins are rebuilt, missing belt segments re-laid.
        void RebuildLost()
        {
            var st = sim.State;
            foreach (var g in groups)
            {
                if (g.Skipped) continue;
                foreach (var step in g.Steps)
                {
                    if (!step.Done || step.Abandoned || Alive(step)) continue;
                    if (!SafeToRebuild(step, g)) { WaitNote(step, "an enemy is near or it is night without 100 wood"); continue; }
                    // Something keeps breaking it: after three losses in one day it waits for tomorrow instead of eating the wood.
                    if (step.LostDay != st.Clock.Day) { step.LostDay = st.Clock.Day; step.LostToday = 0; }
                    bool beltAfterDay = genericPlan && step.Command is PlaceBelt && st.Clock.Phase != Phase.Day; // 11 Nov: a free belt is re-laid at dusk and between waves, however often it fell
                    if (step.LostToday >= 3 && !beltAfterDay) continue;
                    int woodItem = st.ItemIndex("wood"), woodBefore = st.PileByItem[woodItem];
                    if (Shaped && step.Command is PlaceWall lostWall) step.Command = lostWall with { Kind = WallKindFor(lostWall) };
                    var r = Restore(step);
                    if (r.Ok) WoodSpentRebuilding += Math.Max(0, woodBefore - st.PileByItem[woodItem]);
                    if (r.Ok)
                    {
                        // Count rebuilds, not attempts: a ruin waiting for materials must not use up its tries.
                        step.LostToday++;
                        Log.Add($"t={st.Clock.Tick / 20,4}s rebuilt the {Describe(step.Command)}");
                        if (step.LostToday == 3) Log.Add($"t={st.Clock.Tick / 20,4}s the {Describe(step.Command)} was rebuilt three times today: if it falls again, not before tomorrow");
                        continue;
                    }
                    WaitNote(step, r.Reason);
                    // Short of something: note it for the hero, but go on with the other lost pieces (a cheap belt must not wait behind a tower).
                    if (r.Reason.StartsWith("not_enough_") && lacking == null) lacking = r.Reason.Substring("not_enough_".Length);
                }
            }
        }

        /// <summary>2. A step of the plan made ready to place: its belt routed, its wall and spot chosen, the planner's refusals.</summary>
        Go PrepareStep(Group g, PlanStep step)
        {
            var st = sim.State;
            if (step.Done || step.Abandoned) return Go.Next;
            if (g.MinWood > 0 && st.PileByItem[st.ItemIndex("wood")] < g.MinWood) return Go.Wait; // a luxury group waits for spare wood
            if (step.Routed && step.Command == null)
            {
                var belt = RoutedBelt(step, out string why);
                if (belt == null)
                {
                    // An end not built yet: wait. No route: counts as blocked, like any other step.
                    if (why == "waiting_for_ends") return Go.Wait;
                    if (why == "end_dropped") { step.Abandoned = true; return Go.Next; } // its camp or tower was dropped: nothing to join
                    step.BlockedSeconds++;
                    if (step.BlockedSeconds >= 60) { step.Abandoned = true; Log.Add($"t={st.Clock.Tick / 20,4}s dropping a routed belt from the {g.Name} group: {why}"); }
                    return Go.Wait;
                }
                var check = sim.Check(belt);
                if (!check.Ok && check.Reason.StartsWith("not_enough_")) { lacking = check.Reason.Substring("not_enough_".Length); return Go.Stop; }
                step.Command = belt;
            }
            // Remember the belt as laid (its end lands on the socket), so the check that it still stands compares the real pieces.
            if (step.Command is PlaceBelt toLay) step.Command = sim.SnappedBelt(toLay);
            if (Shaped && step.Command is PlaceWall newWall) step.Command = newWall with { Kind = WallKindFor(newWall) };   // always the strongest wall it can pay for
            // Round 5: an unloader only works touching the fire, and its planned spot may be taken by then: look again round the fire.
            if (Shaped && step.Command is PlaceBuilding up && up.Kind == "unloader" && !sim.Check(up).Ok && UnloaderSpot(up.Pos) is Vec2 free) step.Command = up with { Pos = free };
            if (Shaped && P.Planner && step.Command is PlaceBuilding capped && OverEconomyCap(capped.Kind))
            {
                step.Abandoned = true;
                Log.Add($"t={st.Clock.Tick / 20,4}s planner: no more {capped.Kind}s (the economy's cap): its wood goes to defence");
                return Go.Next;
            }
            if (Shaped && P.Planner && (step.Command is PlaceBuilding || step.Command is PlaceBelt || step.Command is PlaceWall) && sim.Check(step.Command).Ok && RelinkCase(step.Command) is string relink)
            {
                // Yassine: a placement that re-links what already stands is undone and put elsewhere.
                Relinks.Add(relink);
                Log.Add($"t={st.Clock.Tick / 20,4}s planner: refused, {relink}");
                if (step.Command is PlaceBuilding rb && step.Moves < 5 && Moved(rb) is PlaceBuilding elsewhere) { step.Command = elsewhere; step.Moves++; return Go.Wait; }
                step.BlockedSeconds++;
                if (step.BlockedSeconds >= 60) { step.Abandoned = true; Log.Add($"t={st.Clock.Tick / 20,4}s dropping the {Describe(step.Command)}: every try re-linked something"); }
                else if (step.Routed) step.Command = null;
                return Go.Wait;
            }
            return Go.On;
        }

        /// <summary>The step placed, and what to do when the rules refuse it.</summary>
        Go ApplyStep(Group g, PlanStep step)
        {
            var st = sim.State;
            var r = sim.Apply(step.Command);
            if (r.Ok)
            {
                step.Done = true;
                step.Id = r.Id;
                Log.Add($"t={st.Clock.Tick / 20,4}s built {Describe(step.Command)}");
                if (step.Command is PlaceBuilding pb)
                {
                    if (pb.Kind == "storehouse") storehouseId = r.Id;
                    if (pb.Kind == "arrow_tower") { if (pb.Pos.x < 0) westTowerId = r.Id; else eastTowerId = r.Id; }
                    if (pb.Kind == "flame_tower") handFed[r.Id] = "coal"; // every flame tower has the hero as backup when its belt dies
                    if (pb.Kind == "arrow_tower" && genericPlan) handFed[r.Id] = "wood"; // so does every generic arrow tower (night one)
                    if (Shaped && st.IsTower(st.Buildings.Items[st.Buildings.TryResolve(r.Id, out int ts0) ? ts0 : 0]))
                        sim.Apply(new SetFocus(new List<int> { r.Id }, "ranged"));                          // 13 Nov, Yassine: archers first, they break towers
                }
                return Go.Next;
            }
            if (r.Reason == Reasons.UnknownKind)
            {
                g.Skipped = true;
                Log.Add($"t={st.Clock.Tick / 20,4}s skipping the {g.Name} group: {Describe(step.Command)} is above this ring");
                return Go.Wait;
            }
            if (r.Reason.StartsWith("not_enough_"))
            {
                lacking = r.Reason.Substring("not_enough_".Length);
                return Go.Stop; // short of materials: wait, and gather what is missing
            }
            // Above the core's level, or a mine on an item not open yet: the plan waits for the level.
            if (r.Reason.StartsWith(Reasons.Locked) || (r.Reason == "no_node" && st.Hearthfire.Bill.Count > 0))
            {
                wantsLevel = true;
                return Go.Wait;
            }
            // 11 Nov: a belt laid since the plan was made crosses the spot: the generic plan moves the building to the nearest free spot
            // (an extractor to the nearest free node of its kind) instead of dropping it, since nothing is routed to it yet.
            // Round 10 (the stone arrow chain lost its mine and combiner: moved once, blocked again, dropped): a personality's building also moves
            // when its spot is blocked, up to 5 times, before the step is dropped.
            bool movable = r.Reason.StartsWith("belt_crosses") || (Shaped && (r.Reason == "blocked" || r.Reason.StartsWith("overlaps")) && step.Moves < 5);
            if (genericPlan && step.Command is PlaceBuilding moved && movable && Moved(moved) is PlaceBuilding again)
            {
                step.Command = again;
                step.Moves++;
                step.BlockedSeconds = 0;
                Log.Add($"t={st.Clock.Tick / 20,4}s the {Describe(moved)} is {r.Reason}: moved to {again.Pos}");
                return Go.Wait;
            }
            // Blocked here: only this group waits. After a minute of trying, this one step is dropped and the group goes on.
            step.BlockedSeconds++;
            if (step.BlockedSeconds >= 60)
            {
                step.Abandoned = true;
                Log.Add($"t={st.Clock.Tick / 20,4}s dropping the {Describe(step.Command)} from the {g.Name} group: it stays {r.Reason}");
            }
            else if (step.Routed) step.Command = null; // route it again next time: the ground may have changed
            return Go.Wait;
        }

        /// <summary>
        /// A human does not rebuild under the enemy's nose: nothing comes back while an enemy is within 10 m of it,
        /// and nothing at night unless the pile holds more than 100 wood. Luxury groups also wait for their wood.
        /// </summary>
        bool SafeToRebuild(PlanStep step, Group g)
        {
            var st = sim.State;
            int wood = st.PileByItem[st.ItemIndex("wood")];
            if (st.Clock.Phase == Phase.Night && wood <= 100 && !(genericPlan && step.Command is PlaceBelt)) return false; // a belt costs nothing: re-laid at night when no enemy is near
            if (g.MinWood > 0 && wood < g.MinWood) return false;
            switch (step.Command)
            {
                case PlaceBuilding b: return !EnemyNear(b.Pos, b.Pos, 10);
                case PlaceSplitter sp: return !EnemyNear(sp.Pos, sp.Pos, 10);
                case PlaceWall w: return !EnemyNear(w.From, w.To, 10);
                case PlaceBelt belt:
                    for (int i = 0; i + 1 < belt.Points.Count; i++) if (EnemyNear(belt.Points[i], belt.Points[i + 1], 10)) return false;
                    return true;
                default: return true;
            }
        }

        bool EnemyNear(Vec2 a, Vec2 b, float r)
        {
            var e = sim.State.Enemies;
            var t = sim.Content.Tables;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || t.Enemies[e.Kind[s]].Stationary) continue;
                if (World.DistPointSegment(new Vec2(e.X[s], e.Y[s]), a, b) <= r) return true;
            }
            return false;
        }

        /// <summary>Says once per lost step per day why it is not back yet, so a stuck ruin shows in the log.</summary>
        void WaitNote(PlanStep step, string why)
        {
            int day = sim.State.Clock.Day;
            if (step.WaitNoteDay == day && step.WaitNoteWhy == why) return;
            step.WaitNoteDay = day; step.WaitNoteWhy = why;
            Log.Add($"t={sim.State.Clock.Tick / 20,4}s the {Describe(step.Command)} waits: {why}");
        }

        /// <summary>Puts a lost step back: Rebuild for a ruin, the plain command again for a wall or splitter, only the missing segments of a belt.</summary>
        Result Restore(PlanStep step)
        {
            var st = sim.State;
            if (step.Command is PlaceBuilding)
            {
                if (st.Buildings.TryResolve(step.Id, out int bs) && st.Buildings.Items[bs].Wrecked) return sim.Apply(new Rebuild(step.Id));
                var r = sim.Apply(step.Command);
                if (r.Ok) step.Id = r.Id;
                return r;
            }
            if (step.Command is PlaceBelt belt)
            {
                // Each run of lost tiles again, from the tile before it or on to the tile after, so it keeps its way.
                var cells = new List<int>();
                var w = sim.World;
                if (!w.BeltCells(belt.Points, cells)) return Result.Fail(Reasons.BadShape);
                Result last = Result.Success;
                for (int i = 0; i < cells.Count; i++)
                {
                    if (TileStands(cells[i])) continue;
                    int j = i;
                    while (j + 1 < cells.Count && !TileStands(cells[j + 1])) j++;
                    int first = j + 1 < cells.Count || i == 0 ? i : i - 1, end = Math.Min(j + 1, cells.Count - 1);
                    var pts = new List<Vec2>();
                    for (int k = first; k <= end; k++) pts.Add(w.Grid.CellCentre(cells[k]));
                    if (pts.Count < 2) return Result.Fail(Reasons.BadShape);
                    last = sim.Apply(new PlaceBelt(pts));
                    if (!last.Ok) return last;
                    i = j;
                }
                return last;
            }
            var again = sim.Apply(step.Command);
            if (again.Ok) step.Id = again.Id;
            return again;
        }

        /// <summary>A belt, or the fork or merge that took its place, stands on this tile.</summary>
        bool TileStands(int cell) => !sim.World.TileEmpty(cell);

        bool Alive(PlanStep s)
        {
            var st = sim.State;
            switch (Ids.Kind(s.Id))
            {
                case Ids.KindBuilding: return st.Buildings.TryResolve(s.Id, out int b) && !st.Buildings.Items[b].Wrecked;
                case Ids.KindBelt:
                    var cells = new List<int>();
                    if (!sim.World.BeltCells(((PlaceBelt)s.Command).Points, cells)) return true;
                    foreach (int c in cells) if (!TileStands(c)) return false;
                    return true;
                case Ids.KindSplitter: return st.Splitters.TryResolve(s.Id, out _);
                case Ids.KindWall: return st.Walls.TryResolve(s.Id, out _);
                default: return true;
            }
        }

        void HeroStep()
        {
            var st = sim.State;
            var h = st.Hero;
            if (h.State == HeroState.Dead) return;
            if (heroCooldown > 0) { heroCooldown--; return; }
            heroCooldown = 10; // think twice a second

            // Let busy hands finish, except at night with enemies within 15 m (round 5: the hero stood "Unloading" one item for 30 s while a
            // hundred runners came): then the fight comes first, and his move calls the unloading off.
            bool fightNow = Shaped && st.Clock.Phase != Phase.Day && EnemyNear(h.Pos, h.Pos, 15f);
            if ((h.State == HeroState.Loading || h.State == HeroState.Unloading) && !fightNow) return;
            bool fighter = Newcomer || (Shaped && P.Hero == Personality.HeroDial.Fighter);
            if (st.Clock.Phase != Phase.Day) SwordOrBow();
            if (FeedByHand && st.Clock.Phase != Phase.Day && !(fighter && st.Clock.Phase == Phase.Night) && (h.State == HeroState.Idle || h.State == HeroState.Shooting || h.State == HeroState.Walking || h.State == HeroState.Gathering) && FeedLaneTower()) return;
            if (FeedByHand && st.Clock.Phase == Phase.Day && lacking == null && HandAmmoShort() is string shortAmmo)
                lacking = shortAmmo; // stock up before dusk on what the hand-fed towers eat

            // Dusk and night: feed the hand-fed towers (above), then stand by the busier lane's tower. No gathering, no scouting, no growing.
            if (st.Clock.Phase != Phase.Day) { HeroNight(h, fighter); return; }

            HeroDay(h);
        }

        // Dusk and night: stand by the busier lane's tower, or fight. No gathering, no scouting, no growing.
        void HeroNight(HeroView h, bool fighter)
        {
            var st = sim.State;
            // (Gathering stops at dusk: the night block below sends him to the lane.)
            int towerId = WestHasMoreEnemies() ? westTowerId : eastTowerId;
            if (BossLane && laneTowerId != 0 && BossRiftTonight() >= 0) towerId = laneTowerId;
            if (towerId == 0) towerId = westTowerId != 0 ? westTowerId : eastTowerId;
            if (Shaped)
            {
                // 13 Nov (Yassine: night 1 must cost nothing): the hero fights. He walks to bow range of the enemy nearest the fire and stands
                // between it and the fire; with nothing near, he waits at the stand of the lane the wave preview shows.
                if (calledOnDay != st.Clock.Day && st.Units.Count > 0) { calledOnDay = st.Clock.Day; sim.Apply(new HeroCallUnits(30f)); }
                EngageAtNight();
                return;
            }
            if (genericPlan && fighter && nightStands.Count > 0)
            {
                // The newcomer stands just inside the busier lane and shoots what comes (his bow fires by itself at what is in range).
                var stand = NightStand();
                StandWithUnits(h, stand);
                return;
            }
            if (genericPlan)
            {
                // The generic plan holds night one the way Yassine does: the hero fights at the core, on the busier lane's side, with his units.
                var fire = st.Hearthfire.Pos;
                var side = towerId != 0 && st.Buildings.TryResolve(towerId, out int bt) ? (st.Buildings.Items[bt].Pos - fire).Normalized : new Vec2(0, -1);
                var stand = fire + side * 3f;
                StandWithUnits(h, stand);
                return;
            }
            if (towerId != 0 && st.Buildings.TryResolve(towerId, out int ts))
            {
                var p = st.Buildings.Items[ts].Pos + new Vec2(0, -2.5f);
                if (Vec2.Dist(h.Pos, p) > 1.5f) sim.Apply(new HeroMove(p));
            }
            return;
        }

        /// <summary>The hero goes to a stand when he is not on it, and calls his units to him once a day.</summary>
        void StandWithUnits(HeroView h, Vec2 stand)
        {
            var st = sim.State;
            if (Vec2.Dist(h.Pos, stand) > 1.5f) sim.Apply(new HeroMove(stand));
            if (calledOnDay != st.Clock.Day && st.Units.Count > 0) { calledOnDay = st.Clock.Day; sim.Apply(new HeroCallUnits(30f)); }
        }

        // By day: unload what he carries, light what the plan needs, a chore for a unit, a ruin, then gather what is lacking.
        void HeroDay(HeroView h)
        {
            var st = sim.State;
            if (h.State == HeroState.Gathering || h.State == HeroState.Unloading || h.State == HeroState.Loading) return;
            if (h.StackCount > 0)
            {
                string item = st.ItemName(h.StackItem);
                int target = item == "wood" && lacking != "wood" ? st.Hearthfire.Id : storehouseId;
                if (target == 0) target = st.Hearthfire.Id; // no storehouse yet: the core takes it (he stood all day holding ten logs)
                if (target != 0)
                {
                    var ur = sim.Apply(new HeroUnload(target));
                    if (ur.Ok) return;
                    if (lastFeedProblem != ur.Reason) { lastFeedProblem = ur.Reason; Log.Add($"t={st.Clock.Tick / 20,4}s cannot unload {item}: {ur.Reason}"); }
                }
            }
            if (h.State == HeroState.Walking) return;

            if (UnitChore()) return;

            // Loot a ruin not yet visited (it gives iron, coal, copper and silver), but only once the base is going.
            if (storehouseId != 0)
                foreach (var r in st.Ruins)
                    if (!r.Looted) { sim.Apply(new HeroMove(r.Pos)); return; }

            // Gather what the next build lacks; otherwise wood for the fire.
            // Gather what is lacking from the nearest node of that kind with something left; wood otherwise.
            string kind = lacking switch { "stone" => "quarry", "lapis" => "lapis", "coal" => "coal", "iron_ore" => "iron", _ => "woods" };
            if (storehouseId == 0) kind = "woods";
            int nodeId = NearestNodeOf(kind);
            if (nodeId == 0 && kind != "woods") nodeId = NearestNodeOf("woods");
            if (nodeId != 0) sim.Apply(new HeroGather(nodeId));
        }

        /// <summary>Every live node with its slot, in slot order.</summary>
        IEnumerable<(int slot, Node node)> LiveNodes()
        {
            var st = sim.State;
            for (int s = 0; s < st.Nodes.High; s++) if (st.Nodes.IsAlive(s)) yield return (s, st.Nodes.Items[s]);
        }

        /// <summary>Every tower that stands (not a wreck), in slot order.</summary>
        IEnumerable<Building> StandingTowers()
        {
            var st = sim.State;
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var b = st.Buildings.Items[s];
                if (b.Wrecked || !st.IsTower(b)) continue;
                yield return b;
            }
        }

        /// <summary>The nearest node of a kind with at least 1 left, or 0.</summary>
        int NearestNodeOf(string kind)
        {
            var st = sim.State;
            int best = 0;
            float bestD = float.MaxValue;
            foreach (var (s, n) in LiveNodes())
            {
                if (n.Kind < 0 || n.Remaining < 1 || st.NodeKindName(n.Kind) != kind) continue;
                if (Shaped && P.Planner && InExtractorReach(n.Pos)) continue;                   // Yassine: the hero cut the trees his own lumberjacks worked
                float d = Vec2.DistSq(n.Pos, st.Hero.Pos);
                if (d < bestD) { bestD = d; best = n.Id; }
            }
            return best;
        }

        bool WestHasMoreEnemies()
        {
            var e = sim.State.Enemies;
            int west = 0, east = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || Vec2.Dist(new Vec2(e.X[s], e.Y[s]), Vec2.Zero) > 40) continue;
                if (e.X[s] < 0) west++; else east++;
            }
            return west >= east;
        }

        int NodeId(string name)
        {
            int index = sim.Map.Nodes.FindIndex(n => n.Name == name);
            if (index < 0) return 0;
            var nodes = sim.State.Nodes;
            int seen = 0;
            for (int s = 0; s < nodes.High; s++)
            {
                if (!nodes.IsAlive(s) || nodes.Items[s].Kind < 0) continue;
                if (seen++ == index) return nodes.Items[s].Remaining >= 1 ? nodes.Items[s].Id : 0;
            }
            return 0;
        }

        static string Describe(Command c) => c switch
        {
            PlaceBuilding b => $"{b.Kind} at {b.Pos}",
            PlaceBelt b => $"belt {string.Join(" to ", b.Points)}",
            PlaceWall w => $"{w.Kind} {w.From} to {w.To}",
            _ => c.GetType().Name,
        };
    }
}
