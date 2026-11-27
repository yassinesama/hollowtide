using System;
using System.Collections.Generic;
using Hollowtide.Headless;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// 27 Nov, FTT-340 (his "slow down enemies and kill those that raid"): the garrisons' terms of the reward, from the bot's night record
    /// (PlanBot.NightLine, tools/headless/PlanBot.Nights.Garrison.cs). Earns: the seconds of monster walk soldiers took away in a barracks' ring,
    /// and the raiders soldiers killed. Costs, a little: the fish and the soldiers' gear spent since the night before. Numbers from reward.json.
    /// make concept-learner-chunk ARGS="reward-test" checks the three on made up nights.
    /// </summary>
    public static class GarrisonReward
    {
        /// <summary>The three terms for one night, through the reward's own earn (E) and cost (C); the sum they add to the score.</summary>
        public static double Terms(PlanBot.NightLine b, Func<string, double, double> E, Func<string, double, double> C)
        {
            var rw = Games.RW;
            return E("soldier-slowdown", Math.Min(rw.SoldierSlowMost, b.SoldierSlowSeconds / rw.SoldierSlowPer))
                 + E("raiders-killed-by-soldiers", Math.Min(rw.RaidersKilledMost, rw.PerRaiderKilled * b.RaidersKilledBySoldiers))
                 - C("fish-and-gear", Math.Min(rw.FishGearMost, (b.FishSpent + b.GearSpent) / rw.FishGearPer));
        }

        /// <summary>Made up nights against the file's numbers: nothing pays nothing, a night pays each term by its rule, a big night stops at each cap.</summary>
        public static int Test()
        {
            var rw = Games.RW; int failed = 0;
            void Check(string name, PlanBot.NightLine n, double slow, double kills, double cost)
            {
                var terms = new Dictionary<string, double>();
                double E(string k, double v) { terms[k] = terms.GetValueOrDefault(k) + v; return v; }
                double C(string k, double v) { terms[k] = terms.GetValueOrDefault(k) - v; return v; }
                double sum = Terms(n, E, C);
                var got = (terms.GetValueOrDefault("soldier-slowdown"), terms.GetValueOrDefault("raiders-killed-by-soldiers"), terms.GetValueOrDefault("fish-and-gear"));
                bool ok = Math.Abs(got.Item1 - slow) < 1e-9 && Math.Abs(got.Item2 - kills) < 1e-9 && Math.Abs(got.Item3 + cost) < 1e-9 && Math.Abs(sum - (slow + kills - cost)) < 1e-9;
                Console.WriteLine(ok ? $"ok   reward {name}" : $"FAIL reward {name}: slowdown {got.Item1}, raiders {got.Item2}, fish and gear {got.Item3}; want {slow}, {kills}, {-cost}");
                if (!ok) failed++;
            }
            Check("garrison nothing-pays-nothing", new PlanBot.NightLine(), 0, 0, 0);
            Check("garrison pays-by-the-rule", new PlanBot.NightLine { SoldierSlowSeconds = 10, RaidersKilledBySoldiers = 3, FishSpent = 30, GearSpent = 70 },
                Math.Min(rw.SoldierSlowMost, 10 / rw.SoldierSlowPer), Math.Min(rw.RaidersKilledMost, 3 * rw.PerRaiderKilled), Math.Min(rw.FishGearMost, 100 / rw.FishGearPer));
            Check("garrison stops-at-the-caps", new PlanBot.NightLine { SoldierSlowSeconds = 1e6f, RaidersKilledBySoldiers = 100000, FishSpent = 1000000, GearSpent = 0 },
                rw.SoldierSlowMost, rw.RaidersKilledMost, rw.FishGearMost);
            Console.WriteLine(failed == 0 ? "reward tests: all pass" : $"reward tests: {failed} failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
