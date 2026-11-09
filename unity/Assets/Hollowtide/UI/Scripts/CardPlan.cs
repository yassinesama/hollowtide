using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The building card's rows with no Unity in it, so a plain dotnet test can check it (make ui-check).
    // Every building gets the same shape so two compare at a glance (DESIGN.md "the building card",
    // 8 Nov): icon and name, health, what it eats, what it makes, the tower block, the target buttons.
    // A row a building does not have is left out; the order never changes.
    public static class CardPlan
    {
        // The items it eats, once each, in a steady order: the catalog's list first, then recipe
        // inputs, then anything a hopper holds that neither named.
        public static List<string> Eats(IEnumerable<string> eats, IEnumerable<IDictionary<string, int>> recipeInputs, IEnumerable<string> hopperItems)
        {
            var list = new List<string>();
            void Add(string k) { if (!string.IsNullOrEmpty(k) && !list.Contains(k)) list.Add(k); }
            if (eats != null) foreach (var k in eats) Add(k);
            if (recipeInputs != null) foreach (var r in recipeInputs) if (r != null) foreach (var k in r.Keys) Add(k);
            if (hopperItems != null) foreach (var k in hopperItems) Add(k);
            return list;
        }

        // The items it makes, once each: the catalog's list, then recipe outputs.
        public static List<string> Makes(IEnumerable<string> makes, IEnumerable<IDictionary<string, int>> recipeOutputs)
        {
            var list = new List<string>();
            if (makes != null) foreach (var k in makes) if (!string.IsNullOrEmpty(k) && !list.Contains(k)) list.Add(k);
            if (recipeOutputs != null) foreach (var r in recipeOutputs) if (r != null) foreach (var k in r.Keys) if (!list.Contains(k)) list.Add(k);
            return list;
        }

        // One number a line: "12/min", "1.5/min", "0/min"; unknown (the game has not answered) is "...".
        public static string PerMinute(float? v)
        {
            if (v == null) return "...";
            float x = v.Value;
            return (x >= 10f || Math.Abs(x - Math.Round(x)) < 0.05 ? Math.Round(x).ToString() : x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)) + "/min";
        }

        // Health in three bands for the bar's colour: 0 good (over 60 percent), 1 hurt, 2 bad (under 30).
        public static int HealthBand(float hp, float max)
        {
            float f = max > 0 ? hp / max : 0f;
            return f > 0.6f ? 0 : f >= 0.3f ? 1 : 2;
        }

        // The words behind each target button's picture (hover tips), in UiTargetRule order.
        public static readonly string[] RuleTips =
        {
            "Highest health first",
            "First toward the core",
            "Lowest health first",
            "Flyers first",
            "Nearest first",
        };
    }
}
