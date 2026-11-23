using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 21 Nov (his ask: a strong bot found by base search). The plan bot's games, played through the tournament's own game loop (so the
    /// counts, nights.jsonl and the Replays records are the same as for every bot).
    ///   plan-play --plan p.json [--map abbey] [--seeds 1-3] [--nights 7]     each seed: the night it fell or "held", the fire's lowest per night, the moves skipped
    /// The score of a plan over its seeds, best first: nights held, then the fire's life left (the lowest of each night, summed), then
    /// leaks (fire damage taken), then what it spent.
    /// </summary>
    public static class PlanSearch
    {
        public sealed class Score : IComparable<Score>
        {
            public int Held, Kills, SenseBreaks, HardBreaks, NightOneHurt, MinHeld = int.MaxValue; public long Lasted; public float EarlyHurt; public float FireLeft, Leaks, Spent;
            // 22 Nov (his rules, card bot-rules): a break of a hard rule (SenseRules.Hard) loses to any plan without one, whatever it holds.
            public int CompareTo(Score o) =>
                HardBreaks != o.HardBreaks ? -HardBreaks.CompareTo(o.HardBreaks) : NightOneHurt != o.NightOneHurt ? -NightOneHurt.CompareTo(o.NightOneHurt) : MinHeld != o.MinHeld ? MinHeld.CompareTo(o.MinHeld) : Held != o.Held ? Held.CompareTo(o.Held) : EarlyHurt != o.EarlyHurt ? -EarlyHurt.CompareTo(o.EarlyHurt) : SenseBreaks != o.SenseBreaks ? -SenseBreaks.CompareTo(o.SenseBreaks) : Lasted / 100 != o.Lasted / 100 ? Lasted.CompareTo(o.Lasted) : Kills != o.Kills ? Kills.CompareTo(o.Kills) : FireLeft != o.FireLeft ? FireLeft.CompareTo(o.FireLeft) : Leaks != o.Leaks ? -Leaks.CompareTo(o.Leaks) : -Spent.CompareTo(o.Spent);
            public override string ToString() => $"rule breaks {HardBreaks}, nights 1 to 3 hurt {NightOneHurt} times, worst seed held {MinHeld}, held {Held} nights, early hurt {EarlyHurt:0}, sense breaks {SenseBreaks}, lasted {Lasted / 20} s, kills {Kills}, fire left {FireLeft:0}, leaks {Leaks:0}, spent {Spent:0}";
        }

        /// <summary>Nights held (to the last one played, or the one before the fire fell), fire life left, leaks and spending, summed over games.</summary>
        /// <summary>The nights a game is meant to reach (--nights); a night it never reached counts as every hard rule broken.</summary>
        public static int TargetNights;

        public static Score ScoreOf(IEnumerable<Tournament.GameResult> games)
        {
            var s = new Score();
            foreach (var g in games)
            {
                int held = g.LostNight > 0 ? g.LostNight - 1 : g.LastNight;
                // 22 Nov (the first search with his rules first found that a plan dying on night 1 breaks the fewest): each night short of
                // the target counts as all his hard rules broken, so falling early never pays
                s.HardBreaks += Math.Max(0, TargetNights - held) * SenseRules.Hard.Length;
                s.Held += held; s.Lasted += g.Ticks; s.MinHeld = Math.Min(s.MinHeld, held);
                foreach (var n in g.Nights)
                {
                    s.Kills += n.KillsBy.Values.Sum();
                    // 21 Nov (his bar: "shouldn't even lose fire heart hp in the first night", then "no fire life lost on nights 1 to 3" and
                    // "I don't want luck": every seed): each of nights 1 to 3 that lost any fire life counts first, then the night the worst
                    // seed held to, then nights held in all, then the life lost on each night weighted toward the earliest.
                    if (n.Night <= 3 && n.LowestCorePct < 99.95f) s.NightOneHurt++;
                    if (n.Night <= held + 1) s.EarlyHurt += (100f - Math.Max(0, n.LowestCorePct)) * Math.Max(1, 9 - n.Night);
                    if (n.Sense != null) { s.SenseBreaks += n.Sense.Count; s.HardBreaks += n.Sense.Count(l => SenseRules.Hard.Any(h => l.StartsWith(h + ":"))); }
                    if (n.Night > held) continue;
                    s.FireLeft += n.LowestCorePct; s.Leaks += n.CoreDamage; s.Spent += n.PileSpent;
                }
            }
            return s;
        }

        public static int Play(string contentDir, string[] args)
        {
            string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
            var plan = PlanBot.Plan.Read(Arg("--plan", null) ?? throw new ArgumentException("--plan"));
            string map = Arg("--map", "abbey");
            int nights = int.Parse(Arg("--nights", "7")); TargetNights = nights;
            var seeds = Tournament.Seeds(Arg("--seeds", "1-3"));
            // 21 Nov (night6-jump, why the strong bot falls): --trace N prints every 5 s of nights 1 to N (fire, hero, each tower's ammo and
            // enemies in reach); one seed at a time, the games run side by side. --why adds each night's sense breaks, empty tower seconds,
            // hero deaths, breaches and the first hit on the fire.
            Tournament.trace = int.Parse(Arg("--trace", "0"));
            bool why = Array.IndexOf(args, "--why") >= 0;
            // --moments <dir>: the board every 5 s from the dusk of night --moment-night on, and every 30 s by day before it (base in the
            // his-bases format, monsters, hero, fire, pile, each tower's shots), as <dir>/t<seconds>.json for bot_why_shots.py.
            string? momentDir = Arg("--moments", null);
            int momentNight = int.Parse(Arg("--moment-night", "4"));
            if (momentDir != null)
            {
                Directory.CreateDirectory(momentDir);
                Tournament.OnTick = sim => Moment(sim, momentDir, momentNight);
            }
            var watch = Stopwatch.StartNew();
            var games = map.Split(',', StringSplitOptions.RemoveEmptyEntries).SelectMany(mp => Games(contentDir, plan, mp, seeds, nights, Tournament.trace > 0 ? 1 : 0)).ToArray();
            foreach (var g in games)
            {
                Console.WriteLine($"{(map.Contains(',') ? g.Map + " " : "")}seed {g.Seed}: {(g.LostNight > 0 ? $"fire out on night {g.LostNight}" : $"held to night {g.LastNight}")}; {g.PlanDone} moves made, {g.PlanSkipped.Count} skipped; " +
                                  "fire lowest per night " + string.Join(" ", g.Nights.Select(n => $"{n.LowestCorePct:0}%")));
                foreach (var n in g.Nights)
                {
                    Console.WriteLine($"    night {n.Night}: kills " + string.Join(", ", n.KillsBy.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")) + $"; fire hurt by " + string.Join(", ", n.CoreDamageBy.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value:0}")) + $"; standing at dusk " + string.Join(", ", n.StandingAtDusk.Select(k => $"{k.Key} {k.Value}")));
                    if (!why) continue;
                    Console.WriteLine($"        why: planks at dusk {n.PlanksAtDusk}, not connected at dusk {n.NotConnectedAtDusk}, tower empty seconds {n.TowerEmptySeconds}, hero deaths {n.HeroDeaths} (dead {n.HeroDeadSeconds} s, took {n.HeroDamageTaken:0}), peak enemies {n.PeakEnemies}, first fire hit tick {n.FirstFireHitTick}, walls lost {n.WallsLost}, buildings lost {string.Join(", ", n.BuildingsLostBy.Select(k => $"{k.Key} {k.Value}"))}");
                    if (n.Breaches.Count > 0) Console.WriteLine("        breaches: " + string.Join(", ", n.Breaches.Select(b => $"tick {b.tick} by {b.by} {b.dist:0} m from the fire, {b.alive} alive")));
                    if (n.Sense != null) foreach (var s in n.Sense) Console.WriteLine("        sense: " + s);
                }
                if (Array.IndexOf(args, "--skips") >= 0) foreach (var s in g.PlanSkipped) Console.WriteLine("    " + s);
                if (Array.IndexOf(args, "--log") >= 0) foreach (var s in g.PlanLog) Console.WriteLine("    " + s);
            }
            Console.WriteLine($"score {ScoreOf(games)}; {games.Length} games in {watch.Elapsed.TotalSeconds:0.0} s");
            return StuckFailures(games);
        }

        /// <summary>22 Nov (core's stuck watch): each game's stuck monsters as FAIL lines; 1 when any, so the run fails.</summary>
        public static int StuckFailures(IEnumerable<Tournament.GameResult> games)
        {
            int n = 0;
            foreach (var g in games)
                foreach (var line in g.Stuck) { Console.WriteLine($"FAIL stuck: {(g.Map != null ? g.Map + " " : "")}seed {g.Seed}, {line}"); n++; }
            if (n > 0) Console.WriteLine($"FAIL {n} stuck monsters (World.Stuck)");
            return n > 0 ? 1 : 0;
        }

        static void Moment(Hollowtide.Game.Sim sim, string dir, int night)
        {
            var st = sim.State;
            if (st.Clock.Tick % 20 != 0 || st.Clock.Day > night) return;
            bool fight = st.Clock.Day == night && st.Clock.Phase != Phase.Day;
            if (!(fight ? st.Clock.Tick % 100 == 0 : st.Clock.Tick % 600 == 0)) return;
            var t = sim.Content.Tables; var w = sim.World;
            var mons = new Newtonsoft.Json.Linq.JArray();
            for (int s = 0; s < st.Enemies.High; s++)
                if (st.Enemies.IsAlive(s)) mons.Add(new Newtonsoft.Json.Linq.JArray(Math.Round(st.Enemies.X[s], 1), Math.Round(st.Enemies.Y[s], 1), st.EnemyKindName(w.Enemies.kind[s])));
            var towers = new Newtonsoft.Json.Linq.JArray();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.Items[s];
                if (t.Buildings[b.Kind].Role != BuildingRole.Tower) continue;
                towers.Add(new Newtonsoft.Json.Linq.JObject { ["kind"] = t.Buildings[b.Kind].Name, ["x"] = b.Pos.x, ["y"] = b.Pos.y, ["wrecked"] = b.Wrecked, ["shots"] = b.StockTotal + (b.Shots == null ? 0 : b.Shots.Sum()) });
            }
            var pile = new Newtonsoft.Json.Linq.JObject();
            foreach (var kv in st.Pile) if (kv.Value > 0) pile[kv.Key] = kv.Value;
            var o = new Newtonsoft.Json.Linq.JObject
            {
                ["seconds"] = st.Clock.Tick / 20, ["day"] = st.Clock.Day, ["phase"] = st.Clock.Phase.ToString(),
                ["fire"] = Math.Round(st.Hearthfire.Hp), ["fireMax"] = Math.Round(st.Hearthfire.MaxHp), ["firePos"] = new Newtonsoft.Json.Linq.JArray(st.Hearthfire.Pos.x, st.Hearthfire.Pos.y),
                ["hero"] = new Newtonsoft.Json.Linq.JArray(Math.Round(st.Hero.Pos.x, 1), Math.Round(st.Hero.Pos.y, 1)), ["heroState"] = st.Hero.State.ToString(), ["heroHp"] = Math.Round(st.Hero.Hp),
                ["pile"] = pile, ["monsters"] = mons, ["towers"] = towers, ["base"] = StyleBase.LayoutOf(sim),
            };
            File.WriteAllText(Path.Combine(dir, $"t{st.Clock.Tick / 20:00000}.json"), o.ToString(Newtonsoft.Json.Formatting.None));
        }

        /// <summary>
        /// Spots a move may use on this map, found once on a throwaway game (free pile, build anywhere: a lookup, never the played game):
        /// camp spots on woods, tower spots, both within 32 m of the fire, on whole metres.
        /// </summary>
        public sealed class Spots
        {
            public List<Vec2> Camps = new List<Vec2>(), Towers = new List<Vec2>(), Mills = new List<Vec2>();
            /// <summary>Wall lines across the monsters' road, 8 to 26 m from the fire: (one end, other end), on tile edges.</summary>
            public List<(Vec2 a, Vec2 b)> RoadWalls = new List<(Vec2, Vec2)>();
            /// <summary>Mine spots on stone (quarry), and 3 by 3 spots where a catapult would see the road (level 2 things, checked at level 3).</summary>
            public List<Vec2> Mines = new List<Vec2>(), Catapults = new List<Vec2>();
            public Vec2 Fire;
            public static Spots Find(string contentDir, string map)
            {
                var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(contentDir, "maps", map + ".json")), ContentSet.FromDirectory(contentDir), 1);
                sim.Apply(new DebugBuildRadius(0));
                foreach (var item in new[] { "wood", "plank", "stone", "block" }) sim.Apply(new DebugGive(item, 100000));
                sim.Apply(new DebugSetCoreLevel(3));   // so level 2 and 3 buildings can be checked on this throwaway game
                var s = new Spots { Fire = sim.State.Hearthfire.Pos };
                var towerTry = new List<Vec2>();
                var st = sim.State; var woods = new List<Vec2>();
                for (int i = 0; i < st.Nodes.High; i++)
                    if (st.Nodes.IsAlive(i) && st.Nodes.Items[i].Kind >= 0 && st.Nodes.Items[i].Remaining >= 1 && st.NodeKindName(st.Nodes.Items[i].Kind) == "woods") woods.Add(st.Nodes.Items[i].Pos);
                var stone = new List<Vec2>();
                for (int i = 0; i < st.Nodes.High; i++)
                    if (st.Nodes.IsAlive(i) && st.Nodes.Items[i].Kind >= 0 && st.Nodes.Items[i].Remaining >= 1 && st.NodeKindName(st.Nodes.Items[i].Kind) == "quarry") stone.Add(st.Nodes.Items[i].Pos);
                var catTry = new List<Vec2>();
                for (int x = -32; x <= 32; x++)
                    for (int y = -32; y <= 32; y++)
                    {
                        var p = new Vec2(s.Fire.x + x, s.Fire.y + y);
                        if (Vec2.Dist(p, s.Fire) > 32) continue;
                        if (woods.Any(w => Vec2.Dist(w, p) <= 2.5f) && sim.Check(new PlaceBuilding("lumber_camp", p, 0)).Ok) s.Camps.Add(p);   // on trees, or it cuts nothing
                        if (Vec2.Dist(p, s.Fire) >= 5 && sim.Check(new PlaceBuilding("arrow_tower", p, 0)).Ok) towerTry.Add(p);
                        var m = new Vec2(p.x + 0.5f, p.y + 0.5f);
                        if (sim.Check(new PlaceBuilding("sawmill", m, 0)).Ok) { s.Mills.Add(m); if (Vec2.Dist(m, s.Fire) >= 6) catTry.Add(m); }
                        if (stone.Any(q => Vec2.Dist(q, p) <= 2.5f) && sim.Check(new PlaceBuilding("mine", p, 0)).Ok) s.Mines.Add(p);
                    }
                // 21 Nov (sense at the cause): only spots where an arrow tower would reach and see a road point (placed on this throwaway game, asked, taken away)
                for (int i = 0; i < 40; i++) sim.Tick();   // the roads are traced on the first ticks
                var live = SenseRules.LiveRifts(sim, Path.Combine(contentDir, "maps", map + ".json"));   // only roads monsters walk
                foreach (var road in sim.State.EnemyRoad)
                {
                    if (live != null && !live.Contains(road.RiftId)) continue;
                    var pts = road.Points;
                    for (int i = 1; i < pts.Count; i++)
                    {
                        var p = pts[i]; float d = Vec2.Dist(p, s.Fire);
                        if (d < 8 || d > 26) continue;
                        var dir = pts[i] - pts[i - 1];
                        float cx = (float)Math.Round(p.x), cy = (float)Math.Round(p.y);
                        // across the road: a row when the road runs more up and down, a column otherwise; 8 tiles long
                        var w = Math.Abs(dir.y) >= Math.Abs(dir.x) ? (new Vec2(cx - 4, cy), new Vec2(cx + 4, cy)) : (new Vec2(cx, cy - 4), new Vec2(cx, cy + 4));
                        if (sim.Check(new PlaceWall(w.Item1, w.Item2, "palisade")).Ok && !s.RoadWalls.Contains(w)) s.RoadWalls.Add(w);
                    }
                }
                foreach (var p in catTry)
                {
                    var r = sim.Apply(new PlaceBuilding("catapult", p, 0));
                    if (!r.Ok) continue;
                    if (sim.World.Buildings.TryResolve(r.Id, out int bs) && SenseRules.SeesRoad(sim, sim.World.Buildings.items[bs], live)) s.Catapults.Add(p);
                    sim.Apply(new Remove(r.Id));
                }
                foreach (var p in towerTry)
                {
                    var r = sim.Apply(new PlaceBuilding("arrow_tower", p, 0));
                    if (!r.Ok) continue;
                    if (sim.World.Buildings.TryResolve(r.Id, out int bs) && SenseRules.SeesRoad(sim, sim.World.Buildings.items[bs], live)) s.Towers.Add(p);
                    sim.Apply(new Remove(r.Id));
                }
                return s;
            }
        }

        static readonly string[] TowerKinds = { "arrow_tower", "arrow_tower", "volley_tower", "ballista_mast" };

        /// <summary>The nudges and new pieces of a plan. Ids are new each time (n counts up per plan).</summary>
        sealed class Maker
        {
            readonly Spots sp; readonly Random rnd; int n;
            public Maker(Spots sp, Random rnd, PlanBot.Plan seedIds) { this.sp = sp; this.rnd = rnd; n = seedIds.Moves.Count * 2 + 1000 + rnd.Next(100000); }
            string Id(string p) => p + (n++);
            Vec2 Pick(List<Vec2> l) => l[rnd.Next(l.Count)];
            Vec2 Near(List<Vec2> l, Vec2 at, float r)
            {
                var c = l.Where(p => Vec2.Dist(p, at) <= r).ToList();
                return c.Count > 0 ? c[rnd.Next(c.Count)] : Pick(l);
            }
            PlanBot.Move B(string id, string kind, Vec2 at) => new PlanBot.Move { Do = "build", Id = id, Kind = kind, At = at };
            PlanBot.Move L(string a, string b) => new PlanBot.Move { Do = "link", From = a, To = b };

            /// <summary>A camp into the fire, or a camp into a sawmill into the fire.</summary>
            public List<PlanBot.Move> Economy()
            {
                var c = Id("camp"); var at = Pick(sp.Camps);
                if (rnd.Next(2) > 0) return new List<PlanBot.Move> { B(c, "lumber_camp", at), L(c, "fire") };
                var m = Id("saw");
                return new List<PlanBot.Move> { B(c, "lumber_camp", at), B(m, "sawmill", Near(sp.Mills, at, 6)), L(m, "fire"), L(c, m) };
            }

            /// <summary>A tower of a kind at a spot with its own camp on the nearest woods.</summary>
            public List<PlanBot.Move> Tower()
            {
                var t = Id("tower"); var c = Id("camp"); var at = Pick(sp.Towers);
                return new List<PlanBot.Move> { B(c, "lumber_camp", Near(sp.Camps, at, 12)), B(t, TowerKinds[rnd.Next(TowerKinds.Length)], at), L(c, t) };
            }

            /// <summary>Stone into the fire (a mine on the quarry), or blocks (the mine into a mason beside it, the mason into the fire).</summary>
            public List<PlanBot.Move> Stone()
            {
                if (sp.Mines.Count == 0) return Economy();
                var mi = Id("mine"); var at = Pick(sp.Mines);
                if (rnd.Next(2) == 0) return new List<PlanBot.Move> { B(mi, "mine", at), L(mi, "fire") };
                var ma = Id("mason");
                return new List<PlanBot.Move> { B(mi, "mine", at), B(ma, "mason", Near(sp.Mills, at, 6)), L(ma, "fire"), L(mi, ma) };
            }

            /// <summary>A catapult where it sees the road, fed stone by its own mine.</summary>
            public List<PlanBot.Move> Catapult()
            {
                if (sp.Catapults.Count == 0 || sp.Mines.Count == 0) return Tower();
                var c = Id("cat"); var mi = Id("mine"); var at = Pick(sp.Catapults);
                return new List<PlanBot.Move> { B(mi, "mine", Near(sp.Mines, at, 15)), B(c, "catapult", at), L(mi, c) };
            }

            /// <summary>Stone arrows: a camp and a mine into a combiner, the combiner into a tower near it.</summary>
            public List<PlanBot.Move> StoneArrows()
            {
                if (sp.Mines.Count == 0) return Tower();
                var co = Id("comb"); var ca = Id("camp"); var mi = Id("mine"); var t = Id("tower");
                var tat = Pick(sp.Towers); var cat = Near(sp.Mills, tat, 8);
                return new List<PlanBot.Move> { B(ca, "lumber_camp", Near(sp.Camps, cat, 12)), B(mi, "mine", Near(sp.Mines, cat, 15)), B(co, "combiner", cat),
                                                L(ca, co), L(mi, co), B(t, TowerKinds[rnd.Next(TowerKinds.Length)], tat), L(co, t) };
            }

            public void Nudge(PlanBot.Plan p)
            {
                var m = p.Moves;
                int kind = rnd.Next(17);
                var builds = Enumerable.Range(0, m.Count).Where(i => m[i].Do == "build").ToList();
                var towers = builds.Where(i => TowerKinds.Contains(m[i].Kind)).ToList();
                switch (kind)
                {
                    case 0 when towers.Count > 0:   // move a tower a few metres
                    { var t = m[towers[rnd.Next(towers.Count)]]; t.At = Near(sp.Towers, t.At, 4); break; }
                    case 1 when towers.Count > 0:   // another tower kind
                    { var t = m[towers[rnd.Next(towers.Count)]]; t.Kind = TowerKinds[rnd.Next(TowerKinds.Length)]; break; }
                    case 2 when builds.Count > 0:   // move a camp or a mill
                    { var b = m[builds[rnd.Next(builds.Count)]]; if (b.Kind == "lumber_camp") b.At = Near(sp.Camps, b.At, 6); else if (b.Kind == "sawmill") b.At = Near(sp.Mills, b.At, 4); break; }
                    case 3:                          // a new tower somewhere in the order
                    { var u = Tower(); m.InsertRange(rnd.Next(m.Count + 1), u); break; }
                    case 4:                          // a new economy piece
                    { var u = Economy(); m.InsertRange(rnd.Next(m.Count + 1), u); break; }
                    case 5 when m.Count > 2:         // one move earlier (a whole piece moves when it is a build with its link after it)
                    { int i = rnd.Next(1, m.Count); var x = m[i]; m.RemoveAt(i); m.Insert(Math.Max(0, i - 1 - rnd.Next(4)), x); break; }
                    case 6 when builds.Count > 0:   // drop a building and what hangs on it
                    { var id = m[builds[rnd.Next(builds.Count)]].Id; m.RemoveAll(x => x.Id == id || x.From == id || x.To == id); break; }
                    case 7 when towers.Count > 0:   // a tower upgrade, right after the tower
                    { int i = towers[rnd.Next(towers.Count)]; m.Insert(Math.Min(m.Count, i + 1 + rnd.Next(6)), new PlanBot.Move { Do = "upgrade", From = m[i].Id }); break; }
                    case 8:
                    { m.Insert(rnd.Next(m.Count + 1), new PlanBot.Move { Do = "grow" }); break; }
                    case 9 or 10:                    // the hero's night spot: moved, or set when the plan has none
                    {
                        var st = m.FirstOrDefault(x => x.Do == "stand");
                        if (st == null) m.Insert(0, new PlanBot.Move { Do = "stand", At = Pick(sp.Towers) });
                        else st.At = Near(sp.Towers, st.At, 6);
                        break;
                    }
                    case 11:                         // how it waits
                    {
                        int[] w = { 20, 40, 60, 120 }, g = { 40, 120, 240, 480 };
                        switch (rnd.Next(4)) { case 3: p.GrowFrom = rnd.Next(6); break; case 0: p.Wait = w[rnd.Next(w.Length)]; break; case 1: p.GrowWait = g[rnd.Next(g.Length)]; break; default: p.Ahead = 1 + rnd.Next(6); break; }
                        break;
                    }
                    case 12 when sp.RoadWalls.Count > 0:   // a palisade across the monsters' road (a crowd piles up at it), sometimes with a gate
                    {
                        var w = sp.RoadWalls[rnd.Next(sp.RoadWalls.Count)];
                        m.Insert(rnd.Next(m.Count + 1), new PlanBot.Move { Do = "wall", Kind = "palisade", A = w.a, B = w.b, Gate = rnd.Next(2) == 0 });
                        break;
                    }
                    case 13: { var u = Stone(); m.InsertRange(rnd.Next(m.Count + 1), u); break; }
                    case 14: { var u = Catapult(); m.InsertRange(rnd.Next(m.Count + 1), u); break; }
                    case 15: { var u = StoneArrows(); m.InsertRange(rnd.Next(m.Count + 1), u); break; }
                    case 16:                          // a wall line of the plan one material up (palisade, plank, stone, reinforced), later in the order
                    {
                        var walls = Enumerable.Range(0, m.Count).Where(i => m[i].Do == "wall").ToList();
                        if (walls.Count == 0) break;
                        int i = walls[rnd.Next(walls.Count)];
                        string[] up = { "palisade", "plank", "stone", "reinforced" };
                        int k = Array.IndexOf(up, m[i].Kind);
                        if (k < 0 || k + 1 >= up.Length) break;
                        m.Insert(Math.Min(m.Count, i + 1 + rnd.Next(m.Count - i)), new PlanBot.Move { Do = "wall", Kind = up[k + 1], A = m[i].A, B = m[i].B });
                        break;
                    }
                    default: { var u = Tower(); m.InsertRange(rnd.Next(m.Count + 1), u); break; }
                }
            }

            public PlanBot.Plan Random(int pieces)
            {
                var p = new PlanBot.Plan { Name = "random" };
                for (int i = 0; i < pieces; i++) p.Moves.AddRange(rnd.Next(5) < 2 ? Tower() : Economy());
                return p;
            }
        }

        /// <summary>
        ///   plan-search [--map abbey] [--seeds 1-3] [--nights 7] [--generations 30] [--keep 6] [--children 18] [--start his.json,...] [--out name]
        /// Keeps the best plans, makes children by one to three nudges each, plays them all on every seed, repeats. Writes the best plan of
        /// each generation and a line per generation to out/name/.
        /// </summary>
        public static int Search(string contentDir, string[] args)
        {
            string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
            string map = Arg("--map", "abbey");
            int nights = TargetNights = int.Parse(Arg("--nights", "7")), gens = int.Parse(Arg("--generations", "30")), keep = int.Parse(Arg("--keep", "6")), kids = int.Parse(Arg("--children", "18"));
            var seeds = Tournament.Seeds(Arg("--seeds", "1-3"));
            string outDir = Path.Combine(Tournament.HeadlessDir(), "out", Arg("--out", "plan-search"));
            Directory.CreateDirectory(outDir);
            var rnd = new Random(int.Parse(Arg("--rng", "1")));
            var maps = map.Split(',', StringSplitOptions.RemoveEmptyEntries);   // 22 Nov: a rules plan learns from several maps at once (--map abbey,valley)
            map = maps[0];
            var sp = Spots.Find(contentDir, map);
            Console.WriteLine($"spots: {sp.Camps.Count} camp, {sp.Towers.Count} tower, {sp.Mills.Count} sawmill, {sp.Mines.Count} stone mine, {sp.Catapults.Count} catapult, {sp.RoadWalls.Count} road wall");
            var pool = new List<PlanBot.Plan>();
            foreach (var f in (Arg("--start", "") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) pool.Add(PlanBot.Plan.Read(f));
            string resume = Arg("--resume", null);   // a run's folder: its kept plans start this one
            if (resume != null) foreach (var f in Directory.GetFiles(Path.Combine(Tournament.HeadlessDir(), "out", resume), "kept-*.json")) pool.Add(PlanBot.Plan.Read(f));
            var maker0 = new Maker(sp, rnd, new PlanBot.Plan());
            // 21 Nov (the bigger bot): --stone-seeds N adds N variants of each starting plan with 3 to 6 stone pieces (mines, masons,
            // catapults, stone arrow chains) 30 to 60 percent into the plan, and growth from day 2 on: a long bet a single nudge never makes.
            int stoneSeeds = int.Parse(Arg("--stone-seeds", "0"));
            foreach (var basePlan in pool.ToList())
                for (int k = 0; k < stoneSeeds; k++)
                {
                    var v = basePlan.Copy(); v.Name = basePlan.Name + $"-stone{k}"; v.GrowFrom = 2;
                    var mk = new Maker(sp, rnd, v);
                    int at = v.Moves.Count * (3 + rnd.Next(4)) / 10;   // 30 to 60 percent into the plan
                    var add = new List<PlanBot.Move>();
                    for (int j = 3 + rnd.Next(4); j > 0; j--) add.AddRange(rnd.Next(3) switch { 0 => mk.Stone(), 1 => mk.Catapult(), _ => mk.StoneArrows() });
                    v.Moves.InsertRange(Math.Min(at, v.Moves.Count), add);
                    pool.Add(v);
                }
            var rulesStart = pool.Where(x => x.Rules != null).ToList();
            for (int k = 0; rulesStart.Count > 0 && pool.Count < keep * 2; k++) { var v = rulesStart[k % rulesStart.Count].Copy(); v.Name += $"-n{k}"; v.Rules = NudgeRules(v.Rules!, rnd); pool.Add(v); }
            while (pool.Count < keep * 2) pool.Add(maker0.Random(4 + rnd.Next(8)));
            var scored = new List<(PlanBot.Plan plan, Score score)>();
            var lines = new List<string>();
            var watch = Stopwatch.StartNew();
            int minutes = int.Parse(Arg("--minutes", "0"));   // stop after this many minutes of computer time (0: no limit)
            for (int g = 0; g <= gens; g++)
            {
                if (minutes > 0 && watch.Elapsed.TotalMinutes >= minutes) break;
                var todo = g == 0 ? pool : new List<PlanBot.Plan>();
                if (g > 0)
                    for (int k = 0; k < kids; k++)
                    {
                        var parent = scored[Math.Min(scored.Count - 1, (int)(rnd.NextDouble() * rnd.NextDouble() * scored.Count))].plan;
                        var child = parent.Copy(); child.Name = $"g{g}k{k}";
                        if (child.Rules != null) { child.Rules = NudgeRules(child.Rules, rnd); todo.Add(child); continue; }   // 22 Nov: a rules plan's search tunes its dials
                        var mk = new Maker(sp, rnd, child);
                        for (int t = 1 + rnd.Next(3); t > 0; t--) mk.Nudge(child);
                        todo.Add(child);
                    }
                var results = new (PlanBot.Plan, Score)[todo.Count];
                int per = seeds.Count * maps.Length;
                var games = new Tournament.GameResult[todo.Count * per];
                Parallel.For(0, games.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
                {
                    Sets.Value ??= ContentSet.FromDirectory(contentDir);
                    games[i] = Tournament.Play(contentDir, Sets.Value, "plan", maps[i % per / seeds.Count], seeds[i % seeds.Count], nights, plan: todo[i / per].Copy());
                });
                for (int i = 0; i < todo.Count; i++) results[i] = (todo[i], ScoreOf(games.Skip(i * per).Take(per)));
                scored.AddRange(results);
                scored = scored.OrderByDescending(x => x.Item2).Take(keep).ToList();
                var best = scored[0];
                string line = $"generation {g}: best {best.plan.Name} {best.score}; {best.plan.Moves.Count} moves; {watch.Elapsed.TotalSeconds:0} s";
                Console.WriteLine(line); lines.Add(line);
                File.WriteAllText(Path.Combine(outDir, "best.json"), best.plan.Json());
                if (g == 0 || best.plan.Name.StartsWith($"g{g}k"))
                {   // the file must hold everything the plan plays by: read it back and play it again (a field left out of Json once lost the hero's spot)
                    var again = ScoreOf(maps.SelectMany(mp => Games(contentDir, PlanBot.Plan.Read(Path.Combine(outDir, "best.json")), mp, seeds, nights)));
                    if (again.CompareTo(best.score) != 0) throw new InvalidOperationException($"best.json plays {again}, the search scored {best.score}");
                }
                for (int k = 0; k < scored.Count; k++) File.WriteAllText(Path.Combine(outDir, $"kept-{k}.json"), scored[k].plan.Json());
                File.WriteAllLines(Path.Combine(outDir, "generations.txt"), lines);
            }
            return 0;
        }

        /// <summary>
        ///   sense --bots newcomer,optimiser,strong=plan.json,lazy=plan.json [--map abbey] [--seeds 1-2] [--nights 7]
        /// Each bot (an old one by its personality name, a plan bot as name=plan file) plays its games; the sense rules are checked at
        /// every dusk; one block per bot: how far it got, then each rule held or broken with its first break. Exit 1 when a plan bot
        /// named "average" or "lazy" breaks a rule it must keep (near, fed, belts, faces).
        /// </summary>
        public static int Sense(string contentDir, string[] args)
        {
            string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
            string map = Arg("--map", "abbey"); int nights = int.Parse(Arg("--nights", "7"));
            var seeds = Tournament.Seeds(Arg("--seeds", "1-2"));
            int bad = 0;
            foreach (var who in Arg("--bots", "newcomer").Split(','))
            {
                var eq = who.IndexOf('=');
                var plan = eq > 0 ? PlanBot.Plan.Read(who.Substring(eq + 1)) : null;
                string name = eq > 0 ? who.Substring(0, eq) : who;
                var games = new Tournament.GameResult[seeds.Count];
                Parallel.For(0, seeds.Count, i =>
                {
                    Sets.Value ??= ContentSet.FromDirectory(contentDir);
                    games[i] = Tournament.Play(contentDir, Sets.Value, plan != null ? "plan" : name, map, seeds[i], nights, plan: plan?.Copy());
                });
                Console.WriteLine($"{name}{(plan != null ? " (plan bot, walks to build)" : " (old bot, builds from anywhere)")}: " +
                                  string.Join("; ", games.Select(g => $"seed {g.Seed} {(g.LostNight > 0 ? $"fire out night {g.LostNight}" : $"held to night {g.LastNight}")}")));
                foreach (var line in SenseRules.Summary(games))
                {
                    Console.WriteLine("  " + line);
                    if (plan != null && (name == "average" || name == "lazy") && line.StartsWith("FAIL") && !line.Contains(" spends ")) bad++;
                }
            }
            return bad == 0 ? 0 : 1;
        }

        /// <summary>
        ///   plan-films --bots strong=a.json,average=b.json,lazy=c.json [--map abbey] [--seed 1] [--nights 7] [--out bots-films]
        /// One game per bot, played again with the film on (the tournament's own film writer, hash checked), into out/name/films/ with
        /// index.json: the app's Replays menu plays films on any build. Copy with unity/tools/install_films.sh or make bots-films.
        /// </summary>
        public static int Films(string contentDir, string[] args)
        {
            string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
            string map = Arg("--map", "abbey"); int nights = int.Parse(Arg("--nights", "7")); ulong seed = ulong.Parse(Arg("--seed", "1"));
            var plans = new Dictionary<string, PlanBot.Plan>();
            foreach (var who in Arg("--bots", "").Split(',', StringSplitOptions.RemoveEmptyEntries)) { var eq = who.IndexOf('='); plans[who.Substring(0, eq)] = PlanBot.Plan.Read(who.Substring(eq + 1)); }
            var names = plans.Keys.ToArray();
            Tournament.KeepBasesAtDusk = true;
            // 21 Nov (his "best game played and worst by that bot"): --seeds a-b plays each bot on every seed and films its best and worst only
            var seeds = Arg("--seeds", null) is string ss ? Tournament.Seeds(ss) : new List<ulong> { seed };
            var jobs = names.SelectMany(n => seeds.Select(sd => (n, sd))).ToArray();
            var results = new Tournament.GameResult[jobs.Length];
            Parallel.For(0, jobs.Length, i =>
            {
                Sets.Value ??= ContentSet.FromDirectory(contentDir);
                results[i] = Tournament.Play(contentDir, Sets.Value, jobs[i].n, map, jobs[i].sd, nights, plan: plans[jobs[i].n].Copy());
            });
            List<(Tournament.GameResult r, string why)> picks = null;
            if (seeds.Count > 1)
            {
                picks = new List<(Tournament.GameResult, string)>();
                foreach (var n in names)
                {
                    var mine = results.Where(r => r.Who == n).OrderByDescending(Held).ThenByDescending(FireLow).ThenBy(r => r.Seed).ToList();
                    Console.WriteLine($"{n}: " + string.Join("; ", mine.Select(r => $"seed {r.Seed} held {Held(r)}, fire never under {FireLow(r):0}%")));
                    picks.Add((mine[0], $"best of {mine.Count}: {Line(mine[0])}"));
                    picks.Add((mine[mine.Count - 1], $"worst of {mine.Count}: {Line(mine[mine.Count - 1])}"));
                }
                results = picks.Select(p => p.Item1).ToArray();
            }
            string outDir = Path.Combine(Tournament.HeadlessDir(), "out", Arg("--out", "bots-films"));
            Directory.CreateDirectory(outDir);
            // each bot's base at each dusk, in the his-bases format, for make map-shot (bases/<bot>-n<night>.json)
            Directory.CreateDirectory(Path.Combine(outDir, "bases"));
            foreach (var r in results)
                for (int k = 0; k < r.BasesAtDusk.Count; k++)
                    File.WriteAllText(Path.Combine(outDir, "bases", $"{r.Who}-s{r.Seed}-n{(int)r.BasesAtDusk[k]["night"]}.json"), r.BasesAtDusk[k].ToString(Newtonsoft.Json.Formatting.None));
            Console.WriteLine(Tournament.Films(contentDir, outDir, results, names, new[] { map }, 1, nights, Math.Max(1, Environment.ProcessorCount - 2), false, plans, picks,
                                               r => char.ToUpper(r.Who[0]) + r.Who.Substring(1) + " bot"));
            StuckFailures(results);   // printed; the films still go to his Replays
            return 0;
        }

        /// <summary>22 Nov (the rules bot): one to three of its dials a step up or down.</summary>
        static Newtonsoft.Json.Linq.JObject NudgeRules(Newtonsoft.Json.Linq.JObject rules, Random rnd)
        {
            var d = RulesBot.Dials.Parse(rules);
            for (int t = 1 + rnd.Next(3); t > 0; t--) d.Nudge(rnd);
            return d.Json();
        }

        /// <summary>Nights held: the last night played, or the one before the fire fell.</summary>
        static int Held(Tournament.GameResult r) => r.LostNight > 0 ? r.LostNight - 1 : r.LastNight;
        /// <summary>The fire's lowest life, in percent, over the nights it held (100 when it held none).</summary>
        static float FireLow(Tournament.GameResult r) => r.Nights.Where(n => n.Night <= Held(r)).Select(n => n.LowestCorePct).DefaultIfEmpty(100f).Min();
        static string Line(Tournament.GameResult r) => (Held(r) == 0 ? "falls on night 1" : $"holds night {Held(r)}") + (r.LostNight > 0 ? $", falls on night {r.LostNight}" : "") + $", fire never under {FireLow(r):0}%";

        /// <summary>
        /// 22 Nov (his "a bot that can play in many different ways and I can test the gameplay for someone who doesn't understand a certain
        /// concept"; DESIGN.md): plan-concepts --plan P [--concept c] [--seeds 1-12] [--nights 7] [--map abbey]. The bot as its file says,
        /// then the bot with each concept it knows switched off (or the one named), over the same seeds: one line per concept with how often
        /// it acted, the nights held without it against the full bot, and its test: it acted at least once with it on, and never with it off
        /// (a FAIL line otherwise; "never used" when these nights gave it nothing to do). Exit 1 on any FAIL. --json F also writes the
        /// concepts page's data (concepts_page.py): per concept what it is, its acts, nights held without it, what it earned over the full
        /// games (ConceptCredit: kills, damage dealt and taken, health mended, what it spent) and a few of its decisions in the first game.
        /// </summary>
        public static int Concepts(string contentDir, string[] args)
        {
            string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
            var file = Arg("--plan", null) ?? throw new ArgumentException("--plan");
            var plan = PlanBot.Plan.Read(file);
            string map = Arg("--map", "abbey"), only = Arg("--concept", null);
            int nights = int.Parse(Arg("--nights", "7")); TargetNights = nights;
            var seeds = Tournament.Seeds(Arg("--seeds", "1-12"));
            if (only != null && !PlanBot.Concepts.Any(c => c.Name == only)) throw new ArgumentException($"\"{only}\" is no concept ({string.Join(", ", PlanBot.Concepts.Select(c => c.Name))})");
            int Acts(IEnumerable<Tournament.GameResult> gs, string c) => gs.Sum(g => g.PlanLog.Count(l => l.StartsWith("[" + c + "]")));
            string Nights(Tournament.GameResult[] gs) => $"{gs.Sum(Held)} nights held, worst seed {gs.Min(Held)}";
            var full = Games(contentDir, plan, map, seeds, nights);
            string? jsonOut = Arg("--json", null);
            var data = new Newtonsoft.Json.Linq.JObject
            {
                ["bot"] = plan.Name, ["map"] = map, ["seeds"] = seeds.Count, ["nights"] = nights, ["held"] = full.Sum(Held), ["worst"] = full.Min(Held),
                ["heldBySeed"] = new Newtonsoft.Json.Linq.JArray(full.Select(Held)), ["off"] = new Newtonsoft.Json.Linq.JArray(plan.Off), ["concepts"] = new Newtonsoft.Json.Linq.JArray(),
            };
            Newtonsoft.Json.Linq.JObject CreditOf(string c)
            {
                var o = new Newtonsoft.Json.Linq.JObject();
                foreach (var f in typeof(ConceptCredit.Line).GetFields())
                    o[char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1)] = Math.Round(full.Where(g => g.Credit != null && g.Credit.By.ContainsKey(c)).Sum(g => (float)f.GetValue(g.Credit!.By[c])!), 1);
                return o;
            }
            foreach (var extra in new[] { "plan", "start" }) data[extra] = CreditOf(extra);
            Console.WriteLine($"{plan.Name} on {map}, {seeds.Count} seeds, nights 1 to {nights}: the bot as its file says {Nights(full)}");
            if (plan.Off.Count > 0) Console.WriteLine($"  it does not know: {string.Join(", ", plan.Off)}");
            int fails = 0;
            foreach (var (name, what) in PlanBot.Concepts)
            {
                if (only != null && name != only) continue;
                var row = new Newtonsoft.Json.Linq.JObject { ["name"] = name, ["what"] = what, ["credit"] = CreditOf(name),
                    ["examples"] = new Newtonsoft.Json.Linq.JArray(full[0].PlanLog.Where(l => l.StartsWith("[" + name + "]")).Take(6).Select(l => l.Substring(name.Length + 3))) };
                ((Newtonsoft.Json.Linq.JArray)data["concepts"]!).Add(row);
                if (plan.Off.Contains(name)) { row["known"] = false; if (only != null) Console.WriteLine($"{name}: this bot does not know it already"); continue; }
                var without = plan.Copy(); without.Off.Add(name);
                var games = Games(contentDir, without, map, seeds, nights);
                int on = Acts(full, name), leak = Acts(games, name);
                int diff = games.Sum(Held) - full.Sum(Held);
                string test = leak > 0 ? $"FAIL it still acted {leak} times with it off" : on == 0 ? "never used on these nights" : "ok";
                if (leak > 0) fails++;
                row["acts"] = on; row["heldWithout"] = games.Sum(Held); row["worstWithout"] = games.Min(Held); row["test"] = test;
                Console.WriteLine($"{name}: acted {on} times; without it {Nights(games)} ({(diff == 0 ? "the same" : diff > 0 ? $"{diff} more" : $"{-diff} fewer")}); test {test}");
                Console.WriteLine($"    {what}");
            }
            if (fails > 0) Console.WriteLine($"FAIL {fails} concepts acted while switched off");
            if (jsonOut != null) { File.WriteAllText(jsonOut, data.ToString()); Console.WriteLine("data: " + Path.GetFullPath(jsonOut)); }
            return fails > 0 ? 1 : 0;
        }

        static readonly ThreadLocal<ContentSet> Sets = new ThreadLocal<ContentSet>(() => null);

        public static Tournament.GameResult[] Games(string contentDir, PlanBot.Plan plan, string map, List<ulong> seeds, int nights, int threads = 0)
        {
            var results = new Tournament.GameResult[seeds.Count];
            Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = threads > 0 ? threads : Math.Max(1, Environment.ProcessorCount - 2) }, i =>
            {
                Sets.Value ??= ContentSet.FromDirectory(contentDir);
                results[i] = Tournament.Play(contentDir, Sets.Value, "plan", map, seeds[i], nights, plan: plan.Copy());
            });
            return results;
        }
    }
}
