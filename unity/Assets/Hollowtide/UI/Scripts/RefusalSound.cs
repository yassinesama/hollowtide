namespace Hollowtide.UI
{
    // The sound raised when an action is refused (14 Nov, Yassine: every refusal makes a sound). One UI sound event per
    // refusal, through HollowtideUI.OnSound: "refused" for anything that does not work, "refused_far" when the hero is too
    // far (the hero says "I am too far"), "refused_hero_down" when the hero is dead ("I am down, wait for me").
    public static class RefusalSound
    {
        public const string Plain = "refused", Far = "refused_far", HeroDown = "refused_hero_down";

        public static string Of(string reason)
        {
            switch (reason)
            {
                case "too_far":
                case "too_far_at_night":
                case "too_far_in_winter": return Far;
                case "hero_dead": return HeroDown;
                default: return Plain;
            }
        }
    }
}
