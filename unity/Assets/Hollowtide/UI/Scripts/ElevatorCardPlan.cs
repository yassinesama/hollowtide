using System;
using System.Globalization;

namespace Hollowtide.UI
{
    // The selected elevator's card (FTT-385, rules 147): its step, its life, what it carries and which way. Every number is the one the
    // bridge sends in UiBelt; none is typed here. The step comes from the belt's ladder like any belt tile (BeltCardPlan). No Unity (make ui-check).
    public static class ElevatorCardPlan
    {
        public const string PlainLabel = "Belt elevator";   // the picture's name for it; its step goes in front ("Plank belt elevator")

        public static string Way(bool up) => up ? "Carries things up" : "Carries things down";

        public static string Life(float hp, float maxHp) => "Life " + Num(hp) + " of " + Num(maxHp);

        public static string Rate(float itemsPerSecond) =>
            Num(itemsPerSecond) + (Math.Abs(itemsPerSecond - 1f) < 0.05f ? " thing a second" : " things a second");

        public static string Title(string plainLabel, UiStep current) => BeltCardPlan.Title(plainLabel, current);

        static string Num(float v) => Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
