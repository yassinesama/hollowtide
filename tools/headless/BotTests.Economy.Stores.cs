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
    /// The bot tests of economy: unloaders, storehouses, outlets and the arrow workshop.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] EconomyStoresTests =
        {
            // His "the unloader floods the belt when the attack comes" (design, 24 Nov): a full pile, an empty line, dusk: the towers fill from the pile, the unloader
            // rests by day and once they are full, and while the pile is under 100; nothing is laid while all are full.
            ("economy unloader-fills-a-short-line", set =>
            {
                string? Run1(int wood, bool empty, out string got)
                {
                    var scene = FullLine(wood); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                    scene.Night1.Add(("runner", 2)); scene.Rift = new Vec2(2, -58);
                    var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); int at = sim.State.ItemIndex("wood");
                    // 26 Nov (FTT-168): full and empty are shares of the tower's store (rules 119 and the 30 shot stores), not 100 typed
                    int Max(int q) => sim.World.StoreOf(sim.State.Buildings.Items[q], sim.Content.Tables.Buildings[sim.State.Buildings.Items[q].Kind], wi);
                    void Shots(float share) { for (int q = 0; q < sim.State.Buildings.High; q++) if (sim.State.Buildings.IsAlive(q) && sim.State.IsTower(sim.State.Buildings.Items[q])) sim.State.Buildings.Items[q].Shots[wi] = (int)(Max(q) * share); }
                    int[] Held() => Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); return sim.World.Buildings.items[q].Shots[wi] * 100 / Math.Max(1, Max(q)); }).ToArray();
                    int byDay = 0, dark = 0, filled = -1, low = 9999;
                    for (int t = 0; t < 700 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2; t++)
                    {
                        if (sim.State.Clock.Phase == Phase.Day) { Shots(1); if (Standing(sim, "unloader").Any()) byDay++; }
                        else if (dark++ == 0) { Shots(empty ? 0.6f : 1); foreach (var m in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(m.id, true)); }   // the camp rests, so what comes is the pile's
                        bot.Step(); bot.Credit.Observe(sim.Tick());
                        low = Math.Min(low, (int)sim.State.PileByItem[at]);
                        if (dark > 0 && filled < 0 && Held().All(h => h >= 90)) filled = dark / 20;
                    }
                    got = $"wood {wood}, empty {empty}: unloaders {Standing(sim, "unloader").Count()} (by day {byDay}), all full after {filled} s of dark ({dark / 20} s), held {string.Join(" ", Held())}, pile lowest {low}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[unloader]")).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " why " + bot.LastUnloadWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("unloader")).TakeLast(2));
                    Console.WriteLine("     " + got);
                    return null;
                }
                Run1(900, true, out var a); Run1(900, false, out var b); Run1(0, true, out var c);
                if (a.Contains("unloaders 0") || a.Contains("after -1")) return a;
                if (!a.Contains("by day 0")) return "it stood by day: " + a;
                if (!b.Contains("unloaders 0")) return "laid with every tower full: " + b;
                return c.Contains("unloaders 0") ? null : "laid with a low pile: " + c;
            }),
            // His stone arrows through the cache (26 Nov, card bot-storage A1): three arrow towers on one wood line, stone in the ground near the base. The bot
            // builds the workshop by itself: a mine, the combiner fed with the pile's wood by an unloader, its arrows into a storehouse of their own, a belt
            // out of the storehouse onto the line. The towers get stone arrows, none go to the fire, no wrong goods reach a tower, and once the towers are
            // full the storehouse keeps what is made.
            ("economy arrows-through-the-storehouse", set =>
            {
                var s = OpenLine(900); s.Pile["plank"] = 200; s.Pile["block"] = 20; s.Rift = new Vec2(2, -58); s.Walls.Clear(); s.Options = new SimOptions { HeroDoesNotAttack = true };
                foreach (var q in new[] { new Vec2(-16, 8), new Vec2(10, 10), new Vec2(18, 4) }) s.Quarries.Add(q);
                s.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -19.5f) }; float y = -19.5f;
                foreach (float ty in new[] { -19.5f, -23.5f, -27.5f }) { s.Buildings.Add(("belt_junction", new Vec2(-4.5f, ty), 0)); s.Buildings.Add(("arrow_tower", new Vec2(-3, ty + 0.5f), 0)); if (ty != y) s.Belts.Add(new List<Vec2> { new Vec2(-4.5f, y), new Vec2(-4.5f, ty) }); y = ty; }
                var sim = s.Make(set); var T = sim.Content.Tables; int wi = T.Items.Find("wood"), ai = T.Items.Find("stone_arrow");
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "combiner", "storehouse", "unloader", "belt_filter" }, Scorer = (_, _) => 0 });   // FTT-397: the filter on the maker's out belt
                bool shoot = true;   // the towers use their wood every 10 s, as in a fight, so the line moves
                void Go(int secs) { for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { if (t % 20 == 0) { if (sim.State.Clock.Phase != Phase.Day) sim.Apply(new DebugSkipNight()); sim.Apply(new DebugFireImmortal(true)); } if (shoot && sim.TickCount % 200 == 0) FillTowers(sim, wi, 0); bot.Step(); sim.Tick(); } }
                (int w, int a)[] Held() => Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); var b = sim.World.Buildings.items[q]; return (b.Shots[wi], b.Shots[ai]); }).ToArray();
                int half = T.Buildings[T.FindBuilding("arrow_tower")].FeedByItem[ai].StoreMax / 2;
                int secs = 0; for (; secs < 900 && (Held().Length != 3 || Held().Any(h => h.a < half)); secs += 5) Go(5);
                int Stock() => Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[ai] : 0);
                string got() => $"after {secs} s: held " + string.Join(" ", Held().Select(h => $"w{h.w}/a{h.a}")) + $", storehouse {Stock()} arrows, fire's share {sim.World.FireShare(ai)}; mine {Stall(sim, "mine")}, unloader {Stall(sim, "unloader")}, combiner {Stall(sim, "combiner")}, storehouse {Stall(sim, "storehouse")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[arrows]")).TakeLast(6).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("arrows")).Select(l => l.Substring(l.IndexOf("arrows"))).Distinct().Take(8));
                Console.WriteLine("     " + got());
                foreach (var kind in new[] { "mine", "unloader", "combiner", "storehouse" }) if (!Standing(sim, kind).Any()) return $"no {kind}: " + got();
                if (Held().Length != 3 || Held().Any(h => h.a == 0)) return "a tower has no stone arrows: " + got();
                if (sim.World.FireShare(ai) > 0) return "stone arrows went to the fire: " + got();
                if (PlanBot.WrongRoutes(sim).Count > 0) return "a wrong route: " + got();
                // the towers are full: what the combiner makes now stays in the storehouse
                shoot = false; Go(90); Console.WriteLine("     then: " + got());
                return Stock() > 0 ? null : "the storehouse keeps nothing with the towers full: " + got();
            }),
            // His iron arrows (26 Nov, card bot-iron-arrows, left from FTT-116): on the abbey at fire level 3 with iron in the pile, the arrow workshop
            // the bot builds for stone arrows is also handed the pile's iron, so its maker makes iron arrows (it takes the better recipe whose inputs are
            // all there) and they reach a tower by the workshop's line.
            ("economy iron-arrows-reach-a-tower", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 400, ["block"] = 300, ["iron"] = 300 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "combiner", "storehouse", "unloader", "belt_filter" }, Scorer = (_, _) => 0 });   // FTT-397: the filter on the maker's out belt
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int ia = sim.State.ItemIndex("iron_arrow"), sa = sim.State.ItemIndex("stone_arrow");
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(3));
                int Held(int item) => Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower")).Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Shots[item] : 0);
                int most = 0, stoneMost = 0, secs = 0;
                for (; secs < 900 && most == 0; secs++)
                    for (int t = 0; t < SimTime.TicksPerSecond; t++)
                    {
                        if (t == 0) { if (sim.State.Clock.Phase != Phase.Day) sim.Apply(new DebugSkipNight()); sim.Apply(new DebugFireImmortal(true)); }
                        bot.Step(); sim.Tick();
                        if (t == 0) { most = Math.Max(most, Held(ia)); stoneMost = Math.Max(stoneMost, Held(sa)); }
                    }
                string got = $"after {secs} s: iron arrow shots in towers {most}, stone arrow shots {stoneMost}, fire share iron arrows {sim.World.FireShare(ia)} stone arrows {sim.World.FireShare(sa)}, iron in the pile {sim.State.PileByItem[sim.State.ItemIndex("iron")]:0}; combiner {Stall(sim, "combiner")}, unloader {Stall(sim, "unloader")}, mine {Stall(sim, "mine")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[arrows]")).TakeLast(6).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("arrows")).Select(l => l.Substring(l.IndexOf("arrows"))).Distinct().Take(4)) + " why " + bot.LastArrowsWhy;
                Console.WriteLine("     " + got);
                if (!Standing(sim, "combiner").Any()) return "no workshop: " + got;
                if (PlanBot.WrongRoutes(sim).Count > 0) return "a wrong route: " + got;
                return most > 0 ? null : got;
            }),
            // The workshop's arrows go to towers, not into the fire (26 Nov, card arrows-to-towers, found on FTT-201): on the abbey the workshop joined
            // the start belt, which ends at the fire, and 757 stone arrows of 900 s fed the fire. Red before (468 in 600 s), green with the belt into a tower.
            ("economy workshop-arrows-not-into-the-fire", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 400, ["block"] = 300 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                PlanBot? bot = null; bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "combiner", "storehouse", "unloader" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 3 ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int sa = sim.State.ItemIndex("stone_arrow"), wi = sim.Content.Tables.Items.Find("wood");
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                int Held() => Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower")).Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Shots[sa] : 0);
                int most = 0;
                for (int secs = 0; secs < 600; secs++)
                    for (int t = 0; t < SimTime.TicksPerSecond; t++)
                    {
                        if (t == 0) { if (sim.State.Clock.Phase != Phase.Day) sim.Apply(new DebugSkipNight()); sim.Apply(new DebugFireImmortal(true)); if (secs % 10 == 0) FillTowers(sim, wi, 0); }
                        bot.Step(); sim.Tick();
                        if (t == 0) most = Math.Max(most, Held());
                    }
                int fire = sim.World.FireShare(sa), stored = Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[sa] : 0);
                string got = $"stone arrows into the fire {fire}, most held by towers {most} shots, in storehouses {stored}; combiner {Stall(sim, "combiner")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[arrows]")).TakeLast(4).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " why " + bot.LastArrowsWhy;
                Console.WriteLine("     " + got);
                if (!Standing(sim, "combiner").Any()) return "no workshop: " + got;
                if (most == 0) return "no stone arrows in a tower: " + got;
                return fire <= 10 ? null : got;
            }),
            // His overflow rule at the end of a tower line (arrow chain, 24 Nov): a line of full towers stands still, the camp stops, nothing passes. With the outlet
            // the surplus reaches the pile; a tower that empties is fed first and is full again, the others not left short.
            ("economy outlet-at-the-end-of-a-line", set =>
            {
                var scene = FullLine(400); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };   // the camp's belt feeds the towers only
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"), at = sim.State.ItemIndex("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                for (int i = 0; i < 100 && !bot.Log.Any(l => l.StartsWith("[outlet]") && l.Contains("gives what")); i++) Go(1);
                int before = sim.State.PileByItem[at]; Go(40); int came = sim.State.PileByItem[at] - before;
                string got = $"wood into the pile in 40 s {came}; camp {Stall(sim, "lumber_camp")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[outlet]")).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " why " + bot.LastOutletWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("outlet")).TakeLast(2));
                Console.WriteLine("     " + got);
                if (came < 15) return got;
                foreach (var x in Standing(sim, "arrow_tower")) if (sim.World.Buildings.TryResolve(x.id, out int q)) sim.World.Buildings.items[q].Shots[wi] = StoreOfSlot(sim, q, wi) * 4 / 10;
                int p0 = sim.State.PileByItem[at]; Go(60);
                var held = Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); return sim.World.Buildings.items[q].Shots[wi]; }).ToArray();
                bool allFull = Standing(sim, "arrow_tower").All(x => sim.World.Buildings.TryResolve(x.id, out int q) && TowerFull(sim, q, wi));
                return allFull ? null : $"towers not filled first: {string.Join(" ", held)} after 60 s, {sim.State.PileByItem[at] - p0} wood to the pile; " + got;
            }),
            // His "also send to storage if overflow" (26 Nov, card bot-storage A2): a line of full towers whose camp stands full ends through an overflow into a
            // storehouse of its own good, beside its end, not into the fire. Its tower is fed first; what is left fills the storehouse, the fire's share stays.
            ("economy outlet-into-a-storehouse", set =>
            {
                var scene = FullLine(400); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "storehouse" }, Scorer = (_, _) => 0 });
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                int Stock() => Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[wi] : 0);
                for (int i = 0; i < 120 && !bot.Log.Any(l => l.StartsWith("[outlet]") && l.Contains("gives what")); i++) Go(1);
                int fire0 = sim.World.FireShare(wi); Go(40);
                string got() => $"storehouses {Standing(sim, "storehouse").Count()} holding {Stock()} wood, fire's share {fire0} to {sim.World.FireShare(wi)}; camp {Stall(sim, "lumber_camp")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[outlet]")).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " why " + bot.LastOutletWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("outlet")).TakeLast(2));
                Console.WriteLine("     " + got());
                if (Stock() < 15 || sim.World.FireShare(wi) > fire0) return got();
                foreach (var x in Standing(sim, "arrow_tower")) if (sim.World.Buildings.TryResolve(x.id, out int q)) sim.World.Buildings.items[q].Shots[wi] = StoreOfSlot(sim, q, wi) * 4 / 10;
                Go(60);
                bool allFull = Standing(sim, "arrow_tower").All(x => sim.World.Buildings.TryResolve(x.id, out int q) && TowerFull(sim, q, wi));
                return allFull ? null : "towers not filled first: " + got();
            }),
            // His "unloader for the winter" (26 Nov, card bot-storage-rest A3): the storehouse at a line's end is the line's winter reserve. By summer it
            // only fills (it gives nothing); its belt out is laid into the line by day; in the coldest season's dark, with towers short, it gives them its
            // stock, and the fire's unloader is not laid for the towers it serves.
            ("economy storehouse-feeds-the-line-in-winter", set =>
            {
                var scene = FullLine(900); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "storehouse", "unloader" }, Scorer = (_, _) => 0 });
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                int Stock() => Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[wi] : 0);
                int Max(int q) => sim.World.StoreOf(sim.State.Buildings.Items[q], sim.Content.Tables.Buildings[sim.State.Buildings.Items[q].Kind], wi);
                string got() => $"storehouse holds {Stock()}, unloaders {Standing(sim, "unloader").Count()}, day {sim.State.Clock.Day} {sim.State.Clock.Phase} season {sim.State.Clock.SeasonIndex}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[unloader]") || (l.StartsWith("[outlet]") && l.Contains("gives what"))).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " why " + bot.LastUnloadWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("unloader")).TakeLast(2));
                // summer by day: the storehouse fills, and its belt into the line is laid but gives nothing
                for (int i = 0; i < 170 && sim.State.Clock.Phase == Phase.Day && !(Stock() >= 30 && bot.Log.Any(l => l.StartsWith("[unloader]") && l.Contains("storehouse"))); i++) Go(1);
                Console.WriteLine("     summer: " + got());
                if (Stock() < 30 || !bot.Log.Any(l => l.StartsWith("[unloader]") && l.Contains("storehouse"))) return "no reserve laid by day: " + got();
                int kept = Stock(); Go(20);
                if (Stock() < kept) return $"the reserve gave in summer ({kept} to {Stock()}): " + got();
                // winter dark, towers at 40 percent, the camp at rest: what reaches them is the storehouse's
                string cold = sim.Content.Calendar.Seasons.OrderBy(s => s.RegrowMultiplier).First().Name;
                void Winter() { if (sim.State.Clock.Phase != Phase.Night) sim.Apply(new DebugSetPhase("Night")); sim.Apply(new DebugSetSeason(cold)); }   // a night with no monster ends at once: held by hand
                Winter();
                foreach (var m in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(m.id, true));
                foreach (var x in Standing(sim, "arrow_tower")) if (sim.World.Buildings.TryResolve(x.id, out int q)) sim.World.Buildings.items[q].Shots[wi] = Max(q) * 4 / 10;
                kept = Stock(); for (int i = 0; i < 40; i++) { Winter(); Go(1); }
                Console.WriteLine("     winter: " + got());
                if (Stock() >= kept) return $"the reserve gave nothing in winter ({kept} to {Stock()}): " + got();
                if (Standing(sim, "unloader").Any()) return "the fire's unloader was laid for towers the storehouse serves: " + got();
                return null;
            }),
            // Probe, round 91: 11 of 18 line ends were closed by the bot's own belts and open with one to three bridges. A running belt rings the line's end: the outlet
            // rides over it, the surplus reaches the pile and the ring's own goods stay on it (no item of the line on the ring, none of the ring's on the outlet).
            ("economy outlet-rides-over-a-belt", set =>
            {
                var scene = FullLine(400); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                scene.Belts.Add(new List<Vec2> { new Vec2(-5.5f, -5.5f), new Vec2(-6.5f, -5.5f), new Vec2(-6.5f, -22.5f), new Vec2(1.5f, -22.5f), new Vec2(1.5f, -5.5f), new Vec2(-3.5f, -5.5f) });   // a belt all the way round it
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"), at = sim.State.ItemIndex("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "storehouse" }, Scorer = (_, _) => 0 });   // the end into a storehouse barred: this is the way to the base over bridges (card bot-storage)
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                for (int i = 0; i < 110 && !bot.Log.Any(l => l.StartsWith("[outlet]") && l.Contains("gives what")); i++) Go(1);
                int before = sim.State.PileByItem[at]; Go(60); int came = sim.State.PileByItem[at] - before; int bridges = 0; for (int c = 0; c < sim.World.Grid.CellCount; c++) if (sim.World.BridgeOn(c) >= 0) bridges++;
                string got = $"wood into the pile in 60 s {came}, bridges {bridges}, wrong routes {PlanBot.WrongRoutes(sim).Count}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[outlet]")).Select(l => l.Substring(0, Math.Min(90, l.Length)))) + " why " + bot.LastOutletWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("outlet")).TakeLast(1));
                Console.WriteLine("     " + got);
                return came >= 20 && bridges > 0 && PlanBot.WrongRoutes(sim).Count == 0 ? null : got;
            }),
            // Design, 24 Nov (the arrow chain through the pile): the unloader gives its line's towers the best ammunition the pile holds, by the rows' damage an item;
            // wood when there is none or it has run out, and no arrow is sent to a tower that is full of them.
            ("economy unloader-gives-the-best-ammunition", set =>
            {
                string Run1(int arrows, out int[] held, out int[] wood, out int left)
                {
                    var scene = FullLine(900); scene.Pile["plank"] = 60; if (arrows > 0) scene.Pile["stone_arrow"] = arrows; scene.Walls.Clear(); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                    scene.Night1.Add(("runner", 2)); scene.Rift = new Vec2(2, -58);
                    var sim = scene.Make(set); var T = sim.Content.Tables; int wi = T.Items.Find("wood"), ai = T.Items.Find("stone_arrow"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                    bool dark = false;
                    for (int t = 0; t < 700 * SimTime.TicksPerSecond && !(dark && sim.State.Clock.Phase == Phase.Day); t++)
                    {
                        // 26 Nov (FTT-168): shares of the tower's store (stores went 100 to 30 shots), read back as a hundredth of it
                        if (sim.State.Clock.Phase == Phase.Day) { for (int q = 0; q < sim.State.Buildings.High; q++) if (sim.State.Buildings.IsAlive(q) && sim.State.IsTower(sim.State.Buildings.Items[q])) sim.State.Buildings.Items[q].Shots[wi] = sim.World.StoreOf(sim.State.Buildings.Items[q], T.Buildings[sim.State.Buildings.Items[q].Kind], wi) * 6 / 10; }
                        else if (!dark) { dark = true; foreach (var m in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(m.id, true)); }
                        bot.Step(); bot.Credit.Observe(sim.Tick());
                    }
                    int[] Of(int item) => Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); var b = sim.World.Buildings.items[q]; return b.Shots[item] * 100 / Math.Max(1, sim.World.StoreOf(b, T.Buildings[b.Kind], item)); }).ToArray();
                    held = Of(ai); wood = Of(wi); left = (int)sim.State.PileByItem[sim.State.ItemIndex("stone_arrow")];
                    string got = $"arrows in the pile {arrows}: towers hold arrows {string.Join(" ", held)} wood {string.Join(" ", wood)}, left {left}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[unloader]") && !l.Contains("lays")).Select(l => l.Substring(0, Math.Min(110, l.Length))));
                    Console.WriteLine("     " + got); return got;
                }
                string a = Run1(200, out var ha, out var wa, out int la), b = Run1(0, out var hb, out var wb, out _), c = Run1(8, out var hc, out var wc, out int lc);
                if (ha.Sum() < 60) return "the best in the pile is not given: " + a;
                // 26 Nov (FTT-168): with 30 shot stores the night empties a tower faster than one unloader refills it, so "wood as before" is the
                // unloader giving wood (its own line says so), not a tower found nine tenths full at dawn
                if (hb.Any(h => h > 0) || !b.Contains("gives wood")) return "no arrows: wood as before, " + b;
                return lc == 0 && hc.Sum() > 0 && (wc.Any(w => w >= 90) || c.Contains("gives wood")) ? null : "arrows run out, then wood: " + c;
            }),
        };
    }
}
