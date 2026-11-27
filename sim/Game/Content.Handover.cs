#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>27 Nov, FTT-391: a row's "handoverSeconds" (World.Handover.cs says what it does); not written: 0, at once.</summary>
    public sealed partial class GameContent
    {
        static void ReadHandover(BuildingKind bk, JObject b) => bk.HandoverSeconds = J.F(b, "handoverSeconds", 0);
    }
}
