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
    /// The bot tests of need:planks, need:stone, need:supply, need:grow: what feeds the lines.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] NeedSupplyTests =
        {
            // ... and a line short of wood gets one camp, the next ask is "covered" (the camp counts from its order).
            ("need:supply one-camp-then-covered", set =>
            {
                var scene = FullLine(200); scene.Grove(new Vec2(-14, -12), 3);
                var (sim, bot) = PlayNeeds(set, scene, (_, c) => c == "need:supply" ? 1 : 0, 90);
                var fresh = New(sim, "lumber_camp", StartCamp);
                return fresh.Count == 1 ? null : $"{fresh.Count} camps for a line short of 30 a minute: {At(fresh)}; " + string.Join("; ", bot.Skipped);
            }),
            // His "the sawmill on the line of a lumberjack to storage": one camp belted to the base, a sawmill asked: it stands by that belt,
            // planks reach the pile, and wood still does.
            ("need:planks sawmill-on-the-storage-belt", MillOnStorageBelt),
            // FTT-389: the bots read a refiner's footprint and sides from its row (PlanBot.Foot.cs), so a sawmill row of another size still gets its wood
            // in and its planks out with no bot edit (FTT-300 made it 2 by 1 and the bots, which took every building square, fed it from a tile off)
            ("need:planks a-sawmill-of-another-size", _ =>
            {
                foreach (var (tiles, depth) in new[] { (2, 3), (4, 2), (3, 2), (1, 3) })
                {
                    string src = Path.Combine(Path.GetTempPath(), $"ht-mill-size-{tiles}x{depth}-{Environment.ProcessId}");
                    CopyDir(FindContentDir(), src);
                    try
                    {
                        string file = Path.Combine(src, "buildings.json");
                        var rows = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file));
                        rows["sawmill"]!["tiles"] = tiles; rows["sawmill"]!["depth"] = depth;
                        File.WriteAllText(file, rows.ToString());
                        if (MillOnStorageBelt(ContentSet.FromDirectory(src)) is string bad) return $"a sawmill {tiles} wide and {depth} deep: {bad}";
                    }
                    finally { Directory.Delete(src, true); }
                }
                return null;
            }),
            // Concept learner, round 40: every camp's belt feeds a tower line too, so the sawmill was never offered all day 2. It goes on the
            // stretch after the last tower: the towers stay full, planks reach the pile.
            ("need:planks after-the-last-tower", set =>
            {
                var scene = FullLine(300); scene.Buildings.RemoveAll(b => b.kind == "belt_overflow");
                // the start overflow by the fire, its stretch to the fire 10 m long so a sawmill fits beside it
                scene.Buildings.Add(("belt_overflow", new Vec2(-4.5f, -0.5f), 0));
                scene.Belts[2] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, 8.5f), new Vec2(-3.5f, 8.5f), new Vec2(-3.5f, 1.5f) };
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "sawmill" }, Scorer = (b, c) => c == "need:planks" ? 1 : c == "need:income" && Acts(bot!, c) < 1 ? 2 : 0 });
                bool offered = false;
                for (int t = 0; t < 170 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); if (!offered) offered = bot.SpotsLeft("need:planks") > 0 || Standing(sim, "sawmill").Any(); }
                if (!offered) return "never offered: " + string.Join("; ", bot.Skipped);
                if (!Standing(sim, "sawmill").Any()) return "no sawmill: " + string.Join("; ", bot.Skipped);
                var hungry = Standing(sim, "arrow_tower").Where(x => Hungry(sim, x.id)).ToList();
                if (hungry.Count > 0) return "towers with no shots: " + At(hungry);
                int planks = sim.State.PileByItem[sim.State.ItemIndex("plank")];
                return planks > 0 ? null : "no planks in the pile; " + string.Join("; ", bot.Log.TakeLast(4)) + " | " + string.Join("; ", bot.Skipped.TakeLast(4));
            }),
            // ... the same on the abbey itself, its start belts and what the bot lays in two days: need:planks is offered on day 2 with no sawmill before,
            // and planks come out.
            ("need:planks abbey-day-2-gives-planks", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:damage"] = 4, ["need:supply"] = 3, ["need:income"] = 2 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => c == "need:planks" ? (b.Game.State.Clock.Day >= 2 ? 9 : 0)
                    // towers on day 1 only: with a tower street their places never run out and each 40 wood goes before the sawmill's price is there (the
                    // brain's ranking decides that, design 24 Nov); this test is about the sawmill's place, its feeding and its planks
                    : c == "need:damage" && b.Game.State.Clock.Day >= 2 ? 0 : order.GetValueOrDefault(c) });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int offeredAt = -1;
                for (int t = 0; t < 1500 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Night); t++)
                {
                    bot.Step(); bot.Credit.Observe(sim.Tick());
                    if (offeredAt < 0 && sim.State.Clock.Day >= 2 && bot.SpotsLeft("need:planks") > 0) offeredAt = t;
                }
                int planks = sim.State.PileByItem[sim.State.ItemIndex("plank")];
                // on a belt that also feeds towers it is paused by night: the towers' wood stays theirs
                for (int t = 0; t < 15 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                // 26 Nov (FTT-168): the one on the tower belt is paused; a first sawmill on the belt to the base works on (two stand since the second
                // sawmill no longer goes upstream of the first)
                foreach (var l in bot.Log.Where(l => l.Contains("that also feeds towers")))
                {
                    var m = System.Text.RegularExpressions.Regex.Match(l, @"a sawmill at \((-?[\d.]+),(-?[\d.]+)\)"); if (!m.Success) continue;
                    var at = new Vec2(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
                    if (Standing(sim, "sawmill").Any(x => Vec2.Dist(x.at, at) < 1 && sim.World.Buildings.TryResolve(x.id, out int q) && !sim.World.Buildings.items[q].Paused)) return "the sawmill on a tower belt is not paused 15 s into the night: " + l;
                }
                return planks > 0 ? null : $"offered {(offeredAt < 0 ? "never" : "at " + offeredAt / 20 + " s")}, sawmills {At(Standing(sim, "sawmill"))}, planks 0: " + string.Join("; ", bot.Log.Where(l => l.Contains("sawmill") || l.StartsWith("[need:planks]")).TakeLast(4)) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("planks")).TakeLast(6)) + " | " + bot.BaseStretchText();
            }),
            // Guard, stage 2: the sawmill went up at second 5 of day 1, before any camp.
            ("need:planks never-before-a-camp-of-its-own", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (b, c) => c == "need:planks" ? 1 : 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                return Standing(sim, "sawmill").Any() ? "a sawmill in the first minute, with no camp of its own" : null;
            }),
            // Learner's trace, round 60: the sawmill out of wood 109 s of day 2 while the fire took half of what its junction saw. A whole abbey day 2.
            ("need:planks mill-fed-first-all-day-2", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:income"] = 6, ["need:planks"] = 5, ["need:damage"] = 4, ["need:supply"] = 3, ["hero:gather"] = 1 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => order.GetValueOrDefault(c) }); bot.Live = SenseRules.LiveRifts(sim, dir);
                int dry = 0, day = 0; int? first = null;
                for (int t = 0; t < 1500 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Dusk); t++)
                {
                    bot.Step(); bot.Credit.Observe(sim.Tick());
                    if (t % 20 != 0 || sim.State.Clock.Day < 2 || sim.State.Clock.Phase != Phase.Day) continue;
                    // 26 Nov (FTT-168): the first sawmill, the one on the belt to the base, is the one fed first. The second one now goes on a tower belt
                    // and waits while its towers fill (by design); before, it went upstream of the first and took all its wood
                    first ??= Standing(sim, "sawmill").Select(m => (int?)m.id).FirstOrDefault();
                    if (first is int f && sim.World.Buildings.TryResolve(f, out int x)) { day++; if (sim.World.Buildings.items[x].Stall == StallReason.NoInput) dry++; }
                }
                return day > 60 && dry * 10 <= day ? null : $"the sawmill had no wood {dry} of {day} s of day 2";
            }),
            // His "we could have a second sawmill to support better the economy": one sawmill stands and is fed, 2,000 wood unspent, the fire's next
            // level short of planks: a second goes up and both get wood. With a first one that gets no wood, no second.
            ("need:planks second-sawmill-with-wood-to-spare", set =>
            {
                Scene Rich(bool fed)
                {
                    var s = OpenLine(2000); s.Belts.RemoveAt(1); s.Buildings.RemoveAll(b => b.kind == "lumber_camp" || b.kind == "belt_overflow"); s.Trees.Clear();
                    s.Grove(new Vec2(-30, -7), 4); s.Buildings.Add(("lumber_camp", new Vec2(-25, -3), 0)); s.Grove(new Vec2(-30, 9), 4); s.Buildings.Add(("lumber_camp", new Vec2(-25, 9), 0));
                    s.Belts.Clear();
                    s.Belts.Add(new List<Vec2> { new Vec2(-24.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -0.5f), new Vec2(-3.5f, -0.5f) });
                    s.Belts.Add(new List<Vec2> { new Vec2(-24.5f, 8.5f), new Vec2(-3.5f, 8.5f), new Vec2(-3.5f, 3.5f) });
                    if (!fed) s.Buildings.Add(("sawmill", new Vec2(20, 20), 0));
                    return s;
                }
                // at fire level 1, whose next level asks planks (a scene starts at level 3)
                (Sim sim, PlanBot bot) PlayLow(Scene scene, Func<PlanBot, string, double> score, int seconds)
                {
                    var sm = scene.Make(set); sm.Apply(new DebugSetCoreLevel(1));
                    var b = new PlanBot(sm, new PlanBot.Plan { Name = "test", Scorer = score });
                    for (int t = 0; t < seconds * SimTime.TicksPerSecond; t++) { b.Step(); sm.Tick(); }
                    return (sm, b);
                }
                string Say(PlanBot b) => string.Join("; ", b.Log.Where(l => l.Contains("need:planks") || l.StartsWith("[belts]")).TakeLast(4)) + " | " + string.Join("; ", b.Skipped.Where(l => l.Contains("planks")).TakeLast(4));
                Func<PlanBot, string, double> planks = (_, c) => c == "need:planks" ? 1 : 0;
                var (sim, bot) = PlayLow(Rich(true), (b, c) => c == "need:income" && Acts(b, c) < 1 ? 2 : planks(b, c), 200);
                var mills = Standing(sim, "sawmill").ToList();
                if (mills.Count != 2) return $"{mills.Count} sawmills, two wanted; {Say(bot)}";
                var dry = mills.Where(m => sim.World.Buildings.TryResolve(m.id, out int x) && sim.World.Buildings.items[x].Stall == StallReason.NoInput).ToList();
                if (dry.Count > 0) return $"a sawmill with no wood at {At(dry)}; {Say(bot)}";
                var (sim2, bot2) = PlayLow(Rich(false), (b, c) => c == "need:income" && Acts(b, c) < 1 ? 2 : planks(b, c), 120);
                if (Standing(sim2, "sawmill").Count() != 1) return "a second sawmill while the first gets no wood";
                return bot2.Skipped.Any(l => l.Contains("need:planks") && l.Contains("first sawmill")) ? null : "nothing says why no second: " + Say(bot2);
            }),
            // Design, round 72 and 81: the fire's next level took 500 wood and 300 planks in the middle of a day that still lacked towers. With the bill in
            // the pile and tonight's gap open, the towers go first, the fire after; with no monsters coming the fire grows at once.
            ("need:grow waits-for-tonights-towers", set =>
            {
                // 26 Nov (FTT-168): the pile is read from the rows. 505 wood was typed when tonight's best tower cost more than the 305 left after the
                // fire's bill; now it is the 40 wood arrow tower, so the busy day gets the fire's bill plus one wood short of that tower (the bot is right
                // to grow the fire when both fit). The calm day keeps 505.
                int BusyWood(Sim s)
                {
                    var T = s.Content.Tables; var bill = s.Content.HearthfireLevels[0].ToNext; int wood = T.Items.Find("wood");
                    return bill.Where(x => x.item == wood).Sum(x => x.count) + (int)T.Buildings[T.FindBuilding("arrow_tower")].Cost.Count(wood) - 1;
                }
                (int tower, int grow, string said) Run(int husks)
                {
                    var scene = OpenLine(husks > 0 ? BusyWood(OpenLine(505).Make(set)) : 505); scene.Pile["plank"] = 305; if (husks > 0) scene.Night1.Add(("husk", husks));
                    var sim = scene.Make(set); sim.Apply(new DebugSetCoreLevel(1));
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "arrow_tower" }, Scorer = (_, c) => c == "need:grow" ? 2 : c == "need:damage" && husks > 0 ? 1 : 0 });   // the calm day asks no towers: the counter would spend the wood
                    int tower = -1, grow = -1;
                    for (int t = 0; t < 120 * SimTime.TicksPerSecond; t++)
                    {
                        bot.Step(); sim.Tick();
                        if (tower < 0 && Standing(sim, "arrow_tower").Any()) tower = t;
                        if (grow < 0 && bot.Log.Any(l => l.StartsWith("[grow]"))) grow = t;
                    }
                    return (tower, grow, string.Join("; ", bot.Log.Where(l => l.StartsWith("[need") || l.StartsWith("[grow]")).Take(4)) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("need:")).TakeLast(4)));
                }
                var busy = Run(40); var calm = Run(0);
                if (calm.grow < 0) return "with no monsters coming the fire never grew: " + calm.said;
                if (busy.tower < 0) return "no tower in a day with an open gap: " + busy.said;
                if (busy.grow >= 0 && busy.grow < busy.tower) return $"the fire grew at {busy.grow / 20} s, the first tower at {busy.tower / 20} s: " + busy.said;
                return busy.said.Contains("need:grow") ? null : "nothing says why the fire waits: " + busy.said;
            }),
            ("need:stone offered-when-it-can-and-laid-to-its-end", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                (Sim sim, PlanBot bot, int before, int at2) Run(int planks, int level, bool allow)
                {
                    var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 400, ["plank"] = planks };
                    var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string>(allow ? new[] { "lumber_camp", "arrow_tower", "mine", "mason" } : new[] { "lumber_camp", "arrow_tower" }), Scorer = (b, c) => c == "need:stone" && Acts(b, c) < 1 ? 5 : 0 });
                    bot.Live = SenseRules.LiveRifts(sim, dir);
                    for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    int before = bot.SpotsLeft("need:stone"); if (level > 1) sim.Apply(new DebugSetCoreLevel(level));
                    for (int t = 0; t < 12 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    int at2 = Acts(bot, "need:stone");
                    for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    return (sim, bot, before, at2);
                }
                string Said(PlanBot b) => string.Join("; ", b.Skipped.Where(l => l.Contains("need:stone")).TakeLast(3)) + " | " + string.Join("; ", b.Log.Where(l => l.StartsWith("[need:stone]")).TakeLast(2));
                var go = Run(60, 2, true);
                if (go.before != 0) return $"offered at fire level 1: {go.before}";
                if (!Standing(go.sim, "mine").Any() || !Standing(go.sim, "mason").Any()) return "no chain at level 2: " + Said(go.bot);
                if (!go.bot.Facts().Any(f => f.Name == "need:stone" && f.Value == 1)) return "the chain is not done: " + Said(go.bot);
                var poor = Run(4, 2, true);
                if (Standing(poor.sim, "mine").Any() || !Said(poor.bot).Contains("not_enough_plank")) return "with 4 planks: " + Said(poor.bot);
                return Run(60, 2, false) is var barred && Acts(barred.bot, "need:stone") == 0 && barred.bot.SpotsLeft("need:stone") == 0 ? null : "offered with the kinds barred";
            }),
            // His "a sawmill that stands and gets no wood": it says so and mill:dry counts.
            ("need:planks dry-mill-says-so", set =>
            {
                var scene = OpenLine(100); scene.Buildings.Add(("sawmill", new Vec2(8, -3), 0));
                var (sim, bot) = PlayNeeds(set, scene, (_, _) => 0, 90);
                float dry = bot.FactsFresh().First(f => f.Name == "mill:dry").Value;
                if (dry < 25) return $"mill:dry reads {dry:0} after 90 s with no wood";
                return bot.Skipped.Any(l => l.Contains("gets no wood")) ? null : "nothing said: " + string.Join("; ", bot.Skipped);
            }),
        };
    }
}
