using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Which kinds the pile shows (9 Nov): every kind it holds more than zero of, arrows included.
    // The catalog's order first, then any kind the catalog does not list yet, by name, so a new
    // item from content shows up instead of hiding. No Unity in here, so the plain checks run it.
    public static class PileList
    {
        // How much the top strip's resource row shrinks so it never runs under the level and the
        // buttons (11 Nov, cliff.png): 1 while it fits, else room over width. Width 0 or less: 1.
        public static float Fit(float width, float room)
        {
            if (width <= 0f || width <= room) return 1f;
            return room <= 0f ? 0.01f : room / width;
        }

        // Never smaller than this in the strip itself (12 Nov: 15 counts at 60 percent could not be read).
        public const float LeastScale = 0.85f;

        // Where the row goes and how big: in the strip while it fits at LeastScale or more, else on its own
        // line under the strip, shrunk only if even the whole width is too small.
        public static (bool below, float scale) Place(float width, float roomInline, float roomBelow)
        {
            float inline = Fit(width, roomInline);
            if (inline >= LeastScale) return (false, inline);
            return (true, Fit(width, roomBelow));
        }

        public static List<string> Kinds(IList<string> order, IDictionary<string, int> pile)
        {
            var list = new List<string>();
            if (pile == null) return list;
            if (order != null)
                foreach (var k in order)
                    if (pile.TryGetValue(k, out int n) && n > 0) list.Add(k);
            list.AddRange(Unlisted(order, pile));
            return list;
        }

        // ----- Pickers never move (11 Nov) -----
        // "If I have 0 show 0, group them by resource type, things must remain at the same place."
        public enum Group { Raw, Refined, Ammo, Other }
        public static readonly string[] GroupNames = { "Raw", "Refined", "Ammo", "Other" };

        // Which group an item row puts it in (21 Nov, check B1g: no item name typed here): "raw": true is raw, "junk": true
        // is other, an item a building feeds on is ammo, any other item is refined. UiCatalog.itemGroups keeps the answer per item.
        public static Group GroupFor(bool raw, bool junk, bool fed) => raw ? Group.Raw : junk ? Group.Other : fed ? Group.Ammo : Group.Refined;

        // An item content does not list is other.
        public static Group GroupOf(string item, IDictionary<string, Group> groups) =>
            item != null && groups != null && groups.TryGetValue(item, out var g) ? g : Group.Other;

        // A menu's fixed slots for one game: every catalog item, grouped (raw, refined, ammo, other) in
        // catalog order inside each group, then the items the catalog does not list in the order they
        // first appeared. Nothing here reads the counts, so a count going from 0 to 1 moves nothing;
        // the caller hides the slots of items not unlocked yet but keeps their place.
        public static List<(string item, Group group)> Slots(IList<string> order, IList<string> extra, IDictionary<string, Group> groups)
        {
            var list = new List<(string, Group)>();
            for (int g = 0; g < 4; g++)
                if (order != null)
                    foreach (var k in order)
                        if ((int)GroupOf(k, groups) == g) list.Add((k, (Group)g));
            if (extra != null) foreach (var k in extra) if (!list.Exists(x => x.Item1 == k)) list.Add((k, Group.Other));
            return list;
        }

        // The strip's row for one game: what is unlocked at the start, grouped; anything unlocked later
        // joins at the end, so no item ever moves. Returns true when it grew.
        public static bool Grow(List<string> row, IList<string> order, ICollection<string> unlocked, IDictionary<string, Group> groups)
        {
            bool first = row.Count == 0, grew = false;
            var add = new List<string>();
            if (order != null) foreach (var k in order) if (unlocked.Contains(k) && !row.Contains(k)) add.Add(k);
            foreach (var k in unlocked) if (!row.Contains(k) && !add.Contains(k)) add.Add(k);
            // The first fill groups them (raw, refined, ammo, other), keeping catalog order inside a group.
            if (first) { var byGroup = new List<string>(); for (int g = 0; g < 4; g++) foreach (var k in add) if ((int)GroupOf(k, groups) == g) byGroup.Add(k); add = byGroup; }
            foreach (var k in add) { row.Add(k); grew = true; }
            return grew;
        }

        // Every kind the pile holds that the catalog does not list.
        public static List<string> Unlisted(IList<string> order, IDictionary<string, int> pile)
        {
            var known = new HashSet<string>(order ?? new List<string>());
            var extra = new List<string>();
            if (pile != null) foreach (var kv in pile) if (kv.Value > 0 && !known.Contains(kv.Key)) extra.Add(kv.Key);
            extra.Sort(System.StringComparer.Ordinal);
            return extra;
        }
    }
}
