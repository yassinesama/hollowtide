#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;
using static Hollowtide.Sim.Tests.Game.GarrisonTests;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 29 Nov, rules 159, FTT-502 (his answer FTT-491: knights block monsters, like a small wall; he never accepted the walk-through of
    /// FTT-323). Barracks warriors standing in the road block it from World.RulesSoldiersBlock: the road under them is stamped as an obstacle,
    /// so a monster stops at them or goes round. Before, no soldier blocked.
    /// </summary>
    public class KnightBlocksTests
    {
        readonly ITestOutputHelper output;
        public KnightBlocksTests(ITestOutputHelper o) { output = o; }

        /// <summary>
        /// Three warriors of a blocking kind strolling at dusk for 20 s at this rules level, read every tick. A warrior that has stood still on
        /// one tile for two seconds (the check runs once a second) is a "stander": how many such reads, how many found its tile unmarked by a
        /// soldier (a tile holds one mark: two warriors on one tile share the first one's), and the most units blocking at once.
        /// </summary>
        (int standers, int unmarked, int mostBlocking) Stroll(int rules)
        {
            var c = Content();
            c.Units["warrior"]!["blocks"] = true;
            var (sim, id) = GarrisonNightTests.WithWarriors(3, c);
            sim.World.Rules = rules;
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            var w = sim.World;
            var cellOf = new Dictionary<int, int>(); var still = new Dictionary<int, int>();
            int standers = 0, unmarked = 0, most = 0;
            for (int t = 0; t < 20 * 20; t++)
            {
                sim.Tick();
                var soldiers = Soldiers(sim, id, "warrior");
                most = System.Math.Max(most, w.blockingCount);
                foreach (var u in soldiers)
                {
                    Assert.True(w.Units.TryResolve(u, out int s));
                    int cell = w.Grid.CellOf(w.Units.x[s], w.Units.y[s]);
                    bool standing = w.Units.state[s] != (byte)UnitState.Walking;
                    still[u] = standing && cellOf.TryGetValue(u, out int was) && was == cell ? still.GetValueOrDefault(u) + 1 : 0;
                    cellOf[u] = cell;
                    if (still[u] < 2 * SimTime.TicksPerSecond) continue;
                    standers++;
                    if (!soldiers.Contains(w.Grid.blocker[cell])) { unmarked++; if (unmarked <= 3) output.WriteLine($"  rules {rules} tick {t}: soldier {u} still on cell {cell} for {still[u]} ticks, mark {w.Grid.blocker[cell]}"); }
                }
            }
            output.WriteLine($"rules {rules}: reads of a warrior standing 2 s on a tile {standers}, of those unmarked {unmarked}, most units blocking at once {most}");
            return (standers, unmarked, most);
        }

        [Fact]
        public void Standing_warriors_of_a_blocking_kind_block_the_road()
        {
            var (standers, unmarked, most) = Stroll(World.RulesNow);
            Assert.True(standers > 20 * 3);   // they did stand (a stroll stops at each spot for seconds)
            Assert.Equal(0, unmarked);        // each one standing is on a tile marked as a soldier's obstacle: a monster's way goes round it or stops there
            Assert.Equal(3, most);
            var (oldStanders, oldUnmarked, oldMost) = Stroll(World.RulesSoldiersBlock - 1);
            Assert.True(oldStanders > 20 * 3);
            Assert.Equal(oldStanders, oldUnmarked);   // before: none of them marked
            Assert.Equal(0, oldMost);
        }
    }
}
