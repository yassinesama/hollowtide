#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his "supply takes time to arrive ... I don't want it to be stuck or build lumber jack non stop"; the concept learner's
    /// Scorer reads these): plain measured numbers about the game now, no "met or not" flag, read only. Supply counts what makers give a
    /// minute; projected counts what is ordered as there (makers and towers still rising). Each fact has a name the learner reads by.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>The game this bot plays (read only for a Scorer: the pile, the fire, the day).</summary>
        public Sim Game => sim;

        /// <summary>
        /// The facts' names, fixed before the game starts (the learner's weights are by name): per item that a maker gives or a tower eats
        /// (wood, plank, stone and what the rows add) supply, projected, lands and covers; dusk; towers; lines; need:&lt;need&gt; and
        /// acted:&lt;need&gt; for every need. Facts() gives exactly these, in this order.
        /// </summary>
        public static IReadOnlyList<(string Name, string What)> FactNames(Tables T, ICollection<string>? exclude = null)
        {
            // the order is the learner's: a new fact goes at the end of its area's list, in that area's file
            var names = new List<(string, string)>();
            SupplyNames(T, names);
            TowerNames(names);
            LineNames(names);
            NightNames(names);
            PlanNames(names);
            HeroNames(names);
            CarryNames(names);
            PlaceNames(names);
            HeroLifeNames(names);
            CoverNames(names);
            LacksNames(T, names);
            GarrisonNames(T, names);
            foreach (var (n, _) in Needs) names.Add((n, "how far this need is met, ordered things counted (1 or more: met)"));
            foreach (var (n, _) in Needs) names.Add(("acted:" + n, "1 when it acted today"));
            foreach (var (n, _) in Needs) names.Add(("spots:" + n.Substring(5), "how many more times this need can act now (0: it says no and is not scored)"));
            AnswerNames(T, names);
            return names;
        }
        static float NeutralOf(string name) =>
            name.StartsWith("supply:") || name.StartsWith("projected:") || name.StartsWith("line:balance") ? 1f : name.StartsWith("covers:") || name.StartsWith("raider:") ? 99f : 0f;

        IReadOnlyList<(string Name, string What)>? factNames;
        List<(string Name, string What, float Value)>? factsCache; long factsTick = -1;
        /// <summary>The facts now, exactly FactNames in its order; a neutral value where there is nothing yet (ratio 1, covers 99, else 0).</summary>
        public IReadOnlyList<(string Name, string What, float Value)> Facts()
        {
            // one measure a game tick: the learner's Scorer asks for the facts once per need it scores, all in the same tick (42 to 44 percent of
            // a training round was spent here); the same tick gives the same list, value for value
            if (factsTick == sim.TickCount && factsCache != null) return factsCache;
            factNames ??= FactNames(T, BarredKinds());
            Dictionary<string, float> have;
            keptFor = sim; keptLines = null;
            try { have = Measure().GroupBy(f => f.Name).ToDictionary(g => g.Key, g => g.First().Value); }
            finally { keptFor = null; keptLines = null; }
            factsCache = factNames.Select(n => (n.Name, n.What, have.TryGetValue(n.Name, out float v) ? v : NeutralOf(n.Name))).ToList();
            factsTick = sim.TickCount;
            return factsCache;
        }

        /// <summary>The facts measured now, past the tick's cache (for the test that the cache changes no value).</summary>
        public IReadOnlyList<(string Name, string What, float Value)> FactsFresh() { factsCache = null; return Facts(); }

        List<(string Name, string What, float Value)> Measure()
        {
            var facts = new List<(string, string, float)>(); var w = sim.World;
            // the order of these matters where one reads another's last measure (the cover facts read the planner's rows)
            var (giveAll, useAll) = MeasureSupply(facts);
            MeasureTowers(facts);
            MeasureLines(facts, giveAll, useAll);
            MeasureNights(facts);
            MeasurePlan(facts);
            MeasureHero(facts);
            MeasureCarry(facts);
            MeasurePlaces(facts);
            MeasureHeroLife(facts);
            MeasureCover(facts);
            MeasureWallsAndSteps(facts);
            MeasureWallFacts(facts);
            MeasureGarrison(facts);
            int ours = 0, whole = 0, standing = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s]; var k = T.Buildings[b.Kind];
                if (k.Role == BuildingRole.Sink || k.Role == BuildingRole.Merge) continue;
                ours++;
                if (!b.Wrecked) standing++;
                if (!b.Wrecked && b.Hp >= SenseRules.RepairBelow * b.MaxHp) whole++;
            }
            facts.Add(("need:repair", "", ours == 0 ? 1f : whole / (float)ours));
            int lostWalls = sim.World.Ruins.Count;   // a lost wall piece counts as one thing to put back
            facts.Add(("need:rebuild", "", ours + lostWalls == 0 ? 1f : standing / (float)(ours + lostWalls)));
            facts.Add(("need:grow", "", sim.Check(new GrowHearthfire()).Ok ? 0f : 1f));
            foreach (var (n, _) in Needs) facts.Add(("spots:" + n.Substring(5), "", SpotsLeft(n)));
            foreach (var (n, _) in Needs)
            {
                bool acted = actedDay.TryGetValue(n, out int d) && d == St.Clock.Day
                    || NeedOfConcept.Any(kv => kv.Value == n && actedDay.TryGetValue(kv.Key, out int d2) && d2 == St.Clock.Day);
                facts.Add(("acted:" + n, "", acted ? 1f : 0f));
            }
            MeasureAnswers(facts);
            return facts;
        }

        static float Ratio(float a, float b) => b <= 0 ? (a > 0 ? 9.99f : 1f) : Math.Min(9.99f, a / b);

        /// <summary>A tower's wood feed item when it has one, else its first feed.</summary>
        int FeedItem(BuildingKind k)
        {
            if (k.FeedByItem == null) return -1;
            int wood = T.Items.Find("wood");
            if (wood >= 0 && wood < k.FeedByItem.Length && k.FeedByItem[wood] != null) return wood;
            for (int i = 0; i < k.FeedByItem.Length; i++) if (k.FeedByItem[i] != null) return i;
            return -1;
        }
        /// <summary>A rising extractor has no node yet: a lumber camp gives wood, anything else counts once it stands.</summary>
        int ItemOfExtractor(BuildingKind k) => k.Name == "lumber_camp" ? T.Items.Find("wood") : -1;
        bool Full(int towerId)
        {
            if (!sim.World.Buildings.TryResolve(towerId, out int s)) return false;
            var b = sim.World.Buildings.items[s]; var k = T.Buildings[b.Kind];
            int item = FeedItem(k);
            if (item < 0 || b.Shots == null || item >= b.Shots.Length) return false;
            return b.Shots[item] + k.FeedByItem[item].ShotsPerItem > sim.World.StoreOf(b, k, item);   // 26 Nov (FTT-168): the rules' store, step included
        }
    }
}
