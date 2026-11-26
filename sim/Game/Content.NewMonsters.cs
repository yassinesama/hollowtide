#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>26 Nov, rules 133 (FTT-211): the row words of the new monsters (EnemyKind.NewMonsters.cs says what each does).</summary>
    public sealed partial class GameContent
    {
        static void ReadNewMonsters(GameEnemyKind k, JObject e, string row)
        {
            // the wraith: "hurtOnlyBy": ["lightning", "fire"]
            if (e["hurtOnlyBy"] is JArray only)
            {
                foreach (var name in only) k.HurtOnlyBy |= 1 << (int)Damage((string?)name ?? "", row);
                if (k.HurtOnlyBy == 0) throw new ContentException($"{row}: \"hurtOnlyBy\" names no damage kind (leave it out for every kind)");
            }
            // the hoard rat: "eats": {"itemsPerBlow": 2}
            if (e["eats"] is JObject eats) k.EatsPerBlow = System.Math.Max(1, NeedInt(eats, "itemsPerBlow", row + " eats"));
        }
    }
}
