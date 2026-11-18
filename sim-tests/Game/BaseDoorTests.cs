using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>18 Nov, rules 36 (Yassine: the base has doors): a belt links to the base only on a door tile; one drawn onto a wall tile is refused no_door.</summary>
    public class BaseDoorTests
    {
        [Fact]
        public void A_belt_links_to_the_base_only_on_its_doors()
        {
            var c = G.Content();
            foreach (var row in c.Buildings.Properties())
                if (row.Value is JObject r && (string)r["kind"] == "hearthfire") r["doorTiles"] = new JArray(0, 2, 4);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 3 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 900)).Ok);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(sim.State.Hearthfire.Id, out int hs));
            ref readonly Building h = ref w.Buildings.items[hs];
            var g = w.Grid;
            int x0 = g.CellX(h.Pos.x - h.Half + 0.01f), y1 = g.CellY(h.Pos.y + h.Half - 0.01f);
            Vec2 Tile(int x, int y) => g.CellCentre(y * g.Width + x);
            // Down from the north onto the north side's tile 1 (a wall tile), then tile 2 (a door).
            var wall = new PlaceBelt(new List<Vec2> { Tile(x0 + 1, y1 + 4), Tile(x0 + 1, y1) });
            Assert.Equal(Reasons.NoDoor, sim.Check(wall).Reason);
            Assert.Equal(Reasons.NoDoor, sim.Check(new PlaceBelt(new List<Vec2> { Tile(x0 + 1, y1 + 4), Tile(x0 + 1, y1 + 1) })).Reason);   // one short of the wall, head on (world's 19:46 pass)
            var door = sim.Apply(new PlaceBelt(new List<Vec2> { Tile(x0 + 2, y1 + 4), Tile(x0 + 2, y1) }));
            Assert.True(door.Ok, door.ToString());
            G.Run(sim, 20 * 3);
            Assert.True(w.Buildings.items[hs].BeltsIn > 0);
            // The planner's road (the bots, the guided bench): it ends on a door, never on a wall tile (content's bench, seeds 8 and 9).
            for (int x = x0 - 6; x <= x0 + 10; x += 2)
            {
                var route = w.RouteBeltPoints(Tile(x, y1 + 7), h.Pos, out string why);
                if (route == null) continue;
                Assert.True(sim.Check(new PlaceBelt(route)).Reason != Reasons.NoDoor, $"from {x}: {string.Join(" ", route)}");
            }
            var doors = new List<(Vec2, int)>();
            w.Doors(hs, doors);
            Assert.Equal(12, doors.Count);                                                      // 3 a side
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.Equal(12, s.DoorCount);
        }
    }
}
