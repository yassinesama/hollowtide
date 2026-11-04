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
        public void A_walker_breaks_a_long_wall_when_that_is_quicker_than_the_detour()
        {
            var w = Make(breaker: false, cheapWalls: false);           // time based: a 100 hp fence takes a walker 20 s to break
            w.AddWall(TinyGame.Fence, new Vec2(20, 0.5f), new Vec2(20, 63.5f)); // no way round at all
            w.AddWall(TinyGame.Fence, new Vec2(44, 0.5f), new Vec2(44, 63.5f));
            int walls = w.Walls.Count;
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8, 32));
            TinyGame.Run(w, 20 * 60);
            Assert.True(w.Walls.Count < walls, "with no way round, the walker breaks through");
            Assert.True(w.Goal.Hp < 300);
        }

        [Fact]
        public void A_walker_goes_round_a_short_wall_when_walking_round_is_quicker()
        {
            var w = Make(breaker: false, cheapWalls: false);
            w.AddWall(TinyGame.Fence, new Vec2(20, 26), new Vec2(20, 38)); // 12 m long: a few seconds round, 20 s to break
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8, 32));
            TinyGame.Run(w, 20 * 20);
            Assert.True(w.Walls.Items.ToArray().Where(x => x.Id != 0).All(x => x.Hp == x.MaxHp), "the walker should go round");
            Assert.True(w.Goal.Hp < 300);
        }

        [Fact]
        public void Each_kind_weighs_a_wall_by_its_own_damage_and_speed()
        {
            var t = GameContent.Build(G.Content()).Tables;
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            Assert.True(w.BreakClassCount >= 2, "runners and golems should not share a field");
            Assert.NotSame(w.FieldFor(t.FindEnemy("runner")), w.FieldFor(t.FindEnemy("golem")));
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
            Assert.True(w.Buildings.TryResolve(tower, out int ts) && w.Buildings.Items[ts].Wrecked, "the breaker should smash the tower into a ruin");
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
        public void Each_fire_level_heals_at_its_own_rate()
        {
            var sim = G.New();
            var levels = sim.Content.HearthfireLevels;
            Assert.Equal(levels[0].HealPerSecondByDay, sim.HealPerSecondByDay);
            sim.Apply(new DebugGive("wood", 1000));
            Assert.True(sim.Apply(new GrowHearthfire()).Ok);
            Assert.Equal(levels[1].HealPerSecondByDay, sim.HealPerSecondByDay);
            Assert.NotEqual(levels[0].HealPerSecondByDay, levels[1].HealPerSecondByDay); // content gives each level its own
        }

        [Fact]
        public void The_fire_mends_by_day_only_and_never_above_its_maximum()
        {
            var gc = GameContent.Build(G.Content());
            gc.HearthfireLevels[0].HealPerSecondByDay = 5;               // level 1's own heal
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
        public void The_bot_moves_a_drill_off_a_dry_node_and_lays_a_new_belt()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { MaxRing = 0 });
            var bot = new Bot(sim);
            for (int i = 0; i < 20 * 100; i++) { bot.Step(); sim.Tick(); }
            // Run the north woods dry.
            var nodes = sim.World.Nodes;
            int north = -1;
            for (int s = 0; s < nodes.High; s++) if (nodes.IsAlive(s) && nodes.Items[s].Kind >= 0 && Vec2.Dist(nodes.Items[s].Pos, new Vec2(-8, 11)) < 0.1f) north = s;
            nodes.items[north].Remaining = 0;
            sim.Apply(new DebugGive("wood", 200));
            for (int i = 0; i < 20 * 30; i++) { bot.Step(); sim.Tick(); }
            Assert.Contains(bot.Log, l => l.Contains("moved the drill from the dry woods"));
            Assert.Equal(0, nodes.Items[north].OccupiedBy);
            // The new drill keeps mining and its wood leaves on the belt instead of backing up.
            int newDrill = -1;
            for (int s = 0; s < sim.World.Buildings.High; s++)
                if (sim.World.Buildings.IsAlive(s) && sim.World.Buildings.Items[s].NodeSlot >= 0 && sim.World.Buildings.Items[s].NodeSlot != north
                    && sim.State.NodeKindName(nodes.Items[sim.World.Buildings.Items[s].NodeSlot].Kind) == "woods"
                    && bot.Log.Exists(l => l.Contains("moved the drill") && l.Contains(sim.World.Buildings.Items[s].Pos.ToString()))) newDrill = s;
            Assert.True(newDrill >= 0);
            float before = nodes.Items[sim.World.Buildings.Items[newDrill].NodeSlot].Remaining;
            for (int i = 0; i < 20 * 20; i++) { bot.Step(); sim.Tick(); }
            Assert.True(before - nodes.Items[sim.World.Buildings.Items[newDrill].NodeSlot].Remaining >= 8, "the new drill mines (at least a poor node's 0.5 a second). Bot log: " + string.Join(" | ", bot.Log.Where(l => l.Contains("drill") || l.Contains("palisade"))));
            Assert.True(sim.World.Buildings.Items[newDrill].OutTotal < 10, "and its wood leaves on the belt");
        }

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

    public class RuinTests
    {
        static (Hollowtide.Game.Sim sim, int tower) TowerUnderAttack()
        {
            var sim = G.New();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            int husk = sim.Content.Tables.FindEnemy("husk");
            sim.World.SpawnEnemy(husk, new Vec2(9, -6), -1);  // a breaker right beside the tower, spared by daylight
            return (sim, tower.Id);
        }

        [Fact]
        public void A_smashed_building_becomes_a_ruin_that_can_be_rebuilt_or_dismantled()
        {
            var (sim, tower) = TowerUnderAttack();
            var ev = G.Run(sim, 20 * 30);
            Assert.Contains(ev, e => e.Type == (int)EventType.BuildingDestroyed && e.Id == tower);
            Assert.Contains(tower, sim.State.Wrecks);
            sim.State.Buildings.TryResolve(tower, out int ts);
            Assert.True(sim.State.Buildings.Items[ts].Wrecked);
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0)).Reason); // the ruin still takes the spot
            sim.Apply(new DebugKillAllEnemies());
            G.Run(sim, 1);

            int wood = sim.State.Pile["wood"];
            Assert.True(sim.Apply(new Rebuild(tower)).Ok);
            Assert.Equal(wood - 5, sim.State.Pile["wood"]);                    // half the cost (10 wood, 10 stone)
            Assert.False(sim.State.Buildings.Items[ts].Wrecked);
            Assert.Equal(200f, sim.State.Buildings.Items[ts].Hp);
            Assert.DoesNotContain(tower, sim.State.Wrecks);
            Assert.Equal("not_a_ruin", sim.Apply(new Rebuild(tower)).Reason);
        }

        [Fact]
        public void Clearing_a_ruin_refunds_half_its_cost()
        {
            var (sim, tower) = TowerUnderAttack();
            G.Run(sim, 20 * 30);
            int wood = sim.State.Pile["wood"], stone = sim.State.Pile["stone"];
            var r = sim.Apply(new Remove(tower));
            Assert.True(r.Ok);
            Assert.Equal(wood + 5, sim.State.Pile["wood"]);
            Assert.Equal(stone, sim.State.Pile["stone"]);                  // the arrow tower cost no stone (content 160e236)
            Assert.Empty(sim.State.Wrecks);
        }

        [Fact]
        public void Damage_events_come_at_most_once_a_second_per_building()
        {
            var (sim, tower) = TowerUnderAttack();
            var ev = G.Run(sim, 20 * 6);
            var dmg = ev.Where(e => e.Type == (int)EventType.BuildingDamaged && e.Id == tower).ToList();
            Assert.InRange(dmg.Count, 2, 6);
            Assert.All(dmg, e => Assert.True(e.Amount > 0));
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.Hit && e.Id == tower);
        }

        [Fact]
        public void A_breaker_goes_walls_then_buildings_then_belts_and_belt_items_are_lost()
        {
            var w = new World(TinyGame.MakeTables(), new WorldOptions { Width = 64, Height = 64 });
            w.Tables.Enemies[TinyGame.Walker].Breaker = true;
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 12), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 12), out int node);
            int mine = w.AddBuilding(TinyGame.Mine, new Vec2(10, 12), 0, node);
            int belt = w.AddBelt(new List<Vec2> { new Vec2(11, 12), new Vec2(16, 12) })[0];
            int fence = w.AddWall(TinyGame.Fence, new Vec2(12, 15), new Vec2(16, 15));      // a palisade in front of the belt
            TinyGame.Run(w, 20 * 10);
            Assert.True(w.BeltItems.Count > 3);
            var order = new List<int>();
            var ev = new EventBuffer(4096);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(12, 16.5f)); // fence, mine and belt all within its 4 m sight
            for (int i = 0; i < 20 * 120 && order.Count < 3; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var e in ev.Span.ToArray())
                    if ((e.Type == CoreEvents.WallDestroyed || e.Type == CoreEvents.BuildingDestroyed || e.Type == CoreEvents.BeltDestroyed) && !order.Contains(e.Id)) order.Add(e.Id);
            }
            Assert.Equal(new List<int> { fence, mine, belt }, order);
            Assert.Equal(0, w.BeltItems.Count);
            // The destroyed piece left a gap; laying that one segment again is allowed and fills it.
            Assert.Single(w.BeltGaps);
            var gap = w.BeltGaps[0];
            Assert.Null(w.CheckBelt(new List<Vec2> { gap.From, gap.To }, out float len));
            Assert.Equal(5f, len);
            w.AddBelt(new List<Vec2> { gap.From, gap.To });
            Assert.Empty(w.BeltGaps);
        }
    }
}
