using System;
using System.Collections.Generic;
using System.Text;

namespace Hollowtide.UI
{
    // A box selection with no Unity in it, so a plain dotnet test can check it (make ui-check).
    // Many things at once, grouped by type with counts ("12 stone walls, 3 arrow towers, 8 archers"),
    // and the summed bill of one action over every member it applies to.
    public enum GroupThing { Building, Wall, Unit, Hero }   // Hero: in a selection with his units (10 Nov)

    public struct GroupMember
    {
        public int id;
        public GroupThing thing;
        public string type;    // the kind, plus "ruin:" in front for a ruined building
        public string label;   // one of them, in words: "Stone wall"
        public GroupMember(int id, GroupThing thing, string type, string label) { this.id = id; this.thing = thing; this.type = type; this.label = label; }
    }

    public struct GroupRow
    {
        public string type, label;
        public GroupThing thing;
        public int count;
        public string Words => GroupPlan.Counted(count, label);
    }

    // One action over the members it applies to: how many, the summed price, and how many said no.
    public class GroupBill
    {
        public int asked, refused, pending;
        public int far;   // of the refused, how many only for distance (too_far): the hero can walk there (9 Nov)
        public int farPriced;   // of those, how many still gave their price (15 Nov, asked of sim: a price does not depend on where the hero stands)
        public bool WholePrice => asked > 0 && pending == 0 && far == farPriced;
        public bool OnlyFar => far > 0 && refused == far && pending == 0;
        public string firstReason;
        public readonly Dictionary<string, int> cost = new Dictionary<string, int>();
        public int Doable => asked - refused - pending;
    }

    public static class GroupPlan
    {
        public const string TooFar = "too_far";
        // Every "the hero is too far" reason: by day, at night and in winter (sim, 13 and 14 Nov).
        public static bool IsFar(string reason) => reason == TooFar || reason == "too_far_at_night" || reason == "too_far_in_winter";

        // What a wall piece or gate becomes when reinforced, or null at the top (8 Nov): a wall piece goes to stone; a gate goes to a
        // stone gate. 21 Nov (check B1h): no wall name typed here; the bridge hands in, once a run, the first kind up each kind's chain
        // that is made of stone, from the rules' chain and materials.
        static readonly Dictionary<string, string> stoneStep = new Dictionary<string, string>();
        public static void StoneSteps(IEnumerable<(string kind, string to)> pairs)
        {
            stoneStep.Clear();
            if (pairs != null) foreach (var (kind, to) in pairs) if (kind != null && to != null) stoneStep[kind] = to;
        }
        public static string ReinforcedKind(string kind) => kind != null && stoneStep.TryGetValue(kind, out var to) ? to : null;

        // The rows, biggest group first, ties in the order they came.
        public static List<GroupRow> Rows(IList<GroupMember> members)
        {
            var rows = new List<GroupRow>();
            foreach (var m in members)
            {
                int i = rows.FindIndex(r => r.type == m.type && r.thing == m.thing);
                if (i < 0) rows.Add(new GroupRow { type = m.type, label = m.label, thing = m.thing, count = 1 });
                else { var r = rows[i]; r.count++; rows[i] = r; }
            }
            var order = new List<GroupRow>(rows);
            order.Sort((a, b) => b.count != a.count ? b.count.CompareTo(a.count) : rows.IndexOf(a).CompareTo(rows.IndexOf(b)));
            return order;
        }

        // Only the members of one row (a click on that row narrows the selection to it).
        public static List<GroupMember> Narrow(IList<GroupMember> members, string type, GroupThing thing)
        {
            var list = new List<GroupMember>();
            foreach (var m in members) if (m.type == type && m.thing == thing) list.Add(m);
            return list;
        }

        // "1 arrow tower", "12 stone walls": the label lower case, an s on more than one.
        public static string Counted(int n, string label)
        {
            string l = string.IsNullOrEmpty(label) ? "thing" : char.ToLowerInvariant(label[0]) + label.Substring(1);
            if (n == 1) return "1 " + l;
            if (l.EndsWith("s")) return n + " " + l;
            if (l.EndsWith("y") && l.Length > 1 && "aeiou".IndexOf(l[l.Length - 2]) < 0) return n + " " + l.Substring(0, l.Length - 1) + "ies";
            return n + " " + l + "s";
        }

        // Adds one member's answer to the bill. ok false is a refusal with its reason; a null cost
        // with known false means the game has not answered yet.
        public static void Add(GroupBill bill, bool known, bool ok, string reason, IDictionary<string, int> cost)
        {
            bill.asked++;
            if (!known) { bill.pending++; return; }
            if (!ok)
            {
                bill.refused++;
                if (bill.firstReason == null) bill.firstReason = reason;
                if (!IsFar(reason)) return;
                bill.far++;
                if (cost == null) return;   // too far with no price: the line waits for one
                bill.farPriced++;
            }
            if (cost == null) return;
            foreach (var kv in cost)
            {
                if (kv.Value <= 0) continue;
                bill.cost.TryGetValue(kv.Key, out int had);
                bill.cost[kv.Key] = had + kv.Value;
            }
        }

        // "45 wood, 6 stone", or "" for a free action.
        public static string CostWords(IDictionary<string, int> cost, Func<string, string> itemName)
        {
            var sb = new StringBuilder();
            foreach (var kv in cost)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(kv.Value).Append(' ').Append(itemName != null ? itemName(kv.Key) : kv.Key);
            }
            return sb.ToString();
        }

        // Can the pile pay the whole bill? pile(item) is what it holds.
        public static bool CanPay(IDictionary<string, int> cost, Func<string, int> pile) => WoodPay.CanPay(WoodPay.Of(cost), pile);   // blocks stand in for stone

        // The words on an action button when its price shows as pictures above it (11 Nov): "Repair 9",
        // "Repair 9 of 12" when some say no, "Repair 12 ..." while answers are still coming.
        public static string VerbWords(string verb, GroupBill bill)
        {
            string n = bill.refused > 0 ? bill.Doable + bill.pending + " of " + bill.asked : bill.asked.ToString();
            return verb + " " + n + (bill.pending > 0 ? " ..." : "");
        }

        // The words on an action button: "Repair 9 (45 wood)", "Repair 9 of 12 (45 wood)" when some
        // say no, "Repair 12 ..." while answers are still coming.
        public static string ButtonWords(string verb, GroupBill bill, Func<string, string> itemName, Func<string, int> pile = null)
        {
            string n = bill.refused > 0 ? bill.Doable + bill.pending + " of " + bill.asked : bill.asked.ToString();
            string cost = pile != null ? WoodPay.Words(WoodPay.Of(bill.cost), pile, itemName) : CostWords(bill.cost, itemName);
            string tail = bill.pending > 0 ? " ..." : cost.Length > 0 ? " (" + cost + ")" : "";
            return verb + " " + n + tail;
        }
    }
}
