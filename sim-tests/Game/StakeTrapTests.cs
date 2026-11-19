using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (design: "where is the trap"), the stake trap: a strip of 1 to 4 tiles paid in planks; each enemy on foot crossing it is impaled once
    /// and uses a charge (a big one 3), 8 then it is gone; a fire arrow burns it; a shield pushes it until it breaks on something of ours; flyers
    /// pass over; it is not laid under an enemy.
    /// </summary>
    public class StakeTrapTests
    {
        const string Row = @"{""group"": ""traps"", ""kind"": ""trap"", ""level"": 1, ""ring"": 1, ""cost"": {""plank"": 2}, ""maxTiles"": 4, ""charges"": 8, ""bigCharges"": 3,
            ""damage"": 15, ""stopSeconds"": 0.8, ""burnSeconds"": 3, ""pushDamage"": 25, ""bigRadius"": 0.8}";

        static Hollowtide.Game.Sim New()
        {
            var c = G.Content();
            c.Buildings["stake_trap"] = JObject.Parse(Row);
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, Rules = World.RulesTrapPerTile - 1 };   // a strip's charges counted as one (per tile from rules 42: TrapRowTests)
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("plank", 200)).Ok);
            return sim;
        }

        static Vec2 Tile(Hollowtide.Game.Sim sim, int dx, int dy) => sim.World.Grid.CellCentre(sim.World.Grid.CellOf(new Vec2(10, -10))) + new Vec2(dx, dy) * sim.World.Grid.CellSize;

        static int Lay(Hollowtide.Game.Sim sim, int tiles)
        {
            int planks = sim.State.Pile["plank"];
            var r = sim.Apply(new PlaceTrap("stake_trap", Tile(sim, 0, 0), Tile(sim, tiles - 1, 0)));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(planks - 2 * tiles, sim.State.Pile["plank"]);     // paid per tile
            return r.Id;
        }

        static ref Trap Of(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Traps.TryResolve(id, out int s)); return ref sim.World.Traps.items[s]; }

        [Fact]
        public void A_strip_is_one_row_of_up_to_four_tiles_and_never_under_an_enemy()
        {
            var sim = New();
            Assert.Equal("bad_shape", sim.Apply(new PlaceTrap("stake_trap", Tile(sim, 0, 0), Tile(sim, 2, 2))).Reason);
            Assert.Equal("too_long", sim.Apply(new PlaceTrap("stake_trap", Tile(sim, 0, 0), Tile(sim, 4, 0))).Reason);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", Tile(sim, 1, 3), 1, 1f)).Ok);
            Assert.Equal("enemy_in_the_way", sim.Apply(new PlaceTrap("stake_trap", Tile(sim, 1, 3), Tile(sim, 1, 3))).Reason);   // rules 37: a longer row skips that tile (TrapRowTests)
            int id = Lay(sim, 4);
            Assert.Equal(4, Of(sim, id).Tiles);
            Assert.Equal(8, Of(sim, id).Charges);
            Assert.Equal(Reasons.TrapHere, sim.Apply(new PlaceTrap("stake_trap", Tile(sim, 2, 0), Tile(sim, 2, 0))).Reason);   // a trap there already (rules 37: named)
        }

        [Fact]
        public void With_max_tiles_0_a_line_has_any_length()
        {
            var c = G.Content();
            c.Buildings["stake_trap"] = JObject.Parse(Row.Replace(@"""maxTiles"": 4", @"""maxTiles"": 0"));
            var o = new SimOptions { IgnoreFog = true };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("plank", 200)).Ok);
            var r = sim.Apply(new PlaceTrap("stake_trap", Tile(sim, 0, 0), Tile(sim, 8, 0)));   // before: too_long
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(9, Of(sim, r.Id).Tiles);
        }

        [Fact]
        public void Each_walker_is_impaled_once_a_big_one_uses_three_flyers_pass_and_spent_it_is_gone()
        {
            var sim = New();
            int id = Lay(sim, 2);
            var mid = Of(sim, id).Mid;
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("bat", mid, 1, 1f)).Ok);
            Assert.DoesNotContain(G.Run(sim, 5), e => e.Type == CoreEvents.TrapSprung);                // the flyer passes over
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", mid, 1, 1f)).Ok);
            var ev = G.Run(sim, 10);
            var sprung = ev.Where(e => e.Type == CoreEvents.TrapSprung && e.Id == id).ToList();
            Assert.Single(sprung);                                                                       // once, though it stands on it 10 ticks
            Assert.Equal(7, Of(sim, id).Charges);
            Assert.DoesNotContain(ev, e => e.Type == CoreEvents.TrapSprungBig);                          // a runner is not big
            Assert.True(sim.World.Enemies.TryResolve(sprung[0].Other, out int rs) && sim.World.Enemies.stunLeft[rs] > 0 || sprung[0].Amount > 0);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("rift_ox", mid, 1, 1f)).Ok);
            Assert.Contains(G.Run(sim, 3), e => e.Type == CoreEvents.TrapSprungBig && e.Id == id);         // 18 Nov (sound): the big flag
            Assert.Equal(4, Of(sim, id).Charges);                                                       // a big one: 3
            bool gone = false;
            for (int i = 0; i < 4 && !gone; i++)
            {
                Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", mid, 1, 1f)).Ok);
                foreach (var e in G.Run(sim, 3)) gone |= e.Type == CoreEvents.TrapGone && e.Id == id && e.Kind == 0;
            }
            Assert.True(gone, "spent, it is gone");
            Assert.False(sim.World.Traps.TryResolve(id, out _));
        }

        [Fact]
        public void A_fire_arrow_burns_it_away()
        {
            var sim = New();
            int id = Lay(sim, 3);
            var mid = Of(sim, id).Mid;
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("bone_archer", mid + new Vec2(0, 6), 1, 1f)).Ok);
            bool burning = false, burnt = false;
            for (int t = 0; t < 20 * 20 && !burnt; t++)
                foreach (var e in sim.Tick())
                {
                    burning |= e.Type == CoreEvents.TrapBurning && e.Id == id;
                    burnt |= e.Type == CoreEvents.TrapGone && e.Id == id && e.Kind == 1;
                }
            Assert.True(burning, "a fire arrow set it alight");
            Assert.True(burnt, "it burnt away");
        }

        [Fact]
        public void A_shield_pushes_it_ahead_until_it_breaks_on_something_of_ours()
        {
            var sim = New();
            int id = Lay(sim, 1);
            var mid = Of(sim, id).Mid;
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("shield_husk", mid, 1, 1f)).Ok);
            bool pushed = false, hit = false, broke = false;
            for (int t = 0; t < 20 * 120 && !broke; t++)
                foreach (var e in sim.Tick())
                {
                    pushed |= e.Type == CoreEvents.TrapPushed && e.Id == id;
                    hit |= e.Type == CoreEvents.TrapHit && e.Id == id;
                    broke |= e.Type == CoreEvents.TrapGone && e.Id == id && e.Kind == 2;
                }
            Assert.True(pushed, "the shield took it up");
            Assert.True(hit && broke, "it broke on what it was pushed into");
        }
    }
}
