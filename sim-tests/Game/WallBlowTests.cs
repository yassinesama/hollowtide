#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-177 (fight's wall facts, FTT-120): World.WallBlow(enemy kind, wall kind) is what one blow or arrow of that enemy takes off
    /// that wall tonight, read from the same code the fight hits with (WallHit), so the bot needs no copy of the formula. Proved on a real
    /// fight: the first wall life lost equals it, for a runner on a palisade and an archer's arrow on a plank wall (the arrow share). An
    /// archer's fire arrow is another attack and not in it (switched off here).
    /// </summary>
    public class WallBlowTests
    {
        readonly ITestOutputHelper output;
        public WallBlowTests(ITestOutputHelper o) { output = o; }

        /// <summary>A ring of this wall 18 m round the fire, the enemy coming from the north at night; (the first wall life it takes, WallBlow).</summary>
        /// <summary>
        /// The same on this night, the map's moon on it a blood moon when asked; byDay is WallBlow read on that night's day, before dusk.
        /// </summary>
        (float lost, float blow) FirstBlow(string enemy, string wall) { var (lost, blow, _) = FirstBlow(enemy, wall, 1, false); return (lost, blow); }

        (float lost, float blow, float byDay) FirstBlow(string enemy, string wall, int night, bool bloodMoon)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; });
            var c = G.Content();
            ((Newtonsoft.Json.Linq.JObject)c.Enemies[enemy]!)["fireArrowEverySeconds"] = 0;   // its fire arrow is another attack (FireArrowDamage), not a blow: off, so the plain arrow is measured
            if (night > 1)
            {
                // G.Content leaves the moon forms out and the shipped nights do not grow: put the forms back and let each night hit harder, so both count.
                if (G.RealContent().Limits?["enemyForms"] is Newtonsoft.Json.Linq.JObject forms) c.Limits!["enemyForms"] = forms.DeepClone();
                c.Waves!["nightlyStrength"] = 1.2f;
            }
            var map = G.Treeless();
            if (bloodMoon) { map.FullMoons = new int[0]; map.BloodMoons = new[] { night }; }
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var w = sim.World;
            float r = 18f;
            var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], wall)); Assert.True(lay.Ok, lay.ToString()); }
            G.Run(sim, SimTime.TicksPerSecond * 30);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            while (sim.State.Clock.Day < night) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            G.Run(sim, 2);
            var t = w.Tables;
            int kind = t.FindEnemy(enemy), wallKind = -1;
            for (int i = 0; i < t.Walls.Count; i++) if (t.Walls[i].Name == wall) wallKind = i;
            Assert.True(kind >= 0 && wallKind >= 0);
            Assert.True(sim.State.Clock.Phase != Phase.Night, "read by day");
            float byDay = w.WallBlow(t.Enemies[kind], wallKind);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int id = w.SpawnEnemy(kind, h + new Vec2(0, 40), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f;
            float blow = w.WallBlow(t.Enemies[kind], wallKind);
            var before = new float[w.Walls.High];
            for (int i = 0; i < w.Walls.High; i++) before[i] = w.Walls.IsAlive(i) ? w.Walls.items[i].Hp : 0f;
            for (int tick = 0; tick < SimTime.TicksPerSecond * 90; tick++)
            {
                sim.Tick();
                for (int i = 0; i < before.Length; i++)
                {
                    if (!w.Walls.IsAlive(i) || w.Walls.items[i].Hp >= before[i]) continue;
                    float lost = before[i] - w.Walls.items[i].Hp;   // the one piece it hit, measured alone (a sum of every piece's life rounds away the last digits)
                    output.WriteLine($"{enemy} on {wall}, night {night}{(bloodMoon ? " blood moon" : "")}: first blow {lost}, WallBlow {blow} at night, {byDay} by day");
                    return (lost, blow, byDay);
                }
            }
            Assert.Fail($"{enemy} never hit the {wall}");
            return default;
        }

        /// <summary>
        /// FTT wallblow-moon-ahead (Codex, build 6 review; fight for the strength): by day WallBlow is the coming night's blow, its moon and
        /// its strength, so the bot and the wall card see a blood moon coming. Night 3, so the strength has grown since night 1.
        /// </summary>
        [Fact]
        public void By_day_WallBlow_is_the_blow_of_the_coming_blood_moon_night()
        {
            var (lost, blow, byDay) = FirstBlow("runner", "palisade", 3, true);
            var (plainLost, _, plainByDay) = FirstBlow("runner", "palisade", 3, false);
            var (firstLost, _, _) = FirstBlow("runner", "palisade", 1, false);
            Assert.True(lost > plainLost * 1.01f, $"the blood moon hits harder: {lost} against {plainLost}");
            Assert.True(plainLost > firstLost * 1.01f, $"night 3 hits harder than night 1: {plainLost} against {firstLost}");
            Assert.Equal(plainLost, plainByDay, 3);
            Assert.Equal(lost, blow, 3);
            Assert.Equal(lost, byDay, 3);
        }

        /// <summary>A treeless game whose nights grow 1.2 a night, moon forms on, a blood moon on bloodNight; walls none; enemies off.</summary>
        static Hollowtide.Game.Sim GrowingNights(int bloodNight) => GrowingNights(bloodNight, out _, out _, out _);

        static Hollowtide.Game.Sim GrowingNights(int bloodNight, out MapData map, out ContentSet content, out SimOptions o)
        {
            o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; });
            var c = G.Content();
            if (G.RealContent().Limits?["enemyForms"] is Newtonsoft.Json.Linq.JObject forms) c.Limits!["enemyForms"] = forms.DeepClone();
            c.Waves!["nightlyStrength"] = 1.2f;
            map = G.Treeless();
            map.FullMoons = new int[0]; map.BloodMoons = new[] { bloodNight };
            content = c;
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            return sim;
        }

        static float Blow(Hollowtide.Game.Sim sim, string enemy, string wall)
        {
            var t = sim.World.Tables;
            int wallKind = -1;
            for (int i = 0; i < t.Walls.Count; i++) if (t.Walls[i].Name == wall) wallKind = i;
            return sim.World.WallBlow(t.Enemies[t.FindEnemy(enemy)], wallKind);
        }

        /// <summary>
        /// FTT wallblow-edges point 1 (Codex, build 7 review): at dusk the day is over (Daylight false) but tonight's moon is only set when the
        /// night starts, so WallBlow read the plain moon of the last dawn. Dusk before a blood moon reads the blood moon's blow, as the day did.
        /// </summary>
        [Fact]
        public void At_dusk_WallBlow_reads_the_coming_blood_moon()
        {
            var sim = GrowingNights(3);
            while (sim.State.Clock.Day < 3) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            G.Run(sim, 2);
            float byDay = Blow(sim, "runner", "palisade");
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            Assert.Equal(Phase.Dusk, sim.State.Clock.Phase);
            float atDusk = Blow(sim, "runner", "palisade");
            output.WriteLine($"by day {byDay}, at dusk {atDusk}");
            Assert.Equal(byDay, atDusk, 4);
        }

        /// <summary>
        /// FTT wallblow-edges point 2: the tick hands SpawnStrength over before its calendar turns, so on the tick that brings dawn WallBlow
        /// read the night just ended for one tick. Read right after that tick, it is already the new day's (the next night's) blow.
        /// </summary>
        [Fact]
        public void On_the_dawn_tick_WallBlow_is_already_the_next_nights()
        {
            var sim = GrowingNights(99);
            while (sim.State.Clock.Day < 2) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int guard = 0;
            while (sim.State.Clock.Day < 3) { sim.Tick(); Assert.True(++guard < SimTime.TicksPerSecond * 600, "the night never ended"); }
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            float onDawnTick = Blow(sim, "runner", "palisade");
            G.Run(sim, 1);
            float nextTick = Blow(sim, "runner", "palisade");
            output.WriteLine($"on the dawn tick {onDawnTick}, one tick later {nextTick}");
            Assert.Equal(nextTick, onDawnTick, 4);
        }

        /// <summary>
        /// FTT wallblow-after-load (Codex, build 8): MoonComing is not saved, so a game loaded on a blood moon night read the plain moon's
        /// blow until its next tick. Loaded (ResumeState) or copied (the planner's look ahead), it reads the blood moon's blow at once.
        /// </summary>
        [Fact]
        public void Loaded_on_a_blood_moon_night_WallBlow_is_the_blood_moons_at_once()
        {
            var sim = GrowingNights(3, out var map, out var content, out var o);
            while (sim.State.Clock.Day < 3) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            G.Run(sim, 2);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            float blow = Blow(sim, "runner", "palisade");
            var loaded = Hollowtide.Game.Sim.ResumeState(map, content, sim.SaveState(), o);
            var copy = sim.Copy();
            float afterLoad = Blow(loaded, "runner", "palisade"), afterCopy = Blow(copy, "runner", "palisade");
            output.WriteLine($"blood moon night 3: {blow}, loaded {afterLoad}, copied {afterCopy}");
            Assert.Equal(blow, afterLoad, 4);
            Assert.Equal(blow, afterCopy, 4);
        }

        [Theory]
        [InlineData("runner", "palisade")]
        [InlineData("bone_archer", "plank")]
        public void WallBlow_is_the_life_one_real_blow_takes(string enemy, string wall)
        {
            var (lost, blow) = FirstBlow(enemy, wall);
            Assert.True(blow > 0, $"WallBlow {blow}");
            Assert.Equal(blow, lost, 3);
        }
    }
}
