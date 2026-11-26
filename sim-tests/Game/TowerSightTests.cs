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
    /// 20 Nov, rules 95 (board hollowtide/tower-sight); 21 Nov, his final word: "towers shoot always, except when a cliff in front of them
    /// prevents them; they shoot through trees, players' walls and other turrets. Don't make it too realistic". A tower behind its own wall
    /// hits the monster beyond; a tower below a plateau does not see what stands on it or beyond it; a tower on a plateau sees down and reaches
    /// HighGroundReachPct (10) percent further; flyers are always seen. Below rules 95, everything is seen at the plain reach.
    /// </summary>
    public class TowerSightTests
    {
        readonly ITestOutputHelper output;
        public TowerSightTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Make(string mapName, int rules = 0)
        {
            var c = G.Content();
            ((JObject)c.Limits).Remove("shotFlights");   // 25 Nov, rules 122: this file is the sight of towers whose shots do not fly (ArrowFlightTests and RockFlightTests have those)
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

        static int ShotsIn3s(Hollowtide.Game.Sim sim, int tower)
        {
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            int shots = 0;
            for (int t = 0; t < 20 * 3; t++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.ShotFired && e.Id == tower) shots++;
            return shots;
        }

        [Fact]
        public void A_tower_behind_its_own_wall_hits_the_monster_beyond()
        {
            var sim = Make("test-flat-arena");
            int tower = Tower(sim, new Vec2(8, 0));
            Wall(sim, new Vec2(12, -4), new Vec2(12, 5));
            var beyond = new Vec2(16.5f, 0.5f);
            Assert.True(sim.World.InSight(B(sim, tower), Post(sim, "test_post", beyond)), "a wall never hides");
            Assert.True(sim.World.InSightAt(B(sim, tower), beyond));
            int shots = ShotsIn3s(sim, tower);
            output.WriteLine($"shots over its own wall: {shots}");
            Assert.True(shots > 0, "the tower should shoot the monster beyond its wall");
        }

        [Fact]
        public void A_tower_below_a_plateau_does_not_see_what_stands_on_it_and_holds_its_ammo()
        {
            // test-cliff-ramp: the plateau is y 0 to 30 (its ramp at x -3 to 3), the fire at (0, -20) below it.
            var sim = Make("test-cliff-ramp");
            var w = sim.World;
            int tower = Tower(sim, new Vec2(12, -6));
            Assert.Equal(0, w.Grid.level[w.Grid.CellOf(B(sim, tower).Pos)]);
            int onTop = Post(sim, "test_post", new Vec2(12.5f, 6.5f));
            Assert.False(w.InSight(B(sim, tower), onTop), "the cliff in front hides what stands on the plateau");
            Assert.Equal(0, ShotsIn3s(sim, tower));   // its only enemy is hidden: it holds its ammo
            Assert.True(w.InSightAt(B(sim, tower), new Vec2(22.5f, -6.5f)), "what stands on the low ground beside it is seen");
            Assert.True(w.InSight(B(sim, tower), Post(sim, "bat", new Vec2(12.5f, 6.5f))), "a flyer over the plateau is seen");
        }

        [Fact]
        public void A_tower_on_a_plateau_sees_down_and_reaches_ten_percent_further()
        {
            var sim = Make("test-cliff-ramp");
            var w = sim.World;
            int tower = Tower(sim, new Vec2(12, 8));
            Assert.True(w.Grid.level[w.Grid.CellOf(B(sim, tower).Pos)] > 0, "the tower stands on the plateau");
            int below = Post(sim, "test_post", new Vec2(12.5f, -8.5f));
            Assert.True(w.InSight(B(sim, tower), below), "from the plateau it sees down");
            Assert.Equal(11f, w.ReachTo(B(sim, tower), 10f, below), 3);
            Assert.Equal(10f, w.ReachTo(B(sim, tower), 10f, Post(sim, "test_post", new Vec2(22.5f, 8.5f))), 3);
        }

        [Fact]
        public void Before_rules_95_the_cliff_hides_nothing_and_reach_is_plain()
        {
            var sim = Make("test-cliff-ramp", World.RulesTowerSight - 1);
            var w = sim.World;
            int tower = Tower(sim, new Vec2(12, -6));
            int onTop = Post(sim, "test_post", new Vec2(12.5f, 6.5f));
            Assert.True(w.InSight(B(sim, tower), onTop));
            Assert.Equal(10f, w.ReachTo(B(sim, tower), 10f, onTop), 3);
        }
    }
}
