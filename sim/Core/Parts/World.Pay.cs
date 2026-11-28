using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public sealed partial class World
    {
        // ----- the pile -----

        public ReadOnlySpan<int> Pile => pile;
        public int PileOf(int item) => pile[item];
        /// <summary>
        /// When set, every change to the pile is written here as a PileAdded or PileSpent event: Id where the items came from or went to
        /// (a building, belt piece, splitter, wall, unit, or 0), Kind the item, Other and Amount the count, Pos that place.
        /// </summary>
        public EventBuffer PileLog;

        void LogPile(int item, int count, int otherId, Vec2 pos)
        {
            if (PileLog == null || count == 0) return;
            PileLog.Add(count > 0 ? CoreEvents.PileAdded : CoreEvents.PileSpent, otherId, item, Math.Abs(count), Math.Abs(count), pos);
        }

        /// <summary>Adds (or with a negative count takes) items; otherId and pos say where they came from or went to.</summary>
        public void AddToPile(int item, int count, int otherId = 0, Vec2 pos = default) { if (count < 0 && !EndlessPile) DrainStores(item, -count); if (count >= 0 || !EndlessPile) pile[item] += count; LogPile(item, count, otherId, pos); }

        /// <summary>Admin (9 Nov, the belt test bed): while on, a spend is logged but the pile never drops, so a layout runs on a full store.</summary>
        public bool EndlessPile;

        /// <summary>
        /// Refined pays double (Yassine, 11 Nov; before, 8 Nov, a plank paid one wood): where a cost asks for a raw item that has a refined form
        /// (a pair set by the game layer: wood and plank, stone and block), the pile pays the raw first and covers what is missing with the
        /// refined at StandInRate raw each, rounded up (3 wood short takes 2 planks, the half left over is spent). Only the refined the cost does
        /// not itself ask for stands in. What the refined paid for a thing is remembered under its id and comes back first on a refund.
        /// WoodItem and StandInItem are the first pair (kept for the callers that name wood).
        /// </summary>
        public int WoodItem = -1, StandInItem = -1;
        /// <summary>17 Nov, rules 24 (content 77b3db4: planks back, their own item in the fire's level 2 bill): a plank no longer pays for wood; before, StandInItem.</summary>
        public int PaysStandIn => Rules >= RulesPlanksOwn ? -1 : StandInItem;
        /// <summary>Every pair after the first: RawItems[i] is paid with RefinedItems[i]. Set by the game layer.</summary>
        public int[] RawItems = new int[0], RefinedItems = new int[0];
        public int StandInRate = 2;
        readonly System.Collections.Generic.Dictionary<long, int> refinedIn = new System.Collections.Generic.Dictionary<long, int>();

        static long PaidKey(int id, int raw) => ((long)id << 20) ^ (uint)raw;

        /// <summary>The refined item that stands in for this raw one, or -1.</summary>
        public int RefinedOf(int raw)
        {
            if (raw < 0) return -1;
            if (raw == WoodItem) return PaysStandIn;
            for (int i = 0; i < RawItems.Length; i++) if (RawItems[i] == raw) return RefinedItems[i];
            return -1;
        }

        /// <summary>Refined items needed to cover this much missing raw.</summary>
        int RefinedToCover(int missingRaw) => missingRaw <= 0 ? 0 : (missingRaw + StandInRate - 1) / StandInRate;

        /// <summary>The planks paid in place of wood for this thing, still to give back on a refund.</summary>
        public int PlanksPaidFor(int id) => RefinedPaidFor(id, WoodItem);

        public int RefinedPaidFor(int id, int raw) => refinedIn.TryGetValue(PaidKey(id, raw), out int n) ? n : 0;

        /// <summary>How many planks would stand in for this cost's wood right now (0 when the pile's wood covers it or there is no stand in).</summary>
        public int StandInFor(Cost c, float scale = 1f) => StandInFor(c, WoodItem, scale);

        /// <summary>How many refined would stand in for this cost's raw item right now.</summary>
        public int StandInFor(Cost c, int raw, float scale = 1f)
        {
            int refined = RefinedOf(raw);
            if (refined < 0) return 0;
            int need = 0, own = 0;
            for (int i = 0; i < c.Items.Length; i++)
            {
                if (c.Items[i] == raw) need += Need(c.Counts[i], scale);
                else if (c.Items[i] == refined) own += Need(c.Counts[i], scale);
            }
            return Math.Max(0, Math.Min(RefinedToCover(need - Math.Min(need, pile[raw])), pile[refined] - own));
        }

        /// <summary>Raw plus what the refined this cost does not itself need can pay of it.</summary>
        int RawAvailable(Cost c, int raw, float scale)
        {
            int refined = RefinedOf(raw);
            if (refined < 0) return pile[raw];
            int own = 0;
            for (int i = 0; i < c.Items.Length; i++) if (c.Items[i] == refined) own += Need(c.Counts[i], scale);
            return pile[raw] + Math.Max(0, pile[refined] - own) * StandInRate;
        }

        public bool CanAfford(Cost c, float scale = 1f) => MissingReason(c, scale) == null;

        /// <summary>12 Nov: what the pile lacks of a cost, item name to count (wood counts the planks that stand in), or null when it has it all.</summary>
        public Dictionary<string, int> MissingOf(Cost c, float scale = 1f)
        {
            Dictionary<string, int> m = null;
            for (int i = 0; i < c.Items.Length; i++)
            {
                int lacks = Need(c.Counts[i], scale) - RawAvailable(c, c.Items[i], scale);
                if (lacks > 0) (m = m ?? new Dictionary<string, int>())[Tables.Items[c.Items[i]]] = lacks;
            }
            return m;
        }

        /// <summary>The short reason when the pile is short, like not_enough_wood (wood and planks together short), or null.</summary>
        public string MissingReason(Cost c, float scale = 1f)
        {
            for (int i = 0; i < c.Items.Length; i++)
                if (RawAvailable(c, c.Items[i], scale) < Need(c.Counts[i], scale)) return "not_enough_" + Tables.Items[c.Items[i]];
            return null;
        }

        /// <summary>
        /// MissingReason for one more cost after what owed already holds (per item, earlier costs of the same group not yet paid): null when the
        /// pile covers them all, and then this cost is added to owed. Refined stands in for raw as in Pay.
        /// </summary>
        public string MissingReasonAfter(Cost c, float scale, int[] owed)
        {
            for (int i = 0; i < c.Items.Length; i++)
            {
                int item = c.Items[i], need = Need(c.Counts[i], scale);
                int have = pile[item] - owed[item];
                int refined = RefinedOf(item);
                if (refined >= 0) have += Math.Max(0, pile[refined] - owed[refined]) * StandInRate;
                if (have < need) return "not_enough_" + Tables.Items[item];
            }
            for (int i = 0; i < c.Items.Length; i++) owed[c.Items[i]] += Need(c.Counts[i], scale);
            return null;
        }

        public void Pay(Cost c, float scale = 1f, int toId = 0, Vec2 toPos = default)
        {
            // Everything without a stand in first, so a cost that also wants planks keeps its own.
            for (int i = 0; i < c.Items.Length; i++) if (RefinedOf(c.Items[i]) < 0) AddToPile(c.Items[i], -Need(c.Counts[i], scale), toId, toPos);
            for (int i = 0; i < c.Items.Length; i++) if (RefinedOf(c.Items[i]) >= 0) PayRaw(c.Items[i], Need(c.Counts[i], scale), toId, toPos);
        }

        /// <summary>Takes this much wood from the pile, planks for what the wood does not cover, and remembers the planks under toId.</summary>
        public void PayWood(int need, int toId, Vec2 toPos) => PayRaw(WoodItem, need, toId, toPos);

        /// <summary>Takes this much of a raw item, its refined form for what the raw does not cover (StandInRate each, rounded up), remembered under toId.</summary>
        public void PayRaw(int raw, int need, int toId, Vec2 toPos)
        {
            int refined = RefinedOf(raw);
            int fromRaw = refined < 0 ? need : Math.Min(need, Math.Max(0, pile[raw]));
            AddToPile(raw, -fromRaw, toId, toPos);
            int cover = RefinedToCover(need - fromRaw);
            if (cover <= 0) return;
            AddToPile(refined, -cover, toId, toPos);
            refinedIn[PaidKey(toId, raw)] = RefinedPaidFor(toId, raw) + cover;
        }

        public void Refund(Cost c, float scale = 1f, int fromId = 0, Vec2 fromPos = default)
        {
            for (int i = 0; i < c.Items.Length; i++)
            {
                if (RefinedOf(c.Items[i]) >= 0) RefundRaw(c.Items[i], Need(c.Counts[i], scale), fromId, fromPos);
                else AddToPile(c.Items[i], Need(c.Counts[i], scale), fromId, fromPos);
            }
        }

        /// <summary>Gives this much wood back: first the planks fromId paid in its place, then wood.</summary>
        public void RefundWood(int amount, int fromId, Vec2 fromPos) => RefundRaw(WoodItem, amount, fromId, fromPos);

        /// <summary>Gives this much of a raw item back: first the refined fromId paid in its place (each worth StandInRate), then raw for the rest.</summary>
        public void RefundRaw(int raw, int amount, int fromId, Vec2 fromPos)
        {
            int refined = RefinedOf(raw), paid = RefinedPaidFor(fromId, raw);
            int back = Math.Min(paid, RefinedToCover(amount));
            if (back > 0)
            {
                AddToPile(refined, back, fromId, fromPos);
                if (paid - back > 0) refinedIn[PaidKey(fromId, raw)] = paid - back; else refinedIn.Remove(PaidKey(fromId, raw));
            }
            int rest = amount - back * StandInRate;
            if (rest > 0) AddToPile(raw, rest, fromId, fromPos);
        }

        /// <summary>A sum of items the pile is short of, per item (amounts by item index): a raw item counts the refined the sum does not itself need.</summary>
        public bool ShortOf(int[] amounts, int item)
        {
            int refined = RefinedOf(item);
            if (refined >= 0) return amounts[item] > pile[item] + Math.Max(0, pile[refined] - amounts[refined]) * StandInRate;
            return amounts[item] > pile[item];
        }

        /// <summary>Wood plus spare planks cover this much wood.</summary>
        public bool WoodCovers(int need) => WoodItem >= 0 && pile[WoodItem] + (PaysStandIn >= 0 ? Math.Max(0, pile[PaysStandIn]) * StandInRate : 0) >= need;

        /// <summary>A thing gone without a refund (destroyed): what refined it paid is forgotten with it.</summary>
        public void ForgetPlanks(int id)
        {
            refinedIn.Remove(PaidKey(id, WoodItem));
            for (int i = 0; i < RawItems.Length; i++) refinedIn.Remove(PaidKey(id, RawItems[i]));
        }

        static int Need(float count, float scale) => Cost.Charge(count, scale);
    }
}
