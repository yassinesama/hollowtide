#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 29 Nov, card FTT-509 (his ask): the ghost of a mine or a camp draws a line to the node it will work, with that node's item. He thought
    // a mine would dig copper and it dug silver. The check names the node (Result.WorksAt, WorksItem), and it is the very node the
    // building works once placed there: the screens draw what the rules chose.
    public class WorksNodeTests
    {
        readonly ITestOutputHelper output;
        public WorksNodeTests(ITestOutputHelper output) { this.output = output; }

        [Theory]
        [InlineData("mine")]
        [InlineData("lumber_camp")]
        public void The_check_names_the_node_the_placed_gatherer_works(string kindName)
        {
            var sim = G.Rich();
            var w = sim.World;
            var t = sim.Content.Tables;
            int kind = t.FindBuilding(kindName);
            Assert.True(kind >= 0, kindName + " is not a building");
            PlaceBuilding? order = null;
            Result? check = null;
            for (int s = 0; s < w.Nodes.High && check == null; s++)
            {
                if (!w.Nodes.IsAlive(s)) continue;
                var n = w.Nodes.Get(s);
                if (n.Kind < 0 || !t.Buildings[kind].Works(n.Kind)) continue;
                for (int r = 1; r <= 4 && check == null; r++)
                    for (int dy = -r; dy <= r && check == null; dy++)
                        for (int dx = -r; dx <= r && check == null; dx++)
                        {
                            var o = new PlaceBuilding(kindName, sim.SnapBuilding(new Vec2(n.Pos.x + dx, n.Pos.y + dy), w.FootHalf(kind, 0).x * 2f), 0);
                            var c = sim.Check(o);
                            if (c.Ok) { check = c; order = o; }
                        }
            }
            Assert.NotNull(check);
            output.WriteLine($"{kindName} at {order!.Pos}: works {check!.WorksItem ?? "-"} at {check.WorksAt}");
            Assert.NotNull(check.WorksAt);
            Assert.False(string.IsNullOrEmpty(check.WorksItem));
            var done = sim.Apply(order);
            Assert.True(done.Ok, done.Reason);
            Assert.True(w.Buildings.TryResolve(done.Id, out int b));
            int slot = w.Buildings.items[b].NodeSlot;
            Assert.True(slot >= 0, "the placed building works no node");
            Assert.Equal(w.Nodes.items[slot].Pos, check.WorksAt!.Value);
            Assert.Equal(t.Items[w.Nodes.items[slot].Item], check.WorksItem);
        }
    }
}
