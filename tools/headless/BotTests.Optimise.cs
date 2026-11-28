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
    /// The bot tests of optimise: the planner that orders the build.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] OptimiseTests =
        {
            // His "it goes from a tree to the turret but does nothing besides taking space": a belt no maker feeds is taken back, the fed ones stay.
            ("optimise takes-back-a-belt-nothing-feeds", set =>
            {
                int Pieces(Sim x) { int n = 0; for (int s = 0; s < x.World.BeltPieces.High; s++) if (x.World.BeltPieces.IsAlive(s)) n++; return n; }
                // one dead belt of the map's own (it stays) and one laid in the game (it goes)
                var scene = OpenLine(200); scene.Belts.Add(new List<Vec2> { new Vec2(-12.5f, -14.5f), new Vec2(-12.5f, -18.5f) });
                var sim = scene.Make(set); int before = Pieces(sim);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 10 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var r = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-9.5f, -8.5f), new Vec2(-9.5f, -14.5f) })); if (!r.Ok) return "the dead belt: " + r.Reason;
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (Pieces(sim) <= before) return "the dead belt was never laid";
                for (int t = 0; t < 110 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int now = Pieces(sim);
                return now == before ? null : $"{now} belt tiles, {before} at the start; " + string.Join("; ", bot.Log.TakeLast(3));
            }),
            // Guard trail, stage 2: a branch from (-4.5,-15.5) was laid on through the start tower; the 6 tiles past it were fed by nothing.
            ("optimise never-lays-a-belt-nothing-feeds", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 600, ["plank"] = 30 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); var fed = new HashSet<int>(); var js = new List<int>(); var cells = new List<int>();
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:supply" ? 3 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 20 != 0) continue;
                    fed.Clear();
                    for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.Content.Tables.Buildings[sim.World.Buildings.items[s].Kind].Role == BuildingRole.Extractor) { sim.World.OutputNetwork(sim.World.Buildings.items[s].Id, js, cells); fed.UnionWith(cells); }
                    for (int s = 0; s < sim.World.BeltPieces.High; s++)
                        if (sim.World.BeltPieces.IsAlive(s) && !sim.World.Pinned(sim.World.BeltPieces.items[s].Cell) && !fed.Contains(sim.World.BeltPieces.items[s].Cell)) return $"at {t / 20} s a belt tile at ({sim.World.BeltPieces.items[s].Pos.x:0.#},{sim.World.BeltPieces.items[s].Pos.y:0.#}) nothing feeds; " + string.Join("; ", bot.Log.Where(l => l.Contains("lengthens")).TakeLast(2));
                }
                return null;
            }),
            // Fight session: the abbey's start line, its end tile carrying a junction: the line still grows toward where a wall holds the monsters.
            ("optimise line-grows-from-a-standing-junction", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 3000 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (b, c) => 0 }); bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var j = sim.Apply(new PlaceBuilding("belt_junction", new Vec2(-4.5f, -15.5f), 0)); if (!j.Ok) return "junction: " + j.Reason;
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (!bot.GrowLine(new Vec2(2.5f, -18))) return "did not grow: " + string.Join("; ", bot.Skipped.TakeLast(4));
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var far = PlanBot.LinesOf(sim).SelectMany(l => l.Cells).Select(c => sim.World.Grid.CellCentre(c)).Where(c => Vec2.Dist(c, new Vec2(2.5f, -18)) <= 16 && c.y < -12 && !(Math.Abs(c.x + 4.5f) < 0.6f)).ToList();
                return far.Count >= 3 ? null : $"{far.Count} new tiles near the wall: " + string.Join("; ", bot.Log.TakeLast(3));
            }),
            // His planks rule: the count reads a plank branch that ends at a tower; the branch is cleared, the log says why.
            ("optimise wrong-goods-cleared", set =>
            {
                var scene = FullLine(300);
                scene.Grove(new Vec2(24, 8), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(23, 5), 0));
                scene.Buildings.Add(("sawmill", RefinerUnder(set, "sawmill", new Vec2(16.5f, 2.5f)), 0));   // FTT-397: one belt wide, its entry under the wood belt (rules 150)
                scene.Belts.Add(new List<Vec2> { new Vec2(21.5f, 4.5f), new Vec2(16.5f, 4.5f), new Vec2(16.5f, 2.5f) });
                var sim = scene.Make(set); var w = sim.World; int plank = sim.Content.Tables.Items.Find("plank");
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 9999, Scorer = (_, _) => 0 });
                var seen = new PlanBot.WrongGoods(); int routes = 0; bool laid = false;
                for (int t = 0; t < 170 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick(); seen.Observe(sim);
                    // as a player would: after 10 s a tower at the end of the sawmill's belt
                    if (!laid && t > 10 * SimTime.TicksPerSecond) { laid = true; var a = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(17, -6), 0)); var r = sim.Apply(new PlaceBelt(new List<Vec2> { RefinerExit(set, "sawmill", new Vec2(16.5f, 2.5f)), new Vec2(16.5f, -4.5f) })); if (!a.Ok || !r.Ok) return $"the scene is wrong: {a.Reason} {r.Reason}"; }
                    routes = Math.Max(routes, PlanBot.WrongRoutes(sim).Count);
                }
                if (routes == 0) return "a sawmill's belt into a tower is no wrong route";
                if (PlanBot.WrongRoutes(sim).Count > 0) return $"{PlanBot.WrongRoutes(sim).Count} wrong routes still stand; " + string.Join("; ", bot.Log.TakeLast(3));
                return bot.Log.Any(l => l.StartsWith("[red]") && l.Contains("wrong item on its branch (plank)")) ? null : "the log does not say why";
            }),
            // Round 81 guard: the second sawmill waits at night while the towers take their wood; the red watch counted those seconds, laid it a second
            // and a third belt to the fire at dawn and took it down on day 4. A bot built sawmill dry through the night only keeps its place and its belts.
            ("optimise red-watch-leaves-a-mill-dry-by-night", set =>
            {
                var scene = OpenLine(2000); scene.Belts.RemoveAt(1); scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Trees.Clear();
                scene.Grove(new Vec2(-22, -7), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 20, Allow = new HashSet<string> { "lumber_camp", "sawmill", "arrow_tower" }, Scorer = (b, c) => c == "need:planks" && Acts(bot!, c) < 1 ? 1 : c == "need:income" && Acts(bot!, c) < 1 ? 2 : 0 });
                int belts = -1, dry = 0; bool night = false, dawn = false;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && !(dawn && sim.State.Clock.Phase == Phase.Day && t % 1200 == 0 && sim.TickCount > 280 * 20); t++)
                {
                    bot.Step(); bot.Credit.Observe(sim.Tick());
                    var mills = Standing(sim, "sawmill").ToList();
                    if (!dawn && sim.State.Clock.Phase != Phase.Day && mills.Count > 0)
                    {
                        // the towers take it all: the camps rest from dusk (a night with no monsters is 30 s)
                        if (!night) { night = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(c.id, true)); var js = new List<int>(); var cs = new List<int>(); sim.World.OutputNetwork(mills[0].id, js, cs); belts = cs.Count; }
                        if (sim.World.Buildings.TryResolve(mills[0].id, out int x) && sim.World.Buildings.items[x].Stall == StallReason.NoInput) dry++;
                    }
                    if (night && !dawn && sim.State.Clock.Phase == Phase.Day) { dawn = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(c.id, false)); }
                }
                // FTT-397: since rules 150 the one belt wide mill is fed from the wood already on its belt for 20 s of the 30 s night: dry 5 s is
                // enough to show the night left it dry (was 15)
                if (!night || dry < 5 * 20) return $"the scene is wrong: night {night}, dry {dry / 20} s of it";
                var left = Standing(sim, "sawmill").ToList(); string log = "; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]") || l.Contains("belted")).TakeLast(4));
                if (left.Count != 1) return "the sawmill was taken down" + log;
                var j2 = new List<int>(); var c2 = new List<int>(); sim.World.OutputNetwork(left[0].id, j2, c2);
                return c2.Count <= belts ? null : $"its belts went from {belts} to {c2.Count} tiles" + log;
            }),
            // ... and by day while a tower of its line is short of a full store: the sawmill waits its turn, it is not taken down.
            ("optimise red-watch-leaves-a-mill-while-towers-fill", set =>
            {
                var scene = OpenLine(2000); scene.Belts.RemoveAt(1); scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Trees.Clear();
                scene.Grove(new Vec2(-22, -7), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 15, Allow = new HashSet<string> { "sawmill" }, Scorer = (_, c) => c == "need:planks" ? 1 : 0 });
                bool cut = false; int dry = 0; string tower = "";
                for (int t = 0; t < 175 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    var mills = Standing(sim, "sawmill").ToList();
                    if (!cut && t > 60 * SimTime.TicksPerSecond && mills.Count == 1)
                    {
                        // a tower put up by the player beside the belt, and the camp rests: nothing for either
                        cut = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(c.id, true));
                        var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-13, -2), 0)); tower = $"{r.Ok} {r.Reason}";
                    }
                    if (cut && mills.Count == 1 && sim.World.Buildings.TryResolve(mills[0].id, out int x) && sim.World.Buildings.items[x].Stall == StallReason.NoInput) dry++;
                }
                string log = "; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]")).TakeLast(3));
                if (!cut) return "the scene is wrong: no sawmill was built; " + string.Join("; ", bot.Skipped.TakeLast(3));
                if (!Standing(sim, "sawmill").Any()) return $"the sawmill was taken down after {dry / 20} s dry while a tower of its line was not full (tower {tower})" + log;
                return dry < 40 * 20 ? $"the scene is wrong: the sawmill was dry {dry / 20} s only (tower {tower})" + log : null;
            }),
            // Round 90: front volleys stood empty for days, wrecked and rebuilt in turns; each wreck started the red watch's clock again. A tower with no line
            // that is wrecked and put back while it counts is taken down in the time one that only stands would be.
            ("optimise red-watch-a-wreck-is-no-fresh-start", set =>
            {
                var scene = Scene.Start(400); var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 25, Allow = new HashSet<string> { "arrow_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 2 : c == "need:rebuild" ? 1 : 0 });
                bool cut = false; int cutAt = 0, wrecks = 0, gone = -1; int tower = 0;
                for (int t = 0; t < 178 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    var fresh = New(sim, "arrow_tower", StartTower);
                    if (!cut && fresh.Count > 0) { cut = true; cutAt = t; tower = fresh[0].id; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new Remove(c.id)); for (int p = 0; p < sim.World.BeltPieces.High; p++) if (sim.World.BeltPieces.IsAlive(p)) sim.Apply(new Remove(sim.World.BeltPieces.items[p].Id)); }
                    // every 30 s a blow wrecks it, the bot puts it back
                    if (cut && (t - cutAt) % (30 * SimTime.TicksPerSecond) == 15 * SimTime.TicksPerSecond && t > cutAt && sim.World.Buildings.TryResolve(tower, out int x) && !sim.World.Buildings.items[x].Wrecked) { sim.World.Buildings.items[x].Hp = 0; wrecks++; }
                    if (cut && gone < 0 && !sim.World.Buildings.TryResolve(tower, out _)) gone = t - cutAt;
                }
                if (!cut || wrecks < 2) return $"the scene is wrong: cut {cut}, {wrecks} blows";
                return gone >= 0 ? null : $"the red tower still stands after {wrecks} wrecks and rebuilds; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]") || l.StartsWith("[rebuild]")).TakeLast(4));
            }),
            // Wood probe, round 90, day and night 5: a plain junction laid by the routed growth sent half of 56 wood a minute into the fire while 5 of 7 towers
            // on its branch were not full, 3 empty. The branch is fed first: while a tower at its end is hungry the pile gets next to nothing.
            ("optimise grown-branch-is-fed-first", set =>
            {
                var scene = OpenLine(300); scene.Pile["plank"] = 10; scene.Belts.RemoveAt(1); scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Trees.Clear();
                scene.Grove(new Vec2(-22, -7), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set); var w = sim.World; var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                void Play(float sec, int tower = 0) { for (int t = 0; t < sec * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); if (tower != 0 && w.Buildings.TryResolve(tower, out int x) && !w.Buildings.items[x].Rising) { ref var b = ref w.Buildings.items[x]; if (b.Shots != null) Array.Clear(b.Shots, 0, b.Shots.Length); if (b.Stock != null) Array.Clear(b.Stock, 0, b.Stock.Length); } } }
                Play(8); var before = new HashSet<int>(PlanBot.LinesOf(sim).SelectMany(l => l.Cells));
                if (!bot.GrowRouted(new Vec2(-10, -20))) return "did not grow: " + string.Join("; ", bot.Skipped.TakeLast(3));
                Play(30); var fresh = PlanBot.LinesOf(sim).SelectMany(l => l.Cells).Where(c => !before.Contains(c)).ToList();
                if (fresh.Count < 3) return $"the scene is wrong: {fresh.Count} new tiles";
                // a tower the player puts where the branch runs out, always hungry (its shots are taken each tick); a plank is there for the overflow
                int tower = 0; Vec2 end = default;
                foreach (int c in fresh)
                {
                    if (w.BeltOn(c) < 0) continue;
                    int n = w.Neighbour(c, w.BeltPieces.items[w.BeltOn(c)].Out); if (n < 0 || !w.TileEmpty(n)) continue;
                    end = w.Grid.CellCentre(n);
                    foreach (var off in new[] { new Vec2(0.5f, 0.5f), new Vec2(-0.5f, 0.5f), new Vec2(0.5f, -0.5f), new Vec2(-0.5f, -0.5f) })
                        if (tower == 0 && sim.Apply(new PlaceBuilding("arrow_tower", end + off, 0)).Ok) { Play(20); tower = Standing(sim, "arrow_tower").Select(x => x.id).FirstOrDefault(); }
                }
                if (tower == 0) return $"the scene is wrong: no tower at the branch's end ({end.x},{end.y})";
                Play(40, tower); if (Hungry(sim, tower) is var h && w.LightOfId(tower, out var lw) == BuildingLight.Red && lw == LightReason.NoBelt) return "the scene is wrong: the tower has no belt"; int pile = sim.State.PileByItem[sim.State.ItemIndex("wood")]; Play(40, tower); int gained = sim.State.PileByItem[sim.State.ItemIndex("wood")] - pile;
                return gained <= 6 ? null : $"the pile got {gained} wood in 40 s (the camp makes about 40) while the tower at the branch's end is hungry; " + string.Join("; ", bot.Log.Where(l => l.Contains("lengthens")).TakeLast(1));
            }),
            // His "if a tower or smtg is red for too long. It should be removed": a tower whose only line has gone goes red, is taken down, the log
            // says why; the map's own tower and a fed one stay.
            ("optimise red-tower-taken-down", set =>
            {
                var sim = Scene.Start(200).Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 20, Allow = new HashSet<string> { "arrow_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                bool cut = false; float redFact = 0;
                for (int t = 0; t < 160 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    if (!cut && New(sim, "arrow_tower", StartTower).Count > 0) { cut = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new Remove(c.id)); for (int p = 0; p < sim.World.BeltPieces.High; p++) if (sim.World.BeltPieces.IsAlive(p)) sim.Apply(new Remove(sim.World.BeltPieces.items[p].Id)); }
                    if (t % 20 == 0) redFact = Math.Max(redFact, bot.FactsFresh().First(f => f.Name == "built:red").Value);
                }
                if (!cut) return "no tower was built: " + string.Join("; ", bot.Skipped.TakeLast(3));
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count > 0) return $"the red tower still stands at {At(fresh)} (built:red up to {redFact:0}); " + string.Join("; ", bot.Log.TakeLast(3));
                if (!Standing(sim, "arrow_tower").Any(t => Vec2.Dist(t.at, StartTower) < 1)) return "the map's own tower was taken down";
                if (redFact < 1) return "built:red never read 1";
                return bot.Log.Any(l => l.StartsWith("[red]") && l.Contains("taken down") && l.Contains("no wood")) ? null : "the log does not say why: " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]")));
            }),
            ("optimise red-watch-leaves-a-working-base", set =>
            {
                var (sim, bot) = PlayNeeds(set, Scene.Start(300), (b, c) => c == "need:damage" && Acts(b, c) < 1 ? 2 : c == "need:income" ? 1 : 0, 170);
                return bot.Log.Any(l => l.StartsWith("[red]") && l.Contains("taken down")) ? string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]"))) : null;
            }),
            // His "1 belt per use case won't do ... merge them" (the brown spaghetti of where-towers-abbey.png): two new camps near the start camp's belt
            // join it, so the base has one belt network, not a belt per camp.
            ("optimise camps-join-one-belt", set =>
            {
                var scene = Scene.Start(200);
                scene.Grove(new Vec2(-16, 6), 3); scene.Buildings.Add(("lumber_camp", new Vec2(-12, 9), 0));
                scene.Grove(new Vec2(-16, -14), 3); scene.Buildings.Add(("lumber_camp", new Vec2(-12, -11), 0));
                var (sim, bot) = PlayNeeds(set, scene, (_, _) => 0, 120);
                var lines = PlanBot.LinesOf(sim);
                var camps = Standing(sim, "lumber_camp").ToList();
                var lone = camps.Where(c => !lines.Any(l => l.Makers.Contains(c.id) && l.Makers.Count > 1)).ToList();
                return lone.Count == 0 ? null : $"{lines.Count} belt networks for {camps.Count} camps; camps on a belt of their own: {At(lone)}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[belts]")).Take(3));
            }),
            // His "the optimisation one always kicking in and not depending on priority": with every need at 0, a camp with no belt still gets one.
            ("optimise belts-with-every-need-off", set =>
            {
                var scene = Scene.Start(100);
                scene.Belts.RemoveAt(0);
                var (sim, bot) = PlayNeeds(set, scene, (_, _) => 0, 60);
                var camp = Standing(sim, "lumber_camp").First();
                var (js, cs) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(camp.id, js, cs);
                return cs.Count > 0 || js.Count > 0 ? null : "the start camp is still without a belt: " + string.Join("; ", bot.Log.TakeLast(3));
            }),
        };
    }
}
