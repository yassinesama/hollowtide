#nullable enable
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT arrow-debug-load (for world's newmonsters proof scene: fire and stun arrows in flight from each tower): DebugKeepHoppers with
    /// an arrow item loads every tower that takes it with that item and makes it its ammo, so the tower shoots that arrow's projectile. Reads
    /// the LIVE content: the frozen copy predates fire_arrow and stun_arrow.
    /// </summary>
    public class ArrowLoadTests
    {
        readonly ITestOutputHelper output;
        public ArrowLoadTests(ITestOutputHelper o) { output = o; }

        [Theory]
        [InlineData("fire_arrow")]
        [InlineData("stun_arrow")]
        public void Every_tower_that_takes_the_arrow_shoots_it_once_loaded(string item) => ShootsAt(item, "runner");

        /// <summary>26 Nov, lead's check for the arrowfire proof scene: a fire arrow hurts the wraith (hurtOnlyBy fire), so every tower loaded with it shoots one.</summary>
        [Fact]
        public void Every_tower_loaded_with_fire_arrows_shoots_a_wraith() => ShootsAt("fire_arrow", "wraith");

        void ShootsAt(string item, string enemy)
        {
            var content = ContentSet.FromDirectory(Fixtures.LiveContentDir);
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 20 };
            var probe = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(content, o.MaxRing, o.Profile), 1, o);
            var t = probe.Content.Tables;
            int it = t.Items.Find(item);
            Assert.True(it >= 0, $"{item} is in the live content");
            var takers = new List<int>();
            for (int k = 0; k < t.Buildings.Count; k++)
                if (t.Buildings[k].Role == BuildingRole.Tower && it < t.Buildings[k].FeedByItem.Length && t.Buildings[k].FeedByItem[it] != null) takers.Add(k);
            Assert.NotEmpty(takers);
            foreach (int k in takers)
            {
                var kind = t.Buildings[k];
                var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(content, o.MaxRing, o.Profile), 1, o);
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
                foreach (var name in sim.Content.Tables.Items.Names) sim.Apply(new DebugGive(name, 9000));
                var h = sim.State.Hearthfire.Pos;
                var placed = sim.Apply(new PlaceBuilding(kind.Name, sim.SnapBuilding(h + new Vec2(0, 10), kind.Size), 0));
                Assert.True(placed.Ok, $"{kind.Name}: {placed}");
                G.Run(sim, 20 * 30);   // built
                Assert.True(sim.Apply(new DebugKeepHoppers(item)).Ok);
                Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
                Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
                Assert.True(sim.Apply(new DebugSpawnEnemyAt(enemy,h + new Vec2(0, 16), 3, 1f)).Ok);
                int want = kind.FeedByItem[it]!.Projectile, shot = int.MinValue;
                for (int tick = 0; tick < 20 * 20 && shot == int.MinValue; tick++)
                    foreach (var ev in sim.Tick().ToArray())
                        if (ev.Type == CoreEvents.ShotFired && ev.Id == placed.Id) { shot = ev.Kind; break; }
                Assert.True(sim.World.Buildings.TryResolve(placed.Id, out int bs));
                int ammo = sim.World.Buildings.items[bs].Ammo;
                output.WriteLine($"{kind.Name} with {item} at {enemy}: shot projectile {shot}, its {item} feed flies {want}; ammo {t.Items.Names[ammo]}");
                Assert.Equal(want, shot);
                Assert.Equal(it, ammo);   // the shot was this item's (two arrows can fly the same model)
            }
        }
    }
}
