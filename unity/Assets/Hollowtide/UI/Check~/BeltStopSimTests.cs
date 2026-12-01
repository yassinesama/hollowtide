using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.UI.Check
{
    // The "Stops before" hint on the real sim, through the same BeltGesture the mouse runs, on today's content (16 Nov: it went red
    // only in world's smoke once; this runs in make ui-check).
    public class BeltStopSimTests
    {
        readonly ITestOutputHelper output;
        public BeltStopSimTests(ITestOutputHelper output) { this.output = output; }

        static string Repo
        {
            get
            {
                var d = new DirectoryInfo(System.AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
                return d.FullName;
            }
        }

        // BeltGesture's questions answered by the sim directly, as the bridge does through RealSim.
        internal sealed class SimAnswers : IBeltAnswers
        {
            readonly Hollowtide.Game.Sim sim;
            public SimAnswers(Hollowtide.Game.Sim sim) { this.sim = sim; }
            static Vec2 V((float x, float y) p) => new Vec2(p.x, p.y);
            public readonly List<string> asked = new List<string>();

            public BeltCheck Check(List<(float x, float y)> points, int pressedOn, int releasedOn)
            {
                var r = sim.Check(new PlaceBelt(points.Select(V).ToList()) { PressedOn = pressedOn, ReleasedOn = releasedOn });
                var c = new BeltCheck { known = true, ok = r.Ok, reason = r.Reason };
                if (r.LineTiles != null) foreach (var t in r.LineTiles) c.tiles.Add(((t.Pos.x, t.Pos.y), t.Status));
                var one = r.RefusedAt ?? r.CrossAt;
                if (one.HasValue) c.at = (one.Value.x, one.Value.y);
                if (r.Points != null) c.laid = r.Points.Select(p => (p.x, p.y)).ToList();
                asked.Add($"{(r.Ok ? "ok" : "no " + r.Reason)}: {string.Join(" ", points.Select(p => $"({p.x},{p.y})"))}");
                return c;
            }
            List<BeltPort> Ports(List<World.BeltPort> ports) => ports.Select(p => new BeltPort { tile = (p.Tile.x, p.Tile.y), side = p.Side, taken = p.Taken }).ToList();
            public List<BeltPort> Inputs(int building) => Ports(sim.Inputs(building));
            public List<BeltPort> Outputs(int building) => Ports(sim.Outputs(building));
            static bool Route(Hollowtide.Game.Sim.BeltRoute r, List<(float x, float y)> into, out string why)
            {
                into.Clear(); why = r.Reason;
                if (r.Points != null) foreach (var p in r.Points) into.Add((p.x, p.y));
                return r.Ok;
            }
            public bool RouteIn((float x, float y) from, int building, int port, List<(float x, float y)> into, out string why) => Route(sim.RouteIn(V(from), building, port), into, out why);
            public bool RouteOut(int building, (float x, float y) to, int port, List<(float x, float y)> into, out string why) => Route(sim.RouteOut(building, V(to), port), into, out why);
            public bool RouteBelt(int a, int b, int o, int i, List<(float x, float y)> into, out string why) => Route(sim.RouteBelt(a, b, o, i), into, out why);
            public bool RoutePoints((float x, float y) a, (float x, float y) b, List<(float x, float y)> into, out string why)
            {
                var r = sim.RouteBeltPoints(V(a), V(b));
                into.Clear(); why = r.Reason;
                if (r.Points != null) foreach (var p in r.Points) into.Add((p.x, p.y));
                return r.Ok;
            }
            public int BuildingAt((float x, float y) at)
            {
                int cell = sim.World.Grid.CellOf(V(at));
                if (cell < 0) return 0;
                int slot = sim.World.BuildingOn(cell);
                return slot >= 0 ? sim.World.Buildings.Items[slot].Id : 0;
            }
            public bool BeltOn((float x, float y) at)
            {
                int cell = sim.World.Grid.CellOf(V(at));
                return cell >= 0 && sim.World.TileOut(cell) >= 0;
            }
            public bool Near((float x, float y) at, float metres)
            {
                for (float dx = -metres; dx <= metres + 0.01f; dx += 1f)
                    for (float dy = -metres; dy <= metres + 0.01f; dy += 1f)
                    {
                        int cell = sim.World.Grid.CellOf(new Vec2(at.x + dx, at.y + dy));
                        if (cell >= 0 && !sim.World.TileEmpty(cell)) return true;
                    }
                return false;
            }
        }

        // Drags a line the way PlacementTool feeds BeltGesture: pressed on the snapped tile, then every half tile along the stops.
        static BeltLine Drag(BeltGesture g, SimAnswers answers, List<(float x, float y)> stops, int pressedOn)
        {
            g.Press(stops[0], pressedOn);
            for (int i = 1; i < stops.Count; i++)
            {
                var a = stops[i - 1]; var b = stops[i];
                float len = System.Math.Abs(b.x - a.x) + System.Math.Abs(b.y - a.y);
                int n = System.Math.Max(1, (int)System.Math.Ceiling(len * 2f));
                for (int s = 1; s <= n; s++)
                {
                    var q = (a.x + (b.x - a.x) * s / n, a.y + (b.y - a.y) * s / n);
                    g.Move(q, answers.BuildingAt(q));
                }
            }
            return g.Line();
        }

        // His case 21 (14 Nov) rebuilt on today's content and map (16 Nov, Yassine: "forget the old games"): a belt running west, a
        // tower in the corner beside its head, and a new drag along its row into the head, then a stair north.
        [Fact]
        public void A_drag_over_the_head_of_a_line_takes_that_tile_over()
        {
            var sim = ForkGhostSimTests.Rich();
            sim.Apply(new DebugBuildRadius(0));
            // A row of open ground near the fire where the old line and the whole drag fit (trees and rocks move with content).
            float Y = float.NaN;
            foreach (float y in new[] { 6.5f, -6.5f, 8.5f, -8.5f, 4.5f, -4.5f, 10.5f, -10.5f })
            {
                var free = new List<Vec2> { new Vec2(2.5f, y), new Vec2(-13.5f, y) };
                var stair = new List<Vec2> { new Vec2(-3.5f, y + 1), new Vec2(-5.5f, y + 1), new Vec2(-5.5f, y + 3), new Vec2(-6.5f, y + 3), new Vec2(-6.5f, y + 6) };
                if (sim.Check(new PlaceBelt(free)).Ok && sim.Check(new PlaceBelt(stair)).Ok) { Y = y; break; }
            }
            Assert.False(float.IsNaN(Y), "no open row near the main base on first.json");
            output.WriteLine("row y " + Y);
            var old = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-3.5f, Y), new Vec2(-13.5f, Y) }) { PressedOn = 0, ReleasedOn = 0 });
            Assert.True(old.Ok, "the old line: " + old.Reason);
            // A tower in the corner beside the head (2 by 2 on x -3 to -1, one tile up): no way round on that side.
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-2f, Y + 1.5f), 0));
            output.WriteLine("tower: " + (tower.Ok ? "ok" : tower.Reason));
            string Old() => string.Join(";", sim.State.BeltTiles.Where(t => System.Math.Abs(t.Pos.y - Y) < 0.01f && t.Pos.x <= -3f && !t.Bridge).OrderBy(t => t.Pos.x).Select(t => $"{t.Pos.x},{t.FromSide},{t.ToSide}"));
            string before = Old();

            var answers = new SimAnswers(sim);
            var g = new BeltGesture(1f, answers);
            var line = Drag(g, answers, new List<(float x, float y)> { (2.5f, Y), (-3.5f, Y), (-3.5f, Y + 1), (-5.5f, Y + 1), (-5.5f, Y + 3), (-6.5f, Y + 3), (-6.5f, Y + 6) }, 0);
            foreach (var x in answers.asked.Skip(System.Math.Max(0, answers.asked.Count - 4))) output.WriteLine(x);
            output.WriteLine($"line: {line.how}, refusal {line.refusal}, points {string.Join(" ", line.points.Select(p => $"({p.x},{p.y})"))}; stopped before {g.StoppedBefore}");

            // 16 Nov, Yassine's takeover rule: a new line drawn over belt tiles takes them over in its own direction, and lines
            // never join by themselves. His drawn path is accepted; the head of the old line is the one tile it takes over.
            var drawn = sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(2.5f, Y), new Vec2(-3.5f, Y), new Vec2(-3.5f, Y + 1), new Vec2(-5.5f, Y + 1), new Vec2(-5.5f, Y + 3), new Vec2(-6.5f, Y + 3), new Vec2(-6.5f, Y + 6) }) { PressedOn = 0, ReleasedOn = 0 });
            output.WriteLine("drawn: " + drawn.Reason + " " + string.Join(" ", (drawn.LineTiles ?? new List<Hollowtide.Game.LineTile>()).Select(x => $"({x.Pos.x},{x.Pos.y}) {x.Status}")));
            Assert.True(drawn.Ok, "refused: " + drawn.Reason);
            Assert.DoesNotContain(drawn.LineTiles, x => x.Status == "join");
            var taken = drawn.LineTiles.Where(x => x.Status == "replace").ToList();
            Assert.Single(taken);
            Assert.True(System.Math.Abs(taken[0].Pos.x + 3.5f) < 0.01f && System.Math.Abs(taken[0].Pos.y - Y) < 0.01f, "takes over " + taken[0].Pos);
            // The gesture follows his drag (no stop: nothing is refused), the line sent is accepted, and the rest of the old
            // line keeps its tiles and ways.
            Assert.False(g.StoppedBefore.HasValue);
            Assert.True(sim.Apply(new PlaceBelt(line.points.Select(q => new Vec2(q.x, q.y)).ToList()) { PressedOn = 0, ReleasedOn = 0 }).Ok, "the line sent is refused");
            Assert.Equal(before.Split(';').Where(x => !x.StartsWith("-3.5,")), Old().Split(';').Where(x => !x.StartsWith("-3.5,")));
        }
    }
}
