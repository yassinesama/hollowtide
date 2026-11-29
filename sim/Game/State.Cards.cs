#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 23 Nov (card replay-click, "click things in a replay just like in the game"): everything a building's card shows, in one object: the live
    /// card (the bridge's StatsOf) and the picture (RenderSnapshot.BuildingCards, which a film keeps) are both filled by State.FillBuildingCard.
    /// </summary>
    public sealed class BuildingCard
    {
        public int Id;
        /// <summary>Per item: made and needed a minute, measured now and at full speed (State.BuildingStats).</summary>
        public readonly List<ItemRate> Rates = new List<ItemRate>();
        /// <summary>A tower (it is fed ammo): its shots a minute now and at most, range and damage a shot (State.TowerStats).</summary>
        public bool Tower; public TowerStatsView Stats;
        /// <summary>The maker card: one line per recipe, the in and out stocks with their caps (State.MakerCard).</summary>
        public readonly List<MakeLine> Makes = new List<MakeLine>();
        public readonly List<StockLine> Ins = new List<StockLine>(), Outs = new List<StockLine>();
        /// <summary>The bought techs boosting it now, and how its numbers stand without them: plain rate = made / RateScale; on a tower, plain range = Range - RangeAdd, plain shots = ShotsPerMinute x ReloadScale.</summary>
        public readonly List<string> Boosts = new List<string>();
        public float RateScale = 1f, RangeAdd, ReloadScale = 1f;
        /// <summary>What it is making now: an item or a unit kind (-1 none), how far (0..1), seconds left, and what it is short of.</summary>
        public int CookItem = -1, CookUnit = -1; public float Progress, SecondsLeft;
        public readonly List<ItemShort> Missing = new List<ItemShort>();
        /// <summary>FTT-307, a garrison barracks: per entry of its list, the unit, alive, wanted and most; and the items still to come to reach the wanted counts, what it holds taken off.</summary>
        public readonly List<GarrisonLine> Garrison = new List<GarrisonLine>();
        public readonly List<ItemShort> ToCome = new List<ItemShort>();
        /// <summary>FTT-324, a fed garrison: its fed item that came in during the window (the row's windowSeconds) and how many soldiers that feeds; -1 both when not fed.</summary>
        public int FedCount = -1, FedSoldiers = -1;

        /// <summary>
        /// 29 Nov (his play: "In the barracks, the progression bar goes up and down"): this card becomes a copy of another, every field, so the
        /// pictures the screen takes in turn all show the one fill (SnapshotFiller.FillCards). A field added above is copied here too
        /// (SnapshotCardTests checks every field by reflection).
        /// </summary>
        public void CopyFrom(BuildingCard o)
        {
            Id = o.Id;
            Rates.Clear(); Rates.AddRange(o.Rates);
            Tower = o.Tower; Stats = o.Stats;
            Makes.Clear(); Makes.AddRange(o.Makes);
            Ins.Clear(); Ins.AddRange(o.Ins);
            Outs.Clear(); Outs.AddRange(o.Outs);
            Boosts.Clear(); Boosts.AddRange(o.Boosts);
            RateScale = o.RateScale; RangeAdd = o.RangeAdd; ReloadScale = o.ReloadScale;
            CookItem = o.CookItem; CookUnit = o.CookUnit; Progress = o.Progress; SecondsLeft = o.SecondsLeft;
            Missing.Clear(); Missing.AddRange(o.Missing);
            Garrison.Clear(); Garrison.AddRange(o.Garrison);
            ToCome.Clear(); ToCome.AddRange(o.ToCome);
            FedCount = o.FedCount; FedSoldiers = o.FedSoldiers;
        }
    }

    /// <summary>One line of a garrison: the unit kind, how many of it are alive (out or inside), inside now (FTT-323: by day all), wanted and at most; FTT-359: the fire level it opens at.</summary>
    public struct GarrisonLine { public int Unit, Alive, Inside, Wanted, Most, FromLevel; }

    /// <summary>23 Nov (card replay-click): one live monster's card (State.EnemyCard) with its resists and weaknesses, for the live card and the picture alike.</summary>
    public sealed class EnemyCardView
    {
        public EnemyCard Card;
        public readonly List<DamageLine> Resists = new List<DamageLine>(), WeakTo = new List<DamageLine>();

        /// <summary>29 Nov: this card becomes a copy of another, every field (as BuildingCard.CopyFrom).</summary>
        public void CopyFrom(EnemyCardView o)
        {
            Card = o.Card;
            Resists.Clear(); Resists.AddRange(o.Resists);
            WeakTo.Clear(); WeakTo.AddRange(o.WeakTo);
        }
    }

    public sealed partial class State
    {
        [NotSaved] readonly List<BoostLine> cardBoosts = new List<BoostLine>();

        /// <summary>Fills a building's card by id (the one place its figures are worked out); false when it is gone. Allocates nothing once the lists have grown.</summary>
        public bool FillBuildingCard(int buildingId, BuildingCard a)
        {
            if (!Buildings.TryResolve(buildingId, out int slot)) return false;
            ref readonly var b = ref Buildings.Get(slot);
            var kind = BuildingKindOf(b);
            a.Id = buildingId;
            BuildingStats(b, a.Rates);
            a.Tower = kind.FeedByItem != null;
            a.Stats = a.Tower ? TowerStats(b) : default;
            MakerCard(b, a.Makes, a.Ins, a.Outs);
            Boosts(b, cardBoosts);
            a.Boosts.Clear();
            foreach (var bl in cardBoosts) a.Boosts.Add(bl.TechId);
            var r = Rates(b);
            a.RateScale = r.PlainPerMinute > 0 && r.PerMinute > 0 ? r.PerMinute / r.PlainPerMinute : 1f;
            a.RangeAdd = a.Tower ? r.Range - r.PlainRange : 0f;
            a.ReloadScale = a.Tower && r.ShotsPerMinute > 0 ? r.PlainShotsPerMinute / r.ShotsPerMinute : 1f;
            var job = BuildingJob(b, a.Missing);
            a.CookItem = -1; a.CookUnit = -1; a.Progress = 0; a.SecondsLeft = 0;
            if (kind.Recipes != null && job.Recipe >= 0 && job.Recipe < kind.Recipes.Length)
            {
                var rec = kind.Recipes[job.Recipe];
                if (job.UnitKind >= 0) a.CookUnit = job.UnitKind;
                else if (rec.Out.Length > 0) a.CookItem = rec.Out[0];
                a.Progress = job.Progress;
                a.SecondsLeft = rec.Seconds * (1f - job.Progress) / sim.World.RecipeSpeed(kind);   // FTT-218: at the speed it really works
            }
            GarrisonCard(b, kind, a);
            return true;
        }

        void GarrisonCard(in Building b, BuildingKind kind, BuildingCard a)
        {
            a.Garrison.Clear(); a.ToCome.Clear();
            a.FedCount = a.FedSoldiers = -1;
            if (!kind.Garrison) return;
            var w = sim.World;
            if (kind.FedItem >= 0) { a.FedCount = w.FedCount(b.Id); a.FedSoldiers = w.FedSoldiers(b.Id, kind); }
            for (int r = 0; r < kind.Recipes.Length; r++)
            {
                var rec = kind.Recipes[r];
                a.Garrison.Add(new GarrisonLine { Unit = rec.UnitKind, Alive = w.GarrisonAlive(b.Id, rec.UnitKind), Inside = w.GarrisonInside(b.Id, r), Wanted = w.GarrisonWanted(b.Id, r, kind), Most = rec.Max, FromLevel = rec.FromLevel });
            }
            for (int item = 0; item < b.Stock.Length; item++)
            {
                int toCome = w.GarrisonNeeds(b, kind, item) - b.Stock[item];
                if (toCome > 0) a.ToCome.Add(new ItemShort { Item = item, Short = toCome });
            }
        }

        /// <summary>Fills one live monster's card by id; false when it is gone.</summary>
        public bool FillEnemyCard(int enemyId, EnemyCardView a) => EnemyCard(enemyId, out a.Card, a.Resists, a.WeakTo);
    }
}
