#nullable enable
using System;

namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, rules 123 (FTT-077, docs/why/Depot.md, his words in docs/briefs/BRIEF-storehouse.md): a store holds its own stock. A store
    /// kind with StoreMax holds one kind of thing in Building.Stock (the first that came in, until it is empty) up to its step's StoreMax, and
    /// gives it out on any belt drawn out of it. The pile stays the total over the goal and every store, so every reader of it (prices, the
    /// top bar, the bills) is unchanged; the goal's share is what no store holds. A spend takes the goal's share first, then the stores in slot
    /// order. The goal and a store kind without StoreMax take everything into the pile, as before (his call, 26 Nov: "don't limit the main and
    /// global inventory, only those cache storages"). Building.Stock is saved; the kind is the item it holds.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>This store kind holds its own stock under these rules.</summary>
        public bool OwnStore(BuildingKind k) => Rules >= RulesStoreStock && k.Role == BuildingRole.Storehouse && k.StoreMax > 0;

        /// <summary>The most this store holds: the last step it took that names a StoreMax, else its kind's.</summary>
        public int StoreMaxOf(in Building b, BuildingKind k)
        {
            int n = k.Tiers == null ? 0 : Math.Min(TierCount(b.Id), k.Tiers.Length);
            for (int i = n - 1; i >= 0; i--) if (k.Tiers![i].StoreMax > 0) return k.Tiers[i].StoreMax;
            return k.StoreMax;
        }

        /// <summary>The thing this store holds now, -1 when it is empty (its kind is free).</summary>
        public static int StoreKindOf(in Building b)
        {
            if (b.StockTotal <= 0) return -1;
            for (int i = 0; i < b.Stock.Length; i++) if (b.Stock[i] > 0) return i;
            return -1;
        }

        /// <summary>How many of this thing every store holds together.</summary>
        public int StoredIn(int item)
        {
            if (Rules < RulesStoreStock) return 0;
            int n = 0;
            for (int s = 0; s < Buildings.High; s++)
                if (Buildings.IsAlive(s) && OwnStore(Tables.Buildings[Buildings.items[s].Kind])) n += Buildings.items[s].Stock[item];
            return n;
        }

        /// <summary>The goal's share of the pile: what no store holds.</summary>
        public int FireShare(int item) => pile[item] - StoredIn(item);

        /// <summary>A store's Accepts: a store with its own stock takes its one kind up to its StoreMax; any other store (the goal) takes all.</summary>
        bool StoreTakes(in Building b, BuildingKind k, int item)
            => !OwnStore(k) || (b.StockTotal < StoreMaxOf(b, k) && StoreTakesKind(b, item));

        /// <summary>Room aside, does this store take this kind: a store with its own stock only the thing it holds (any when empty), the goal all.</summary>
        public bool StoreTakesKind(in Building b, int item)
            => !OwnStore(Tables.Buildings[b.Kind]) || b.StockTotal == 0 || b.Stock[item] > 0;

        /// <summary>FTT-124 (his words: a hand "takes only what this storehouse holds"): how many of this thing a hand can take out here.
        /// A store with its own stock gives only its stock; the goal gives from the pile.</summary>
        public int TakeableAt(in Building b, int item) => OwnStore(Tables.Buildings[b.Kind]) ? b.Stock[item] : pile[item];

        /// <summary>One of this thing taken out here by hand: from this store's own stock, or from the pile at the goal.</summary>
        public void TakeOneAt(ref Building b, int item, int byId, Vec2 at)
        {
            if (OwnStore(Tables.Buildings[b.Kind])) StoreMove(ref b, item, -1);
            else AddToPile(item, -1, byId, at);
        }

        /// <summary>The one door of a store's stock: the stock and the pile move together, logged like any change of the pile.</summary>
        internal void StoreMove(ref Building b, int item, int delta)   // internal: the admin's DebugFillStore (FTT-156) goes through it too
        {
            if (delta == 0) return;
            b.Stock[item] += delta;
            b.StockTotal += delta;
            pile[item] += delta;
            LogPile(item, delta, b.Id, b.Pos);
        }

        /// <summary>An item a belt or a carrier hands a store: into its own stock, or the pile for the goal (and any store before rules 123).</summary>
        void PutInStore(ref Building b, BuildingKind k, int item)
        {
            if (OwnStore(k)) StoreMove(ref b, item, 1);
            else AddToPile(item, 1, b.Id, b.Pos);
        }

        /// <summary>Before a spend of this many: what the goal's share does not cover leaves the stores' stock, in slot order (the pile drops after).</summary>
        void DrainStores(int item, int spend)
        {
            if (Rules < RulesStoreStock || spend <= 0) return;
            int over = spend - Math.Max(0, FireShare(item));
            for (int s = 0; s < Buildings.High && over > 0; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref Building b = ref Buildings.items[s];
                if (!OwnStore(Tables.Buildings[b.Kind]) || b.Stock[item] <= 0) continue;
                int take = Math.Min(over, b.Stock[item]);
                b.Stock[item] -= take; b.StockTotal -= take; over -= take;
            }
        }

        /// <summary>A store gone: lost, its stock leaves the pile with it; kept (taken down by hand), the stock stays in the pile at the goal.</summary>
        void EmptyStore(ref Building b, bool keep)
        {
            if (!OwnStore(Tables.Buildings[b.Kind])) return;
            for (int i = 0; i < b.Stock.Length; i++)
            {
                if (b.Stock[i] == 0) continue;
                if (keep) { b.StockTotal -= b.Stock[i]; b.Stock[i] = 0; }
                else StoreMove(ref b, i, -b.Stock[i]);
            }
        }

        /// <summary>The buildings that give out what they hold: an unloader from the pile, a store with its own stock from it.</summary>
        void StepGivers(ref Building b, BuildingKind k, float dt)
        {
            if (k.Role == BuildingRole.Unloader) StepGiveOut(ref b, k, dt, fromStock: false);
            else if (OwnStore(k)) StepGiveOut(ref b, k, dt, fromStock: true);
        }

        /// <summary>
        /// One tick of giving out, shared by the unloader (from the pile, its picked item) and a store (from its own stock, the thing it holds,
        /// only while a belt leads out of it): about one item every SecondsPerItem into its output, which the belts carry away. From rules 125
        /// (FTT-136, his ask on FTT-112: "have upgrade so it unload faster") its step's rateScale divides that time, as a tower's divides its reload.
        /// </summary>
        /// <summary>
        /// Rules 164 (30 Nov, his game: copper from an unloader into a storehouse stayed at 1 while copper kept coming in): an unloader takes
        /// only what the fire holds, never a storehouse's stock, which gives itself out on its own belt. Before it, an unloader with the fire
        /// empty drained the storehouses, the one its belt fills too, so the same items went round and the count never grew.
        /// </summary>
        public const int RulesUnloaderFire = 164;

        /// <summary>What an unloader may take of an item: the pile before rules 164, the fire's share from it.</summary>
        int UnloaderHas(int item) => Rules >= RulesUnloaderFire ? Math.Max(0, FireShare(item)) : pile[item];

        void StepGiveOut(ref Building b, BuildingKind k, float dt, bool fromStock)
        {
            int item = fromStock ? StoreKindOf(b) : b.UnloaderItem;
            int have = item < 0 ? 0 : fromStock ? b.Stock[item] : UnloaderHas(item);
            b.Stall = b.Paused ? StallReason.Paused
                : item < 0 ? (fromStock ? StallReason.NoInput : StallReason.NothingPicked)
                : have < 1 ? StallReason.PileEmpty
                : fromStock && b.OutWayCount == 0 ? StallReason.NoWayOut   // a store with no belt out keeps its stock: nothing is full
                : CountedOut(b) >= k.OutputCap ? StallReason.OutputFull : StallReason.None;
            if (b.Stall != StallReason.None) { b.ExtractCarry = 0; b.Progress = 0; return; }
            b.ExtractCarry += dt * GiveRateScale(b) / Math.Max(0.01f, k.SecondsPerItem);
            b.Progress = b.ExtractCarry;
            while (b.ExtractCarry >= 1f && (fromStock ? b.Stock[item] : UnloaderHas(item)) >= 1 && CountedOut(b) < k.OutputCap)
            {
                b.ExtractCarry -= 1f;
                if (fromStock) StoreMove(ref b, item, -1); else AddToPile(item, -1, b.Id, b.Pos);
                b.Out[item]++;
                b.OutTotal++;
            }
        }
    }
}
