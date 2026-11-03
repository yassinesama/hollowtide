using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// A simple computer player for the first map, used by tools/headless and by the app for playtesting (call Step() once per tick, before Tick()).
    /// A simple player for the first map. It only reads State and sends commands, like the screen would, so two runs with the same seed match.
    /// It builds in groups, in order; a group whose first piece is above the build's ring (unknown_kind) is skipped for good:
    ///   1. wood: a drill on the north woods into a storehouse, so the pile grows
    ///   2. arrows: a drill on the north east woods, a fletcher, two arrow towers (one per lane)
    ///   3. palisades on three sides of both wood drills
    ///   4. iron: a drill on the near iron seam and a forge feeding the fletcher, which then makes iron arrows
    ///   5. frost: a drill on the lapis by the lake feeding a frost tower on the east lane
    ///   6. flame: a drill on the coal seam feeding a flame tower on the west lane
    /// Anything the Hollow destroy is rebuilt when the pile allows. By day the hero loots the ruins, gathers what the next build lacks
    /// and pours spare wood from the pile into the Hearthfire; at night he stands by the busier tower so his aura speeds it up.
    /// </summary>
    public sealed class Bot
    {
        sealed class PlanStep { public Command Command; public int Id; public bool Done; }
        sealed class Group { public string Name; public readonly List<PlanStep> Steps = new List<PlanStep>(); public bool Skipped; }

        readonly Sim sim;
        readonly List<Group> groups = new List<Group>();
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
        string lastFeedProblem;
        string laneAmmo;

        public Bot(Sim sim, bool bossLane = false, bool feedByHand = true)
        {
            this.sim = sim;
            BossLane = bossLane;
            FeedByHand = feedByHand;
            G("wood",
                new PlaceBuilding("drill", V(-8, 11), 0),
                new PlaceBelt(L(V(-8, 10), V(-8, 6))),
                new PlaceBuilding("storehouse", V(-8, 4.5f), 0));
            G("arrows",
                new PlaceBuilding("drill", V(9, 13), 0),
                new PlaceBelt(L(V(9, 12), V(9, 8))),
                new PlaceBuilding("fletcher", V(9, 7), 0),
                new PlaceBelt(L(V(8, 7), V(-4, 7), V(-4, 0))),
                new PlaceBelt(L(V(10, 7), V(11, 7), V(11, 0))),
                new PlaceBuilding("arrow_tower", V(-4, -1), 0),
                new PlaceBuilding("arrow_tower", V(11, -1), 0));
            var walls = new List<Command>();
            foreach (var d in new[] { V(-8, 11), V(9, 13) })
            {
                // North, west and east sides; the south stays open for the belt.
                walls.Add(new PlaceWall(d + V(-3, 3), d + V(3, 3), "palisade"));
                walls.Add(new PlaceWall(d + V(-3, -1), d + V(-3, 3), "palisade"));
                walls.Add(new PlaceWall(d + V(3, -1), d + V(3, 3), "palisade"));
            }
            G("palisades", walls.ToArray());
            G("iron",
                new PlaceBuilding("forge", V(-3, -12), 0),
                new PlaceBuilding("drill", V(-3, -17), 0),
                new PlaceBelt(L(V(-3, -16), V(-3, -13))),
                new PlaceBelt(L(V(-2, -12), V(6, -12), V(6, 6.5f), V(8, 6.5f))));
            G("frost",
                new PlaceBuilding("frost_tower", V(18, 1), 0),
                new PlaceBuilding("drill", V(18, 6), 0),
                new PlaceBelt(L(V(18, 5), V(18, 2))));
            G("flame",
                new PlaceBuilding("flame_tower", V(-12, -4), 0),
                new PlaceBuilding("drill", V(-15, 12), 0),
                new PlaceBelt(L(V(-15, 11), V(-15, -4), V(-13, -4))));
        }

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
                    foreach (var s in g.Steps) if (!s.Done) return false;
                }
                return true;
            }
        }

        /// <summary>One decision step. Call once per tick, before sim.Tick().</summary>
        public void Step()
        {
            if (sim.State.Clock.Tick % SimTime.TicksPerSecond == 0)
            {
                BuildStep();
                if (BossLane) BossLaneBuild();
            }
            HeroStep();
        }

        /// <summary>Tonight's boss rift index, or -1 when tonight has no boss.</summary>
        int BossRiftTonight() => BossRiftOn(sim.State.Clock.Day);

        /// <summary>The boss rift of tonight or, failing that, of tomorrow night: the lane tower goes up a day early so the hero can stock its ammo.</summary>
        int BossRiftSoon() { int r = BossRiftOn(sim.State.Clock.Day); return r >= 0 ? r : BossRiftOn(sim.State.Clock.Day + 1); }

        int BossRiftOn(int night)
        {
            foreach (var n in sim.Content.Waves.Nights) if (n.Night == night && n.Boss >= 0) return n.BossRift;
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
            var r = sim.Apply(new PlaceBuilding(kind, pos, 0));
            if (r.Ok)
            {
                laneTowerId = r.Id;
                laneAmmo = west ? "lapis" : "coal";
                sim.Apply(new SetTargetRule(r.Id, TargetRule.Strongest)); // save the shots for the big one
                Log.Add($"t={st.Clock.Tick / 20,4}s boss lane: built {kind} at {pos}, the hero will feed it {laneAmmo}");
            }
            else if (r.Reason.StartsWith("not_enough_") && lacking == null) lacking = r.Reason.Substring("not_enough_".Length);
        }

        /// <summary>The hero keeps the boss lane tower fed. True when he is busy with it.</summary>
        bool FeedLaneTower()
        {
            var st = sim.State;
            var h = st.Hero;
            if (!FeedByHand || laneTowerId == 0 || laneAmmo == null || !st.Buildings.TryResolve(laneTowerId, out int ls)) return false;
            if (BossRiftTonight() < 0) return false;
            int ammo = st.ItemIndex(laneAmmo);
            int hopper = st.Buildings.Items[ls].StockTotal;
            if (h.StackCount > 0 && h.StackItem == ammo)
            {
                if (hopper < 10)
                {
                    var r = sim.Apply(new HeroUnload(laneTowerId));
                    if (!r.Ok && lastFeedProblem != r.Reason) { lastFeedProblem = r.Reason; Log.Add($"t={st.Clock.Tick / 20,4}s boss lane: cannot unload {laneAmmo}: {r.Reason}"); }
                    else if (r.Ok && h.State != HeroState.Walking) Log.Add($"t={st.Clock.Tick / 20,4}s boss lane: hero feeds the {laneAmmo} tower (hopper {hopper}, carrying {h.StackCount})");
                    return r.Ok;
                }
                return false;
            }
            if (hopper < 6 && st.PileByItem[ammo] > 0)
            {
                if (h.StackCount > 0) { sim.Apply(new HeroUnload(storehouseId)); return true; }
                var r = sim.Apply(new HeroLoad(storehouseId, laneAmmo));
                if (!r.Ok && lastFeedProblem != r.Reason) { lastFeedProblem = r.Reason; Log.Add($"t={st.Clock.Tick / 20,4}s boss lane: cannot load {laneAmmo}: {r.Reason}"); }
                return r.Ok;
            }
            return false;
        }

        void BuildStep()
        {
            var st = sim.State;
            lacking = null;
            foreach (var g in groups)
            {
                if (g.Skipped) continue;
                for (int i = 0; i < g.Steps.Count; i++)
                {
                    var step = g.Steps[i];
                    if (step.Done && Alive(step)) continue;
                    if (step.Done) Log.Add($"t={st.Clock.Tick / 20,4}s lost the {Describe(step.Command)}, rebuilding");
                    step.Done = false;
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
                        }
                        continue;
                    }
                    if (r.Reason == Reasons.UnknownKind)
                    {
                        g.Skipped = true;
                        Log.Add($"t={st.Clock.Tick / 20,4}s skipping the {g.Name} group: {Describe(step.Command)} is above this ring");
                        break;
                    }
                    if (r.Reason.StartsWith("not_enough_")) lacking = r.Reason.Substring("not_enough_".Length);
                    return; // wait for the pile, or for the spot to clear
                }
            }
        }

        bool Alive(PlanStep s)
        {
            var st = sim.State;
            switch (Ids.Kind(s.Id))
            {
                case Ids.KindBuilding: return st.Buildings.TryResolve(s.Id, out _);
                case Ids.KindBelt: return st.Belts.TryResolve(s.Id, out _);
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

            if (h.State == HeroState.Loading || h.State == HeroState.Unloading) return; // let busy hands finish
            if (BossLane && st.Clock.Phase != Phase.Day && (h.State == HeroState.Idle || h.State == HeroState.Shooting || h.State == HeroState.Walking) && FeedLaneTower()) return;
            if (BossLane && st.Clock.Phase == Phase.Day && laneAmmo != null && BossRiftSoon() >= 0 && st.PileByItem[st.ItemIndex(laneAmmo)] < 30 && lacking == null)
                lacking = laneAmmo; // stock up on the lane tower's ammo before dusk

            if (st.Clock.Phase == Phase.Night)
            {
                int towerId = WestHasMoreEnemies() ? westTowerId : eastTowerId;
                if (BossLane && laneTowerId != 0 && BossRiftTonight() >= 0) towerId = laneTowerId;
                if (towerId == 0) towerId = westTowerId != 0 ? westTowerId : eastTowerId;
                if (towerId != 0 && st.Buildings.TryResolve(towerId, out int ts))
                {
                    var p = st.Buildings.Items[ts].Pos + new Vec2(0, -2.5f);
                    if (Vec2.Dist(h.Pos, p) > 1.5f) sim.Apply(new HeroMove(p));
                }
                return;
            }

            if (h.State == HeroState.Gathering || h.State == HeroState.Unloading || h.State == HeroState.Loading) return;
            if (h.StackCount > 0)
            {
                string item = st.ItemName(h.StackItem);
                int target = item == "wood" && lacking != "wood" ? st.Hearthfire.Id : storehouseId;
                if (target != 0 && sim.Apply(new HeroUnload(target)).Ok) return;
            }
            if (h.State == HeroState.Walking) return;

            // Loot a ruin not yet visited (it gives iron, coal, copper and silver), but only once the base is going.
            if (storehouseId != 0)
                foreach (var r in st.Ruins)
                    if (!r.Looted) { sim.Apply(new HeroMove(r.Pos)); return; }

            // The plan is done and the pile has spare wood: grow the fire with it.
            int wood = st.ItemIndex("wood");
            if (PlanDone && st.Hearthfire.WoodToNext > 0 && st.PileByItem[wood] >= st.Hearthfire.WoodToNext + 10 && sim.Apply(new GrowHearthfire()).Ok)
                Log.Add($"t={st.Clock.Tick / 20,4}s grew the Hearthfire to level {st.Hearthfire.Level}");

            // Gather what the next build lacks; otherwise wood for the fire.
            string node = lacking switch
            {
                "stone" => "quarry_e",
                "lapis" => "lapis_shore",
                "coal" => "coal_near",
                _ => "woods_s",
            };
            if (storehouseId == 0) node = "woods_s";
            int nodeId = NodeId(node);
            if (nodeId == 0) nodeId = NodeId("woods_sw");
            if (nodeId == 0) nodeId = NodeId("woods_far_s");
            if (nodeId != 0) sim.Apply(new HeroGather(nodeId));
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
