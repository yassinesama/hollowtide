using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov night, DESIGN.md "audit, build the general thing once": every idle thing names its reason (Building.Idle), and a tower holding shots is never red.
    public class IdleReasonTests
    {
        static void RockProof(Hollowtide.Game.Sim sim, string enemy) => sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy(enemy)].DamageMultiplier[(int)DamageKind.Rock] = 0f;

        static Hollowtide.Game.Sim Real()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        [Fact]
        public void A_catapult_says_no_ammo_then_no_target_wrong_ammo_too_close_and_nothing_while_it_throws()
        {
            var sim = Real();
            sim.World.Rules = World.RulesVsAll - 1;   // 19 Nov: immunity and weakness readings are rules 59 and before; from rules 60 content's class numbers decide (DamageByClassTests)
            var cat = sim.Apply(new PlaceBuilding("catapult", sim.SnapBuilding(new Vec2(10, -4), 3), 0));
            Assert.True(cat.Ok, cat.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(cat.Id, out int cs);
            Building B() => sim.State.Buildings.Items[cs];
            Assert.Equal(IdleReason.NoAmmo, B().Idle);

            int stone = sim.State.ItemIndex("stone");
            var ev0 = new EventBuffer(64);
            for (int i = 0; i < 3; i++) sim.World.Insert(ref sim.World.Buildings.items[cs], stone, ev0);
            G.Run(sim, 20);
            Assert.Equal(IdleReason.NoTarget, B().Idle);

            var pos = B().Pos;
            RockProof(sim, "husk");                                                                // 17 Nov: the ghost is gone and the bat flies past a catapult; a husk made rock immune
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("husk", pos + new Vec2(15, 0), 1, 1f)).Ok);
            G.Run(sim, 20);
            Assert.Equal(IdleReason.WrongAmmo, B().Idle);

            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", pos + new Vec2(0, 3), 1, 1f)).Ok);
            G.Run(sim, 4);
            Assert.Equal(IdleReason.HoldingFire, B().Idle);
        }

        [Fact]
        public void A_unit_says_no_target_standing_and_no_path_when_a_wall_stops_it_short()
        {
            var sim = Real();
            var core = sim.Map.Hearthfire;
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", core + new Vec2(4, -4), 1)).Ok);
            G.Run(sim, 20);
            var u = sim.World.Units;
            int ks = -1;
            for (int s = 0; s < u.High; s++) if (u.IsAlive(s) && !u.Special[s]) ks = s;
            Assert.Equal(IdleReason.NoTarget, u.Idle[ks]);
            // A closed wall square round it, then sent out: it stops at the wall.
            var c = new Vec2(u.X[ks], u.Y[ks]);
            var corners = new[] { new Vec2(-3, -3), new Vec2(3, -3), new Vec2(3, 3), new Vec2(-3, 3) };
            for (int i = 0; i < 4; i++) Assert.True(sim.Apply(new PlaceWall(c + corners[i], c + corners[(i + 1) % 4], "palisade")).Ok);
            G.Run(sim, 20 * 3);
            Assert.True(sim.Apply(new MoveUnits(new System.Collections.Generic.List<int> { u.IdOf(ks) }, c + new Vec2(10, 0))).Ok);
            G.Run(sim, 20 * 4);
            Assert.Equal(IdleReason.NoPath, u.Idle[ks]);
        }

        [Fact]
        public void A_tower_red_for_no_shots_leaves_red_the_tick_it_holds_one()
        {
            var sim = Real();
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 12);                                                                 // stood, past the grace, empty long enough
            sim.World.Buildings.TryResolve(t.Id, out int ts);
            Assert.Equal(BuildingLight.Red, sim.State.Buildings.Items[ts].Light);
            Assert.Equal(IdleReason.NoAmmo, sim.State.Buildings.Items[ts].Idle);
            var ev0 = new EventBuffer(64);
            sim.World.Insert(ref sim.World.Buildings.items[ts], sim.State.ItemIndex("wood"), ev0);
            G.Run(sim, 1);
            Assert.NotEqual(BuildingLight.Red, sim.State.Buildings.Items[ts].Light);            // not 5 s later: now
            Assert.Equal(IdleReason.NoTarget, sim.State.Buildings.Items[ts].Idle);

            // Dry again within the minute, then fed: amber, "feed too slow".
            int wood = sim.State.ItemIndex("wood");
            sim.World.Buildings.items[ts].Shots[wood] = 0; sim.World.Buildings.items[ts].Stock[wood] = 0;
            G.Run(sim, 20 * 9);                                                                  // 3 s empty, then the 5 s hold
            Assert.Equal(BuildingLight.Red, sim.State.Buildings.Items[ts].Light);
            sim.World.Insert(ref sim.World.Buildings.items[ts], wood, ev0);
            G.Run(sim, 1);
            Assert.Equal(BuildingLight.Amber, sim.State.Buildings.Items[ts].Light);
            Assert.Equal(LightReason.FeedSlow, sim.State.Buildings.Items[ts].LightReason);
        }
    }
}
