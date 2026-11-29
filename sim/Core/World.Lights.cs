#nullable enable
using System;

namespace Hollowtide.Core
{
    // The small light on a standing building: what it did over the last 10 seconds, read from its stall reason and its counters.
    // Only for the screen: nothing in the run reads it, so it stays out of the state hash and a replay stays the same.
    public sealed partial class World
    {
        /// <summary>The work counter's window (10 seconds), the grace after a building stands, and the time at nothing before it counts as stopped (3 seconds each).</summary>
        public const int LightWindowTicks = 200, LightGraceTicks = 60, LightStoppedTicks = 60;
        /// <summary>
        /// Yassine, 8 Nov evening: a light changes only once its new judgement has held 5 seconds (no flicker green, amber, red), and a maker
        /// waiting for input is red only when nothing at all has arrived for 15 seconds; before that, starved, it is amber.
        /// </summary>
        public const int LightStarvedTicks = 300;
        /// <summary>The 5 s hold, in ticks (a test of the judgement alone sets 0).</summary>
        public int LightHoldTicks = 100;
        /// <summary>An unloader's pile counts as low under this many of its item.</summary>
        public const int LightPileLow = 10;
        /// <summary>The goal's light by its share of hit points: amber under the first, red under the second.</summary>
        public const float LightGoalLow = 0.5f, LightGoalGoingOut = 0.2f;

        /// <summary>How many buildings show red right now, for the count on the top bar.</summary>
        public int RedLights { get; private set; }

        /// <summary>Allocates nothing. After everything else in the tick, so it reads this tick's stall reasons.</summary>
        void StepLights()
        {
            int red = 0;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref Building b = ref Buildings.items[s];
                var k = Tables.Buildings[b.Kind];
                b.Idle = b.Wrecked || b.Rising ? IdleReason.None : IdleOf(b, k);
                if (b.Wrecked || b.Rising || !(s == goalSlot || IsLit(k))) { b.Light = BuildingLight.None; b.LightReason = LightReason.NotLit; continue; }
                CountWork(ref b, k, s);
                if (Tick - b.StoodTick < LightGraceTicks) { b.Light = BuildingLight.None; b.LightReason = LightReason.Grace; continue; }
                if (s == goalSlot) b.Light = GoalLight(b, out b.LightReason); // the core shows its hit points at once
                else
                {
                    var now = LightOf(b, k, out var why);
                    // 11 Nov night: a tower red for no shots leaves red the tick it holds one again, so a fed tower never shows red (Yassine's red column beside a full belt).
                    bool refilled = b.Light == BuildingLight.Red && b.LightReason == LightReason.EmptyShots && now != BuildingLight.Red;
                    if (b.Light == BuildingLight.None || now == b.Light || refilled) { b.Light = now; b.LightReason = why; b.PendingLight = now; b.PendingSince = Tick; }
                    else
                    {
                        if (now != b.PendingLight) { b.PendingLight = now; b.PendingReason = why; b.PendingSince = Tick; }
                        if (Tick - b.PendingSince >= LightHoldTicks) { b.Light = now; b.LightReason = why; }
                    }
                }
                if (b.Light == BuildingLight.Red) red++;
            }
            RedLights = red;
        }

        void CountWork(ref Building b, BuildingKind k, int slot)
        {
            bool busy;
            switch (k.Role)
            {
                case BuildingRole.Tower:
                    busy = InfiniteAmmo || HasShots(b, k);
                    break;
                case BuildingRole.Extractor:
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                case BuildingRole.Unloader:
                    busy = b.Stall == StallReason.None;
                    if (!busy) b.LastStall = b.Stall;
                    int at = Tick % LightWindowTicks;
                    ulong bit = 1UL << (at & 63);
                    if (((b.WorkBits[at >> 6] & bit) != 0) != busy) { b.WorkBits[at >> 6] ^= bit; b.WorkCount += busy ? 1 : -1; }
                    if (k.FewNodes > 0 && (Tick + slot) % SimTime.TicksPerSecond == 0)
                    {
                        int inReach = 0;
                        inReach = NodesStandingFor(b, k);   // 29 Nov: bare, regrowing trees count too, and a camp beside its trees has a worked kind (World.WorkedKind.cs)
                        b.NodesInReach = inReach;
                    }
                    break;
                default:
                    return;
            }
            b.IdleTicks = busy ? 0 : b.IdleTicks + 1;
            // 11 Nov night: when a tower runs dry, remember it (the last two times), for "feed too slow".
            if (k.Role == BuildingRole.Tower && b.IdleTicks == 1) { b.DryPrevTick = b.DryLastTick; b.DryLastTick = Tick; }
        }

