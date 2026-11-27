#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-324 (his rule: the fed item that came in during the past minute sets how many soldiers you can have, so more of it makes
    /// a bigger army; his words are on the card). A garrison whose row writes "fed" counts the FedItem that came into it (Insert: by belt, from
    /// beside a belt, or carried in by hand) during the last FedWindowSeconds; that count times SoldiersPerItem of its soldiers may be out,
    /// in the garrison list's order. The others stay inside, kept; one out past the count walks back in (StepSoldiers). It takes the item only
    /// while that count is under the soldiers wanted (the open entries' wanted counts), so a belt of it goes on past a fed barracks. The item is
    /// eaten as it comes: it is never stock and never the price of a soldier.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>A fed barracks' id to the ticks its fed item came in, oldest first, only those still inside the window.</summary>
        [SaveAdded(44)] internal Dictionary<int, int[]>? fedTicks;

        /// <summary>Scratch: soldiers out past their barracks' fed count this tick; they walk back in.</summary>
        [NotSaved] HashSet<int>? overFedScratch;

        int FedWindowTicks(BuildingKind k) => (int)Math.Ceiling(k.FedWindowSeconds * SimTime.TicksPerSecond);

        /// <summary>How many of its fed item came into this barracks during its window; 0 when not fed.</summary>
        public int FedCount(int barracksId)
        {
            if (fedTicks == null || !fedTicks.TryGetValue(barracksId, out var ticks) || !Buildings.TryResolve(barracksId, out int bs)) return 0;
            int from = Tick - FedWindowTicks(Tables.Buildings[Buildings.items[bs].Kind]), n = 0;
            foreach (int t in ticks) if (t > from) n++;
            return n;
        }

        /// <summary>How many of this barracks' soldiers its fed item feeds now; int.MaxValue for a garrison that is not fed.</summary>
        public int FedSoldiers(int barracksId, BuildingKind k) => k.FedItem < 0 ? int.MaxValue : FedCount(barracksId) * k.SoldiersPerItem;

        /// <summary>The soldiers wanted, of the entries open at the fire's level.</summary>
        int WantedSoldiers(in Building b, BuildingKind k)
        {
            int n = 0;
            for (int r = 0; r < k.Recipes.Length; r++) if (GarrisonOpen(k.Recipes[r])) n += GarrisonWanted(b.Id, r, k);
            return n;
        }

        /// <summary>A fed barracks takes its item while what it fed is under the soldiers wanted.</summary>
        bool FedTakes(in Building b, BuildingKind k) => FedSoldiers(b.Id, k) < WantedSoldiers(b, k);

        /// <summary>One of its fed item came in now: counted, the ones past the window forgotten.</summary>
        void FedOne(int barracksId, BuildingKind k)
        {
            fedTicks ??= new Dictionary<int, int[]>();
            int from = Tick - FedWindowTicks(k);
            var kept = new List<int>();
            if (fedTicks.TryGetValue(barracksId, out var old)) foreach (int t in old) if (t > from) kept.Add(t);
            kept.Add(Tick);
            fedTicks[barracksId] = kept.ToArray();
        }

        /// <summary>How many of this barracks' soldiers are out on the map.</summary>
        int SoldiersOut(int barracksId)
        {
            if (soldierOf == null) return 0;
            int n = 0;
            foreach (var kv in soldierOf) if (kv.Value == barracksId && Units.TryResolve(kv.Key, out int s) && Units.hp[s] > 0) n++;
            return n;
        }

        /// <summary>Before the soldiers step: per fed barracks standing, those out past its fed count, the last of the list's order first.</summary>
        HashSet<int>? OverFed()
        {
            if (soldierOf == null || soldierOf.Count == 0) return null;
            var over = overFedScratch ??= new HashSet<int>();
            over.Clear();
            for (int bs = 0; bs < Buildings.High; bs++)
            {
                if (!Buildings.IsAlive(bs) || Buildings.items[bs].Wrecked) continue;
                var k = Tables.Buildings[Buildings.items[bs].Kind];
                if (!k.Garrison || k.FedItem < 0) continue;
                int id = Buildings.items[bs].Id, keep = FedSoldiers(id, k);
                for (int r = 0; r < k.Recipes.Length; r++)
                    for (int s = 0; s < Units.High; s++)
                    {
                        if (!Units.IsAlive(s) || Units.hp[s] <= 0 || Units.kind[s] != k.Recipes[r].UnitKind || !soldierOf.TryGetValue(Units.IdOf(s), out int home) || home != id) continue;
                        if (keep > 0) keep--; else over.Add(Units.IdOf(s));
                    }
            }
            return over.Count > 0 ? over : null;
        }
    }
}
