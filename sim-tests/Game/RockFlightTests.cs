#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov, rules 122, card towers-rock (his words: "Turret can't see through too. But don't re-tune anything. just make the rule", then "We
    /// have to know the height of a rock. And depending on if it makes sense that it passes, it passes"): every rock tile has its own height
    /// (limits.json "rocks": a low floor, and peaks on the deep part of a ridge, World.RockTops.cs); an arrow passes over a tile only where its
    /// flight is above that tile's top. On flat ground an arrow tower 12 m from a monster held still, a ridge of rock across the line.
    /// </summary>
    public class RockFlightTests
    {
        readonly ITestOutputHelper output;
        public RockFlightTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        static JObject Rocks(float floor, float peakWide, int every = 3, int minDepth = 2) => new JObject
        {
            ["floorMetres"] = floor, ["blockMetres"] = 2, ["ridgeMetres"] = 24, ["peakEveryBlocks"] = every, ["peakWideBlocks"] = peakWide,
            ["peakMinDepthBlocks"] = minDepth, ["peakMaxDepthBlocks"] = 8, ["peakTallPerWide"] = 0.75, ["peakTall"] = 0.9, ["peakTallPerDepth"] = 0.15, ["peakTallSpread"] = 0.3,
        };

        /// <summary>Hits by the tower on the held monster in 6 s. ridgeAt: metres from the tower to the ridge's middle (0: none), ridgeWide its depth along the shot.</summary>
        int Shoot(float ridgeAt, JObject rocks, float ridgeWide = 2f, int rules = World.RulesNow, string name = "")
        {
            var c = G.Content();
            var l = (JObject)c.Limits;
            l["shotFlights"] = new JObject { ["arrow"] = new JObject { ["arcPerMetre"] = 0.2083, ["arcMaxMetres"] = 2.5 } };
            l["towerShotFromMetres"] = 4; l["unitShotFromMetres"] = 1.2; l["shotAimMetres"] = 1; l["rocks"] = rocks;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 9000));
            var w = sim.World; var g = w.Grid;
            var h = sim.State.Hearthfire.Pos;
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 12), 2), 0));
            Assert.True(t.Ok, t.ToString());
            Assert.True(w.Buildings.TryResolve(t.Id, out int ts));
            var tower = w.Buildings.items[ts].Pos;
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(0, -10))).Ok);
            var at = tower + new Vec2(0, 12);
            float top = 0f;
            if (ridgeAt > 0)
            {
                float y = g.CellCentre(g.CellOf(tower + new Vec2(0, ridgeAt))).y;
                g.MarkMountain(new[] { new Vec2(tower.x - 20, y - ridgeWide * 0.5f), new Vec2(tower.x + 20, y - ridgeWide * 0.5f), new Vec2(tower.x + 20, y + ridgeWide * 0.5f), new Vec2(tower.x - 20, y + ridgeWide * 0.5f) });
                w.MarkFlowDirty();
                for (float d = 1; d < 12; d += 0.25f) { int cc = g.CellOf(tower + new Vec2(0, d)); if (g.terrain[cc] == Grid.Mountain) top = System.Math.Max(top, w.RockTop(cc)); }
            }
            G.Run(sim, Ticks * 10);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int e = w.SpawnEnemy(sim.Content.Tables.FindEnemy("husk"), at, -1);
            int hits = 0;
            for (int tick = 0; tick < Ticks * 6; tick++)
            {
                if (w.Enemies.TryResolve(e, out int es)) { w.Enemies.hp[es] = w.Enemies.maxHp[es] = 1e6f; w.Enemies.x[es] = at.x; w.Enemies.y[es] = at.y; }
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.Hit && ev.Id == e && ev.Other == t.Id) hits++;
            }
            bool seen = w.InSightAt(w.Buildings.items[ts], at);
            if (rules >= World.RulesRockTop) Assert.True(seen == (hits > 0), $"InSightAt says {seen}, the tower shot {hits}: the tools and the pick must agree");
            output.WriteLine($"rules {rules}, {name}: ridge {(ridgeAt > 0 ? $"{ridgeWide} m deep, {ridgeAt} m from the tower, highest rock on the line {top:0.0} m" : "none")}: {hits} hits");
            return hits;
        }

        [Fact]
        public void No_ridge_shot_a_low_floor_flown_over_a_peak_stops_it()
        {
            Assert.True(Shoot(0, Rocks(0.5f, 3), name: "open") > 0);
            Assert.True(Shoot(6, Rocks(0.5f, 3), name: "a thin ridge, its 0.5 m floor only") > 0, "the arc is metres above the low floor");
            Assert.Equal(0, Shoot(6, Rocks(0.5f, 3, every: 1, minDepth: 0), ridgeWide: 6, name: "a ridge with a peak on every block"));
            Assert.Equal(0, Shoot(10, Rocks(99f, 0), name: "every tile 99 m"));
            Assert.Equal(0, Shoot(6, Rocks(0.5f, 3), rules: World.RulesRockTop - 1, name: "before"));   // before: rock on flat ground stopped every arrow
        }

        [Fact]
        public void The_flight_passes_over_the_low_floor_close_to_the_monster_only_when_it_is_above_it()
        {
            // 2 m before the monster the arc is about 2.1 m up: over a 0.5 m floor, under a 3 m one
            Assert.True(Shoot(10, Rocks(0.5f, 0), name: "floor 0.5 m by the monster") > 0);
            Assert.Equal(0, Shoot(10, Rocks(3f, 0), name: "floor 3 m by the monster"));
        }

        [Fact]
        public void The_abbeys_rock_has_the_same_peaks_on_every_run_tall_where_the_ridge_is_deep()
        {
            var a = Peaks(); var b = Peaks();
            Assert.Equal(a, b);
            Assert.NotEmpty(a);
            output.WriteLine($"abbey: {a.Length} peaks, {a.Min(p => p.Tall):0.0} to {a.Max(p => p.Tall):0.0} m tall, {a[0].Wide:0.0} m across");
            Assert.All(a, p => Assert.InRange(p.Tall, 4f, 14f));
        }

        static RockPeak[] Peaks()
        {
            var c = G.Content();
            ((JObject)c.Limits)["rocks"] = Rocks(0.5f, 3);
            var map = MapData.FromFile(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c), 1, new SimOptions { IgnoreFog = true });
            return sim.World.RockPeaks.ToArray();
        }
    }
}
