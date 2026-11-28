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
    /// The bot tests of aim, fire, lines, gate: what the towers shoot and where the line opens.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] AimTests =
        {
            // Stone against fire (his order of 24 Nov): what the night's fire can burn against what stands on the road, from the rows. A stone wall takes
            // the breath's stone share, so the same line in stone covers more; no fire: covered. A way round the wall: not closed.
            ("fire the-road-in-wood-and-in-stone", set =>
            {
                Dictionary<string, float> Of(string kind, int drakes, bool wide = true)
                {
                    var s = Scene.Start(300); s.Walls.Clear();
                    s.Walls.Add((new Vec2(-2, -16), new Vec2(6, -16), kind));
                    if (drakes > 0) s.Night1.Add(("bone_drakeling", drakes)); else s.Night1.Add(("runner", 5));
                    var sim = s.Make(set); for (int t = 0; t < 40; t++) sim.Tick();
                    return new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }).Facts().ToDictionary(x => x.Name, x => x.Value);
                }
                var wood = Of("palisade", 3); var stone = Of("stone", 3); var none = Of("palisade", 0); var plank = Of("plank", 3);
                string Show(Dictionary<string, float> f) => $"need {f["fire:tonight:need"]:0} have {f["fire:tonight:have"]:0} share {f["fire:tonight:share"]:0.00} stone walls {f["fire:tonight:stone-walls"]:0.00} towers {f["fire:tonight:stone-towers"]:0.00}, pieces wood {f["walls:road:wood"]} stone {f["walls:road:stone"]} closed {f["walls:road:closed"]}";
                string got = $"wood: {Show(wood)}; stone: {Show(stone)}; no fire: {Show(none)}"; Console.WriteLine("     fire: " + got);
                return wood["fire:tonight:need"] > 0 && stone["fire:tonight:have"] > wood["fire:tonight:have"] && wood["fire:tonight:stone-walls"] == 0 && stone["fire:tonight:stone-walls"] == 1
                    && wood["walls:road:wood"] > 0 && wood["walls:road:stone"] == 0 && stone["walls:road:stone"] > 0 && plank["walls:road:plank"] > 0 && plank["walls:road:wood"] == 0 && plank["fire:tonight:stone-walls"] == 0 && none["fire:tonight:share"] == 1 && none["fire:tonight:need"] == 0 ? null : got;
            }),
            // FTT-193 (26 Nov): rules 128 let a junction stand on a sloped tile and the bot branched from the abbey's sloped start belt first. Its
            // junctions stay on the flat.
            ("lines no-junction-on-a-slope", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                var before = Standing(sim, CommandLog.Junction).Select(j => j.id).ToHashSet();
                for (int t = 0; t < 240 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Day; t++) { bot.Step(); sim.Tick(); }
                var grid = sim.World.Grid;
                var made = Standing(sim, CommandLog.Junction).Where(j => !before.Contains(j.id)).ToList();
                var sloped = made.Where(j => grid.Sloped(grid.CellOf(j.at))).ToList();
                string got = $"{made.Count} new junctions, {sloped.Count} on a slope: {At(sloped)}"; Console.WriteLine("     " + got);
                return made.Count > 0 && sloped.Count == 0 ? null : got;
            }),
            // FTT-200 (26 Nov, seeds 109 and 128 together, dusk 3): a camp's belt to its line ran past a mine, the mine put stone on it, and the goods
            // watch took seven arrow towers down. A belt the bot lays that would open a way for goods a tower cannot take is not laid.
            ("lines no-belt-past-a-mine-onto-a-tower-line", set =>
            {
                var scene = FullLine(300);
                scene.Grove(new Vec2(-24, -18), 3); scene.Buildings.Add(("lumber_camp", new Vec2(-19, -14), 0));
                scene.Quarries.Add(new Vec2(-12, -12)); scene.Buildings.Add(("mine", new Vec2(-12, -12), 0));
                var sim = scene.Make(set); var seen = new PlanBot.WrongGoods();
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                int towers = Standing(sim, "arrow_tower").Count(), routes = 0;
                for (int t = 0; t < 90 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); seen.Observe(sim); if (t % 20 == 0 && PlanBot.WrongRoutes(sim).Count > 0) routes++; }
                var joins = bot.Log.Where(l => l.StartsWith("[belts]") || l.StartsWith("[red]")).Select(l => l.Substring(0, Math.Min(140, l.Length))).ToList();
                string got = $"towers {towers} to {Standing(sim, "arrow_tower").Count()}, a wrong route stood {routes} s, wrong goods {string.Join(" ", seen.Entered)}; " + string.Join("; ", joins.Take(5));
                Console.WriteLine("     " + got);
                return routes == 0 && Standing(sim, "arrow_tower").Count() == towers && seen.Entered.Count == 0 ? null : got;
            }),
            // The learner's ask (24 Nov): the stone share of the towers counts only those whose row has a step that does not burn, so arrow towers do not
            // hold it under 1; the numbers behind it are facts too.
            ("fire towers-that-can-be-stone", set =>
            {
                Dictionary<string, float> Of(string? extra)
                {
                    var s = Scene.Start(300); s.Night1.Add(("bone_drakeling", 3)); if (extra != null) s.Buildings.Add((extra, new Vec2(-3, -8), 0));
                    var sim = s.Make(set); for (int t = 0; t < 40; t++) sim.Tick();
                    return new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }).Facts().ToDictionary(x => x.Name, x => x.Value);
                }
                var arrows = Of(null); var volley = Of("volley_tower");
                string got = $"arrow towers alone: share {arrows["fire:tonight:stone-towers"]:0.00} of {arrows["fire:road:towers"]}; with a volley tower: {volley["fire:tonight:stone-towers"]:0.00} of {volley["fire:road:towers"]}, stone {volley["fire:road:stone-towers"]}";
                Console.WriteLine("     fire: " + got);
                // 26 Nov (FTT-168): since the upgrade ladders (25 Nov) every tower row has a stone step, the arrow tower too, so the map's arrow tower counts:
                // one tower, none stone, share 0; with a volley tower two. The rows decide which count, the test reads them.
                var T = Scene.Start(300).Make(set).Content.Tables; bool arrowCan = T.Buildings[T.FindBuilding("arrow_tower")].Tiers?.Any(t => t.Material != Materials.Wood) == true;
                int alone = arrowCan ? 1 : 0;
                return arrows["fire:road:towers"] == alone && arrows["fire:tonight:stone-towers"] == (alone == 0 ? 1 : 0) && volley["fire:road:towers"] == alone + 1 && volley["fire:road:stone-towers"] == 0 && volley["fire:tonight:stone-towers"] == 0 ? null : got;
            }),
            // His picks (24 Nov): the ballista shoots the strongest first, the arrow tower the archers, the volley tower the lowest life; the map's own
            // towers too. Each with a strong one, an archer and a weak one in reach takes its pick.
            ("aim every-tower-takes-his-pick", set =>
            {
                var scene = FullLine(0); scene.Buildings.Add(("volley_tower", new Vec2(1, -9), 0)); scene.Buildings.Add(("ballista_mast", new Vec2(1, -12), 0)); scene.Walls.Clear();
                var sim = scene.Make(set); var T = sim.Content.Tables; int wood = T.Items.Find("wood");
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 10 * 20; t++) { bot.Step(); sim.Tick(); }
                var got = new Dictionary<string, HashSet<string>>(); string want(string k) => k == "ballista_mast" ? "strongest" : k == "arrow_tower" ? "ranged" : "lowest_hp";
                var said = bot.Log.Where(l => l.StartsWith("[aim]")).ToList();
                Console.WriteLine("     " + string.Join(" | ", said));
                var wrong = new[] { "arrow_tower", "volley_tower", "ballista_mast" }.Where(k => !said.Any(l => l.Contains(k.Replace('_', ' ') + " at") && l.Contains("shoots " + want(k) + " first"))).ToList();
                return wrong.Count == 0 && said.Count(l => l.Contains("arrow tower at")) == 2 ? null : "without his pick: " + string.Join(", ", wrong) + "; " + string.Join(" | ", said);
            }),
            // His order, 24 Nov: per tower kind the brain chooses what it shoots first, from his picks; with nothing scored above zero his pick stands, a
            // choice scored highest is set on every tower of that kind at night, and back to his pick by day.
            ("aim the-brain-chooses-per-kind", set =>
            {
                (List<string> night, List<string> day, HashSet<string> asked) Of(string? choose)
                {
                    var scene = FullLine(0); scene.Night1.Add(("runner", 12));
                    var sim = scene.Make(set); var asked = new HashSet<string>(); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (b, c) => { if (c.StartsWith("aim:")) asked.Add(c); return c == choose ? 1 : c.StartsWith("aim:") ? -1 : 0; } });
                    List<string> Now() => Enumerable.Range(0, sim.State.Buildings.High).Where(s => sim.State.Buildings.IsAlive(s) && sim.State.IsTower(sim.State.Buildings.Items[s])).Select(s => sim.FocusOf(sim.State.Buildings.Items[s].Id) ?? "none").ToList();
                    for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                    for (int t = 0; t < 10 * 20; t++) { bot.Step(); sim.Tick(); }
                    var night = Now();
                    for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase == Phase.Night; t++) { bot.Step(); sim.Tick(); }
                    for (int t = 0; t < 10 * 20; t++) { bot.Step(); sim.Tick(); }
                    return (night, Now(), asked);
                }
                var none = Of(null); var pick = Of("aim:arrow_tower:furthest");
                string got = $"nothing chosen: night {string.Join(",", none.night)}, day {string.Join(",", none.day)}; furthest chosen: night {string.Join(",", pick.night)}, day {string.Join(",", pick.day)}; asked {none.asked.Count}: {string.Join(" ", none.asked.Take(3))}"; Console.WriteLine("     " + got);
                return none.night.All(x => x == "ranged") && pick.night.All(x => x == "furthest") && pick.day.All(x => x == "ranged") && none.asked.All(x => x.StartsWith("aim:arrow_tower:")) && none.asked.Count == Sim.FocusWords.Length ? null : got;
            }),
            // His "maybe make the creation of the gate automatic" (the hero stuck at a closed wall): a line of plain pieces closes the road and nobody laid a
            // gate. With no planks the fact says one is missing; as soon as the pile pays, it has one, and the fact reads 0.
            ("gate every-closed-line-has-one", set =>
            {
                (int gates, float missing, string log) Of(int planks)
                {
                    var scene = FullLine(100); scene.Pile["plank"] = planks; scene.Walls.Clear(); scene.Walls.Add((new Vec2(-2, -16), new Vec2(6, -16), "palisade"));
                    var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }); var T = sim.Content.Tables;
                    for (int t = 0; t < 30 * 20; t++) { bot.Step(); sim.Tick(); }
                    int n = 0; for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s) && T.Walls[sim.World.Walls.items[s].Kind].FixedLength > 0) n++;
                    return (n, bot.Facts().First(f => f.Name == "walls:gate-missing").Value, string.Join(" | ", bot.Log.Where(l => l.StartsWith("[gate]")).Concat(bot.Skipped.Where(l => l.Contains("gate:")).TakeLast(1))));
                }
                var poor = Of(0); var rich = Of(20);
                string got = $"no planks: {poor.gates} gates, missing {poor.missing} ({poor.log}); planks: {rich.gates} gates, missing {rich.missing} ({rich.log})";
                Console.WriteLine("     " + got);
                return poor.gates == 0 && poor.missing == 1 && rich.gates > 0 && rich.missing == 0 ? null : got;
            }),
        };
    }
}
