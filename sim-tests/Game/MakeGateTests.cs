using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (Yassine: gates are not placed, a wall part is turned into one): MakeGate turns the picked piece and its neighbours along
    /// the same straight wall into that wall's gate, a gate's width, keeping each piece's health share; GateToWall turns it back. Corners, ruins
    /// and short walls refuse with a reason.
    /// </summary>
    public class MakeGateTests
    {
        readonly ITestOutputHelper output;
        public MakeGateTests(ITestOutputHelper o) { output = o; }

        static Hollowtide.Game.Sim Rich()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5 }, map: G.Treeless());
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            return sim;
        }

        static string[] Line(Hollowtide.Game.Sim sim, float y, float x0, float x1)
        {
            var w = sim.World; var t = sim.Content.Tables;
            return Enumerable.Range(0, w.Walls.High).Where(q => w.Walls.IsAlive(q) && System.Math.Abs(w.Walls.items[q].From.y - y) < 0.01f && System.Math.Abs(w.Walls.items[q].To.y - y) < 0.01f)
                .Select(q => w.Walls.items[q]).Where(p => System.Math.Min(p.From.x, p.To.x) >= x0 - 0.01f && System.Math.Max(p.From.x, p.To.x) <= x1 + 0.01f)
                .OrderBy(p => System.Math.Min(p.From.x, p.To.x)).Select(p => t.Walls[p.Kind].Name).ToArray();
        }

        static int PieceAt(Hollowtide.Game.Sim sim, float x, float y)
        {
            var w = sim.World;
            for (int q = 0; q < w.Walls.High; q++)
                if (w.Walls.IsAlive(q) && System.Math.Abs(w.Walls.items[q].From.y - y) < 0.01f && System.Math.Abs(w.Walls.items[q].To.y - y) < 0.01f
                    && System.Math.Abs((w.Walls.items[q].From.x + w.Walls.items[q].To.x) * 0.5f - x) < 0.01f) return w.Walls.items[q].Id;
            return 0;
        }

        [Theory]
        [InlineData("palisade", "gate")]
        [InlineData("plank", "gate_plank")]
        [InlineData("stone", "gate_stone")]
        [InlineData("reinforced", "gate_reinforced")]
        public void A_wall_part_becomes_its_own_gate_and_back(string wall, string gate)
        {
            var sim = Rich();
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 8, x0 = h.x - 3;
            Assert.True(sim.Apply(new PlaceWall(new Vec2(x0, y), new Vec2(x0 + 6, y), wall)).Ok);
            G.Run(sim, 20 * 30);
            // Half the health on the picked piece: it keeps its share.
            int picked = PieceAt(sim, x0 + 2.5f, y);
            Assert.True(sim.World.Walls.TryResolve(picked, out int ps));
            sim.World.Walls.items[ps].Hp = sim.World.Walls.items[ps].MaxHp * 0.5f;
            var check = sim.Check(new MakeGate(picked));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(3, check.Plan.Count);
            var made = sim.Apply(new MakeGate(picked));
            Assert.True(made.Ok, made.ToString());
            var line = Line(sim, y, x0, x0 + 6);
            output.WriteLine($"{wall}: {string.Join(", ", line)}");
            Assert.Equal(new[] { wall, wall, gate, gate, gate, wall }, line);
            int half = PieceAt(sim, x0 + 2.5f, y);
            Assert.True(sim.World.Walls.TryResolve(half, out int hs));
            Assert.Equal(0.5f, sim.World.Walls.items[hs].Hp / sim.World.Walls.items[hs].MaxHp, 2);
            Assert.True(sim.Apply(new GateToWall(half)).Ok);
            Assert.All(Line(sim, y, x0, x0 + 6), n => Assert.Equal(wall, n));
        }

        [Fact]
        public void At_a_wall_end_it_extends_the_other_way_and_too_short_or_a_ruin_refuses()
        {
            var sim = Rich();
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 8, x0 = h.x - 3;
            Assert.True(sim.Apply(new PlaceWall(new Vec2(x0, y), new Vec2(x0 + 4, y), "palisade")).Ok);
            Assert.True(sim.Apply(new PlaceWall(new Vec2(x0 + 4, y), new Vec2(x0 + 4, y + 3), "palisade")).Ok);   // a corner at the east end
            G.Run(sim, 20 * 30);
            var end = sim.Apply(new MakeGate(PieceAt(sim, x0 + 3.5f, y)));   // the last piece before the corner: back along the line
            Assert.True(end.Ok, end.ToString());
            Assert.Equal(new[] { "palisade", "gate", "gate", "gate" }, Line(sim, y, x0, x0 + 4));
            // A two piece wall cannot hold a gate.
            Assert.True(sim.Apply(new PlaceWall(new Vec2(x0, y + 6), new Vec2(x0 + 2, y + 6), "palisade")).Ok);
            G.Run(sim, 20 * 30);
            Assert.Equal("too_short", sim.Check(new MakeGate(PieceAt(sim, x0 + 0.5f, y + 6))).Reason);
            // A ruin in the middle of a line: a gate beside it has only the pieces on its own side.
            Assert.True(sim.Apply(new PlaceWall(new Vec2(x0, y + 10), new Vec2(x0 + 4, y + 10), "palisade")).Ok);
            G.Run(sim, 20 * 30);
            int mid = PieceAt(sim, x0 + 1.5f, y + 10);
            Assert.True(sim.World.Walls.TryResolve(mid, out int ms));
            sim.World.Walls.items[ms].Hp = 0;
            G.Run(sim, 5);
            Assert.Equal("too_short", sim.Check(new MakeGate(PieceAt(sim, x0 + 0.5f, y + 10))).Reason);
            Assert.True(sim.Check(new MakeGate(PieceAt(sim, x0 + 2.5f, y + 10))).Reason == "too_short");   // two pieces east of the ruin
        }
    }
}
