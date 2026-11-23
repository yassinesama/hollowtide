#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (board two-archers, Yassine: the blue cape archer "don't attack the towers, only the wall"), rules 107: an enemy whose row says
    /// "targets": "walls" walks the road to the fire, shoots the wall and gate pieces in its reach, and never a tower, another building, a unit
    /// or the hero. With no wall on its way it walks on and shoots the fire. A stone wall across its road (its arrows barely hurt it) is shot
    /// when it stands at it, as every archer does (rules 46): it never stands idle.
    /// </summary>
    public class WallsOnlyTests
    {
        readonly ITestOutputHelper output;
        public WallsOnlyTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        sealed class Run { public int onTower, onWalls, onUnits, onFire, onOther; public float closestToFire = float.MaxValue; }

        /// <summary>An archer (the plain bone archer row, or the same with "targets": "walls") coming south at the fire for a minute; what it hit.</summary>
        Run Play(bool wallsOnly, string? wall, bool tower = true, int rules = World.RulesNow)
        {
            var c = G.Content();
            var row = (JObject)c.Enemies["bone_archer"];
            if (wallsOnly) row["targets"] = "walls";
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var w = sim.World;
            int towerId = 0;
            if (tower) { var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(5, 12), 2), 0)); Assert.True(t.Ok, t.ToString()); towerId = t.Id; }
            if (wall != null)
            {
                // a ring round the fire 18 m out: the wall stands across every road in
                float r = 18f;
                var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
                for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], wall)); Assert.True(lay.Ok, lay.ToString()); }
            }
            G.Run(sim, Ticks * 8);
            for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b)) { w.Buildings.items[b].Protected = true; w.Buildings.items[b].Hp = w.Buildings.items[b].MaxHp = 1e6f; }
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = w.Walls.items[s].MaxHp = 1e6f;
            int hero = sim.State.Hero.Id;
            w.Units.TryResolve(hero, out int hs);
            w.Units.hp[hs] = w.Units.maxHp[hs] = 1e6f;
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(-3, 24))).Ok);   // the hero stands out in front, in its reach
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int archer = w.SpawnEnemy(sim.Content.Tables.FindEnemy("bone_archer"), h + new Vec2(0, 40), -1);
            w.Enemies.TryResolve(archer, out int a);
            w.Enemies.hp[a] = w.Enemies.maxHp[a] = 1e6f;
            var run = new Run();
            w.Buildings.TryResolve(sim.State.Hearthfire.Id, out int fs);
            float fireHp = w.Buildings.items[fs].Hp;
            for (int tick = 0; tick < Ticks * 60; tick++)
            {
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type != CoreEvents.Hit || ev.Other != archer) continue;
                    if (ev.Id == towerId) run.onTower++;
                    else if (w.Walls.TryResolve(ev.Id, out _)) run.onWalls++;
                    else if (Ids.Kind(ev.Id) == Ids.KindUnit) run.onUnits++;
                    else run.onOther++;
                }
                if (!w.Enemies.TryResolve(archer, out a)) break;
                run.closestToFire = System.Math.Min(run.closestToFire, Vec2.Dist(new Vec2(w.Enemies.x[a], w.Enemies.y[a]), h));
            }
            run.onFire = (int)System.Math.Round(fireHp - w.Buildings.items[fs].Hp);   // its shots on the fire, as life lost
            output.WriteLine($"rules {rules}, {(wallsOnly ? "walls only" : "plain row")}, wall {wall ?? "none"}, tower {tower}: hits on the tower {run.onTower}, walls {run.onWalls}, units {run.onUnits}, fire lost {run.onFire}, other {run.onOther}; came within {run.closestToFire:0.0} m of the fire");
            return run;
        }

        [Fact]
        public void The_walls_only_archer_shoots_the_wooden_wall_never_the_tower_or_the_hero()
        {
            var plain = Play(false, "palisade");
            Assert.True(plain.onTower + plain.onUnits > 0, "the plain archer goes for the tower or the hero (the test proves nothing otherwise)");
            var blue = Play(true, "palisade");
            Assert.True(blue.onWalls > 0, "it shoots the wall");
            Assert.Equal(0, blue.onTower);
            Assert.Equal(0, blue.onUnits);
            Assert.Equal(0, blue.onOther);
        }

        [Fact]
        public void With_no_wall_it_walks_on_and_shoots_the_fire()
        {
            var blue = Play(true, null);
            Assert.Equal(0, blue.onTower);
            Assert.Equal(0, blue.onUnits);
            Assert.True(blue.onFire > 0, $"it shoots the fire (came within {blue.closestToFire:0.0} m)");
        }

        [Fact]
        public void A_stone_wall_across_its_road_is_shot_never_the_fire_over_it()
        {
            var blue = Play(true, "stone");
            Assert.True(blue.onWalls > 0, "it shoots the stone wall, never idle");
            Assert.Equal(0, blue.onFire);
            Assert.Equal(0, blue.onTower);
            Assert.Equal(0, blue.onUnits);
        }

        [Fact]
        public void Before_rules_107_the_word_changes_nothing()
        {
            var before = Play(true, "palisade", rules: World.RulesWallsOnly - 1);
            Assert.True(before.onTower + before.onUnits > 0, "before: it went for the tower or the hero as the plain row does");
        }
    }
}
