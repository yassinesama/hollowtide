#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-281 ballista-fire-stun: the arrowfire and arrowstun proof scenes (Parade.cs ArrowFlightScene) saw the ballista shoot 0
    /// fire or stun bolts. This plays the scene's own setup in the rules: a ballista off the fire, loaded with one arrow, by day, the monster
    /// sent in 14 m north of the fire to walk to it. Live content (the frozen copy predates the two arrows).
    /// Cause: the scene put the ballista 6 m south and 6 m east of the fire; the monster stops on the fire's NORTH face, about 13 m from it,
    /// and the ballista reaches 10 m. The rules are right: on the north side, in reach, it shoots each arrow's own bolt.
    /// </summary>
    public class BallistaArrowSceneTests
    {
        readonly ITestOutputHelper output;
        public BallistaArrowSceneTests(ITestOutputHelper o) { output = o; }

        [Theory]
        [InlineData("fire_arrow", "wraith")]
        [InlineData("fire_arrow", "runner")]
        [InlineData("stun_arrow", "war_drummer")]
        [InlineData("stun_arrow", "runner")]
        public void A_ballista_loaded_with_one_arrow_shoots_its_bolt_at_a_monster_in_reach(string item, string enemy)
        {
            var (want, shot, _) = Play(item, enemy, new Vec2(6, 6));
            Assert.Equal(want, shot);
        }

        /// <summary>The scene's old spot: the monster never comes within the ballista's reach, so no bolt is the right answer.</summary>
        [Theory]
        [InlineData("fire_arrow", "wraith")]
        [InlineData("stun_arrow", "war_drummer")]
        public void South_of_the_fire_the_monster_stays_out_of_the_ballistas_reach(string item, string enemy)
        {
            var (_, shot, nearest) = Play(item, enemy, new Vec2(6, -6));
            Assert.Equal(int.MinValue, shot);
            Assert.True(nearest > 10f, $"nearest {nearest:F1} m");
        }

        (int want, int shot, float nearest) Play(string item, string enemy, Vec2 off)
        {
            var content = ContentSet.FromDirectory(Fixtures.LiveContentDir);
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 20 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(content, o.MaxRing, o.Profile), 1, o);
            var t = sim.Content.Tables;
            int k = t.Buildings.FindIndex(b => b.Name == "ballista_mast"), it = t.Items.Find(item);
            Assert.True(k >= 0 && it >= 0);
            var kind = t.Buildings[k];
            Assert.True(kind.Range <= 10f, $"the ballista reaches {kind.Range} m: the south case leans on 10");
            Assert.True(sim.Apply(new DebugBuildRadius(40)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            foreach (var name in t.Items.Names) sim.Apply(new DebugGive(name, 9000));
            var h = sim.State.Hearthfire.Pos;
            var placed = sim.Apply(new PlaceBuilding(kind.Name, sim.SnapBuilding(h + off, kind.Size), 0));
            Assert.True(placed.Ok, placed.ToString());
            G.Run(sim, 20 * 30);
            Assert.True(sim.Apply(new DebugKeepHoppers(item)).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt(enemy, h + new Vec2(0, 14), 1, 1f)).Ok);
            int want = kind.FeedByItem[it]!.Projectile, shot = int.MinValue;
            Assert.True(sim.World.Buildings.TryResolve(placed.Id, out int bs));
            var bpos = sim.World.Buildings.items[bs].Pos;
            float nearest = float.MaxValue;
            var e = sim.World.Enemies;
            for (int tick = 0; tick < 20 * 40 && shot == int.MinValue; tick++)
            {
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.ShotFired && ev.Id == placed.Id) { shot = ev.Kind; break; }
                for (int s = 0; s < e.High; s++)
                    if (e.IsAlive(s)) nearest = System.Math.Min(nearest, (new Vec2(e.x[s], e.y[s]) - bpos).Length);
            }
            output.WriteLine($"ballista at fire {off} with {item} at {enemy}: shot {shot}, want {want}, nearest monster {nearest:F1} m");
            return (want, shot, nearest);
        }
    }
}
