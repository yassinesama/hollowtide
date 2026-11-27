#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>27 Nov, FTT-307: a barracks row's "garrison" list (World.Garrison.cs says what it does).</summary>
    public sealed partial class GameContent
    {
        /// <summary>
        /// "garrison": [{"unit": "warrior", "max": 10, "fromLevel": 2, "in": {"wood": 10}, "seconds": 10}, ...]: read as its recipes by ReadRole;
        /// here each entry's most and starting fire level. An entry whose unit or item belongs to a later ring was left out there and is
        /// skipped here. Only a barracks keeps a garrison, and every entry names a unit and a most above 0.
        /// </summary>
        static void ReadGarrison(GameTables t, GameBuildingKind bk, string name, JObject b)
        {
            if (!(b["garrison"] is JArray list)) return;
            string where = "buildings.json " + name + " garrison";
            if (bk.Role != BuildingRole.Barracks) throw new ContentException($"{where}: only a barracks keeps a garrison");
            bk.Garrison = true;
            foreach (var token in list)
            {
                if (!(token is JObject e) || !(e["unit"] is JValue u)) throw new ContentException($"{where}: every entry names its \"unit\"");
                int unit = t.FindUnit((string?)u ?? "");
                foreach (var rec in bk.Recipes)
                {
                    if (rec.UnitKind != unit) continue;
                    rec.Max = NeedInt(e, "max", where + " " + u);
                    if (rec.Max <= 0) throw new ContentException($"{where} {u}: max must be above 0");
                    rec.FromLevel = J.I(e, "fromLevel", 0);
                }
            }
        }
    }
}
