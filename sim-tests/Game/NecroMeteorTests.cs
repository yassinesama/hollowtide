using System;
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
    /// 22 Nov (board hollowtide/necro-meteor, Yassine: the necromancer "shouldn't go hitting the walls"; it stays back and every 7 seconds throws a
    /// fireball that takes time to build up; "the hero should be the one that deals most dmg to him"). Row options only: "range" with "siegeWalls"
    /// and "siegeHoldSeconds" (it stands back and shoots any wall), "windupSeconds" (the build up, World.Charge01 and the picture's Charge01, rules
    /// 98), "takes" (the share of a hit by who dealt it, rules 98).
    /// </summary>
    public class NecroMeteorTests
    {
        readonly ITestOutputHelper output;
        public NecroMeteorTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>
        /// The row before the meteor, written here so the test holds on the live content too (23 Nov: content's row now has the meteor): a slow
        /// walker that strikes up close, no shot, no splash, every hit taken whole.
        /// </summary>
        static void Plain(JObject n)
        {
            foreach (var key in new[] { "projectile", "siegeWalls", "siegeHoldSeconds", "splashTiles", "splashBurns", "takes", "onlyTowersHurt" }) n.Remove(key);
            n["range"] = 0.5; n["windupSeconds"] = 0.8; n["attacksPerSecond"] = 0.5; n["damage"] = 10;
        }

        /// <summary>The necromancer as he asks for it: stands back at 14 m, a 3 s build up, a meteor every 7 s (4 s between, then the build up). No raising or calling here.</summary>
        static void Meteor(JObject n)
        {
            n["range"] = 14; n["projectile"] = "skullRock"; n["projectileSpeed"] = 18; n["siegeWalls"] = true; n["siegeStepTiles"] = 6; n["siegeCloseShare"] = 0.5; n["siegeHoldSeconds"] = 600;
            n["windupSeconds"] = 3; n["attacksPerSecond"] = 0.25; n["damage"] = 60;
        }

        sealed class Night { public HashSet<int> piecesHit = new HashSet<int>(); public float closest = float.MaxValue; public List<float> shots = new List<float>(); public int meleeOnWalls; public float maxCharge; public bool chargeRoseSmoothly = true; public float snapCharge; }

        /// <summary>A stone ring round the fire 14 m out, the necromancer 45 m out; a minute of night.</summary>
        Night Siege(bool meteor, float splashTiles = 0f, int rules = World.RulesNow)
        {
            var c = G.Content();
            var n = (JObject)c.Enemies["necromancer"];
            n["raiseEverySeconds"] = 0; n["summonEverySeconds"] = 0; Plain(n);
            if (meteor) Meteor(n);
            if (splashTiles > 0) n["splashTiles"] = splashTiles;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float r = 14f;
            var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")); Assert.True(lay.Ok, lay.ToString()); }
            G.Run(sim, Ticks * 5);
            var w = sim.World; var t = sim.Content.Tables;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = w.Walls.items[s].MaxHp = 1e6f;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int necro = w.SpawnEnemy(t.FindEnemy("necromancer"), h + new Vec2(0, 45), -1);
            var night = new Night();
            float last = 0f;
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            for (int tick = 0; tick < Ticks * 60; tick++)
            {
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Other != necro || ev.Type != CoreEvents.Hit || !w.Walls.TryResolve(ev.Id, out int ws)) continue;
                    night.piecesHit.Add(ev.Id);
                    var wl = w.Walls.items[ws];
                    w.Enemies.TryResolve(necro, out int ns0);
                    float d = Vec2.Dist(new Vec2(w.Enemies.x[ns0], w.Enemies.y[ns0]), (wl.From + wl.To) * 0.5f);
                    if (d < 4f) night.meleeOnWalls++; else night.shots.Add(tick / (float)Ticks);
                }
                if (!w.Enemies.TryResolve(necro, out int ns)) break;
                float y = w.Enemies.y[ns] - h.y;
                night.closest = Math.Min(night.closest, y - r);
                float charge = w.Charge01(ns);
                if (charge > 0f && last > 0f && charge < last - 1e-4f) night.chargeRoseSmoothly = false;   // it only grows until it lands
                night.maxCharge = Math.Max(night.maxCharge, charge);
                if (charge > 0.4f && charge < 0.6f && night.snapCharge == 0f) { new Hollowtide.View.SnapshotFiller(sim).Fill(snap); night.snapCharge = snap.Enemies.Charge01[ns]; }
                last = charge;
            }
            output.WriteLine($"{(meteor ? "meteor row" : "today's row")}: closest {night.closest:0.0} m from the wall, {night.meleeOnWalls} blows at walls, shots at walls at " + string.Join(", ", night.shots.Select(x => x.ToString("0.0"))) + $" s; charge up to {night.maxCharge:0.00}, in the picture {night.snapCharge:0.00}");
            return night;
        }

        [Fact]
        public void It_stands_back_and_throws_a_meteor_every_seven_seconds_and_never_strikes_a_wall()
        {
            var today = Siege(false);
            Assert.True(today.meleeOnWalls > 0, "today's row walks up and strikes the wall");
            var meteor = Siege(true);
            Assert.Equal(0, meteor.meleeOnWalls);
            Assert.True(meteor.closest > 8f, $"it stands back: {meteor.closest:0.0} m");
            Assert.True(meteor.shots.Count >= 4, $"{meteor.shots.Count} meteors in a minute");
            for (int i = 1; i < meteor.shots.Count; i++) Assert.InRange(meteor.shots[i] - meteor.shots[i - 1], 6.5f, 7.5f);
        }

        [Fact]
        public void Its_meteor_splashes_round_where_it_lands()
        {
            var plain = Siege(true);
            var splash = Siege(true, 3f);
            var before = Siege(true, 3f, World.RulesMeteor - 1);
            output.WriteLine($"wall pieces hit in a minute: no splash {plain.piecesHit.Count}, splash 3 tiles {splash.piecesHit.Count}, before rules 99 {before.piecesHit.Count}");
            Assert.Equal(1, plain.piecesHit.Count);
            Assert.True(splash.piecesHit.Count >= 4, $"{splash.piecesHit.Count} pieces round where it landed");
            Assert.Equal(1, before.piecesHit.Count);
        }

        [Fact]
        public void Its_meteor_builds_up_from_0_to_1_and_the_picture_shows_it()
        {
            var meteor = Siege(true);
            Assert.True(meteor.maxCharge > 0.9f, $"it grew to {meteor.maxCharge:0.00}");
            Assert.True(meteor.chargeRoseSmoothly, "it only grows until it is thrown");
            Assert.InRange(meteor.snapCharge, 0.4f, 0.6f);
        }

        /// <summary>
        /// 22 Nov (his comment on the meteor: "heavy dmg to walls and burn wooden ones. Same for turret"), rules 103: a splash shot whose row
        /// says "splashBurns" sets the wooden things round where it lands on fire, as the dragon's flame does (rules 64); stone only takes the
        /// blow. A wooden ring and a wooden tower by it; the wooden things it set on fire in a minute.
        /// </summary>
        (int walls, int towers) Lit(bool burns, int rules = World.RulesNow)
        {
            var c = G.Content();
            var n = (JObject)c.Enemies["necromancer"];
            n["raiseEverySeconds"] = 0; n["summonEverySeconds"] = 0; Plain(n);
            Meteor(n);
            n["splashTiles"] = 3;
            if (burns) n["splashBurns"] = true;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float r = 14f;
            var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], "palisade")); Assert.True(lay.Ok, lay.ToString()); }
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, r - 2.5f), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, Ticks * 5);
            var w = sim.World; var t = sim.Content.Tables;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = w.Walls.items[s].MaxHp = 1e6f;
            w.Buildings.TryResolve(tower.Id, out int tb); w.Buildings.items[tb].Protected = true;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int necro = w.SpawnEnemy(t.FindEnemy("necromancer"), h + new Vec2(0, 45), -1);
            var walls = new HashSet<int>(); var towers = new HashSet<int>();
            for (int tick = 0; tick < Ticks * 60; tick++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.CaughtFire && ev.Other == necro) { if (w.Walls.TryResolve(ev.Id, out _)) walls.Add(ev.Id); else if (ev.Id == tower.Id) towers.Add(ev.Id); }
            output.WriteLine($"rules {rules}, splashBurns {burns}: wooden wall pieces set on fire {walls.Count}, the wooden tower {towers.Count}");
            return (walls.Count, towers.Count);
        }

        [Fact]
        public void A_burning_meteor_sets_the_wooden_walls_and_tower_round_it_on_fire()
        {
            var lit = Lit(true);
            Assert.True(lit.walls >= 3, $"{lit.walls} wooden pieces lit");
            Assert.Equal(1, lit.towers);
            Assert.Equal((0, 0), Lit(false));
            Assert.Equal((0, 0), Lit(true, World.RulesSplashBurns - 1));
        }

        /// <summary>The damage an enemy of this row takes from one hit of 100 by an arrow tower, a soldier and the hero.</summary>
        (float tower, float soldier, float hero) Shares(int rules, string takes)
        {
            var c = G.Content();
            var n = (JObject)c.Enemies["necromancer"];
            n["raiseEverySeconds"] = 0; n["summonEverySeconds"] = 0; Plain(n); n["armor"] = 0;
            if (takes != null) n["takes"] = JObject.Parse(takes);
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 10), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", h + new Vec2(4, 4), 1)).Ok);
            var w = sim.World; var t = sim.Content.Tables;
            int soldier = 0, hero = 0;
            for (int u = 0; u < w.Units.High; u++)
                if (w.Units.IsAlive(u)) { if (t.Units[w.Units.kind[u]].Name == "hero") hero = w.Units.IdOf(u); else if (t.Units[w.Units.kind[u]].Name == "knight") soldier = w.Units.IdOf(u); }
            Assert.True(soldier != 0 && hero != 0);
            int necro = w.SpawnEnemy(t.FindEnemy("necromancer"), h + new Vec2(0, 30), -1);
            w.Enemies.TryResolve(necro, out int ns);
            var plain = new ShotKind { DamageKind = DamageKind.Physical, ArmorPierce = true };   // a hit of 100, no class share
            float Hit(int source)
            {
                float before = w.Enemies.hp[ns];
                w.Fire(plain, 100f, source, h, ns, true, 100f, new EventBuffer(256));
                return before - w.Enemies.hp[ns];
            }
            return (Hit(tower.Id), Hit(soldier), Hit(hero));
        }

        [Fact]
        public void The_hero_hurts_it_most_and_a_tower_a_share()
        {
            var plain = Shares(World.RulesNow, null);
            Assert.Equal((100f, 100f, 100f), plain);
            var row = Shares(World.RulesNow, "{\"towers\": 0.25, \"hero\": 2}");
            output.WriteLine($"takes towers 0.25, hero 2: tower {row.tower:0}, soldier {row.soldier:0}, hero {row.hero:0}");
            Assert.Equal((25f, 100f, 200f), row);
            var before = Shares(World.RulesTakes - 1, "{\"towers\": 0.25, \"hero\": 2}");
            Assert.Equal((100f, 100f, 100f), before);   // before rules 98: all or nothing only
            Assert.Equal((100f, 0f, 0f), Shares(World.RulesNow, "{\"units\": 0, \"other\": 0}"));   // what "onlyTowersHurt" means
        }

        [Fact]
        public void A_takes_row_that_names_no_source_is_refused()
        {
            var c = G.Content();
            ((JObject)c.Enemies["necromancer"])["takes"] = JObject.Parse("{\"dragons\": 2}");
            Assert.Throws<ContentException>(() => GameContent.Build(c, 3, "desktop"));
        }
    }
}
