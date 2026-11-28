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
    /// The bot tests of cover: towers that cover the road.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] CoverTests =
        {
            // The coverage arithmetic in damage (his "use dmg as a proxy instead of tower itself"): the abbey's night 2 (70 runners in three groups
            // 30 s apart) is a blast need; 2 fed arrow towers leave a blast gap, the script's pick for it is the volley tower, and 2 fed volley
            // towers close it.
            ("cover night-2-blast-gap", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var T = sim.Content.Tables; var rows = PlanBot.WaveRows(sim, 2);
                int arrow = T.FindBuilding("arrow_tower"), volley = T.FindBuilding("volley_tower");
                var kinds = new List<int> { arrow, volley };
                var a = PlanBot.Cover(T, sim.Content.Hero, rows, new List<int> { arrow, arrow }, kinds);
                var b = PlanBot.Cover(T, sim.Content.Hero, rows, new List<int> { volley, volley }, kinds);
                var (pick, n) = PlanBot.BestFor(T, a, "blast", kinds);
                string got = $"2 arrows: blast need {a.ByKind["blast"].need:0} have {a.ByKind["blast"].have:0}, pick {(pick >= 0 ? T.Buildings[pick].Name : "none")} x{n}; 2 volleys: blast have {b.ByKind["blast"].have:0}";
                Console.WriteLine("     cover: " + got);
                return a.ByKind["blast"].gap > 0 && pick == volley && b.ByKind["blast"].gap <= 0.125f * b.ByKind["blast"].need ? null : got;
            }),
            // His "2 arrow tower today might be 4 tomorrow if we half the dmg": the same wave and stage, the arrow tower's damage halved in this
            // game's rows: the script stands about twice as many to close the same need.
            ("cover halved-damage-doubles-the-towers", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var T = sim.Content.Tables; var rows = PlanBot.WaveRows(sim, 2);
                int arrow = T.FindBuilding("arrow_tower"); var kinds = new List<int> { arrow };
                var (_, n1) = PlanBot.BestFor(T, PlanBot.Cover(T, sim.Content.Hero, rows, new List<int>(), kinds), "blast", kinds);
                int wood = T.Items.Find("wood"); T.Buildings[arrow].FeedByItem[wood].Damage *= 0.5f;
                var (_, n2) = PlanBot.BestFor(T, PlanBot.Cover(T, sim.Content.Hero, rows, new List<int>(), kinds), "blast", kinds);
                T.Buildings[arrow].FeedByItem[wood].Damage *= 2f;
                return n2 >= 2 * n1 - 1 && n2 <= 2 * n1 + 1 ? null : $"arrow towers to close night 2: {n1} at full damage, {n2} at half";
            }),
            // "9 to 11 arrow towers stand, only the map's own fires ... and your coverage facts count them as cover" (23 Nov): a tower counts for the
            // time the monsters spend in its reach. Eight fed arrow towers behind the fire add nothing to the map tower; eight at the wall add eight.
            ("cover only-what-can-shoot-them", set =>
            {
                // eight free places 2 m apart, nearest "near" first, for which ok holds
                List<Vec2> Free(Vec2 near, Func<Sim, Vec2, bool> ok)
                {
                    var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                    mj["startPile"] = new JObject { ["wood"] = 3000 };
                    var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1); var got = new List<Vec2>();
                    for (int t = 0; t < 40; t++) sim.Tick();
                    foreach (var p in Enumerable.Range(-30, 61).SelectMany(x => Enumerable.Range(-40, 81).Select(y => new Vec2(x, y))).OrderBy(p => Vec2.Dist(p, near)))
                    {
                        if (got.Count == 8) break;
                        if (got.Any(q => Math.Abs(q.x - p.x) < 3 && Math.Abs(q.y - p.y) < 3) || !ok(sim, p)) continue;
                        var chk = sim.Check(new PlaceBuilding("arrow_tower", p, 0));
                        if (chk.Ok || chk.Reason == Reasons.WalkToBuild) got.Add(p);
                    }
                    return got;
                }
                var stack = new Vec2(2.5f, -18);
                (float have, float worth, int fed) Of(List<Vec2>? at)
                {
                    var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                    var bs = (JArray)mj["prebuilt"]!["buildings"]!;
                    if (at != null) foreach (var p in at) bs.Add(new JObject { ["kind"] = "arrow_tower", ["pos"] = new JArray(p.x, p.y), ["rotation"] = 0, ["fill"] = 1.0 });
                    var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                    for (int t = 0; t < 5 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    var walker = sim.Content.Tables.Enemies[PlanBot.WaveRows(sim, 1)[0].Enemy];
                    return (bot.CoverNight(0).Have, bot.TowersWorth(walker, PlanBot.NightFloor), Standing(sim, "arrow_tower").Count());
                }
                var map = Of(null);
                // by the fire, none of the road outside the wall in reach (20 m; 25 on high ground); at the wall, on the high ground that sees the stack point
                var fire = Of(Free(new Vec2(0, 8), (sim, p) => SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), null).All(q => Vec2.Dist(q, p) > 26) && Vec2.Dist(p, stack) > 26));
                var wall = Of(Free(stack, (sim, p) => Vec2.Dist(p, stack) < 18 && sim.World.InSightAt(new Building { Kind = sim.Content.Tables.FindBuilding("arrow_tower"), Pos = p }, stack)));
                string got = $"towers' worth (and damage a second): the map tower {map.worth:0.00} ({map.have:0.0}), eight more by the fire {fire.worth:0.00} ({fire.have:0.0}), eight more at the wall {wall.worth:0.00} ({wall.have:0.0}); standing {map.fed}, {fire.fed}, {wall.fed}";
                Console.WriteLine("     cover: " + got);
                if (fire.fed != map.fed + 8 || wall.fed != map.fed + 8) return "towers missing: " + got;
                if (map.worth < 0.9f) return "the map tower at the wall does not count: " + got;
                if (Math.Abs(fire.worth - map.worth) > 0.25f || Math.Abs(fire.have - map.have) > 0.01f) return "towers by the fire count: " + got;
                // 26 Nov (FTT-168): a full tower with no line counts for the share of the night its store lasts (stores went 100 to 30 shots, 20 s of a
                // 30 s floor), so eight unfed towers at the wall add eight times that, read from the row
                var T = Scene.Start(300).Make(set).Content.Tables; var f = T.Buildings[T.FindBuilding("arrow_tower")].FeedByItem[T.Items.Find("wood")];
                float each = Math.Min(1, f.StoreMax / (f.ShotsPerSecond * PlanBot.NightFloor));
                return wall.worth - map.worth >= 7 * each && wall.have > 4 * map.have ? null : $"towers at the wall do not count (each full one {each:0.00}): " + got;
            }),
            // The held share is 0 with no tower, and counts the start tower that reaches the wall.
            ("cover held-share", set =>
            {
                float Of(Scene scene) { var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }); for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } return bot.Facts().First(f => f.Name == "cover:tonight:held").Value; }
                float none = Of(OpenLine(0)), one = Of(Scene.Start(0));
                return none == 0 && one > 0.5f ? null : $"no tower {none:0.00}, the start tower {one:0.00}";
            }),
            // Design's yes, 23 Nov: tonight's gap counts as closed only at zero while the pile pays the next answer. A night whose gap lies inside the
            // old eighth (found by its count of runners): with a pile it is there to close, with an empty one it counts as closed.
            ("cover tonight-closes-at-zero-when-paid", set =>
            {
                for (int n = 1; n <= 60; n++)
                {
                    (float gap, float need, bool asks) Of(int wood, int plank)
                    {
                        var scene = FullLine(wood); scene.Pile["plank"] = plank; scene.Night1.Add(("runner_baby", n));
                        var sim = scene.Make(set);
                        var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower" }, Scorer = (_, _) => 0 });
                        for (int t = 0; t < 75 * 20; t++) { bot.Step(); sim.Tick(); }   // past the minute a fresh tower counts by its line
                        var v = bot.CoverNight(0).ByKind.Values.OrderByDescending(x => x.gap).First();
                        return (v.gap, v.need, bot.GapToClose() != null);
                    }
                    var rich = Of(400, 60);
                    if (rich.gap <= 0.01f || rich.gap > 0.125f * rich.need) continue;
                    var poor = Of(0, 0);
                    return rich.asks && !poor.asks ? null : $"{n} runners, gap {rich.gap:0.0} of {rich.need:0.0}: asked with a pile {rich.asks}, with an empty pile {poor.asks} (gap {poor.gap:0.0})";
                }
                return "no count of baby runners leaves a gap inside an eighth";
            }),
            // "A tower with no shots counts as no cover; a branch that carries planks delivers 0" (design, 23 Nov): four volley towers in reach of the
            // wall on a sawmill's plank belt, a few shots left in each, count for those few shots; on a wood belt they count whole.
            ("cover a-plank-branch-feeds-nothing", set =>
            {
                (float worth, string lines, int spots) Of(string maker, int shots)
                {
                    var s = FullLine(500); s.Trees.Clear(); s.Grove(new Vec2(-18, -7), 4); s.Buildings.RemoveAll(b => b.kind == "arrow_tower" || b.kind == "lumber_camp");
                    s.Buildings.Add((maker, new Vec2(-9, -3), 0)); if (maker == "sawmill") s.Belts.RemoveAt(0);   // a sawmill gives on other tiles: its belt is routed below
                    foreach (float y in new[] { -9f, -13f }) foreach (float x in new[] { -6f, -3f }) s.Buildings.Add(("volley_tower", new Vec2(x, y), 0));
                    s.Pile["wood"] = 500; s.Pile["plank"] = 200; s.Night1.Add(("runner_baby", 30));
                    var sim = s.Make(set); var T = sim.Content.Tables; int wood = T.Items.Find("wood");
                    int mill = 0, fork = 0;
                    for (int b = 0; b < sim.State.Buildings.High; b++) if (sim.State.Buildings.IsAlive(b)) { var x = sim.State.Buildings.Items[b]; string n = T.Buildings[x.Kind].Name; if (n == "sawmill") mill = x.Id; if (n == "belt_overflow") fork = x.Id; }
                    if (mill != 0) { var way = sim.RouteBelt(mill, fork); if (!way.Ok || !sim.Apply(new PlaceBelt(new List<Vec2>(way.Points))).Ok) Console.WriteLine("     no plank belt: " + way.Reason); }
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "volley_tower" }, Scorer = (_, _) => 0 });
                    for (int t = 0; t < 20; t++) { bot.Step(); sim.Tick(); }
                    for (int b = 0; b < sim.State.Buildings.High; b++) if (sim.State.Buildings.IsAlive(b) && sim.State.IsTower(sim.State.Buildings.Items[b])) { sim.State.Buildings.Items[b].Shots[wood] = shots; }
                    for (int t = 0; t < 5 * 20; t++) { bot.Step(); sim.Tick(); }
                    var e = T.Enemies[T.FindEnemy("runner_baby")];
                    return (bot.TowersWorth(e, 30), string.Join(",", PlanBot.LinesOf(sim).Select(l => $"{l.Towers.Count} towers gives {l.Given:0}")), bot.SpotsLeft("need:damage"));
                }
                var planks = Of("sawmill", 1); var woods = Of("lumber_camp", 1);
                string got = $"planks: {planks.worth:0.00} (lines {planks.lines}, spots {planks.spots}), wood: {woods.worth:0.00} (lines {woods.lines}, spots {woods.spots})";
                Console.WriteLine("     cover: " + got);
                return planks.worth < 0.5f && woods.worth > 2 * Math.Max(0.1f, planks.worth) && planks.spots == 0 ? null : got;
            }),
            // "The coverage says night 4 is covered when it is not" (design, 23 Nov): rows that come inside one another's 30 s are one need, and a
            // tower's time is spent once.
            ("cover windows-of-the-wave", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var T = sim.Content.Tables; int runner = T.FindEnemy("runner"), arrow = T.FindBuilding("arrow_tower"), volley = T.FindBuilding("volley_tower");
                var kinds = new List<int> { arrow, volley };
                PlanBot.Coverage Of(List<WaveEntry> rows, params int[] towers) => PlanBot.Cover(T, sim.Content.Hero, rows, towers.ToList(), kinds);
                WaveEntry Row(int count, float at) => new WaveEntry { Enemy = runner, Count = count, Groups = 1, DelaySeconds = at };
                var bad = new List<string>();
                var n4 = Of(PlanBot.WaveRows(sim, 4)); Console.WriteLine($"     night 4: need {n4.Need:0.0}; by kind " + string.Join(", ", n4.ByKind.Select(x => $"{x.Key} {x.Value.need:0.0}")));
                float row = PlanBot.WaveRows(sim, 4).Max(r => r.Count * Math.Max(1, r.Groups) * T.Enemies[r.Enemy].Hp / PlanBot.NightFloor);   // the largest row alone: no number of the content here
                if (n4.Need < 1.2f * row) bad.Add($"night 4 needs {n4.Need:0.0}, its largest row alone {row:0.0}");
                float close = Of(new List<WaveEntry> { Row(20, 0), Row(20, 5) }).Need, far = Of(new List<WaveEntry> { Row(20, 0), Row(30, 60) }).Need, alone = Of(new List<WaveEntry> { Row(30, 0) }).Need;
                if (close <= Of(new List<WaveEntry> { Row(20, 0) }).Need * 1.5f) bad.Add($"two rows 5 s apart need {close:0.0}");
                if (Math.Abs(far - alone) > 0.1f) bad.Add($"two rows 60 s apart need {far:0.0}, the larger alone {alone:0.0}");
                foreach (var (what, night, towers) in new[] { ("8 arrows", 2, Enumerable.Repeat(arrow, 8).ToArray()), ("2 volleys", 2, new[] { volley, volley }), ("8 arrows", 3, Enumerable.Repeat(arrow, 8).ToArray()), ("8 arrows", 4, Enumerable.Repeat(arrow, 8).ToArray()) })
                {
                    var v = Of(PlanBot.WaveRows(sim, night), towers); Console.WriteLine($"     night {night}, {what}: need {v.Need:0.0} have {v.Have:0.0} gap {v.Gap:0.0}; " + string.Join(", ", v.ByKind.Select(x => $"{x.Key} {x.Value.need:0.0}/{x.Value.have:0.0}/{x.Value.gap:0.0}")));
                    if (night == 2 && v.Gap > 0.15f * v.Need) bad.Add($"night 2 with {what}: gap {v.Gap:0.0} of {v.Need:0.0}");
                    if (night == 4 && v.Gap <= 0) bad.Add($"night 4 with {what} reads covered");
                }
                return bad.Count == 0 ? null : string.Join("; ", bad);
            }),
            // Design, 24 Nov: a tower on stone arrows read its wood feed. A standing tower counts by the best feed it holds shots of.
            ("cover a-tower-counts-by-what-it-holds", set =>
            {
                static (float wood, float stone) scene0(ContentSet set)
                {
                    var T = FullLine(0).Make(set).Content.Tables; var k = T.Buildings[T.FindBuilding("arrow_tower")];
                    ShotKind w = k.FeedByItem[T.Items.Find("wood")], s = k.FeedByItem[T.Items.Find("stone_arrow")];
                    return (w.Damage * w.ShotsPerSecond, s.Damage * s.ShotsPerSecond);
                }
                float Of(int woodShots, int stoneShots)
                {
                    var scene = FullLine(300); scene.Night1.Add(("runner", 4000));
                    var sim = scene.Make(set); var T = sim.Content.Tables; int wood = T.Items.Find("wood"), stone = T.Items.Find("stone_arrow");
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                    for (int t = 0; t < 40; t++) sim.Tick();
                    for (int b = 0; b < sim.State.Buildings.High; b++) if (sim.State.Buildings.IsAlive(b) && sim.State.IsTower(sim.State.Buildings.Items[b])) { sim.State.Buildings.Items[b].Shots[wood] = woodShots; sim.State.Buildings.Items[b].Shots[stone] = stoneShots; }
                    return bot.CoverNight(0).Have;
                }
                float w = Of(100, 0), s = Of(0, 100), mixed = Of(50, 50);
                var rows = scene0(set); float ratio = rows.stone / rows.wood;   // from the rows, no ratio typed here
                string got = $"wood {w:0.0}, stone arrows {s:0.0}, both held {mixed:0.0}"; Console.WriteLine("     cover: " + got);
                return Math.Abs(s / w - ratio) < 0.02f * ratio && Math.Abs(mixed - Math.Max(w, s)) < 0.1f ? null : got + $"; the rows say {ratio:0.00}";
            }),
            // "Who opens the wall" (design, 24 Nov): night 4's exploders blow themselves up on it, so they have to fall on their way in reach, not in 30 s
            // at the wall. Their rows among the crowd raise the need, and the pick for it is what the rows give the most against them.
            ("cover exploders-fall-on-their-way", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var T = sim.Content.Tables; int arrow = T.FindBuilding("arrow_tower"), volley = T.FindBuilding("volley_tower"); var kinds = new List<int> { arrow, volley };
                WaveEntry Row(string e, int count, float at) => new WaveEntry { Enemy = T.FindEnemy(e), Count = count, Groups = 1, DelaySeconds = at };
                var rows = new List<WaveEntry> { Row("runner", 32, 30), Row("exploder", 6, 45) }; float reach = T.Buildings[arrow].Range;
                PlanBot.Coverage Of(List<WaveEntry> r, bool walk) => PlanBot.Cover(T, sim.Content.Hero, r, Enumerable.Repeat(arrow, 8).ToList(), kinds, PlanBot.NightFloor, walk ? e => reach / e.Speed : null);
                var before = Of(rows, false); var now = Of(rows, true); var alone = Of(new List<WaveEntry> { Row("exploder", 6, 45) }, true); var runners = Of(new List<WaveEntry> { Row("runner", 32, 30) }, true);
                var (pick, n) = PlanBot.BestFor(T, alone, "blast", kinds); if (pick < 0) (pick, n) = PlanBot.BestFor(T, alone, "single", kinds);
                string got = $"need {before.Need:0} to {now.Need:0}, gap {before.Gap:0} to {now.Gap:0}; exploders alone need {alone.Need:0} have {alone.Have:0} gap {alone.Gap:0}, pick {(pick < 0 ? "none" : T.Buildings[pick].Name)} x{n}; runners alone {runners.Need:0}";
                Console.WriteLine("     cover: " + got);
                return now.Need > before.Need * 1.3f && now.Gap > before.Gap && Math.Abs(runners.Need - 64) < 1 && alone.Need > 3 * 6 * 80 / PlanBot.NightFloor ? null : got;
            }),
            // Design, 24 Nov: night 8 sends two bosses and the cover added one, in the first window, with nothing of what they spawn. Every boss comes as a
            // row at its own time with what its row spawns; the ox's need stands beside the crowd's, it does not take its place.
            ("cover every-boss-and-what-it-spawns", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                for (int t = 0; t < 40; t++) sim.Tick();
                var T = sim.Content.Tables; int arrow = T.FindBuilding("arrow_tower"); var kinds = new List<int> { arrow, T.FindBuilding("volley_tower"), T.FindBuilding("ballista_mast") };
                float Walk(EnemyKind e) => T.Buildings[arrow].Range / Math.Max(0.2f, e.Speed);
                PlanBot.Coverage Of(int night, bool bosses)
                {
                    var rows = PlanBot.WaveRows(sim, night); var slow = PlanBot.BossRows(sim, night, Walk);
                    if (bosses) rows.AddRange(slow.Keys);
                    return PlanBot.Cover(T, sim.Content.Hero, rows, Enumerable.Repeat(arrow, 8).ToList(), kinds, PlanBot.NightFloor, Walk, bosses ? slow : null);
                }
                var listed = new List<(int enemy, string rift, float hpScale)>();
                var bad = new List<string>(); var said = new List<string>();
                foreach (int night in new[] { 6, 8 })
                {
                    sim.BossesOf(night, listed); var slow = PlanBot.BossRows(sim, night, Walk); var with = Of(night, true); var without = Of(night, false);
                    said.Add($"night {night}: bosses {string.Join(",", listed.Select(b => T.Enemies[b.enemy].Name))}, rows {string.Join(", ", slow.Select(x => $"{x.Key.Count} {T.Enemies[x.Key.Enemy].Name} at {x.Key.DelaySeconds:0} s for {x.Value.seconds:0} s"))}; need {without.Need:0} to {with.Need:0}, blast {without.ByKind["blast"].need:0} to {with.ByKind["blast"].need:0}, single {without.ByKind["single"].need:0} to {with.ByKind["single"].need:0}");
                    if (with.Need <= without.Need) bad.Add($"night {night} needs {with.Need:0} with its bosses, {without.Need:0} without");
                    if (with.ByKind["blast"].gap < without.ByKind["blast"].gap) bad.Add($"night {night}: the crowd's gap fell");
                    foreach (var b in listed) if (!slow.Keys.Any(r => r.Enemy == b.enemy)) bad.Add(T.Enemies[b.enemy].Name + " not counted");
                    foreach (var b in listed) if (T.Enemies[b.enemy].SpawnsKind >= 0 && !slow.Keys.Any(r => r.Enemy == T.Enemies[b.enemy].SpawnsKind)) bad.Add("what " + T.Enemies[b.enemy].Name + " spawns is not counted");
                }
                Console.WriteLine("     cover: " + string.Join("; ", said));
                return bad.Count == 0 ? null : string.Join("; ", bad) + " / " + string.Join("; ", said);
            }),
            // Design, 24 Nov (nights 7 and 8): nothing in the cover knew a dome. 3 shield giants and the runners that keep pace with them: 12 arrow towers
            // read nothing on the giants nor on what walks under their domes, whatever they deal in the open, and the pick for it goes through a dome.
            ("cover domes-ask-what-goes-through", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var T = sim.Content.Tables; int arrow = T.FindBuilding("arrow_tower"), volley = T.FindBuilding("volley_tower"), ballista = T.FindBuilding("ballista_mast"); int giant = T.FindEnemy("shield_husk"), runner = T.FindEnemy("runner");
                var kinds = new List<int> { arrow, volley, ballista };
                WaveEntry Row(int e, int n, float at, int follows = -1) => new WaveEntry { Enemy = e, Count = n, Groups = 1, DelaySeconds = at, Follows = follows };
                PlanBot.Coverage Of(int kind, int n, bool domes) => PlanBot.Cover(T, sim.Content.Hero, new List<WaveEntry> { Row(giant, 3, 0), Row(runner, 30, 0, domes ? giant : -1) }, Enumerable.Repeat(kind, n).ToList(), kinds);
                var open = Of(arrow, 12, false); var dome = Of(arrow, 12, true); var through = Of(ballista, 12, true);
                var (pick, count) = PlanBot.BestFor(T, dome, "single", kinds); var (crowd, _) = PlanBot.BestFor(T, dome, "blast", kinds);
                string Show(PlanBot.Coverage c) => $"need {c.Need:0} have {c.Have:0} gap {c.Gap:0} (single gap {c.ByKind["single"].gap:0}, blast gap {c.ByKind["blast"].gap:0})";
                string got = $"12 arrow towers, runners in the open: {Show(open)}; under the domes: {Show(dome)}; 12 ballistas: {Show(through)}; pick for the giants {(pick < 0 ? "none" : T.Buildings[pick].Name)} x{count}, for the crowd under them {(crowd < 0 ? "none" : T.Buildings[crowd].Name)}";
                Console.WriteLine("     cover: " + got);
                return dome.Gap > open.Gap && through.Gap < dome.Gap && pick == ballista && crowd == ballista ? null : got;
            }),
            // Design, 24 Nov (night 8: 4 shield husks never fell, 20 to 48 monsters stood under their domes): a rock that cracks domes opens one for its row's
            // crack seconds and the picker weighs a catapult by what it opens. 26 Nov (his words, card catapult-no-crack): the catapult no longer counters the
            // shield giant, its rock cracks nothing. Forty runners under four domes: a catapult opens nothing, so it is not the pick and adds nothing to
            // what stands; one giant with no dome: the ballista. The crack itself stays a row word (DomeHolderTests writes it on its own copy).
            ("cover domes-open-by-the-rows", set =>
            {
                var sc = Scene.Start(0).Make(set).Content; var T = sc.Tables; int K(string n) => T.FindBuilding(n); int E(string n) => Enumerable.Range(0, T.Enemies.Count).First(i => T.Enemies[i].Name == n);
                var kinds = new List<int> { K("ballista_mast"), K("catapult") };
                PlanBot.Coverage Of(List<WaveEntry> rows, params string[] towers) => PlanBot.Cover(T, sc.Hero, rows, towers.Select(K).ToList(), kinds);
                List<WaveEntry> Domed() => new List<WaveEntry> { new WaveEntry { Enemy = E("shield_husk"), Count = 4, Groups = 1 }, new WaveEntry { Enemy = E("runner"), Count = 40, Groups = 1, Follows = E("shield_husk") } };
                var stand = new[] { "arrow_tower", "arrow_tower", "arrow_tower", "arrow_tower", "arrow_tower", "arrow_tower", "volley_tower", "volley_tower" };
                var shut = Of(Domed(), stand); var opened = Of(Domed(), stand.Append("catapult").ToArray());
                string best(PlanBot.Coverage c, string? want = null) { var dk = want ?? c.ByKind.OrderByDescending(x => x.Value.gap).First().Key; var (k, n) = PlanBot.BestFor(T, c, dk, kinds); return k < 0 ? "none" : T.Buildings[k].Name + " x" + n + " for " + dk; }
                var alone = Of(Domed(), "catapult"); var giant = Of(new List<WaveEntry> { new WaveEntry { Enemy = E("rift_mother"), Count = 1, Groups = 1 } }, "arrow_tower");
                string got = $"domes shut: have {shut.Have:0.0} of {shut.Need:0.0}, best for the runners {best(shut, "blast")}, for the husks {best(shut, "single")}; one catapult alone: have {alone.Have:0.0}, beside the rest: have {opened.Have:0.0}, gap {shut.Gap:0.0} to {opened.Gap:0.0}; one giant alone, best {best(giant)}"; Console.WriteLine("     domes: " + got);
                return !best(shut, "blast").StartsWith("catapult") && opened.Have <= shut.Have + 0.01f && shut.Have == 0 && best(giant).StartsWith("ballista_mast") ? null : got;
            }),
        };
    }
}
