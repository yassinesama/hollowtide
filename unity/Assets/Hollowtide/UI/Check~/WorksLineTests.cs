using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.UI.Check
{
    // Card FTT-509: the ghost of a mine or a camp draws a line to the node it will work, with that node's item. On the real rules and
    // map, the line ends on the very node the building works once placed there, and shows its item; red if the screen picks another.
    public class WorksLineTests
    {
        readonly ITestOutputHelper output;
        public WorksLineTests(ITestOutputHelper output) { this.output = output; }

        [Theory]
        [InlineData("mine")]
        [InlineData("lumber_camp")]
        public void The_line_ends_on_the_node_the_rules_work(string kind)
        {
            var sim = ForkGhostSimTests.Rich();
            var w = sim.World;
            int k = w.Tables.FindBuilding(kind);
            Assert.True(k >= 0, kind);
            float size = w.FootHalf(k, 0).x * 2f;
            int tried = 0;
            for (int s = 0; s < w.Nodes.High && tried < 3; s++)
            {
                if (!w.Nodes.IsAlive(s)) continue;
                var n = w.Nodes.Get(s);
                if (n.Kind < 0 || !w.Tables.Buildings[k].Works(n.Kind)) continue;
                for (int d = 1; d <= 4; d++)
                {
                    var order = new PlaceBuilding(kind, sim.SnapBuilding(new Vec2(n.Pos.x + d, n.Pos.y), size), 0);
                    var c = sim.Check(order);
                    if (!c.Ok) continue;
                    var line = GatherSpotPlan.WorksLine(true, c.Ok, c.WorksAt is Vec2 at ? (at.x, at.y) : ((float, float)?)null, c.WorksItem);
                    Assert.NotNull(line);
                    var done = sim.Apply(order);
                    Assert.True(done.Ok, done.Reason);
                    Assert.True(w.Buildings.TryResolve(done.Id, out int b));
                    var worked = w.Nodes.Get(w.Buildings.Get(b).NodeSlot);
                    output.WriteLine($"{kind} at {order.Pos}: line to ({line.Value.to.x}, {line.Value.to.y}) {line.Value.item}, works {worked.Pos} {w.Tables.Items[worked.Item]}");
                    Assert.Equal((worked.Pos.x, worked.Pos.y), line.Value.to);
                    Assert.Equal(w.Tables.Items[worked.Item], line.Value.item);
                    tried++;
                    break;
                }
            }
            Assert.True(tried > 0, "no spot by a node took a " + kind);
        }

        [Fact]
        public void No_line_before_the_answer_or_on_a_refused_spot()
        {
            Assert.Null(GatherSpotPlan.WorksLine(false, true, (1f, 2f), "copper_ore"));
            Assert.Null(GatherSpotPlan.WorksLine(true, false, (1f, 2f), "copper_ore"));
            Assert.Null(GatherSpotPlan.WorksLine(true, true, null, null));
            Assert.Equal(((1f, 2f), "silver_ore"), GatherSpotPlan.WorksLine(true, true, (1f, 2f), "silver_ore"));
        }
    }
}
