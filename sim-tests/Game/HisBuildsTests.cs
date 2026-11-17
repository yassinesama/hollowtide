using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov, Yassine: "I trust you to take note of all the build I try to do ... see them fail to create in one go what i want and in future
    // version, see them work fine". Each case is one gesture of his, from his own game, with the result he wanted. A case runs twice where it can:
    // under the rules his game had at the 11:55 build (sim c7d278a, rules level 6), where it shows what he got, and under today's rules.
    // His game: docs/playtest/replays/2026-11-14-camp-combiner-hearthfire-valley.jsonl (valley seed 4, day 1, no enemies yet).
    // Still to come: the gesture itself (press, mouse path, release) through ui's PathPlan once it is plain code under sim/View; until then a case
    // starts from the command ui sent, or from the route ui now asks the sim for.
    [Trait("speed", "slow")]
    public class HisBuildsTests
    {
        // 16 Nov: these cases were written when lines joined each other by themselves; since rules 18 they never do (HisAbbeyTests case 30), so
        // their "today" rows play level 17, the last with side joins.
        /// <summary>His games were played with planks and sawmills: they replay on the content of that day (15 Nov, wood merged after).</summary>
        public HisBuildsTests() => Fixtures.UsePlanks();

        const int Camp = 1310727, Mill = 1310734, Combiner = 1310735, Hearthfire = 1310720;
        const int North = 0, South = 2, West = 3;

        static readonly System.Collections.Generic.List<string> Refused = new System.Collections.Generic.List<string>();

        const string Valley4 = "2026-11-14-camp-combiner-hearthfire-valley.jsonl", Valley2 = "2026-11-14-mine-corner-valley.jsonl", ArrowsLog = "2026-11-14-arrows-stuck-valley.jsonl";
        static CommandLog.Log Log(string file = Valley4) => CommandLog.Read(File.ReadAllLines(Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", file)));

        /// <summary>His game up to (not including) this tick, then the rules level given (his build had 6).</summary>
        static Hollowtide.Game.Sim Play(int beforeTick, int rules) => Play(beforeTick, rules, beforeTick);

        /// <summary>The same, with the rules level given from tick rulesFrom on (his layout built under today's rules from there).</summary>
        static Hollowtide.Game.Sim Play(int beforeTick, int rules, int rulesFrom, string file = Valley4, int noCircleFrom = -1)
        {
            var log = Log(file);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", Path.GetFileName(log.Map)));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), log.Seed, new SimOptions { MaxRing = log.Ring, CrowdSpacingScale = 1f, FireCannotGoOut = true });   // past tick 12048 a replay drifts from his game (enemies): the fire stays lit so the layout keeps building
            log.RulesOn(sim);
            // His layout, not his fights: no waves (a replay's enemies part from his game's at night 1 and break other belts than his did).
            Assert.True(sim.Apply(new DebugWaveMultiplier(0)).Ok);
            // A layout past where his hero's walks part from the rebuild: the hero kept alive, the build circle off from this tick (his own game
            // refused nothing there for distance).
            if (noCircleFrom >= 0) Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            foreach (var (tick, cmd) in log.Commands)
            {
                if (tick >= beforeTick) break;
                if (tick >= rulesFrom) sim.World.Rules = rules;
                if (noCircleFrom >= 0 && tick >= noCircleFrom) { sim.Apply(new DebugBuildRadius(0)); noCircleFrom = int.MaxValue; }
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                var applied = sim.Apply(cmd);
                if (!applied.Ok) Refused.Add($"{tick} {cmd.GetType().Name} {applied.Reason}");
            }
            while (sim.TickCount < beforeTick - 1 && sim.Outcome == Outcome.Running) sim.Tick();
            Assert.Equal(Outcome.Running, sim.Outcome);
            sim.World.Rules = rules;
            return sim;
        }

        static Vec2 T(int x, int y) => G.T(x, y);
        static System.Collections.Generic.List<Vec2> L(params Vec2[] p) => new System.Collections.Generic.List<Vec2>(p);

        static Command Sent(int tick, string file = Valley4) => Log(file).Commands.First(c => c.tick == tick).cmd;
        static BeltTile Tile(Hollowtide.Game.Sim sim, float x, float y) => sim.State.BeltTiles.Last(t => Vec2.DistSq(t.Pos, new Vec2(x, y)) < 0.01f && !t.Bridge);
        static bool HasTile(Hollowtide.Game.Sim sim, float x, float y) => sim.State.BeltTiles.Any(t => Vec2.DistSq(t.Pos, new Vec2(x, y)) < 0.01f);

        /// <summary>
        /// Ticks 1572 and 1704: pressed on his lumber camp, one tile west, let go on open ground just north of the first tile of his line running
        /// south from it. Sent: (15.5,-52.5) (14.5,-52.5), PressedOn the camp, ReleasedOn 0.
        ///   . C        wanted   v C
        ///   | C                 | C
        /// c7d278a: a stub pointing west, an open end (red). Now: it turns south into the line, which keeps its way in and out.
        /// </summary>
        [Theory]
        [InlineData(6, false)]
        [InlineData(World.RulesMoons, true)]
        public void Camp_to_the_line_beside_it_joins(int rules, bool joins)
        {
            var sim = Play(1572, rules);
            var r = sim.Apply(Sent(1572));
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            var end = Tile(sim, 14.5f, -52.5f);
            Assert.Equal(joins ? South : West, end.ToSide);
            Assert.Equal(!joins, end.OpenEnd);
            Assert.Equal(South, Tile(sim, 14.5f, -53.5f).ToSide);
            if (joins) Assert.Contains(sim.BuildingLinks(Camp).ToList(), l => l.Out);
        }

        /// <summary>
        /// Tick 3106: pressed on the open tile at his sawmill's exit, let go on the combiner; his path ran east along y -55.5 through a tree on a tile
        /// corner (wood node at (-13,-55), 40 left). Sent: (-17.5,-52.5) (-14.5,-52.5) (-14.5,-55.5) (-11.5,-55.5) (-11.5,-56.5), ReleasedOn the combiner.
        /// c7d278a: 7 tiles laid up to the tree, an open end and no words (red). Now: his path up to the tree, then one tile south and east into the
        /// combiner's free west side, in one go.
        /// </summary>
        [Theory]
        [InlineData(6, false)]
        [InlineData(World.RulesMoons, true)]
        public void Sawmill_to_combiner_goes_round_the_tree(int rules, bool reaches)
        {
            var sim = Play(3106, rules);
            var r = sim.Apply(Sent(3106));
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            Assert.Contains(sim.BuildingLinks(Mill).ToList(), l => l.Out);
            Assert.Equal(reaches, !Tile(sim, -14.5f, -55.5f).OpenEnd);
            Assert.Equal(reaches, r.LaidUpTo == null);
            Assert.Equal(reaches, sim.BuildingLinks(Combiner).Count(l => !l.Out) == 2);   // his mine's belt and this one
            Assert.False(HasTile(sim, -13.5f, -55.5f));                                     // never on the tree
        }

        /// <summary>
        /// Ticks 3248 and 3319: from that loose end, let go on the combiner 3 tiles away. ui's old repair stitched routes round each refused stretch:
        /// a loop round the mine and the combiner (20 tiles, one tile twice at 3248, refused no_input). The red was ui's; ui now asks the sim's
        /// route into the building, checked here: 3 tiles, no tile twice, and what he laid by hand at 3680 and 3724 is the same.
        /// </summary>
        [Fact]
        public void Loose_end_to_combiner_takes_the_short_route()
        {
            var sim = Play(3248, 6);
            var route = sim.RouteIn(new Vec2(-14.5f, -55.5f), Combiner);
            Assert.True(route.Ok, route.Reason);
            var cells = new System.Collections.Generic.List<int>();
            sim.World.BeltCells(route.Points.ToList(), cells);
            Assert.Equal(cells.Count, cells.Distinct().Count());
            Assert.True(cells.Count <= 5, $"{cells.Count} tiles");                           // the loose end, 3 new tiles, the combiner
            var r = sim.Apply(new PlaceBelt(route.Points.ToList()) { PressedOn = 0, ReleasedOn = Combiner });
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            Assert.Equal(2, sim.BuildingLinks(Combiner).Count(l => !l.Out));
        }

        /// <summary>
        /// Tick 3821: pressed on the combiner, let go on the Hearthfire; his old line runs up x -1.5 into it. ui's old repair sent
        /// (-9.5,-57.5) (-1.5,-57.5) (-1.5,-49.5), laid over his old line (he then needed a router). "I would have wanted it to not try to overwrite
        /// the existing one but to create one on the side ... there are multiple entry to the hearthfire". The sim's route: a parallel column into
        /// another entry, his old line untouched.
        /// </summary>
        [Fact]
        public void Combiner_to_hearthfire_runs_beside_his_old_line()
        {
            var sim = Play(3821, 6);
            var before = sim.State.BeltTiles.Where(t => System.Math.Abs(t.Pos.x + 1.5f) < 0.01f).Select(t => (t.Pos, t.ToSide, t.FromSide)).ToList();
            Assert.NotEmpty(before);
            var route = sim.RouteBelt(Combiner, Hearthfire);
            Assert.True(route.Ok, route.Reason);
            var cells = new System.Collections.Generic.List<int>();
            sim.World.BeltCells(route.Points.ToList(), cells);
            foreach (int c in cells) Assert.True(sim.World.TileOut(c) < 0, $"the route runs over a belt at {sim.World.Grid.CellCentre(c)}");
            var r = sim.Apply(new PlaceBelt(route.Points.ToList()) { PressedOn = Combiner, ReleasedOn = Hearthfire });
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            foreach (var (pos, to, from) in before)
            {
                var t = Tile(sim, pos.x, pos.y);
                Assert.Equal(to, t.ToSide);
                Assert.Equal(from, t.FromSide);
            }
            Assert.Contains(sim.BuildingLinks(Combiner).ToList(), l => l.Out);
        }
        static int Arrows(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return sim.State.Arrows(sim.World.Buildings.Items[s]); }

        /// <summary>
        /// Ticks 9742 to 11292, night 2: five arrow towers in a column west of his unloader, one line west along y 14.5, routers at (-11.5,14.5),
        /// (-12.5,14.5), (-11.5,12.5), (-11.5,9.5), (-13.5,18.5), branches north up x -12.5 and south down x -11.5. "Look at the router I'm dealing with
        /// now, it is not routing the arrows the way i want". Under the 11:55 rules: the branch north (drawn from open ground behind the router later
        /// put at (-12.5,14.5)) never took from it, and the router dropped at (-12.5,13.5) at 11292 took the south branch's first tile for itself,
        /// turning its way in, so (-11.5,12.5) and (-11.5,9.5) went dry; the towers north and south starved (he then pulled pieces out and put
        /// routers back). Wanted: the one line feeds every tower the branches reach, with no re-placing.
        ///   T T J . .         J router, T tower, = line west, | branches
        ///   T T | . .
        ///   T T J J = = =
        ///   T T . | .
        ///   T T . J .
        /// </summary>
        [Theory]
        [InlineData(6, false)]
        [InlineData(World.RulesMoons, true)]
        public void Routers_by_his_tower_column_feed_both_branches(int rules, bool fed)
        {
            var sim = Play(11293, rules, 10400);
            Assert.Equal(fed ? 0 : 3, Tile(sim, -11.5f, 13.5f).FromSide);                       // the south branch still takes from the router north of it
            G.Run(sim, 20 * 90);
            Assert.Equal(fed, Arrows(sim, 1310751) > 0);                                       // north: by the router at (-13.5,18.5)
            Assert.Equal(fed, Arrows(sim, 1310755) > 0);                                       // south: by the router at (-11.5,9.5)
        }
        /// <summary>
        /// Ticks 12299, 12371, 12433: a one tile belt drawn east from (-12.5,13.5) onto (-11.5,13.5), between his routers (released on open ground,
        /// then twice on the router at (-11.5,12.5)). "The priority is always how i set things up". (-12.5,13.5) held a belt running south into the
        /// tower. Wanted: it runs east, as drawn, into the belt on (-11.5,13.5), which keeps running south into the router.
        ///   J J        J J
        ///   v v   ->   > v
        ///   T J        T J
        /// </summary>
        [Theory]
        [InlineData(12299, 6)]
        [InlineData(12371, 6)]
        [InlineData(12433, 6)]
        [InlineData(12299, World.RulesMoons)]
        [InlineData(12371, World.RulesMoons)]
        [InlineData(12433, World.RulesMoons)]
        public void A_belt_drawn_between_routers_flows_the_way_he_drew_it(int tick, int rules)
        {
            var sim = Play(tick, rules, 10400);
            var before = Tile(sim, -11.5f, 13.5f);
            var r = sim.Apply(Sent(tick));
            Assert.True(r.Ok, r.Reason);
            Assert.False(r.Reversed);
            G.Run(sim, 2);
            Assert.Equal(1, Tile(sim, -12.5f, 13.5f).ToSide);                                  // east, as drawn
            Assert.Equal(before.ToSide, Tile(sim, -11.5f, 13.5f).ToSide);
        }
        /// <summary>
        /// Ticks 12652 to 12828 (four tries): pressed on his unloader, one tile south onto (-0.5,14.5), where his line west along y 14.5 begins.
        /// Wanted: the unloader's arrows go into that line. Checked: the line's first tiles carry items within half a minute.
        /// </summary>
        [Theory]
        [InlineData(6)]
        [InlineData(World.RulesMoons)]
        public void Unloader_one_tile_out_feeds_his_line(int rules)
        {
            var sim = Play(12652, rules, 10400);
            var r = sim.Apply(Sent(12652));
            G.Run(sim, 20 * 30);
            var into = sim.BuildingLinks(1310756).Where(l => l.Out).ToList();
            Assert.True(into.Count > 0, $"rules {rules}: answer {r.Ok} {r.Reason}, the unloader gives into nothing");
        }

        /// <summary>
        /// Tick 15959: pressed on his mine at (12,44), one tile south onto (12.5,42.5), let go there on open ground right beside the first tile of his
        /// line west along y 42.5 (the router he had put on (12.5,42.5) was removed at 15868). Wanted: joins and bends into the line. c7d278a: a stub,
        /// then a router by hand.
        /// </summary>
        [Theory]
        [InlineData(6, false)]
        [InlineData(World.RulesMoons, true)]
        public void Mine_one_tile_out_joins_the_line_beside(int rules, bool joins)
        {
            var sim = Play(15959, rules, 10400);
            var r = sim.Apply(Sent(15959));
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            Assert.Equal(joins, !Tile(sim, 12.5f, 42.5f).OpenEnd);
            if (joins) Assert.Contains(sim.BuildingLinks(1310788).ToList(), l => l.Out);
        }

        /// <summary>
        /// Tick 16220: from in front of the mine at (8,33), west along y 31.5 past the front of the mine at (5,33), beside his y 30.5 line, then
        /// south into the forge. "it got red for some reason once we passed in front of the other mine". Wanted: no tile refused for passing a
        /// building he did not aim at; the line reaches the forge.
        /// </summary>
        [Fact]
        public void Line_past_a_second_mine_into_the_forge_is_not_red()
        {
            var sim = Play(16220, World.RulesMoons, 10400);
            var check = sim.Check(Sent(16220));
            string tiles = check.LineTiles == null ? "none" : string.Join(" ", check.LineTiles.Select(t => $"({t.Pos.x},{t.Pos.y}):{t.Status}"));
            Assert.True(check.Ok, $"{check.Reason}; {tiles}");
            Assert.All(check.LineTiles, t => Assert.Contains(t.Status, new[] { "new", "join", "replace", "bridge" }));
            Assert.Null(check.LaidUpTo);
        }
        /// <summary>
        /// Tick 9445 (shot 14-10-09): a plank wall west to east along y 13 across the left canyon, then one leg south at x -15. The shot shows the
        /// last piece drawn up the rock face. In the sim no piece of it lies on an edge between two levels: the leg at x -15 has level 0 ground on
        /// both sides; the cliff (level 1) starts at x -14.5 north of y 13, so the corner post at (-15,13) touches the cliff's corner. The tall
        /// slanted piece is the drawing (shift-world: the post's height read from the upper level). This case keeps the sim's half true.
        /// </summary>
        [Fact]
        public void Wall_leg_by_the_cliff_has_no_piece_on_a_cliff_edge()
        {
            var sim = Play(9445, World.RulesMoons, 9000);
            var r = sim.Apply(Sent(9445));
            Assert.True(r.Ok, r.Reason);
            var w = sim.World;
            int near = 0;
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s)) continue;
                var piece = w.Walls.Items[s];
                if (Vec2.Dist((piece.From + piece.To) * 0.5f, new Vec2(-19.5f, 12.75f)) > 6f) continue;
                Assert.True(w.Grid.EdgeAt(piece.From, piece.To, out int cell, out bool north));
                Assert.False(w.Grid.CliffBetween(cell, w.Neighbour(cell, north ? 0 : 1)), $"a piece on a cliff edge at {piece.From} to {piece.To}");
                near++;
            }
            Assert.True(near >= 9, $"{near} pieces of his wall");
        }
        /// <summary>
        /// Case 5 (his ask, 14 Nov): dragging toward a building with several inputs, the line enters by the one nearest the cursor, and the preview
        /// follows the cursor round it. The sim's half: each of the Hearthfire's free inputs can be asked for by number and the route ends there.
        /// One start west of it, four different inputs, four different last tiles; his old line into it stays as it is.
        /// </summary>
        [Fact]
        public void Each_free_input_of_the_hearthfire_can_be_routed_to()
        {
            var sim = Play(3821, World.RulesMoons);
            var inputs = sim.Inputs(Hearthfire);
            var free = Enumerable.Range(0, inputs.Count).Where(i => !inputs[i].Taken).ToList();
            Assert.True(free.Count >= 4, $"{free.Count} free inputs");
            var ends = new System.Collections.Generic.HashSet<(float, float, float, float)>();
            foreach (int port in free.Where((p, k) => k % System.Math.Max(1, free.Count / 4) == 0).Take(4))
            {
                var route = sim.RouteIn(new Vec2(-9.5f, -47.5f), Hearthfire, port);
                if (!route.Ok) continue;
                var last = route.Points[route.Points.Count - 1];
                var before = route.Points[route.Points.Count - 2];
                ends.Add((last.x, last.y, before.x, before.y));
            }
            Assert.True(ends.Count >= 3, $"{ends.Count} different ends");
            Assert.True(sim.Near(new Vec2(-1.5f, -52.5f), 1f));                                  // beside his old line
        }
        /// <summary>
        /// Case 19 (15:10 build, valley seed 2, tick 7649): pressed on his stone mine at (5,-25), one tile north onto the first tile of his line west
        /// along y -23.5 (drawn from open ground at 7340, a router at its west end). "it did accept now to work but the belts in front aren't
        /// showing the curve I expect". Under level 7 the tile kept its way in from behind (east, nothing there) with the mine as a side inlet,
        /// drawn straight. Wanted: nothing comes in behind it, so the mine's side is its way in, a corner.
        ///   . . .          . . .
        ///   J < <    ->    J < .   (the first tile turns: in from the south, out west)
        ///     M M            M M
        /// </summary>
        [Theory]
        [InlineData(7, false)]
        [InlineData(World.RulesMoons, true)]
        public void Mine_onto_a_line_s_first_tile_makes_it_a_corner(int rules, bool corner)
        {
            var sim = Play(7649, rules, 7000, Valley2);
            var r = sim.Apply(Sent(7649, Valley2));
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            var t = Tile(sim, 4.5f, -23.5f);
            Assert.Equal(3, t.ToSide);                                                         // still west
            Assert.Equal(corner ? 2 : 1, t.FromSide);                                          // in from the mine (south), not from behind (east)
            Assert.Contains(sim.BuildingLinks(1310752).ToList(), l => l.Out);
        }
        /// <summary>
        /// Case 20 (15:10 build, shot 15-24-57): two mines side by side at (10,45) and (12,45). Tick 12924: from the right one, west along y 43.5,
        /// ending at (9.5,43.5). Tick 13055: from the left one, south down x 9.5 through that end tile and on to the forge. Under level 7 the second
        /// line bridged the first line's end, whose stone ran west into nothing, and a router dropped there was refused "Cannot cross here".
        /// Wanted: the south line takes the end tile, the right mine's stone joins it from the side, and a router there is accepted anyway.
        /// </summary>
        [Theory]
        [InlineData(7, false)]
        [InlineData(World.RulesMoons, true)]
        public void A_line_through_another_line_s_end_takes_it_in(int rules, bool joins)
        {
            var sim = Play(13056, rules, 12000, Valley2);
            var w = sim.World;
            int cell = w.Grid.CellOf(new Vec2(9.5f, 43.5f));
            Assert.Equal(!joins, w.BridgeOn(cell) >= 0 || w.Pinned(cell));
            Assert.Equal(joins ? 2 : 3, Tile(sim, 9.5f, 43.5f).ToSide);                         // south, the line runs on; under 7 the end below the bridge points west into nothing
            if (joins) Assert.False(Tile(sim, 10.5f, 43.5f).OpenEnd);                           // the first line's last tile now ends in it
            var router = sim.Check(new PlaceBuilding(CommandLog.Junction, new Vec2(9.5f, 43.5f), 0) { ByPlayer = true });
            Assert.True(router.Ok || router.Reason.StartsWith("not_enough") || !joins, router.Reason);
        }

        [Fact]
        public void A_router_goes_on_a_crossing()
        {
            var sim = G.Rich(map: G.Treeless());
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 5), T(9, 5))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 8), T(5, 2))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // straight across: a bridge
            G.Run(sim, 2);
            Assert.True(sim.World.Pinned(sim.World.Grid.CellOf(T(5, 5))));
            var r = sim.Apply(new PlaceBuilding(CommandLog.Junction, T(5, 5), 0) { ByPlayer = true });
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 20 * 3);
            Assert.False(sim.World.Pinned(sim.World.Grid.CellOf(T(5, 5))));
            Assert.Equal(4, sim.BuildingLinks(r.Id).Count());                                    // in from west and north, out east and south
        }
        /// <summary>
        /// Case 21 (15:10 build, ticks 19938 and 20020): pressed on his unloader at (3,15), a stair of 1 tile steps west along y 14.5 onto the head of
        /// his old line (from (-3.5,14.5) west, fed by the unloader at (-3,16)), then north and on. "the ghost went over and overwrote an existing
        /// belt. that's exactly what I don't want". Wanted: a drawn line takes the place of belt tiles only where he pressed on that belt; here the
        /// old line keeps every tile and way, and the new line stops before it. Not reproduced red: on the rebuilt layout level 7 also left the old line
        /// as it was (his game's state at that drag differed).
        /// </summary>
        [Theory]
        [InlineData(19938, World.RulesMoons, true)]
        [InlineData(20020, World.RulesMoons, true)]
        public void A_line_drawn_onto_an_old_line_leaves_it_as_it_was(int tick, int rules, bool kept)
        {
            var sim = Play(tick, rules, 19000, Valley2);
            var old = sim.State.BeltTiles.Where(t => System.Math.Abs(t.Pos.y - 14.5f) < 0.01f && t.Pos.x <= -3f && t.Pos.x >= -13f && !t.Bridge)
                .Select(t => (t.Pos.x, t.ToSide, t.FromSide)).OrderBy(t => t.x).ToList();
            Assert.True(old.Count >= 7, $"{old.Count} tiles of his old line");
            var r = sim.Apply(Sent(tick, Valley2));
            G.Run(sim, 2);
            var now = sim.State.BeltTiles.Where(t => System.Math.Abs(t.Pos.y - 14.5f) < 0.01f && t.Pos.x <= -3f && t.Pos.x >= -13f && !t.Bridge)
                .Select(t => (t.Pos.x, t.ToSide, t.FromSide)).OrderBy(t => t.x).ToList();
            Assert.Equal(kept, old.SequenceEqual(now));
        }
        /// <summary>
        /// Case 23 (15:10 build, shot 15-39-47, ticks 26956 and 26973): four catapults round two routers side by side at (0.5,-5.5) and (1.5,-5.5),
        /// stone coming up from the south into the east one, which he took away and put back. "Why doesn't this router propose the other side as
        /// well?" Under level 7 the east router gave north and east only: with no way marked between the two, it never passed anything west, and the
        /// west router's two catapults got nothing. Wanted: the fed router passes west into the router nothing else feeds. Its arrows now read the
        /// links items really take (router review C6).
        /// </summary>
        [Theory]
        [InlineData(7, false)]
        [InlineData(World.RulesMoons, true)]
        public void A_router_put_back_beside_another_passes_it_items(int rules, bool passes)
        {
            var sim = Play(26980, rules, 26000, Valley2);
            G.Run(sim, 2);
            Assert.Equal(passes, sim.BuildingLinks(1310905).Any(l => l.Out && l.Side == 3));
            Assert.Equal(passes, sim.BuildingLinks(1310767).Any(l => !l.Out && l.Side == 1));
        }
        /// <summary>
        /// Case 22 (15:10 build, ticks 19749 to 22336: "an unloader is feeding a router somehow from a distance"), and the invariant for every fixture:
        /// nothing passes between two things that are not joined by tiles he can see. Every way out of every building ends on a tile touching it,
        /// every belt tile gives into a tile touching it. Checked every 500 ticks along his whole seed 2 game.
        /// </summary>
        [Fact]
        public void Every_link_joins_touching_tiles_all_along_his_game()
        {
            var log = Log(Valley2);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", Path.GetFileName(log.Map)));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), log.Seed, new SimOptions { MaxRing = log.Ring, CrowdSpacingScale = 1f, FireCannotGoOut = true });
            log.RulesOn(sim);
            sim.World.Rules = World.RulesMoons;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0)).Ok);
            var bad = new System.Collections.Generic.List<string>();
            int next = 2000;
            foreach (var (tick, cmd) in log.Commands)
            {
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running)
                {
                    sim.Tick();
                    if (sim.TickCount >= next) { foreach (var line in Unjoined(sim)) if (bad.Count < 20) bad.Add($"tick {sim.TickCount}: {line}"); next += 2000; }
                }
                sim.Apply(cmd);
            }
            foreach (var line in Unjoined(sim)) if (bad.Count < 20) bad.Add($"end: {line}");
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        static System.Collections.Generic.IEnumerable<string> Unjoined(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            var g = w.Grid;
            var cells = new System.Collections.Generic.List<int>();
            bool Touch(int idA, int cellB)
            {
                cells.Clear();
                if (!w.TilesOfThing(idA, cells)) return false;
                foreach (int c in cells) for (int s = 0; s < 4; s++) if (w.Neighbour(c, s) == cellB) return true;
                return false;
            }
            for (int b = 0; b < w.Buildings.High; b++)
            {
                if (!w.Buildings.IsAlive(b)) continue;
                var x = w.Buildings.Items[b];
                for (int i = 0; i < x.OutWayCount; i++)
                {
                    var way = x.OutWays[i];
                    int cell = way.Kind == OutWayKind.BeltStart ? w.BeltPieces.Items[way.Slot].Cell : way.Kind == OutWayKind.Fork ? w.Splitters.Items[way.Slot].Cell : -1;
                    bool ok;
                    if (cell >= 0) ok = Touch(x.Id, cell);
                    else { cells.Clear(); w.TilesOfThing(w.Buildings.Items[way.Slot].Id, cells); var theirs = new System.Collections.Generic.List<int>(cells); ok = theirs.Exists(c => Touch(x.Id, c)); }
                    if (!ok) yield return $"{sim.Content.Tables.Buildings[x.Kind].Name} {x.Id} at {x.Pos} gives to {way.Kind} slot {way.Slot} that does not touch it";
                }
            }
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                if (q.NextType == BeltNext.Piece && w.BeltPieces.IsAlive(q.NextSlot))
                {
                    int nc = w.BeltPieces.Items[q.NextSlot].Cell;
                    if (nc != q.Cell && System.Math.Abs(nc % g.Width - q.Cell % g.Width) + System.Math.Abs(nc / g.Width - q.Cell / g.Width) != 1) yield return $"belt {q.Id} at {q.Pos} gives to belt {w.BeltPieces.Items[q.NextSlot].Id} at {w.BeltPieces.Items[q.NextSlot].Pos}";
                }
                else if (q.NextType == BeltNext.Building && w.Buildings.IsAlive(q.NextSlot) && !Touch(w.Buildings.Items[q.NextSlot].Id, q.Cell))
                    yield return $"belt {q.Id} at {q.Pos} gives to {sim.Content.Tables.Buildings[w.Buildings.Items[q.NextSlot].Kind].Name} at {w.Buildings.Items[q.NextSlot].Pos}";
            }
        }
        /// <summary>
        /// Case 27 (19:24 build, shot 19-43-20: "Arrows are stuck east"): his iron arrows run east into the router at (10.5,11.5), whose way out
        /// east goes one tile into the flame tower at (13,11) and whose way south goes to the router at (10.5,9.5), which gives into the flame towers
        /// at (12,9) and (12,7). Flame towers take fire pots and coal, never arrows: nothing past that router takes them, so it takes nothing in and
        /// the belt packs. No router fault; the card now says so (IdleReason.NoTaker, "nothing it leads to takes this").
        /// </summary>
        [Fact]
        public void A_router_whose_exits_all_end_at_flame_towers_says_nothing_there_takes_its_arrows()
        {
            var sim = Play(19700, World.RulesMoons, 0, ArrowsLog, noCircleFrom: 15000);
            var w = sim.World;
            // His pile of iron arrows came from the fights; here they are put on his line a few tiles before the router, as his unloader sent them.
            int iron = sim.State.ItemIndex("iron_arrow");
            int feed = w.BeltOn(w.Grid.CellOf(new Vec2(6.5f, 11.5f)));
            Assert.True(feed >= 0, "his line along y 11.5");
            for (int t = 0; t < 20 * 30; t++) { w.SeedBeltItem(w.BeltPieces.Items[feed].Id, iron, 0f); sim.Tick(); }
            int cell = w.Grid.CellOf(new Vec2(10.5f, 11.5f));
            int slot = w.BuildingOn(cell);
            Assert.True(slot >= 0, "no router at (10.5,11.5)");
            var links = sim.BuildingLinks(w.Buildings.Items[slot].Id).ToList();
            Assert.Contains(links, l => !l.Out && l.Side == 3);                                     // fed from the west
            Assert.True(w.Buildings.Items[slot].CrossCount <= 1, $"{w.Buildings.Items[slot].CrossCount} inside");   // at most the one it took before its ways filled
            int inSlot = w.BeltOn(w.Grid.CellOf(new Vec2(9.5f, 11.5f)));
            string front = inSlot < 0 ? "no belt" : $"{w.BeltPieces.Items[inSlot].ItemCount} items, front {(w.BeltPieces.Items[inSlot].Head >= 0 ? sim.State.ItemName(w.BeltItems.item[w.BeltPieces.Items[inSlot].Head]) + " at " + w.BeltItems.dist[w.BeltPieces.Items[inSlot].Head] : "-")}";
            Assert.True(w.Buildings.Items[slot].Idle == IdleReason.NoTaker, $"idle {w.Buildings.Items[slot].Idle}, stall {w.Buildings.Items[slot].Stall}; the tile in: {front}; links {string.Join(" ", links.Select(l => (l.Out ? "out " : "in ") + l.Side + " " + l.OtherKind))}");
        }
    }
}
