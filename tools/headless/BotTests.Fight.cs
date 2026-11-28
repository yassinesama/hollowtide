#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The fault tests of the fight (feed-the-towers-fight): coverage, tower spots, walls, the hero's night.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] FightTests =
        {
            // His "one belt should feed many towers" (23 Nov), and the concept learner's fault A (towers with no belt, no shots on night 1).
            ("build:arrow_tower two-on-one-line", set =>
            {
                var scene = OpenLine(200);
                int piecesBefore = SenseRules.BeltLines(scene.Make(set)).pieces;
                var (sim, bot) = Play(set, scene, Times("build:arrow_tower", 2), 120);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 2) return $"{fresh.Count} new towers, not 2: " + string.Join("; ", bot.Skipped.TakeLast(3));
                var js = Standing(sim, "belt_junction").ToList();
                var off = fresh.Where(t => !js.Any(j => Math.Abs(j.at.x - t.at.x) <= 1.6f && Math.Abs(j.at.y - t.at.y) <= 1.6f)).ToList();
                if (off.Count > 0) return "towers not beside a junction of the line: " + At(off);
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                if (hungry.Count > 0) return "unfed after 120 s: " + At(hungry);
                int pieces = SenseRules.BeltLines(sim).pieces;
                return pieces > piecesBefore ? $"laid belt of its own: {pieces - piecesBefore} more pieces" : null;
            }),
            // A line with no flow to spare takes no tower: the start line (one camp, 60 a minute) with the start tower (30) has room for one arrow tower.
            ("build:arrow_tower full-line-takes-none", set =>
            {
                var (sim, bot) = Play(set, Scene.Start(400), Only("build:arrow_tower"), 90);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} new towers on a line with room for 1: " + At(fresh);
                return bot.Skipped.Any(l => l.Contains("no line with flow to spare")) ? null : "never said the line is full: " + string.Join("; ", bot.Skipped.TakeLast(2));
            }),
            // His "preferable on height and cover the most walking distance of monsters": on the start line (fire to y -16.5 along x -4.5,
            // the road along x 2 from y -44), the tower goes toward the monsters' side, not by the fire.
            ("need:damage covers-the-most-road", set =>
            {
                var (sim, bot) = PlayNeeds(set, OpenLine(200), NeedTimes("need:damage", 1), 60);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} towers: " + string.Join("; ", bot.Skipped);
                return fresh[0].at.y <= -10 ? null : $"the tower stands at ({fresh[0].at.x:0},{fresh[0].at.y:0}), by the fire, not down the line toward the road";
            }),
            // His "take the hero as an extra so the game really learns" (23 Nov): with "hero": "aside" the hero kills nothing at night.
            ("hero aside-kills-nothing", set =>
            {
                var scene = FullLine(100);
                scene.Night1.Add(("runner", 15));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0, Hero = "aside" });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0, kills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by)) { kills++; if (Ids.Kind(by) == Ids.KindUnit) heroKills++; }
                    }
                }
                return heroKills == 0 ? null : $"the hero killed {heroKills} of {kills}; he stood at ({sim.State.Hero.Pos.x:0},{sim.State.Hero.Pos.y:0})";
            }),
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
            // His stage 1, "wood first supply + arrow towers only": with "allow" [lumber_camp, arrow_tower], a night of runners still gets an
            // arrow tower, never the volley tower counter would ask for.
            ("need:damage stage-allows-arrow-only", set =>
            {
                var scene = OpenLine(300);
                scene.Pile["plank"] = 100;
                scene.Night1.Add(("runner", 40));
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (Standing(sim, "volley_tower").Any()) return "a volley tower stands in stage 1";
                return New(sim, "arrow_tower", StartTower).Count == 1 ? null : "no arrow tower: " + string.Join("; ", bot.Skipped);
            }),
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
            // His "Build the towers at dusk maybe. That's ok" (23 Nov): a tower asked at mid dusk on a line with room holds shots when the night starts.
            ("need:damage dusk-tower-holds-shots-at-night", set =>
            {
                var sim = OpenLine(200).Make(set);
                bool ask = false; float duskStart = -1;
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (b, c) => ask && c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 1200 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++)
                {
                    if (sim.State.Clock.Phase == Phase.Dusk) { if (duskStart < 0) duskStart = sim.State.Clock.SecondsLeftInPhase; ask = sim.State.Clock.SecondsLeftInPhase <= duskStart / 2; }
                    bot.Step(); sim.Tick();
                }
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} towers at nightfall (dusk {duskStart:0} s): " + string.Join("; ", bot.Skipped);
                var w = sim.World; w.Buildings.TryResolve(fresh[0].id, out int s);
                return w.Buildings.items[s].Shots != null && w.Buildings.items[s].Shots.Sum() > 0 ? null : $"the dusk tower at {At(fresh)} holds no shots at nightfall (dusk {duskStart:0} s, rising {w.Buildings.items[s].Rising})";
            }),
            // Concept learner, 23 Nov, fault F (9 of 12 towers in a ring round the fire): with the line only round the base, the next towers
            // still each reach the road 10 m or more from the fire (the line lengthened toward the road).
            ("need:damage reach-the-road-ahead", set =>
            {
                // fault D too ("no free tile beside a line"): the line is a stub by the fire, so it must be lengthened for the towers
                var scene = OpenLine(400); scene.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -4.5f) };
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:damage", 4), 200);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count < 2) return $"{fresh.Count} towers at {At(fresh)}: " + string.Join("; ", bot.Skipped) + " | " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need")).Take(6));
                var near = fresh.Where(t => Vec2.Dist(t.at, sim.State.Hearthfire.Pos) < 10).ToList();
                if (near.Count > 0) return "towers by the fire: " + At(near);
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                return hungry.Count == 0 ? null : "unfed: " + At(hungry);
            }),
            // Concept learner, 23 Nov, fault G: the hero aside still killed (9 and 21) on the abbey. A night of 40 runners at the fire: 0 kills.
            ("hero aside-kills-nothing-when-they-reach-the-fire", set =>
            {
                var scene = OpenLine(100);
                scene.Night1.Add(("runner", 40));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (_, c) => c == "need:damage" ? 1 : 0 });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by) && Ids.Kind(by) == Ids.KindUnit) heroKills++;
                    }
                }
                return heroKills == 0 ? null : $"the hero aside killed {heroKills}; he stood at ({sim.State.Hero.Pos.x:0},{sim.State.Hero.Pos.y:0})";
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
            // Core's HeroDoesNotAttack (2b512a86) with "hero": "extra": the hero kills nothing, and the needs still build at night.
            ("hero extra-kills-nothing", set =>
            {
                var scene = OpenLine(200);
                scene.Night1.Add(("runner", 40));
                scene.Options = new SimOptions { HeroDoesNotAttack = true };
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (b, c) => sim.State.Clock.Phase == Phase.Night && c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by) && Ids.Kind(by) == Ids.KindUnit) heroKills++;
                    }
                }
                if (heroKills > 0) return $"the hero killed {heroKills}";
                return Acts(bot, "need:damage") > 0 ? null : "no tower ordered at night with the hero an extra: " + string.Join("; ", bot.Skipped);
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
            // The bench's oddity (23 Nov: with three towers asked the third never fired, the crowd held at the map's wall): every tower the need
            // puts up reaches the road just outside the map's wall, where the crowd stands.
            ("need:damage reach-the-crowd-at-the-wall", set =>
            {
                var scene = OpenLine(400);
                scene.Buildings.Add(("lumber_camp", new Vec2(-11, -7), 0));   // a second camp on the line's start: room for three towers
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:damage", 3), 120);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count < 3) return $"{fresh.Count} towers: " + string.Join("; ", bot.Skipped);
                var crowd = new Vec2(2.5f, -18);
                var far = fresh.Where(t => Vec2.Dist(t.at, crowd) > 20).ToList();
                return far.Count == 0 ? null : "towers that cannot reach the crowd at the wall (2,-18): " + At(far);
            }),
            // Concept learner, night 2 trail: the line was lengthened along x 5.5, 3.5 m from the road (x 2), and towers put up at x 4, beside the
            // road; none of them ever got wood. X
            ("need:damage keeps-off-the-road", set =>
            {
                var scene = OpenLine(900); scene.Buildings.Add(("lumber_camp", new Vec2(-11, -7), 0));
                var first = scene.Make(set); var startCells = new HashSet<int>(PlanBot.LinesOf(first).SelectMany(l => l.Cells));
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:damage", 12), 240);
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var grid = sim.World.Grid;
                var near = PlanBot.LinesOf(sim).SelectMany(l => l.Cells).Where(c => !startCells.Contains(c)).Select(c => grid.CellCentre(c)).Where(c => road.Any(q => Vec2.Dist(q, c) < 3.6f)).ToList();
                // belts the rules route (a camp's join) may pass nearer; the bot's own lengthening keeps 5 m (code), towers are checked here
                var close = New(sim, "arrow_tower", StartTower).Where(t => road.Any(q => Vec2.Dist(q, t.at) < 3)).ToList();
                return close.Count == 0 ? null : "towers beside the road: " + At(close);
            }),
            // The hero bench (23 Nov): parked by the fire the runners reach his bow only at the fire. Night 1's runners, the hero alone behind the
            // map's wall: he stands where the wall holds them in his reach and kills most of them.
            ("hero stands-at-the-stack-point", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner", 15));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0, kills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by)) { kills++; if (Ids.Kind(by) == Ids.KindUnit) heroKills++; }
                    }
                }
                return heroKills >= 10 ? null : $"the hero killed {heroKills} of 15 (fire {sim.State.Hearthfire.Hp:0}); he stood at ({sim.State.Hero.Pos.x:0},{sim.State.Hero.Pos.y:0})";
            }),
            // The hero bench: 40 runners drained his whole life with the 40 percent step back. He keeps some life through the night.
            ("hero steps-back-in-time", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner", 40));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                float lowest = float.MaxValue;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step(); sim.Tick();
                    if (sim.State.Clock.Phase == Phase.Night) lowest = Math.Min(lowest, sim.State.Hero.Hp);
                }
                return lowest > 0.2f * sim.State.Hero.MaxHp ? null : $"the hero fell to {lowest:0} of {sim.State.Hero.MaxHp:0} life";
            }),
            // The hero bench, night 1: baby runners slip past while he shoots archers (fire 160). Runners and archers, the hero alone behind the
            // map's wall: the fire takes under 60.
            ("hero meets-the-ones-past-the-wall", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner_baby", 16)); scene.Night1.Add(("bone_archer_blue", 6));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                float fire0 = sim.State.Hearthfire.MaxHp;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++) { bot.Step(); sim.Tick(); }
                float lost = fire0 - sim.State.Hearthfire.Hp;
                return lost < 60 ? null : $"the fire took {lost:0}";
            }),
            // His "once he's at melee with any enemy, should switch weapon", from hero.json's numbers.
            ("hero weapon-by-what-stands-near", set =>
            {
                var h = Scene.Start(0).Make(set).Content.Hero;
                if (PlanBot.WeaponFor(h, 5, 5) != Weapon.Sword) return "five runners within the sword's reach: not the sword";
                if (PlanBot.WeaponFor(h, 0, 1) != Weapon.Bow) return "one archer at 10 m: not the bow";
                return PlanBot.WeaponFor(h, 0, 0) == Weapon.Bow ? null : "nothing near: not the bow";
            }),
            // His "I hope it came from the brain": with a brain the hero only does what it scores; a guard scored with a monster past the wall
            // takes him between it and the fire; with every hero need at 0 he does nothing of his own at night.
            ("hero needs-from-the-brain", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner", 12));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:guard" ? 2 : c == "hero:stand" ? 1 : 0 });
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++) { bot.Step(); sim.Tick(); }
                if (!bot.Log.Any(l => l.StartsWith("[hero:stand]"))) return "the hero never stood at the stack point though it was scored";
                var idle = Scene.Start(100).Make(set);
                var bot2 = new PlanBot(idle, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 400 * SimTime.TicksPerSecond && idle.State.Clock.Phase != Phase.Night; t++) { bot2.Step(); idle.Tick(); }
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot2.Step(); idle.Tick(); }
                return bot2.Log.Any(l => l.StartsWith("[hero:")) ? "the hero moved at night with no hero need scored" : null;
            }),
            // His "behind a wall the hero can hit with the weapon and not take damage" (23 Nov): the game checked, numbers printed. A full palisade
            // across the road at y -16, the hero just inside it with the sword, 20 runners piling outside.
            ("hero probe-sword-behind-the-wall", set =>
            {
                // the abbey itself (its cliffs close the road; on the small flat scene the runners walk round the wall's ends)
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
                sim.Apply(new HeroMove(new Vec2(2.5f, -14.6f)));   // just inside the map's gate, where the runners pile
                if (sim.State.Hero.Weapon != Weapon.Sword) sim.Apply(new HeroToggleWeapon());
                float dealt = 0, hp0 = sim.State.Hero.Hp, wallTook = 0; int busy = 0, kills = 0; var lastBy = new Dictionary<int, int>();
                int ticks = 0, near = 0;
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Night; t++)
                {
                    bool hit = false; ticks++;
                    if (t % 20 == 0) { var en = sim.World.Enemies; for (int q = 0; q < en.High; q++) if (en.IsAlive(q) && Vec2.Dist(new Vec2(en.x[q], en.y[q]), sim.State.Hero.Pos) <= 3) { near++; break; } }
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other == sim.State.Hero.Id) { dealt += e.Amount; hit = true; lastBy[e.Id] = e.Other; }
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindWall) wallTook += e.Amount;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.ContainsKey(e.Id)) kills++;
                    }
                    if (hit) busy++;
                }
                Console.WriteLine($"     probe: abbey night 1, the hero just inside the gate with the sword: dealt {dealt:0} ({dealt / Math.Max(1, busy / 20f):0.0} a second while hitting; {near} s with a runner within 3 m of him over a night of {ticks / 20} s), kills {kills}, his life lost {hp0 - sim.State.Hero.Hp:0} of {hp0:0}, the wall took {wallTook:0}, standing walls {SenseRules.WallsStanding(sim).Count}");
                return null;
            }),
            // His hero arithmetic, the facts only: on the abbey's night 1 with runners piled at the gate, the wall place gives the sword more than the
            // stand gives the bow and he takes nothing there.
            ("hero facts-at-the-wall", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                (int sword, int bow, float dpsSword, float dpsBow, float taken) wall = default, stand = default; int seen = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2); t++)
                {
                    bot.Step(); sim.Tick();
                    if (sim.State.Clock.Phase != Phase.Night || t % 20 != 0) continue;
                    var w = bot.HeroAt("wall");
                    if (w.sword >= 5) { wall = w; stand = bot.HeroAt("stand"); seen++; break; }
                }
                if (seen == 0) return "never 5 monsters piled at a wall piece on night 1";
                if (wall.dpsSword <= stand.dpsBow) return $"at the wall the sword deals {wall.dpsSword:0} a second, at the stand the bow {stand.dpsBow:0}";
                return wall.taken <= 0.01f ? null : $"at the wall he would take {wall.taken:0} a second ({wall.sword} at the wall)";
            }),
            // His "the hero could go towards the rift and already shoot down the enemy": the forward place lies past every tower's reach, on the road.
            ("hero forward-past-the-towers", set =>
            {
                var sim = FullLine(100).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 5 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                if (!f.ContainsKey("hero:at:forward:taken")) return "no forward facts";
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var towers = Standing(sim, "arrow_tower").ToList();
                var spot = road.OrderBy(q => Vec2.Dist(q, sim.State.Hearthfire.Pos)).FirstOrDefault(q => towers.All(t => Vec2.Dist(t.at, q) > 20) && Vec2.Dist(q, sim.State.Hearthfire.Pos) > 10);
                return spot.x == 0 && spot.y == 0 ? "no road past the towers' reach in the scene" : null;
            }),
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
            // The silent fallback (23 Nov): the blast gap's best tower could not be paid and the script quietly built another. It says which and what
            // is lacking, a fact tells the brain (cover:tonight:lacks:<item>), and with the goods in the pile the best tower itself goes up.
            ("need:damage fallback-says-what-it-lacks", set =>
            {
                (Sim sim, PlanBot bot, Dictionary<string, float> first) Go(int planks)
                {
                    var scene = OpenLine(300); scene.Pile["plank"] = planks; scene.Night1.Add(("runner", 40));
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                    var first = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                    for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    return (sim, bot, first);
                }
                var none = Go(0); var some = Go(100);
                if (New(none.sim, "arrow_tower", StartTower).Count != 1) return "no planks: no arrow tower either: " + string.Join("; ", none.bot.Skipped);
                if (!none.bot.Log.Any(l => l.Contains("volley tower") && l.Contains("plank"))) return "fell back without a word: " + string.Join("; ", none.bot.Log);
                if (!none.first.TryGetValue("cover:tonight:lacks:plank", out float lacks) || lacks <= 0) return $"no planks: cover:tonight:lacks:plank reads {lacks}";
                if (some.first["cover:tonight:lacks:plank"] != 0) return $"100 planks: cover:tonight:lacks:plank reads {some.first["cover:tonight:lacks:plank"]}";
                if (!Standing(some.sim, "volley_tower").Any()) return "100 planks: no volley tower: " + string.Join("; ", some.bot.Skipped);
                return some.bot.Log.Any(l => l.Contains("instead")) ? "100 planks: says it fell back" : null;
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
            // His "he also builds towers at the base itself, instead of where the walls stop enemies" (the round 50 replay): on the abbey at its
            // start, the first two towers asked reach the stack point, just outside the map's wall on the monsters' road.
            ("need:damage abbey-first-two-reach-the-stack-point", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 3000 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var old = Standing(sim, "arrow_tower").Select(t => t.id).ToHashSet();
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:supply" ? 1 : 0 });
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                var fresh = Standing(sim, "arrow_tower").Where(t => !old.Contains(t.id)).OrderBy(t => t.id).Take(2).ToList();
                string log = string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:")).Take(8)) + " | " + string.Join("; ", bot.Skipped.TakeLast(4));
                if (fresh.Count < 2) return $"{fresh.Count} towers: " + log;
                var stack = new Vec2(2.5f, -18);
                float Reach((int id, Vec2 at) x) => sim.World.TowerReach(sim.World.Buildings.items[sim.World.Buildings.TryResolve(x.id, out int s) ? s : 0]);
                var far = fresh.Where(t => Vec2.Dist(t.at, stack) > Reach(t)).ToList();
                Console.WriteLine("     the first towers: " + At(Standing(sim, "arrow_tower").Where(t => !old.Contains(t.id))));
                float heldShare = bot.Facts().First(f => f.Name == "cover:tonight:held").Value;
                if (heldShare <= 0.5f) return $"cover:tonight:held reads {heldShare:0.00} with fed towers at the wall";
                return far.Count == 0 ? null : $"towers that cannot reach the stack point (reach {Reach(far[0]):0}): {At(far)}: " + log;
            }),
            // The held share is 0 with no tower, and counts the start tower that reaches the wall.
            ("cover held-share", set =>
            {
                float Of(Scene scene) { var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }); for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } return bot.Facts().First(f => f.Name == "cover:tonight:held").Value; }
                float none = Of(OpenLine(0)), one = Of(Scene.Start(0));
                return none == 0 && one > 0.5f ? null : $"no tower {none:0.00}, the start tower {one:0.00}";
            }),
            // ... and they go on: the abbey's start line with its end taken by the first wall tower still grows to the wall. Six asked with the wood
            // there: at least five reach the stack point.
            // Set aside on 26 Nov, back on with FTT-197: since rules 129 the first tower stands on the ramp top at (-3,-15) and closes the junction side
            // the line's camp reached; the camp waited to be joined by need:supply, which has no spot while a camp waits, so it was taken down and the
            // bot stopped at 3 towers. A camp for a line is now joined every round (PlanBot.Needs.cs).
            ("need:damage abbey-more-towers-reach-the-stack-point", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 200 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var old = Standing(sim, "arrow_tower").Select(t => t.id).ToHashSet(); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:supply" ? 1 : c == "need:income" && SenseRules.Camps(sim).Count < 4 ? 3 : 0 });
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                var fresh = Standing(sim, "arrow_tower").Where(t => !old.Contains(t.id)).ToList(); var stack = new Vec2(2.5f, -18);
                int reach = fresh.Count(x => Vec2.Dist(x.at, stack) <= 20);
                return reach >= 5 ? null : $"{reach} of {fresh.Count} reach it: {At(fresh)}: " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:damage")).TakeLast(8)) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("damage")).TakeLast(5));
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
            // "Every need that cannot act says why, and its spots read 0": the build bench's volley game to the second dusk. The damage need is never
            // offered for more than 30 s on end while the pile pays a volley and it builds nothing (it read 20 spots for all of day 2).
            ("need:damage never-offered-when-it-cannot-act", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:income"] = 3, ["need:planks"] = 2.6, ["need:damage"] = 2.4, ["need:supply"] = 2 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => order.GetValueOrDefault(c) });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int worst = 0, run = 0, acts = 0, at = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Dusk); t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 20 != 0) continue;
                    int n = Acts(bot, "need:damage"); bool pays = sim.State.PileByItem[sim.State.ItemIndex("wood")] >= 100 && sim.State.PileByItem[sim.State.ItemIndex("plank")] >= 20;
                    // the dusk and the night are for other needs' time too: only by day
                    if (n == acts && pays && sim.State.Clock.Phase == Phase.Day && bot.SpotsLeft("need:damage") > 0 && bot.Facts().First(f => f.Name == "cover:next:gap").Value > 0) { if (++run > worst) { worst = run; at = t / 20; } } else run = 0;
                    acts = n;
                }
                Console.WriteLine($"     the damage need was offered and idle at most {worst} s on end (at {at} s)");
                return worst <= 30 ? null : $"offered for {worst} s on end (at {at} s) while it could not act: " + string.Join("; ", bot.Skipped.Where(l => l.Contains("need:damage")).TakeLast(3));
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
            // Nights 4 to 6 (his "go up to night 6"): the gap's best tower by the rows for the armoured and the giant (ballista), a flyer is met by a
            // tower that reaches it, and a crowd beside them does not hide them.
            ("need:damage big-bodies-get-ballistas", set =>
            {
                var bad = new List<string>();
                foreach (var (name, night, want) in new[]
                {
                    ("2 husks", new[] { ("husk", 2) }, "ballista_mast"), ("6 husks", new[] { ("husk", 6) }, "ballista_mast"), ("the ox", new[] { ("rift_ox", 1) }, "ballista_mast"),
                    ("40 runners and 2 husks", new[] { ("runner", 40), ("husk", 2) }, "ballista_mast"), ("40 runners and the ox", new[] { ("runner", 40), ("rift_ox", 1) }, "ballista_mast"),
                })
                {
                    var scene = OpenLine(600); scene.Pile["plank"] = 200; foreach (var n in night) scene.Night1.Add(n);
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 4 ? 1 : 0 });
                    for (int t = 0; t < 90 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    var got = bot.Log.Where(l => l.StartsWith("[need:damage]") && l.Contains(" on the line")).Select(l => l.Split("s ", 2).Last()).ToList();
                    int ball = got.FindIndex(l => l.StartsWith("ballista") || l.Contains("ballista")), arrow = got.FindIndex(l => l.Contains("arrow tower"));
                    Console.WriteLine($"     {name}: " + string.Join(" | ", bot.Log.Select(l => l.Length > 110 ? l.Substring(0, 110) : l)));
                    if (ball < 0 || arrow >= 0 && arrow < ball) bad.Add($"{name}: ballista at {ball}, arrow at {arrow}");
                }
                return bad.Count == 0 ? null : string.Join("; ", bad);
            }),
            ("need:damage drakelings-get-a-tower-that-reaches-them", set =>
            {
                var scene = OpenLine(600); scene.Pile["plank"] = 200; scene.Night1.Add(("bone_drakeling", 6));
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                var first = bot.CoverNight(0).ByKind["air"];
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var after = bot.CoverNight(0).ByKind["air"];
                string got = $"air need {first.need:0.0} have {first.have:0.0} to {after.have:0.0}; " + string.Join(" | ", bot.Log);
                Console.WriteLine("     " + got);
                return first.need > 0 && after.have > first.have ? null : got + " / " + string.Join(" | ", bot.Skipped.TakeLast(2));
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
            // "A pick that cannot be paid never blocks a payable one" (design, 24 Nov; found by the bots session): a spot on a slope asks stone its row does
            // not, and one such spot ended the whole call ("not_enough_stone", no tower that day). The abbey with its fire at level 2, wood and planks in
            // the pile, no stone, a belt up the east side where the slope is: towers go up, and no spot's own price ends the search.
            // 26 Nov (FTT-114): rules 127 put no building on a slope, so this plays the rules before 127, where such spots exist (a spot dear
            // for any reason must still not end the search). Rules 130 price the slope again, but the bot keeps towers off it (FTT-207).
            ("need:damage a-dear-spot-never-blocks-a-payable-one", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true, Rules = World.RulesNoSlope - 1 }); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                int dear = 0; float widest = 0;
                for (int t = 0; t < 240 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Day; t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 40 != 0) continue;
                    foreach (var name in new[] { "arrow_tower", "volley_tower" })
                        for (int x = 4; x <= 12; x++) for (int y = -14; y <= -5; y++) { var c = sim.Check(new PlaceBuilding(name, new Vec2(x, y), 0)); if (c.Reason == "not_enough_stone") dear++; }
                }
                int up = New(sim, "arrow_tower", StartTower).Count + Standing(sim, "volley_tower").Count() + Standing(sim, "ballista_mast").Count();
                string got = $"{up} towers, {dear} checks found a spot that asks stone; " + string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:damage")).TakeLast(4));
                Console.WriteLine("     " + got);
                return dear > 0 && up >= 4 && !bot.Skipped.Any(l => l.Contains("need:damage: not_enough_stone")) ? null : got;
            }),
            // 26 Nov (FTT-181): the same opening on today's rules (127, no building on a sloped tile, a junction included). The start belt runs
            // down the west slope; every branch was tried from its sloped tiles and refused, so it built 1 tower by dusk ("no spot beside a line
            // reaches where the monsters are held"). Branching from a flat tile of the belt, at least 4 towers stand by dusk (180 s).
            ("need:damage abbey-towers-on-the-flat", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                for (int t = 0; t < 240 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Day; t++) { bot.Step(); sim.Tick(); }
                var fresh = New(sim, "arrow_tower", StartTower).Concat(Standing(sim, "volley_tower")).Concat(Standing(sim, "ballista_mast")).ToList();
                string got = $"{fresh.Count} towers by {sim.State.Clock.Tick / SimTime.TicksPerSecond} s: {At(fresh)}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:damage")).TakeLast(6)) + " | " + string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:damage")).TakeLast(4));
                Console.WriteLine("     " + got);
                return fresh.Count >= 4 ? null : got;
            }),
            // FTT-207 (26 Nov, card bot-ramps-130): rules 130 take a building on a leaning ramp tile again, for a stone extra. The bot put a tower on
            // the abbey's east ramp beside a junction at its edge (guard seed 124, day 4, (14,-18)), and the guard lost that night: 208/219 of 576 with
            // ramp towers, 209/219 with its towers kept on level ground. Here a camp east of the ramp is belted across it with junctions on the
            // ramp's belt, and stone in the pile pays the slope: towers go up, none on a tile that asks the slope's stone. Red before: (11,-21).
            ("need:damage towers-off-the-ramps", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200, ["stone"] = 400 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true, FireCannotGoOut = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                var campAt = OnTree(sim, new Vec2(24, -20));   // FTT-397: on the tree nearest (24,-20) (rules 146)
                if (!sim.Apply(new PlaceBuilding("lumber_camp", campAt, 0)).Ok) return $"the scene is wrong: no camp at ({campAt.x},{campAt.y})";
                int camp = Standing(sim, "lumber_camp").OrderBy(x => Vec2.Dist(x.at, campAt)).First().id;
                var way = sim.RouteBelt(camp, sim.State.Hearthfire.Id);
                if (!way.Ok || !sim.Apply(new PlaceBelt(new List<Vec2>(way.Points))).Ok) return "the scene is wrong: no belt from the east camp " + way.Reason;
                foreach (var jp in new[] { new Vec2(14.5f, -19.5f), new Vec2(11.5f, -19.5f), new Vec2(8.5f, -16.5f), new Vec2(8.5f, -11.5f) })
                    if (!sim.Apply(new PlaceBuilding(CommandLog.Junction, jp, 0)).Ok) return $"the scene is wrong: no junction at ({jp.x},{jp.y})";
                while (sim.State.Clock.Day <= 2) { bot.Step(); sim.Tick(); }
                var w = sim.World; var fresh = new List<(int id, Vec2 at)>();
                foreach (var name in new[] { "arrow_tower", "volley_tower", "ballista_mast" }) fresh.AddRange(New(sim, name, StartTower));
                var onRamp = fresh.Where(x => w.Buildings.TryResolve(x.id, out int s) && !w.SlopeExtra(w.Buildings.items[s].Kind, x.at).IsFree).ToList();
                string got = $"{fresh.Count} towers {At(fresh)}; on a ramp for stone: {onRamp.Count} {At(onRamp)}";
                Console.WriteLine("     " + got);
                return fresh.Count >= 4 && onRamp.Count == 0 ? null : got;
            }),
            // Card bot-iron-blast B6 (FTT-116): towers where a blast cannot take them all. On the abbey's first day, no new tower stands within the widest
            // blast of the monsters' rows (a crush, a fuse, a splash) of a wall on the road on its own level (the rules' Reaches: higher ground is safe), and
            // no blast of that size on the road (where the monsters are) takes three towers.
            ("need:damage towers-out-of-one-blast", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                for (int t = 0; t < 240 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Day; t++) { bot.Step(); sim.Tick(); }
                var w = sim.World; float r = sim.Content.Tables.Enemies.Max(e => Math.Max(Math.Max(e.BlastRadius, e.SmashRadius), e.Shot?.Splash ?? 0));
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), bot.Live);
                var walls = new List<Vec2>(); for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s) && w.Walls.items[s].Hp > 0) { var c = (w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f; if (road.Any(q => Vec2.Dist(q, c) <= r)) walls.Add(c); }   // the wall across the road, as far as a monster standing on the road at it reaches
                var towers = Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower")).Concat(Standing(sim, "ballista_mast")).ToList();
                var fresh = towers.Where(x => Vec2.Dist(x.at, StartTower) > 0.5f).ToList();
                var byWall = fresh.Where(x => walls.Any(c => Vec2.Dist(c, x.at) <= r && w.Reaches(c, x.at, ReachWay.Floor))).ToList();
                // a blast lands where the monsters are: on the road
                var rows = road.Where(q => towers.Count(y => Vec2.Dist(q, y.at) <= r && w.Reaches(q, y.at, ReachWay.Floor)) >= 3).Select(q => (0, q)).ToList();
                string got = $"blast {r:0.#} m, {walls.Count} road wall pieces, {fresh.Count} new towers {At(fresh)}; within a blast of a road wall: {At(byWall)}; road points where one blast takes three: {rows.Count} {At(rows.Take(4))}";
                Console.WriteLine("     " + got);
                if (fresh.Count < 3) return "too few towers to judge: " + got;
                return byWall.Count == 0 && rows.Count == 0 ? null : got;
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
            // Line room (design, 24 Nov): towers shoot only at night and start it with a full store, so a line at its full count of arrow towers (two a
            // camp) still takes a volley for a crowd and a ballista for the ox, and no tower stands empty over 5 s of the night; a third arrow tower not.
            ("need:damage a-full-line-takes-a-thrifty-tower", set =>
            {
                var bad = new List<string>();
                foreach (var (what, enemy, n, want) in new[] { ("a crowd", "runner", 30, "volley tower"), ("the ox", "rift_ox", 1, "ballista mast") })
                {
                    var scene = FullLine(60); scene.Pile["plank"] = 12; scene.Night1.Add((enemy, n));
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                    int spots = -1;
                    for (int t = 0; t < 1200 * SimTime.TicksPerSecond && !bot.Log.Any(l => l.StartsWith("[night]")); t++) { bot.Step(); sim.Tick(); if (t == 60) spots = bot.SpotsLeft("need:damage"); }
                    var night = bot.Nights.FirstOrDefault();
                    string got = $"{what}: {night?.Line()} / " + string.Join(" | ", bot.Log.Where(l => l.StartsWith("[need"))) + " / " + string.Join(" | ", bot.Skipped.TakeLast(2));
                    Console.WriteLine("     " + got);
                    // FTT-397 (the lead's call, 28 Nov): a thrifty tower joins a full line only at half the hungriest tower's use (PlanBot.Flow.cs); the
                    // ballista (20 a minute beside arrow towers at 30) never is one, so for the ox the bot rightly builds the volley and says what the best
                    // lacked. Before rules 146 the ballista got in by luck (the line showed spare flow at 225 s).
                    bool fellBack = enemy == "rift_ox" && bot.Log.Any(l => l.StartsWith("fallback of need:damage") && l.Contains(want + " (") && l.Contains("not built:") && l.Contains("volley tower instead"))
                        && bot.Log.Any(l => l.StartsWith("[need:damage]") && l.Contains("volley tower") && l.Contains(" on the line"));
                    if (!fellBack && !bot.Log.Any(l => l.StartsWith("[need:damage]") && l.Contains(want) && l.Contains(" on the line"))) bad.Add(got);
                    // 26 Nov (FTT-168): stores hold about 20 s of fire since the scarce ammunition (25 Nov) and the camp's line brings nothing by night, so
                    // the ox (10,500 life since FTT-139, it lasts the whole night) empties every store whatever the bot lays; the empty store check stays
                    // for the crowd, whose night ends while the stores last
                    else if (night == null || enemy != "rift_ox" && night.Towers.Values.Any(x => x.EmptySeconds > 5)) bad.Add("empty: " + got);
                }
                return bad.Count == 0 ? null : string.Join("; ", bad);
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
            // Design and the learner, 24 Nov (round 82's day 5: nine volleys on a line "giving 180" whose branch brought nothing, three towers dry on it, one
            // of them on the very spot a tower was taken down from): while a tower of a line has had no shots for 45 s none is added to it, and none
            // within 10 m of it that day, though its makers' sum has room.
            ("need:damage never-a-tower-nothing-feeds", set =>
            {
                var scene = OpenLine(600); scene.Pile["plank"] = 200; scene.Night1.Add(("runner", 60));
                scene.Buildings.Add(("belt_junction", new Vec2(-4.5f, -9.5f), 0)); scene.Buildings.Add(("volley_tower", new Vec2(-3, -9), 0));
                scene.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.Add(new List<Vec2> { new Vec2(-4.5f, -9.5f), new Vec2(-4.5f, -16.5f) });
                (int built, bool asked) Of(bool dry)
                {
                    var sim = scene.Make(set); PlanBot? bot = null; bool from = false;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "volley_tower" }, Scorer = (b, c) => from && c == "need:damage" ? 1 : 0 });
                    int spots = 0;
                    for (int t = 0; t < 110 * SimTime.TicksPerSecond; t++)
                    {
                        bot.Step(); sim.Tick(); from = t > 70 * SimTime.TicksPerSecond;
                        if (from) spots = Math.Max(spots, bot.SpotsLeft("need:damage"));
                        if (dry) for (int s = 0; s < sim.State.Buildings.High; s++) if (sim.State.Buildings.IsAlive(s) && sim.State.IsTower(sim.State.Buildings.Items[s]) && Vec2.Dist(sim.State.Buildings.Items[s].Pos, new Vec2(-3, -9)) < 1) { Array.Clear(sim.State.Buildings.Items[s].Shots, 0, sim.State.Buildings.Items[s].Shots.Length); Array.Clear(sim.State.Buildings.Items[s].Stock, 0, sim.State.Buildings.Items[s].Stock.Length); }
                    }
                    return (Standing(sim, "volley_tower").Count() - 1, spots > 0);
                }
                var fed = Of(false); var none = Of(true);
                string got = $"its tower fed: {fed.built} more, offered {fed.asked}; its tower dry: {none.built} more, offered {none.asked}"; Console.WriteLine("     " + got);
                return fed.built > 0 && none.built == 0 && !none.asked ? null : got;
            }),
            // The learner's day 5 (nine volleys in 45 s) and the belts session's street: a tower counts toward the gap the next one is ordered for from its
            // order on a line with room, not from its first wood. A gap of so many towers: so many are ordered in the first 45 s, one over at most.
            ("need:damage an-ordered-tower-counts", set =>
            {
                var scene = OpenLine(2000); scene.Pile["plank"] = 200; scene.Night1.Add(("runner", 20));
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "volley_tower" }, Scorer = (b, c) => c == "need:damage" ? 1 : 0 });
                for (int t = 0; t < 40; t++) sim.Tick();
                var first = bot.CoverNight(0); var T = sim.Content.Tables;
                int wants = (int)Math.Ceiling(first.ByKind["blast"].gap / PlanBot.TowerDps(T, T.Buildings[T.FindBuilding("volley_tower")], T.Enemies[T.FindEnemy("runner")], 20));
                int Up() => bot!.Log.Count(l => l.StartsWith("[need:damage]") && l.Contains("volley tower at"));
                for (int t = 0; t < 60 * SimTime.TicksPerSecond && Up() < wants; t++) { bot.Step(); sim.Tick(); }
                float left = bot.GapToClose() is var (_, gap, _) ? gap : 0;
                string got = $"the gap asks {wants}, ordered {Up()}, the gap then {left:0.0} of {first.ByKind["blast"].gap:0.0}"; Console.WriteLine("     " + got);
                return wants > 0 && Up() == wants && left <= 0.125f * first.ByKind["blast"].need ? null : got;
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
            // Design, 24 Nov (upgrades are the brain's, through need:upgrade): paid only from what tonight's towers and the fire's next level leave, the
            // step with the most damage an item first, and the fact says what it adds. The fire at its top level, so only the towers claim.
            ("need:upgrade only-from-what-is-left", set =>
            {
                (int spots, float adds, int steps, string log) Of(int planks)
                {
                    var scene = FullLine(600); scene.Pile["plank"] = planks; scene.Night1.Add(("runner", 60));   // 600: the towers' wood doubled (FTT-185), was 300
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "arrow_tower", "volley_tower" }, Scorer = (b, c) => c == "need:upgrade" && Acts(bot!, "upgrade") < 1 ? 1 : 0 });
                    for (int t = 0; t < 20 * 20; t++) sim.Tick();
                    var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                    for (int t = 0; t < 30 * 20; t++) { bot.Step(); sim.Tick(); }
                    return ((int)f["spots:upgrade"], f["upgrade:adds"], bot.Log.Count(l => l.Contains("up a step")), string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:upgrade")).TakeLast(1)));
                }
                var few = Of(24); var many = Of(400);
                string got = $"24 planks: spots {few.spots} adds {few.adds:0.0} steps {few.steps} ({few.log}); 400 planks: spots {many.spots} adds {many.adds:0.0} steps {many.steps} ({many.log})"; Console.WriteLine("     " + got);
                return few.spots == 0 && few.steps == 0 && few.adds == 0 && many.spots > 0 && many.adds > 0 && many.steps == 1 ? null : got;
            }),
            // FTT-114 (his plan, 26 Nov: upgrade a tower before building a new one): the damage need, the start tower fed, a crowd tonight, planks for a
            // step. The step is taken instead of a new tower only when it gives at least the tower's damage a second an item (the price plus the ammo
            // its store eats). On today's rows the arrow tower's plank step gives about a third of a new tower's, so the tower is built; with the
            // step's damage made five times (a row a test may change: restored after), the step is taken and no tower is built.
            ("need:damage a-step-before-a-new-tower", set =>
            {
                var tier = (JObject)((JArray)set.Buildings["arrow_tower"]!["tiers"]!)[0]!; var was = tier["damageScale"]!.DeepClone();
                (int steps, int towers, string log) Of(float? damageScale)
                {
                    if (damageScale is float d) tier["damageScale"] = d;
                    try
                    {
                        var scene = Scene.Start(2000); scene.Pile["plank"] = 400; scene.Night1.Add(("runner", 60));
                        var sim = scene.Make(set); PlanBot? bot = null;
                        int Towers() => Enumerable.Range(0, sim.State.Buildings.High).Count(s => sim.State.Buildings.IsAlive(s) && sim.State.IsTower(sim.State.Buildings.Items[s]));
                        int before = Towers();
                        bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "arrow_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, "need:damage") < 1 ? 1 : 0 });
                        for (int t = 0; t < 20 * 20; t++) sim.Tick();   // the start tower fed: a tower that has not shot yet is not weighed for a step
                        for (int t = 0; t < 30 * 20; t++) { bot.Step(); sim.Tick(); }
                        return (bot.Log.Count(l => l.Contains("up a step rather than")), Towers() - before, string.Join(" | ", bot.Log.Where(l => l.StartsWith("[need:damage]") || l.StartsWith("no step for need:damage")).Take(2)));
                    }
                    finally { tier["damageScale"] = was.DeepClone(); }
                }
                var today = Of(null); var strong = Of(5f);
                string got = $"today's step: steps {today.steps}, new towers {today.towers} ({today.log}); a step five times: steps {strong.steps}, new towers {strong.towers} ({strong.log})"; Console.WriteLine("     " + got);
                return today.steps == 0 && today.towers == 1 && today.log.Contains("no step for need:damage") && strong.steps == 1 && strong.towers == 0 ? null : got;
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
            // Round 90's night 6 (24 Nov): ballistas and volleys went up in the night on a line that gave 0 ("the line gives 0, its towers use 43"): in the night
            // the light tower's need read 0, so any line had room for it. A full line whose camp is dead, in the night: none goes up.
            ("need:damage no-light-tower-on-a-dead-line-at-night", set =>
            {
                (int built, float given) Of(bool dead)
                {
                    var scene = FullLine(400); scene.Pile["plank"] = 60; scene.Night1.Add(("rift_ox", 1)); if (dead) { scene.Trees.Clear(); scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Buildings.Add(("lumber_camp", new Vec2(-9, -3), 0)); scene.Trees.Add(new Vec2(-14, -7)); }
                    var sim = scene.Make(set); PlanBot? bot = null; bool night = false; int before = 0;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "arrow_tower", "ballista_mast" }, Scorer = (b, c) => night && c == "need:damage" ? 1 : 0 });
                    for (int t = 0; t < 900 * 20 && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                    night = true; before = bot.Log.Count(l => l.StartsWith("[need:damage]") && l.Contains(" on the line")); float given = PlanBot.LinesOf(sim).Sum(l => l.Given);
                    for (int t = 0; t < 25 * 20 && sim.State.Clock.Phase == Phase.Night; t++) { bot.Step(); sim.Tick(); }
                    return (bot.Log.Count(l => l.StartsWith("[need:damage]") && l.Contains(" on the line")) - before, given);
                }
                var dead = Of(true);
                string got = $"the dead line gives {dead.given}: {dead.built} towers ordered in the night"; Console.WriteLine("     " + got);
                return dead.built == 0 ? null : got;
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
            // Learner and design, 24 Nov (round 91, seed 4, day 8): a gap of 80 and 1,400 wood with nothing offered, as no spot beside the line reaches where the wall
            // holds the monsters and rock keeps the line from growing there. The best spot that shoots the road is taken, and the bot says so.
            ("need:damage shoots-the-road-when-no-line-reaches-the-hold", set =>
            {
                var scene = Scene.Start(300); scene.Pile["plank"] = 60; scene.Night1.Add(("runner", 20));
                scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                // the line goes far round by the west and ends 10 m from the road, north of the hold; rock keeps every belt from going to the hold
                scene.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -8.5f), new Vec2(-34.5f, -8.5f), new Vec2(-34.5f, -30.5f), new Vec2(-7.5f, -30.5f) };
                scene.Rocks.Add((new Vec2(-32, -12), new Vec2(-2, -10))); scene.Rocks.Add((new Vec2(-32, -26), new Vec2(-2, -23))); scene.Rocks.Add((new Vec2(-33, -26), new Vec2(-31, -10))); scene.Rocks.Add((new Vec2(-3.9f, -10), new Vec2(-1, -6))); scene.Rocks.Add((new Vec2(-50, -46), new Vec2(-3, -34)));
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 1 : 0 });
                for (int t = 0; t < 40; t++) sim.Tick();
                for (int t = 0; t < 170 * 20; t++) { bot.Step(); sim.Tick(); }
                var masts = Standing(sim, "ballista_mast").ToList();
                string got = $"{masts.Count} masts {At(masts)}; " + string.Join(" | ", bot.Log.Where(l => l.StartsWith("[need:damage]")).Select(l => l.Length > 150 ? l.Substring(l.Length - 150) : l)) + " | " + string.Join(" | ", bot.Skipped.TakeLast(3)); Console.WriteLine("     spots: " + got);
                return masts.Count > 0 && bot.Log.Any(l => l.Contains("shooting the road")) ? null : got;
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
            // Design and belts, 24 Nov (night 8: the husks' domes; 26 Nov: archers, the catapult cracks no dome now): the damage need asks a catapult, which no line feeds. With a quarry, its price and blocks in the
            // pile and stone in the fire's reach, a mine goes up and a lane lays catapults that get shots; with no quarry it says why and nothing is built.
            ("need:damage a-kind-no-line-feeds-gets-a-lane", set =>
            {
                (int masts, int shots, string said, int spots) Play(bool quarry)
                {
                    var s = new Scene(); s.Pile["wood"] = 4000; s.Pile["plank"] = 400; s.Pile["block"] = 400; if (quarry) s.Quarries.Add(new Vec2(-30, -20));   // 4000: the catapult's wood doubled (FTT-185), was 2000
                    s.Night1.Add(("bone_archer", 4));   // 26 Nov (catapult-no-crack): archers, which a rock hits twice over; the husks' domes no longer call a catapult
                    var sim = s.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "catapult", "mine" }, Scorer = (b, c) => c == "need:damage" ? 1 : 0 });
                    for (int t = 0; t < 60; t++) { bot.Step(); sim.Tick(); }
                    int spots = bot.SpotsLeft("need:damage");
                    for (int t = 0; t < 180 * 20; t++) { bot.Step(); sim.Tick(); }
                    int stone = sim.Content.Tables.Items.Find("stone"); int up = 0, shots = 0;
                    for (int b = 0; b < sim.State.Buildings.High; b++) if (sim.State.Buildings.IsAlive(b) && sim.Content.Tables.Buildings[sim.State.Buildings.Items[b].Kind].Name == "catapult") { up++; shots += sim.State.Buildings.Items[b].Shots[stone]; }
                    return (up, shots, string.Join(" | ", bot.Log.Where(l => l.Contains("need:damage")).Take(3)) + " / " + string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:damage")).TakeLast(2)), spots);
                }
                var with = Play(true); var none = Play(false);
                string got = $"with a quarry: spots {with.spots}, {with.masts} catapults, {with.shots} stones in them, {with.said}; with none: {none.masts}, {none.said}"; Console.WriteLine("     lane: " + got);
                return with.spots > 0 && with.masts > 0 && with.shots > 0 && none.masts == 0 && none.said.Contains("catapult") ? null : got;
            }),
            // Design, 24 Nov (seed 9 of night 9: 8 to 19 stone steps payable at every look and none taken): a volley tower with no plank step left, blocks and planks
            // above what the night's towers and the fire ask, no fire monsters coming: before, upgrade reads 0 spots and nothing is spent; now it takes the stone
            // step, the damage it adds in the log, and with no blocks it says why. A stage with no stone walls takes none.
            ("need:upgrade stone-step-that-adds-damage", set =>
            {
                (int spots, int acts, string said, int tier, byte material) Play(int block, string[]? allow)
                {
                    var scene = FullLine(300); scene.Pile["plank"] = 400; scene.Pile["block"] = block; scene.Night1.Add(("runner", 60));
                    scene.Buildings.RemoveAll(b => b.kind == "arrow_tower"); scene.Buildings.Add(("volley_tower", new Vec2(-3, -13), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(-4, -17), 0));
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = allow == null ? null : new HashSet<string>(allow), Scorer = (b, c) => c == "need:upgrade" ? 1 : 0 });
                    int volley = -1; for (int t = 0; t < 400; t++) { bot.Step(); sim.Tick(); }
                    for (int b = 0; b < sim.State.Buildings.High; b++) if (sim.State.Buildings.IsAlive(b) && sim.Content.Tables.Buildings[sim.State.Buildings.Items[b].Kind].Name == "volley_tower") volley = b;
                    int spots = bot.SpotsLeft("need:upgrade");
                    for (int t = 0; t < 40 * 20; t++) { bot.Step(); sim.Tick(); }
                    var v = sim.State.Buildings.Items[volley];
                    return (spots, bot.Log.Count(l => l.StartsWith("[upgrade]")), string.Join(" | ", bot.Log.Where(l => l.StartsWith("[upgrade]")).Take(2)) + " / " + string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:upgrade")).TakeLast(1)), sim.World.TierCount(v.Id), v.Material);
                }
                var rich = Play(400, null); var poor = Play(0, null); var barred = Play(400, new[] { "lumber_camp", "arrow_tower", "volley_tower" });
                string got = $"400 blocks: spots {rich.spots}, {rich.acts} acts, volley at step {rich.tier}; {rich.said}; no blocks: spots {poor.spots}, step {poor.tier}, {poor.said}; no stone in the stage: step {barred.tier}"; Console.WriteLine("     upgrade: " + got);
                // 26 Nov (FTT-168): since the upgrade ladders a tower's first step is plank (planks only), so with no blocks or no stone in the stage the
                // volley may take it; what must not happen is a stone step. Rich: a stone step reached; poor and barred: still wood.
                return rich.spots > 0 && rich.acts > 0 && rich.material != Materials.Wood && poor.material == Materials.Wood && barred.material == Materials.Wood ? null : got + $"; materials {rich.material} {poor.material} {barred.material}";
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
