using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The drawn belt from press to line, against a small stand-in game (14 Nov, Yassine's belt reports). sim's HisBuilds
    // suite runs the same BeltGesture against the real sim.
    public class BeltGestureTests
    {
        // One 2 by 2 building, id 1, on tiles (0.5..1.5, 0.5..1.5), with an input on each side; belts on some tiles.
        sealed class Stand : IBeltAnswers
        {
            public HashSet<(float, float)> belts = new HashSet<(float, float)>();
            public bool takenNorth;
            public HashSet<(float, float)> refuse = new HashSet<(float, float)>();
            public float x0 = 0f, y0 = 0f, x1 = 2f, y1 = 2f;   // the building's box
            bool OnBuilding((float x, float y) p) => p.x > x0 && p.x < x1 && p.y > y0 && p.y < y1;
            public bool portsKnown = true;                 // false: the game has not answered the port list yet
            public int anyPort = 3;                        // the port a route to "any free input" (-1) takes
            public HashSet<int> pending = new HashSet<int>();   // ports whose route is not answered yet
            public BeltCheck Check(List<(float x, float y)> points, int pressedOn, int releasedOn)
            {
                var c = new BeltCheck { known = true, ok = true };
                for (int i = 1; i < points.Count; i++)
                {
                    var a = points[i - 1]; var b = points[i];
                    int n = (int)System.Math.Round(System.Math.Abs(b.x - a.x) + System.Math.Abs(b.y - a.y));
                    for (int s = i == 1 ? 0 : 1; s <= n; s++)
                    {
                        float t = n == 0 ? 0f : s / (float)n;
                        var q = ((float)System.Math.Round((a.x + (b.x - a.x) * t) * 2f) / 2f, (float)System.Math.Round((a.y + (b.y - a.y) * t) * 2f) / 2f);
                        bool own = OnBuilding(q) && (pressedOn == 1 && s == 0 && i == 1 || releasedOn == 1 && i == points.Count - 1 && s == n);
                        string st = OnBuilding(q) && !own ? "blocked" : refuse.Contains(q) ? "no_cross" : belts.Contains(q) ? "replace" : "new";
                        if (st == "blocked" || st == "no_cross") c.ok = false;
                        c.tiles.Add((q, st));
                    }
                }
                return c;
            }
            public List<BeltPort> ports;   // set: these instead of the four below
            public int BuildingAt((float x, float y) at) => OnBuilding(at) ? 1 : 0;
            public List<BeltPort> Inputs(int building) => !portsKnown ? new List<BeltPort>() : ports ?? new List<BeltPort>
            {
                new BeltPort { tile = (1.5f, 2.5f), side = 0, taken = takenNorth }, new BeltPort { tile = (2.5f, 1.5f), side = 1 },
                new BeltPort { tile = (0.5f, -0.5f), side = 2 }, new BeltPort { tile = (-0.5f, 0.5f), side = 3 },
            };
            public List<BeltPort> Outputs(int building) => Inputs(building);
            public bool RouteIn((float x, float y) from, int building, int port, List<(float x, float y)> into, out string why)
            {
                why = null;
                if (pending.Contains(port)) { why = "unchecked"; return false; }
                var all = ports ?? Inputs(building);
                var p = all[port < 0 ? anyPort : port].tile;
                // One bend, the side that does not cross the building.
                var mid = OnBuilding((p.x, from.y)) ? (from.x, p.y) : (p.x, from.y);
                into.Add(from); into.Add(mid); into.Add(p); return true;
            }
            public bool RouteOut(int building, (float x, float y) to, int port, List<(float x, float y)> into, out string why) { why = null; into.Add((1.5f, 0.5f)); into.Add((1.5f, -0.5f)); return true; }
            public bool RouteBelt(int a, int b, int o, int i, List<(float x, float y)> into, out string why) { why = "unchecked"; return false; }
            public bool RoutePoints((float x, float y) a, (float x, float y) b, List<(float x, float y)> into, out string why) { why = null; into.Add(a); into.Add((b.x, a.y)); into.Add(b); return true; }
            public bool BeltOn((float x, float y) t) => belts.Contains(t);
            public List<(float x, float y)> towers = new List<(float x, float y)>();
            public bool Near((float x, float y) at, float metres)
            {
                // The building's box, the towers (one tile each) and the belts.
                float bx = System.Math.Max(0f, System.Math.Max(0f - at.x, at.x - 2f)), by = System.Math.Max(0f, System.Math.Max(0f - at.y, at.y - 2f));
                if (bx <= metres && by <= metres) return true;
                foreach (var t in towers) if (System.Math.Abs(t.x - at.x) <= metres && System.Math.Abs(t.y - at.y) <= metres) return true;
                foreach (var b in belts) if (System.Math.Abs(b.Item1 - at.x) <= metres && System.Math.Abs(b.Item2 - at.y) <= metres) return true;
                return false;
            }
        }

        [Fact]
        public void Out_of_a_building_one_tile_then_a_turn_is_an_L()
        {
            // His unloader: pressed on its tile (0.5,0.5), one tile down out of it, then west three tiles.
            var game = new Stand();
            var g = new BeltGesture(1f, game);
            g.Press((0.5f, 0.5f), 1);
            g.Move((0.5f, -0.5f), 0); g.Move((-0.5f, -0.5f), 0); g.Move((-1.5f, -0.5f), 0); g.Move((-2.5f, -0.5f), 0);
            var line = g.Line();
            Assert.Equal(new List<(float, float)> { (0.5f, 0.5f), (0.5f, -0.5f), (-2.5f, -0.5f) }, line.points);
            Assert.Equal(1, line.pressedOn);
        }

        [Fact]
        public void Let_go_on_a_belt_one_turn_away_goes_into_it()
        {
            var game = new Stand();
            game.belts.Add((-0.5f, -1.5f));
            var g = new BeltGesture(1f, game);
            g.Press((-3.5f, -0.5f), 0);
            g.Move((-2.5f, -0.5f), 0); g.Move((-1.5f, -0.5f), 0); g.Move((-0.5f, -0.5f), 0); g.Move((-0.5f, -1.5f), 0);
            var line = g.Line();
            Assert.Equal((-0.5f, -1.5f), line.points[line.points.Count - 1]);
        }

        [Fact]
        public void The_entry_follows_the_cursor_round_the_building()
        {
            var game = new Stand();
            var g = new BeltGesture(1f, game);
            g.Press((-4.5f, 4.5f), 0);
            g.Move((-3.5f, 4.5f), 0);
            var seen = new List<int>();
            foreach (var at in new[] { (1.5f, 1.9f), (1.9f, 1.5f), (0.5f, 0.1f), (0.1f, 0.5f) })
            {
                g.Move(at, 1);
                seen.Add(g.Line().inPort);
            }
            Assert.Equal(new List<int> { 0, 1, 2, 3 }, seen);
            // A taken input is skipped.
            game.takenNorth = true;
            g.Move((1.5f, 1.9f), 1);
            Assert.NotEqual(0, g.Line().inPort);
        }

        [Fact]
        public void A_stair_of_one_tile_steps_beside_towers_keeps_every_step()
        {
            // 14 Nov, his canyon turrets: a column of towers at x 30.5, he zigzags beside them one tile at a time.
            var game = new Stand();
            for (int y = 0; y < 8; y++) game.towers.Add((30.5f, 20.5f + y));
            var g = new BeltGesture(1f, game);
            g.Press((28.5f, 20.5f), 0);
            var path = new[] { (28.5f, 21.5f), (29.5f, 21.5f), (29.5f, 22.5f), (28.5f, 22.5f), (28.5f, 23.5f), (29.5f, 23.5f) };
            foreach (var p in path) g.Move(p, 0);
            var line = g.Line();
            Assert.Equal(new List<(float, float)> { (28.5f, 20.5f), (28.5f, 21.5f), (29.5f, 21.5f), (29.5f, 22.5f), (28.5f, 22.5f), (28.5f, 23.5f), (29.5f, 23.5f) }, line.points);
        }

        [Fact]
        public void A_long_drag_in_open_ground_with_a_hand_wobble_stays_straight()
        {
            var game = new Stand();
            var g = new BeltGesture(1f, game);
            g.Press((-40.5f, 40.5f), 0);
            for (int x = 1; x <= 10; x++) g.Move((-40.5f + x, x == 5 || x == 6 ? 41.5f : 40.5f), 0);
            Assert.Equal(new List<(float, float)> { (-40.5f, 40.5f), (-30.5f, 40.5f) }, g.Line().points);
        }

        [Fact]
        public void Resting_on_the_side_tile_locks_a_one_tile_turn_in_open_ground()
        {
            var g = new BeltGesture(1f, new Stand());
            g.Press((-40.5f, 40.5f), 0);
            g.Move((-39.5f, 40.5f), 0); g.Move((-38.5f, 40.5f), 0);
            g.Move((-38.5f, 41.5f), 0, rested: true);
            g.Move((-37.5f, 41.5f), 0);
            Assert.Equal(new List<(float, float)> { (-40.5f, 40.5f), (-38.5f, 40.5f), (-38.5f, 41.5f), (-37.5f, 41.5f) }, g.Line().points);
        }

        [Fact]
        public void A_mended_line_never_lays_over_a_refused_tile()
        {
            // 14 Nov, case 21: the head of his belt refused (no_cross) and the reroute ran straight back through it.
            var game = new Stand();
            game.refuse.Add((-7.5f, 5.5f));
            var g = new BeltGesture(1f, game);
            g.Press((-10.5f, 5.5f), 0);
            for (int x = 1; x <= 5; x++) g.Move((-10.5f + x, 5.5f), 0);
            var line = g.Line();
            Assert.Equal(new List<(float, float)> { (-10.5f, 5.5f), (-8.5f, 5.5f) }, line.points);
            Assert.Equal("no_cross", line.refusal);
            Assert.Equal((-7.5f, 5.5f), g.StoppedBefore.Value);
        }

        [Fact]
        public void Let_go_on_a_building_with_eleven_ports_enters_by_the_free_one_nearest_the_pointer()
        {
            // 14 Nov, case 5: the Hearthfire lists 11 ports, two south ones taken; one press, let go near each side.
            var game = new Stand();
            game.ports = new List<BeltPort>
            {
                new BeltPort { tile = (0.5f, -0.5f), side = 2, taken = true },  new BeltPort { tile = (0.5f, 2.5f), side = 0 },
                new BeltPort { tile = (1.5f, 2.5f), side = 0 },                 new BeltPort { tile = (2.5f, 0.5f), side = 1 },
                new BeltPort { tile = (2.5f, 1.5f), side = 1 },                 new BeltPort { tile = (1.5f, -0.5f), side = 2, taken = true },
                new BeltPort { tile = (-0.5f, 0.5f), side = 3 },                new BeltPort { tile = (-0.5f, 1.5f), side = 3 },
                new BeltPort { tile = (3.5f, 0.5f), side = 1 },                 new BeltPort { tile = (0.5f, 3.5f), side = 0 },
                new BeltPort { tile = (1.5f, -1.5f), side = 2 },
            };
            var wanted = new[] { ((1.5f, 1.9f), 2), ((1.9f, 0.5f), 3), ((0.5f, 0.1f), 6), ((0.1f, 1.5f), 7) };
            foreach (var (at, port) in wanted)
            {
                var g = new BeltGesture(1f, game);
                g.Press((-6.5f, 4.5f), 0);
                for (int x = 1; x <= 5; x++) g.Move((-6.5f + x, 4.5f), 0);
                g.Move(at, 1);
                var line = g.Line();
                Assert.Equal(port, line.inPort);
                Assert.False(game.ports[line.inPort].taken);
                Assert.Equal(game.ports[port].tile, line.points[line.points.Count - 1]);
                Assert.Equal(1, line.releasedOn);
            }
        }

        [Fact]
        public void The_entry_is_the_free_port_nearest_the_pointer_even_while_its_route_is_pending()
        {
            // 14 Nov, case 5 on the 18:35 build: the Hearthfire (4 by 4, centre (0,-48)) lists 16 ports, 0 S and 5 S taken. The
            // pointer at (0,-46.5): free port 12 N at (-0.5,-45.5) is 1.1 away, port 8 W at (-2.5,-47.5) 2.7. Over the building
            // the port list came late, so the first route went to "any" (port 8); then port 12's route was still pending.
            var game = new Stand { x0 = -2f, y0 = -50f, x1 = 2f, y1 = -46f, portsKnown = false, anyPort = 8 };
            game.ports = new List<BeltPort>();
            for (int i = 0; i < 16; i++) game.ports.Add(new BeltPort { tile = (9.5f, 9.5f), side = 0 });
            game.ports[0] = new BeltPort { tile = (-0.5f, -50.5f), side = 2, taken = true };
            game.ports[5] = new BeltPort { tile = (0.5f, -50.5f), side = 2, taken = true };
            game.ports[8] = new BeltPort { tile = (-2.5f, -47.5f), side = 3 };
            game.ports[12] = new BeltPort { tile = (-0.5f, -45.5f), side = 0 };
            var g = new BeltGesture(1f, game);
            g.Press((-12.5f, -47.5f), 0);
            for (int x = 1; x <= 10; x++) g.Move((-12.5f + x, -47.5f), 0);   // along y -47.5: his path ends on port 8's tile
            g.Move((0f, -46.5f), 1);
            var first = g.Line();
            Assert.Equal(-1, first.inPort);                                    // no port list yet: "any", the game picks 8
            game.portsKnown = true; game.pending.Add(12);
            var line = g.Line();
            Assert.Equal(12, line.inPort);
            Assert.Equal((-0.5f, -45.5f), line.points[line.points.Count - 1]);
            game.pending.Clear();
            Assert.Equal((-0.5f, -45.5f), g.Line().points[g.Line().points.Count - 1]);
        }

        [Fact]
        public void A_long_straight_drag_beside_buildings_keeps_straight_when_the_hand_drifts_half_a_tile()
        {
            // 14 Nov, case 26 (tick 6130): south along x 9.5 from y 43.5 beside buildings, the hand drifting to x 8.95 (the tile
            // edge is 9.0) for y 35.5 to 32.5 and 30.5 to 29.5. Sent before: four 1 tile jogs. Wanted: one straight leg.
            var game = new Stand();
            for (float y = 29.5f; y <= 43.5f; y += 1f) game.towers.Add((11.5f, y));
            var g = new BeltGesture(1f, game);
            g.Press((9.5f, 43.5f), 0);
            for (float y = 42.5f; y >= 29.5f; y -= 1f)
            {
                bool drift = (y <= 35.5f && y >= 32.5f) || y <= 30.5f;
                g.Move((drift ? 8.95f : 9.4f, y), 0);
            }
            Assert.Equal(new List<(float, float)> { (9.5f, 43.5f), (9.5f, 29.5f) }, g.Line().points);
            // The same drag with the pointer really a tile over (x 8.5) keeps the steps, as a stair beside the towers.
            var stair = new BeltGesture(1f, game);
            stair.Press((9.5f, 43.5f), 0);
            for (float y = 42.5f; y >= 39.5f; y -= 1f) stair.Move((9.5f, y), 0);
            stair.Move((8.5f, 39.5f), 0); stair.Move((8.5f, 38.5f), 0); stair.Move((8.5f, 37.5f), 0);
            Assert.Equal(new List<(float, float)> { (9.5f, 43.5f), (9.5f, 39.5f), (8.5f, 39.5f), (8.5f, 37.5f) }, stair.Line().points);
        }

        [Fact]
        public void A_line_never_runs_over_itself()
        {
            var g = new BeltGesture(1f, new Stand());
            Assert.True(g.Revisits(new List<(float, float)> { (0.5f, 0.5f), (3.5f, 0.5f), (0.5f, 0.5f) }));
            Assert.False(g.Revisits(new List<(float, float)> { (0.5f, 0.5f), (3.5f, 0.5f), (3.5f, 2.5f) }));
        }
    }
}
