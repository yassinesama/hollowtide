#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The bot tests of night: what the bot does once the monsters come.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] NightTests =
        {
            // His bar for a night (through design, 23 Nov): the night's numbers per tower and for the walls, from the game's events.
            ("night numbers-per-tower", set =>
            {
                var scene = FullLine(100);
                scene.Night1.Add(("runner", 15));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0, Hero = "aside" });
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                if (bot.Nights.Count == 0) return "no night line";
                var n = bot.Nights[0];
                if (n.Towers.Count != 2) return $"{n.Towers.Count} towers in the night line, not 2: " + n.Line();
                if (n.Towers.Values.Sum(x => x.Shots) == 0 || n.Towers.Values.Sum(x => x.Dealt) <= 0 || n.Towers.Values.Sum(x => x.Ammo) <= 0) return "no shots, damage or ammo counted: " + n.Line();
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                return Math.Abs(f["night:dealt"] - n.Towers.Values.Sum(x => x.Dealt)) < 1 ? null : "Facts night:dealt differs from the night line";
            }),
            // Learner, 24 Nov: need:repair acts read as a word of the log; the night's record says how many wall pieces and how many buildings it mended since the
            // night before, as RepairCost.
            ("night walls-and-buildings-mended", set =>
            {
                var scene = FullLine(400); scene.Night1.Add(("runner", 5));
                var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (_, c) => c == "need:repair" ? 1 : 0 });
                for (int t = 0; t < 400; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                // two pieces of wall and one tower hurt by hand
                int hurt = 0; for (int s = 0; s < sim.World.Walls.High && hurt < 2; s++) if (sim.World.Walls.IsAlive(s) && sim.Content.Tables.Walls[sim.World.Walls.items[s].Kind].Name == "palisade") { sim.World.Walls.items[s].Hp = 100; hurt++; }
                int tower = -1; for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.State.IsTower(sim.World.Buildings.items[s])) tower = s;
                sim.World.Buildings.items[tower].Hp = sim.World.Buildings.items[tower].MaxHp * 0.2f;
                for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                for (int t = 0; t < 40; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                if (bot.Nights.Count == 0) return "no night line";
                var n = bot.Nights[0]; string got = $"mended {n.WallsMended} wall pieces and {n.BuildingsMended} buildings ({bot.Repaired} mends in all, repair cost {n.RepairCost})"; Console.WriteLine("     night: " + got);
                return n.WallsMended == 2 && n.BuildingsMended >= 1 && n.WallsMended + n.BuildingsMended == bot.Repaired ? null : got;
            }),
            // Learner, 24 Nov (his question on wall pieces): the night's record. Night 1 sends runners at a wall across the road; a piece is taken down at
            // the start of the night: the road reads open, the runners that walk over it are counted, its price is in wood, and it stands again by day. With
            // the wall whole the road is not open and nobody is let in.
            ("night walls-open-let-in-put-back", set =>
            {
                string Play(bool fall, out PlanBot.NightLine? line)
                {
                    var scene = Scene.Start(400); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower"); scene.Night1.Add(("runner", 6)); scene.Pile["plank"] = 60; scene.Belts.RemoveAt(1); scene.Rocks.Add((new Vec2(-60, -17), new Vec2(-2, -15))); scene.Rocks.Add((new Vec2(6, -17), new Vec2(60, -15)));
                    for (int i = 0; i < scene.Walls.Count; i++) scene.Walls[i] = (scene.Walls[i].a, scene.Walls[i].b, "palisade");
                    scene.Options = new SimOptions { HeroDoesNotAttack = true };
                    var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (_, c) => c == "need:rebuild" ? 1 : 0 });
                    void Go() { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                    for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) Go();
                    for (int t = 0; t < 40; t++) Go();
                    if (fall) for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s) && sim.World.Walls.items[s].From.y < -10) sim.World.Walls.items[s].Hp = 0;
                    if (!fall) for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) { sim.World.Walls.items[s].MaxHp = 1e6f; sim.World.Walls.items[s].Hp = 1e6f; }
                    for (int t = 0; t < 60 * 20; t++) Go();
                    line = bot.Nights.Count > 0 ? bot.Nights[0] : null; if (line == null) return "no night";
                    return $"lost {line.WallsLost}, open {line.RoadOpen} s (road clear {line.RoadClear}), let in {line.LetIn}, put back {line.PutBack}, price {string.Join(" ", line.LostPrice.Select(k => k.Value + " " + k.Key))} = {line.LostWood:0} wood";
                }
                string broken = Play(true, out var a), whole = Play(false, out var b); string got = $"broken: {broken}; whole: {whole}"; Console.WriteLine("     walls: " + got);
                return a != null && b != null && a.WallsLost > 0 && a.RoadOpen >= 30 && a.RoadClear >= 30 && a.LetIn >= 3 && a.LetIn <= 6 && a.LostWood > 0 && b.WallsLost == 0 && b.RoadOpen == 0 && b.RoadClear == 0 && b.LetIn == 0 && b.PutBack == 0 && b.LostWood == 0 ? null : got;
            }),
            // The same record's count of pieces put back: three pieces fall at night, the day after the need puts them up again; counted once, none after dusk.
            ("night wall-pieces-put-back", set =>
            {
                var scene = FullLine(600); scene.Pile["plank"] = 100; scene.Night1.Add(("runner", 2)); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (_, c) => c == "need:rebuild" ? 1 : 0 });
                void Go() { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) Go();
                for (int t = 0; t < 40; t++) Go();
                int fell = 0; for (int s = 0; s < sim.World.Walls.High && fell < 2; s++) if (sim.World.Walls.IsAlive(s)) { sim.World.Walls.items[s].Hp = 0; fell++; }
                for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase == Phase.Night; t++) Go();
                int atDawn = bot.Nights.Count > 0 ? bot.Nights[0].PutBack : -1;
                for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) Go();
                string got = bot.Nights.Count == 0 ? "no night" : $"fell {fell}, lost {bot.Nights[0].WallsLost}, back at dawn {atDawn}, by dusk {bot.Nights[0].PutBack}, ruins left {sim.World.Ruins.Count}"; Console.WriteLine("     walls: " + got);
                return bot.Nights.Count > 0 && bot.Nights[0].WallsLost == 2 && bot.Nights[0].PutBack == 2 && sim.World.Ruins.Count == 0 ? null : got;
            }),
            // Card wall-facts, 26 Nov (the reward draft's wall terms): the wall life on the weakest road counts whole lines only. One palisade line across the
            // lane: a monster breaks one piece, so the life is its weakest piece's; a second whole line behind it doubles that; the same line with a gap
            // beside it reads 0 and every piece of it closes nothing; walls of twice the life hold tonight's wave twice as long.
            ("night wall-facts-road-life-and-hold", set =>
            {
                (float life, float hold, float useless, float weakest, int pieces) At(bool gap, bool second, float times)
                {
                    var scene = Scene.Start(400); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower"); scene.Night1.Add(("runner", 6)); scene.Belts.RemoveAt(1);
                    scene.Rocks.Add((new Vec2(-60, -17), new Vec2(-2, -15))); if (!gap) scene.Rocks.Add((new Vec2(6, -17), new Vec2(60, -15)));
                    for (int i = 0; i < scene.Walls.Count; i++) scene.Walls[i] = (scene.Walls[i].a, scene.Walls[i].b, "palisade");
                    if (second) scene.Walls.Add((new Vec2(-2, -15), new Vec2(6, -15), "palisade"));
                    var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (_, c) => 0 });
                    for (int t = 0; t < 10 * 20; t++) { bot.Step(); sim.Tick(); }
                    var w = sim.World; float weakest = float.MaxValue; int pieces = 0;
                    for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) { w.Walls.items[s].MaxHp *= times; w.Walls.items[s].Hp = w.Walls.items[s].MaxHp; weakest = Math.Min(weakest, w.Walls.items[s].Hp); pieces++; }
                    for (int t = 0; t < 3 * 20; t++) { bot.Step(); sim.Tick(); }
                    var f = bot.FactsFresh().ToDictionary(x => x.Name, x => x.Value);
                    return (f["walls:road:life"], f["walls:hold:seconds"], f["walls:useless"], weakest, pieces);
                }
                var one = At(false, false, 1); var two = At(false, true, 1); var gap = At(true, false, 1); var tough = At(false, false, 2);
                string got = $"one line: life {one.life:0} (weakest piece {one.weakest:0}), hold {one.hold:0.0} s, useless {one.useless}; two lines: life {two.life:0}; gap: life {gap.life:0}, hold {gap.hold:0.0}, useless {gap.useless} of {gap.pieces}; twice the life: hold {tough.hold:0.0} s";
                Console.WriteLine("     wall facts: " + got);
                return Math.Abs(one.life - one.weakest) < 0.5f && one.life > 0 && one.hold > 0 && one.hold < 999 && one.useless == 0 && Math.Abs(two.life - 2 * one.life) < 0.5f
                    && gap.life == 0 && gap.hold == 0 && gap.useless == gap.pieces && gap.pieces > 0 && Math.Abs(tough.hold - 2 * one.hold) < 0.01f * one.hold ? null : got;
            }),
            // Card wall-facts, 26 Nov: the night's wall facts. Runners at a palisade line across the lane, a tower inside. Broken: every piece and the tower
            // fall as night begins; the way stands open, the runners let in are charged what a runner does in a second each, and the tower's price is
            // what the rules say it cost. Whole: nothing open, nobody let in, nothing lost. Never walled: the way is open although no wall ever stood
            // there (the older RoadOpen reads 0), and the runners that reach the fire are let in with no piece fallen.
            ("night wall-facts-let-in-open-towers-lost", set =>
            {
                string Play(string how, out PlanBot.NightLine? line, out Dictionary<string, int> worth, out float runner)
                {
                    var scene = Scene.Start(400); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower"); scene.Buildings.Add(("arrow_tower", new Vec2(10, -6), 0)); scene.Night1.Add(("runner", 6)); scene.Pile["plank"] = 60; scene.Belts.RemoveAt(1);
                    scene.Rocks.Add((new Vec2(-60, -17), new Vec2(-2, -15))); scene.Rocks.Add((new Vec2(6, -17), new Vec2(60, -15)));
                    for (int i = 0; i < scene.Walls.Count; i++) scene.Walls[i] = (scene.Walls[i].a, scene.Walls[i].b, "palisade");
                    if (how == "never") { scene.Walls.Clear(); scene.Buildings.RemoveAll(x => x.kind == "arrow_tower"); }
                    scene.Options = new SimOptions { HeroDoesNotAttack = true };
                    var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (_, c) => 0 });
                    runner = PlanBot.InsideDamageASecond(sim.Content.Tables.Enemies[sim.Content.Tables.Enemies.FindIndex(k => k.Name == "runner")]);
                    void Go() { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                    for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) Go();
                    for (int t = 0; t < 40; t++) Go();
                    var w = sim.World; worth = new Dictionary<string, int>();
                    if (how == "broken")
                    {
                        for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = 0;
                        for (int s = 0; s < w.Buildings.High; s++)
                            if (w.Buildings.IsAlive(s) && sim.State.IsTower(w.Buildings.items[s]))
                            {
                                var c = w.Worth(w.Buildings.items[s]);
                                for (int i = 0; i < c.Items.Length; i++) worth[sim.Content.Tables.Items[c.Items[i]]] = worth.GetValueOrDefault(sim.Content.Tables.Items[c.Items[i]]) + (int)Math.Ceiling(c.Counts[i]);
                                w.Buildings.items[s].Hp = 0;
                            }
                    }
                    if (how == "whole") for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) { w.Walls.items[s].MaxHp = 1e6f; w.Walls.items[s].Hp = 1e6f; }
                    for (int t = 0; t < 90 * 20 && sim.State.Clock.Phase == Phase.Night; t++) Go();
                    line = bot.Nights.Count > 0 ? bot.Nights[0] : null; if (line == null) return how + ": no night";
                    return $"{how}: open {line.Open} s (older RoadOpen {line.RoadOpen}), let in {line.LetIn} over pieces, damage {line.LetInDamage:0.#} a second, towers lost {string.Join(" ", line.TowersLost.Select(k => k.Value + " " + k.Key))} = {line.TowersLostPrice:0}";
                }
                string b = Play("broken", out var broken, out var paid, out float runner), wh = Play("whole", out var whole, out _, out _), nv = Play("never", out var never, out _, out _);
                string got = $"{b} (paid {string.Join(" ", paid.Select(k => k.Value + " " + k.Key))}); {wh}; {nv}; a runner {runner:0.#} a second"; Console.WriteLine("     wall facts: " + got);
                bool Steps(float x) => x > 0 && Math.Abs(x / runner - Math.Round(x / runner)) < 0.01f;
                return broken != null && whole != null && never != null && runner > 0
                    && broken.Open >= 30 && broken.LetIn > 0 && Steps(broken.LetInDamage) && broken.LetInDamage >= broken.LetIn * runner - 0.01f
                    && paid.Count > 0 && paid.All(k => broken.TowersLost.GetValueOrDefault(k.Key) == k.Value) && broken.TowersLost.Count == paid.Count && broken.TowersLostPrice > 0
                    && whole.Open == 0 && whole.LetInDamage == 0 && whole.TowersLostPrice == 0
                    && never.Open >= 30 && never.RoadOpen == 0 && never.LetIn == 0 && Steps(never.LetInDamage) ? null : got;
            }),
        };
    }
}
