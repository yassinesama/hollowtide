using Hollowtide.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Core
{
    public class MountainTests
    {
        /// <summary>A ridge from top to bottom at x 16 to 20 with one gap at y 40 to 46.</summary>
        static World Ridge()
        {
            var w = TinyGame.MakeWorld();
            w.Grid.MarkMountain(new[] { new Vec2(16, 0), new Vec2(20, 0), new Vec2(20, 40), new Vec2(16, 40) });
            w.Grid.MarkMountain(new[] { new Vec2(16, 46), new Vec2(20, 46), new Vec2(20, 64), new Vec2(16, 64) });
            w.MarkFlowDirty();
            return w;
        }

        [Fact]
        public void Walkers_go_through_the_gap_and_fliers_straight_over()
        {
            var w = Ridge();
            int walker = w.SpawnEnemy(TinyGame.Walker, new Vec2(5, 32));
            int flier = w.SpawnEnemy(TinyGame.Flier, new Vec2(5, 30));
            var ev = new EventBuffer(4096);
            float walkerMinY = float.MaxValue, flierMaxY = float.MinValue;
            bool walkerArrived = false;
            for (int t = 0; t < 20 * 40; t++)
            {
                ev.Clear(); w.Step(ev);
                if (w.Enemies.TryResolve(walker, out int ws))
                {
                    float x = w.Enemies.X[ws], y = w.Enemies.Y[ws];
                    if (x > 16.2f && x < 19.8f) walkerMinY = System.Math.Min(walkerMinY, y);
                    if (Vec2.Dist(new Vec2(x, y), new Vec2(32, 32)) < 4f) walkerArrived = true;
                }
                if (w.Enemies.TryResolve(flier, out int fs) && w.Enemies.X[fs] > 16.2f && w.Enemies.X[fs] < 19.8f) flierMaxY = System.Math.Max(flierMaxY, w.Enemies.Y[fs]);
            }
            Assert.True(walkerMinY >= 39.5f, $"the walker crossed the ridge at y {walkerMinY}, not in the gap");
            Assert.True(walkerArrived, "the walker reached the goal through the gap");
            Assert.True(flierMaxY < 36f, $"the flier flew straight over at y {flierMaxY}");
            int c = w.Grid.CellOf(new Vec2(18, 20));
            Assert.Equal(FlowField.Unreachable, w.Flow.Distance[c]);           // no road over the rock, however long the way round
            w.LakesFrozen = true;
            Assert.Equal(Grid.Mountain, w.Grid.TerrainAt(new Vec2(18, 20)));  // winter changes nothing
        }

        [Fact]
        public void A_ghost_passes_a_fence_but_not_the_rock()
        {
            var t = TinyGame.MakeTables();
            t.Enemies.Add(new EnemyKind { Name = "ghost", Hp = 30, Speed = 4, Damage = 5, AttacksPerSecond = 1, Ethereal = true });
            int ghostKind = t.Enemies.Count - 1;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            w.Grid.MarkMountain(new[] { new Vec2(16, 0), new Vec2(20, 0), new Vec2(20, 40), new Vec2(16, 40) });
            w.Grid.MarkMountain(new[] { new Vec2(16, 46), new Vec2(20, 46), new Vec2(20, 64), new Vec2(16, 64) });
            int fence = w.AddWall(TinyGame.Fence, new Vec2(18, 40), new Vec2(18, 46));   // the gap fenced off
            w.MarkFlowDirty();
            int ghost = w.SpawnEnemy(ghostKind, new Vec2(5, 32));
            var ev = new EventBuffer(4096);
            float minY = float.MaxValue;
            bool arrived = false;
            for (int i = 0; i < 20 * 40; i++)
            {
                ev.Clear(); w.Step(ev);
                if (!w.Enemies.TryResolve(ghost, out int gs)) break;
                float x = w.Enemies.X[gs], y = w.Enemies.Y[gs];
                if (x > 16.2f && x < 19.8f) minY = System.Math.Min(minY, y);
                if (Vec2.Dist(new Vec2(x, y), new Vec2(32, 32)) < 4f) arrived = true;
            }
            Assert.True(minY >= 39.5f, $"the ghost crossed the rock at y {minY}");
            Assert.True(arrived, "the ghost reached the goal through the fenced gap");
            w.Walls.TryResolve(fence, out int fs);
            Assert.Equal(w.Walls.Items[fs].MaxHp, w.Walls.Items[fs].Hp);       // passed through it, did not break it
        }

        [Fact]
        public void Nothing_is_built_on_a_mountain_and_no_belt_or_wall_crosses_one()
        {
            var w = Ridge();
            Assert.Equal("rock", w.CheckBuilding(TinyGame.Tower, new Vec2(18, 20), out _));
            Assert.Equal("rock", w.CheckBelt(new System.Collections.Generic.List<Vec2> { new Vec2(10, 20), new Vec2(26, 20) }, out _));
            Assert.Null(w.CheckBelt(new System.Collections.Generic.List<Vec2> { new Vec2(10, 43), new Vec2(26, 43) }, out _)); // through the gap
            Assert.Equal("rock", w.CheckWall(TinyGame.Fence, new Vec2(10, 20), new Vec2(26, 20)));
        }
    
        [Fact]
        public void Forest_is_solid_and_says_forest()
        {
            var w = TinyGame.MakeWorld();
            w.Grid.MarkForest(new[] { new Vec2(16, 0), new Vec2(20, 0), new Vec2(20, 64), new Vec2(16, 64) });
            w.MarkFlowDirty();
            Assert.Equal("forest", w.CheckBuilding(TinyGame.Tower, new Vec2(18, 20), out _));
            Assert.Equal("forest", w.CheckBelt(new System.Collections.Generic.List<Vec2> { new Vec2(10, 20), new Vec2(26, 20) }, out _));
            TinyGame.Run(w, 1);
            Assert.Equal(FlowField.Unreachable, w.Flow.Distance[w.Grid.CellOf(new Vec2(5, 32))]); // the woods cut the west off
            Assert.Equal(0, w.CountGroundRoutes(new Vec2(5, 32), false));
        }

        /// <summary>The goal on a plateau from x 24 to 40, y 24 to 40, with one ramp on its west edge at y 30 to 34.</summary>
        static World Plateau(Tables t = null)
        {
            var w = t == null ? TinyGame.MakeWorld() : new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            if (t != null) { w.Fog.RevealAll(); w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1)); }
            w.Grid.MarkPlateau(new[] { new Vec2(24, 24), new Vec2(40, 24), new Vec2(40, 40), new Vec2(24, 40) }, 1);
            w.Grid.MarkRamp(new Vec2(24, 30), new Vec2(24, 34));
            w.MarkFlowDirty();
            return w;
        }

        [Fact]
        public void Walkers_climb_a_plateau_only_by_its_ramp_and_climbers_anywhere()
        {
            var t = TinyGame.MakeTables();
            t.Enemies.Add(new EnemyKind { Name = "golem", Hp = 300, Speed = 4, Damage = 5, AttacksPerSecond = 1, Climbs = true });
            var w = Plateau(t);
            int walker = w.SpawnEnemy(TinyGame.Walker, new Vec2(32, 56));
            int climber = w.SpawnEnemy(t.Enemies.Count - 1, new Vec2(30, 56));
            var ev = new EventBuffer(4096);
            Vec2 walkerIn = default, climberIn = default;
            bool wIn = false, cIn = false;
            for (int i = 0; i < 20 * 60 && !(wIn && cIn); i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var (id, isWalker) in new[] { (walker, true), (climber, false) })
                {
                    if (!w.Enemies.TryResolve(id, out int es)) continue;
                    var p = new Vec2(w.Enemies.X[es], w.Enemies.Y[es]);
                    bool on = w.Grid.level[w.Grid.CellOf(p)] == 1;
                    if (on && isWalker && !wIn) { wIn = true; walkerIn = p; }
                    if (on && !isWalker && !cIn) { cIn = true; climberIn = p; }
                }
            }
            Assert.True(wIn && cIn, "both got up");
            Assert.True(walkerIn.x < 27f && walkerIn.y > 27f && walkerIn.y < 37f, $"the walker came up at {walkerIn}, not by the west ramp");
            Assert.True(climberIn.y > 37f, $"the climber went straight up the north cliff, came up at {climberIn}");
            Assert.Equal(1, w.CountGroundRoutes(new Vec2(32, 56), false, plugMetres: 10)); // a small test map: a 10 m plug
            Assert.Equal(8, w.CountGroundRoutes(new Vec2(32, 56), true, plugMetres: 10));     // open for a climber
        }

        [Fact]
        public void A_belt_or_a_building_crosses_a_cliff_only_at_the_ramp()
        {
            var w = Plateau();
            Assert.Equal("cliff", w.CheckBelt(new System.Collections.Generic.List<Vec2> { new Vec2(32, 50), new Vec2(32, 38) }, out _));
            Assert.Null(w.CheckBelt(new System.Collections.Generic.List<Vec2> { new Vec2(14, 32), new Vec2(29, 32) }, out _)); // up the ramp
            Assert.Equal("cliff", w.CheckBuilding(TinyGame.Tower, new Vec2(40, 36), out _));   // astride the east edge
            Assert.Null(w.CheckBuilding(TinyGame.Tower, new Vec2(36, 36), out _));            // on top
        }
    
    }

    public class MergeTests
    {
        [Fact]
        public void A_walker_gives_up_on_an_unhurtable_unit_blocking_a_narrow_gap_and_goes_through()
        {
            var t = TinyGame.MakeTables();
            t.Units[TinyGame.Guard].Blocks = true;                                    // it fills its cell, like a knight in a gap
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            w.Grid.MarkMountain(new[] { new Vec2(16, 0), new Vec2(20, 0), new Vec2(20, 40), new Vec2(16, 40) });
            w.Grid.MarkMountain(new[] { new Vec2(16, 42), new Vec2(20, 42), new Vec2(20, 64), new Vec2(16, 64) }); // a 2 m gap at y 40 to 42
            w.MarkFlowDirty();
            int guard = w.SpawnUnit(TinyGame.Guard, new Vec2(18, 41), new Vec2(18, 41));
            w.Units.TryResolve(guard, out int gs);
            w.Units.invulnerable[gs] = true;
            w.Units.range[gs] = 0;                                                   // it does not fight back either
            int walker = w.SpawnEnemy(TinyGame.Walker, new Vec2(5, 41));
            var ev = new EventBuffer(4096);
            bool arrived = false;
            for (int i = 0; i < 20 * 60 && !arrived; i++)
            {
                ev.Clear(); w.Step(ev);
                if (w.Enemies.TryResolve(walker, out int es) && Vec2.Dist(new Vec2(w.Enemies.X[es], w.Enemies.Y[es]), new Vec2(32, 32)) < 4f) arrived = true;
            }
            Assert.True(arrived, "it gave up on the guard and went on through the gap");
        }

        [Fact]
        public void A_side_belt_joins_a_running_trunk_taking_turns()
        {
            // The game's own belt: 1.5 m a second, 0.75 m between items, a mine making one a second on each belt.
            var t = TinyGame.MakeTables();
            t.Belt = new BeltSpec { Speed = 1.5f, Spacing = 0.75f, CostPerMetre = Cost.Free };
            t.Buildings[TinyGame.Mine].SecondsPerItem = 1f;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(50, 50), 0, -1));
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 20), 2f, 5000, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 20), out int n1);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 20), 0, n1);
            w.AddBuilding(TinyGame.Store, new Vec2(40, 20), 0, -1);
            w.AddBelt(new System.Collections.Generic.List<Vec2> { new Vec2(11, 20), new Vec2(39, 20) });           // the trunk
            w.AddNode(0, TinyGame.Ore, new Vec2(20, 30), 2f, 5000, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(20, 30), out int n2);
            w.AddBuilding(TinyGame.Mine, new Vec2(20, 30), 0, n2);
            w.AddBelt(new System.Collections.Generic.List<Vec2> { new Vec2(21, 30), new Vec2(25, 30), new Vec2(25, 20) }); // ends into its side
            TinyGame.Run(w, 20 * 30);                                    // both belts full and running
            int before = w.Pile[TinyGame.Ore];
            TinyGame.Run(w, 20 * 60);
            int perMinute = w.Pile[TinyGame.Ore] - before;
            Assert.True(perMinute >= 110, $"both mines get through: {perMinute} a minute, one mine alone is 60");
        }
    }
}