        /// <summary>"Feed too slow" (11 Nov night): a tower that ran dry twice within this many ticks and holds shots again shows amber.</summary>
        public const int LightFeedSlowTicks = 60 * 20;

        public const int RateBucketTicks = 200, RateBuckets = 6;

        /// <summary>Counts n of item (or shots, item -1) into this building's card for the current 10 s bucket, clearing the buckets it passed.</summary>
        internal void CountRate(ref Building b, int kind, int item, int n)
        {
            int items = Tables.Items.Count;
            if (b.ShotBuckets == null) { b.MadeBuckets = new int[items * RateBuckets]; b.UsedBuckets = new int[items * RateBuckets]; b.ShotBuckets = new int[RateBuckets]; b.RateBucket = Tick / RateBucketTicks; }
            RollRates(ref b);
            int at = b.RateBucket % RateBuckets;
            if (kind == 2) b.ShotBuckets[at] += n;
            else if (kind == 0) b.MadeBuckets[item * RateBuckets + at] += n;
            else b.UsedBuckets[item * RateBuckets + at] += n;
        }

        /// <summary>Moves the buckets on to now, clearing the ones for the 10 s spans that passed with nothing counted.</summary>
        internal void RollRates(ref Building b)
        {
            if (b.ShotBuckets == null) return;
            int now = Tick / RateBucketTicks, items = Tables.Items.Count;
            for (int step = 0; step < RateBuckets && b.RateBucket < now; step++)
            {
                b.RateBucket++;
                int at = b.RateBucket % RateBuckets;
                b.ShotBuckets[at] = 0;
                for (int i = 0; i < items; i++) { b.MadeBuckets[i * RateBuckets + at] = 0; b.UsedBuckets[i * RateBuckets + at] = 0; }
            }
            b.RateBucket = now;
        }

        /// <summary>The light of anything on the map by id, so a screen keeps no list of kinds: a belt, a fork, a wall, a gate or an id gone answers None with NotLit.</summary>
        public BuildingLight LightOfId(int id, out LightReason why)
        {
            why = LightReason.NotLit;
            if (!Buildings.TryResolve(id, out int s)) return BuildingLight.None;
            why = Buildings.items[s].LightReason;
            return Buildings.items[s].Light;
        }

        static bool IsLit(BuildingKind k)
        {
            if (k.NoLight) return false;
            switch (k.Role)
            {
                case BuildingRole.Tower: return k.FeedByItem != null;
                case BuildingRole.Storehouse:
                case BuildingRole.Extractor:
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                case BuildingRole.Unloader: return true;
                default: return false;
            }
        }

        BuildingLight LightOf(in Building b, BuildingKind k, out LightReason why)
        {
            switch (k.Role)
            {
                case BuildingRole.Tower: return TowerLight(b, k, out why);
                case BuildingRole.Storehouse: return StoreLight(b, out why);
                default: return WorkLight(b, k, out why);
            }
        }

        BuildingLight WorkLight(in Building b, BuildingKind k, out LightReason why)
        {
            why = LightReason.None;
            if (b.Paused) { why = LightReason.Paused; return BuildingLight.Amber; } // the player stopped it: amber, never red
            if (b.IdleTicks >= LightStoppedTicks)
            {
                // A way out that is full is a line backing up, which clears by itself; so is a barracks at the unit cap. Only no way out at all is stopped.
                if (b.Stall == StallReason.OutputFull && (b.OutWayCount > 0 || k.Role == BuildingRole.Barracks)) { why = LightReason.BackingUp; return BuildingLight.Amber; }
                // A maker waiting for input: starved but fed now and then is amber; red only when nothing at all has come for 15 s.
                if (k.Role == BuildingRole.Refiner && b.Stall == StallReason.NoInput && Tick - Math.Max(b.ArrivedTick, b.StoodTick) < LightStarvedTicks) { why = LightReason.Slow; return BuildingLight.Amber; }
                why = b.Stall != StallReason.NodeEmpty ? (LightReason)b.Stall : k.FewNodes > 0 ? LightReason.NoTrees : LightReason.RockEmpty;
                return BuildingLight.Red;
            }
            if (k.Role == BuildingRole.Unloader && b.UnloaderItem >= 0 && pile[b.UnloaderItem] < LightPileLow) { why = LightReason.PileLow; return BuildingLight.Amber; }
            if (k.FewNodes > 0 && b.NodesInReach < k.FewNodes) { why = LightReason.FewTrees; return BuildingLight.Amber; }
            int seen = Math.Min(Tick - b.StoodTick + 1, LightWindowTicks); // a young building is judged on the time it has stood
            if (b.WorkCount * 2 < seen)
            {
                why = b.LastStall == StallReason.OutputFull ? LightReason.BackingUp : LightReason.Slow;
                return BuildingLight.Amber;
            }
            return BuildingLight.Green;
        }

