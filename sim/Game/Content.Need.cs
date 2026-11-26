#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// 25 Nov (his "every number with one source of truth and also editable dynamically"): a number a kind needs is read from its row and never
    /// typed here. A row of such a kind that does not write it is a load error naming the row and the field. A switch that is off when absent
    /// (a 0 or false) is not a number of this sort.
    /// </summary>
    public sealed partial class GameContent
    {
        /// <summary>waves.json: a swarm that comes at a rate (an endless map, the debug spawn rates) comes in batches this many seconds apart ("spawnBatchSeconds").</summary>
        [SaveAdded(29)] public float SpawnBatchSeconds;
        /// <summary>waves.json: a night's day rows start coming at this share of the day ("dayTrickleFromShare") and stop this many seconds before dusk ("dayTrickleEndsBeforeDuskSeconds").</summary>
        [SaveAdded(29)] public float DayTrickleFromShare, DayTrickleEndsBeforeDuskSeconds;
        /// <summary>limits.json: a building hit this recently cannot be mended yet, in seconds ("repairWaitAfterHitSeconds").</summary>
        [SaveAdded(29)] public float RepairWaitAfterHitSeconds;
        /// <summary>limits.json: the first day's checklist asks for this many lumber camps and sawmills ("firstDayCamps", "firstDayMills"); fewer camps at the first dusk brings the early_camps advice.</summary>
        [SaveAdded(29)] public int FirstDayCamps, FirstDayMills;
        /// <summary>limits.json: rules 120, the least a physical hit that armour cuts still does ("armorLeavesAtLeast"); World.AfterArmor reads it.</summary>
        [SaveAdded(30)] public float ArmorLeavesAtLeast;

        /// <summary>The number "key" of a row; a load error when the row does not write it.</summary>
        internal static float Need(JObject o, string key, string row)
        {
            var v = o[key];
            if (v == null || v.Type == JTokenType.Null) throw new ContentException($"{row}: \"{key}\" is missing (a number the rules need, written on its row)");
            return (float)v;
        }

        internal static int NeedInt(JObject o, string key, string row) => (int)System.Math.Round(Need(o, key, row));

        /// <summary>A length from a row, in world units.</summary>
        static float NeedLen(JObject o, string key, string row) => Need(o, key, row) * LengthScale;

        /// <summary>The flight speed of the projectile a row names (its "projectileSpeed", metres a second; 0 lands at once).</summary>
        static float Speed(JObject row, string where) => NeedLen(row, "projectileSpeed", where);

        /// <summary>A feed's numbers that only some ways of shooting need: a chain's jump, a bolt that goes through, a rock's floor; and the store against the item.</summary>
        static void ReadShotNeeds(GameShotKind s, JObject f, string where)
        {
            if (s.Chain > 0) s.ChainRange = NeedLen(f, "chainRangeTiles", where);
            if (s.PierceCount > 1 || s.PierceAir > 0) { s.PierceReach = NeedLen(f, "pierceReachTiles", where); s.PierceWidth = NeedLen(f, "pierceWidthTiles", where); }
            if (s.FullUpToHp > 0) s.FullUpToFloor = Need(f, "fullUpToFloor", where);
            // a store smaller than one item's shots would refuse that item for ever (the scarce ammunition rows)
            if (s.StoreMax > 0 && s.StoreMax < s.ShotsPerItem) throw new ContentException($"{where}: storeMax {s.StoreMax} is below shotsPerItem {s.ShotsPerItem}, so the tower could never take the item");
        }

        /// <summary>Rules 119: a step's store ("stockScale" of the plain storeMax, rounded down) under one item's shots would refuse the item for ever, like storeMax under shotsPerItem.</summary>
        static void CheckTierStock(GameBuildingKind bk, string name)
        {
            if (bk.Tiers == null || bk.FeedByItem == null) return;
            foreach (var tier in bk.Tiers)
                foreach (var f in bk.FeedByItem)
                    if (f != null && f.StoreMax > 0 && World.ScaledStore(f.StoreMax, tier) < f.ShotsPerItem)
                        throw new ContentException($"buildings.json {name} tier {tier.Name}: stockScale {tier.StockScale} makes a store of {World.ScaledStore(f.StoreMax, tier)}, below shotsPerItem {f.ShotsPerItem}");
        }

        /// <summary>An enemy row's numbers that only some kinds need: set alight by touch, a breath, a fire arrow, a siege engine, a dome.</summary>
        static void ReadEnemyNeeds(GameEnemyKind k, JObject e, string row)
        {
            if (k.IgnitesOnTouch) { k.BurnPerSecondOnBuildings = Need(e, "burnPerSecondOnBuildings", row); k.TouchBurnSeconds = Need(e, "touchBurnSeconds", row); }
            if (k.BreathLength > 0) k.BreathUnitBurnSeconds = Need(e, "breathUnitBurnSeconds", row);
            if (k.FireArrowEverySeconds > 0) k.FireArrowDrawSeconds = Need(e, "fireArrowDrawSeconds", row);
            if (k.SiegeWalls) { k.SiegeHoldSeconds = Need(e, "siegeHoldSeconds", row); k.SiegeStep = Need(e, "siegeStepTiles", row) * TileSize; k.SiegeCloseShare = Need(e, "siegeCloseShare", row); }
            if (k.DomeRadius > 0) { k.DomeBesideTiles = NeedInt(e, "domeBesideTiles", row); k.DomeKeepIn = Need(e, "domeKeepIn", row); }
            if (e["dives"] is JObject dive) { k.DiveReach = NeedLen(dive, "reachTiles", row + " dives"); k.DiveSight = NeedLen(dive, "sightTiles", row + " dives"); }
            k.Tramples = J.B(e, "tramples", false);
            ReadNewMonsters(k, e, row);
        }

        /// <summary>A building row's numbers by what it is: every one its repair share, a watcher its wait, a lever its pull.</summary>
        static void ReadBuildingNeeds(GameBuildingKind bk, JObject b, string row)
        {
            bk.RepairShare = Need(b, "repairShare", row);
            if (bk.Watcher) bk.EmptySeconds = Need(b, "emptySeconds", row);
            if (bk.Lever) bk.PullSeconds = Need(b, "pullSeconds", row);
            ReadStoreNeeds(bk, b, row);
        }

        /// <summary>
        /// Rules 123 (FTT-077): a storehouse with "storeMax" holds its own stock of one thing and gives it out at its "itemsPerSecond". "storeMax"
        /// on any other row is refused, and a step's "storeMax" under the store before it (a step that holds less) too.
        /// </summary>
        static void ReadStoreNeeds(GameBuildingKind bk, JObject b, string row)
        {
            bk.StoreMax = J.I(b, "storeMax", 0);
            bool store = bk.Role == BuildingRole.Storehouse && b["kind"]?.ToString() == "storehouse";
            if (bk.StoreMax > 0 && !store) throw new ContentException($"{row}: \"storeMax\" is only for a storehouse");
            int before = bk.StoreMax;
            if (bk.Tiers != null && b["tiers"] is JArray tiers)
                for (int i = 0; i < bk.Tiers.Length && i < tiers.Count; i++)
                {
                    int m = J.I((JObject)tiers[i], "storeMax", 0);
                    if (m <= 0) continue;
                    if (!store || bk.StoreMax <= 0) throw new ContentException($"{row} tier {bk.Tiers[i].Name}: \"storeMax\" is only for a storehouse that has one");
                    if (m < before) throw new ContentException($"{row} tier {bk.Tiers[i].Name}: storeMax {m} is below the store before it ({before})");
                    bk.Tiers[i].StoreMax = before = m;
                }
            if (bk.StoreMax <= 0) return;
            bk.SecondsPerItem = 1f / Need(b, "itemsPerSecond", row);
            bk.OutputCap = 1;
        }

        /// <summary>A wall row: how deep a pile at it grows, and when it stops climbers, how soon one tries again.</summary>
        static void ReadWallNeeds(WallKind wk, JObject wo, string row)
        {
            wk.PileMaxRows = NeedInt(wo, "pileMaxRows", row);
            if (wk.BlocksClimbers) wk.ClimbRetrySeconds = Need(wo, "climbRetrySeconds", row);
        }

        /// <summary>A wall's own gate stands as long as the wall it sits in: both rows write the same hit points, or the load stops.</summary>
        static void CheckGateMatches(Tables t, int wall)
        {
            int gate = t.Walls[wall].GateKind;
            if (gate >= 0 && t.Walls[gate].Hp != t.Walls[wall].Hp)
                throw new ContentException($"buildings.json walls.{t.Walls[gate].Name}: hp {t.Walls[gate].Hp} differs from its wall {t.Walls[wall].Name}'s {t.Walls[wall].Hp}; a gate has its wall's hit points");
        }

        /// <summary>limits.json's numbers of how enemies, fire and repairs behave.</summary>
        static void ReadLimitNeeds(JObject lim, GameContent g, GameTables t)
        {
            const string row = "limits.json";
            t.BeltBurnSeconds = Need(lim, "beltBurnSeconds", row);
            t.CorpseSeconds = Need(lim, "corpseSeconds", row);
            t.BreakerSight = NeedLen(lim, "breakerSightTiles", row);
            t.RoamSight = NeedLen(lim, "roamSightTiles", row);
            t.ShelterLeash = NeedLen(lim, "shelterLeashTiles", row);
            t.RoamWanderSeconds = Need(lim, "roamWanderSeconds", row);
            t.RoamStrollShare = Need(lim, "roamStrollShare", row);
            g.RepairWaitAfterHitSeconds = Need(lim, "repairWaitAfterHitSeconds", row);
            g.FirstDayCamps = NeedInt(lim, "firstDayCamps", row);
            g.FirstDayMills = NeedInt(lim, "firstDayMills", row);
        }

        /// <summary>waves.json's numbers of when a wave comes.</summary>
        static void ReadWaveNeeds(JObject waves, GameContent g)
        {
            g.SpawnBatchSeconds = Need(waves, "spawnBatchSeconds", "waves.json");
            g.DayTrickleFromShare = Need(waves, "dayTrickleFromShare", "waves.json");
            g.DayTrickleEndsBeforeDuskSeconds = Need(waves, "dayTrickleEndsBeforeDuskSeconds", "waves.json");
        }

        /// <summary>hero.json's numbers of his reach and his recall.</summary>
        static void ReadHeroNeeds(JObject h, HeroConfig hero)
        {
            hero.RecallSeconds = Need(h, "recallSeconds", "hero.json");
            hero.WorkReach = NeedLen(h, "workReachTiles", "hero.json");
            hero.WallReach = NeedLen(h, "wallReachTiles", "hero.json");
            hero.LootReach = NeedLen(h, "lootReachTiles", "hero.json");
        }
    }
}
