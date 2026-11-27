#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;
using static Hollowtide.Sim.Tests.Game.GarrisonTests;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-331, for the drawing of his barracks (counted on the wall by day, out at dusk, running at night, home at dawn): the picture gives, for
    /// every barracks and not only the selected card, each garrison entry's unit kind and count inside, its door open while a soldier goes
    /// through, its bell ringing while its soldiers fight; and for every unit the barracks it belongs to, 0 for any other unit. Read only.
    /// </summary>
    public class GarrisonPictureTests
    {
        readonly ITestOutputHelper output;
        public GarrisonPictureTests(ITestOutputHelper o) { output = o; }

        static RenderSnapshot Picture(Hollowtide.Game.Sim sim)
        {
            var snap = new RenderSnapshot(Caps.Default(false));
            new SnapshotFiller(sim).Fill(snap);
            return snap;
        }

        static int Slot(RenderSnapshot s, int buildingId) => Enumerable.Range(0, s.BuildingCount).Single(i => s.BuildingId[i] == buildingId);

        static int[] Entries(RenderSnapshot s, int bc, int[] field) => Enumerable.Range(0, RenderSnapshot.MaxGarrison).Select(e => field[bc * RenderSnapshot.MaxGarrison + e]).ToArray();

        /// <summary>The unit slots the picture marks as this barracks' soldiers.</summary>
        static List<int> Marked(RenderSnapshot s, int buildingId) => Enumerable.Range(0, s.Units.High).Where(i => s.Units.Alive[i] && s.UnitBarracks[i] == buildingId).ToList();

        [Fact]
        public void The_picture_carries_every_barracks_garrison_its_door_its_bell_and_each_soldiers_barracks()
        {
            var sim = GarrisonTests.Game(2);
            var (x, y) = GarrisonNightTests.OpenSpot(sim);
            int id = Barracks(sim, x, y);
            Assert.True(Want(sim, id, "warrior", 3).Ok);
            Assert.True(Want(sim, id, "archer", 0).Ok);
            for (int t = 0; t < 20 * 11 * 3 + 40; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            var t0 = sim.Content.Tables;
            int warrior = t0.FindUnit("warrior"), archer = t0.FindUnit("archer");
            Assert.True(sim.World.Buildings.TryResolve(id, out int bs));
            var door = sim.World.Buildings.items[bs].Rally;
            Assert.True(sim.Apply(new DebugSpawnUnit("warrior", door + new Vec2(6, 0), 1)).Ok);   // an ordinary unit: barracks 0

            // By day: all three inside, counted per entry in the list's order; door shut, bell still; no soldier on the map.
            var day = Picture(sim);
            int bc = Slot(day, id);
            var units = Entries(day, bc, day.BuildingGarrisonUnit);
            output.WriteLine($"by day: units {string.Join(",", units)}, inside {string.Join(",", Entries(day, bc, day.BuildingGarrisonInside))}");
            Assert.Equal(warrior, units[0]);
            Assert.Equal(archer, units[1]);
            Assert.Equal(3, day.BuildingGarrisonInside[bc * RenderSnapshot.MaxGarrison]);
            Assert.Equal(0, day.BuildingGarrisonInside[bc * RenderSnapshot.MaxGarrison + 1]);
            Assert.False(day.BuildingDoorOpen[bc]);
            Assert.False(day.BuildingBellRinging[bc]);
            Assert.Empty(Marked(day, id));
            int ordinary = Enumerable.Range(0, day.Units.High).Single(i => day.Units.Alive[i]);
            Assert.Equal(0, day.UnitBarracks[ordinary]);
            // Any other building: no entries.
            int other = Enumerable.Range(0, day.BuildingCount).First(i => i != bc && !sim.Content.Tables.Buildings[day.BuildingKind[i]].Garrison);
            Assert.All(Entries(day, other, day.BuildingGarrisonUnit), u => Assert.Equal(-1, u));

            // Dusk: they come out at the door; the door stands open, the three are marked as its soldiers, none inside.
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            var dusk = Picture(sim);
            Assert.True(dusk.BuildingDoorOpen[bc]);
            Assert.Equal(3, Marked(dusk, id).Count);
            Assert.Equal(0, dusk.BuildingGarrisonInside[bc * RenderSnapshot.MaxGarrison]);
            Assert.Equal(0, dusk.UnitBarracks[ordinary]);
            G.Run(sim, 20 * 6);   // strolling: the door shut again, no bell (nothing to fight)
            var stroll = Picture(sim);
            Assert.False(stroll.BuildingDoorOpen[bc]);
            Assert.False(stroll.BuildingBellRinging[bc]);

            // Night, a monster in the ring: they go for it and the bell rings.
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", door + new Vec2(0, 8), 1, 1f)).Ok);
            var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) { e.hp[s] = e.maxHp[s] = 1e7f; e.freezeLeft[s] = 1e6f; }
            G.Run(sim, 4);
            var night = Picture(sim);
            output.WriteLine($"night: bell {night.BuildingBellRinging[bc]}, door {night.BuildingDoorOpen[bc]}, soldiers {Marked(night, id).Count}");
            Assert.True(night.BuildingBellRinging[bc]);

            // Dawn: the bell stops; they walk home, the door opens as they go in, and shuts with all three inside.
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            bool opened = false;
            for (int t = 0; t < 20 * 15; t++)
            {
                sim.Tick();
                var p = Picture(sim);
                Assert.False(p.BuildingBellRinging[bc]);
                opened |= p.BuildingDoorOpen[bc];
            }
            var home = Picture(sim);
            Assert.True(opened);
            Assert.False(home.BuildingDoorOpen[bc]);
            Assert.Empty(Marked(home, id));
            Assert.Equal(3, home.BuildingGarrisonInside[bc * RenderSnapshot.MaxGarrison]);
        }
    }
}