        /// <summary>Why this standing building is doing nothing now (IdleReason), from what the tick left on it: its shots, HoldFire, target and stall.</summary>
        IdleReason IdleOf(in Building b, BuildingKind k)
        {
            if (k.Role == BuildingRole.Tower)
            {
                if (b.FrozenLeft > 0) return IdleReason.Frozen;
                if (!InfiniteAmmo && !HasShots(b, k)) return IdleReason.NoAmmo;
                if (b.HoldFire == HoldFire.OnlyImmune) return IdleReason.WrongAmmo;
                if (b.HoldFire == HoldFire.TooClose) return IdleReason.HoldingFire;
                if (b.TargetId == 0 && b.Cooldown <= 0) return IdleReason.NoTarget;
                return IdleReason.None;
            }
            switch (b.Stall)
            {
                case StallReason.NoInput: return IdleReason.NoInput;
                case StallReason.OutputFull: return IdleReason.OutputFull;
                case StallReason.Frozen: return IdleReason.Frozen;
                case StallReason.Paused: return IdleReason.Paused;
                case StallReason.NodeEmpty: return IdleReason.NodeEmpty;
                case StallReason.NoRecipe: return IdleReason.NoRecipe;
                case StallReason.NothingPicked: return IdleReason.NothingPicked;
                case StallReason.PileEmpty: return IdleReason.PileEmpty;
                case StallReason.UnitCap: return IdleReason.UnitCap;
                case StallReason.NoTaker: return IdleReason.NoTaker;
                case StallReason.NoWayOut: return IdleReason.NoWayOut;
                default: return IdleReason.None;
            }
        }

        BuildingLight TowerLight(in Building b, BuildingKind k, out LightReason why)
        {
            why = LightReason.None;
            if (!InfiniteAmmo)
            {
                if (b.IdleTicks >= LightStoppedTicks) { why = LightReason.EmptyShots; return BuildingLight.Red; }
                if (b.DryPrevTick > 0 && Tick - b.DryPrevTick <= LightFeedSlowTicks) { why = LightReason.FeedSlow; return BuildingLight.Amber; } // ran dry twice in the last minute
                if (!ShotsAboveFifth(b, k)) { why = LightReason.LowShots; return BuildingLight.Amber; }
            }
            if (b.FrozenLeft > 0) { why = LightReason.Frozen; return BuildingLight.Amber; }
            return BuildingLight.Green;
        }

        BuildingLight StoreLight(in Building b, out LightReason why)
        {
            why = LightReason.None;
            if (b.Paused) { why = LightReason.Paused; return BuildingLight.Amber; }   // a storehouse with its own stock, stopped by the player
            if (Tick - b.ArrivedTick <= LightWindowTicks) return BuildingLight.Green;
            why = b.BeltsIn > 0 ? LightReason.QuietStore : LightReason.NoBelt;
            return BuildingLight.Amber;
        }

        static BuildingLight GoalLight(in Building b, out LightReason why)
        {
            why = LightReason.None;
            float share = b.MaxHp > 0 ? b.Hp / b.MaxHp : 0;
            if (share < LightGoalGoingOut) { why = LightReason.GoalGoingOut; return BuildingLight.Red; }
            if (share < LightGoalLow) { why = LightReason.GoalLow; return BuildingLight.Amber; }
            return BuildingLight.Green;
        }

        static bool HasShots(in Building b, BuildingKind k)
        {
            if (k.FeedByItem == null) return true;
            for (int i = 0; i < k.FeedByItem.Length; i++)
                if (k.FeedByItem[i] != null && (b.Shots[i] > 0 || b.Stock[i] > 0)) return true;
            return false;
        }

        /// <summary>Any one ammo it holds fills at least a fifth of what that ammo can hold.</summary>
        bool ShotsAboveFifth(in Building b, BuildingKind k)
        {
            for (int i = 0; i < k.FeedByItem.Length; i++)
            {
                var f = k.FeedByItem[i];
                if (f == null) continue;
                int shots = b.Shots[i] + b.Stock[i] * f.ShotsPerItem;
                int most = StoreOf(b, k, i);
                if (shots > 0 && shots * 5 >= most) return true;
            }
            return false;
        }

        /// <summary>A building stands from now: its light starts over, in grace.</summary>
        static void StartLight(ref Building b, int tick)
        {
            b.StoodTick = tick;
            b.IdleTicks = 0;
            b.WorkCount = 0;
            b.LastStall = StallReason.None;
            Array.Clear(b.WorkBits, 0, b.WorkBits.Length);
        }
    }
}
