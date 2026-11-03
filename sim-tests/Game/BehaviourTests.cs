using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class BehaviourTests
    {
        static World Make(bool breaker, bool cheapWalls = true)
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Breaker = breaker;
            if (cheapWalls) t.BlockerCostPerHp = 0.05f; // breaking would be much cheaper than walking round
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            return w;
        }

        [Fact]
        public void A_walker_goes_round_a_wall_even_when_breaking_it_would_be_cheaper()
        {
            var w = Make(breaker: false);
            w.AddWall(TinyGame.Fence, new Vec2(20, 6), new Vec2(20, 58));
            int walls = w.Walls.Count;
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8, 32));
            TinyGame.Run(w, 20 * 40);
            Assert.Equal(walls, w.Walls.Count);
            Assert.True(w.Walls.Items.ToArray().Where(x => x.Id != 0).All(x => x.Hp == x.MaxHp), "a walker never hits a wall it can walk round");
            Assert.True(w.Goal.Hp < 300, "it still reaches the goal");
        }

        [Fact]
        public void A_walker_passes_a_tower_beside_its_road_without_touching_it()
        {
            var w = Make(breaker: false);
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(20, 30), 0, -1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            TinyGame.Run(w, 20 * 15);
            w.Buildings.TryResolve(tower, out int ts);
            Assert.Equal(200f, w.Buildings.Items[ts].Hp);
        }

        [Fact]
        public void A_breaker_smashes_the_tower_beside_its_road_then_goes_on()
        {
            var w = Make(breaker: true);
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(20, 30), 0, -1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            TinyGame.Run(w, 20 * 90);
            Assert.False(w.Buildings.TryResolve(tower, out _), "the breaker should smash the tower");
            Assert.True(w.Goal.Hp < 300, "and then go on to the goal");
        }

        [Fact]
        public void A_breaker_ignores_a_tower_far_off_its_road()
        {
            var w = Make(breaker: true);
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(20, 50), 0, -1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            TinyGame.Run(w, 20 * 15);
            w.Buildings.TryResolve(tower, out int ts);
            Assert.Equal(200f, w.Buildings.Items[ts].Hp);
        }

        [Fact]
        public void A_walled_in_goal_makes_a_walker_break_the_weakest_wall()
        {
            var t = TinyGame.MakeTables();
            t.Walls.Add(new WallKind { Name = "stone", Hp = 400 });
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            int weak = w.AddWall(TinyGame.Fence, new Vec2(26, 26), new Vec2(26, 38));   // the west side is a palisade
            w.AddWall(1, new Vec2(26, 38), new Vec2(38, 38));
            w.AddWall(1, new Vec2(38, 38), new Vec2(38, 26));
            w.AddWall(1, new Vec2(38, 26), new Vec2(26, 26));
            w.SpawnEnemy(TinyGame.Walker, new Vec2(32, 60));                              // arrives from the north
            TinyGame.Run(w, 20 * 120);
            Assert.False(w.Walls.TryResolve(weak, out _), "the cheapest wall to break is the palisade, even round the corner");
            Assert.Equal(3, w.Walls.Count);
        }

        [Fact]
        public void Flyers_and_ghosts_are_never_blocked()
        {
            var t = TinyGame.MakeTables();
            var ghost = new EnemyKind { Name = "ghost", Hp = 20, Speed = 4, Damage = 1, Ethereal = true };
            t.Enemies.Add(ghost);
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            foreach (var (a, b) in new[] { (new Vec2(26, 26), new Vec2(26, 38)), (new Vec2(26, 38), new Vec2(38, 38)), (new Vec2(38, 38), new Vec2(38, 26)), (new Vec2(38, 26), new Vec2(26, 26)) })
                w.AddWall(TinyGame.Fence, a, b);
            w.SpawnEnemy(TinyGame.Flier, new Vec2(4, 32));
            w.SpawnEnemy(2, new Vec2(60, 32));
            TinyGame.Run(w, 20 * 15);
            Assert.Equal(4, w.Walls.Count);
            Assert.True(w.Walls.Items.ToArray().Where(x => x.Id != 0).All(x => x.Hp == x.MaxHp));
            Assert.True(w.Goal.Hp < 300);
        }

        [Fact]
        public void Content_behaviour_reads_walker_and_breaker()
        {
            var t = GameContent.Build(G.Content()).Tables;
            Assert.False(t.Enemies[t.FindEnemy("runner")].Breaker);
            Assert.Contains(t.Enemies, e => e.Breaker); // husks and golems, set by content
        }
    }

    public class HearthfireTests
    {
        [Fact]
        public void The_fire_mends_by_day_only_and_never_above_its_maximum()
        {
            var gc = GameContent.Build(G.Content());
            gc.HearthfireHealPerSecondByDay = 5;
            var sim = Hollowtide.Game.Sim.Create(G.Map(), gc, 1);
            sim.World.GoalRef.Hp = 400;
            G.Run(sim, 20 * 4);
            Assert.InRange(sim.State.Hearthfire.Hp, 419f, 421f);
            sim.Apply(new DebugSetPhase("Night"));
            sim.World.GoalRef.Hp = 400;
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            sim.Apply(new DebugKillAllEnemies());
            G.Run(sim, 20 * 2);
            Assert.True(sim.State.Hearthfire.Hp <= 400f);
            sim.Apply(new DebugSkipNight());
            G.Run(sim, 20 * 60);
            Assert.Equal(sim.State.Hearthfire.MaxHp, sim.State.Hearthfire.Hp);
        }

        [Fact]
        public void Deliveries_never_level_the_fire_only_the_command_does()
        {
            var sim = G.New();
            sim.Apply(new DebugGive("wood", 500));
            G.Run(sim, 20 * 10);
            Assert.Equal(1, sim.State.Hearthfire.Level);
            Assert.True(sim.Apply(new GrowHearthfire()).Ok);
            Assert.Equal(2, sim.State.Hearthfire.Level);
        }
    }

    public class GameBotTests
    {
        [Fact]
        public void The_bot_class_in_the_game_assembly_plays_a_day_at_ring_zero()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { MaxRing = 0 });
            var bot = new Bot(sim, bossLane: true, feedByHand: true);
            for (int i = 0; i < 20 * 120; i++) { bot.Step(); sim.Tick(); }
            Assert.Contains(bot.Log, l => l.Contains("arrow_tower"));
            Assert.True(sim.State.Buildings.Count >= 6);
        }
    }
}
