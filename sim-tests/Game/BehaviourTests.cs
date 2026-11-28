using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class BehaviourTests
    {
        static World Make(bool breaker, bool cheapWalls = true, bool seeks = false)
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Breaker = breaker;
            t.Enemies[TinyGame.Walker].SeeksWeakSpot = seeks;
            if (cheapWalls) t.BlockerCostPerHp = 0.05f; // breaking would be much cheaper than walking round
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            return w;
        }

        [Fact]
        public void A_walker_breaks_a_long_wall_when_that_is_quicker_than_the_detour()
        {
            var w = Make(breaker: false, cheapWalls: false);           // time based: a 100 hp fence takes a walker 20 s to break
            w.Line(TinyGame.Fence, new Vec2(20, 0), new Vec2(20, 64)); // no way round at all
            w.Line(TinyGame.Fence, new Vec2(44, 0), new Vec2(44, 64));
            int walls = w.Walls.Count;
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8, 32));
            TinyGame.Run(w, 20 * 60);
            Assert.True(w.Walls.Count < walls, "with no way round, the walker breaks through");
            Assert.True(w.Goal.Hp < 300);
        }

        [Fact]
        public void A_walker_that_seeks_a_weak_spot_goes_round_a_short_wall_when_walking_round_is_quicker()
        {
            var w = Make(breaker: false, cheapWalls: false, seeks: true);
            w.AddWall(TinyGame.Fence, new Vec2(20, 26), new Vec2(20, 38)); // 12 m long: a few seconds round, 20 s to break
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8, 32));
            TinyGame.Run(w, 20 * 20);
            Assert.True(w.Walls.Items.ToArray().Where(x => x.Id != 0).All(x => x.Hp == x.MaxHp), "the walker should go round");
            Assert.True(w.Goal.Hp < 300);
        }

        [Fact]
        public void Kinds_that_walk_the_same_way_share_one_road_whatever_their_damage_and_speed()
        {
            // 12 Nov (game design): classes split only on how a kind walks (climbing, weighing walls, swimming, body width, a ghost), no longer on its
            // damage and speed; 20 roads on the valley, each rebuilt at every change, were most of a tick.
            var t = GameContent.Build(G.RealContent()).Tables;
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            int runner = t.FindEnemy("runner"), husk = t.FindEnemy("husk");
            Assert.Same(w.FieldFor(runner), w.FieldFor(husk));
            Assert.True(w.BreakClassCount <= 8, $"{w.BreakClassCount} roads");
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
        public void Flyers_and_ghosts_are_never_blocked()
        {
            var t = TinyGame.MakeTables();
            var ghost = new EnemyKind { Name = "ghost", Hp = 20, Speed = 4, Damage = 1, Ethereal = true };
            t.Enemies.Add(ghost);
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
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
            // 23 Nov (his "fire does not heal by day": the content's rates go to 0, the mechanism stays, "keep the code that does"): the test
            // gives each level its own rate and checks the fire reads its level's.
            var sim = G.New(o: TestGame.Options(so => so.StartLevel = 1), tweak: gc => { gc.HearthfireLevels[0].HealPerSecondByDay = 2f; gc.HearthfireLevels[1].HealPerSecondByDay = 3f; });
            Assert.Equal(2f, sim.HealPerSecondByDay);
            Assert.True(sim.Apply(new DebugSetCoreLevel(2)).Ok);
            Assert.Equal(3f, sim.HealPerSecondByDay);
        }

        [Fact]
        public void A_fire_level_without_its_heal_is_a_load_error()
        {
            // 25 Nov: the heal by day lives on each level only (the building's own value is gone); a level that does not write it is refused.
            var c = G.Content();
            ((JObject)((JArray)c.Buildings["hearthfire"]["levels"])[0]).Remove("healPerSecondByDay");
            var e = Assert.Throws<ContentException>(() => GameContent.Build(c));
            Assert.Contains("healPerSecondByDay", e.Message);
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
    }

    public class GameBotTests
    {
        [Fact]
        public void A_lumber_camp_moves_on_to_the_next_tree_in_its_circle_by_itself()
        {
            // Since the work circle (4 Nov): the bot no longer has to move a camp whose tree runs dry. FTT-371: the circle camp, before rules 146.
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, TestGame.Options(so => { so.MaxRing = 0; so.Rules = World.RulesOnNode - 1; }));
            var bot = new Bot(sim);
            for (int i = 0; i < 20 * 60; i++) { bot.Step(); sim.Tick(); }
            int camp = -1;
            for (int s = 0; s < sim.World.Buildings.High; s++)
                if (sim.World.Buildings.IsAlive(s) && Vec2.Dist(sim.World.Buildings.Items[s].Pos, new Vec2(-7, 9)) < 0.1f) camp = s;
            Assert.True(camp >= 0);
            int first = sim.State.WorkingNodeId(sim.World.Buildings.Items[camp]);
            Assert.NotEqual(0, first);
            sim.World.Nodes.TryResolve(first, out int fs);
            sim.World.Nodes.items[fs].Remaining = 0;                                          // that tree is bare
            for (int i = 0; i < 20 * 3; i++) { bot.Step(); sim.Tick(); }
            int next = sim.State.WorkingNodeId(sim.World.Buildings.Items[camp]);
            Assert.NotEqual(0, next);
            Assert.NotEqual(first, next);
            sim.World.Nodes.TryResolve(next, out int ns);
            float before = sim.World.Nodes.Items[ns].Remaining;
            for (int i = 0; i < 20 * 10; i++) { bot.Step(); sim.Tick(); }
            Assert.True(before - sim.World.Nodes.Items[ns].Remaining >= 3, $"it keeps cutting: {before} then {sim.World.Nodes.Items[ns].Remaining}; " + string.Join(" | ", bot.Log));
            Assert.DoesNotContain(bot.Log, l => l.Contains("moved the drill"));
        }

        [Fact]
        public void The_bot_class_in_the_game_assembly_plays_a_day_at_ring_zero()
        {
            // FTT-397: today's rules with the live rows' onNode (the frozen content predates it): a camp or mine stands on its node, and the
            // first map's hand layout reads the nodes and puts each on one, not the slower generic plan
            var c = G.Content();
            c.Buildings["lumber_camp"]!["onNode"] = true;
            c.Buildings["lumber_camp"]!["pullTiles"] = 8;
            c.Buildings["mine"]!["onNode"] = true;
            var sim = Hollowtide.Game.Sim.Create(G.Map(), c, 1, TestGame.Options(so => so.MaxRing = 0));
            Assert.True(sim.World.OnNodeNow(sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("lumber_camp")]));
            var bot = new Bot(sim, bossLane: true, feedByHand: true);
            for (int i = 0; i < 20 * 180; i++) { bot.Step(); sim.Tick(); }   // 19 Nov night: a sawmill first now (the junction costs a plank)
            Assert.True(bot.Log.Any(l => l.Contains("arrow_tower")), string.Join(" | ", bot.Log));
            Assert.True(sim.State.Buildings.Count >= 5, $"{sim.State.Buildings.Count} buildings: " + string.Join(" | ", bot.Log.TakeLast(12)));
            int gatherers = 0;   // every camp and mine it built stands on a node it holds
            for (int s = 0; s < sim.State.Buildings.High; s++)
            {
                if (!sim.State.Buildings.IsAlive(s)) continue;
                var b = sim.State.Buildings.Items[s];
                if (sim.Content.Tables.Buildings[b.Kind].Role != BuildingRole.Extractor) continue;
                gatherers++;
                Assert.True(b.NodeSlot >= 0 && sim.State.Nodes.Items[b.NodeSlot].OccupiedBy == b.Id, $"{sim.Content.Tables.Buildings[b.Kind].Name} at {b.Pos} holds no node");
            }
            Assert.True(gatherers >= 2, $"{gatherers} gatherers: " + string.Join(" | ", bot.Log));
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
            Assert.Equal(wood - G.Price(sim, "arrow_tower", "wood") / 2, sim.State.Pile["wood"]);   // half the cost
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
            Assert.Contains(tower, sim.State.Wrecks);
            sim.Apply(new DebugKillAllEnemies());                          // 13 Nov: with a 0.25 m reach the husk ends the tower at about 27 s: a ruin hit
            G.Run(sim, 20 * 4);                                            // less than 3 s ago is under attack, so wait it out
            int wood = sim.State.Pile["wood"], stone = sim.State.Pile["stone"];
            var r = sim.Apply(new Remove(tower));
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(wood + G.Price(sim, "arrow_tower", "wood") / 2, sim.State.Pile["wood"]);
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
            w.Rules = World.RulesOwnWay - 1;   // the order of the classes; from rules 117 this short fence is off its road, so not a target at all
            w.Tables.Enemies[TinyGame.Walker].Breaker = true;
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            w.AddNode(0, TinyGame.Ore, new Vec2(11, 13), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(11, 13), out int node);
            int mine = w.AddBuilding(TinyGame.Mine, new Vec2(11, 13), 0, node);
            var beltTiles = w.AddBelt(new List<Vec2> { new Vec2(13, 13), new Vec2(17, 13) });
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
            Assert.Equal(new List<int> { fence, mine }, order.Take(2).ToList());
            Assert.Contains(order[2], beltTiles);
            // The destroyed tile left a gap; laying that one tile again is allowed and fills it.
            Assert.Single(w.BeltGaps);
            var gap = w.BeltGaps[0];
            int cell = w.Grid.CellOf(gap.Pos);
            Assert.Null(w.CheckBeltTile(cell));
            w.AddBeltTile(cell, gap.Out);
            Assert.Empty(w.BeltGaps);
        }
    }
}
