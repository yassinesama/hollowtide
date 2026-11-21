using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov, rules 95 (his pick A, board hollowtide/tower-sight): a wall standing between a ground tower and a ground enemy hides it; a tower on a
    /// plateau sees over the walls below it (not one standing on the plateau too) and reaches HighGroundReachPct (10) percent further down;
    /// flyers are always seen; a tower with nothing in sight holds its ammo. Below rules 95, the walls hide nothing.
    /// </summary>
    public class TowerSightTests
    {
        readonly ITestOutputHelper output;
        public TowerSightTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Make(string mapName, int rules = 0)
        {
            var c = G.Content();
            c.Enemies["test_post"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 500, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            var o = new SimOptions { IgnoreFog = true, StartLevel = 9, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", mapName + ".json")), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            return sim;
        }

        static int Tower(Hollowtide.Game.Sim sim, Vec2 near)
        {
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(near, 2), 0) { ByPlayer = true });
            Assert.True(r.Ok, $"tower: {r.Reason}");
            for (int t = 0; t < 20 * 30 && sim.World.OnSite(r.Id); t++) sim.Tick();
            return r.Id;
        }

        static void Wall(Hollowtide.Game.Sim sim, Vec2 from, Vec2 to)
        {
            var r = sim.Apply(new PlaceWall(from, to, "stone"));
            Assert.True(r.Ok, $"wall: {r.Reason}");
            for (int t = 0; t < 20 * 30 && sim.World.Sites.Length > 0; t++) sim.Tick();
        }

        static int Post(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            int id = sim.World.SpawnEnemy(sim.World.Tables.FindEnemy(kind), at);
            Assert.True(sim.World.Enemies.TryResolve(id, out int s));
            return s;
        }

        static ref Building B(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return ref sim.World.Buildings.items[s]; }

        [Fact]
        public void A_wall_between_a_ground_tower_and_a_ground_enemy_hides_it_and_a_flyer_stays_seen()
        {
            var sim = Make("test-flat-arena");
            int tower = Tower(sim, new Vec2(8, 0));
            var behind = new Vec2(16.5f, 0.5f);
            int before = Post(sim, "test_post", behind);
            Assert.True(sim.World.InSight(B(sim, tower), before), "with no wall the enemy is seen");
            Wall(sim, new Vec2(12, -4), new Vec2(12, 5));
            int hidden = Post(sim, "test_post", behind), beside = Post(sim, "test_post", new Vec2(8.5f, 7.5f)), bat = Post(sim, "bat", behind);
            Assert.False(sim.World.InSight(B(sim, tower), hidden), "behind the wall the enemy is hidden");
            Assert.True(sim.World.InSight(B(sim, tower), beside), "one not behind the wall is seen");
            Assert.True(sim.World.InSight(B(sim, tower), bat), "a flyer is always seen");
            // the point form (tools and drawings) gives the same answers on the ground
            Assert.False(sim.World.InSightAt(B(sim, tower), behind));
            Assert.True(sim.World.InSightAt(B(sim, tower), new Vec2(8.5f, 7.5f)));
            Assert.Equal(sim.World.ReachTo(B(sim, tower), 10f, hidden), sim.World.ReachAt(B(sim, tower), 10f, behind));
        }

        [Fact]
        public void A_tower_with_its_only_enemy_behind_a_wall_holds_its_ammo()
        {
            var sim = Make("test-flat-arena");
            int tower = Tower(sim, new Vec2(8, 0));
            Wall(sim, new Vec2(12, -4), new Vec2(12, 5));
            Post(sim, "test_post", new Vec2(16.5f, 0.5f));
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            int shots = 0;
            for (int t = 0; t < 20 * 3; t++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.ShotFired && e.Id == tower) shots++;
            output.WriteLine($"shots at the hidden enemy: {shots}");
            Assert.Equal(0, shots);
        }

        [Fact]
        public void Before_rules_95_walls_hide_nothing()
        {
            var sim = Make("test-flat-arena", World.RulesTowerSight - 1);
            int tower = Tower(sim, new Vec2(8, 0));
            Wall(sim, new Vec2(12, -4), new Vec2(12, 5));
            Assert.True(sim.World.InSight(B(sim, tower), Post(sim, "test_post", new Vec2(16.5f, 0.5f))));
            // the same scene as A_tower_with_its_only_enemy_behind_a_wall_holds_its_ammo: here it shoots, so the 0 there is the wall's doing
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            int shots = 0;
            for (int t = 0; t < 20 * 3; t++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.ShotFired && e.Id == tower) shots++;
            Assert.True(shots > 0, "before rules 95 the tower shoots through the wall");
        }

        [Fact]
        public void A_tower_on_a_plateau_sees_over_walls_below_it_not_on_it_and_reaches_ten_percent_further_down()
        {
            // test-cliff-ramp: the plateau is y 0 to 30, the fire at (0, -20) below it.
            var sim = Make("test-cliff-ramp");
            var w = sim.World;
            int tower = Tower(sim, new Vec2(10, 8));
            Assert.True(w.Grid.level[w.Grid.CellOf(B(sim, tower).Pos)] > 0, "the tower stands on the plateau");
            Wall(sim, new Vec2(6, -4), new Vec2(15, -4));   // on the low ground below the cliff
            int below = Post(sim, "test_post", new Vec2(10.5f, -8.5f));
            Assert.True(w.InSight(B(sim, tower), below), "from the plateau the tower sees over a wall below it");
            Assert.Equal(11f, w.ReachTo(B(sim, tower), 10f, below), 3);
            int onTop = Post(sim, "test_post", new Vec2(20.5f, 8.5f));
            Assert.Equal(10f, w.ReachTo(B(sim, tower), 10f, onTop), 3);
            Wall(sim, new Vec2(6, 4), new Vec2(15, 4));     // on the plateau, between the tower and the cliff edge
            Assert.False(w.InSight(B(sim, tower), below), "a wall on the plateau itself hides what is below");
        }
    }
}
