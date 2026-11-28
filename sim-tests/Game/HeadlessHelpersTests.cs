using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (design, content's style base runs: "towers kept full of stone arrows, the hero present and fighting, and on a lost night the
    /// margin"): DebugKeepHoppers, DebugHeroGuard, and NightResult's FireDamageBy, FireDamageLast and NearFireAtFall.
    /// </summary>
    public class HeadlessHelpersTests
    {
        readonly ITestOutputHelper output;
        public HeadlessHelpersTests(ITestOutputHelper o) { output = o; }

        static Hollowtide.Game.Sim New(bool fireStays = true)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = fireStays; so.CrowdSpacingScale = 1f; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            return sim;
        }

        [Fact]
        public void Kept_hoppers_stay_full_of_the_chosen_ammo_all_night()
        {
            var sim = New();
            var h = sim.State.Hearthfire.Pos;
            var tw = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 8), 2), 0));
            Assert.True(tw.Ok, tw.ToString());
            G.Run(sim, 20 * 10);
            Assert.Equal("unknown_kind", sim.Apply(new DebugKeepHoppers("no_such_item")).Reason);
            Assert.True(sim.Apply(new DebugKeepHoppers("stone_arrow")).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World; int stone = sim.Content.Tables.Items.Find("stone_arrow");
            int shots = 0;
            for (int t = 0; t < 20 * 40; t++)
            {
                if (t % 40 == 0) w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), h + new Vec2(0, 20), -1);
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.ShotFired && ev.Id == tw.Id) shots++;
            }
            w.Buildings.TryResolve(tw.Id, out int tb);
            ref readonly Building b = ref w.Buildings.items[tb];
            int max = sim.Content.Tables.Buildings[b.Kind].HopperMax;
            output.WriteLine($"shots {shots}, stone arrows in the hopper {b.Stock[stone]} of {max}, ammo {sim.Content.Tables.Items[b.Ammo]}");
            Assert.True(shots > 20, $"{shots} shots");
            Assert.True(b.Stock[stone] >= max - 2, $"{b.Stock[stone]} of {max}");
            Assert.Equal(stone, b.Ammo);
        }

        [Fact]
        public void The_guarding_hero_holds_his_spot_and_shoots_with_his_bow()
        {
            var sim = New();
            var h = sim.State.Hearthfire.Pos;
            var spot = h + new Vec2(10, 6);
            Assert.Equal("bad_shape", sim.Apply(new DebugHeroGuard(spot, -1, null)).Reason);
            Assert.True(sim.Apply(new DebugHeroGuard(spot, 3, "nearest")).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            G.Run(sim, 20 * 10);
            var w = sim.World;
            Assert.True(Vec2.Dist(sim.heroPos, spot) <= 3.5f, $"he walked to it: {Vec2.Dist(sim.heroPos, spot):0.0} m off");
            int hero = sim.heroUnitId, hits = 0;
            for (int t = 0; t < 20 * 20; t++)
            {
                if (t % 60 == 0) { int e = w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), spot + new Vec2(0, 14), -1); }
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.Hit && ev.Other == hero && ev.Amount > 0) hits++;
            }
            float off = Vec2.Dist(sim.heroPos, spot);
            // sent away (nothing left to shoot): the guard walks him back; with the guard off the same order takes him there
            Assert.True(sim.Apply(new DebugKillAllEnemies()).Ok);
            G.Run(sim, 20);
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(-10, 6))).Ok);
            G.Run(sim, 20 * 6);
            float guarded = Vec2.Dist(sim.heroPos, spot);
            Assert.True(sim.Apply(new DebugHeroGuard(spot, 0, null)).Ok);
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(-10, 6))).Ok);
            G.Run(sim, 20 * 6);
            float free = Vec2.Dist(sim.heroPos, spot);
            output.WriteLine($"his hits {hits}, off his spot while fighting {off:0.0} m; sent away while guarding: {guarded:0.0} m off, guard off: {free:0.0} m off");
            Assert.True(guarded <= 3.5f, $"{guarded:0.0} m");
            Assert.True(free > 10f, $"{free:0.0} m");
            Assert.True(hits > 3, $"{hits} hits");
            Assert.True(off <= 3.5f);
        }

        [Fact]
        public void A_lost_night_tells_who_hit_the_fire_and_who_stood_near_it()
        {
            var sim = New(fireStays: false);
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            for (int t = 0; t < 20 * 600 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            var w = sim.World; var h = sim.State.Hearthfire.Pos;
            for (int i = 0; i < 6; i++) w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), h + new Vec2(-3 + i, 4), -1);
            w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), h + new Vec2(0, 40), -1);   // far: not near the fire
            w.GoalRef.Hp = 60;
            for (int t = 0; t < 20 * 60 && !sim.State.WaitingRetry; t++) sim.Tick();
            var r = sim.State.NightResult;
            Assert.NotNull(r);
            Assert.True(r.Lost);
            output.WriteLine("fire damage by: " + string.Join(", ", r.FireDamageBy.Select(kv => $"{kv.Key} {kv.Value:0}")) + "; last 10 s: " + string.Join(", ", r.FireDamageLast.Select(kv => $"{kv.Key} {kv.Value:0}")) + "; near at the fall: " + string.Join(", ", r.NearFireAtFall.Select(n => $"{n.Kind} x{n.Count} life {n.LifeLeft:0}/{n.LifeFull:0}")));
            Assert.True(r.FireDamageBy.TryGetValue("runner", out float d) && d > 0);
            Assert.True(r.FireDamageLast.ContainsKey("runner"));
            var near = r.NearFireAtFall.Single(n => n.Kind == "runner");
            Assert.InRange(near.Count, 1, 6);
            Assert.True(near.LifeLeft > 0 && near.LifeLeft <= near.LifeFull);
        }
    }
}
