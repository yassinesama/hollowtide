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
    /// The bot tests of need:walls, need:rebuild, need:repair, need:reinforce: walls up, rebuilt, repaired and thickened.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] NeedWallsTests =
        {
            // His "you have to have towers shooting otherwise the wall only slow": no tower, no wall.
            ("need:walls no-tower-no-wall", set =>
            {
                var scene = OpenLine(200); scene.Walls.Clear();
                int before = SenseRules.WallsStanding(scene.Make(set)).Count;
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:walls", 1), 30);
                int after = SenseRules.WallsStanding(sim).Count;
                return after == before ? null : $"{after - before} wall pieces with no tower standing";
            }),
            // ... and with a tower, the wall stands across the road inside its reach.
            ("need:walls inside-the-towers-reach", set =>
            {
                var scene = Scene.Start(200); scene.Walls.Clear();
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:walls", 1), 60);
                var walls = SenseRules.WallsStanding(sim);
                if (walls.Count == 0) return "no wall: " + string.Join("; ", bot.Skipped);
                var tower = Standing(sim, "arrow_tower").First();
                float reach = sim.World.TowerReach(sim.World.Buildings.items[sim.World.Buildings.TryResolve(tower.id, out int ts) ? ts : 0]);
                var far = walls.Where(x => Vec2.Dist((x.Item1 + x.Item2) * 0.5f, tower.at) > reach).ToList();
                return far.Count == 0 ? null : $"{far.Count} wall pieces out of the tower's reach ({reach:0} m)";
            }),
            // Concept learner, 23 Nov, fault E: in a stage that allows no wall kind, walls say so (and have no spot).
            ("need:walls stage-without-walls-says-so", set =>
            {
                var scene = Scene.Start(200); scene.Walls.Clear();
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:walls" ? 1 : 0 });
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (SenseRules.WallsStanding(sim).Count > 0) return "a wall in a stage that allows none";
                return bot.SpotsLeft("need:walls") == 0 ? null : $"spots:walls reads {bot.SpotsLeft("need:walls")} with no wall kind allowed";
            }),
            // His stage 1, "to build one more on top of it is accepted too": with the map's own palisade and gate standing and a palisade allowed,
            // walls asked add a piece inside the towers' reach and never rebuild a standing one.
            ("need:walls adds-to-the-maps-wall", set =>
            {
                var scene = Scene.Start(300);
                scene.Buildings.Add(("belt_junction", new Vec2(-4.5f, -9.5f), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(-3, -9), 0));
                scene.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -9.5f) };
                scene.Belts.Add(new List<Vec2> { new Vec2(-4.5f, -9.5f), new Vec2(-4.5f, -16.5f) });
                var sim = scene.Make(set);
                var before = SenseRules.WallsStanding(sim);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:walls" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 90 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var after = SenseRules.WallsStanding(sim);
                var added = after.Where(x => !before.Any(y => Vec2.Dist(x.Item1, y.Item1) < 0.1f && Vec2.Dist(x.Item2, y.Item2) < 0.1f)).ToList();
                if (added.Count == 0) return "no new wall piece: " + string.Join("; ", bot.Skipped);
                var doubled = added.Where(x => before.Any(y => Vec2.Dist((x.Item1 + x.Item2) * 0.5f, (y.Item1 + y.Item2) * 0.5f) < 0.6f)).ToList();
                if (doubled.Count > 0) return $"{doubled.Count} standing pieces built again";
                var towers = Standing(sim, "arrow_tower").ToList();
                var far = added.Where(x => !towers.Any(t => Vec2.Dist(t.at, (x.Item1 + x.Item2) * 0.5f) <= 20)).ToList();
                return far.Count == 0 ? null : $"{far.Count} new pieces out of every tower's reach";
            }),
            // "Wall pieces lost are never put back" (night 3 of the volley game: the map's gate fell on night 2, the runners walked in): the gate's three
            // pieces fallen on the abbey by day, the need asked, wood and planks in the pile: they stand again within a minute and its spots read 0.
            ("need:rebuild fallen-gate-goes-back-up", set =>
            {
                (int walls, int ruins, int spotsAfterFall, int spotsEnd, float met, float worth, string why) Go(int wood, int plank)
                {
                    var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                    mj["startPile"] = new JObject { ["wood"] = wood, ["plank"] = plank };
                    var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                    PlanBot? bot = null; bool ask = false;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, c) => ask && c == "need:rebuild" ? 1 : 0 });
                    for (int t = 0; t < 10 * 20; t++) { bot.Step(); sim.Tick(); }
                    var w = sim.World;
                    for (int s = 0; s < w.Walls.High; s++)
                        if (w.Walls.IsAlive(s) && sim.Content.Tables.Walls[w.Walls.items[s].Kind].BeltsCross && w.Walls.items[s].From.y < -10) w.Walls.items[s].Hp = 0;
                    for (int t = 0; t < 12 * 20; t++) { bot.Step(); sim.Tick(); }
                    var f = bot.FactsFresh().ToDictionary(x => x.Name, x => x.Value); int spots = (int)f["spots:rebuild"], fell = w.Ruins.Count;
                    var walker = sim.Content.Tables.Enemies[PlanBot.WaveRows(sim, 1)[0].Enemy]; float worth = bot.TowersWorth(walker, PlanBot.NightFloor);
                    ask = true;
                    for (int t = 0; t < 60 * 20; t++) { bot.Step(); sim.Tick(); }
                    for (int t = 0; t < 12 * 20; t++) { bot.Step(); sim.Tick(); }
                    return (SenseRules.WallsStanding(sim).Count, w.Ruins.Count * 100 + fell, spots, bot.SpotsLeft("need:rebuild"), f["need:rebuild"], worth, string.Join("; ", bot.Skipped.TakeLast(3)) + " | " + string.Join("; ", bot.Log.TakeLast(4)));
                }
                var rich = Go(500, 50); var poor = Go(0, 0);
                string got = $"rich: {rich.walls} walls, ruins left*100+fell {rich.ruins}, spots after the fall {rich.spotsAfterFall}, at the end {rich.spotsEnd}, met {rich.met:0.00}; poor: {poor.walls} walls, spots {poor.spotsAfterFall}; {rich.why}";
                if (rich.ruins % 100 != 3) return "the gate's three pieces did not fall: " + got;
                if (rich.spotsAfterFall != 3 || rich.met >= 1) return "the need does not see them: " + got;
                if (rich.walls != 14 || rich.ruins / 100 != 0 || rich.spotsEnd != 0) return "not put back: " + got;
                // with nothing in the pile its spots read 0 (a camp earns wood later, so a piece may go up by the end)
                return poor.spotsAfterFall == 0 && poor.walls < 14 ? null : "an empty pile: " + got;
            }),
            // Design's queue for night 6 (his "walls will fall"; the ox charges and breaks a piece in one blow, exploders open the line): when a wall breaker
            // comes by tomorrow and one line stands, the next wall goes behind it, reached by towers; with runners only it goes where it went before.
            ("need:walls a-second-line-when-breakers-come", set =>
            {
                (List<Vec2> added, string log) Of(string enemy)
                {
                    var scene = FullLine(400); scene.Pile["plank"] = 40; scene.Night1.Add((enemy, 3)); scene.Night1.Add(("runner", 20));
                    var sim = scene.Make(set); PlanBot? bot = null;
                    var before = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:walls" && Acts(bot!, c) < 1 ? 1 : 0 });
                    for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    return (SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).Where(m => !before.Any(b => Vec2.Dist(b, m) < 0.3f)).ToList(), string.Join(" | ", bot.Log.Where(l => l.Contains("need:walls")).Concat(bot.Skipped.Where(l => l.Contains("need:walls")).TakeLast(1))));
                }
                // 26 Nov (FTT-168): the ox's own road (it is 3.6 wide) now passes west of this scene's line, over the belt at x -4.5, so the line does not
                // hold it and the bot rightly walls its road further out. The breaker that the line holds is the husk (its row breaks walls); the ox's
                // way past a line is on the card for core.
                var ox = Of("husk"); var blast = Of("exploder"); var runners = Of("runner");
                string got = $"husks: {ox.log}; exploders: {blast.log}; runners: {runners.log}"; Console.WriteLine("     " + got);
                bool Behind(List<Vec2> w) => w.Count > 0 && w.All(m => m.y > -15);   // the scene's line is at y -16, the fire at y 0
                return Behind(ox.added) && Behind(blast.added) && runners.added.Count > 0 && runners.added.All(m => m.y < -17) ? null : got;
            }),
            // Nothing was mended in six nights while walls took 5,500 (round 83, 24 Nov): spots:repair counted hurt buildings only, so with hurt walls alone
            // the brain was never offered the need. A wall piece at 40 percent by day: offered, and mended with its own item.
            ("need:repair hurt-walls-are-offered", set =>
            {
                var sim = FullLine(200).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, c) => c == "need:repair" ? 1 : 0 });
                for (int t = 0; t < 40; t++) { bot.Step(); sim.Tick(); }
                int before = bot.SpotsLeft("need:repair"); int piece = -1;
                for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) { piece = s; break; }
                sim.World.Walls.items[piece].Hp *= 0.4f;
                for (int t = 0; t < 11 * 20; t++) sim.Tick();   // past the 10 s the spots are kept
                int spots = bot.SpotsLeft("need:repair"); float hurt = sim.World.Walls.items[piece].Hp / sim.World.Walls.items[piece].MaxHp;
                for (int t = 0; t < 30 * 20; t++) { bot.Step(); sim.Tick(); }
                float after = sim.World.Walls.items[piece].Hp / sim.World.Walls.items[piece].MaxHp;
                string got = $"spots {before} to {spots}, the piece at {hurt:0.00} then {after:0.00}"; Console.WriteLine("     " + got);
                return before == 0 && spots == 1 && after > 0.95f ? null : got;
            }),
            // Design, 24 Nov (stone must appear against fire): the road's walls and a ballista in wood, drakelings tomorrow, blocks in the pile. The piece
            // they come to first goes up a step, then on to stone, then the tower; spots read 0 with a reason when nothing left can pay.
            ("need:reinforce the-road-to-stone", set =>
            {
                (Sim sim, PlanBot bot, int spots) Of(int block, int plank)
                {
                    var scene = Scene.Start(400); scene.Night1.Add(("bone_drakeling", 3)); scene.Buildings.Add(("ballista_mast", new Vec2(-3, -9), 0));
                    scene.Pile["plank"] = plank; scene.Pile["block"] = block;
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (b, c) => c == "need:reinforce" ? 1 : 0 });
                    for (int t = 0; t < 40; t++) sim.Tick();
                    int spots = bot.SpotsLeft("need:reinforce");
                    for (int t = 0; t < 150 * 20; t++) { bot.Step(); sim.Tick(); }
                    return (sim, bot, spots);
                }
                var rich = Of(600, 600); var poor = Of(0, 0); var T = rich.sim.Content.Tables;
                var did = rich.bot.Log.Where(l => l.StartsWith("[need:reinforce]")).ToList();
                var f = rich.bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                string got = $"rich: spots {rich.spots}, {did.Count} acts, first {did.FirstOrDefault()}, tower at act {did.FindIndex(l => l.Contains("ballista")) + 1}, road wood {f["walls:road:wood"]} plank {f["walls:road:plank"]} stone {f["walls:road:stone"]}, need {f["need:reinforce"]:0.00}; poor: spots {poor.spots}, {poor.bot.Log.Count(l => l.StartsWith("[need:reinforce]"))} acts, " + string.Join(" | ", poor.bot.Skipped.Where(l => l.Contains("need:reinforce")).TakeLast(1)) + "; rich last: " + string.Join(" | ", rich.bot.Skipped.Where(l => l.Contains("need:reinforce")).TakeLast(1));
                Console.WriteLine("     " + got);
                int towerAt = did.FindIndex(l => l.Contains("ballista"));
                return rich.spots > 0 && did.Count > 0 && did[0].Contains("wall to") && towerAt > 0 && f["walls:road:wood"] + f["walls:road:plank"] == 0 && f["walls:road:stone"] > 0 && poor.spots == 0 && !poor.bot.Log.Any(l => l.StartsWith("[need:reinforce]")) && poor.bot.Skipped.Any(l => l.Contains("need:reinforce: not_enough")) ? null : got;
            }),
            // His record of night 8 (24 Nov): 4,182 of the bot's orders were Rebuild the game refused, the same wrecks every second. Towers the bot put up fall at
            // nightfall, the pile empty then filled twenty seconds later, a wreck out of the hero's night reach: no order the game refuses, and what can go up does.
            ("need:rebuild orders-only-what-the-game-takes", set =>
            {
                var scene = Scene.Start(600);
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:income" && Acts(bot!, c) < 1 ? 3 : c == "need:damage" && Acts(bot!, c) < 3 ? 2 : c == "need:rebuild" ? 1 : 0 });
                var before = Enumerable.Range(0, sim.State.Buildings.High).Where(i => sim.State.Buildings.IsAlive(i)).Select(i => sim.State.Buildings.Items[i].Id).ToHashSet();
                int sent = 0, refused = 0; var why = new Dictionary<string, int>();
                sim.Recorder = (_, c) => { if (c is not Rebuild) return; sent++; var r = sim.Check(c); if (!r.Ok) { refused++; why[r.Reason ?? ""] = why.GetValueOrDefault(r.Reason ?? "") + 1; } };
                for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                var ours = Enumerable.Range(0, sim.State.Buildings.High).Where(i => sim.State.Buildings.IsAlive(i) && !before.Contains(sim.State.Buildings.Items[i].Id) && (sim.State.IsTower(sim.State.Buildings.Items[i]) || sim.Content.Tables.Buildings[sim.State.Buildings.Items[i].Kind].Name == "lumber_camp")).Select(i => sim.State.Buildings.Items[i].Id).ToList();
                bool Down(int id) => sim.State.Buildings.TryResolve(id, out int x) && sim.State.Buildings.Items[x].Wrecked;
                foreach (int id in ours) if (sim.World.Buildings.TryResolve(id, out int x)) sim.World.Buildings.items[x].Hp = 0;
                int wood = sim.State.ItemIndex("wood"), woodItem = sim.Content.Tables.Items.Find("wood");
                sim.World.AddToPile(woodItem, -sim.World.Pile[woodItem]);
                for (int t = 0; t < 20 * 20; t++) { sim.World.AddToPile(woodItem, -sim.World.Pile[woodItem]); bot.Step(); sim.Tick(); }
                int downPoor = ours.Count(Down), sentPoor = sent;
                sim.World.AddToPile(woodItem, 500);
                for (int t = 0; t < 10 * 20; t++) { bot.Step(); sim.Tick(); }
                int downRich = ours.Count(Down);
                string got = $"{ours.Count} buildings of its own: {downPoor} down with no wood ({sentPoor} orders), {downRich} down after wood came, {sent} orders, {refused} refused ({string.Join(", ", why.Select(k => k.Key + " " + k.Value))})"; Console.WriteLine("     rebuild: " + got);
                return ours.Count >= 2 && downPoor == ours.Count && downRich < downPoor && sent > 0 && refused == 0 ? null : got;
            }),
            // His "Can the brain take the response from the script as input for next action?" (24 Nov): a camp wrecked by day beside the fire. No wood: nothing
            // ready, and the wood the game says is missing; wood: one ready, nothing missing; the hero far off: out of reach. A hurt tower likewise for repair.
            ("need:rebuild the-games-answers-as-facts", set =>
            {
                var scene = Scene.Start(600); var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:income" && Acts(bot!, c) < 1 ? 1 : 0 });
                var before = Enumerable.Range(0, sim.State.Buildings.High).Where(i => sim.State.Buildings.IsAlive(i)).Select(i => sim.State.Buildings.Items[i].Id).ToHashSet();
                for (int t = 0; t < 60 * 20; t++) { bot.Step(); sim.Tick(); }
                var fresh = Enumerable.Range(0, sim.State.Buildings.High).Where(i => sim.State.Buildings.IsAlive(i) && !before.Contains(sim.State.Buildings.Items[i].Id) && sim.Content.Tables.Buildings[sim.State.Buildings.Items[i].Kind].Name == "lumber_camp").ToList();
                if (fresh.Count == 0) return "the scene is wrong: no camp of its own";
                int camp = sim.State.Buildings.Items[fresh[0]].Id; var campAt = sim.State.Buildings.Items[fresh[0]].Pos;
                sim.World.Buildings.items[fresh[0]].Hp = 0; sim.Tick();
                int tower = Enumerable.Range(0, sim.World.Buildings.High).First(i => sim.World.Buildings.IsAlive(i) && sim.State.IsTower(sim.World.Buildings.items[i]));
                sim.World.Buildings.items[tower].Hp = sim.World.Buildings.items[tower].MaxHp * 0.2f;
                int wood = sim.Content.Tables.Items.Find("wood");
                Dictionary<string, float> Read(int pile, Vec2 stand)
                {
                    sim.Apply(new HeroMove(stand)); for (int t = 0; t < 60 * 20 && Vec2.Dist(sim.State.Hero.Pos, stand) > 2; t++) sim.Tick();
                    sim.World.AddToPile(wood, pile - sim.World.Pile[wood]);
                    return bot.FactsFresh().ToDictionary(x => x.Name, x => x.Value);
                }
                var near = campAt * 0.5f; var far = new Vec2(45, 45);
                var poor = Read(0, near); var rich = Read(500, near); var off = Read(500, far);
                string F(Dictionary<string, float> f) => string.Join(" ", new[] { "rebuild:ready", "rebuild:far", "rebuild:lacks:wood", "repair:ready", "repair:far", "repair:lacks:wood", "spots:rebuild" }.Select(k => $"{k} {f.GetValueOrDefault(k, -1):0}"));
                var said = sim.Check(new Rebuild(camp)).Reason;
                string got = $"poor: {F(poor)}; rich: {F(rich)}; far: {F(off)} (hero at {sim.State.Hero.Pos}, the game says {said})"; Console.WriteLine("     answers: " + got);
                string[] last = bot.Facts().Select(x => x.Name).ToArray(); int spots = Array.LastIndexOf(last, last.Last(n => n.StartsWith("spots:"))), ans = Array.FindIndex(last, n => n == "rebuild:ready");
                if (ans < spots) return "not at the end of the list: " + got;
                return poor.GetValueOrDefault("rebuild:ready", -1) == 0 && poor.GetValueOrDefault("rebuild:lacks:wood") > 0 && poor.GetValueOrDefault("repair:ready", -1) == 0 && poor.GetValueOrDefault("repair:lacks:wood") > 0
                    && rich.GetValueOrDefault("rebuild:ready") == 1 && rich.GetValueOrDefault("rebuild:lacks:wood", -1) == 0 && rich.GetValueOrDefault("repair:ready") == 1 && rich.GetValueOrDefault("repair:lacks:wood", -1) == 0
                    && off.GetValueOrDefault("rebuild:far") == 1 && off.GetValueOrDefault("rebuild:ready", -1) == 0 && off.GetValueOrDefault("repair:far") == 1 && off["spots:rebuild"] == 1 ? null : got;
            }),
            // As need:rebuild (design, 24 Nov): a hurt wall piece and a hurt tower, the pile empty for 30 s, then wood: no mend the game refuses, both mended after.
            ("need:repair orders-only-what-the-game-takes", set =>
            {
                var scene = FullLine(300); var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, c) => c == "need:repair" ? 1 : 0 });
                for (int t = 0; t < 10 * 20; t++) { bot.Step(); sim.Tick(); }
                var w = sim.World; int wood = sim.Content.Tables.Items.Find("wood"), sent = 0, refused = 0;
                sim.Recorder = (_, c) => { if (!(c is RepairBuilding || c is RepairWall)) return; sent++; if (!sim.Check(c).Ok) refused++; };
                int tower = Enumerable.Range(0, w.Buildings.High).First(i => w.Buildings.IsAlive(i) && sim.State.IsTower(w.Buildings.items[i])), wall = Enumerable.Range(0, w.Walls.High).First(i => w.Walls.IsAlive(i));
                w.Buildings.items[tower].Hp = w.Buildings.items[tower].MaxHp * 0.2f; w.Walls.items[wall].Hp = w.Walls.items[wall].MaxHp * 0.2f;
                bool Hurt() => w.Buildings.items[tower].Hp < w.Buildings.items[tower].MaxHp * 0.9f || w.Walls.items[wall].Hp < w.Walls.items[wall].MaxHp * 0.9f;
                int plank = sim.Content.Tables.Items.Find("plank");
                for (int t = 0; t < 30 * 20; t++) { foreach (int i in new[] { wood, plank }) w.AddToPile(i, -w.Pile[i]); bot.Step(); sim.Tick(); }
                bool poorHurt = Hurt(); int poorSent = sent;
                w.AddToPile(wood, 400); for (int t = 0; t < 60 * 20; t++) { bot.Step(); sim.Tick(); }
                string got = $"no wood: {poorSent} orders, hurt {poorHurt}; after wood: {sent} orders, {refused} refused, hurt {Hurt()}"; Console.WriteLine("     repair: " + got);
                return poorHurt && !Hurt() && sent > 0 && refused == 0 ? null : got;
            }),
        };
    }
}
