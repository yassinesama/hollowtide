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
    /// The bot tests of facts: what the brain reads of the world.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] FactsTests =
        {
            // Facts (the concept learner's Scorer reads them; his "supply takes time to arrive"): a camp still rising counts in projected:wood, not in supply:wood.
            ("facts projected-counts-a-rising-camp", set =>
            {
                var sim = FullLine(50).Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Chooser = (_, c) => c == "build:lumber_camp" && Acts(bot!, c) < 1 });
                bool rising = false;
                for (int t = 0; t < 60 * SimTime.TicksPerSecond && !rising; t++)
                {
                    bot.Step(); sim.Tick();
                    rising = Enumerable.Range(0, sim.World.Buildings.High).Any(x => sim.World.Buildings.IsAlive(x) && sim.World.Buildings.items[x].Rising && sim.Content.Tables.Buildings[sim.World.Buildings.items[x].Kind].Name == "lumber_camp");
                }
                if (!rising) return "no camp rose in 60 s: " + string.Join("; ", bot.Skipped);
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                return f["projected:wood"] > f["supply:wood"] + 0.01f ? null : $"projected:wood {f["projected:wood"]:0.00} does not count the rising camp (supply:wood {f["supply:wood"]:0.00})";
            }),
            ("facts nothing-ordered-projects-the-same", set =>
            {
                var (sim, bot) = Play(set, FullLine(50), Only(), 10);
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                if (Math.Abs(f["supply:wood"] - 1f) > 0.01f) return $"the full line (one camp, two arrow towers) gives supply:wood {f["supply:wood"]:0.00}, not 1";
                return Math.Abs(f["projected:wood"] - f["supply:wood"]) < 0.01f ? null : $"projected:wood {f["projected:wood"]:0.00} with nothing ordered, supply:wood {f["supply:wood"]:0.00}";
            }),
            ("facts wrong-goods-counted", set =>
            {
                var scene = FullLine(300);
                scene.Grove(new Vec2(24, 8), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(23, 5), 0));
                scene.Buildings.Add(("sawmill", RefinerUnder(set, "sawmill", new Vec2(16.5f, 2.5f)), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(17, -6), 0));   // FTT-397: the mill one belt wide, its entry under the wood belt (rules 150)
                scene.Belts.Add(new List<Vec2> { new Vec2(21.5f, 4.5f), new Vec2(16.5f, 4.5f), new Vec2(16.5f, 2.5f) });
                scene.Belts.Add(new List<Vec2> { RefinerExit(set, "sawmill", new Vec2(16.5f, 2.5f)), new Vec2(16.5f, -4.5f) });
                var sim = scene.Make(set); var seen = new PlanBot.WrongGoods(); var fine = new PlanBot.WrongGoods(); var ok = FullLine(300).Make(set);
                for (int t = 0; t < 120 * SimTime.TicksPerSecond; t++) { sim.Tick(); seen.Observe(sim); ok.Tick(); fine.Observe(ok); }
                if (fine.Entered.Count > 0) return "wood on its way to arrow towers is counted: " + fine.First;
                return seen.Entered.GetValueOrDefault("plank") > 0 && seen.First != "" ? null : "no plank counted on a plank belt that ends at a tower";
            }),
            // The stone facts on the abbey, read from the rules: with the fire at level 1 no mine may go up, at level 2 some quarry takes one; with no mason no
            // blocks and never the fire's; nothing is kept while no chain is ordered.
            ("facts stone-from-the-rules", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                float F(string n) => bot.FactsFresh().First(f => f.Name == n).Value;
                void Play(int sec) { for (int t = 0; t < sec * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                Play(8); if (F("stone:mines:spots") != 0) return $"{F("stone:mines:spots")} mine spots at fire level 1";
                sim.Apply(new DebugSetCoreLevel(2)); Play(12);
                if (F("stone:mines:spots") <= 0) return "no mine spot on any quarry at fire level 2";
                if (F("stone:blocks:rate") != 0 || F("stone:blocks:seconds") != 999) return $"no mason stands: rate {F("stone:blocks:rate")}, seconds {F("stone:blocks:seconds")}";
                return bot.StoneKept(sim.Content.Tables.Items.Find("block")) == 0 ? null : "blocks are kept with no chain ordered";
            }),
            // Round 90: "planks to a tower", 189 a game, and no wrong route: a plank belt crosses a tower's wood belt on a bridge, the count followed the belt
            // below. Planks that cross and go on to the fire are none, and they reach the pile.
            ("facts wrong-goods-cross-a-tower-belt", set =>
            {
                var scene = FullLine(300); scene.Trees.Clear();
                scene.Grove(new Vec2(24, 8), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(23, 5), 0));
                scene.Buildings.Add(("sawmill", RefinerUnder(set, "sawmill", new Vec2(16.5f, 2.5f)), 0));   // FTT-397: one belt wide, its entry under the wood belt (rules 150)
                scene.Belts.Add(new List<Vec2> { new Vec2(21.5f, 4.5f), new Vec2(16.5f, 4.5f), new Vec2(16.5f, 2.5f) });
                scene.Belts.Add(new List<Vec2> { RefinerExit(set, "sawmill", new Vec2(16.5f, 2.5f)), new Vec2(16.5f, -5.5f), new Vec2(-9.5f, -5.5f), new Vec2(-9.5f, 6.5f), new Vec2(6.5f, 6.5f), new Vec2(6.5f, 0.5f), new Vec2(3.5f, 0.5f) });
                scene.Buildings.RemoveAll(b => b.kind == "lumber_camp" && b.at.x < 0); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -1), 0)); scene.Grove(new Vec2(-24, -5), 4);
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set); var w = sim.World; var seen = new PlanBot.WrongGoods(); int had = 0, arrived = 0, pk = sim.State.ItemIndex("plank"), bridges = 0;
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) { sim.Tick(); seen.Observe(sim); int now = sim.State.PileByItem[pk]; if (now > had) arrived += now - had; had = now; }
                for (int s = 0; s < w.BeltPieces.High; s++) if (w.BeltPieces.IsAlive(s) && w.BridgeOn(w.BeltPieces.items[s].Cell) >= 0) bridges++;
                if (bridges == 0 || arrived == 0) return $"the scene is wrong: {bridges} bridge tiles, {arrived} planks in the pile";
                return seen.Entered.Count == 0 ? null : $"{string.Join(" ", seen.Entered)} counted, first {seen.First}, while {arrived} planks reached the pile and {PlanBot.WrongRoutes(sim).Count} wrong routes stand";
            }),
            // The general check from the wood probe: a junction beside the fire with a hungry tower on its branch. A plain one leaks to the fire and is counted,
            // by its place; an overflow facing the branch is not; with the tower kept full nothing is counted.
            ("facts split-leaks-counted", set =>
            {
                (float leaked, string first, int pile) Run(string kind, bool hungry)
                {
                    var scene = OpenLine(100); scene.Belts.Clear(); scene.Buildings.Clear(); scene.Trees.Clear();
                    scene.Grove(new Vec2(-24, -4), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-19, 0), 0));
                    // FTT-397: the split beside the fire's west door at y -0.5 (rules 150: a building hands into the fire at its doors only)
                    scene.Buildings.Add((kind, new Vec2(-3.5f, -0.5f), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(-3, -16), 0));
                    scene.Belts.Add(new List<Vec2> { new Vec2(-18.5f, -0.5f), new Vec2(-3.5f, -0.5f) });
                    scene.Belts.Add(new List<Vec2> { new Vec2(-3.5f, -0.5f), new Vec2(-3.5f, -15.5f) });
                    var sim = scene.Make(set); var w = sim.World; var seen = new PlanBot.SplitLeaks(); int tower = Standing(sim, "arrow_tower").First().id;
                    for (int t = 0; t < 120 * SimTime.TicksPerSecond; t++)
                    {
                        sim.Tick(); if (w.Buildings.TryResolve(tower, out int x) && w.Buildings.items[x].Shots != null) { if (hungry) Array.Clear(w.Buildings.items[x].Shots, 0, w.Buildings.items[x].Shots.Length); else for (int i = 0; i < w.Buildings.items[x].Shots.Length; i++) if (PlanBot.Takes(sim.Content.Tables.Buildings[w.Buildings.items[x].Kind], i)) w.Buildings.items[x].Shots[i] = 100; }
                        seen.Observe(sim);
                    }
                    return (seen.Items.Values.Sum(), seen.First, sim.State.PileByItem[sim.State.ItemIndex("wood")]);
                }
                var plain = Run("belt_junction", true); var fed = Run("belt_overflow", true); var full = Run("belt_junction", false);
                if (plain.leaked < 15) return $"a plain junction beside the fire leaked {plain.leaked:0} (pile {plain.pile}) while its branch's tower was empty: {plain.first}";
                if (fed.leaked > 5) return $"an overflow facing the branch is counted: {fed.leaked:0} (pile {fed.pile}), {fed.first}";
                return full.leaked == 0 ? null : $"counted {full.leaked:0} while the tower was full";
            }),
        };
    }
}
