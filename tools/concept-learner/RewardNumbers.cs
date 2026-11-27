using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// The reward's numbers, read from reward.json (23 Nov, his "always use one source of truth, so when you tweak rewards, it should be
    /// there too"): every number Games.Reward uses comes from that file by the term's key, and the version is the file's own. The file
    /// read is the copy beside the built program (the build copies it there, so a proof's pinned program keeps its own), or --reward.
    /// The program stops when a number the code asks for is missing, and when the file has a term or a number the code never reads.
    /// </summary>
    public sealed class RewardNumbers
    {
        public string Version, FilePath;
        /// <summary>The terms that do not count in the hero drill (their "inDrill" is false in the file): they judge a base the hero does not build.</summary>
        public HashSet<string> OffInDrill = new HashSet<string>();
        public double KillFirst, PerTowerKill, TowerKillsMost, FireLowestMost, FireDamagePer, FireDamageMost, HeroLifePer, HeroLifeMost, HeroDeathEach,
            HeroDamageMost, HeroDamageHalf, PerHeroKill, HeroKillsMost, TowerDamageMost, TowerDamageHalf, PerAmmoMost, PerAmmoHalf, BuildingPriceOneIn,
            LostEarningsPer, LostEarningsMost, UnfedMost, NoCampPerSecond, NoCampMost, BeforeCampEach, BeforeCampPerBeltMetre, BeforeCampMost,
            CoverTonightMost, NightHeld, CoverNextMost, ShortNightMost, NightSeconds, CleanNight, PerSecond, DrillHeroDamagePer, MakersIdlePer, MakersIdleMost,
            FireTonightMost, FireNextMost, HeroLifeAtNightfallMost, NeverFedEach, NeverFedMost,
            IdlePilePer, IdlePileMost, ReserveMost, TowerLostPer, TowerLostMost, BossMost, LetInPerDamage, LetInMost, ExposedEach, ExposedSeconds, ExposedMost,
            UselessEach, UselessSeconds, UselessMost, HoldFullAt, HoldMost, WallLifeMost,
            SoldierSlowPer, SoldierSlowMost, PerRaiderKilled, RaidersKilledMost, FishGearPer, FishGearMost;   // FTT-340, Reward.Garrison.cs

        public static RewardNumbers Load(string file = null)
        {
            file ??= new[] { Path.Combine(AppContext.BaseDirectory, "reward.json"), Path.Combine(Program.Here(), "reward.json") }.First(File.Exists);
            var doc = JObject.Parse(File.ReadAllText(file));
            // retired terms (doc "retired") keep their last numbers and the reason they went; the code reads none of them
            var terms = new Dictionary<string, JObject>();
            foreach (JObject t in (JArray)doc["terms"])
            {
                string key = (string)t["key"] ?? throw new InvalidOperationException($"{file}: a term has no key");
                if (!terms.TryAdd(key, t)) throw new InvalidOperationException($"{file}: the key {key} is there twice");
            }
            var read = new HashSet<string>();
            double N(string key, string name)
            {
                if (!terms.TryGetValue(key, out var t)) throw new InvalidOperationException($"{file}: the code asks for the term {key} and the file has none");
                var v = name == "most" ? t["most"] : t["numbers"]?[name];
                if (v == null || v.Type == JTokenType.Null) throw new InvalidOperationException($"{file}: the code asks for {key}.{name} and the file has no such number");
                read.Add(key + "." + name);
                return (double)v;
            }
            var r = new RewardNumbers
            {
                Version = (string)doc["version"] ?? throw new InvalidOperationException($"{file}: no version"), FilePath = file,
                KillFirst = N("tower-kill-first", "most"),
                PerTowerKill = N("tower-kills", "perKill"), TowerKillsMost = N("tower-kills", "most"),
                FireLowestMost = N("fire-lowest", "most"),
                FireDamagePer = N("fire-damage", "per"), FireDamageMost = N("fire-damage", "most"),
                HeroLifePer = N("hero-life", "per"), HeroLifeMost = N("hero-life", "most"),
                HeroDeathEach = N("hero-deaths", "each"),
                HeroDamageMost = N("hero-damage", "most"), HeroDamageHalf = N("hero-damage", "half"),
                PerHeroKill = N("hero-kills", "perKill"), HeroKillsMost = N("hero-kills", "most"),
                TowerDamageMost = N("tower-damage", "most"), TowerDamageHalf = N("tower-damage", "half"),
                PerAmmoMost = N("damage-per-ammo", "most"), PerAmmoHalf = N("damage-per-ammo", "half"),
                BuildingPriceOneIn = N("building-price", "oneIn"),
                LostEarningsPer = N("lost-earnings", "per"), LostEarningsMost = N("lost-earnings", "most"),
                UnfedMost = N("towers-unfed", "most"),
                NoCampPerSecond = N("no-camp-seconds", "perSecond"), NoCampMost = N("no-camp-seconds", "most"),
                BeforeCampEach = N("built-before-first-camp", "each"), BeforeCampPerBeltMetre = N("built-before-first-camp", "perBeltMetre"), BeforeCampMost = N("built-before-first-camp", "most"),
                CoverTonightMost = N("cover-tonight", "most"),
                NightHeld = N("night-held", "most"),
                CoverNextMost = N("cover-next", "most"),
                ShortNightMost = N("short-night", "most"), NightSeconds = N("short-night", "nightSeconds"),
                CleanNight = N("clean-night", "most"),
                PerSecond = N("seconds-lasted", "perSecond"),
                DrillHeroDamagePer = N("drill-hero-damage", "per"),
                MakersIdlePer = N("makers-idle", "per"), MakersIdleMost = N("makers-idle", "most"),
                HeroLifeAtNightfallMost = N("hero-life-at-nightfall", "most"),
                NeverFedEach = N("towers-never-fed", "each"), NeverFedMost = N("towers-never-fed", "most"),
                FireTonightMost = N("stone-against-fire-tonight", "most"), FireNextMost = N("stone-against-fire-next", "most"),
                IdlePilePer = N("idle-pile", "per"), IdlePileMost = N("idle-pile", "most"),
                ReserveMost = N("reserve", "most"),
                TowerLostPer = N("tower-lost", "per"), TowerLostMost = N("tower-lost", "most"),
                BossMost = N("boss-progress", "most"),
                LetInPerDamage = N("monsters-let-in", "perDamage"), LetInMost = N("monsters-let-in", "most"),
                ExposedEach = N("base-exposed", "each"), ExposedSeconds = N("base-exposed", "seconds"), ExposedMost = N("base-exposed", "most"),
                UselessEach = N("walls-useless", "each"), UselessSeconds = N("walls-useless", "seconds"), UselessMost = N("walls-useless", "most"),
                HoldFullAt = N("hold-margin", "fullAt"), HoldMost = N("hold-margin", "most"),
                WallLifeMost = N("wall-life", "most"),
                SoldierSlowPer = N("soldier-slowdown", "per"), SoldierSlowMost = N("soldier-slowdown", "most"),
                PerRaiderKilled = N("raiders-killed-by-soldiers", "perKill"), RaidersKilledMost = N("raiders-killed-by-soldiers", "most"),
                FishGearPer = N("fish-and-gear", "per"), FishGearMost = N("fish-and-gear", "most"),
            };
            foreach (var kv in terms) if (kv.Value["inDrill"] != null && !(bool)kv.Value["inDrill"]) r.OffInDrill.Add(kv.Key);
            // nothing in the file the code does not read: a term, a number of a term, or a cap
            foreach (var (key, t) in terms.Select(kv => (kv.Key, kv.Value)))
            {
                var has = ((JObject)t["numbers"] ?? new JObject()).Properties().Select(p => key + "." + p.Name).ToList();
                if (t["most"] != null && t["most"].Type != JTokenType.Null) has.Add(key + ".most");
                if (has.Count == 0) throw new InvalidOperationException($"{file}: the term {key} has no number");
                foreach (string h in has) if (!read.Contains(h)) throw new InvalidOperationException($"{file}: the file has {h} and the code never reads it");
            }
            return r;
        }
    }
}
