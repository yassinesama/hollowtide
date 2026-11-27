#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>27 Nov, FTT-369: a row's "lanes" and "laneTwoStep" (World.RefinerLanes.cs says what they do).</summary>
    public sealed partial class GameContent
    {
        static void ReadLanes(BuildingKind bk, string name, JObject b)
        {
            bk.Lanes = System.Math.Max(1, J.I(b, "lanes", 0));   // not written: one lane, the old sides
            bk.LaneTwoStep = 0;
            if (bk.Lanes < 2) return;
            string? step = J.S(b, "laneTwoStep");
            if (step == null) throw new ContentException($"buildings.json {name}: \"laneTwoStep\" is missing (the step of its ladder that opens the second cutter)");
            for (int i = 0; bk.Tiers != null && i < bk.Tiers.Length; i++)
                if (bk.Tiers[i].Name == step) bk.LaneTwoStep = i + 1;
            if (bk.LaneTwoStep == 0) throw new ContentException($"buildings.json {name}: \"laneTwoStep\" {step} is not one of its steps");
        }
    }
}
