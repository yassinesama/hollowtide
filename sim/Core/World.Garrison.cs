#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-307 (his idea of 26 Nov, card FTT-303; his answer FTT-305): a barracks whose row lists a "garrison" keeps soldiers instead of
    /// sending units out by turns. Each entry of the list (a unit, its most, the fire level it starts from, what one costs, its seconds) is a unit
    /// recipe of the barracks, in the list's order. The barracks keeps a wanted count per entry (0 to its most, the most for a new barracks) and
    /// makes the first entry, in that order, that has fewer alive than wanted, is open at the fire's level and has its items in. A dead soldier is
    /// made again the same way; wanting fewer than are alive sends nobody away. It takes an item only while that item is still needed to reach
    /// the wanted counts, up to its hopper. Soldiers do not count against the fire's unit cap. The old recipes still work for a row without it.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>A garrison barracks' id to its wanted count per garrison entry; absent: the most of every entry.</summary>
        [SaveAdded(41)] internal Dictionary<int, int[]>? garrisonWanted;

        /// <summary>A soldier's unit id to the id of the barracks that made it.</summary>
        [SaveAdded(41)] internal Dictionary<int, int>? soldierOf;

        /// <summary>Whether this entry of a garrison may be made at the fire's level now.</summary>
        bool GarrisonOpen(Recipe r) => r.FromLevel <= UnlockLevel && RecipeOpen(r);

        /// <summary>The wanted count of this entry of this barracks.</summary>
        public int GarrisonWanted(int barracksId, int entry, BuildingKind k) =>
            garrisonWanted != null && garrisonWanted.TryGetValue(barracksId, out var w) && entry < w.Length ? w[entry] : k.Recipes[entry].Max;

        /// <summary>Sets the wanted count of one entry; false when it is not a garrison barracks, no such entry or the count is outside 0 to its most.</summary>
        public bool SetGarrisonWanted(int barracksId, int entry, int count)
        {
            if (!Buildings.TryResolve(barracksId, out int s)) return false;
            var k = Tables.Buildings[Buildings.items[s].Kind];
            if (!k.Garrison || entry < 0 || entry >= k.Recipes.Length || count < 0 || count > k.Recipes[entry].Max) return false;
            garrisonWanted ??= new Dictionary<int, int[]>();
            if (!garrisonWanted.TryGetValue(barracksId, out var w))
            {
                w = new int[k.Recipes.Length];
                for (int i = 0; i < w.Length; i++) w[i] = k.Recipes[i].Max;
                garrisonWanted[barracksId] = w;
            }
            w[entry] = count;
            return true;
        }

        /// <summary>This barracks' living soldiers of this unit kind, out on the map or inside (FTT-323).</summary>
        // FTT-330: the better unit of an armed entry counts as one of it (EntryOf).
        public int GarrisonAlive(int barracksId, int unitKind)
        {
            var k = Buildings.TryResolve(barracksId, out int bs) ? Tables.Buildings[Buildings.items[bs].Kind] : null;
            int e = k != null ? EntryOf(k, unitKind) : -1;
            int n = e >= 0 ? GarrisonInside(barracksId, e) : 0;
            if (soldierOf == null) return n;
            for (int s = 0; s < Units.High; s++)
                if (Units.IsAlive(s) && (Units.kind[s] == unitKind || (e >= 0 && EntryOf(k!, Units.kind[s]) == e)) && soldierOf.TryGetValue(Units.IdOf(s), out int by) && by == barracksId) n++;
            return n;
        }

        /// <summary>Of this entry, how many more must be started to reach its wanted count (the one being made counted as there).</summary>
        int GarrisonMissing(in Building b, BuildingKind k, int entry)
        {
            if (!GarrisonOpen(k.Recipes[entry])) return 0;
            int have = GarrisonAlive(b.Id, k.Recipes[entry].UnitKind) + (b.Recipe == entry ? 1 : 0);
            return Math.Max(0, GarrisonWanted(b.Id, entry, k) - have);
        }

        /// <summary>How many of this item the garrison still needs to reach its wanted counts, counting none of what it holds.</summary>
        public int GarrisonNeeds(in Building b, BuildingKind k, int item)
        {
            int n = 0;
            for (int r = 0; r < k.Recipes.Length; r++)
                for (int i = 0; i < k.Recipes[r].In.Length; i++)
                    if (k.Recipes[r].In[i] == item) n += GarrisonMissing(b, k, r) * k.Recipes[r].InCount[i];
            return n + ArmsNeeds(b, k, item);   // FTT-330: and the arms of the soldiers still to make
        }

        /// <summary>A garrison takes an item while it is still needed and its hopper has room.</summary>
        // FTT-324: its fed item while what it fed is under the soldiers wanted (World.Garrison.Fed.cs).
        bool GarrisonTakes(in Building b, BuildingKind k, int item) => item == k.FedItem ? FedTakes(b, k) : b.Stock[item] < Math.Min(k.CapOf(item), GarrisonNeeds(b, k, item));

        /// <summary>The entry a garrison starts now: the first in order still missing with its items in; -1 none.</summary>
        int GarrisonPick(in Building b, BuildingKind k)
        {
            if (Units.slots.IsFull) return -1;
            for (int r = 0; r < k.Recipes.Length; r++)
            {
                var rec = k.Recipes[r];
                if (GarrisonMissing(b, k, r) == 0) continue;
                bool ok = true;
                for (int i = 0; i < rec.In.Length; i++) if (b.Stock[rec.In[i]] < rec.InCount[i]) { ok = false; break; }
                if (ok) return r;
            }
            return -1;
        }

        /// <summary>Marks a unit just made as this barracks' soldier, forgetting the soldiers no longer alive.</summary>
        void MarkSoldier(int unitId, int barracksId)
        {
            soldierOf ??= new Dictionary<int, int>();
            if (soldierOf.Count > 0)
            {
                var gone = new List<int>();
                foreach (var kv in soldierOf) if (!Units.TryResolve(kv.Key, out _)) gone.Add(kv.Key);
                foreach (int id in gone) soldierOf.Remove(id);
            }
            soldierOf[unitId] = barracksId;
            DoorOf(barracksId, out _);   // FTT-323: its door kept, for when the barracks is gone
        }

        /// <summary>Whether this unit is a garrison soldier (not counted against the unit cap).</summary>
        public bool IsSoldier(int unitId) => soldierOf != null && soldierOf.ContainsKey(unitId);
    }
}
