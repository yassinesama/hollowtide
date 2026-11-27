#nullable enable

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-352 (the bots: a save from before a new item row loaded, then crashed in RollRates). A building keeps lists sized by the
    /// item count (its stock, what it sends on, its shots, its rate buckets). The content check of a save sees new rows of the kinds it
    /// keeps objects for, not a longer item list, so a read state is checked here: sized for another item count, it is an old save.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Null when every building of this state is sized for today's items; else the refusal, in plain words.</summary>
        public string? SizedForOtherItems()
        {
            int items = Tables.Items.Count;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                int had = b.Stock != null && b.Stock.Length != items ? b.Stock.Length
                    : b.Out != null && b.Out.Length != items ? b.Out.Length
                    : b.Shots != null && b.Shots.Length != items ? b.Shots.Length
                    : b.MadeBuckets != null && b.MadeBuckets.Length != items * RateBuckets ? b.MadeBuckets.Length / RateBuckets
                    : b.UsedBuckets != null && b.UsedBuckets.Length != items * RateBuckets ? b.UsedBuckets.Length / RateBuckets
                    : -1;
                if (had >= 0) return $"the content's items changed since this save (it knew {had} items, this build {items})";
            }
            return null;
        }
    }
}
