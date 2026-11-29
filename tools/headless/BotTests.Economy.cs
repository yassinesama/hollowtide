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
    /// The bot tests of economy: camps, chains from the rows, stone and iron (unloaders, storehouses and the workshop are in BotTests.Economy.Stores.cs).
    /// </summary>
    public static partial class BotTests
    {
        // 26 Nov (FTT-168): a tower's store is the rules' (World.StoreOf: the row's storeMax, 30 shots since the scarce ammunition, times its step).
        // The tests fill and read it by share, never a typed 100.
        static int StoreOfSlot(Sim sim, int q, int item) => sim.World.StoreOf(sim.World.Buildings.items[q], sim.Content.Tables.Buildings[sim.World.Buildings.items[q].Kind], item);
        static void FillTowers(Sim sim, int item, float share) { for (int q = 0; q < sim.State.Buildings.High; q++) if (sim.State.Buildings.IsAlive(q) && sim.State.IsTower(sim.State.Buildings.Items[q])) sim.State.Buildings.Items[q].Shots[item] = (int)(StoreOfSlot(sim, q, item) * share); }
        /// <summary>Full as the rules say: one more item would not fit.</summary>
        static bool TowerFull(Sim sim, int q, int item) => sim.World.Buildings.items[q].Shots[item] + sim.Content.Tables.Buildings[sim.World.Buildings.items[q].Kind].FeedByItem[item].ShotsPerItem > StoreOfSlot(sim, q, item);
        static string Stall(Sim sim, string kind) => string.Join(" ", Standing(sim, kind).Select(x => sim.World.Buildings.TryResolve(x.id, out int s) ? $"({x.at.x:0.#},{x.at.y:0.#}) {sim.World.Buildings.items[s].Stall} out {sim.World.Buildings.items[s].OutWayCount}" : "?"));
        static readonly (string Name, Func<ContentSet, string?> Run)[] EconomyTests =
        {
            // His economy planner ("the more you build early, the more you make along the way"), the pure arithmetic:
            ("economy one-more-camp-pays-with-time", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                var rows = PlanBot.PlanDay(T, 600, 50, 0, 0, new float[] { 5, 5, 5 });
                return rows[1].WoodAtNightfall > rows[0].WoodAtNightfall ? null : $"a camp with 600 s left does not pay: {rows[0].WoodAtNightfall:0} without, {rows[1].WoodAtNightfall:0} with";
            }),
            ("economy one-more-camp-too-late", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                var rows = PlanBot.PlanDay(T, 30, 100, 1, 0, new float[] { 5 });
                return rows[1].WoodAtNightfall < rows[0].WoodAtNightfall ? null : $"a camp with 30 s left pays: {rows[0].WoodAtNightfall:0} without, {rows[1].WoodAtNightfall:0} with";
            }),
            ("economy camp-refused-when-it-costs-a-tower", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                // 20 s left, wood for 3 towers and camps that already feed 3: one more camp would leave too little wood for the third tower
                var rows = PlanBot.PlanDay(T, 20, 125, 1.5f, 0, new float[] { 5, 5, 5 });
                var best = PlanBot.Best(rows)!;
                return best.Camps == 0 ? null : $"the plan takes {best.Camps} camps with 20 s left and the towers' wood in hand: " + string.Join(", ", rows.Select(r => $"k{r.Camps}: {r.WoodAtNightfall:0} wood {r.TowersFed} fed"));
            }),
            // His "no ratio typed anywhere": the makers for an item come from the rows. On the abbey, for blocks and stone arrows: every step is given at least
            // what the step above eats, one maker fewer would not do, the leaves stand on ground the map has, and a slower extractor row asks for more of them.
            ("economy chain-from-the-rows", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var T = sim.Content.Tables;
                string? Wrong(string item, float asked)
                {
                    var root = PlanBot.PlanChain(sim, T.Items.Find(item), asked);
                    if (root == null) return $"no chain gives {item} on the abbey";
                    if (root.Rate < asked - 0.01f) return $"{item}: {root.Rate:0.#} a minute of {asked:0.#}";
                    foreach (var n in root.All())
                    {
                        var row = T.Buildings[n.Kind]; float each = n.Rate / n.Count;
                        if (n.Recipe < 0) { if (row.Role != BuildingRole.Extractor) return $"{row.Name} is no extractor"; continue; }
                        var rec = row.Recipes[n.Recipe]; int o = Array.IndexOf(rec.Out, n.Item);
                        if (Math.Abs(each - 60f / rec.Seconds * rec.OutCount[o]) > 0.01f) return $"{row.Name} gives {each} {T.Items[n.Item]} a minute";
                        if (n.Inputs.Count != rec.In.Length) return $"{row.Name} has {n.Inputs.Count} inputs of {rec.In.Length}";
                    }
                    if (root.Recipe >= 0)
                    {
                        var rec = T.Buildings[root.Kind].Recipes[root.Recipe]; int o = Array.IndexOf(rec.Out, root.Item);
                        for (int i = 0; i < rec.In.Length; i++)
                        {
                            float need = asked / rec.OutCount[o] * rec.InCount[i]; var c = root.Inputs[i];
                            if (c.Item != rec.In[i] || c.Rate < need - 0.01f) return $"{T.Items[rec.In[i]]}: {c.Rate:0.#} a minute of {need:0.#}";
                            if (c.Count > 1 && c.Rate / c.Count * (c.Count - 1) >= need) return $"one {T.Buildings[c.Kind].Name} too many for {need:0.#} {T.Items[c.Item]} a minute";
                        }
                    }
                    return null;
                }
                foreach (var item in new[] { "block", "stone_arrow" }) foreach (float asked in new[] { 1f, 7f, 30f, 90f }) if (Wrong(item, asked) is string w) return w;
                if (PlanBot.PlanChain(sim, T.Items.Find("block"), 30, k => T.Buildings[k].Name != "mason") != null) return "blocks with no mason allowed";
                // the mine's number is the one the rules rate a standing mine at, on the map's own ground
                var stone = PlanBot.PlanChain(sim, T.Items.Find("stone"), 1)!; float low = 999, high = 0;
                for (int i = 0; i < sim.State.Nodes.High; i++)
                    if (sim.State.Nodes.IsAlive(i) && sim.State.Nodes.Items[i] is var g && g.Item == stone.Item && T.Buildings[stone.Kind].Works(g.Kind))
                    { float m = 60f * sim.World.ExtractSpeedScale * g.Purity / (g.SecondsPerItem > 0 ? g.SecondsPerItem : T.Buildings[stone.Kind].SecondsPerItem); low = Math.Min(low, m); high = Math.Max(high, m); }
                if (stone.Rate / stone.Count < low - 0.01f || stone.Rate / stone.Count > high + 0.01f) return $"a mine gives {stone.Rate / stone.Count:0.##} a minute by the chain, {low:0.##} to {high:0.##} on the quarries";
                int Masons() => PlanBot.PlanChain(sim, T.Items.Find("block"), 60)!.Count;
                var recipe = T.Buildings[T.FindBuilding("mason")].Recipes[0]; int before = Masons(); float was = recipe.Seconds;
                recipe.Seconds = was * 2; int slower = Masons(); recipe.Seconds = was;
                return slower > before ? null : $"a mason half as fast asks for {slower} masons, {before} before";
            }),
            // The first stone chain (design, 24 Nov): on the abbey at fire level 2, one mine and one mason with straight belts, planned whole, blocks reach
            // the pile; a belt leg is straight, every piece where the plan has it.
            ("economy first-stone-chain-brings-blocks", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 600, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);   // the arrow workshop barred: once a chain stands it takes a mine of its own (card bot-storage)
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int block = sim.Content.Tables.Items.Find("block"); var root = PlanBot.PlanChain(sim, block, 1);
                string why = ""; var last = PlanBot.LayoutStep.Waiting; int pile0 = sim.State.PileByItem[sim.State.ItemIndex("block")];
                for (int t = 0; t < 120 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++) { bot.Step(); if (t % 20 == 0) last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why); if (last == PlanBot.LayoutStep.Refused) return "refused: " + why + " (" + bot.LastChainWhy + ")"; sim.Tick(); }
                if (last != PlanBot.LayoutStep.Done) return $"not done: {last} {why}";
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int blocks = sim.State.PileByItem[sim.State.ItemIndex("block")] - pile0;
                if (Standing(sim, "mine").Count() != 1 || Standing(sim, "mason").Count() != 1) return $"{Standing(sim, "mine").Count()} mines, {Standing(sim, "mason").Count()} masons";
                string ls = string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(110, l.Length))));
                if (blocks < 8) return $"{blocks} blocks in 150 s: mine {Stall(sim, "mine")}, mason {Stall(sim, "mason")}; {ls}";
                return null;
            }),
            // FTT-397, after FTT-376 (one mine feeds one of each of its users, the node speeds read from the recipes): the first chain's one mine gives what
            // the mason's recipe takes, so no second mine is ordered (the bot reads both from the rows and the ground, PlanNextMine), and the blocks keep
            // coming at the first rate. Before (design, 24 Nov): three mines a mason, one by one.
            ("economy stone-chain-one-mine-is-enough", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 1500, ["plank"] = 200 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);   // the arrow workshop barred (card bot-storage)
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int block = sim.Content.Tables.Items.Find("block"), at = sim.State.ItemIndex("block"); var root = PlanBot.PlanChain(sim, block, 1); string why = ""; float first = 0, all; int mines0 = 0;
                // one step a second, waiting 100 s after each whole mine so the two rates are read from blocks in the pile
                int Blocks(int secs) { int b = sim.State.PileByItem[at]; for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } return sim.State.PileByItem[at] - b; }
                bool Lay(int secs) { for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { bot.Step(); if (t % 20 == 0 && bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why) == PlanBot.LayoutStep.Done) return true; sim.Tick(); } return false; }
                if (!Lay(90)) return "the scene is wrong: first chain " + why;
                mines0 = Standing(sim, "mine").Count(); Blocks(40); first = Blocks(60);
                int more = 0; while (more < 4 && Lay(40)) more++;
                string end = why + " / " + bot.LastChainWhy; Blocks(60); all = Blocks(60);
                string got = $"{mines0} mine {first:0} blocks a minute, {Standing(sim, "mine").Count()} mines {all:0}; phase {sim.State.Clock.Phase}; mines {Stall(sim, "mine")}; mason {Stall(sim, "mason")}; end: {end}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]") || l.StartsWith("[red]")).Skip(6).Select(l => l.Substring(0, Math.Min(90, l.Length))));
                Console.WriteLine("     " + got);
                // no mine more, and what the one gives holds (a tenth for the belts' fill)
                return mines0 == 1 && Standing(sim, "mine").Count() == 1 && first > 0 && all >= 0.9f * first ? null : got;
            }),
            // Guard, round 90, towers alone, seed 15: the order for a mine was taken (the hero still had to walk there), the chain read as whole and the same mine
            // was ordered again with belts of its own, six times. A mine of the chain that does not stand yet: no other is planned, that one is ordered again.
            // FTT-397, after FTT-376: one mine is the whole chain now, so that one is taken away (it was the second, laid for the mason's share).
            ("economy stone-chain-waits-for-a-mine-not-built-yet", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 1500, ["plank"] = 200 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);   // the arrow workshop barred (card bot-storage)
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1); string why = "";
                bool Lay(int secs) { for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { bot.Step(); if (t % 20 == 0 && bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why) == PlanBot.LayoutStep.Done) return true; sim.Tick(); } return false; }
                if (!Lay(60)) return "the scene is wrong: " + why;
                var second = Standing(sim, "mine").OrderBy(m => m.id).Last(); sim.Apply(new Remove(second.id));
                for (int t = 0; t < 5 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int before = Standing(sim, "mine").Count(), belts = 0, after = 0; for (int q = 0; q < sim.World.BeltPieces.High; q++) if (sim.World.BeltPieces.IsAlive(q)) belts++;
                Lay(30);
                for (int q = 0; q < sim.World.BeltPieces.High; q++) if (sim.World.BeltPieces.IsAlive(q)) after++;
                string got = $"belt tiles {belts} to {after}, mines {before} to {Standing(sim, "mine").Count()}; {why} / {bot.LastChainWhy}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).TakeLast(4).Select(l => l.Substring(0, Math.Min(90, l.Length))));
                Console.WriteLine("     " + got);
                if (after > belts) return got;
                // FTT-397: the chain orders a missing piece again once it has been missing 60 s (by day), then the hero walks there and builds it
                Lay(120); return Standing(sim, "mine").Any(m => Vec2.Dist(m.at, second.at) < 0.1f) ? null : "the mine was not ordered again: " + got;
            }),
            // Guard, round 90: by day 3 every free way to the fire is closed by the bot's own belts and the chain found none in 16 games. It joins a belt that
            // leads only to the fire, from the side; blocks still reach the pile, and the belt's own goods too.
            ("economy stone-chain-joins-a-base-belt", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                // a camp to the fire from the east, its belt rings the fire's east and south side
                var ring = new PlaceBelt(new List<Vec2> { new Vec2(8.5f, 12.5f), new Vec2(8.5f, -3.5f), new Vec2(3.5f, -3.5f) });
                var r = sim.Apply(ring); string rr = r.Reason ?? "ok";
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1); string why = ""; var last = PlanBot.LayoutStep.Waiting; int at = sim.State.PileByItem[sim.State.ItemIndex("block")];
                for (int t = 0; t < 150 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++) { bot.Step(); if (t % 20 == 0) last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why); sim.Tick(); if (last == PlanBot.LayoutStep.Refused) return $"refused: {why} ({bot.LastChainWhy}), ring {rr}"; }
                if (last != PlanBot.LayoutStep.Done) return $"not done: {last} {why}, ring {rr}";
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int blocks = sim.State.PileByItem[sim.State.ItemIndex("block")] - at;
                return blocks >= 8 ? null : $"{blocks} blocks in 150 s; mine {Stall(sim, "mine")} mason {Stall(sim, "mason")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(100, l.Length))));
            }),
            // Guard, round 90, 5 games of 8: the mason was "blocked" for a moment after the trees for it began to fall, the plan was dropped and a lone mine
            // stood. Something in the way for 12 s after the mine lies: the chain waits for it and is laid whole.
            ("economy stone-chain-waits-for-a-blocked-piece", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2)); for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1); string why = ""; var last = PlanBot.LayoutStep.Waiting; int blocker = 0, until = 0; bool refused = false;
                for (int t = 0; t < 150 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++)
                {
                    bot.Step();
                    if (t % 20 == 0) last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why);
                    if (last == PlanBot.LayoutStep.Refused) refused = true;
                    // once the mine is ordered something is put where the mason goes, for 12 s
                    if (blocker == 0 && bot.Log.Any(l => l.Contains("lays mine")) && bot.ChainPieceAt("mason") is Vec2 m) { var r = sim.Apply(new PlaceBuilding("palisade", m, 0)); r = r.Ok ? r : sim.Apply(new PlaceBuilding("arrow_tower", m + new Vec2(0.5f, 0.5f), 0)); blocker = r.Id == 0 ? -1 : r.Id; until = t + 12 * SimTime.TicksPerSecond; }
                    if (blocker > 0 && t == until) { sim.Apply(new Remove(blocker)); blocker = -2; }
                    sim.Tick();
                }
                if (blocker != -2 && blocker != 0) return $"the scene is wrong: nothing could be put on the mason's ground ({blocker})";
                if (blocker == 0) return "the scene is wrong: the mine was never ordered";
                if (Standing(sim, "mine").Count() != 1) return $"{Standing(sim, "mine").Count()} mines at {At(Standing(sim, "mine"))}, one wanted";
                return last == PlanBot.LayoutStep.Done ? null : $"{(refused ? "refused" : "not done")}: {last} {why}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(80, l.Length))));
            }),
            // Round 90, 5 games of 8: a tree stood on the mason's ground that the plan did not list (how it came is not known), and the chain stopped on it for
            // good. A tree on its ground no camp needs is felled whether the plan listed it or not (here the plan's list is emptied).
            ("economy stone-chain-fells-an-unlisted-tree", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                // the near quarries to the east are taken away, so the chain goes to one among trees
                var nodes = (JArray)mj["nodes"]!; foreach (var n in nodes.Where(n => (string)n["kind"]! == "quarry" && (float)n["pos"]![0]! > 15 && (float)n["pos"]![1]! < 20 && (float)n["pos"]![1]! != 9f).ToList()) n.Remove();
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); var w = sim.World;
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 });   // no arrow workshop: it starts once the chain stands (FTT-116) bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2)); for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1);
                if (bot.ChainRoom(root, PlanBot.ChainEnd.Pile) == 0) return "no plan: " + bot.LastChainWhy;
                var at = bot.ChainPieceAt("mason"); bot.ChainForgetTrees();
                int inWay = at is Vec2 m ? sim.PlacementBlockers(sim.Content.Tables.FindBuilding("mason"), m).Count(b => b.Kind == "tree") : 0;
                if (inWay == 0) return $"the scene is wrong: no tree on the mason's ground {at}";
                string why = ""; var last = PlanBot.LayoutStep.Waiting;
                bool Stands() => bot.Facts().Any(f => f.Name == "need:stone" && f.Value == 1);   // the bot's own goods watch may lay its last piece (FTT-116)
                for (int t = 0; t < 150 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++) { bot.Step(); if (t % 20 == 0) { if (Stands()) last = PlanBot.LayoutStep.Done; else last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why); } sim.Tick(); }
                if (Standing(sim, "mine").Count() != 1) return $"{Standing(sim, "mine").Count()} mines at {At(Standing(sim, "mine"))}, one wanted; {why}; " + string.Join("; ", bot.Log.Where(l => l.Contains("mine")).Select(l => l.Substring(0, Math.Min(90, l.Length))));
                return last == PlanBot.LayoutStep.Done ? null : $"{last}: {why}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(80, l.Length))));
            }),
            // For fight's catapult lane: each source is a mine the rules take, its stone leaves by the tile and way it says (a belt laid there carries stone), no source
            // stands on a mine already there, and one says why at fire level 1.
            ("economy stone-sources-for-a-lane", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"); var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (bot.StoneSources(new Vec2(0, 0)).Count > 0 || bot.LastStoneWhy == "") return "offered at fire level 1";
                sim.Apply(new DebugSetCoreLevel(2)); for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var l = bot.StoneSources(new Vec2(20, 0), 6); if (l.Count == 0) return "none: " + bot.LastStoneWhy;
                var s = l[0]; int item = sim.Content.Tables.Items.Find("stone");
                var r = sim.Apply(new PlaceBuilding("mine", s.Mine, s.Rotation)); if (!r.Ok) return $"the mine at ({s.Mine.x:0.#},{s.Mine.y:0.#}): {r.Reason}";
                var b = sim.Apply(new PlaceBelt(new List<Vec2> { s.From + s.Along, s.From + s.Along * 5 })); if (!b.Ok) return $"a belt from its way out: {b.Reason}";
                bool carried = false; for (int t = 0; t < 60 * SimTime.TicksPerSecond && !carried; t++) { bot.Step(); sim.Tick(); for (int i = 0; i < sim.World.BeltItems.High; i++) carried |= sim.World.BeltItems.IsAlive(i) && sim.World.BeltItems.Item[i] == item; }
                var again = bot.StoneSources(new Vec2(20, 0), 6);
                string got = $"{l.Count} sources, first mine ({s.Mine.x:0.#},{s.Mine.y:0.#}) from ({s.From.x:0.#},{s.From.y:0.#}) along ({s.Along.x:0},{s.Along.y:0}) rate {s.Rate:0}; carried {carried}; afterwards {again.Count}"; Console.WriteLine("     " + got);
                return carried && s.Rate > 0 && again.All(x => Vec2.Dist(x.Mine, s.Mine) > 0.5f) ? null : got;
            }),
            // need:stone: at fire level 1 no; at level 2 with the price it is offered and the chain is laid to its end though the score falls after its first
            // piece; short of planks it says so and waits; barred kinds, no.
            // Card bot-iron-blast B5 (his "set things properly to have arrows coming"): on the abbey, once the fire's level opens the forge, the bot lays
            // the iron chain the rows ask (a mine on iron ore, a mine on coal, the forge) and iron reaches the pile. Read from the recipes: nothing typed.
            // FTT-397 (the lead's test for the one-port rule, rules 150): a forge one belt wide takes at one entry tile, so its two inputs share one belt.
            // By hand, as a player would: the ore belt runs straight through a junction into the forge's entry, the coal joins at the junction's side,
            // the forge's exit belt runs into the fire's west door. Iron reaches the pile: the rules can feed a two-input refiner through one port.
            ("economy forge-fed-through-one-junction", set =>
            {
                var scene = new Scene(); scene.Pile["wood"] = 200;
                var entry = new Vec2(-10.5f, 6.5f); var junction = new Vec2(-10.5f, 9.5f);
                // FTT-504: each rock beside its mine (rules 156), over 8 tiles from the other mine, so neither mine works both and the forge is not filled with one kind
                scene.Ground.Add(("iron", new Vec2(-11, 19))); scene.Buildings.Add(("mine", new Vec2(-11, 16), 0));
                scene.Ground.Add(("coal", new Vec2(-1, 10))); scene.Buildings.Add(("mine", new Vec2(-4, 10), 0));
                scene.Buildings.Add(("belt_junction", junction, 0));
                scene.Buildings.Add(("forge", RefinerUnder(set, "forge", entry), 0));
                scene.Belts.Add(new List<Vec2> { new Vec2(-10.5f, 14.5f), junction });
                scene.Belts.Add(new List<Vec2> { junction, entry });
                scene.Belts.Add(new List<Vec2> { new Vec2(-5.5f, 9.5f), new Vec2(-9.5f, 9.5f) });
                var exit = RefinerExit(set, "forge", entry);
                scene.Belts.Add(new List<Vec2> { exit, new Vec2(exit.x, 1.5f), new Vec2(-3.5f, 1.5f) });
                var sim = scene.Make(set); int iron = sim.State.ItemIndex("iron"), before = sim.State.PileByItem[iron];
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) sim.Tick();
                int came = sim.State.PileByItem[iron] - before;
                return came > 0 ? null : $"no iron reached the pile in 150 s; forge {Stall(sim, "forge")}, mines {Stall(sim, "mine")}, junction {Stall(sim, "belt_junction")}";
            }),
            ("economy iron-chain-to-the-pile", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 400, ["block"] = 300 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "forge" }, Scorer = (_, _) => 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int iron = sim.State.ItemIndex("iron");
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(3));
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.PileByItem[iron] < 3; t++) { bot.Step(); sim.Tick(); }   // its first day, its night, the next morning
                string got = $"forges {Standing(sim, "forge").Count()} ({string.Join(" ", Standing(sim, "forge").Select(f => $"{f.at.x},{f.at.y} {Stall(sim, "forge")}"))}), mines {At(Standing(sim, "mine"))}, iron in the pile {sim.State.PileByItem[iron]:0}, phase {sim.State.Clock.Phase}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[iron]")).TakeLast(8).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("iron")).TakeLast(2));
                Console.WriteLine("     " + got);
                return Standing(sim, "forge").Any() && sim.State.PileByItem[iron] >= 3 ? null : got;
            }),
        };
        /// <summary>His "the sawmill on the line of a lumberjack to storage": one camp belted to the base, a sawmill asked: planks reach the pile, and wood still does.</summary>
        static string? MillOnStorageBelt(ContentSet set)
        {
            var scene = OpenLine(80); scene.Belts.RemoveAt(1);   // the start camp's belt to the fire only, no tower line
            // the camp further out, so its belt has room beside it (8 m of straight run)
            scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
            scene.Trees.Clear(); scene.Grove(new Vec2(-22, -7), 4);
            scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
            var sim = scene.Make(set);
            PlanBot? bot = null;
            bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "sawmill" }, Scorer = (b, c) => c == "need:planks" && Acts(bot!, c) < 1 ? 1 : c == "need:income" && Acts(bot!, c) < 1 ? 2 : 0 });
            int woodAtMill = -1, tMill = 0;
            for (int t = 0; t < 240 * SimTime.TicksPerSecond; t++)
            {
                bot.Step(); sim.Tick();
                if (woodAtMill < 0 && Standing(sim, "sawmill").Any(m => sim.World.Buildings.TryResolve(m.id, out int x) && !sim.World.Buildings.items[x].Rising)) { woodAtMill = sim.State.PileByItem[sim.State.ItemIndex("wood")]; tMill = t; }
            }
            if (woodAtMill < 0) return "no sawmill: " + string.Join("; ", bot.Skipped);
            int planks = sim.State.PileByItem[sim.State.ItemIndex("plank")], wood = sim.State.PileByItem[sim.State.ItemIndex("wood")];
            if (planks <= 0) return $"no planks reached the pile ({(240 * 20 - tMill) / 20} s after the sawmill stood; wood {wood})";
            // the hero no longer gathers on his own (his day work is the brain's): the wood is the camp's alone
            return wood > woodAtMill + 5 ? null : $"wood stopped reaching the pile: {woodAtMill} when the sawmill stood, {wood} {(240 * 20 - tMill) / 20} s later";
        }

        /// <summary>A copy of a folder and all below it (a content folder a test changes a row in).</summary>
        static void CopyDir(string from, string to)
        {
            if (Directory.Exists(to)) Directory.Delete(to, true);
            foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(to, Path.GetRelativePath(from, f)));
        }
    }
}
