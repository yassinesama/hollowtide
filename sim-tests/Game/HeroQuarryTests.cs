using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, world's parade on the valley: the hero chopped wood, was told to gather at a quarry (core raised, gather accepted), walked to
    // (12.6, -56.1) with wood still on his back and stood there 60 s, never mining. Wood in one column, stone goes in the other.
    public class HeroQuarryTests
    {
        readonly ITestOutputHelper output;
        public HeroQuarryTests(ITestOutputHelper output) { this.output = output; }

        static int NodeNear(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var n = sim.World.Nodes;
            int best = -1; float bd = float.MaxValue;
            for (int s = 0; s < n.High; s++)
            {
                if (!n.IsAlive(s) || n.Items[s].Kind < 0 || sim.State.NodeKindName(n.Items[s].Kind) != kind) continue;
                float d = Vec2.Dist(n.Items[s].Pos, at);
                if (d < bd) { bd = d; best = n.Items[s].Id; }
            }
            return best;
        }

        [Fact]
        public void With_wood_on_his_back_he_mines_the_quarry_he_was_sent_to()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugHeroGodMode(true));
            sim.Apply(new DebugSetCoreLevel(5));
            var h = sim.State.Hero;
            var tree = NodeNear(sim, "woods", new Vec2(11, -55));
            Assert.True(sim.Apply(new HeroGather(tree)).Ok);
            for (int t = 0; t < 20 * 90 && h.StackCount < 3; t++) sim.Tick();
            Assert.True(h.StackCount >= 3, $"chopped {h.StackCount}");
            var quarry = NodeNear(sim, "quarry", new Vec2(15, -57));
            var r = sim.Apply(new HeroGather(quarry));
            Assert.True(r.Ok, r.Reason);
            int stone = sim.State.ItemIndex("stone");
            int got = 0;
            for (int t = 0; t < 20 * 60; t++)
            {
                sim.Tick();
                got = 0;
                for (int i = 0; i < 2; i++) if (h.StackItems[i] == stone) got = h.StackCounts[i];
                if (got >= 2) break;
            }
            output.WriteLine($"hero at {h.Pos}, state {h.State}, stacks {h.StackItems[0]}x{h.StackCounts[0]} {h.StackItems[1]}x{h.StackCounts[1]}");
            Assert.True(got >= 2, $"no stone after 60 s: hero at {h.Pos}, {h.State}");
            Assert.Equal(HeroIdle.None, h.Idle);
        }

        static Hollowtide.Game.Sim Valley()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugHeroGodMode(true));
            sim.Apply(new DebugSetCoreLevel(5));
            return sim;
        }

        [Fact]
        public void A_node_that_runs_out_under_him_says_nothing_left_and_an_empty_one_is_refused()
        {
            var sim = Valley();
            var h = sim.State.Hero;
            int tree = NodeNear(sim, "woods", new Vec2(11, -55));
            Assert.True(sim.Apply(new HeroGather(tree)).Ok);
            Assert.True(sim.World.Nodes.TryResolve(tree, out int ns));
            for (int t = 0; t < 20 * 60 && h.State != HeroState.Gathering; t++) sim.Tick();
            sim.World.Nodes.items[ns].Remaining = 0.5f;                                          // the last of it goes (a camp, another hand)
            sim.World.Nodes.items[ns].RegrowPerSecond = 0f;                                      // and it does not grow back meanwhile (content bb54693: woods regrow 0.25 a second)
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            Assert.Equal(HeroIdle.NothingLeft, h.Idle);
            Assert.Equal(Reasons.NothingLeft, sim.Apply(new HeroGather(tree)).Reason);
            Assert.True(sim.Apply(new HeroMove(h.Pos + new Vec2(1, 0))).Ok);
            sim.Tick();                                                                           // the view is redone each tick
            Assert.Equal(HeroIdle.None, h.Idle);                                                  // a new order clears it
        }

        [Fact]
        public void Sent_to_a_node_he_cannot_get_close_to_he_says_cannot_reach()
        {
            var sim = Valley();
            var h = sim.State.Hero;
            int q = NodeNear(sim, "quarry", new Vec2(15, -57));
            Assert.True(sim.World.Nodes.TryResolve(q, out int ns));
            var at = sim.World.Nodes.items[ns].Pos;
            sim.World.Nodes.items[ns].Radius = -3f;                                               // no spot he can stand on is near enough
            Assert.True(sim.Apply(new HeroGather(q)).Ok);
            for (int t = 0; t < 20 * 90 && h.Idle == HeroIdle.None; t++) sim.Tick();
            Assert.Equal(HeroIdle.CannotReach, h.Idle);
            Assert.NotEqual(HeroState.Gathering, h.State);
        }
    }
}
