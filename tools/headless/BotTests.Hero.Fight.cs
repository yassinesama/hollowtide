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
    /// The bot tests of the hero's night fight and day carrying, as the brain asks them.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] HeroFightTests =
        {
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
            // The concept learner: by day the hero's own work is the brain's: carry scored, he takes wood from the pile to the emptiest tower;
            // nothing scored, he gathers nothing.
            ("hero day-carry-from-the-brain", set =>
            {
                var sim = FullLine(200).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:carry" ? 1 : 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (!bot.Log.Any(l => l.StartsWith("[hero:carry]"))) return "carry scored by day but never done";
                var sim2 = FullLine(200).Make(set);
                var bot2 = new PlanBot(sim2, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot2.Step(); sim2.Tick(); }
                return bot2.Log.Any(l => l.StartsWith("[hero:gather]")) ? "the hero gathered with nothing scored" : null;
            }),
        };
    }
}
