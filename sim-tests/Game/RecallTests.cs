using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, "Recall the hero, dismiss a unit", 11 Nov 2026.
    public class RecallTests
    {
        [Fact]
        public void Recall_puts_the_hero_at_the_hearthfire_after_three_seconds_with_his_load()
        {
            var sim = G.New();
            var node = Enumerable.Range(0, sim.State.Nodes.High).First(s => sim.State.Nodes.IsAlive(s) && sim.State.NodeKindName(sim.State.Nodes.Items[s].Kind) == "woods");
            sim.Apply(new HeroGather(sim.State.Nodes.Items[node].Id));
            for (int i = 0; i < 20 * 60 && sim.State.Hero.StackCount < 2; i++) sim.Tick();
            Assert.True(sim.State.Hero.StackCount >= 2, "he carries some wood");
            sim.Apply(new HeroMove(sim.Map.Hearthfire + new Vec2(30, 30)));
            G.Run(sim, 20 * 5);
            int load = sim.State.Hero.StackCount;
            Assert.True(sim.Apply(new RecallHero()).Ok);
            Assert.Equal(Reasons.AlreadyRecalling, sim.Apply(new RecallHero()).Reason);
            G.Run(sim, 1);
            Assert.InRange(sim.State.Hero.RecallIn, 2.8f, 3f);
            var ev = G.Run(sim, 20 * 3);
            Assert.Contains(ev, e => e.Type == (int)EventType.HeroRecalled);
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, sim.Map.Hearthfire) < 5f, $"at {sim.State.Hero.Pos}");   // beside the 6 by 6 fire (rules 27: clear of its side)
            Assert.Equal(0f, sim.State.Hero.RecallIn);
            Assert.Equal(load, sim.State.Hero.StackCount);
        }

        [Fact]
        public void Recall_of_a_dead_hero_respawns_him_now()
        {
            var sim = G.New();
            sim.World.Units.TryResolve(sim.State.Hero.Id, out int hs);
            sim.World.Units.hp[hs] = 0;
            G.Run(sim, 2);
            Assert.Equal(HeroState.Dead, sim.State.Hero.State);
            Assert.True(sim.State.Hero.RespawnIn > 3f);
            Assert.True(sim.Apply(new RecallHero()).Ok);
            var ev = G.Run(sim, 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.HeroRespawned);
            Assert.NotEqual(HeroState.Dead, sim.State.Hero.State);
        }

        [Fact]
        public void Dismissed_units_leave_without_dying_and_the_hero_cannot_be_dismissed()
        {
            var sim = G.New();
            sim.Apply(new DebugSpawnUnit("archer", new Vec2(3, 3), 2));
            G.Run(sim, 1);
            var u = sim.State.Units;
            var ids = Enumerable.Range(0, u.High).Where(s => u.IsAlive(s) && !u.Special[s]).Select(s => u.IdOf(s)).ToList();
            Assert.Equal(2, ids.Count);
            var r = sim.Apply(new DismissUnit(new List<int> { ids[0], sim.State.Hero.Id, 999999 }));
            Assert.True(r.Ok);
            Assert.Equal(new[] { null, Reasons.NoTarget, Reasons.NoTarget }, r.PerUnit.Select(a => a.Reason));
            var ev = G.Run(sim, 2);
            Assert.False(u.TryResolve(ids[0], out _));
            Assert.True(u.TryResolve(ids[1], out _));
            Assert.DoesNotContain(ev, e => e.Type == CoreEvents.Died && e.Id == ids[0]);
        }
    }
}
