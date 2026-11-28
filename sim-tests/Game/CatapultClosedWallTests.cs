using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (world's scene, design: a catapult 23 m from a tower behind a closed 40 m stone wall never moved and never shot; its escorts
    /// huddled by it): a catapult walks until something it may hit is in reach, over the wall, shoots and throws its escorts inside; escorts never
    /// wait forever by a catapult that does not throw.
    /// </summary>
    public class CatapultClosedWallTests
    {
        readonly ITestOutputHelper output;
        public CatapultClosedWallTests(ITestOutputHelper o) { output = o; }

        sealed class Run { public int Shots, Thrown, LandedInside; public float Moved; public string Trail = ""; }

        Run Night(int rules)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 8), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            // A closed stone box round the fire and the tower, its north face 40 m long at y+14.
            float x0 = h.x - 20, x1 = h.x + 20, y0 = h.y - 14, y1 = h.y + 14;
            var ps = new[] { new Vec2(x0, y1), new Vec2(x1, y1), new Vec2(x1, y0), new Vec2(x0, y0), new Vec2(x0, y1) };
            for (int i = 0; i + 1 < ps.Length; i++) Assert.True(sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")).Ok);
            G.Run(sim, 20 * 40);
            var w = sim.World; var t = sim.Content.Tables;
            w.Buildings.TryResolve(tower.Id, out int tb); w.Buildings.items[tb].Protected = true;
            foreach (var q in Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive)) { w.Walls.items[q].MaxHp = 1e7f; w.Walls.items[q].Hp = 1e7f; }
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var tp = w.Buildings.items[tb].Pos;
            int catKind = t.FindEnemy("skeleton_catapult");
            var start = tp + new Vec2(0, 40);   // the wall 34 m off, the tower 40: out of reach of both
            int cat = w.SpawnEnemy(catKind, start, -1);
            w.Enemies.TryResolve(cat, out int cs); w.Enemies.hp[cs] = w.Enemies.maxHp[cs] = 1e6f;
            var mine = new HashSet<int>();
            for (int i = 0; i < 6; i++) { int r = w.SpawnEnemy(t.FindEnemy("runner"), start + new Vec2(-2.5f + i, 1.5f), -1); w.Follows(r, catKind); mine.Add(r); }
            var run = new Run();
            for (int tick = 0; tick < 20 * 90; tick++)
            {
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Id == cat && (ev.Type == CoreEvents.EnemyShot || ev.Type == CoreEvents.ShotFired)) run.Shots++;
                    if (ev.Type == CoreEvents.Loaded && ev.Id == cat) run.Thrown++;
                    if (ev.Type == CoreEvents.ThrownLanded && ev.Pos.x > x0 && ev.Pos.x < x1 && ev.Pos.y > y0 && ev.Pos.y < y1) run.LandedInside++;
                }
                if (tick % 200 == 0 && w.Enemies.TryResolve(cat, out cs)) run.Trail += $" ({w.Enemies.x[cs] - tp.x:0.0},{w.Enemies.y[cs] - tp.y:0.0}) s{w.Enemies.state[cs]}";
            }
            w.Enemies.TryResolve(cat, out cs);
            run.Moved = Vec2.Dist(start, new Vec2(w.Enemies.x[cs], w.Enemies.y[cs]));
            output.WriteLine($"rules {rules}, a catapult 40 m from a tower behind a closed stone wall (34 m off): moved {run.Moved:0.0} m, shots {run.Shots}, escorts thrown {run.Thrown} (landed inside {run.LandedInside}); trail{run.Trail}");
            return run;
        }

        [Fact]
        public void It_walks_into_reach_over_the_wall_shoots_and_throws_its_escorts_inside()
        {
            var now = Night(World.RulesNow);
            Assert.True(now.Shots > 3, $"{now.Shots} shots");
            Assert.True(now.Thrown >= 4, $"{now.Thrown} thrown");
            Assert.True(now.LandedInside >= 4, $"{now.LandedInside} inside");
        }
    
        [Fact]
        public void Escorts_of_a_catapult_that_cannot_act_go_on_after_twenty_seconds()
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World; var t = sim.Content.Tables; var h = sim.State.Hearthfire.Pos;
            int catKind = t.FindEnemy("skeleton_catapult");
            var start = h + new Vec2(0, 50);
            int cat = w.SpawnEnemy(catKind, start, -1);
            w.Enemies.TryResolve(cat, out int cs); w.Enemies.hp[cs] = w.Enemies.maxHp[cs] = 1e6f;
            var mine = new List<int>();
            for (int i = 0; i < 4; i++) { int r = w.SpawnEnemy(t.FindEnemy("runner"), start + new Vec2(-1.5f + i, 1.5f), -1); w.Follows(r, catKind); mine.Add(r); }
            float At(int sec)
            {
                for (int k = 0; k < 20; k++) { if (w.Enemies.TryResolve(cat, out int c2)) w.Enemies.stunLeft[c2] = 5f; sim.Tick(); }   // it cannot act
                float far = 0;
                foreach (int r in mine) if (w.Enemies.TryResolve(r, out int rs)) far = System.Math.Max(far, Vec2.Dist(start, new Vec2(w.Enemies.x[rs], w.Enemies.y[rs])));
                return far;
            }
            float at10 = 0, at30 = 0;
            for (int sec = 1; sec <= 30; sec++) { float f = At(sec); if (sec == 10) at10 = f; if (sec == 30) at30 = f; }
            output.WriteLine($"escorts of a stunned catapult: farthest from it after 10 s {at10:0.0} m, after 30 s {at30:0.0} m");
            Assert.True(at10 < 5f, $"{at10:0.0} m at 10 s: they wait by it");
            Assert.True(at30 > 15f, $"{at30:0.0} m at 30 s: they went on");
        }
    
        int HeldShort(int rules)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            Assert.True(sim.Apply(new PlaceWall(h + new Vec2(-10, 14), h + new Vec2(10, 14), "stone")).Ok);
            G.Run(sim, 20 * 20);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World; var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("skeleton_catapult")];
            var spot = h + new Vec2(0, 14 + k.AttackRange + k.Radius + 1.5f);   // 1.5 m beyond its reach of the wall
            int cat = w.SpawnEnemy(sim.Content.Tables.FindEnemy("skeleton_catapult"), spot, -1);
            int shots = 0;
            for (int t = 0; t < 20 * 20; t++)
            {
                if (w.Enemies.TryResolve(cat, out int cs)) { w.Enemies.x[cs] = spot.x; w.Enemies.y[cs] = spot.y; }   // held there, as by the crowd ahead
                foreach (var ev in sim.Tick().ToArray()) if (ev.Id == cat && (ev.Type == CoreEvents.EnemyShot || ev.Type == CoreEvents.ShotFired)) shots++;
            }
            output.WriteLine($"rules {rules}, a catapult held 1.5 m beyond its reach of a wall: shots in 20 s {shots}");
            return shots;
        }

        [Fact]
        public void A_catapult_held_just_out_of_reach_lobs_anyway()
        {
            Assert.Equal(0, HeldShort(World.RulesStuckLob - 1));
            Assert.True(HeldShort(World.RulesNow) >= 2);
        }
    
        /// <summary>World's scene (19 Nov night): a closed 40 m stone box, its south face 8 m south of the fire, an arrow tower 4 m south of the
        /// fire inside; the catapult outside, its escorts told to follow it. Case A: 21 m from the tower; case B: 23 m.</summary>
        (int skulls, int wallShots, int thrown, float moved) WorldScene(int rules, float fromTower)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 2; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, -4), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            float x0 = h.x - 20, x1 = h.x + 20, y0 = h.y - 8, y1 = h.y + 12;
            var ps = new[] { new Vec2(x0, y0), new Vec2(x1, y0), new Vec2(x1, y1), new Vec2(x0, y1), new Vec2(x0, y0) };
            for (int i = 0; i + 1 < ps.Length; i++) Assert.True(sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")).Ok);
            G.Run(sim, 20 * 40);
            var w = sim.World; var t = sim.Content.Tables;
            w.Buildings.TryResolve(tower.Id, out int tb); w.Buildings.items[tb].Protected = true;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int catKind = t.FindEnemy("skeleton_catapult");
            var start = w.Buildings.items[tb].Pos + new Vec2(0, -fromTower);
            int cat = w.SpawnEnemy(catKind, start, -1);
            w.Enemies.TryResolve(cat, out int cs); w.Enemies.hp[cs] = w.Enemies.maxHp[cs] = 1e6f;
            for (int i = 0; i < 5; i++) { int r = w.SpawnEnemy(t.FindEnemy("runner"), start + new Vec2(-2 + i, -1.5f), -1); w.Follows(r, catKind); }
            int skulls = 0, wallShots = 0, thrown = 0, rock = t.Projectiles.Find("skullRock");
            for (int tick = 0; tick < 20 * 90; tick++)
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Id != cat) continue;
                    if (ev.Type == CoreEvents.ShotFired && ev.Kind == rock) skulls++;
                    if (ev.Type == CoreEvents.EnemyShot && w.Walls.TryResolve(ev.Other, out _)) wallShots++;
                    if (ev.Type == CoreEvents.Loaded) thrown++;
                }
            w.Enemies.TryResolve(cat, out cs);
            float moved = Vec2.Dist(start, new Vec2(w.Enemies.x[cs], w.Enemies.y[cs]));
            output.WriteLine($"rules {rules}, world's scene, catapult {fromTower} m from the tower: skulls at buildings {skulls}, rocks at walls {wallShots}, runners thrown {thrown}, moved {moved:0.0} m");
            return (skulls, wallShots, thrown, moved);
        }

        [Fact]
        public void Worlds_scene_the_catapult_shoots_and_throws_its_escorts()
        {
            foreach (float d in new[] { 21f, 23f })
            {
                var before = WorldScene(World.RulesStuckLob - 1, d);
                Assert.Equal(0, before.thrown);   // before, it lobbed at the hero by the fire
                var now = WorldScene(World.RulesNow, d);
                Assert.True(now.skulls + now.wallShots >= 3, $"{d} m: it shoots");
                Assert.True(now.thrown >= 4, $"{d} m: {now.thrown} thrown");
            }
        }
    }
}
