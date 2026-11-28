#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 22 Nov (board night-repair, Yassine: "repair or rebuild during the day should be same but during the night 10 to 15 times slower"):
    /// by day a repair or a rebuild is whole at once, as before. At night (limits "nightWorkSlow", 12 for the game) a repair is paid at once
    /// and its health comes back over the thing's build time times nightWorkSlow times the share it lacked; a rebuild rises as a frame over
    /// its whole build time times nightWorkSlow. The hero's mending by hand and a tower's wall mending go nightWorkSlow times slower too.
    /// </summary>
    public class NightRepairTests
    {
        readonly ITestOutputHelper output;
        public NightRepairTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;
        const float Slow = 12f;

        sealed class Yard
        {
            public Hollowtide.Game.Sim sim = null!; public int tower, wall, keeper; public Vec2 h;

            /// <summary>A night with no monster ends within a second: one stands pinned 80 m out, unhurt, so the night lasts (it steps 3 m to and fro each second: the stuck watch sees it move).</summary>
            public void Night()
            {
                Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
                keeper = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), h + new Vec2(80, 80), -1);
            }

            /// <summary>Steps on, the keeper held in place; the last tick's events.</summary>
            public SimEvent[] Tick(int ticks = 1)
            {
                var last = System.Array.Empty<SimEvent>();
                for (int i = 0; i < ticks; i++)
                {
                    last = sim.Tick().ToArray();
                    if (keeper == 0 || !sim.World.Enemies.TryResolve(keeper, out int k)) continue;
                    sim.World.Enemies.x[k] = h.x + 80 + (sim.World.Tick / Ticks % 2) * 3; sim.World.Enemies.y[k] = h.y + 80; sim.World.Enemies.hp[k] = sim.World.Enemies.maxHp[k];
                }
                return last;
            }
        }

        /// <summary>A stone wall piece and an arrow tower (which also mends walls in reach when mends is set) near the fire, standing finished, no waves.</summary>
        static Yard Make(int rules = World.RulesNow, float mends = 0f)
        {
            var c = G.Content();
            ((JObject)c.Limits)["nightWorkSlow"] = Slow; ((JObject)c.Limits)["wallsMendAtNight"] = true;   // rules 116 shuts walls at night; these test the slow night mend the switch keeps
            if (mends > 0) ((JObject)c.Buildings["arrow_tower"])["wallRepairPerSecond"] = mends;
            ((JObject)c.Buildings["arrow_tower"])["buildSeconds"] = 4;   // the tests' content stands things at once; the game's build times
            ((JObject)c.Buildings["walls"]!["stone"]!)["buildSeconds"] = 1;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 10), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            var wall = sim.Apply(new PlaceWall(h + new Vec2(-2, 14), h + new Vec2(2, 14), "stone"));
            Assert.True(wall.Ok, wall.ToString());
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            G.Run(sim, Ticks * 10);
            int wallId = 0;
            for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) { wallId = sim.World.Walls.items[s].Id; break; }
            Assert.True(wallId != 0);
            return new Yard { sim = sim, tower = tower.Id, wall = wallId, h = h };
        }

        static float WallHp(Yard y) { y.sim.World.Walls.TryResolve(y.wall, out int s); return y.sim.World.Walls.items[s].Hp; }
        static float WallMax(Yard y) { y.sim.World.Walls.TryResolve(y.wall, out int s); return y.sim.World.Walls.items[s].MaxHp; }
        static void SetWallHp(Yard y, float hp) { y.sim.World.Walls.TryResolve(y.wall, out int s); y.sim.World.Walls.items[s].Hp = hp; }

        /// <summary>Seconds until the wall is whole again (or max seconds), the health checked every tick never to fall back.</summary>
        static float SecondsToWhole(Yard y, float max)
        {
            float last = WallHp(y);
            for (int t = 0; t <= max * Ticks; t++)
            {
                if (WallHp(y) >= WallMax(y) - 0.01f) return t / (float)Ticks;
                Assert.True(WallHp(y) >= last - 0.01f, "it only mends");
                last = WallHp(y);
                y.Tick();
            }
            return float.MaxValue;
        }

        [Fact]
        public void A_wall_repair_is_whole_at_once_by_day_and_mends_slowly_at_night()
        {
            var day = Make();
            Assert.True(day.sim.Apply(new DebugSetPhase("day")).Ok);
            SetWallHp(day, WallMax(day) * 0.5f);
            Assert.True(day.sim.Apply(new RepairWall(day.wall)).Ok);
            Assert.Equal(WallMax(day), WallHp(day));

            var night = Make();
            night.Night();
            SetWallHp(night, WallMax(night) * 0.5f);
            float build = night.sim.World.BuildSecondsOf(night.wall);
            int blocks = night.sim.State.PileByItem[night.sim.Content.Tables.Items.Find("block")];
            var r = night.sim.Apply(new RepairWall(night.wall));
            Assert.True(r.Ok, r.ToString());
            Assert.True(night.sim.State.PileByItem[night.sim.Content.Tables.Items.Find("block")] < blocks, "paid at once");
            Assert.True(WallHp(night) < WallMax(night) * 0.55f, "not whole at once");
            Assert.False(night.sim.Apply(new RepairWall(night.wall)).Ok);   // busy: one repair at a time
            float took = SecondsToWhole(night, 60);
            output.WriteLine($"stone wall at half: build {build} s, at night whole after {took:0.0} s (expected {build * Slow * 0.5f:0.0})");
            Assert.InRange(took, build * Slow * 0.5f - 0.2f, build * Slow * 0.5f + 0.2f);

            var before = Make(World.RulesNightWork - 1);
            before.Night();
            SetWallHp(before, WallMax(before) * 0.5f);
            Assert.True(before.sim.Apply(new RepairWall(before.wall)).Ok);
            Assert.Equal(WallMax(before), WallHp(before));
        }

        [Fact]
        public void The_picture_tells_a_night_repair_from_a_rising_frame()
        {
            var y = Make();
            y.Night();
            SetWallHp(y, WallMax(y) * 0.5f);
            Assert.True(y.sim.Apply(new RepairWall(y.wall)).Ok);
            var frame = y.sim.Apply(new PlaceBuilding("arrow_tower", y.sim.SnapBuilding(y.h + new Vec2(-8, 10), 2), 0));
            Assert.True(frame.Ok, frame.ToString());
            y.Tick(Ticks);
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(y.sim).Fill(snap);
            int mend = -1, rising = -1;
            for (int i = 0; i < snap.SiteCount; i++) { if (snap.SiteId[i] == y.wall) mend = i; if (snap.SiteId[i] == frame.Id) rising = i; }
            Assert.True(mend >= 0 && rising >= 0, "both on the clock");
            Assert.True(snap.SiteMend[mend], "the repair is a mend");
            Assert.False(snap.SiteMend[rising], "the new tower is a frame");
            Assert.False(snap.SiteDown[mend]);
            Assert.InRange(snap.SiteProgress[mend], 0.05f, 0.5f);
        }

        [Fact]
        public void A_building_repair_mends_slowly_at_night()
        {
            var y = Make();
            var w = y.sim.World;
            y.Night();
            w.Buildings.TryResolve(y.tower, out int bs);
            float max = w.Buildings.items[bs].MaxHp;
            w.Buildings.items[bs].Hp = max * 0.25f;
            Assert.True(y.sim.Apply(new RepairBuilding(y.tower)).Ok);
            float expect = w.BuildSecondsOf(y.tower) * Slow * 0.75f;
            int t = 0;
            for (; t < Ticks * 60 && w.Buildings.items[bs].Hp < max - 0.01f; t++) y.Tick();
            output.WriteLine($"tower at a quarter: whole after {t / (float)Ticks:0.0} s (expected {expect:0.0})");
            Assert.InRange(t / (float)Ticks, expect - 0.2f, expect + 0.2f);
        }

        /// <summary>
        /// 26 Nov, rules 138 (card repair-instant-at-day, his words: "I repair during the night and it carries the time during the day; once
        /// day, it should be instant like it was"): a tower repair begun at night, the night over 2 s later. Its health after the first day ticks.
        /// </summary>
        float HpShareAfterDawn(int rules)
        {
            var y = Make(rules);
            var w = y.sim.World;
            y.Night();
            w.Buildings.TryResolve(y.tower, out int bs);
            float max = w.Buildings.items[bs].MaxHp;
            w.Buildings.items[bs].Hp = max * 0.25f;
            Assert.True(y.sim.Apply(new RepairBuilding(y.tower)).Ok);
            y.Tick(Ticks * 2);
            Assert.True(w.Buildings.items[bs].Hp < max * 0.9f, "still mending when the night ends");
            Assert.True(y.sim.Apply(new DebugSetPhase("day")).Ok);
            y.Tick(2);
            output.WriteLine($"rules {rules}: {w.Buildings.items[bs].Hp / max:0.000} of its health two ticks into the day");
            return w.Buildings.items[bs].Hp / max;
        }

        [Fact]
        public void A_repair_still_running_when_the_night_ends_is_whole_at_once_by_day()
        {
            Assert.Equal(1f, HpShareAfterDawn(World.RulesNow), 3);
            Assert.True(HpShareAfterDawn(World.RulesDayMend - 1) < 0.9f, "before rules 138 it went on mending through the day");
        }

        [Fact]
        public void A_rebuild_is_whole_at_once_by_day_and_rises_slowly_at_night()
        {
            foreach (bool atNight in new[] { false, true })
            {
                var y = Make();
                var w = y.sim.World;
                if (atNight) y.Night(); else Assert.True(y.sim.Apply(new DebugSetPhase("day")).Ok);
                Assert.True(w.ForceHit(y.tower, 0, true, new EventBuffer(64)));
                y.Tick();
                w.Buildings.TryResolve(y.tower, out int bs);
                Assert.True(w.Buildings.items[bs].Wrecked, "a ruin");
                var r = y.sim.Apply(new Rebuild(y.tower));
                Assert.True(r.Ok, r.ToString());
                float expect = atNight ? w.BuildSecondsOf(y.tower) * Slow : 0f;
                int t = 0;
                for (; t < Ticks * 90 && (w.Buildings.items[bs].Rising || w.OnSite(y.tower)); t++) y.Tick();
                output.WriteLine($"rebuild {(atNight ? "at night" : "by day")}: standing after {t / (float)Ticks:0.0} s (expected {expect:0.0})");
                Assert.InRange(t / (float)Ticks, expect - 0.2f, expect + 0.2f);
                Assert.Equal(w.Buildings.items[bs].MaxHp, w.Buildings.items[bs].Hp);
            }
        }

        [Fact]
        public void A_tower_mends_walls_slower_at_night()
        {
            float Mended(string phase)
            {
                var y = Make(mends: 50f);
                if (phase == "night") y.Night(); else Assert.True(y.sim.Apply(new DebugSetPhase(phase)).Ok);
                SetWallHp(y, 100f);
                y.Tick(Ticks * 4);
                return WallHp(y) - 100f;
            }
            float day = Mended("day"), night = Mended("night");
            output.WriteLine($"a tower mending 50 a second: 4 s by day {day:0}, at night {night:0}");
            Assert.InRange(day / night, Slow * 0.95f, Slow * 1.05f);
        }

        [Fact]
        public void The_hero_mends_by_hand_slower_at_night()
        {
            float Seconds(string phase)
            {
                var y = Make();
                var sim = y.sim;
                if (phase == "night") y.Night(); else Assert.True(sim.Apply(new DebugSetPhase(phase)).Ok);
                SetWallHp(y, 1f);
                Assert.True(sim.Apply(new HeroLoad(sim.State.Hearthfire.Id, "block")).Ok);
                y.Tick(Ticks * 20);
                Assert.True(sim.Apply(new HeroUnload(y.wall)).Ok);
                for (int t = 0; t < Ticks * 300; t++)
                {
                    foreach (var ev in y.Tick())
                        if (ev.Type == (int)EventType.WallRepaired && ev.Id == y.wall) return t / (float)Ticks;
                }
                return float.MaxValue;
            }
            float day = Seconds("day"), night = Seconds("night");
            float per = Make().sim.Content.Hero.LoadSecondsPerItem;
            output.WriteLine($"the hero's first mend after he is told: by day {day:0.0} s, at night {night:0.0} s (one item takes {per} s by day)");
            Assert.InRange(night - day, per * (Slow - 1) - 0.3f, per * (Slow - 1) + 0.3f);
        }
    }
}
