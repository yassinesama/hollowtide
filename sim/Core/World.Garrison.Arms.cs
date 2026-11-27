#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-330 (his answer on FTT-306: iron on the belt arms the next warriors). A garrison whose row writes "ironArms" makes its entry
    /// ArmsEntry as an ArmsUnit (the better unit) when, as one of that entry is done, its ArmsIn items are in the hopper: those are taken and
    /// the better unit comes out instead; without them a plain one. The better unit counts as one of that entry everywhere (EntryOf): its
    /// wanted and alive counts, going in by day and coming out again as the better unit (armedInside keeps how many of the ones inside are).
    /// The barracks takes the extra items while that entry still misses soldiers, ArmsInCount for each.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>A garrison barracks' id to how many of its ArmsEntry soldiers inside are the better unit.</summary>
        [SaveAdded(46)] internal Dictionary<int, int>? armedInside;

        /// <summary>Of this item, what the arms still need: ArmsInCount for each soldier of the armed entry still to make, the one being made too.</summary>
        int ArmsNeeds(in Building b, BuildingKind k, int item)
        {
            if (k.ArmsUnit < 0) return 0;
            int i = Array.IndexOf(k.ArmsIn, item);
            if (i < 0) return 0;
            return (GarrisonMissing(b, k, k.ArmsEntry) + (b.Recipe == k.ArmsEntry ? 1 : 0)) * k.ArmsInCount[i];
        }

        /// <summary>The unit kind this barracks makes now for its recipe being done: the better unit when it arms that entry and its items are in.</summary>
        int ArmsFor(in Building b, BuildingKind k, int unitKind)
        {
            if (k.ArmsUnit < 0 || b.Recipe != k.ArmsEntry) return unitKind;
            for (int i = 0; i < k.ArmsIn.Length; i++) if (b.Stock[k.ArmsIn[i]] < k.ArmsInCount[i]) return unitKind;
            return k.ArmsUnit;
        }

        /// <summary>A unit of this kind was just made: when it is the better unit, its extra items are taken from the hopper.</summary>
        void TakeArms(ref Building b, BuildingKind k, int madeKind)
        {
            if (k.ArmsUnit < 0 || madeKind != k.ArmsUnit) return;
            for (int i = 0; i < k.ArmsIn.Length; i++) { b.Stock[k.ArmsIn[i]] -= k.ArmsInCount[i]; b.StockTotal -= k.ArmsInCount[i]; CountRate(ref b, 1, k.ArmsIn[i], k.ArmsInCount[i]); }
        }

        /// <summary>One of the better unit went inside this barracks.</summary>
        void ArmedIn(int barracksId, BuildingKind k, int unitKind)
        {
            if (k.ArmsUnit < 0 || unitKind != k.ArmsUnit) return;
            armedInside ??= new Dictionary<int, int>();
            armedInside.TryGetValue(barracksId, out int n);
            armedInside[barracksId] = n + 1;
        }

        /// <summary>The kind the next one of this entry comes out as: the better unit while some of the ones inside are, counted off.</summary>
        int ArmedOut(int barracksId, BuildingKind k, int entry)
        {
            if (k.ArmsUnit < 0 || entry != k.ArmsEntry || armedInside == null || !armedInside.TryGetValue(barracksId, out int n) || n <= 0) return k.Recipes[entry].UnitKind;
            armedInside[barracksId] = n - 1;
            return k.ArmsUnit;
        }
    }
}
