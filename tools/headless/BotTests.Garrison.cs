#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 27 Nov, FTT-340: the bot and the barracks and fish. Inputs read from the rules' own counts, each action turned into a game command the
    /// rules take, the night's garrison measures the reward reads, and his case: raiders come for a stock beside a barracks, the bot sets its
    /// garrison and feeds it fish, and the soldiers kill the raiders.
    /// </summary>
    public static partial class BotTests
    {
        static readonly Vec2 BarracksAt = new Vec2(10, -6), PondAt = new Vec2(16, 4), StoreAt = new Vec2(9, 3);

        /// <summary>The start scene with a barracks beside the road, a storehouse and a pond, planks to spend.</summary>
        static Scene GarrisonScene(int wood, bool barracks = true)
        {
            var s = Scene.Start(wood);
            if (barracks) s.Buildings.Add(("barracks", BarracksAt, 0));
            s.Buildings.Add(("storehouse", StoreAt, 0));
            s.Ground.Add(("pond", PondAt));
            s.Pile["plank"] = 100;
            return s;
        }
        static int BarracksId(Sim sim) => Standing(sim, "barracks").Select(b => b.id).FirstOrDefault();
        static float Fact(PlanBot bot, string name) => bot.Facts().First(f => f.Name == name).Value;
        /// <summary>Steps the bot and the game, the night's record fed (bot.Credit.Observe), until done says yes or the seconds run out.</summary>
        static void Run(Sim sim, PlanBot bot, int seconds, Func<bool>? done = null)
        {
            for (int t = 0; t < seconds * SimTime.TicksPerSecond && sim.Outcome == Outcome.Running && !(done?.Invoke() ?? false); t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
        }

        /// <summary>His case: 6 hoard rats on night 1 come for the stock (40 wood in the storehouse) beside the barracks, no tower, the hero out of the fight; plays to day 2 with this scorer (bot, unused, need). Counts the rats' blows and bites (StockEaten) on any building of ours, the fire's included.</summary>
        static (PlanBot.NightLine? night, int stockHits) RaidNight(ContentSet set, Func<PlanBot, int, string, double> score)
        {
            var scene = GarrisonScene(400); scene.Night1.Add(("hoard_rat", 6));
            scene.Buildings.RemoveAll(x => x.kind == "arrow_tower");   // the soldiers alone: the start tower shot every rat before it reached anything
            scene.Options = new SimOptions { HeroDoesNotAttack = true };
            var sim = scene.Make(set);
            // the stock they come for: 40 wood in the storehouse beside the barracks (an empty one sends them on to the camps)
            var w0 = sim.World; int wood = sim.Content.Tables.Items.Find("wood");
            foreach (var (sid, _) in Standing(sim, "storehouse").ToList()) if (w0.Buildings.TryResolve(sid, out int ss)) w0.StoreMove(ref w0.Buildings.items[ss], wood, 40);
            PlanBot? bot = null;
            bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, c) => score(bot!, 0, c) });
            int stockHits = 0; var w = sim.World;
            for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.Outcome == Outcome.Running && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Day); t++)
            {
                bot.Step(); var ev = sim.Tick(); bot.Credit.Observe(ev);
                foreach (var e in ev) if ((e.Type == CoreEvents.EnemyStruck || e.Type == CoreEvents.StockEaten) && Ids.Kind(e.Other) == Ids.KindBuilding && w.Enemies.TryResolve(e.Id, out int es) && PlanBot.Raider(sim.Content.Tables.Enemies[w.Enemies.kind[es]])) stockHits++;
            }
            return (bot.Nights.FirstOrDefault(), stockHits);
        }

        static readonly (string Name, Func<ContentSet, string?> Run)[] GarrisonTests =
        {
            // Inputs: each garrison fact is the rules' own count, through the day (all inside) and the dusk (out, as many as fish feeds).
            ("facts garrison-read-from-the-rules", set =>
            {
                var sim = GarrisonScene(300).Make(set); var w = sim.World; int id = BarracksId(sim);
                if (id == 0) return "the scene is wrong: no barracks";
                var k = sim.Content.Tables.Buildings[w.Buildings.items[w.Buildings.TryResolve(id, out int bs) ? bs : 0].Kind];
                (w.garrisonInside ??= new Dictionary<int, int[]>())[id] = new[] { 3, 2, 0 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                int sawOut = 0, checks = 0;
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++)
                {
                    if (t % SimTime.TicksPerSecond == 0) (w.fedTicks ??= new Dictionary<int, int[]>())[id] = Enumerable.Repeat(sim.TickCount, 4).ToArray();   // 4 fish this minute
                    bot.Step(); sim.Tick();
                    if (t % (2 * SimTime.TicksPerSecond) != 0) continue;
                    checks++;
                    for (int r = 0; r < k.Recipes.Length; r++)
                    {
                        string u = sim.Content.Tables.Units[k.Recipes[r].UnitKind].Name; int inside = w.GarrisonInside(id, r), outside = w.GarrisonAlive(id, k.Recipes[r].UnitKind) - inside;
                        if (Fact(bot, $"garrison:1:{u}:in") != inside || Fact(bot, $"garrison:1:{u}:out") != outside) return $"{u} at {sim.State.Clock.Phase}: facts in {Fact(bot, $"garrison:1:{u}:in")} out {Fact(bot, $"garrison:1:{u}:out")}, rules {inside} and {outside}";
                        sawOut = Math.Max(sawOut, outside);
                    }
                    int fish = w.FedCount(id), wanted = Enumerable.Range(0, k.Recipes.Length).Where(r => k.Recipes[r].FromLevel <= w.UnlockLevel).Sum(r => w.GarrisonWanted(id, r, k));
                    if (Fact(bot, "garrison:fish-minute") != fish || Fact(bot, "garrison:fed") != fish * k.SoldiersPerItem || Fact(bot, "garrison:wanted") != wanted)
                        return $"fish facts {Fact(bot, "garrison:fish-minute")}, fed {Fact(bot, "garrison:fed")}, wanted {Fact(bot, "garrison:wanted")}; rules {fish}, {fish * k.SoldiersPerItem}, {wanted}";
                }
                return sawOut > 0 ? null : $"no soldier ever out in {checks} checks (the dusk never came?)";
            }),
            // Inputs: the nearest raider's metres to a stock and to a wall, 99 with none alive.
            ("facts raider-distances", set =>
            {
                var scene = GarrisonScene(300); scene.Night1.Add(("hoard_rat", 4));
                var sim = scene.Make(set); var w = sim.World;
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                if (Fact(bot, "raider:stock") != 99 || Fact(bot, "raider:wall") != 99) return $"no raider yet but stock {Fact(bot, "raider:stock")}, wall {Fact(bot, "raider:wall")}";
                bool seen = false;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2; t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % SimTime.TicksPerSecond != 0) continue;
                    var rats = Enumerable.Range(0, w.Enemies.High).Where(s => w.Enemies.IsAlive(s) && w.Enemies.hp[s] > 0 && PlanBot.Raider(sim.Content.Tables.Enemies[w.Enemies.kind[s]])).Select(s => new Vec2(w.Enemies.x[s], w.Enemies.y[s])).ToList();
                    if (rats.Count == 0) continue;
                    var stocks = Standing(sim, "storehouse").Select(b => b.at).Append(sim.State.Hearthfire.Pos).ToList();
                    float want = Math.Min(99, rats.Min(r => stocks.Min(q => Vec2.Dist(r, q))));
                    if (Math.Abs(Fact(bot, "raider:stock") - want) > 0.01f) return $"raider:stock {Fact(bot, "raider:stock"):0.00}, nearest rat to a stock {want:0.00}";
                    if (Fact(bot, "raider:wall") >= 99) return "a rat alive and walls stand, but raider:wall is 99";
                    seen = true;
                }
                return seen ? null : "no rat ever came";
            }),
            // Action: need:barracks puts a barracks beside the stock the road comes nearest, 4 m or more off the road, both in its ring; legal.
            ("need:barracks beside-the-stock", set =>
            {
                var (sim, bot) = PlayNeeds(set, GarrisonScene(400, barracks: false), NeedTimes("need:barracks", 1), 90);
                var b = Standing(sim, "barracks").ToList();
                if (b.Count != 1) return $"{b.Count} barracks stand: " + string.Join("; ", bot.Skipped.Where(x => x.Contains("barracks")).Take(3));
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                float off = road.Min(r => Vec2.Dist(r, b[0].at));
                var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("barracks")]; float ring = k.AlertTiles * sim.World.Grid.CellSize;
                var stock = new[] { sim.State.Hearthfire.Pos, StoreAt }.OrderBy(q => road.Min(r => Vec2.Dist(q, r))).First();
                return off >= 4 && Vec2.Dist(b[0].at, stock) <= ring ? null : $"barracks at ({b[0].at.x:0},{b[0].at.y:0}): {off:0.0} m off the road, {Vec2.Dist(b[0].at, stock):0.0} m from the stock, ring {ring:0}";
            }),
            // Action: need:barracks then belts the soldiers' gear (wood) from the nearest camp; the barracks makes a soldier from it.
            ("need:barracks belts-the-gear", set =>
            {
                var (sim, bot) = PlayNeeds(set, GarrisonScene(400), NeedTimes("need:barracks", 1), 120);
                int id = BarracksId(sim); var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("barracks")];
                int made = Enumerable.Range(0, k.Recipes.Length).Sum(r => sim.World.GarrisonAlive(id, k.Recipes[r].UnitKind));
                return bot.Log.Any(l => l.StartsWith("[need:barracks]") && l.Contains("gear")) && made > 0 ? null : $"gear belt laid: {bot.Log.Any(l => l.Contains("gear"))}, soldiers made {made}; " + string.Join("; ", bot.Skipped.Take(3));
            }),
            // Action: need:garrison sets the wanted counts: tonight's raiders times soldiers per monster, in the list's order, through the rules' command.
            ("need:garrison wanted-for-tonight's-raiders", set =>
            {
                var scene = GarrisonScene(300); scene.Night1.Add(("hoard_rat", 2));
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:garrison", 1), 15);
                int id = BarracksId(sim); var w = sim.World; var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("barracks")];
                int demand = 2 * k.WarriorsPerMonster; var got = new List<string>();
                for (int r = 0; r < k.Recipes.Length; r++)
                {
                    int want = k.Recipes[r].FromLevel > w.UnlockLevel ? k.Recipes[r].Max : Math.Min(k.Recipes[r].Max, demand);
                    if (k.Recipes[r].FromLevel <= w.UnlockLevel) demand -= want;
                    if (w.GarrisonWanted(id, r, k) != want) got.Add($"{sim.Content.Tables.Units[k.Recipes[r].UnitKind].Name} {w.GarrisonWanted(id, r, k)} (want {want})");
                }
                return got.Count == 0 && Acts(bot, "need:garrison") == 1 ? null : string.Join(", ", got) + "; " + string.Join("; ", bot.Skipped.Take(2));
            }),
            // Action: need:fish puts a fishing machine on the pond, then a belt from it to the barracks; fish comes in.
            ("need:fish machine-and-belt", set =>
            {
                var (sim, bot) = PlayNeeds(set, GarrisonScene(400), NeedTimes("need:fish", 2), 150);
                int id = BarracksId(sim);
                bool machine = bot.Log.Any(l => l.StartsWith("[need:fish]") && l.Contains("on the fish ground")), belt = bot.Log.Any(l => l.StartsWith("[need:fish]") && l.Contains("belt"));
                return machine && belt && sim.World.FedCount(id) > 0 ? null : $"machine {machine}, belt {belt}, fish this minute {sim.World.FedCount(id)}; " + string.Join("; ", bot.Skipped.Where(x => x.Contains("fish")).Take(3));
            }),
            // Action: hero:fish fishes by hand at the pond and brings it to the barracks.
            ("hero:fish brings-fish-to-the-barracks", set =>
            {
                var (sim, bot) = PlayNeeds(set, GarrisonScene(300), (_, c) => c == "hero:fish" ? 1 : 0, 90);
                int id = BarracksId(sim);
                return sim.World.FedCount(id) > 0 && bot.Log.Any(l => l.StartsWith("[hero:fish]") && l.Contains("brings")) ? null : $"fish this minute {sim.World.FedCount(id)}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[hero:fish]")).Take(3));
            }),
            // His case, and the reward's measures: raiders come for the stock beside the barracks; the bot belts its gear, sets the garrison and
            // feeds it fish; at night the soldiers slow the monsters in the ring and kill the raiders before they reach a stock.
            ("garrison raiders-killed-before-the-stock", set =>
            {
                var (none, noneHits) = RaidNight(set, (_, _, _) => 0);
                var (n, stockHits) = RaidNight(set, (bot, b, c) => c == "need:barracks" && Acts(bot, c) < 1 ? 3 : c == "need:garrison" ? 2 : c == "hero:fish" ? 1 : 0);
                if (n == null || none == null) return "no night was played";
                string got = $"with the bot: raiders killed by soldiers {n.RaidersKilledBySoldiers} of 6, walk lost to soldiers {n.SoldierSlowSeconds:0.0} s, blows or bites on a building {stockHits}, fish {n.FishSpent}, gear {n.GearSpent}; doing nothing: {none.RaidersKilledBySoldiers} killed by soldiers, blows or bites on a building {noneHits}";
                Console.WriteLine("     " + got);
                return noneHits > 0 && n.RaidersKilledBySoldiers >= 5 && stockHits == 0 && n.FishSpent > 0 && n.GearSpent > 0 ? null : got;
            }),
            // The reward's slowdown measure: a crowd of runners walks the road through the barracks' ring; the soldiers the bot keeps there
            // hold some of it up, and the night's record counts that walk lost.
            ("garrison soldiers-hold-up-the-crowd", set =>
            {
                var scene = GarrisonScene(400); scene.Night1.Add(("runner", 20));
                scene.Options = new SimOptions { HeroDoesNotAttack = true };
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, c) => c == "need:barracks" && Acts(bot!, c) < 1 ? 3 : c == "need:garrison" ? 2 : c == "hero:fish" ? 1 : 0 });
                Run(sim, bot, 900, () => sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Day);
                var n = bot.Nights.FirstOrDefault();
                return n != null && n.SoldierSlowSeconds > 0 ? null : $"walk lost to soldiers {n?.SoldierSlowSeconds ?? -1:0.0} s";
            }),
        };
    }
}
