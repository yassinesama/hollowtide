using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (ui and design, his first day in the plain game): the day checklist's rows tick from the guided steps' own checks: camps,
    /// towers that cover the road (or say "too_far_from_road"), both towers holding wood, the "tonight" note; after night 1, level_up.
    /// </summary>
    public class DayChecklistTests
    {
        readonly ITestOutputHelper output;
        public DayChecklistTests(ITestOutputHelper o) { output = o; }

        static int Place(Hollowtide.Game.Sim sim, string kind, Vec2 near, int size)
        {
            for (int r = 0; r <= 12; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != r) continue;
                        var at = sim.SnapBuilding(near + new Vec2(dx, dy), size);
                        var c = sim.Check(new PlaceBuilding(kind, at, 0));
                        if (!c.Ok || c.Warning != null) continue;
                        var res = sim.Apply(new PlaceBuilding(kind, at, 0));
                        if (res.Ok) return res.Id;
                    }
            Assert.Fail("no room for " + kind);
            return 0;
        }

        static ChecklistRow Row(Hollowtide.Game.Sim sim, string id) => sim.State.DayChecklist.FirstOrDefault(r => r.Id == id);

        [Fact]
        public void The_first_day_rows_tick_as_the_base_grows_and_level_up_follows_night_1()
        {
            var sim = G.Rich(map: G.Map());
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 5000)).Ok);
            sim.Tick();
            Assert.Equal(new[] { "camps", "towers", "link", "tonight" }, sim.State.DayChecklist.Select(r => r.Id));
            Assert.All(sim.State.DayChecklist, r => Assert.False(r.Done));

            // camps: four by the nearest groves, and a sawmill
            var t = sim.Content.Tables;
            var h = sim.State.Hearthfire.Pos;
            int campSize = (int)t.Buildings[t.FindBuilding("lumber_camp")].Size;
            var woods = sim.Map.Nodes.Where(n => n.Kind == "woods").OrderBy(n => Vec2.Dist(n.Pos, h)).Take(4).ToList();
            foreach (var w in woods) Place(sim, "lumber_camp", w.Pos, campSize);
            Place(sim, "sawmill", h + new Vec2(-10, -8), (int)t.Buildings[t.FindBuilding("sawmill")].Size);
            sim.Tick();
            Assert.True(Row(sim, "camps").Done, "four camps and a sawmill");

            // towers: one far from every road and wall says so; the pair by the fire covers it
            int rift = 0;
            var rp = sim.State.Rifts[rift].Pos;
            var away = h + (h - rp).Normalized * 40f;
            Place(sim, "volley_tower", away, 2);
            sim.Tick();
            output.WriteLine($"towers row with a far volley: done {Row(sim, "towers").Done}, why {Row(sim, "towers").Why}");
            Assert.False(Row(sim, "towers").Done);
            Assert.Equal("too_far_from_road", Row(sim, "towers").Why);
            Place(sim, "volley_tower", h + (rp - h).Normalized * 6f, 2);
            Place(sim, "ballista_mast", h + (rp - h).Normalized * 6f + new Vec2(3, 3), 2);
            sim.Tick();
            Assert.True(Row(sim, "towers").Done);
            Assert.Equal("", Row(sim, "towers").Why);

            // link: both hold wood
            Assert.False(Row(sim, "link").Done);
            Assert.True(sim.Apply(new DebugKeepHoppers("wood")).Ok);
            G.Run(sim, 25);
            Assert.True(Row(sim, "link").Done);
            Assert.False(Row(sim, "tonight").Done);

            var snap = new RenderSnapshot(Caps.Default(false));
            new SnapshotFiller(sim).Fill(snap);
            Assert.Equal(4, snap.ChecklistCount);
            Assert.Equal("towers", snap.ChecklistId[1]);
            Assert.True(snap.ChecklistDone[1]);

            // after night 1: level_up
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            G.Run(sim, 5);
            Assert.Empty(sim.State.DayChecklist);
            for (int g = 0; g < 20 * 600 && sim.State.Clock.Day < 2; g++) sim.Tick();   // the empty night clears, dawn comes
            G.Run(sim, 5);
            output.WriteLine($"day {sim.State.Clock.Day}: rows {string.Join(",", sim.State.DayChecklist.Select(r => r.Id + (r.Done ? "+" : "-")))}");
            Assert.Equal(2, sim.State.Clock.Day);
            Assert.Equal("level_up", Row(sim, "level_up")?.Id);
            Assert.Equal(sim.State.Hearthfire.Level >= 2, Row(sim, "level_up").Done);
        }
    }
}
