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
            ReadFed(t, bk, where, b);
            ReadArms(t, bk, where, b);
        }

        /// <summary>FTT-330: "ironArms": {"unit": "knight", "instead": "warrior", "extra": {"iron": 2}} (World.Garrison.Arms.cs); absent, no arms.</summary>
        static void ReadArms(GameTables t, GameBuildingKind bk, string where, JObject b)
        {
            if (b["ironArms"] == null) return;
            where += " ironArms";
            if (!(b["ironArms"] is JObject arms) || !(arms["unit"] is JValue unit) || !(arms["instead"] is JValue instead) || !(arms["extra"] is JObject extra) || extra.Count == 0)
                throw new ContentException($"{where}: names its \"unit\", the entry it arms \"instead\", and its \"extra\" items");
            bk.ArmsUnit = t.FindUnit((string?)unit ?? "");
            int of = t.FindUnit((string?)instead ?? "");
            for (int r = 0; r < bk.Recipes.Length; r++) if (of >= 0 && bk.Recipes[r].UnitKind == of) bk.ArmsEntry = r;
            if (bk.ArmsUnit < 0 || bk.ArmsEntry < 0) { bk.ArmsUnit = bk.ArmsEntry = -1; return; }   // a unit or entry of a later ring: no arms yet
            bk.ArmsIn = new int[extra.Count]; bk.ArmsInCount = new int[extra.Count];
            int i = 0;
            foreach (var p in extra.Properties())
            {
                bk.ArmsIn[i] = t.Items.Find(p.Name);
                bk.ArmsInCount[i] = (int)p.Value;
                if (bk.ArmsIn[i] < 0 || bk.ArmsInCount[i] <= 0) throw new ContentException($"{where}: no item {p.Name}, or a count not above 0");
                i++;
            }
        }

        /// <summary>FTT-324: "fed": {"item": "fish", "windowSeconds": 60, "soldiersPerItem": 1} (World.Garrison.Fed.cs); absent, not fed.</summary>
        static void ReadFed(GameTables t, GameBuildingKind bk, string where, JObject b)
        {
            if (b["fed"] == null) return;
            if (!(b["fed"] is JObject fed) || !(fed["item"] is JValue name)) throw new ContentException($"{where} fed: names its \"item\"");
            bk.FedItem = t.Items.Find((string?)name ?? "");
            if (bk.FedItem < 0) throw new ContentException($"{where} fed: no item {name}");
            bk.FedWindowSeconds = Need(fed, "windowSeconds", where + " fed");
            bk.SoldiersPerItem = NeedInt(fed, "soldiersPerItem", where + " fed");
            if (bk.FedWindowSeconds <= 0 || bk.SoldiersPerItem <= 0) throw new ContentException($"{where} fed: windowSeconds and soldiersPerItem above 0");
        }
    }
}
