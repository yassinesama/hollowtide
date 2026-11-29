using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 29 Nov (his rule: four trees are endless wood; he placed a camp with more than four and saw "Few trees left"): the camp's light counts the
    /// trees standing in its reach, bare and growing back or not. It used to count only the ones with wood left, so a camp cutting its trees to the
    /// roots lost them from the count and went amber while it still ran on their regrowth.
    /// </summary>
    public class CampLightRegrowTests
    {
        public CampLightRegrowTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        const int Second = 20;

        [Fact]
        public void Trees_cut_bare_and_growing_back_do_not_make_the_light_amber()
        {
            var map = G.Map();
            float radius = map.Nodes.First(n => n.Kind == "woods").Radius;
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            var at = T(6, 6);
            for (int i = 0; i < 4; i++)
                map.Nodes.Add(new MapNode { Name = "tree" + i, Kind = "woods", Pos = at + new Vec2(-3 + 2 * i, 4), Amount = 2000, Radius = radius });
            var sim = G.Rich(5, map: map);
            sim.World.LightHoldTicks = 0;
            var w = sim.World;
            int id = sim.Apply(new PlaceBuilding("lumber_camp", at, 0)).Id;
            sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { T(7, 6), T(9, 6) }));
            sim.Apply(new PlaceBuilding("storehouse", G.Foot(10, 6, 4), 0));
            G.Run(sim, 12 * Second);
            Assert.True(w.Buildings.TryResolve(id, out int slot));
            Assert.Equal(BuildingLight.Green, w.Buildings.items[slot].Light);
            int keep = w.Buildings.items[slot].NodeSlot, bared = 0;
            for (int s = 0; s < w.Nodes.High && bared < 2; s++)
                if (w.Nodes.IsAlive(s) && w.Nodes.items[s].Kind == w.Buildings.items[slot].NodeKind && s != keep) { w.Nodes.items[s].Remaining = 0f; bared++; }
            G.Run(sim, 2 * Second);
            Assert.NotEqual(LightReason.FewTrees, w.Buildings.items[slot].LightReason);
            Assert.True(w.Buildings.items[slot].NodesInReach >= 4, $"all four trees count: {w.Buildings.items[slot].NodesInReach}");
        }

        [Fact]
        public void The_placing_advice_counts_bare_trees_too()
        {
            var map = G.Map();
            float radius = map.Nodes.First(n => n.Kind == "woods").Radius;
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            var at = T(6, 6);
            for (int i = 0; i < 4; i++)
                map.Nodes.Add(new MapNode { Name = "tree" + i, Kind = "woods", Pos = at + new Vec2(-3 + 2 * i, 4), Amount = 2000, Radius = radius });
            var sim = G.Rich(5, map: map);
            var w = sim.World;
            int bared = 0, woods = sim.Content.Tables.NodeKinds.Find("woods");
            for (int s = 0; s < w.Nodes.High && bared < 2; s++)
                if (w.Nodes.IsAlive(s) && w.Nodes.items[s].Kind == woods) { w.Nodes.items[s].Remaining = 0f; bared++; }
            Assert.Equal(2, bared);
            var check = sim.Check(new PlaceBuilding("lumber_camp", at, 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(4, check.InReach);   // two with wood and two bare: all four stand
        }
    }
}
