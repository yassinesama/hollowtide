using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // An item at the far side of a fork whose way has filled changes way only through the centre: it slides there, it never lands on the other side.
    public class ForkFlipTests
    {
        static Vec2 T(int x, int y) => new Vec2(2 * x + 1, 2 * y + 1);

        [Fact]
        public void A_blocked_item_reaches_the_other_way_through_the_centre()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            var w = sim.World;
            int fork = w.AddSplitter(T(7, 6), 0); // forks are no longer placed (7 Nov, the junction); old worlds may hold one
            int north = sim.Apply(new PlaceBelt(new List<Vec2> { T(7, 7), T(7, 9) })).Id;
            int south = sim.Apply(new PlaceBelt(new List<Vec2> { T(7, 5), T(7, 3) })).Id;
            G.Run(sim, 1);
            Assert.True(w.Splitters.TryResolve(fork, out int f));
            Assert.True(w.BeltPieces.TryResolve(north, out int a));
            Assert.True(w.BeltPieces.TryResolve(south, out int b));
            ref Splitter sp = ref w.Splitters.items[f];
            Assert.Equal(2, sp.OutCount);
            int way = sp.Outs[0] == a ? 0 : 1;

            // Waiting on the far side of the north way, both ways shut.
            var to = w.BeltPieces.items[a].From;
            var from = T(6, 6) + new Vec2(1, 0);
            sp.Crossing[0] = new ForkItem { Item = sim.State.ItemIndex("wood"), From = from, To = to, Way = way, Leg1 = Vec2.Dist(from, sp.Pos), Leg2 = Vec2.Dist(sp.Pos, to) };
            sp.Crossing[0].Dist = sp.Crossing[0].Leg1 + sp.Crossing[0].Leg2;
            sp.CrossCount = 1;
            w.BeltPieces.items[a].Rising = true;
            w.BeltPieces.items[b].Rising = true;
            G.Run(sim, 20);
            Assert.Equal(to, World.CrossPoint(sp.Crossing[0], sp.Pos));                         // no way open: it stays, no trembling

            // The south way opens.
            w.BeltPieces.items[b].Rising = false;
            float step = sim.Content.Tables.Belt.Speed * w.BeltSpeedScale * SimTime.Dt;
            var was = World.CrossPoint(sp.Crossing[0], sp.Pos);
            bool centre = false;
            for (int tick = 0; tick < 200 && sp.CrossCount > 0; tick++)
            {
                G.Run(sim, 1);
                if (sp.CrossCount == 0) break;
                var now = World.CrossPoint(sp.Crossing[0], sp.Pos);
                Assert.True(Vec2.Dist(was, now) <= step * 1.1f + 1e-3f, $"it jumped from {was} to {now}");
                centre |= Vec2.Dist(now, sp.Pos) <= step;
                was = now;
            }
            Assert.True(centre);
            Assert.Equal(0, sp.CrossCount);
            Assert.Equal(1, w.BeltPieces.items[b].ItemCount);
            Assert.Equal(0, w.BeltPieces.items[a].ItemCount);
        }
    }
}
