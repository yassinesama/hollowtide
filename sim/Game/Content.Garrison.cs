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
        /// skipped here. Only a barracks keeps a garrison, and every entry names a unit and a most above 0. FTT-323: a garrison row also writes
        /// its ring, "alertTiles", "leashTiles" (at least alertTiles), "strollTiles" and "warriorsPerMonster".
        /// </summary>
        static void ReadGarrison(GameTables t, GameBuildingKind bk, string name, JObject b)
        {
            if (!(b["garrison"] is JArray list)) return;
            string where = "buildings.json " + name + " garrison";
            if (bk.Role != BuildingRole.Barracks) throw new ContentException($"{where}: only a barracks keeps a garrison");
            bk.Garrison = true;
            bk.AlertTiles = Need(b, "alertTiles", where); bk.LeashTiles = Need(b, "leashTiles", where); bk.StrollTiles = Need(b, "strollTiles", where);
            bk.WarriorsPerMonster = NeedInt(b, "warriorsPerMonster", where);
            if (bk.AlertTiles <= 0 || bk.LeashTiles < bk.AlertTiles || bk.StrollTiles <= 0 || bk.WarriorsPerMonster <= 0)
                throw new ContentException($"{where}: alertTiles, strollTiles and warriorsPerMonster above 0, leashTiles at least alertTiles");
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
