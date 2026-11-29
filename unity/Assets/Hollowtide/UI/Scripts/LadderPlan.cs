using System.Collections.Generic;

namespace Hollowtide.UI
{
    // One step of a building's upgrade ladder, as the game's catalog has it (the bridge fills them, in ladder order): its name,
    // the material it turns the building into (the rules' word, "stone" or "iron"; null for a step that keeps the material, a
    // tower's tier), the core level it needs, and its price. Then what the building is from this step on (20 Nov, the Upgrade
    // button's hover): the row's own rate, damage and reach multiplied by these (not the step before's), its full health (hp: that
    // many; else hpScale: times what it had; both 0 keep it), and the model it is drawn with (its picture, when one exists).
    public class UiStep
    {
        public string name, material, model;
        public int unlockLevel;
        public Dictionary<string, int> price = new Dictionary<string, int>();
        public float rateScale = 1f, damageScale = 1f, rangeScale = 1f, hp, hpScale, burnScale = 1f;   // burnScale: how long fire lasts on it, 1 as plain, 0 it never burns (belts, rules 131)
    }

    // The upgrade ladder as the screens ask about it (20 Nov). The rules have ONE order for every step (UpgradeBuilding takes
    // the next one) and the screens have ONE button for it, named after the next step (stone, iron, a tier such as Braced),
    // at that step's price. No Unity in here (make ui-check).
    public static class LadderPlan
    {
        public const string Word = "Upgrade";

        // The one button's words for this step: "Upgrade to Braced"; null at the top (no button).
        public static string Label(UiStep next) => next == null ? null : string.IsNullOrEmpty(next.name) ? Word : Word + " to " + next.name;

        // The next step for a building made of this now (level 1 wood, 2 stone, 3 iron) that took this many tiers: the first step
        // it has not taken, walking the ladder in order. Null at the top, or when the kind has no ladder. A start set may hand out
        // stone before a tier was taken; the tier is then still the next step.
        public static UiStep Next(IList<UiStep> steps, int level, int tier) => Walk(steps, level, tier).next;

        // The step taken last (its numbers hold now), null when none was taken.
        public static UiStep Current(IList<UiStep> steps, int level, int tier) => Walk(steps, level, tier).current;

        // The one walk of the ladder: count the material steps and the tiers taken down, remember the last taken, stop at the first
        // not taken.
        static (UiStep current, UiStep next) Walk(IList<UiStep> steps, int level, int tier)
        {
            if (steps == null) return (null, null);
            int material = level - 1, plain = tier, taken = 0;
            foreach (var step in steps)
            {
                if (step.material != null && material > 0) material--;
                else if (step.material == null && plain > 0) plain--;
                else break;
                taken++;
            }
            return After(steps, taken);
        }

        // The steps around a ladder with this many taken from its foot, in order: the one taken last (null: none) and the one next
        // (null: at the top). A belt tile counts its steps taken as one number (its tier), so it asks here; a building's level and tier
        // are turned into that count by Walk.
        public static (UiStep current, UiStep next) After(IList<UiStep> steps, int taken) =>
            steps == null ? (null, null) : (taken > 0 && taken <= steps.Count ? steps[taken - 1] : null, taken >= 0 && taken < steps.Count ? steps[taken] : null);

        // What the next step changes, each number now and after: damage a shot, shots a minute, range, health. A number that is 0
        // (not known, not a tower) or does not change has no line. Empty at the top.
        public struct Gain { public string what; public float now, after; }
        public static List<Gain> Gains(UiStep current, UiStep next, float damage, float rate, float range, float maxHp)
        {
            var l = new List<Gain>();
            if (next == null) return l;
            void Add(string what, float now, float after) { if (now > 0f && System.Math.Abs(after - now) > 0.01f) l.Add(new Gain { what = what, now = now, after = after }); }
            Add("Damage a shot", damage, damage / (current?.damageScale ?? 1f) * next.damageScale);
            Add("Shots a minute", rate, rate / (current?.rateScale ?? 1f) * next.rateScale);
            Add("Range", range, range / (current?.rangeScale ?? 1f) * next.rangeScale);
            Add("Health", maxHp, next.hp > 0f ? next.hp : next.hpScale > 0f ? maxHp * next.hpScale : maxHp);
            return l;
        }

        // FTT-488 (his ask 28 Nov): a gatherer's or maker's top output a minute (nothing holding it back), now and after the next step, one
        // line per item it makes: "Wood a minute 60 +20 = 80". Both figures are the rules' (UiItemRate.ratedMadePerMinute and
        // nextRatedMadePerMinute), never worked out here; an item with either unknown (below 0) or none after (0, the top) has no line.
        public static List<Gain> RateGains(IEnumerable<(string itemName, float now, float after)> made)
        {
            var l = new List<Gain>();
            if (made == null) return l;
            foreach (var (name, now, after) in made)
                if (now > 0f && after > 0f && System.Math.Abs(after - now) > 0.01f)
                    l.Add(new Gain { what = (string.IsNullOrEmpty(name) ? "Items" : char.ToUpperInvariant(name[0]) + name.Substring(1)) + " a minute", now = now, after = after });
            return l;
        }

        // The picture of what the step makes of it (Icons/Buildings/<this>): its own model, else <kind>_<material>; null for a tier
        // with no model (the button then shows the building's own picture).
        public static string PictureOf(string kind, UiStep step) =>
            step == null ? null : !string.IsNullOrEmpty(step.model) ? step.model : step.material != null ? kind + "_" + step.material : null;

        // "Damage a shot 20 +5 = 25", the gain in this colour when one is given (rich text).
        public static string Line(Gain g, string colour)
        {
            float d = g.after - g.now;
            string gain = (d >= 0 ? "+" : "-") + N(System.Math.Abs(d));
            if (colour != null) gain = "<color=" + colour + ">" + gain + "</color>";
            return g.what + " " + N(g.now) + " " + gain + " = " + N(g.after);
        }

        static string N(float v) => v >= 10f ? ((int)System.Math.Round(v)).ToString() : v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        // The first step that turns it into this material, null when the ladder has none.
        public static UiStep To(IList<UiStep> steps, string material)
        {
            if (steps != null) foreach (var s in steps) if (s.material == material) return s;
            return null;
        }
    }
}
