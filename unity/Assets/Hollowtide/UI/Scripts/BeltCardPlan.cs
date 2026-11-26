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

        // Fire: 1 burns as a plain belt, 0 never burns, between: burns for that share of the time.
        public static string Burn(UiStep current)
        {
            if (current == null || current.burnScale >= 0.999f) return "Burns";
            if (current.burnScale <= 0f) return "Never burns";
            return "Burns for " + Num(current.burnScale * 100f) + "% as long";
        }

        // The upgrade button's words for the next step: one tile, or the whole run it belongs to. Null at the top (no button).
        public static string Button(UiStep next, bool run)
        {
            if (next == null) return null;
            string name = string.IsNullOrEmpty(next.name) ? "" : next.name;
            return run ? "Whole run" + (name.Length > 0 ? " to " + name : "") : LadderPlan.Label(next);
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
