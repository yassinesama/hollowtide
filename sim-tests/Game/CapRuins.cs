#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-132 (from the Fable test review, FTT-080): a ruin keeps its place in its kind's cap until it is cleared or rebuilt
    /// (Sim.CountOf counts every building of the kind on the map, standing, rising or a ruin). One check, used by the capped mine
    /// (StoneMineCapTests) and the capped camp stand in (BuildCapTests).
    /// </summary>
    static class CapRuins
    {
        /// <summary>
        /// Lays the kind on the spots in order until the cap refuses one, then: a wrecked one still holds its place (a new one refused at_limit);
        /// its ruin cleared frees it (a new one allowed); another wrecked and rebuilt stands back at the cap (the next refused). The spots must
        /// be the cap plus two at least.
        /// </summary>
        public static void RuinKeepsItsPlace(Hollowtide.Game.Sim sim, string kind, IReadOnlyList<Vec2> spots, int cap, ITestOutputHelper output)
        {
            var ids = new List<int>();
            int next = 0;
            Result Lay() => sim.Apply(new PlaceBuilding(kind, spots[next], 0) { ByPlayer = true });
            for (; next < spots.Count; next++)
            {
                var r = Lay();
                if (!r.Ok) { Assert.Equal(Reasons.AtLimit, r.Reason); break; }
                ids.Add(r.Id);
            }
            Assert.Equal(cap, ids.Count);
            Settle(sim, ids);
            Assert.Equal(cap, sim.State.BuildCap(kind).have);

            Wreck(sim, ids[0]);
            output.WriteLine($"{kind}: one wrecked, count {sim.State.BuildCap(kind).have}");
            Assert.Equal(cap, sim.State.BuildCap(kind).have);
            Assert.Equal(Reasons.AtLimit, Lay().Reason);                    // the ruin holds its place

            var clear = sim.Apply(new Remove(ids[0]));
            Assert.True(clear.Ok, $"clear the ruin: {clear.Reason}");
            for (int t = 0; t < 20 * 60 && sim.World.Buildings.TryResolve(ids[0], out _); t++) sim.Tick();
            Assert.False(sim.World.Buildings.TryResolve(ids[0], out _), "the ruin is still there");
            Assert.Equal(cap - 1, sim.State.BuildCap(kind).have);
            var again = Lay();                                                  // cleared: its place is free
            Assert.True(again.Ok, $"after clearing: {again.Reason}");
            ids[0] = again.Id; next++;
            Settle(sim, ids);

            Wreck(sim, ids[1]);
            var rebuilt = sim.Apply(new Rebuild(ids[1]));
            Assert.True(rebuilt.Ok, $"rebuild: {rebuilt.Reason}");
            Settle(sim, ids);
            Assert.True(sim.World.Buildings.TryResolve(ids[1], out int s) && !sim.World.Buildings.items[s].Wrecked, "not rebuilt");
            output.WriteLine($"{kind}: rebuilt, count {sim.State.BuildCap(kind).have}");
            Assert.Equal(cap, sim.State.BuildCap(kind).have);
            Assert.Equal(Reasons.AtLimit, Lay().Reason);                    // back at the cap
        }

        /// <summary>Runs until none of them is a site or rising (at most two minutes).</summary>
        static void Settle(Hollowtide.Game.Sim sim, List<int> ids)
        {
            bool Busy()
            {
                foreach (int id in ids)
                    if (sim.World.OnSite(id) || (sim.World.Buildings.TryResolve(id, out int s) && sim.World.Buildings.items[s].Rising)) return true;
                return false;
            }
            for (int t = 0; t < 20 * 120 && Busy(); t++) sim.Tick();
            Assert.False(Busy(), "still rising");
        }

        /// <summary>Makes it a ruin it may clear (a ruin hit in the last 3 s is under attack and cannot be cleared).</summary>
        static void Wreck(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.ForceHit(id, 0, true, new EventBuffer(64)));
            for (int t = 0; t < 20 * 4; t++) sim.Tick();
            Assert.True(sim.World.Buildings.TryResolve(id, out int s) && sim.World.Buildings.items[s].Wrecked, "not a ruin");
        }
    }
}
