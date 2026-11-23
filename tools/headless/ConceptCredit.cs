#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his concepts page, card concepts-page): what each concept of a plan bot earned in a game. Every building and wall piece of the
    /// bot is credited to the concepts that made it what it is: the one that placed it ("plan" for the plan's own moves, or the concept that
    /// placed or changed it: spare, counter, camps, depot, belts) and each that rebuilt, upgraded or turned it to stone. A thing's kills, the
    /// damage it dealt and the damage it took are split evenly among them. Health mended goes to "repair" (the plan bot books it as it mends), and what a concept's function
    /// spent from the pile goes to it. Read from the game's own events: a hit names the building that dealt it, a death the last hit.
    /// </summary>
    public sealed class ConceptCredit
    {
        public sealed class Line
        {
            public float Kills, Dealt, Taken, Mended, Wood, Stone, Planks;
        }
        public readonly SortedDictionary<string, Line> By = new SortedDictionary<string, Line>(StringComparer.Ordinal);
        readonly Dictionary<int, List<string>> madeBy = new Dictionary<int, List<string>>();
        readonly Dictionary<int, int> lastHitBy = new Dictionary<int, int>();
        /// <summary>Asked for a thing this bot owns that has no concept yet: the concept that placed it, or null when it is not the bot's.</summary>
        public Func<int, string?>? PlacedBy;
        /// <summary>23 Nov: every event seen, passed on (the plan bot's per night numbers read them here).</summary>
        public Action<SimEvent>? Also;

        public Line Of(string concept) => By.TryGetValue(concept, out var l) ? l : By[concept] = new Line();

        /// <summary>A concept changed this thing (rebuilt, upgraded, turned to stone): from now on it shares its credit.</summary>
        public void Touched(int id, string concept)
        {
            var l = Concepts(id);
            if (l != null && !l.Contains(concept)) l.Add(concept);
        }

        List<string>? Concepts(int id)
        {
            if (madeBy.TryGetValue(id, out var l)) return l;
            var first = PlacedBy?.Invoke(id);
            if (first == null) return null;
            return madeBy[id] = new List<string> { first };
        }

        void Share(int id, Action<Line, float> give)
        {
            var l = Concepts(id);
            if (l == null) return;
            foreach (var c in l) give(Of(c), 1f / l.Count);
        }

        public void Observe(ReadOnlySpan<SimEvent> events)
        {
            foreach (var e in events)
            {
                Also?.Invoke(e);
                switch (e.Type)
                {
                    case CoreEvents.Hit:
                        if (Ids.Kind(e.Id) == Ids.KindEnemy)
                        {
                            if (e.Other != 0) { lastHitBy[e.Id] = e.Other; float a = e.Amount; Share(e.Other, (l, s) => l.Dealt += a * s); }
                        }
                        else if (Ids.Kind(e.Id) == Ids.KindBuilding || Ids.Kind(e.Id) == Ids.KindWall) { float a = e.Amount; Share(e.Id, (l, s) => l.Taken += a * s); }
                        break;
                    case CoreEvents.Died:
                        if (e.Other == 1 && lastHitBy.TryGetValue(e.Id, out int by)) { lastHitBy.Remove(e.Id); Share(by, (l, s) => l.Kills += s); }
                        break;
                }
            }
        }

        /// <summary>What a concept's function spent from the pile this call (its price paid), by item.</summary>
        public void Spent(string concept, int wood, int stone, int planks)
        {
            var l = Of(concept);
            l.Wood += Math.Max(0, wood); l.Stone += Math.Max(0, stone); l.Planks += Math.Max(0, planks);
        }
    }
}
