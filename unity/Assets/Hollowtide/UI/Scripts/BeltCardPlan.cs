using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hollowtide.UI
{
    // The belt card's words (26 Nov, rules 131, FTT-221): a belt tile goes plain, then up the belt row's tiers one step at a time. What the
    // tile is now and what its next step would be both come from the belt row's ladder (UiStep, filled by the bridge from the content),
    // never from a tier's name typed here. No Unity in here (make ui-check).
    public static class BeltCardPlan
    {
        // The step a tile with this many steps taken stands on (null: plain), and the step it would take next (null: at the top).
        // The ladder is walked in LadderPlan (one walk); a belt's tier is already the count of steps taken.
        public static UiStep Current(IList<UiStep> steps, int tier) => LadderPlan.After(steps, tier).current;
        public static UiStep Next(IList<UiStep> steps, int tier) => LadderPlan.After(steps, tier).next;

        // "Belt" for a plain tile, "Plank belt" once it has a step.
        public static string Title(string plainLabel, UiStep current) =>
            current == null || string.IsNullOrEmpty(current.name) ? plainLabel : current.name + " " + plainLabel.ToLowerInvariant();

        public static string Life(UiStep current)
        {
            if (current == null) return "Plain life";
            if (current.hp > 0f) return "Life " + Num(current.hp);
            return current.hpScale > 0f && Math.Abs(current.hpScale - 1f) > 0.001f ? "Life x" + Num(current.hpScale) : "Plain life";
        }

        public static string Speed(UiStep current)
        {
            if (current == null || Math.Abs(current.rateScale - 1f) < 0.001f) return "Normal speed";
            float pct = (current.rateScale - 1f) * 100f;
            return pct > 0f ? "Carries " + Num(pct) + "% faster" : "Carries " + Num(-pct) + "% slower";
        }

        // FTT-488 (his ask 28 Nov): a belt's top speed, nothing holding it back, from the rules (World.BeltTopRate, one figure per step: index 0
        // the plain belt, then each tier), handed in by the bridge. "Up to 150 items a minute, 2.5 tiles a second"; null when not known.
        public static string Top(IList<(float perMinute, float tilesPerSecond)> top, int tier)
        {
            if (top == null || tier < 0 || tier >= top.Count || top[tier].perMinute <= 0f) return null;
            return "Up to " + Whole(top[tier].perMinute) + " items a minute, " + Num(top[tier].tilesPerSecond) + " tiles a second";
        }

        // The speed line on the card: the top figures when the rules gave them, else the step's speed against a plain belt.
        public static string SpeedLine(IList<(float perMinute, float tilesPerSecond)> top, int tier, UiStep current) => Top(top, tier) ?? Speed(current);

        // The next step's top figures beside its button: "Then up to 210 items a minute, 3.5 tiles a second"; null at the top or not known.
        public static string NextTop(IList<(float perMinute, float tilesPerSecond)> top, int tier)
        {
            var t = Top(top, tier + 1);
            return t == null ? null : "Then u" + t.Substring(1);
        }

        // The same as the end of a sentence: ". Then up to ...", or nothing.
        public static string NextTail(IList<(float perMinute, float tilesPerSecond)> top, int tier) => NextTop(top, tier) is string t ? ". " + t : "";

        static string Whole(float v) => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);

        // Fire: 1 burns as a plain belt, 0 never burns, between: burns for that share of the time.
        public static string Burn(UiStep current)
        {
            if (current == null || current.burnScale >= 0.999f) return "Burns";
            if (current.burnScale <= 0f) return "Never burns";
            return "Burns for " + Num(current.burnScale * 100f) + "% as long";
        }

        // The step buttons the card shows (FTT-290: all or nothing): one, Upgrade to <next step>, which steps the whole selected run. None at the top.
        public static List<string> StepButtons(UiStep next)
        {
            var list = new List<string>();
            if (next != null) list.Add(LadderPlan.Label(next));
            return list;
        }

        // The card's rows from the bottom (26 Nov, FTT-251, his shot: "Burns" printed over the title). Buttons at 10 (28 high), the step
        // button row at 44 when there is a next step (34 more height), the burn line above them, the info and title at the top.
        public const float StepRowH = 34f, HintH = 16f, InfoTopGap = 52f;
        public static float Height(bool hasStep) => 120f + (hasStep ? StepRowH : 0f);
        public static float HintY(bool hasStep) => 44f + (hasStep ? StepRowH : 0f);
        // Where the info line's bottom edge is, from the card's bottom: the burn line must stay under it.
        public static float InfoBottom(bool hasStep) => Height(hasStep) - InfoTopGap;

        // What the proof scene reads off the screen (FTT-251, build 9742328e). The titles on screen: texts that are not on a button and
        // read as the card's title. The build bar's "Belts" tab is a button, so it is not a title.
        public static int TitleCount(IEnumerable<(string text, bool onButton)> texts, string cardTitle)
        {
            int n = 0;
            foreach (var (text, onButton) in texts)
                if (!onButton && string.Equals(text.Trim(), cardTitle, StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        // A step's price is drawn as a bill under its head (pictures with have and need), so it is a number in the texts beside the head.
        public static bool HasPriceBeside(IEnumerable<string> textsBesideHead)
        {
            foreach (var t in textsBesideHead)
                foreach (char c in t) if (char.IsDigit(c)) return true;
            return false;
        }

        static string Num(float v) => Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
