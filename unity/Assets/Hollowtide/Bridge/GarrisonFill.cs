using System.Collections.Generic;
using Hollowtide.Game;
using Hollowtide.UI;

namespace Hollowtide.Bridge
{
    // FTT-311 / garrison-bridge (27 Nov): the barracks card's numbers, copied from the rules' picture (RenderSnapshot.BuildingCards, one BuildingCard per
    // standing building) into the screens' own plain types. Nothing is worked out here: the rules wrote every number, this only renames them (unit
    // and item numbers become the names the catalog knows). No Unity in it, so make ui-check runs it.
    public static class GarrisonFill
    {
        // True when the card is a garrison barracks (the rules left its lines in the card); false for every other building.
        public static bool Fill(Hollowtide.Game.BuildingCard c, IReadOnlyList<string> unitNames, IReadOnlyList<string> itemNames, List<UiGarrisonLine> lines, Dictionary<string, int> toCome, out int fishLastMinute, out int fishFeeds, out int alive)
        {
            lines.Clear(); toCome.Clear();
            fishLastMinute = fishFeeds = alive = 0;
            if (c == null || c.Garrison.Count == 0) return false;
            foreach (var g in c.Garrison)
            {
                lines.Add(new UiGarrisonLine { unit = NameOf(unitNames, g.Unit), wanted = g.Wanted, max = g.Most, here = g.Inside, fromLevel = g.FromLevel });
                alive += g.Alive;
            }
            foreach (var m in c.ToCome) { var n = NameOf(itemNames, m.Item); if (n != null) toCome[n] = m.Short; }
            fishLastMinute = c.FedCount < 0 ? 0 : c.FedCount;
            fishFeeds = c.FedSoldiers < 0 ? 0 : c.FedSoldiers;
            return true;
        }

        // FTT-366: the word of the item this barracks's row says it is fed (kind.FedItem, -1 when not fed), null when none; the card prints it, no item is named here.
        public static string FedItemName(IReadOnlyList<string> itemNames, int fedItem) => NameOf(itemNames, fedItem);

        static string NameOf(IReadOnlyList<string> names, int i) => i >= 0 && i < names.Count ? names[i] : null;
    }
}
