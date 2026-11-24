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
        // A film is read only (23 Nov, world's filmclick shot: a tower's card in a film still showed Repair and Edit): one rule for
        // every button on every card. In a film only Close shows; in the game every button shows as its own state says.
        static readonly HashSet<string> FilmButtons = new HashSet<string> { "close" };
        public static bool Shows(string button, bool film) => !film || FilmButtons.Contains(button);

        // The one card's height room (23 Nov, design: in a film the tall tower card's title sat under the top left night box):
        // from its docked foot up to the lowest thing hung from the top left (the strip, the hero's portrait, a film's numbers
        // box), with a gap. Distances in canvas units: screen height, the foot over the bottom edge, the lowest bottom under the top.
        public const float CardGap = 12f;
        public static float CardRoom(float screenH, float foot, float lowestTopLeft) => Math.Max(0f, screenH - foot - lowestTopLeft - CardGap);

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
        // The ammo the next shot uses (20 Nov, his review: highlighted on the card): the first loaded one in the game's own order
        // (the tower's ammo list, best first), null when nothing is loaded.
        public static string NextShot(IEnumerable<(string item, int shots)> ammo)
        {
            foreach (var (item, shots) in ammo) if (shots > 0) return item;
            return null;
        }

        public static string PerMinute(float? v)
        {
            if (v == null) return "...";
            float x = v.Value;
            return (x >= 10f || Math.Abs(x - Math.Round(x)) < 0.05 ? Math.Round(x).ToString() : x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)) + "/min";
        }

        // Health in three bands for the bar's colour: 0 good (over 60 percent), 1 hurt, 2 bad (under 30).
        // The hero's health in points, "80/100" (19 Nov, his game showed "1/1": the bridge sent a share of 1). A share (max 1 or
        // less) is shown as a percent, never as "1/1".
        public static string HeroHealth(float hp, float max) =>
            max > 1f ? System.Math.Ceiling(hp) + "/" + System.Math.Ceiling(max) : max > 0f ? System.Math.Round(100f * hp / max) + "%" : "";

        public static int HealthBand(float hp, float max)
        {
            float f = max > 0 ? hp / max : 0f;
            return f > 0.6f ? 0 : f >= 0.3f ? 1 : 2;
        }

        // What it makes next while it waits (9 Nov): the first recipe's unit, else its first output item.
        // isUnit tells which picture to use; kind null when it makes nothing.
        public static (string kind, bool isUnit) Next(IEnumerable<(string unit, IDictionary<string, int> output)> recipes)
        {
            if (recipes == null) return (null, false);
            foreach (var r in recipes)
            {
                if (!string.IsNullOrEmpty(r.unit)) return (r.unit, true);
                if (r.output != null) foreach (var k in r.output.Keys) if (!string.IsNullOrEmpty(k)) return (k, false);
            }
            return (null, false);
        }

        // "needs 5 stone", "needs 5 stone and 2 wood", "needs 5 stone, 2 wood and 1 iron"; "" when nothing lacks.
        public static string Needs(IEnumerable<KeyValuePair<string, int>> missing, System.Func<string, string> itemName)
        {
            var parts = new List<string>();
            if (missing != null) foreach (var kv in missing) if (kv.Value > 0) parts.Add(kv.Value + " " + (itemName != null ? itemName(kv.Key) : kv.Key));
            if (parts.Count == 0) return "";
            string last = parts[parts.Count - 1];
            return "needs " + (parts.Count == 1 ? last : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + last);
        }

        // The words behind each target button's picture (hover tips), in UiTargetRule order.
        public static readonly string[] RuleTips =
        {
            "Highest health first",
            "First toward the Hearthfire",
            "Lowest health first",
            "Flyers first",
            "Nearest first",
        };
    }
}
