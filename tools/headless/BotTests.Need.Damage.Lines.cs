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
    /// The bot tests of a new tower and the line that feeds it: flow to spare, ordered towers, dead lines, lanes.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] NeedDamageLinesTests =
        {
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
        };
    }
}
