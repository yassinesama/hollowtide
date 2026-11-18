using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (Yassine: "The hero should come and click the lever yes"): a belt switch sends everything out of its resting exit (its front,
    /// turned with R) and out of the other way while its lever is pulled; the hero walks to the lever and pulls it; a rope ties a lever to
    /// switches (one lever, several switches).
    /// </summary>
    public class LeverTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);

        static Hollowtide.Game.Sim New()
        {
            var c = G.Content();
            c.Buildings["belt_switch"] = JObject.Parse(@"{""group"": ""belts"", ""shape"": ""junction"", ""level"": 1, ""ring"": 0, ""buildSeconds"": 1, ""cost"": {""wood"": 1}, ""hp"": 60, ""tiles"": 1, ""kind"": ""merge"", ""switch"": true, ""front"": ""south""}");
            c.Buildings["lever"] = JObject.Parse(@"{""group"": ""belts"", ""level"": 1, ""ring"": 0, ""buildSeconds"": 1, ""cost"": {""wood"": 2}, ""hp"": 60, ""tiles"": 1, ""lever"": true, ""pullSeconds"": 1}");
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static int Place(Hollowtide.Game.Sim sim, string kind, Vec2 at, int rot = 0)
        {
            var r = sim.Apply(new PlaceBuilding(kind, at, rot));
            Assert.True(r.Ok, r.ToString());
            return r.Id;
        }

        static int Belt(Hollowtide.Game.Sim sim, params Vec2[] points)
        {
            var r = sim.Apply(new PlaceBelt(new List<Vec2>(points)));
            Assert.True(r.Ok, $"{r} {string.Join(" ", points)}");
            return r.Id;
        }

        static int ItemsOn(Hollowtide.Game.Sim sim, Vec2 a, Vec2 b)
        {
            int n = 0;
            var g = sim.World.Grid;
            int x0 = g.CellX(System.Math.Min(a.x, b.x)), x1 = g.CellX(System.Math.Max(a.x, b.x)), y0 = g.CellY(System.Math.Min(a.y, b.y)), y1 = g.CellY(System.Math.Max(a.y, b.y));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int s = sim.World.BeltOn(y * g.Width + x);
                    if (s >= 0) n += sim.World.BeltPieces.Items[s].ItemCount;
                }
            return n;
        }

        static void Feed(Hollowtide.Game.Sim sim, int belt, int count)
        {
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < count; i++)
            {
                Assert.True(sim.World.BeltPieces.TryResolve(belt, out int p));
                sim.World.AppendItem(p, wood, 0f);
                G.Run(sim, 20);
            }
            G.Run(sim, 20 * 4);
        }

        [Fact]
        public void The_switch_sends_to_its_resting_exit_until_the_hero_pulls_its_lever_then_the_other_way()
        {
            var sim = New();
            int sw = Place(sim, "belt_switch", T(6, 4), 90);                                      // resting exit south turned 90: west
            int input = Belt(sim, T(6, 9), T(6, 5));                                               // in from the north
            Belt(sim, T(5, 4), T(1, 4));                                                           // its resting exit, west
            Belt(sim, T(7, 4), T(11, 4));                                                          // the other way, east
            int lever = Place(sim, "lever", T(9, 8));
            G.Run(sim, 20 * 3);
            Assert.True(sim.Apply(new LinkLever(lever, sw)).Ok);
            Assert.Equal("not_a_switch", sim.Apply(new LinkLever(lever, lever)).Reason);
            Assert.Equal("not_a_lever", sim.Apply(new PullLever(sw)).Reason);

            Feed(sim, input, 4);
            Assert.Equal(4, ItemsOn(sim, T(1, 4), T(5, 4)));                                       // all west, the lever standing
            Assert.Equal(0, ItemsOn(sim, T(7, 4), T(11, 4)));

            Assert.True(sim.Apply(new PullLever(lever)).Ok);
            var seen = new List<SimEvent>();
            for (int t = 0; t < 20 * 30 && !seen.Any(e => e.Type == (int)EventType.LeverPulled); t++) seen.AddRange(sim.Tick().ToArray());
            Assert.Contains(seen, e => e.Type == (int)EventType.LeverPullStarted && e.Id == lever);
            Assert.Contains(seen, e => e.Type == (int)EventType.LeverPulled && e.Id == lever && e.Kind == 1);
            Assert.Contains(seen, e => e.Type == (int)EventType.SwitchFlipped && e.Id == sw && e.Kind == 1);   // east now
            Assert.True(sim.World.LeverPulled(lever));

            Feed(sim, input, 3);
            Assert.Equal(3, ItemsOn(sim, T(7, 4), T(11, 4)));                                      // the other way while pulled
            Assert.Equal(4, ItemsOn(sim, T(1, 4), T(5, 4)));

            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            int i = System.Array.IndexOf(s.BuildingId, sw, 0, s.BuildingCount), li = System.Array.IndexOf(s.BuildingId, lever, 0, s.BuildingCount);
            Assert.Equal(lever, s.BuildingLeverId[i]);
            Assert.Equal(1, s.BuildingLiveSide[i]);
            Assert.True(s.BuildingPulled[li]);

            Assert.True(sim.Apply(new PullLever(lever)).Ok);                                       // he is beside it: a pull puts it back
            G.Run(sim, 20 * 3);
            Assert.False(sim.World.LeverPulled(lever));
            Assert.True(sim.Apply(new UnlinkLever(sw)).Ok);
            Assert.Equal(0, sim.World.LeverOf(sw));
        }

        [Fact]
        public void A_move_of_his_own_stops_the_walk_to_the_lever()
        {
            var sim = New();
            int lever = Place(sim, "lever", T(14, 8));
            G.Run(sim, 20 * 3);
            Assert.True(sim.Apply(new PullLever(lever)).Ok);
            G.Run(sim, 5);
            Assert.True(sim.Apply(new HeroMove(sim.Map.Hearthfire + new Vec2(-6, -6))).Ok);
            G.Run(sim, 20 * 20);
            Assert.False(sim.World.LeverPulled(lever));
            Assert.Equal(0, sim.State.PullingLever);
        }
    }
}
