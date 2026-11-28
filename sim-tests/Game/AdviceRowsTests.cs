using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 57 (content: the sim hardcoded five advice ids): advice.json rows with "when": "first_seen" fire the first time their
    /// "enemy" is on the map, once a game, and the "full_moon" row fires at the dusk before a full moon. A new kind needs only a row.
    /// </summary>
    public class AdviceRowsTests
    {
        readonly ITestOutputHelper output;
        public AdviceRowsTests(ITestOutputHelper o) { output = o; }

        static ContentSet WithRows()
        {
            var c = G.Content();
            c.Advice = JObject.Parse("{\"advice\": [{\"id\": \"first_bone_hound\", \"when\": \"first_seen\", \"enemy\": \"bone_hound\", \"line\": \"x\"}, {\"id\": \"full_moon\", \"when\": \"full_moon\", \"line\": \"y\"}, {\"id\": \"blood_moon\", \"when\": \"blood_moon\", \"line\": \"z\"}]}");
            return c;
        }

        List<string> Fired(int rules, bool fullMoon, bool bloodMoon = false)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var map = G.Map();
            if (fullMoon) map.FullMoons = new[] { 1 };
            if (bloodMoon) { map.FullMoons = new int[0]; map.BloodMoons = new[] { 1 }; }
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(WithRows(), o.MaxRing, o.Profile), 1, o);
            var fired = new List<string>();
            var h = sim.State.Hearthfire.Pos;
            int hound = sim.Content.Tables.FindEnemy("bone_hound");
            for (int t = 0; t < 20 * 1200 && !(sim.State.Clock.Day == 1 && sim.State.Clock.Phase == Phase.Night); t++)
            {
                if (t == 20 * 5 || t == 20 * 30) sim.World.SpawnEnemy(hound, h + new Vec2(0, 30), -1);   // twice: the advice comes once
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == (int)EventType.AdviceFired) fired.Add(sim.AdviceIdList[ev.Id]);
            }
            output.WriteLine($"rules {rules}{(fullMoon ? ", a full moon night 1" : "")}: " + string.Join(", ", fired));
            return fired;
        }

        [Fact]
        public void First_seen_and_full_moon_rows_fire_once_each()
        {
            Assert.DoesNotContain("first_bone_hound", Fired(World.RulesAdviceRows - 1, true));
            var now = Fired(World.RulesNow, true);
            Assert.Equal(1, now.Count(x => x == "first_bone_hound"));
            Assert.Equal(1, now.Count(x => x == "full_moon"));
            Assert.DoesNotContain("full_moon", Fired(World.RulesNow, false));
            Assert.DoesNotContain("blood_moon", now);
        }

        /// <summary>19 Nov night, rules 77 (content: blood moon on night 9, "Blood moon tonight"): a blood moon's dusk fires the blood_moon row, not the full_moon one.</summary>
        [Fact]
        public void A_blood_moon_fires_its_own_row()
        {
            var old = Fired(World.RulesBloodAdvice - 1, false, true);
            Assert.Contains("full_moon", old);
            Assert.DoesNotContain("blood_moon", old);
            var now = Fired(World.RulesNow, false, true);
            Assert.Equal(1, now.Count(x => x == "blood_moon"));
            Assert.DoesNotContain("full_moon", now);
        }

        /// <summary>
        /// 19 Nov night, rules 80 (content, design: before each night with a new kind the game tells what to build): a "night_coming" row with
        /// "night": N fires once on day N, the day before night N, with the side tonight's rift lies on; a "map" that is not this map keeps it quiet.
        /// </summary>
        [Fact]
        public void A_night_coming_row_fires_on_its_day_once()
        {
            List<(string id, int side, int day)> Fired80(int rules)
            {
                var c = G.Content();
                c.Advice = JObject.Parse("{\"advice\": [{\"id\": \"night1\", \"when\": \"night_coming\", \"night\": 1, \"line\": \"x\"}, {\"id\": \"night2\", \"when\": \"night_coming\", \"night\": 2, \"line\": \"y\"}, {\"id\": \"elsewhere\", \"when\": \"night_coming\", \"night\": 1, \"map\": \"nowhere\", \"line\": \"z\"}]}");
                var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
                var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
                Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
                var fired = new List<(string, int, int)>();
                for (int t = 0; t < 20 * 1200 && sim.State.Clock.Day <= 2; t++)
                    foreach (var ev in sim.Tick().ToArray())
                        if (ev.Type == (int)EventType.AdviceFired) fired.Add((sim.AdviceIdList[ev.Id], ev.Kind, sim.State.Clock.Day));
                output.WriteLine($"rules {rules}: " + string.Join(", ", fired));
                return fired;
            }
            Assert.DoesNotContain(Fired80(World.RulesNightComing - 1), f => f.id.StartsWith("night"));
            var now = Fired80(World.RulesNow);
            Assert.Single(now, f => f.id == "night1");
            Assert.Equal(1, now.First(f => f.id == "night1").day);
            Assert.Single(now, f => f.id == "night2");
            Assert.Equal(2, now.First(f => f.id == "night2").day);
            Assert.InRange(now.First(f => f.id == "night1").side, 0, 3);   // the side its rift lies on
            Assert.DoesNotContain(now, f => f.id == "elsewhere");
        }

        /// <summary>19 Nov night, rules 81 (content, "teach about repair after the first night"): a dawn_hurt row for night 1 fires at dawn 2 only if something is hurt.</summary>
        [Fact]
        public void A_dawn_hurt_row_fires_only_when_the_night_hurt_something()
        {
            bool Fired81(int rules, bool hurt)
            {
                var c = G.Content();
                c.Advice = JObject.Parse("{\"advice\": [{\"id\": \"mend\", \"when\": \"dawn_hurt\", \"night\": 1, \"line\": \"x\"}]}");
                var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
                var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
                Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                Assert.True(sim.Apply(new DebugGive("wood", 500)).Ok);
                var h = sim.State.Hearthfire.Pos;
                var wall = sim.Apply(new PlaceWall(h + new Vec2(8, -4), h + new Vec2(8, 2), "palisade"));
                Assert.True(wall.Ok, wall.ToString());
                bool fired = false;
                for (int t = 0; t < 20 * 1200 && sim.State.Clock.Day <= 2; t++)
                {
                    if (hurt && sim.State.Clock.Phase == Phase.Night && sim.World.Walls.TryResolve(wall.Id, out int ws) && sim.World.Walls.items[ws].Hp == sim.World.Walls.items[ws].MaxHp)
                        sim.World.Walls.items[ws].Hp *= 0.5f;
                    foreach (var ev in sim.Tick().ToArray())
                        if (ev.Type == (int)EventType.AdviceFired && sim.AdviceIdList[ev.Id] == "mend") { fired = true; Assert.Equal(2, sim.State.Clock.Day); }
                }
                output.WriteLine($"rules {rules}, hurt {hurt}: fired {fired}");
                return fired;
            }
            Assert.False(Fired81(World.RulesDawnHurt - 1, true));
            Assert.True(Fired81(World.RulesNow, true));
            Assert.False(Fired81(World.RulesNow, false));
        }
    }
}
