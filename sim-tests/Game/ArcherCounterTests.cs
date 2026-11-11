using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md 11 Nov evening: the bone archer draws its fire arrow for 3 s before it flies, and a tower shoots first what is attacking it.
    public class ArcherCounterTests
    {
        static Hollowtide.Game.Sim Sim(bool stillArcher = true)
        {
            var c = G.Content();
            if (stillArcher) c.Enemies["bone_archer"]["speed"] = 0.01;
            c.Enemies["test_post"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 4000, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 2);
            return sim;
        }

        static int Enemy(Hollowtide.Game.Sim sim, string kind, Vec2 at) => sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);

        static int Tower(Hollowtide.Game.Sim sim)
        {
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(t.Id, out int ts);
            sim.World.Buildings.items[ts].Protected = true;
            return t.Id;
        }

        [Fact]
        public void The_archer_draws_three_seconds_then_the_fire_arrow_flies_and_one_killed_while_drawing_never_shoots()
        {
            var sim = Sim();
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("bone_archer")];
            Assert.Equal(3f, k.FireArrowDrawSeconds, 3);
            int tower = Tower(sim);
            int archer = Enemy(sim, "bone_archer", new Vec2(10, 9));
            int drawTick = -1, fireTick = -1;
            Vec2 at = default;
            for (int tick = 0; tick < 20 * 8 && fireTick < 0; tick++)
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.FireArrowDraw && drawTick < 0)
                    {
                        drawTick = sim.TickCount; Assert.Equal(archer, e.Id); Assert.Equal(tower, e.Other); Assert.Equal(3f, e.Amount, 3);
                        Assert.True(sim.World.Enemies.TryResolve(archer, out int a0)); at = new Vec2(sim.World.Enemies.X[a0], sim.World.Enemies.Y[a0]);
                    }
                    if (e.Type == CoreEvents.FireArrow) { fireTick = sim.TickCount; Assert.Equal(archer, e.Id); }
                }
            Assert.True(drawTick > 0, "it drew");
            Assert.InRange(fireTick - drawTick, 20 * 3 - 1, 20 * 3 + 1);
            Assert.True(sim.World.Enemies.TryResolve(archer, out int a1));
            Assert.True(Vec2.Dist(at, new Vec2(sim.World.Enemies.X[a1], sim.World.Enemies.Y[a1])) < 0.01f, "it stood still while drawing");

            // A second archer killed during its draw: no fire arrow from it.
            int second = Enemy(sim, "bone_archer", new Vec2(6, 9));
            bool drawn = false, fired = false;
            for (int tick = 0; tick < 20 * 10; tick++)
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.FireArrowDraw && e.Id == second && !drawn) { drawn = true; Assert.True(sim.World.Enemies.TryResolve(second, out int ss)); sim.World.Enemies.hp[ss] = 0; }
                    if (e.Type == CoreEvents.FireArrow && e.Id == second) fired = true;
                }
            Assert.True(drawn);
            Assert.False(fired, "killed while drawing: the shot is cancelled");
        }

        [Fact]
        public void A_tower_shoots_the_archer_attacking_it_before_a_nearer_enemy_unless_the_player_set_a_focus()
        {
            var sim = Sim();
            int tower = Tower(sim);
            sim.World.FillTower(tower, 1f);
            Assert.True(sim.Apply(new SetTargetRule(tower, Hollowtide.Game.TargetRule.Nearest)).Ok);
            int post = Enemy(sim, "test_post", new Vec2(10, 5));
            int archer = Enemy(sim, "bone_archer", new Vec2(10, 11));
            Assert.True(sim.World.Enemies.TryResolve(archer, out int a));
            sim.World.Enemies.hp[a] = sim.World.Enemies.maxHp[a] = 5000;                       // lives through the test
            var shots = new List<int>();
            bool attacking = false;
            for (int tick = 0; tick < 20 * 10 && shots.Count < 3; tick++)
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.FireArrowDraw && e.Id == archer) attacking = true;
                    if (attacking && e.Type == CoreEvents.ShotFired && e.Id == tower) shots.Add(e.Other);
                }
            Assert.True(attacking, "the archer went for the tower");
            Assert.NotEmpty(shots);
            Assert.All(shots, x => Assert.Equal(archer, x));

            Assert.True(sim.Apply(new SetFocus(new List<int> { tower }, "nearest")).Ok);         // the player's focus wins
            var after = G.Run(sim, 20 * 3).Where(e => e.Type == CoreEvents.ShotFired && e.Id == tower).Select(e => e.Other).ToList();
            Assert.NotEmpty(after);
            Assert.All(after, x => Assert.Equal(post, x));
        }
    }
}
