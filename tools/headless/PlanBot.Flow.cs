#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// What a supply line must carry for a tower (feed-the-towers-fight, design's "line room"). Towers shoot only at night and start it with a full
    /// store, so a tower is not a drain of its rate while firing (UsesPerMinute) around the clock.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>The seconds a tower of this kind is counted to fire on the coming night: until its wave's last group comes, and the window after it.</summary>
        public static float NightSeconds(Sim sim, BuildingKind k)
        {
            int day = Math.Max(1, sim.State.Clock.Day);
            var known = nightSeconds.GetOrCreateValue(sim);   // a night's rows do not change in its day
            if (known.TryGetValue(day, out float seconds)) return seconds;
            var rows = WaveRows(sim, day);
            return known[day] = NightFloor + (rows.Count == 0 ? 0 : rows.Max(r => r.DelaySeconds));
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Sim, Dictionary<int, float>> nightSeconds = new System.Runtime.CompilerServices.ConditionalWeakTable<Sim, Dictionary<int, float>>();

        /// <summary>The feed a tower is counted on: its wood feed, else its first.</summary>
        static ShotKind? CountedFeed(Tables T, BuildingKind k)
        {
            if (k.Role != BuildingRole.Tower || k.FeedByItem == null) return null;
            int wood = T.Items.Find("wood");
            return wood >= 0 && wood < k.FeedByItem.Length && k.FeedByItem[wood] != null ? k.FeedByItem[wood] : k.FeedByItem.FirstOrDefault(x => x != null);
        }

        /// <summary>
        /// Items a minute a line must carry for a tower: the larger of what the night asks past its store, spread over the night, and what fills its
        /// store before nightfall (held: the shots in it now; none for a tower not built yet).
        /// </summary>
        public static float NeedPerMinute(Sim sim, BuildingKind k, float held, float secondsToNight)
        {
            var f = CountedFeed(sim.Content.Tables, k);
            if (f == null) return 0;
            float night = NightSeconds(sim, k), per = Math.Max(1, f.ShotsPerItem), store = f.StoreMax > 0 ? f.StoreMax : k.HopperMax * per;
            float past = Math.Max(0, f.ShotsPerSecond * night - store) / per / night * 60;
            float fill = secondsToNight <= 0 ? 0 : Math.Max(0, store - held) / per / Math.Max(10, secondsToNight) * 60;
            return Math.Min(UsesPerMinute(sim.Content.Tables, k), Math.Max(past, fill));   // never more than it can shoot
        }
        /// <summary>The same for a tower not built yet, its store filled before this night.</summary>
        float NeedPerMinute(int kind) => NeedPerMinute(sim, T.Buildings[kind], 0, SecondsToNight());

        /// <summary>The towers that stood empty over 5 s on their last night, per game: the line of one keeps the count of towers firing without stop.</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Sim, HashSet<int>> starved = new System.Runtime.CompilerServices.ConditionalWeakTable<Sim, HashSet<int>>();
        void NoteStarved(NightLine n)
        {
            var set = starved.GetOrCreateValue(sim);
            foreach (var t in n.Towers) if (t.Value.EmptySeconds > 5) set.Add(t.Key); else set.Remove(t.Key);
        }

        /// <summary>What a line's towers need of it a minute (NeedPerMinute); a line with a tower that starved last night: their rate while firing.</summary>
        static float LineNeeds(Sim sim, IEnumerable<int> towers)
        {
            var w = sim.World; var T = sim.Content.Tables; float sum = 0, firing = 0; bool dry = false;
            starved.TryGetValue(sim, out var set);
            float left = sim.State.Clock.Phase == Phase.Night ? 0 : sim.State.Clock.SecondsLeftInPhase;
            foreach (int id in towers)
            {
                if (!w.Buildings.TryResolve(id, out int s)) continue;
                var b = w.Buildings.items[s]; var k = T.Buildings[b.Kind]; float held = 0;
                if (k.FeedByItem != null && b.Shots != null) for (int i = 0; i < k.FeedByItem.Length && i < b.Shots.Length; i++) if (k.FeedByItem[i] != null) held += b.Shots[i] + (b.Stock != null && i < b.Stock.Length ? b.Stock[i] * k.FeedByItem[i].ShotsPerItem : 0);
                sum += NeedPerMinute(sim, k, held, left); firing += UsesPerMinute(T, k); dry |= set != null && set.Contains(id);
            }
            return dry ? firing : sum;
        }

        /// <summary>
        /// A kind that shoots on at most half the goods a minute of the hungriest tower the line feeds (the rows: arrow 30 wood a minute, volley 12,
        /// ballista 3): it may join a line that is full by the count of towers firing without stop.
        /// </summary>
        bool Thrifty(SupplyLine line, int kind) => UsesPerMinute(T, T.Buildings[kind]) is var u && u > 0 && line.Towers.Any(id => St.Buildings.TryResolve(id, out int x) && UsesPerMinute(T, T.Buildings[St.Buildings.Items[x].Kind]) >= 2 * u);
        /// <summary>A line has room for one more of this kind: its flow to spare while all fire, or for a thrifty kind what the night asks past the stores.</summary>
        bool RoomFor(SupplyLine line, int kind)
        {
            var k = T.Buildings[kind];
            if (!Feeds(line)) return false;
            // past the old count only what the pile pays now: else the need is offered for nothing and lays belts (24 Nov: day 1 changed, night 3 burnt)
            return SpareFor(line, k) >= UsesPerMinute(T, k) || St.Clock.Phase != Phase.Night && Usable(line, k) > 0 && TowerPriceItems(T).All(i => LacksOf(kind, 1, i) <= 0) && Thrifty(line, kind) && Usable(line, k) - LineNeeds(sim, line.Towers) >= NeedPerMinute(kind);
        }

        /// <summary>Towers with no shots, since when (ticks).</summary>
        readonly Dictionary<int, long> drySince = new Dictionary<int, long>();
        /// <summary>Once a second: a standing tower with no shots for 45 s says its branch brings it nothing, whatever the line's sum says.</summary>
        void NoteDry()
        {
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s];
                if (St.Clock.Phase == Phase.Night || b.Wrecked || b.Rising || !St.IsTower(b) || b.Shots == null || HeldShots(b) > 0) { drySince.Remove(b.Id); continue; }
                if (!drySince.ContainsKey(b.Id)) drySince[b.Id] = sim.TickCount;
            }
        }
        bool Dry(int id) => drySince.TryGetValue(id, out long since) && sim.TickCount - since >= 45 * SimTime.TicksPerSecond && St.Buildings.TryResolve(id, out int s) && HeldShots(St.Buildings.Items[s]) == 0;
        static float HeldShots(in Building b) => b.Shots == null ? 0 : b.Shots.Sum();
        /// <summary>By day and dusk: none of the line's towers stands dry (in the night they run dry by shooting).</summary>
        bool Feeds(SupplyLine line) => St.Clock.Phase == Phase.Night || !line.Towers.Any(Dry);

        /// <summary>The damage one item of the counted feed deals to a group by this kind's row (its shots an item, the crowd in its splash): what a full line is ranked by.</summary>
        public static float DamagePerItem(Tables T, BuildingKind k, EnemyKind e, int count)
        {
            var f = CountedFeed(T, k);
            return f == null || f.ShotsPerSecond <= 0 ? 0 : TowerDps(T, k, e, count) / f.ShotsPerSecond * Math.Max(1, f.ShotsPerItem);
        }
    }
}
