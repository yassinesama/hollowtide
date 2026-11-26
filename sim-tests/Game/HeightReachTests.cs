#nullable enable
using System;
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
    /// 26 Nov, rules 124, card FTT-106 (the height review FTT-109, his "let it fix it with one shared ... automatic for all. I know the ox charged a
    /// tower that was high and destroyed it"): every round hit and charge asks World.Reaches through World.ThingsAround. On test-cliff-ramp the
    /// plateau's edge runs along y 0: the hit starts at Low (15, -1) at the cliff's foot; High (15, 1) is 2 m away on top, Back (15, -3) 2 m away
    /// on the same floor. Each bug of the review: the one on top is untouched, its twin on the floor is hit; below rules 124 the one on top is hit.
    /// </summary>
    public class HeightReachTests
    {
        readonly ITestOutputHelper output;
        public HeightReachTests(ITestOutputHelper o) { output = o; }

        const int Now = World.RulesNow, Before = World.RulesHeightReach - 1;
        static readonly Vec2 Low = new Vec2(15, -1), High = new Vec2(15, 1), Back = new Vec2(15, -3);

        static Hollowtide.Game.Sim Make(int rules, Action<ContentSet>? edit = null)
        {
            var c = G.Content();
            c.Enemies["test_post"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 5000, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            edit?.Invoke(c);
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 9, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json")), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            var g = sim.World.Grid;
            Assert.Equal(0, g.level[g.CellOf(Low)]); Assert.Equal(0, g.level[g.CellOf(Back)]); Assert.NotEqual(0, g.level[g.CellOf(High)]);
            return sim;
        }

        static int Knight(Hollowtide.Game.Sim sim, Vec2 at)
        {
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", at, 1)).Ok);
            var u = sim.World.Units;
            int best = -1; float bd = float.MaxValue;
            for (int s = 0; s < u.High; s++)
                if (u.IsAlive(s) && !u.Special[s]) { float d = Vec2.Dist(new Vec2(u.X[s], u.Y[s]), at); if (d < bd) { bd = d; best = s; } }
            Assert.True(bd < 0.5f, $"a knight at {at}");
            return best;
        }

        static int Tower(Hollowtide.Game.Sim sim, Vec2 near, string kind = "arrow_tower")
        {
            var r = sim.Apply(new PlaceBuilding(kind, sim.SnapBuilding(near, 2), 0) { ByPlayer = true });
            Assert.True(r.Ok, $"{kind} near {near}: {r.Reason}");
            for (int t = 0; t < 20 * 30 && sim.World.OnSite(r.Id); t++) sim.Tick();
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int s));
            return s;
        }

        static int Enemy(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var w = sim.World;
            int id = w.SpawnEnemy(w.Tables.FindEnemy(kind), at, -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            w.Enemies.x[s] = at.x; w.Enemies.y[s] = at.y;
            return s;
        }

        static float Hp(World w, int building) => w.Buildings.items[building].Hp;
        static bool Full(World w, int building) => w.Buildings.items[building].Hp >= w.Buildings.items[building].MaxHp - 1e-3f;

        [Fact]
        public void The_colossus_crush_spares_the_knight_and_tower_up_the_cliff()
        {
            foreach (int rules in new[] { Now, Before })
            {
                var sim = Make(rules, c => c.Enemies["test_crusher"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 9000, \"speed\": 1, \"size\": 1, \"damage\": 0, \"stationary\": true, \"smashEverySeconds\": 8, \"smashTiles\": 4, \"smashDamage\": 100, \"smashKillsUnits\": true}"));
                var w = sim.World;
                int top = Knight(sim, High), floor = Knight(sim, Back);
                int towerTop = Tower(sim, new Vec2(15, 3)), towerLow = Tower(sim, new Vec2(15, -5));
                int s = Enemy(sim, "test_crusher", Low);
                var k = w.Tables.Enemies[w.Enemies.kind[s]];
                Assert.True(k.SmashRadius >= World.RectGap(Low, w.Buildings.items[towerTop]) && k.SmashRadius >= World.RectGap(Low, w.Buildings.items[towerLow]), $"both towers in reach of {k.SmashRadius} m");
                Assert.True(w.Crush(s, k, Low, new EventBuffer(256)));
                output.WriteLine($"rules {rules}: knight on top {w.Units.hp[top]}, on the floor {w.Units.hp[floor]}; tower on top {Hp(w, towerTop)}, below {Hp(w, towerLow)}");
                Assert.True(w.Units.hp[floor] <= 0, "the knight on its floor dies");
                Assert.False(Full(w, towerLow), "the tower on its floor is hit");
                Assert.Equal(rules == Now, w.Units.hp[top] > 0);
                Assert.Equal(rules == Now, Full(w, towerTop));
            }
        }

        [Fact]
        public void The_exploder_blast_does_not_climb_the_cliff()
        {
            foreach (int rules in new[] { Now, Before })
            {
                var sim = Make(rules, c => c.Enemies["test_blaster"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 500, \"speed\": 1, \"size\": 0.6, \"damage\": 5, \"stationary\": true, \"blastRadiusTiles\": 4, \"blastDamage\": 100, \"blastWallDamage\": 300, \"fuseSeconds\": 1}"));
                var w = sim.World;
                int top = Knight(sim, High), floor = Knight(sim, Back);
                int towerTop = Tower(sim, new Vec2(15, 3)), towerLow = Tower(sim, new Vec2(15, -5));
                float topHp = w.Units.hp[top], floorHp = w.Units.hp[floor];
                int s = Enemy(sim, "test_blaster", Low);
                w.Blast(s, w.Tables.Enemies[w.Enemies.kind[s]], new EventBuffer(256));
                Assert.True(w.Units.hp[floor] < floorHp);
                Assert.False(Full(w, towerLow));
                Assert.Equal(rules == Now, w.Units.hp[top] == topHp);
                Assert.Equal(rules == Now, Full(w, towerTop));
            }
        }

        static void Meteor(ContentSet c) => c.Enemies["test_meteor"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 9000, \"speed\": 1, \"size\": 1, \"range\": 14, \"projectile\": \"skullRock\", \"projectileSpeed\": 18, \"damage\": 60, \"splashTiles\": 4, \"splashBurns\": true, \"stationary\": true}");

        [Fact]
        public void A_meteor_hurts_and_burns_its_own_ground_and_lower_never_up_the_cliff()
        {
            foreach (int rules in new[] { Now, Before })
            {
                var sim = Make(rules, Meteor);
                var w = sim.World;
                int top = Knight(sim, High), floor = Knight(sim, Back);
                int towerTop = Tower(sim, new Vec2(15, 3)), towerLow = Tower(sim, new Vec2(15, -5));
                float topHp = w.Units.hp[top], floorHp = w.Units.hp[floor];
                int s = Enemy(sim, "test_meteor", new Vec2(15, -14));
                var k = w.Tables.Enemies[w.Enemies.kind[s]];
                w.EnemySplash(w.Enemies.IdOf(s), k, Low, 60, 0, new EventBuffer(256));
                output.WriteLine($"rules {rules}: splash {k.Shot.Splash} m; tower on top {Hp(w, towerTop)} burning {w.Buildings.items[towerTop].BurnLeft}, below {Hp(w, towerLow)} burning {w.Buildings.items[towerLow].BurnLeft}");
                Assert.True(w.Units.hp[floor] < floorHp);
                Assert.False(Full(w, towerLow)); Assert.True(w.Buildings.items[towerLow].BurnLeft > 0, "the wooden tower on its floor burns");
                Assert.Equal(rules == Now, w.Units.hp[top] == topHp);
                Assert.Equal(rules == Now, Full(w, towerTop) && w.Buildings.items[towerTop].BurnLeft <= 0);
            }
            // Falling on the plateau, it reaches down to the floor below: its own ground or lower.
            var sim2 = Make(Now, Meteor);
            var w2 = sim2.World;
            int below = Knight(sim2, Low);
            float hp = w2.Units.hp[below];
            int m = Enemy(sim2, "test_meteor", new Vec2(15, -14));
            w2.EnemySplash(w2.Enemies.IdOf(m), w2.Tables.Enemies[w2.Enemies.kind[m]], High + new Vec2(0, 1), 60, 0, new EventBuffer(256));
            Assert.True(w2.Units.hp[below] < hp, "a meteor on the plateau's edge hurts the knight at the cliff's foot");
        }

        [Fact]
        public void A_wall_at_the_cliff_foot_shelled_from_below_splashes_below()
        {
            var w = Make(Now).World; var g = w.Grid;
            var face = w.WallFace(new Vec2(15, -12), new Vec2(10, 0), new Vec2(20, 0));   // a wall piece on the edge line
            Assert.Equal(0, g.level[g.CellOf(face)]);
            var old = Make(Before).World;
            Assert.Equal(new Vec2(15, 0), old.WallFace(new Vec2(15, -12), new Vec2(10, 0), new Vec2(20, 0)));
        }

        static void Dragon(ContentSet c, float up) => c.Enemies["test_dragon"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 9000, \"speed\": 1, \"size\": 1.5, \"damage\": 0, \"stationary\": true, \"breathEverySeconds\": 6, \"breathTiles\": 5, \"breathDegrees\": 60, \"breathBurnSeconds\": 6, \"breathBurnPerSecond\": 60, \"breathStoneScale\": 0.1, \"breathUnitBurnPerSecond\": 10, \"breathUnitBurnSeconds\": 3" + (up > 0 ? $", \"breathReachUpMetres\": {up}" : "") + "}");

        /// <summary>The dragon at the cliff's foot breathes at a wooden tower: up the cliff (facing +y) or along its floor (facing -y from further up its floor).</summary>
        bool Breath(int rules, float up, bool upTheCliff)
        {
            var sim = Make(rules, c => Dragon(c, up));
            var w = sim.World;
            int tower = upTheCliff ? Tower(sim, new Vec2(15, 3)) : Tower(sim, new Vec2(15, -6));
            var at = upTheCliff ? Low : new Vec2(15, -1.5f);
            int s = Enemy(sim, "test_dragon", at);
            w.FaceEnemy(s, new Vec2(0, upTheCliff ? 1 : -1));
            bool breathed = w.Breathe(s, w.Tables.Enemies[w.Enemies.kind[s]], at, new EventBuffer(256));
            bool lit = w.Buildings.items[tower].BurnLeft > 0;
            output.WriteLine($"rules {rules}, reach up {up} m, {(upTheCliff ? "up the cliff" : "on its floor")}: breathed {breathed}, tower lit {lit}");
            Assert.Equal(breathed, lit);
            return lit;
        }

        [Fact]
        public void The_dragon_breath_stays_on_its_floor_unless_its_row_reaches_up()
        {
            Assert.False(Breath(Now, 0f, true), "no breath at a tower up the cliff it cannot reach");
            Assert.True(Breath(Before, 0f, true), "before: it burnt");
            Assert.True(Breath(Now, 0f, false), "on its floor it burns");
            Assert.True(Breath(Now, 6f, true), "his tall dragon: a row that reaches up 6 m burns the tower on the plateau");
        }

        [Fact]
        public void The_pyromancer_flame_cone_stays_on_its_floor()
        {
            foreach (int rules in new[] { Now, Before })
            {
                var sim = Make(rules);
                var w = sim.World;
                int top = Enemy(sim, "test_post", High), floor = Enemy(sim, "test_post", Back);
                G.Run(sim, 1);   // into the lookup grid
                float topHp = w.Enemies.hp[top], floorHp = w.Enemies.hp[floor];
                var flame = new ShotKind { Damage = 10, ConeDegrees = 60, DamageKind = DamageKind.Fire };
                w.ConeHit(flame, 10, Low, High, 4f, false, new EventBuffer(64));
                w.ConeHit(flame, 10, Low, Back, 4f, false, new EventBuffer(64));
                Assert.True(w.Enemies.hp[floor] < floorHp);
                Assert.Equal(rules == Now, w.Enemies.hp[top] == topHp);
            }
        }

        [Fact]
        public void The_ox_run_throws_no_knight_on_the_plateau()
        {
            foreach (int rules in new[] { Now, Before })
            {
                var sim = Make(rules);
                var w = sim.World;
                int top = Knight(sim, new Vec2(15, 0.9f)), floor = Knight(sim, new Vec2(15, -3.3f));
                int s = Enemy(sim, "rift_ox", new Vec2(5, -1.2f));
                var k = w.Tables.Enemies[w.Enemies.kind[s]];
                Assert.True(k.Radius + 0.5f > 2.15f, $"both knights within the body's reach ({k.Radius})");
                var topAt = new Vec2(w.Units.x[top], w.Units.y[top]); var floorAt = new Vec2(w.Units.x[floor], w.Units.y[floor]);
                w.ThrowUnitsInLine(s, k, new Vec2(5, -1.2f), new Vec2(25, -1.2f), new Vec2(1, 0), new EventBuffer(64));
                Assert.NotEqual(floorAt, new Vec2(w.Units.x[floor], w.Units.y[floor]));
                Assert.Equal(rules == Now, topAt.x == w.Units.x[top] && topAt.y == w.Units.y[top]);
            }
        }

        /// <summary>His case: an ox at the cliff's foot charges a tower standing on the plateau's edge. hit: the tower lost hit points.</summary>
        bool OxCharge(int rules, bool onTop)
        {
            var sim = Make(rules);
            var w = sim.World;
            int tower = Tower(sim, onTop ? new Vec2(15, 1) : new Vec2(15, -6));
            ref Building b = ref w.Buildings.items[tower];
            float edge = onTop ? b.Pos.y - b.Half : b.Pos.y + b.Half;
            int s = Enemy(sim, "rift_ox", new Vec2(15, 0));
            var k = w.Tables.Enemies[w.Enemies.kind[s]];
            var pos = new Vec2(b.Pos.x, onTop ? edge - k.Radius - 0.05f : edge + k.Radius + 0.05f);
            w.Enemies.x[s] = pos.x; w.Enemies.y[s] = pos.y;
            Assert.Equal(0, w.Grid.level[w.Grid.CellOf(pos)]);
            w.Enemies.chargeWall[s] = b.Id; w.Enemies.leapToX[s] = b.Pos.x; w.Enemies.leapToY[s] = edge; w.Enemies.chargeLeft[s] = 2f;
            float before = b.Hp;
            w.StepCharge(s, k, pos, new EventBuffer(64));
            bool hit = w.Buildings.items[tower].Hp < before || w.Buildings.items[tower].Wrecked;
            output.WriteLine($"rules {rules}, tower {(onTop ? "on the plateau's edge" : "on its floor")}, edge at y {edge}: hit {hit}");
            return hit;
        }

        [Fact]
        public void The_ox_charge_never_breaks_a_tower_up_on_the_plateau()
        {
            Assert.False(OxCharge(Now, true));
            Assert.True(OxCharge(Before, true), "before: his ox broke it");
            Assert.True(OxCharge(Now, false));
        }

        [Fact]
        public void The_lightning_tower_does_not_pick_a_shield_giant_it_cannot_see_up_the_cliff()
        {
            int Pick(int rules, Vec2 giantAt, out int giant)
            {
                var sim = Make(rules);
                var w = sim.World;
                int tower = Tower(sim, new Vec2(15, -6), "tesla_tower");
                Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
                giant = Enemy(sim, "shield_husk", giantAt);
                var k = w.Tables.Buildings[w.Buildings.items[tower].Kind];
                return w.Hooks.FirstTarget(w, w.Buildings.items[tower], k, k.Range, tower);
            }
            Assert.Equal(-1, Pick(Now, new Vec2(15, 4), out _));
            Assert.Equal(Pick(Before, new Vec2(15, 4), out int g1), g1);
            Assert.Equal(Pick(Now, new Vec2(15, -16), out int g2), g2);
        }

        [Fact]
        public void A_fire_archer_below_the_cliff_does_not_light_a_trap_on_top()
        {
            foreach (int rules in new[] { Now, Before })
            {
                var sim = Make(rules, c => c.Enemies["test_fire_archer"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 9000, \"speed\": 1, \"size\": 0.6, \"range\": 9, \"damage\": 1, \"stationary\": true, \"fireArrowEverySeconds\": 5, \"fireArrowDrawSeconds\": 0.5}"));
                var w = sim.World;
                var r = sim.Apply(new PlaceTrap("stake_trap", new Vec2(14, 3), new Vec2(16, 3)));
                Assert.True(r.Ok, "a trap on the plateau: " + r);
                int t = Enumerable.Range(0, w.Traps.High).First(w.Traps.IsAlive);
                Enemy(sim, "test_fire_archer", new Vec2(15, -4));
                G.Run(sim, 1);   // into the lookup grid
                w.CatchFireArrow(t, ref w.Traps.items[t], new EventBuffer(64));
                Assert.Equal(rules != Now, w.Traps.items[t].BurnLeft > 0);
            }
        }

        /// <summary>Hits in 12 s by this tower on a husk held 9 m north of it, with a ridge of rock 5 m tall and 2 m deep across the line 3 m out, or none: a flat shot from 4 m up meets it, a lob (4.5 m of arc over 9 m) clears it.</summary>
        int OverRock(string tower, bool ridge)
        {
            var c = G.Content();
            var l = (JObject)c.Limits;
            l["shotFlights"] = G.Flights(c, new JObject { ["arc"] = new JObject { ["arcPerMetre"] = 0, ["arcMaxMetres"] = 0 }, ["rock"] = new JObject { ["arcPerMetre"] = 0.5, ["arcMaxMetres"] = 10 } });
            l["towerShotFromMetres"] = 4; l["unitShotFromMetres"] = 1.2; l["shotAimMetres"] = 1;
            l["rocks"] = new JObject { ["floorMetres"] = 5, ["blockMetres"] = 2, ["ridgeMetres"] = 24, ["peakEveryBlocks"] = 3, ["peakWideBlocks"] = 0, ["peakMinDepthBlocks"] = 2, ["peakMaxDepthBlocks"] = 8, ["peakTallPerWide"] = 0.75, ["peakTall"] = 0.9, ["peakTallPerDepth"] = 0.15, ["peakTallSpread"] = 0.3 };
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 9 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 9000));
            var w = sim.World; var g = w.Grid;
            var h = sim.State.Hearthfire.Pos;
            var p = sim.Apply(new PlaceBuilding(tower, sim.SnapBuilding(h + new Vec2(0, 12), 2), 0));
            Assert.True(p.Ok, p.ToString());
            Assert.True(w.Buildings.TryResolve(p.Id, out int ts));
            var at = w.Buildings.items[ts].Pos + new Vec2(0, 9);
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(0, -10))).Ok);
            if (ridge)
            {
                float y = g.CellCentre(g.CellOf(w.Buildings.items[ts].Pos + new Vec2(0, 3f))).y;
                g.MarkMountain(new[] { new Vec2(at.x - 20, y - 1), new Vec2(at.x + 20, y - 1), new Vec2(at.x + 20, y + 1), new Vec2(at.x - 20, y + 1) });
                w.MarkFlowDirty();
            }
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int e = w.SpawnEnemy(sim.Content.Tables.FindEnemy("husk"), at, -1);
            int hits = 0, fired = 0;
            for (int tick = 0; tick < 20 * 12; tick++)
            {
                if (w.Enemies.TryResolve(e, out int es)) { w.Enemies.hp[es] = w.Enemies.maxHp[es] = 1e6f; w.Enemies.x[es] = at.x; w.Enemies.y[es] = at.y; }
                foreach (var ev in sim.Tick().ToArray()) { if (ev.Type == CoreEvents.Hit && ev.Id == e && ev.Other == p.Id) hits++; if (ev.Type == CoreEvents.ShotFired && ev.Id == p.Id) fired++; }
            }
            output.WriteLine($"{tower}, {(ridge ? "a 5 m ridge across" : "open ground")}: {fired} shots, {hits} hits; sees the spot {w.InSightAt(w.Buildings.items[ts], at)}, flight {w.Tables.FlightOf(w.Buildings.items[ts].Kind)}");
            return hits;
        }

        [Fact]
        public void Lightning_stops_at_rock_and_the_catapult_lobs_over_it()
        {
            Assert.True(OverRock("tesla_tower", false) > 0);
            Assert.Equal(0, OverRock("tesla_tower", true));
            Assert.True(OverRock("catapult", false) > 0);
            Assert.True(OverRock("catapult", true) > 0, "a rock on its lob flies over the ridge");
        }

        /// <summary>
        /// His "automatic for all" (the tesla's lightning went through rock because "arc" had no row): once the content lists shot flights, every
        /// shot a tower fires has its row, so every tower's shot is checked against cliffs and rock. A test on the content it runs on (make
        /// sim-on-live-content runs it on the live one), not a load error: an old record's content, from before a row was added, must still load.
        /// </summary>
        [Fact]
        public void Every_tower_shot_of_the_content_has_its_flight_row()
        {
            var c = G.RealContent();
            if (!(c.Limits["shotFlights"] is JObject flights)) return;   // a content from before rules 113: towers keep their look
            var missing = c.Buildings.Descendants().OfType<JProperty>()
                .Where(p => p.Name == "projectile" && p.Value.Type == JTokenType.String && flights[(string)p.Value!] == null)
                .Select(p => $"{p.Path} \"{p.Value}\"").Distinct().ToList();
            Assert.True(missing.Count == 0, "tower shots with no row in limits.json shotFlights (a flat shot 0 and 0, a lob a big arc): " + string.Join(", ", missing));
        }
    }
}
