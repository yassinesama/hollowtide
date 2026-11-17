using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (Yassine: enemy archers should shoot the walls too; they seemed to ignore them): a bone archer with a wall on its road and nothing
    /// better in range shoots the wall from its range. Under 20 it never hit the wall in a minute.
    /// </summary>
    public class ArcherWallTests
    {
        [Theory]
        [InlineData(World.RulesFloorWalls, false)]
        [InlineData(World.RulesNow, true)]
        public void A_bone_archer_shoots_the_wall_in_its_way_from_its_range(int rules, bool fromRange)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, FireCannotGoOut = true, Rules = rules }, map: G.Treeless());
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugGive("wood", 2000));
            sim.Apply(new DebugBuildRadius(0));
            var corners = new[] { new Vec2(-10, -10), new Vec2(10, -10), new Vec2(10, 10), new Vec2(-10, 10) };
            for (int i = 0; i < 4; i++)
            {
                var r = sim.Apply(new PlaceWall(corners[i], corners[(i + 1) % 4], "palisade"));
                Assert.True(r.Ok, r.ToString());
            }
            G.Run(sim, 20 * 30);   // the walls stand up
            var w = sim.World;
            int kind = sim.Content.Tables.FindEnemy("bone_archer");
            var k = sim.Content.Tables.Enemies[kind];
            k.WallDamageScale = 0.25f;                                                          // content's "wallDamageScale" (17 Nov)
            int id = w.SpawnEnemy(kind, new Vec2(0, 40), 1);
            float firstHitAt = -1, hit = 0;
            for (int t = 0; t < 20 * 60 && firstHitAt < 0; t++)
            {
                var ev = sim.Tick();
                foreach (var e in ev)
                    if (e.Type == CoreEvents.Hit && e.Other == id && Ids.Kind(e.Id) == Ids.KindWall && w.Enemies.TryResolve(id, out int s))
                    { firstHitAt = 10f - w.Enemies.y[s] < 0 ? w.Enemies.y[s] - 10f : 10f - w.Enemies.y[s]; hit = e.Amount; }
            }
            if (fromRange)
            {
                Assert.True(firstHitAt > 4f, $"shot from range: {firstHitAt} m off the wall");
                float full = (k.DamageToBuildings >= 0 ? k.DamageToBuildings : k.Damage) * w.SpawnStrength;
                Assert.True(hit > 0 && hit <= full * 0.25f * 1.5f, $"a wall takes a quarter: {hit} of {full}");
            }
            else Assert.True(firstHitAt < 0, $"20: it never hit the wall in a minute (his 'they ignore walls'): first hit {firstHitAt} m off");
        }
    }
}
