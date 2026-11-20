using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Towers, units, enemies, projectiles, damage and status effects.
    public sealed partial class World
    {
        /// <summary>When true, enemies cannot lose hit points (the benchmark keeps 2000 alive this way).</summary>
        internal bool EnemiesImmortal;
        /// <summary>When true, tower hoppers never run out (benchmark only).</summary>
        internal bool InfiniteAmmo;

        // ----- picking a target -----

        /// <summary>"Focus first" codes (SetFocus, 11 Nov): none set (the holder's own rule), nearest, the boss, flyers, ranged enemies, the lowest health; FocusKindBase plus an enemy kind index for one kind.</summary>
        public const int FocusNone = 0, FocusNearest = 1, FocusFlyers = 3, FocusRanged = 4, FocusLowestHp = 5, FocusStrongest = 6, FocusFurthest = 7, FocusKindBase = 100;   // 19 Nov night: strongest (most life left), furthest (furthest along its road, nearest the fire)
        /// <summary>An enemy that shoots from at least this far (metres) counts as ranged for "Focus first".</summary>
        public const float RangedFrom = 3f;
        /// <summary>Set only while FindFocused looks for a match: FindTarget then skips every enemy the focus does not name.</summary>
        int focusFilter;
        /// <summary>Set while FindFocused looks for a holder with a focus: a tower then no longer puts its own attacker first.</summary>
        bool focusSet;

        /// <summary>Whether an enemy of this kind is one the focus code names (boss, flyers, ranged, one kind).</summary>
        public bool FocusMatches(int focus, int enemyKind)
        {
            var k = Tables.Enemies[enemyKind];
            switch (focus)
            {
                case FocusFlyers: return k.Flies;
                case FocusRanged: return k.AttackRange >= RangedFrom || k.FireArrowEverySeconds > 0;
                default: return (focus >= FocusKindBase && focus - FocusKindBase == enemyKind) || Hooks.FocusMatches(this, focus, k);   // a game's own focus codes
            }
        }

        /// <summary>
        /// The target by a "Focus first" choice: none set, the holder's own rule; nearest and lowest health, that rule over every enemy; boss, flyers,
        /// ranged or one kind, the nearest such enemy in range, and the nearest of any when none is.
        /// </summary>
        int FindFocused(int focus, Vec2 pos, float range, float minRange, bool hitsAir, TargetRule rule, int towerSlot, bool tower, bool hitsGround = true, bool waterOnly = false)
        {
            if (focus == FocusNone) return FindTarget(pos, range, minRange, hitsAir, rule, towerSlot, tower, hitsGround, waterOnly);
            focusSet = true;
            int found = FindFocusedSet(focus, pos, range, minRange, hitsAir, towerSlot, tower, hitsGround, waterOnly);
            focusSet = false;
            return found;
        }

        int FindFocusedSet(int focus, Vec2 pos, float range, float minRange, bool hitsAir, int towerSlot, bool tower, bool hitsGround, bool waterOnly)
        {
            switch (focus)
            {
                case FocusNearest: return FindTarget(pos, range, minRange, hitsAir, TargetRule.Nearest, towerSlot, tower, hitsGround, waterOnly);
                case FocusLowestHp: return FindTarget(pos, range, minRange, hitsAir, TargetRule.Weakest, towerSlot, tower, hitsGround, waterOnly);
                case FocusStrongest: return FindTarget(pos, range, minRange, hitsAir, TargetRule.Strongest, towerSlot, tower, hitsGround, waterOnly);
                case FocusFurthest: return FindTarget(pos, range, minRange, hitsAir, TargetRule.ClosestToGoal, towerSlot, tower, hitsGround, waterOnly);
            }
            focusFilter = focus;
            int t = FindTarget(pos, range, minRange, hitsAir, TargetRule.Nearest, towerSlot, tower, hitsGround, waterOnly);
            focusFilter = FocusNone;
            return t >= 0 ? t : FindTarget(pos, range, minRange, hitsAir, TargetRule.Nearest, towerSlot, tower, hitsGround, waterOnly);
        }

        /// <summary>
        /// The enemy a shooter that is not a tower (a unit, the player's own) picks by its rule, or -1. One only towers hurt is picked only
        /// when nothing else is in range. Uses the bucket grid, allocates nothing.
        /// </summary>
        public int FindTarget(Vec2 pos, float range, float minRange, bool hitsAir, TargetRule rule) => FindTarget(pos, range, minRange, hitsAir, rule, -1, false);

        /// <summary>14 Nov: the damage kind of the unit choosing a target now (-1 none): one immune to it is kept for when nothing else is in range.</summary>
        [SaveAdded] int aimKind = -1;

        /// <summary>FindFocused for one of the player's own units: what its shots can hurt first.</summary>
        int FindForUnit(int s, Vec2 pos, float range)
        {
            var u = Units;
            aimKind = u.shot[s] >= 0 && u.shot[s] < shots.Count ? (int)shots[u.shot[s]].DamageKind : -1;
            try { return FindFocused(u.focusFirst[s], pos, range, 0f, u.hitsAir[s], (TargetRule)u.rule[s], -1, false); }
            finally { aimKind = -1; }
        }

        /// <summary>The same as FindTarget for a unit in this slot (the auto aim of a unit that follows).</summary>
        public int FindTargetForUnit(int unitSlot, Vec2 pos, float range, TargetRule rule)
        {
            aimKind = Units.shot[unitSlot] >= 0 && Units.shot[unitSlot] < shots.Count ? (int)shots[Units.shot[unitSlot]].DamageKind : -1;
            try { return FindTarget(pos, range, 0f, Units.hitsAir[unitSlot], rule); }
            finally { aimKind = -1; }
        }

        /// <summary>The same for a tower; for the tower in this building slot, only enemies its held ammo can hurt (towerSlot -1: any).</summary>
        int FindTarget(Vec2 pos, float range, float minRange, bool hitsAir, TargetRule rule, int towerSlot, bool tower = true, bool hitsGround = true, bool waterOnly = false)
        {
            int n = enemyBuckets.Query(pos, range, queryBuffer);
            float r2 = range * range, min2 = minRange * minRange;
            int best = -1, spare = -1;
            float bestScore = 0, spareScore = 0;
            int bestId = 0, spareId = 0;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!Enemies.IsAlive(s) || Enemies.hp[s] <= 0) continue;
                // Already dead on paper: the shots in flight cover what it has left, so aim at the next one.
                if (Enemies.hp[s] - Enemies.pending[s] <= 0) continue;
                var k = Tables.Enemies[Enemies.kind[s]];
                if ((k.Flies || Aloft(s)) && !hitsAir) continue;   // rules 68: one thrown through the air too
                if (!k.Flies && !Aloft(s) && !hitsGround) continue; // an air only tower (the ballista mast) never aims at the ground
                if (waterOnly && !InWater(s)) continue; // the harpoon pier: swimmers in the water only
                float dx = Enemies.x[s] - pos.x, dy = Enemies.y[s] - pos.y;
                float d2 = dx * dx + dy * dy;
                if (d2 > r2 || d2 < min2) continue;
                if (towerSlot >= 0 && !CanHurt(Buildings.items[towerSlot], Enemies.kind[s])) continue;
                if (towerSlot >= 0 && tower && Hooks.TowerSkips(this, s, towerSlot)) continue;   // rules 90: what its shot would do nothing to, it does not aim at
                // 11 Nov night: a unit's blow (a reach of UnitMeleeRange or less) never lands across a cliff on one on foot; arrows and towers do.
                if (!tower && range <= UnitMeleeRange && !OurBlowReaches(pos, s)) continue;
                if (focusFilter != FocusNone && (!FocusMatches(focusFilter, Enemies.kind[s]) || (!tower && k.OnlyTowersHurt))) continue;
                float score;
                switch (rule)
                {
                    case TargetRule.Strongest: score = -Enemies.hp[s]; break;
                    case TargetRule.Weakest: score = Enemies.hp[s]; break;
                    case TargetRule.Nearest: score = d2; break;
                    case TargetRule.FlyersFirst: score = Math.Min(Enemies.goalDistance[s], 1e9f) - (k.Flies ? 2e9f : 0f); break; // any flyer before the rest (goalDistance is huge for one with no road)
                    default: score = Enemies.goalDistance[s]; break;
                }
                // 11 Nov: a tower whose shots hit one that holds the night twice as hard or more (the light tower and the necromancer) takes him first, whatever its rule.
                if (towerSlot >= 0 && k.HoldsPhase && HitsDoubly(Buildings.items[towerSlot], k)) score -= 1e30f;
                // 11 Nov evening: a tower shoots first whatever is attacking it (the archer counter), unless the player set it a focus.
                else if (towerSlot >= 0 && !focusSet && Enemies.targetId[s] == Buildings.items[towerSlot].Id && (Enemies.state[s] == (byte)EnemyState.Attacking || Enemies.drawLeft[s] > 0)) score -= 1e29f;
                int id = Enemies.IdOf(s);
                if (!tower && (k.OnlyTowersHurt || (aimKind >= 0 && Rules >= RulesAimHurtable && Rules < RulesVsAll && k.DamageMultiplier[aimKind] <= 0f)))   // rules 60: no class is immune
                {
                    // Its shots would do nothing: kept only for when nothing else is in range.
                    if (spare < 0 || score < spareScore || (score == spareScore && id < spareId)) { spare = s; spareScore = score; spareId = id; }
                    continue;
                }
                // Lower score wins; ties go to the lower id so the choice never depends on bucket order.
                if (best < 0 || score < bestScore || (score == bestScore && id < bestId)) { best = s; bestScore = score; bestId = id; }
            }
            return best >= 0 ? best : spare;
        }

        // ----- towers -----

        /// <summary>What a tower's damage is multiplied by where it stands on its upgrade ladder (1 as built).</summary>
        public float TowerDamageScale(in Building b) { var k = Tables.Buildings[b.Kind]; return BuildingKind.AtLevel(k.LevelDamage, b.Material) * TierDamage(b, k); }
        /// <summary>What a tower's rate of fire is multiplied by where it stands on its upgrade ladder (1 as built).</summary>
        public float TowerRateScale(in Building b) { var k = Tables.Buildings[b.Kind]; return BuildingKind.AtLevel(k.LevelRate, b.Material) * TierRate(b, k); }

        /// <summary>A tower's reach at its level (17 Nov: content "levelRange" scales the row's range), plus the reach every tower gets.</summary>
        public float TowerReach(in Building b)
        {
            var k = Tables.Buildings[b.Kind];
            return k.Range * BuildingKind.AtLevel(k.LevelRange, b.Material) + TowerRangeAdd;
        }

        void StepTowers(EventBuffer events)
        {
            float dt = SimTime.Dt;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Ready(s)) continue;
                ref Building b = ref Buildings.items[s];
                var k = Tables.Buildings[b.Kind];
                if (k.WallRepairPerSecond > 0) RepairWalls(b.Pos, k.Range, k.WallRepairPerSecond * dt, b.Id, k.WallRepairPerSecond, events);
                if (k.Role != BuildingRole.Tower) continue;
                TrackFed(ref b, k);
                if (b.FrozenLeft > 0) { b.FrozenLeft -= dt; b.Stall = StallReason.Frozen; b.HoldFire = HoldFire.None; continue; }
                b.Stall = BestAmmo(b, k) < 0 ? StallReason.NoInput : StallReason.None;
                if (b.Cooldown > 0) b.Cooldown -= dt * b.RateScale;
                if (b.Cooldown > 0) continue;
                b.Cooldown = 0;

                int ammo = BestAmmo(b, k);
                b.Ammo = ammo;
                float range = TowerReach(b);
                if (ammo < 0)
                {
                    b.TargetId = 0;
                    b.HoldFire = HoldFire.None;
                    // Empty with an enemy in range (10 Nov): say so, at most once every 3 s; looked for twice a second, not every tick.
                    if (Tick >= b.DryNextTick)
                    {
                        int dry = FindTarget(b.Pos, range, k.MinRange, k.HitsAir, b.Rule, -1, true, k.HitsGround, k.HitsWaterOnly);
                        if (dry >= 0) { events.Add(CoreEvents.TowerDry, b.Id, b.Kind, Enemies.IdOf(dry), 0, b.Pos); b.DryNextTick = Tick + 3 * SimTime.TicksPerSecond; }
                        else b.DryNextTick = Tick + SimTime.TicksPerSecond / 2;
                    }
                    continue;
                }
                int target = FocusInReach(ref b, k, range);
                if (target < 0 && b.FocusFirst == FocusNone) target = Hooks.FirstTarget(this, b, k, range, s);   // rules 90: the game layer's pick comes before the usual one
                if (target < 0 && k.AimDensest) target = Densest(ref b, k, range);
                if (target < 0) target = FindFocused(b.FocusFirst, b.Pos, range, k.MinRange, k.HitsAir, b.Rule, s, true, k.HitsGround, k.HitsWaterOnly); // only what its ammo can hurt, a night holder it hits doubly first
                // Never spend ammo on what it cannot hurt (a ghost under plain arrows): aim at one it can hurt, or hold fire and keep the ammo.
                if (target >= 0 && !CanHurt(b, Enemies.kind[target])) target = FindFocused(b.FocusFirst, b.Pos, range, k.MinRange, k.HitsAir, b.Rule, s, true, k.HitsGround, k.HitsWaterOnly);
                if (target < 0)
                {
                    b.TargetId = 0;
                    if (Tick >= b.HoldNextTick) { b.HoldFire = WhyHold(s, k, range); b.HoldNextTick = Tick + SimTime.TicksPerSecond / 2; }
                    continue;
                }
                b.HoldFire = HoldFire.None;
                b.TargetId = Enemies.IdOf(target);
                // Of the ammo it holds, the one that hurts this enemy most (feed priority breaks ties).
                ammo = AmmoFor(b, k, Enemies.kind[target]);
                b.Ammo = ammo;
                b.LastShotItem = ammo;
                var shot = k.FeedByItem[ammo];
                if (!InfiniteAmmo)
                {
                    // One item gives ShotsPerItem shots: open a new one only when the last one is spent.
                    if (b.Shots[ammo] > 0) b.Shots[ammo]--;
                    else { b.Stock[ammo]--; b.StockTotal--; b.Shots[ammo] = k.FeedByItem[ammo].ShotsPerItem - 1; CountRate(ref b, 1, ammo, 1); }
                }
                float damage = shot.Projectile >= 0 && shot.Projectile < ScaledProjectiles.Length && ScaledProjectiles[shot.Projectile] ? shot.Damage * ShotDamageScale : shot.Damage;
                damage *= TowerDamageScale(b) * KindScale(KindDamageScale, b.Kind);   // 17 Nov: where it stands on its ladder; 18 Nov: its family's boosts
                Fire(shot, damage, b.Id, b.Pos, target, k.HitsAir, range, events);
                CountRate(ref b, 2, -1, 1);
                if (!k.HitsGround)
                    for (int extra = 1; extra < AirShotsPerShot; extra++)
                    {
                        // A second bolt at the next flyer in reach (or the same one).
                        int next = FindFocused(b.FocusFirst, b.Pos, range, k.MinRange, k.HitsAir, b.Rule, s, true, k.HitsGround, k.HitsWaterOnly);
                        Fire(shot, damage, b.Id, b.Pos, next >= 0 ? next : target, k.HitsAir, range, events);
                    }
                b.Cooldown += ReloadScale * KindScale(KindReloadScale, b.Kind) / Math.Max(0.01f, shot.ShotsPerSecond * TowerRateScale(b));
                b.ReloadSeconds = b.Cooldown;
            }
        }

        /// <summary>
        /// 17 Nov (the volley tower): of the enemies it could aim at and hurt, past its least range, the one with the most such others within the
        /// splash of the ammo it would use (ties: the lower id). -1: none.
        /// </summary>
        int Densest(ref Building b, BuildingKind k, float range)
        {
            int n = enemyBuckets.Query(b.Pos, range, queryBuffer);
            if (n == 0) return -1;
            var near = densestScratch ??= new List<int>();
            near.Clear();
            float r2 = range * range, min2 = k.MinRange * k.MinRange;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!Enemies.IsAlive(s) || Enemies.hp[s] <= 0) continue;
                var ek = Tables.Enemies[Enemies.kind[s]];
                if (ek.Flies || Aloft(s) ? !k.HitsAir : !k.HitsGround) continue;
                if (k.HitsWaterOnly && !InWater(s)) continue;
                float dx = Enemies.x[s] - b.Pos.x, dy = Enemies.y[s] - b.Pos.y, d2 = dx * dx + dy * dy;
                if (d2 > r2 || d2 < min2 || !CanHurt(b, Enemies.kind[s])) continue;
                near.Add(s);
            }
            int best = -1, bestCount = -1, bestId = 0;
            for (int i = 0; i < near.Count; i++)
            {
                int s = near[i];
                var shot = k.FeedByItem[AmmoFor(b, k, Enemies.kind[s])];
                float sp = Math.Max(0.5f, shot.Splash), sp2 = sp * sp;
                int count = 0;
                for (int j = 0; j < near.Count; j++)
                {
                    float dx = Enemies.x[near[j]] - Enemies.x[s], dy = Enemies.y[near[j]] - Enemies.y[s];
                    if (dx * dx + dy * dy <= sp2) count++;
                }
                int id = Enemies.IdOf(s);
                if (count > bestCount || (count == bestCount && id < bestId)) { best = s; bestCount = count; bestId = id; }
            }
            return best;
        }

        [NotSaved] List<int> densestScratch;

        /// <summary>
        /// Why a tower with ammo found no target (11 Nov evening): of the enemies in its range it could aim at (air, ground, water as its kind allows),
        /// one it could hurt inside its minimum range gives TooClose; otherwise any it cannot hurt gives OnlyImmune; none at all gives None.
        /// </summary>
        HoldFire WhyHold(int towerSlot, BuildingKind k, float range)
        {
            ref Building b = ref Buildings.items[towerSlot];
            int n = enemyBuckets.Query(b.Pos, range, queryBuffer);
            float r2 = range * range, min2 = k.MinRange * k.MinRange;
            bool immune = false;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!Enemies.IsAlive(s) || Enemies.hp[s] <= 0) continue;
                var ek = Tables.Enemies[Enemies.kind[s]];
                if (ek.Flies || Aloft(s) ? !k.HitsAir : !k.HitsGround) continue;
                if (k.HitsWaterOnly && !InWater(s)) continue;
                float dx = Enemies.x[s] - b.Pos.x, dy = Enemies.y[s] - b.Pos.y;
                float d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;
                if (!CanHurt(b, Enemies.kind[s])) { immune = true; continue; }
                if (d2 < min2) return HoldFire.TooClose;
            }
            return immune ? HoldFire.OnlyImmune : HoldFire.None;
        }

        /// <summary>The tower's ordered enemy (AttackTarget) when it is alive, in range and one it can hurt, else -1. A dead one clears the order.</summary>
        int FocusInReach(ref Building b, BuildingKind k, float range)
        {
            if (b.Focus == 0) return -1;
            if (!Enemies.TryResolve(b.Focus, out int es) || Enemies.hp[es] <= 0) { b.Focus = 0; return -1; }
            var ek = Tables.Enemies[Enemies.kind[es]];
            if (ek.Flies || Aloft(es) ? !k.HitsAir : !k.HitsGround) return -1;
            float d2 = Vec2.DistSq(b.Pos, new Vec2(Enemies.x[es], Enemies.y[es]));
            if (d2 > range * range || d2 < k.MinRange * k.MinRange || !CanHurt(b, Enemies.kind[es])) return -1;
            return es;
        }

        /// <summary>
        /// Keeps ten one second buckets per tower: items delivered against shots the tower could have fired while its hopper had room.
        /// FedPercent is their ratio over the last ten seconds: 100 means the belt keeps up with full fire (or the hopper stayed full), 0 means starving.
        /// </summary>
        void TrackFed(ref Building b, BuildingKind k)
        {
            float sps = 0;
            var feed = b.Ammo >= 0 ? k.FeedByItem[b.Ammo] : null;
            if (feed == null) for (int i = 0; i < k.FeedByItem.Length && feed == null; i++) feed = k.FeedByItem[i];
            if (feed != null) sps = feed.ShotsPerSecond * b.RateScale;
            int bucket = (Tick / SimTime.TicksPerSecond) % FedBuckets;
            if (Tick % SimTime.TicksPerSecond == 0) { b.FedDelivered[bucket] = 0; b.FedPossible[bucket] = 0; }
            b.FedDelivered[bucket] += b.ArrivedThisTick;
            b.ArrivedThisTick = 0;
            // A full hopper asks for nothing, so time spent full does not count against the belt.
            int fedItem = b.Ammo >= 0 ? b.Ammo : (k.FeedPriority.Length > 0 ? k.FeedPriority[0] : -1);
            // A store counts as full when one more item would not fit.
            bool full = fedItem >= 0 && (k.FeedByItem[fedItem] != null && k.FeedByItem[fedItem].StoreMax > 0
                ? b.Shots[fedItem] + k.FeedByItem[fedItem].ShotsPerItem > k.FeedByItem[fedItem].StoreMax
                : b.Stock[fedItem] >= k.HopperMax);
            if (!full) b.FedPossible[bucket] += sps * SimTime.Dt;
            float d = 0, p = 0;
            for (int i = 0; i < FedBuckets; i++) { d += b.FedDelivered[i]; p += b.FedPossible[i]; }
            if (p <= 0) b.FedPercent = b.StockTotal > 0 || (fedItem >= 0 && b.Shots[fedItem] > 0) ? 100f : 0f;
            else b.FedPercent = Math.Min(100f, 100f * d / p);
        }

        internal const int FedBuckets = 10;

        /// <summary>
        /// The ammo a tower fires at an enemy of this kind: among the items it holds, the one whose hit does the most damage to that kind
        /// (weakness, resistance, immunity and armour applied, burn counted for its whole length). Ties go to the earlier item in the
        /// feed priority. So a tower fed iron and fire arrows shoots iron into husks and fire into ghosts by itself.
        /// </summary>
        internal int AmmoFor(in Building b, BuildingKind k, int enemyKind)
        {
            var e = Tables.Enemies[enemyKind];
            int best = -1, bestRank = int.MaxValue;
            float bestDamage = -1f;
            for (int i = 0; i < b.Stock.Length; i++)
            {
                if (!Holds(b, i) || k.FeedByItem[i] == null) continue;
                float d = ExpectedDamage(k.FeedByItem[i], e, Rules);
                int rank = System.Array.IndexOf(k.FeedPriority, i);
                if (rank < 0) rank = 1000 + i;
                if (d > bestDamage + 1e-4f || (Math.Abs(d - bestDamage) <= 1e-4f && rank < bestRank)) { best = i; bestDamage = d; bestRank = rank; }
            }
            return best;
        }

        /// <summary>Does any ammo this tower holds do damage to an enemy of this kind?</summary>
        internal bool CanHurt(in Building b, int enemyKind)
        {
            var k = Tables.Buildings[b.Kind];
            var e = Tables.Enemies[enemyKind];
            for (int i = 0; i < b.Stock.Length; i++)
                if (Holds(b, i) && k.FeedByItem[i] != null && ExpectedDamage(k.FeedByItem[i], e, Rules) > 0) return true;
            return false;
        }

        /// <summary>Some ammo this tower holds does its kind of damage at least twice as hard to this enemy (weakTo 2 or more).</summary>
        bool HitsDoubly(in Building b, EnemyKind e)
        {
            var k = Tables.Buildings[b.Kind];
            for (int i = 0; i < b.Stock.Length; i++)
                if (Holds(b, i) && k.FeedByItem[i] != null && Mult(e, k.FeedByItem[i], Rules) >= 2f) return true;
            return false;
        }

        /// <summary>What one shot of this kind does to an enemy of this kind, burn included.</summary>
        static float ExpectedDamage(ShotKind s, EnemyKind e, int rules)
        {
            float mult = Mult(e, s, rules);
            float d = s.Damage * mult;
            if (s.DamageKind == DamageKind.Physical && !s.ArmorPierce) d = Math.Max(0f, d - e.Armor);
            if (s.Effect == OnHit.Burn && mult > 0)
                d += (s.EffectAmount > 0 ? s.EffectAmount : s.Damage * 0.5f) * s.EffectSeconds * (rules >= RulesVsAll ? mult : e.DamageMultiplier[(int)DamageKind.Fire]);
            return d;
        }

        /// <summary>
        /// 19 Nov: what a shot of this kind does to this enemy kind, as a share: from rules 58 the shot's "vs" for the enemy's class (the
        /// hit itself; from rules 60 every other reading too: aiming, ammo choice, the burn), before that resist, weakTo and immune.
        /// </summary>
        internal static float Mult(EnemyKind e, ShotKind s, int rules)
        {
            if (rules < RulesVsAll) return e.DamageMultiplier[(int)s.DamageKind];
            return s.Vs != null && e.Class >= 0 && e.Class < s.Vs.Length ? s.Vs[e.Class] : 1f;
        }

        /// <summary>The ammo a tower fires now: the first item of its feed priority it holds, or -1.</summary>
        internal static int BestAmmo(in Building b, BuildingKind k)
        {
            for (int i = 0; i < k.FeedPriority.Length; i++) { int it = k.FeedPriority[i]; if (Holds(b, it)) return it; }
            for (int i = 0; i < b.Stock.Length; i++) if (Holds(b, i) && k.FeedByItem[i] != null) return i;
            return -1;
        }

        /// <summary>The tower can fire this item: one in the hopper, or shots left from one already opened.</summary>
        internal static bool Holds(in Building b, int item) => b.Stock[item] > 0 || (b.Shots != null && b.Shots[item] > 0);

        /// <summary>Mends walls in range a little every tick; once a second each wall being mended says so (WallRepaired, a second's worth).</summary>
        void RepairWalls(Vec2 pos, float range, float amount, int byId, float perSecond, EventBuffer events)
        {
            bool say = Tick % SimTime.TicksPerSecond == 0;
            float r2 = range * range;
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref Wall w = ref Walls.items[s];
                if (w.Hp >= w.MaxHp) continue;
                var mid = new Vec2((w.From.x + w.To.x) * 0.5f, (w.From.y + w.To.y) * 0.5f);
                if (Vec2.DistSq(mid, pos) > r2) continue;
                w.Hp = Math.Min(w.MaxHp, w.Hp + amount);
                if (say) events.Add(CoreEvents.WallRepaired, w.Id, w.Kind, byId, perSecond, mid);
            }
        }

        /// <summary>
        /// Shoots once. A cone hits everything inside at once; a shot with no projectile hits at once;
        /// otherwise a projectile flies (or, when the projectile store is full, the hit lands at once and is counted).
        /// </summary>
        public void Fire(ShotKind shot, float damage, int sourceId, Vec2 from, int targetSlot, bool hitsAir, float range, EventBuffer events)
        {
            Stats.ShotsFired++;
            hitSource = sourceId;
            var tp = new Vec2(Enemies.x[targetSlot], Enemies.y[targetSlot]);
            // Other the aimed enemy, Amount the aim in degrees (0 east, 90 north): a cone kills at once, so its target may be gone when the jet is drawn (9 Nov).
            float aim = (float)(Math.Atan2(tp.y - from.y, tp.x - from.x) * 180.0 / Math.PI);
            events.Add(CoreEvents.ShotFired, sourceId, shot.Projectile, Enemies.IdOf(targetSlot), aim, from);
            events.Add(CoreEvents.ShotAimed, sourceId, shot.Projectile, Enemies.IdOf(targetSlot), 0, tp);
            if (shot.ConeDegrees > 0)
            {
                if (shot.Swing) events.Add(CoreEvents.MeleeSwing, sourceId, (int)Math.Round(shot.ConeDegrees), (int)Math.Round(aim), range, from);
                ConeHit(shot, damage, from, tp, range, hitsAir, events);
                return;
            }
            if (shot.Projectile < 0 || shot.ProjectileSpeed <= 0)
            {
                // Melee, a lightning arc or a pulse: no travel time.
                Hooks.ShotLands(this, shot, tp, sourceId, events);
                Land(shot, damage, targetSlot, tp, hitsAir, events);
                return;
            }
            // Lead shot (an ember, 9 Nov): a thrown rock or pot lands where its target will be after the flight, not where it stands now.
            // Rules 87 (his Range: a lobbed rock never hit a walker, a slow bolt never caught a flyer): every shot that travels aims there.
            if ((LeadShot && shot.Splash > 0) || Rules >= RulesLeadAll) tp = LeadPoint(targetSlot, from, shot.ProjectileSpeed);
            var ps = Projectiles;
            if (!ps.slots.TryAlloc(out int p, out _))
            {
                Stats.ProjectilesSkipped++;
                Hooks.ShotLands(this, shot, tp, sourceId, events);
                Land(shot, damage, targetSlot, tp, hitsAir, events);
                return;
            }
            ps.kind[p] = shot.Projectile;
            ps.shot[p] = shot.Index;
            ps.x[p] = from.x; ps.y[p] = from.y;
            ps.startX[p] = from.x; ps.startY[p] = from.y; ps.age[p] = 0;
            var dir = (tp - from).Normalized;
            ps.vx[p] = dir.x * shot.ProjectileSpeed; ps.vy[p] = dir.y * shot.ProjectileSpeed;
            ps.targetX[p] = tp.x; ps.targetY[p] = tp.y;
            ps.targetId[p] = Enemies.IdOf(targetSlot);
            ps.sourceId[p] = sourceId;
            ps.damage[p] = damage;
            ps.hitsAir[p] = hitsAir;
            // A single target shot books what it will do on arrival; splash and chain extras book nothing.
            float booked = shot.Splash > 0 ? 0f : ExpectedDamage(targetSlot, damage, shot);
            ps.pending[p] = booked;
            Enemies.pending[targetSlot] += booked;
            // 17 Nov (world: the landing circle from fire to impact): a splash shot says where it really lands (after any lead) and when.
            if (shot.Splash > 0) events.Add(CoreEvents.ShotLanding, sourceId, shot.Projectile, (int)Math.Round(Vec2.Dist(from, tp) / shot.ProjectileSpeed * 1000f), shot.Splash, tp);
        }

        /// <summary>The ember "lead shot" is bought: thrown splash shots aim ahead of their target.</summary>
        public bool LeadShot;

        /// <summary>
        /// Where this enemy will stand when a shot from `from` at this speed reaches it: the flight time from the distance, its walk over that
        /// time along its road (cell by cell on its flow field; a flyer straight on along its heading), worked out twice so the time fits the spot.
        /// </summary>
        Vec2 LeadPoint(int s, Vec2 from, float speed)
        {
            if (Rules >= RulesLeadSeen) return LeadSeen(s, from, speed);
            return LeadByRoad(s, from, speed);
        }

        /// <summary>The guess before rules 91 (and for one just come since): its walk along its road at its full speed.</summary>
        Vec2 LeadByRoad(int s, Vec2 from, float speed)
        {
            var e = Enemies;
            var k = Tables.Enemies[e.kind[s]];
            var now = new Vec2(e.x[s], e.y[s]);
            if (speed <= 0 || k.Stationary || e.state[s] != (byte)EnemyState.Walking) return now;
            float walk = k.Speed * FormMul(s, 0) * ((e.effects[s] & (byte)Effects.Slowed) != 0 ? e.slowFactor[s] : 1f);
            if (e.freezeLeft[s] > 0 || e.stunLeft[s] > 0) walk = 0;
            var at = now;
            // Rules 87: the guess settles in more passes (two swung between a near and a far spot for a walker coming at the tower).
            int passes = Rules >= RulesLeadAll ? 8 : 2;
            for (int pass = 0; pass < passes; pass++)
            {
                float seconds = Vec2.Dist(from, at) / speed;
                at = AlongRoad(s, k, now, walk * seconds);
            }
            return at;
        }

        /// <summary>The spot this distance further along the enemy's way: its flow field's next cells for a walker, its heading for a flyer.</summary>
        Vec2 AlongRoad(int s, EnemyKind k, Vec2 pos, float distance)
        {
            if (k.Flies) return new Vec2(pos.x + Enemies.headX[s] * distance, pos.y + Enemies.headY[s] * distance);
            int lane = LaneOf(Enemies.IdOf(s));   // the Range: one of a lane walks its lane
            if (lane >= 0)
            {
                var ln = lanes[lane];
                var dir = (ln.To - ln.From).Normalized;
                float left = (ln.To.x - pos.x) * dir.x + (ln.To.y - pos.y) * dir.y;   // it leaves at the end
                return pos + dir * Math.Max(0f, Math.Min(distance, left));
            }
            for (int step = 0; step < 64 && distance > 1e-4f; step++)
            {
                int c = Grid.CellOf(pos);
                var field = FieldAt(Enemies.kind[s], c);
                int next = field.NextCell(c);
                var to = next >= 0 ? Grid.CellCentre(next) : GoalPos;
                float d = Vec2.Dist(pos, to);
                if (d < 1e-4f) break;
                if (d >= distance) return pos + (to - pos) * (distance / d);
                pos = to;
                distance -= d;
            }
            return pos;
        }

        /// <summary>What a hit would take off this enemy (weakness, resistance, immunity and armour), without hitting it.</summary>
        float ExpectedDamage(int s, float damage, ShotKind shot)
        {
            var k = Tables.Enemies[Enemies.kind[s]];
            float amount = damage * (Rules >= RulesVsAll ? Mult(k, shot, Rules) : k.DamageMultiplier[(int)shot.DamageKind]);
            if (shot.DamageKind == DamageKind.Physical && !shot.ArmorPierce) amount = Math.Max(0f, amount - k.Armor);
            return amount;
        }

        void ConeHit(ShotKind shot, float damage, Vec2 from, Vec2 toward, float range, bool hitsAir, EventBuffer events)
        {
            var aim = (toward - from).Normalized;
            float cosHalf = DetMath.Cos(shot.ConeDegrees * 0.5f * 3.14159265f / 180f);
            int n = enemyBuckets.Query(from, range, queryBuffer);
            float r2 = range * range;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!Enemies.IsAlive(s) || Enemies.hp[s] <= 0) continue;
                if (!hitsAir && (Tables.Enemies[Enemies.kind[s]].Flies || Aloft(s))) continue;
                float dx = Enemies.x[s] - from.x, dy = Enemies.y[s] - from.y;
                float d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;
                float d = (float)Math.Sqrt(d2);
                if (d > 0.01f && (dx * aim.x + dy * aim.y) / d < cosHalf) continue;
                if (shot.Swing && !OurBlowReaches(from, s)) continue; // 11 Nov night: a blade stays on its floor
                bool shielded = shot.Swing && Shielded(s, Tables.Enemies[Enemies.kind[s]], shot.DamageKind);
                DamageEnemy(s, damage, shot, events);
                if (shot.Swing && !shielded) Stagger(s, events);
            }
        }

        /// <summary>13 Nov: seconds an enemy hit by the player's own sword cannot strike (Sim sets it from content); 0 none.</summary>
        public float SwordStaggerSeconds;

        /// <summary>
        /// 13 Nov (Yassine: facing them and swinging, the player's own hits first): an enemy the player's own blade hits, still alive, drops the blow it
        /// was winding up and cannot strike for SwordStaggerSeconds. Not a boss, a kind marked NoStagger, or a shield that took the blow.
        /// Enemies outside the arc, behind him, or reaching him while his blade is between swings still hit.
        /// </summary>
        void Stagger(int s, EventBuffer events)
        {
            if (SwordStaggerSeconds <= 0 || !Enemies.IsAlive(s) || Enemies.hp[s] <= 0) return;
            if (!Units.TryResolve(hitSource, out int us) || !Units.special[us]) return;
            var k = Tables.Enemies[Enemies.kind[s]];
            if (k.Great || k.NoStagger) return;
            Enemies.windup[s] = 0;
            Enemies.attackCooldown[s] = Math.Max(Enemies.attackCooldown[s], SwordStaggerSeconds);
            events.Add(CoreEvents.Staggered, Enemies.IdOf(s), Enemies.kind[s], hitSource, SwordStaggerSeconds, new Vec2(Enemies.x[s], Enemies.y[s]));
        }

        /// <summary>A shot arrives: splash around the spot, or one target plus any chain jumps.</summary>
        void Land(ShotKind shot, float damage, int targetSlot, Vec2 at, bool hitsAir, EventBuffer events)
        {
            if (shot.Splash > 0)
            {
                int n = enemyBuckets.Query(at, shot.Splash, queryBuffer);
                float r2 = shot.Splash * shot.Splash;
                for (int i = 0; i < n; i++)
                {
                    int s = queryBuffer[i];
                    if (!Enemies.IsAlive(s) || Enemies.hp[s] <= 0) continue;
                    if (!hitsAir && (Tables.Enemies[Enemies.kind[s]].Flies || Aloft(s))) continue;
                    if (shot.Skims && !InWater(s)) continue; // a skimming barrel bursts on the water: only swimmers in it
                    if (!OurBlowReaches(at, s)) continue; // 11 Nov night: the burst stays on the floor it lands on
                    float dx = Enemies.x[s] - at.x, dy = Enemies.y[s] - at.y;
                    if (dx * dx + dy * dy <= r2) DamageEnemy(s, damage, shot, events);
                }
                return;
            }
            if (targetSlot < 0) return;
            var firstAt = new Vec2(Enemies.x[targetSlot], Enemies.y[targetSlot]);
            int firstId = Enemies.IdOf(targetSlot);
            float firstDealt = DamageEnemy(targetSlot, damage, shot, events);
            if (PierceOf(shot, targetSlot) > 1)
            {
                events.Add(CoreEvents.Pierced, firstId, 0, hitSource, firstDealt, firstAt);
                Pierce(shot, damage, targetSlot, at, hitsAir, events);
            }
            if (shot.Chain <= 0) return;
            int hits = 0;
            chainHit[hits++] = targetSlot;
            int from = targetSlot;
            int jumps = Math.Min(shot.Chain, chainHit.Length - 1);
            for (int j = 0; j < jumps; j++)
            {
                var p = new Vec2(Enemies.x[from], Enemies.y[from]);
                int n = enemyBuckets.Query(p, shot.ChainRange, queryBuffer);
                int best = -1;
                float bestD = shot.ChainRange * shot.ChainRange;
                for (int i = 0; i < n; i++)
                {
                    int s = queryBuffer[i];
                    if (!Enemies.IsAlive(s) || Enemies.hp[s] <= 0) continue;
                    if (!hitsAir && (Tables.Enemies[Enemies.kind[s]].Flies || Aloft(s))) continue;
                    bool already = false;
                    for (int h = 0; h < hits; h++) if (chainHit[h] == s) { already = true; break; }
                    if (already) continue;
                    float d2 = Vec2.DistSq(p, new Vec2(Enemies.x[s], Enemies.y[s]));
                    if (d2 < bestD || (d2 == bestD && best >= 0 && s < best)) { bestD = d2; best = s; }
                }
                if (best < 0) break;
                chainHit[hits++] = best;
                DamageEnemy(best, damage, shot, events);
                from = best;
            }
        }

        const float PierceReach = 4f, PierceWidth = 0.75f;

        /// <summary>
        /// A piercing bolt goes on through its target: up to PierceCount - 1 more, the nearest first, among those within PierceReach metres behind the
        /// target along the line from its shooter and PierceWidth to either side of it. The same air or ground rule as the target.
        /// </summary>
        /// <summary>Rules 73: how many this shot goes through, its first target included: with PierceAir set, that many at a flyer and one on the ground.</summary>
        int PierceOf(ShotKind shot, int targetSlot) =>
            Rules >= RulesPierceAir && shot.PierceAir > 0 ? (Tables.Enemies[Enemies.kind[targetSlot]].Flies || Aloft(targetSlot) ? shot.PierceAir : 1) : shot.PierceCount;

        void Pierce(ShotKind shot, float damage, int targetSlot, Vec2 at, bool hitsAir, EventBuffer events)
        {
            bool flyer = Tables.Enemies[Enemies.kind[targetSlot]].Flies || Aloft(targetSlot);
            const float Overshoot = 0.6f;
            if (!SourcePos(hitSource, out var from) || (at - from).LengthSq < 1e-6f) { events.Add(CoreEvents.BoltRest, hitSource, flyer ? 1 : 0, 0, 0, at); return; }
            var dir = (at - from).Normalized;
            var last = at;
            int left = Math.Min(PierceOf(shot, targetSlot) - 1, chainHit.Length - 1);
            int hits = 0;
            chainHit[hits++] = targetSlot;
            while (left-- > 0)
            {
                int n = enemyBuckets.Query(at, PierceReach + PierceWidth, queryBuffer);
                int best = -1;
                float bestAlong = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    int s = queryBuffer[i];
                    if (!Enemies.IsAlive(s) || Enemies.hp[s] <= 0) continue;
                    var ek = Tables.Enemies[Enemies.kind[s]];
                    if ((ek.Flies || Aloft(s)) != flyer || (flyer && !hitsAir)) continue;
                    bool already = false;
                    for (int h = 0; h < hits; h++) if (chainHit[h] == s) { already = true; break; }
                    if (already) continue;
                    float dx = Enemies.x[s] - at.x, dy = Enemies.y[s] - at.y;
                    float along = dx * dir.x + dy * dir.y, side = Math.Abs(dx * dir.y - dy * dir.x);
                    if (along < 0 || along > PierceReach || side > PierceWidth + ek.Radius) continue;
                    if (along < bestAlong || (along == bestAlong && s < best)) { bestAlong = along; best = s; }
                }
                if (best < 0) break;
                chainHit[hits++] = best;
                last = new Vec2(Enemies.x[best], Enemies.y[best]);
                int bestId = Enemies.IdOf(best);
                float dealt = DamageEnemy(best, damage, shot, events);
                events.Add(CoreEvents.Pierced, bestId, hits - 1, hitSource, dealt, last);   // 17 Nov (world): which ones, in order
            }
            events.Add(CoreEvents.BoltRest, hitSource, flyer ? 1 : 0, 0, 0, last + dir * Overshoot);
        }

        /// <summary>A rock never does less than this to a big one (the rock rule's floor).</summary>
        const float RockFloor = 4f;

        /// <summary>Who fired the shot being applied now (set by Fire and by a landing projectile), for the Bounced event.</summary>
        int hitSource;

        /// <summary>
        /// A shield (the shield husk, 8 Nov): a hit of a kind it blocks, from a shooter standing within its arc round the way it faces, does nothing (a tink,
        /// Bounced). From behind or the side it lands. A shot whose shooter is gone, or a splash with no shooter, lands.
        /// </summary>
        bool Shielded(int s, EnemyKind k, DamageKind kind) => (k.ShieldBlocks & (1 << (int)kind)) != 0 && ShieldSide(s, k) > 0;

        /// <summary>Where a hit from hitSource comes on this enemy's shield: 1 its front arc, -1 its back, 0 no shield standing (or the shooter not known).</summary>
        int ShieldSide(int s, EnemyKind k)
        {
            if (k.ShieldArcDegrees <= 0 || Enemies.shieldGone[s] || !SourcePos(hitSource, out var from)) return 0;
            var to = from - new Vec2(Enemies.x[s], Enemies.y[s]);
            if (to.LengthSq < 1e-6f) return 1;
            var face = new Vec2(Enemies.headX[s], Enemies.headY[s]);
            float cos = (to.x * face.x + to.y * face.y) / (float)Math.Sqrt(to.LengthSq);
            return cos >= DetMath.Cos(k.ShieldArcDegrees * 0.5f * 3.14159265f / 180f) - 1e-4f ? 1 : -1;
        }

        /// <summary>Where a shooter stands: a building's centre or a unit (a special one too).</summary>
        bool SourcePos(int id, out Vec2 at)
        {
            at = default;
            if (Buildings.TryResolve(id, out int b)) { at = Buildings.items[b].Pos; return true; }
            if (Units.TryResolve(id, out int u)) { at = new Vec2(Units.x[u], Units.y[u]); return true; }
            return false;
        }

        /// <summary>Applies one hit: weakness, resistance and immunity per damage kind, armour, then the status effect.</summary>
        public float DamageEnemy(int s, float damage, ShotKind shot, EventBuffer events)
        {
            var k = Tables.Enemies[Enemies.kind[s]];
            // 19 Nov, rules 58 (his counter matrix): the shot's own multiplier for the target's class replaces resist and weakTo.
            float mult = Rules >= RulesVs ? (shot.Vs != null && k.Class >= 0 && k.Class < shot.Vs.Length ? shot.Vs[k.Class] : 1f) : k.DamageMultiplier[(int)shot.DamageKind];
            // A rock (Yassine, 8 Nov evening): full damage up to FullUpToHp of max health, above that scaled by FullUpToHp over it, never under 4.
            if (shot.FullUpToHp > 0 && Enemies.maxHp[s] > shot.FullUpToHp) damage = Math.Max(Math.Min(damage, RockFloor), damage * shot.FullUpToHp / Enemies.maxHp[s]);
            float amount = damage * mult;
            if (shot.DamageKind == DamageKind.Physical && !shot.ArmorPierce) amount = Math.Max(0f, amount - k.Armor);
            // The shield husk (10 Nov): fire burns its shield away, block and all, for the rest of its life.
            if (k.ShieldBurns && shot.DamageKind == DamageKind.Fire && !Enemies.shieldGone[s] && k.ShieldArcDegrees > 0 && mult > 0f)
            {
                Enemies.shieldGone[s] = true;
                events.Add(CoreEvents.ShieldBurnt, Enemies.IdOf(s), Enemies.kind[s], hitSource, 0, new Vec2(Enemies.x[s], Enemies.y[s]));
            }
            bool shielded = Shielded(s, k, shot.DamageKind);
            if (shielded) amount *= k.ShieldFrontTakes;   // 17 Nov (Yassine: no one fully immune): the front takes a share, 0 none
            else if (k.ShieldBackTakes != 1f && ShieldSide(s, k) < 0) amount *= k.ShieldBackTakes;   // 17 Nov: its back is the weak spot
            bool shrugged = ShrugsOff(k, hitSource) || (shielded && amount <= 0f) || Hooks.StopsHit(this, s, hitSource);   // rules 49: the game layer stops it
            if (shrugged) amount = 0f;
            if (!EnemiesImmortal) Enemies.hp[s] -= amount;
            var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
            events.Add(CoreEvents.Hit, Enemies.IdOf(s), (int)shot.DamageKind, hitSource, amount, pos); // Other: who shot (11 Nov, for the bench's kill count)
            if (amount <= 0f && damage > 0f) events.Add(CoreEvents.Bounced, Enemies.IdOf(s), shot.Projectile, hitSource, 0, pos); // the tink: immune or armoured
            else if (damage > 0f && amount < damage - 1e-3f) events.Add(CoreEvents.Resisted, Enemies.IdOf(s), (int)shot.DamageKind, hitSource, 1f - amount / damage, pos);   // 14 Nov: cut, not stopped
            if (mult <= 0f || shrugged) return amount; // immune: the effect does not stick either
            float sec = shot.EffectSeconds;
            switch (shot.Effect)
            {
                case OnHit.Burn:
                    Enemies.burnLeft[s] = Math.Max(Enemies.burnLeft[s], sec);
                    Enemies.burnDps[s] = Math.Max(Enemies.burnDps[s], (shot.EffectAmount > 0 ? shot.EffectAmount : damage * 0.5f) * (Rules >= RulesVsAll ? mult : 1f));
                    break;
                case OnHit.Slow:
                    {
                        float f = shot.EffectAmount > 0 ? shot.EffectAmount : 0.5f;
                        if (Enemies.slowLeft[s] <= 0 || f < Enemies.slowFactor[s]) Enemies.slowFactor[s] = f; // the strongest slow wins
                        Enemies.slowLeft[s] = Math.Max(Enemies.slowLeft[s], sec);
                        break;
                    }
                case OnHit.Freeze: Enemies.freezeLeft[s] = Math.Max(Enemies.freezeLeft[s], sec); break;
                case OnHit.Stun: Enemies.stunLeft[s] = Math.Max(Enemies.stunLeft[s], sec); break;
            }
            return amount;
        }

        // ----- units -----

        void StepUnits(EventBuffer events)
        {
            float dt = SimTime.Dt;
            var u = Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s) || u.hp[s] <= 0) continue;
                if (u.cooldown[s] > 0) u.cooldown[s] -= dt;
                u.idle[s] = IdleReason.None; // set again below if it stops (11 Nov night)
                u.stepFromX[s] = u.x[s]; u.stepFromY[s] = u.y[s];       // for MoveX, MoveY (12 Nov, screen only)
                if ((u.focus[s] != 0 || u.attackMove[s]) && StepOrdered(s, events)) continue;
                var pos = new Vec2(u.x[s], u.y[s]);
                var order = new Vec2(u.orderX[s], u.orderY[s]);
                float d = Vec2.Dist(pos, order);
                if (d > 0.25f)
                {
                    float step = Math.Min(d, u.speed[s] * UnitSpeedScale * dt);
                    var dir = UnitDirection(pos, order, d);
                    // Walls (not gates) and open water stop our own people: never step into one from outside it.
                    int here = Grid.CellOf(pos), there = Grid.CellOf(pos.x + dir.x * step, pos.y + dir.y * step);
                    if (there != here && (StopsUnits(there) || Grid.CliffBetween(here, there) || Grid.WallStopsUnits(here, there)))
                    {
                        // 19 Nov night, rules 84: a step that cuts a corner into what stops it slides along whichever side is open instead (on a slope's
                        // top row beside the plateau's cliff, the step north is open while the corner is a cliff).
                        if (Rules >= RulesRampFootprint && DiagonalCorner(here, there, out int c1, out int c2))
                        {
                            bool open1 = !StopsUnits(c1) && !Grid.CliffBetween(here, c1) && !Grid.WallStopsUnits(here, c1);
                            bool open2 = !StopsUnits(c2) && !Grid.CliffBetween(here, c2) && !Grid.WallStopsUnits(here, c2);
                            int hx = here % Grid.Width;
                            if (open1 || open2)
                            {
                                // c1/c2: the side cells; move only along the axis that leads into the open one
                                int open = open1 ? c1 : c2;
                                if (open % Grid.Width != hx) u.x[s] = F32.MulAdd(dir.x, step, u.x[s]); else u.y[s] = F32.MulAdd(dir.y, step, u.y[s]);
                                u.state[s] = (byte)UnitState.Walking;
                                continue;
                            }
                        }
                        u.state[s] = (byte)UnitState.Idle; u.idle[s] = IdleReason.NoPath; continue;
                    }
                    if (DiagonalCorner(here, there, out int side1, out int side2) && !StopsUnits(here)
                        && (StopsUnits(side1) || StopsUnits(side2) || Grid.CliffBetween(here, side1) || Grid.CliffBetween(here, side2)))
                    {
                        // Squeezing past a corner: slide along whichever side is open instead.
                        if (!StopsUnits(side1) && !Grid.CliffBetween(here, side1) && !Grid.WallStopsUnits(here, side1)) { u.x[s] = F32.MulAdd(dir.x, step, u.x[s]); }
                        else if (!StopsUnits(side2) && !Grid.CliffBetween(here, side2) && !Grid.WallStopsUnits(here, side2)) { u.y[s] = F32.MulAdd(dir.y, step, u.y[s]); }
                        else { u.state[s] = (byte)UnitState.Idle; u.idle[s] = IdleReason.NoPath; continue; }
                        u.state[s] = (byte)UnitState.Walking;
                        continue;
                    }
                    u.x[s] = F32.MulAdd(dir.x, step, u.x[s]); u.y[s] = F32.MulAdd(dir.y, step, u.y[s]);
                    u.facing[s] = dir.AngleDegrees;
                    u.state[s] = (byte)UnitState.Walking;
                    u.targetId[s] = 0;
                    // On the march behind a leader: a running fight, shooting at half the rate. A special unit (the one the player steers)
                    // keeps shooting at the full rate while it walks.
                    if ((u.following[s] || u.special[s]) && u.cooldown[s] <= 0 && !u.holdFire[s])
                    {
                        int mt = FindForUnit(s, new Vec2(u.x[s], u.y[s]), u.range[s]);
                        if (mt >= 0)
                        {
                            var ms = shots[u.shot[s]];
                            u.targetId[s] = Enemies.IdOf(mt);
                            Fire(ms, ms.Damage, u.IdOf(s), new Vec2(u.x[s], u.y[s]), mt, u.hitsAir[s], u.range[s], events);
                            u.cooldown[s] = (u.special[s] ? 1f : 2f) / Math.Max(0.01f, ms.ShotsPerSecond);
                            u.lastShotTick[s] = Tick;
                        }
                    }
                    continue;
                }
                if (u.holdFire[s]) { u.state[s] = (byte)UnitState.Idle; u.targetId[s] = 0; continue; } // busy hands: no shooting
                var shot = shots[u.shot[s]];
                // 13 Nov (the bot tournament: melee units dealt nothing): a blow's reach is from body to body. Enemies stood 1.8 m off, centre to
                // centre, hitting a unit whose 1.5 m never reached them; a melee unit's reach adds MeleeBodies for the two bodies touching.
                float reach = u.range[s] <= UnitMeleeRange && !u.special[s] ? u.range[s] + MeleeBodies : u.range[s];   // the player's own keeps his blade's own reach
                int target = FindForUnit(s, pos, reach);
                if (target < 0) { u.state[s] = (byte)UnitState.Idle; u.targetId[s] = 0; u.idle[s] = IdleReason.NoTarget; continue; }
                u.state[s] = (byte)UnitState.Attacking;
                u.targetId[s] = Enemies.IdOf(target);
                u.facing[s] = new Vec2(Enemies.x[target] - pos.x, Enemies.y[target] - pos.y).AngleDegrees;
                if (u.cooldown[s] > 0) continue;
                Fire(shot, shot.Damage, u.IdOf(s), pos, target, u.hitsAir[s], reach, events);
                u.cooldown[s] = 1f / Math.Max(0.01f, shot.ShotsPerSecond);
                u.lastShotTick[s] = Tick;
            }
            AimAndMove();
        }

        /// <summary>
        /// 12 Nov, for the screen only (the weapon faces the target, the legs the walk): after the step, each unit's move this tick as a unit vector,
        /// and the enemy it aims at: its target this tick, else the one it last shot while that one lives and stays within its range plus half a metre.
        /// Reads the step, changes nothing in it.
        /// </summary>
        void AimAndMove()
        {
            var u = Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s)) continue;
                float dx = u.x[s] - u.stepFromX[s], dy = u.y[s] - u.stepFromY[s];
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len > 1e-4f) { u.moveX[s] = dx / len; u.moveY[s] = dy / len; } else { u.moveX[s] = 0; u.moveY[s] = 0; }
                if (u.targetId[s] != 0 && Ids.Kind(u.targetId[s]) == Ids.KindEnemy) { u.aimId[s] = u.targetId[s]; continue; }
                int aim = u.aimId[s];
                if (aim == 0) continue;
                float reach = u.range[s] + 0.5f;
                if (!Enemies.TryResolve(aim, out int es) || Enemies.hp[es] <= 0 || Vec2.DistSq(new Vec2(u.x[s], u.y[s]), new Vec2(Enemies.x[es], Enemies.y[es])) > reach * reach) u.aimId[s] = 0;
            }
        }

        /// <summary>How much farther than its own range a unit on an attack-move sees an enemy to go for.</summary>
        public const float AttackMoveSight = 4f;

        /// <summary>
        /// The 10 Nov orders. A unit with a focus enemy walks to its own range of it and shoots it until it dies, then stands (or, on an attack-move,
        /// walks on to its end point). On an attack-move with no focus it takes the first enemy within its range plus AttackMoveSight, and drops
        /// the attack-move once it stands at the end point. True when it fought this tick (the plain step is skipped); false lets it walk.
        /// </summary>
        bool StepOrdered(int s, EventBuffer events)
        {
            var u = Units;
            var pos = new Vec2(u.x[s], u.y[s]);
            int es = -1;
            if (u.focus[s] != 0)
            {
                bool gone = !Enemies.TryResolve(u.focus[s], out es) || Enemies.hp[es] <= 0 || (!u.hitsAir[s] && Tables.Enemies[Enemies.kind[es]].Flies);
                if (gone)
                {
                    u.focus[s] = 0; es = -1;
                    if (u.attackMove[s]) { u.orderX[s] = u.destX[s]; u.orderY[s] = u.destY[s]; }
                    else { u.orderX[s] = pos.x; u.orderY[s] = pos.y; }
                }
            }
            if (es < 0 && u.attackMove[s])
            {
                int t = FindForUnit(s, pos, u.range[s] + AttackMoveSight);
                if (t >= 0) { u.focus[s] = Enemies.IdOf(t); es = t; }
                else
                {
                    var dest = new Vec2(u.destX[s], u.destY[s]);
                    u.orderX[s] = dest.x; u.orderY[s] = dest.y;
                    if (Vec2.Dist(pos, dest) <= 0.3f) u.attackMove[s] = false;
                    return false;
                }
            }
            if (es < 0) return false;
            var ep = new Vec2(Enemies.x[es], Enemies.y[es]);
            float d = Vec2.Dist(pos, ep);
            float reach = u.range[s] + Tables.Enemies[Enemies.kind[es]].Radius * 0.5f;
            if (d > reach)
            {
                var stand = ep + (pos - ep) / Math.Max(1e-4f, d) * (u.range[s] * 0.8f);
                u.orderX[s] = stand.x; u.orderY[s] = stand.y;
                return false;
            }
            u.orderX[s] = pos.x; u.orderY[s] = pos.y;
            u.state[s] = (byte)UnitState.Attacking;
            u.targetId[s] = u.focus[s];
            u.facing[s] = (ep - pos).AngleDegrees;
            if (u.holdFire[s] || u.cooldown[s] > 0) return true;
            var shot = shots[u.shot[s]];
            Fire(shot, shot.Damage, u.IdOf(s), pos, es, u.hitsAir[s], u.range[s] + 1f, events);
            u.cooldown[s] = 1f / Math.Max(0.01f, shot.ShotsPerSecond);
            u.lastShotTick[s] = Tick;
            return true;
        }

        /// <summary>Gives units and towers their 10 Nov orders: attack this enemy (focus) or attack-move to a point. Clears both with focus 0 and no point.</summary>
        internal void OrderUnit(int s, int focus, Vec2? attackMoveTo)
        {
            var u = Units;
            u.following[s] = false;
            u.focus[s] = focus;
            u.attackMove[s] = attackMoveTo != null;
            if (attackMoveTo != null) { u.destX[s] = attackMoveTo.Value.x; u.destY[s] = attackMoveTo.Value.y; u.orderX[s] = u.destX[s]; u.orderY[s] = u.destY[s]; }
        }

        // ----- your own units find their way round walls -----

        const int UnitFieldCount = 8;
        FlowField[] unitFields;
        int[] unitFieldGoal, unitFieldVersion, unitFieldUsed;
        /// <summary>Goes up whenever a wall or building appears or goes, or the lakes freeze or thaw: cached unit fields are then stale.</summary>
        internal int structureVersion;

        /// <summary>
        /// Which way a unit should step toward its order: straight when nothing solid is in the way,
        /// otherwise along a flow field toward the order's cell (walls solid, gates open). Fields are cached, eight at most.
        /// </summary>
        Vec2 UnitDirection(Vec2 pos, Vec2 order, float d)
        {
            var straight = (order - pos) / d;
            if (LineOpenForUnits(pos, order)) return straight;
            int goal = Grid.CellOf(order);
            if (!Grid.OpenForUnits(goal, lakesFrozen, 0))
            {
                // Ordered onto a wall, a building or a tree: find the way to the open cell beside it nearest to us, then walk at it.
                int near = NearestOpenBeside(goal, pos);
                if (near < 0 || near == Grid.CellOf(pos)) return straight;
                goal = near;
            }
            var field = UnitField(goal);
            int c = Grid.CellOf(pos);
            int next = field.NextCell(c);
            if (next < 0) return straight;
            return (Grid.CellCentre(next) - pos).Normalized;
        }

        /// <summary>The open cell within two cells of goal nearest to pos (ties to the lower index), or -1.</summary>
        int NearestOpenBeside(int goal, Vec2 pos)
        {
            int w = Grid.Width, gx = goal % w, gy = goal / w, best = -1;
            float bd = float.MaxValue;
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = gx + dx, y = gy + dy;
                    if (x < 0 || y < 0 || x >= w || y >= Grid.Height) continue;
                    int c = y * w + x;
                    if (!Grid.OpenForUnits(c, lakesFrozen, 0)) continue;
                    float d = Vec2.DistSq(Grid.CellCentre(c), pos) + 4f * (dx * dx + dy * dy); // close to the goal first, then to us
                    if (d < bd) { bd = d; best = c; }
                }
            return best;
        }

        bool LineOpenForUnits(Vec2 a, Vec2 b)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Min(128, Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.5f))));
            int last = Grid.CellOf(a);
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                int c = Grid.CellOf(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
                if (c == last) continue;
                if (last >= 0 && DiagonalCorner(last, c, out int s1, out int s2) && (!Grid.OpenForUnits(s1, lakesFrozen, 0) || !Grid.OpenForUnits(s2, lakesFrozen, 0))) return false;
                if (last >= 0 && (Grid.CliffBetween(last, c) || Grid.WallStopsUnits(last, c))) return false;
                last = c;
                if (!Grid.OpenForUnits(c, lakesFrozen, 0)) return false;
            }
            return true;
        }

        FlowField UnitField(int goalCell)
        {
            if (unitFields == null)
            {
                // Made on first need, so a world with no walls never pays for them.
                unitFields = new FlowField[UnitFieldCount];
                unitFieldGoal = new int[UnitFieldCount];
                unitFieldVersion = new int[UnitFieldCount];
                unitFieldUsed = new int[UnitFieldCount];
                for (int i = 0; i < UnitFieldCount; i++) { unitFields[i] = new FlowField(Grid); unitFieldGoal[i] = -1; }
            }
            int oldest = 0;
            for (int i = 0; i < UnitFieldCount; i++)
            {
                if (unitFieldGoal[i] == goalCell && unitFieldVersion[i] == structureVersion) { unitFieldUsed[i] = Tick; return unitFields[i]; }
                if (unitFieldUsed[i] < unitFieldUsed[oldest]) oldest = i;
            }
            unitFields[oldest].BuildForUnits(goalCell, lakesFrozen);
            unitFieldGoal[oldest] = goalCell;
            unitFieldVersion[oldest] = structureVersion;
            unitFieldUsed[oldest] = Tick;
            return unitFields[oldest];
        }

        /// <summary>A cell our people cannot step into: open water, rock, woods, a tree. Walls stand on edges: Grid.WallStopsUnits.</summary>
        bool StopsUnits(int cell) => Grid.Solid(cell, lakesFrozen);

        /// <summary>What a walker going from cell to ahead must break first: a wall on the edge between them, else what stands on that cell, belts and merges too.</summary>
        int ThingAhead(EnemyKind k, int cell, int ahead)
        {
            // A big body looks further than the next cell: walk there one side at a time so no wall edge on the way is skipped.
            int gw = Grid.Width, cx = cell % gw, cy = cell / gw, ax = ahead % gw, ay = ahead / gw;
            for (int guard = 0; guard < 16 && Math.Max(Math.Abs(ax - cx), Math.Abs(ay - cy)) > 1; guard++)
            {
                int nx = cx, ny = cy;
                if (Math.Abs(ax - cx) >= Math.Abs(ay - cy)) nx += Math.Sign(ax - cx); else ny += Math.Sign(ay - cy);
                int t = ThingNext(k, cy * gw + cx, ny * gw + nx);
                if (t != 0) return t;
                cx = nx; cy = ny;
            }
            return ThingNext(k, cy * gw + cx, ahead);
        }

        int ThingNext(EnemyKind k, int cell, int ahead)
        {
            int w = Grid.WallBetween(cell, ahead);
            if (w != 0) return w;
            if (Grid.blocker[ahead] != 0) return k.IgnoresTowers && IsTower(Grid.blocker[ahead]) ? 0 : Grid.blocker[ahead];
            if (k.AttacksNothing) return 0;                                 // nothing stops it on a belt: it walks over
            if (beltAt[ahead] > 0) return BeltPieces.items[beltAt[ahead] - 1].Id;
            if (forkAt[ahead] > 0) return Splitters.items[forkAt[ahead] - 1].Id;
            if (buildingAt[ahead] <= 0 || !Working(buildingAt[ahead] - 1)) return 0;
            if (k.IgnoresTowers && Tables.Buildings[Buildings.items[buildingAt[ahead] - 1].Kind].Role == BuildingRole.Tower) return 0; // a kind that ignores towers walks round them
            return Buildings.items[buildingAt[ahead] - 1].Id;
        }

        bool IsTower(int id) => Ids.Kind(id) == Ids.KindBuilding && Buildings.TryResolve(id, out int b) && Tables.Buildings[Buildings.items[b].Kind].Role == BuildingRole.Tower;

        // ----- enemies -----

        /// <summary>
        /// An enemy's own tricks, before it looks for something to fight: in or out of the water, its abilities (a leap, a breath, a smash),
        /// the trees it treads down, the fallen it raises, those it calls, the game layer's tricks, the young it drops. pos is where it stands
        /// after them. True: an ability took its whole turn.
        /// </summary>
        bool DoesItsTricks(int s, EnemyKind k, ref Vec2 pos, EventBuffer events)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            // A swimmer in the water or not (feel, 8 Nov): coming up onto land is Surfaced.
            if (k.Swims != 0)
            {
                int wc = Grid.CellOf(pos);
                bool wet = Grid.Swimmable(wc) && Grid.terrain[wc] != Grid.Ground;
                if (e.inWater[s] && !wet) events.Add(CoreEvents.Surfaced, e.IdOf(s), e.kind[s], 0, 0, pos);
                e.inWater[s] = wet;
            }

            // A leap in the air, a breath, a smash (World.Bosses.cs).
            if (StepAbilities(s, k, pos, events)) return true;
            pos = new Vec2(e.x[s], e.y[s]);
            if (Tramples(k)) Trample(s, k, pos, events); // a trampler treads down the trees under it

            if (k.RaiseEverySeconds > 0) Raise(s, k, pos, events);
            if (k.SummonEverySeconds > 0 && e.summonNext[s] < k.Summons.Length) Summon(s, k, pos, events);
            Hooks.EnemyActs(this, s, k, pos, events);   // the game layer's own tricks of this kind

            // A broodmother drops more enemies as she walks.
            if (k.SpawnsKind >= 0 && k.SpawnEverySeconds > 0)
            {
                e.spawnCooldown[s] -= dt;
                if (e.spawnCooldown[s] <= 0)
                {
                    e.spawnCooldown[s] += k.SpawnEverySeconds;
                    for (int c = 0; c < k.SpawnsCount; c++)
                    {
                        var at = SameFloorSpot(pos, new Vec2(pos.x + Rng.Range(-1f, 1f), pos.y + Rng.Range(-1f, 1f)));
                        int child = SpawnEnemy(k.SpawnsKind, at);
                        if (child == 0) Stats.SpawnsDelayed++;
                        else events.Add(CoreEvents.EnemySpawned, child, k.SpawnsKind, e.IdOf(s), 0, at);
                    }
                }
            }
            return false;
        }

        /// <summary>No enemy is ever stuck (8 Nov night): a trampler has its stall guard; one on foot, 3 s still while walking, walks straight to a road tile through whatever boxes it in. True: it did that this tick.</summary>
        bool GetsUnstuck(int s, EnemyKind k, Vec2 pos)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            if (Tramples(k) && !k.Stationary) GuardStall(s, pos);
            else if (!k.Flies && !k.Stationary && !k.Ethereal)
            {
                if (e.unstickLeft[s] > 0) { StepUnstick(s, k, pos, dt); return true; }
                WatchStall(s, k, pos);
                if (e.unstickLeft[s] > 0) { StepUnstick(s, k, pos, dt); return true; }
            }
            return false;
        }

        void StepEnemies(EventBuffer events)
        {
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                var k = Tables.Enemies[e.kind[s]];
                if (EnemyPrepares(s, k, events, out byte fx, out Vec2 pos, out float reach)) continue;
                EnemyFightsOrWalks(s, k, fx, pos, reach, events);
            }
        }

        /// <summary>
        /// The first half of an enemy's turn, before it fights or walks: its flight when thrown, its effects, its clocks, its own tricks, its
        /// way out when stuck, its escort duty. fx: the effects on it; pos: where it stands; reach: how far its blow lands. True: its turn is done.
        /// </summary>
        bool EnemyPrepares(int s, EnemyKind k, EventBuffer events, out byte fx, out Vec2 pos, out float reach)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            fx = 0; pos = default; reach = 0f;
            if (flights != null && flights.Count > 0 && StepFlight(s, k, events)) return true;   // rules 68: in the air, thrown

            if (WearEffects(s, k, events, out fx)) return true;

            // 19 Nov night (him, in the Range: "the enemy shouldn't attack the turret, just run past"): on a lanePassive map one of a lane
            // only walks its lane: no shot, blow, breath, throw, fuse or charge. It still takes hits, slows, burns and dies.
            if (LanePassive && laneOf != null && laneOf.TryGetValue(e.IdOf(s), out int passiveLane))
            {
                e.targetId[s] = 0;
                float pspeed = k.Speed * FormMul(s, 0) * ((fx & (byte)Effects.Slowed) != 0 ? e.slowFactor[s] : 1f);
                LaneWalk(s, k, new Vec2(e.x[s], e.y[s]), passiveLane, F32.Mul(pspeed, dt), events);
                return true;
            }

            if (e.attackCooldown[s] > 0) e.attackCooldown[s] -= dt;
            if (e.fireArrowIn[s] > 0) e.fireArrowIn[s] -= dt;
            if (e.drawLeft[s] > 0) { StepDraw(s, k, events); return true; }
            if (e.gatherer[s] && Releasing)
            {
                e.releaseIn[s] -= dt;
                if (e.releaseIn[s] <= 0) { e.gatherer[s] = false; e.homeR[s] = 0; } // its turn: off the leash, on the road
            }
            pos = new Vec2(e.x[s], e.y[s]);
            if (DoesItsTricks(s, k, ref pos, events)) return true;

            reach = k.AttackRange + k.Radius + Club(k);   // rules 70: a club reaches further
            // No bite, only a crush (the colossus): it walks on until what it goes for is inside the crush, or it would stand there forever.
            if (k.Damage <= 0 && k.SmashRadius > 0) reach = Math.Min(reach, k.SmashRadius * 0.9f);
            if (GetsUnstuck(s, k, pos)) return true;
            if (k.AttacksNothing && k.Stationary) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return true; }

            // An icy walker freezes every tower it brushes past, without stopping.
            if (k.FreezesTowerSeconds > 0) FreezeTowersNear(s, k, pos, k.FreezeAuraRadius, k.FreezesTowerSeconds, e.IdOf(s), events);

            if (Rules >= RulesEscort && followOf != null && followOf.Count > 0 && EscortStep(s, k, pos, events)) return true;   // rules 71: ammo walking with its thrower
            return false;
        }

        /// <summary>The second half of an enemy's turn: it fights a unit in reach, or what its kind goes for, or what stands in its way; else it walks on.</summary>
        void EnemyFightsOrWalks(int s, EnemyKind k, byte fx, Vec2 pos, float reach, EventBuffer events)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            // 1. A unit within reach: fight it.
            // 17 Nov, rules 31 (his abbey day attack): one on foot on its own dead soil attacks nothing; it walks off it first.
            bool onSoil = Rules >= RulesSoilHold && !k.Flies && OnDeadSoil(pos) && !(Rules >= RulesLobs && k.Lobs(Rules));   // rules 65 (his night 6): one that lobs shoots from wherever it stands
            // 19 Nov night, rules 74 (world's scene: one that lobs shot at the player's unit by the fire all night and never threw its escorts): it takes
            // towers, then buildings, then walls in reach first (ShooterPick below); a unit only when none of those is.
            // 19 Nov night, rules 79: the game layer may send it on along its road this tick (it fights nothing on the way), or act for it.
            bool rolling = Hooks.PressesOn(this, s, k, pos, reach, events, out bool acted);
            if (acted) return;
            bool lobFirst = !rolling && Rules >= RulesStuckLob && k.Lobs(Rules) && LobHasMark(s, k, pos, reach);
            int victim = k.AttacksNothing || onSoil || lobFirst || rolling ? -1 : NearestUnit(pos, reach + 0.5f, k);
            if (FightUnit(s, k, pos, victim, events)) return;
            if (k.Stationary) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return; }

            float speed = k.Speed * FormMul(s, 0) * ((fx & (byte)Effects.Slowed) != 0 ? e.slowFactor[s] : 1f);
            float step = F32.Mul(speed, dt);
            if (e.homeR[s] > 0) { StepRoamer(s, k, pos, reach, step, events); return; }
            if (!rolling && Rules >= RulesShooterOrder && Shooter(k) && !k.Breaker && !onSoil && ShooterPick(s, k, pos, reach, step, events)) return;

            // 2a. A breaker smashes the nearest wall or building it sees on its way (looked up again once a second).
            if (k.Breaker && !k.Flies && !k.Ethereal && !onSoil && BreakerStep(s, k, pos, reach, step, events)) return;

            // 19 Nov night (the Range): one of a lane walks its lane to the end, where it leaves; what it does to towers in reach is its kind's own (above).
            if (laneOf != null && laneOf.Count > 0 && laneOf.TryGetValue(e.IdOf(s), out int lane) && LaneWalk(s, k, pos, lane, step, events)) return;

            // Sent to a point: it walks straight there and waits for the game to say what happens.
            if (MarchTag != 0 && e.tag[s] == MarchTag)
            {
                if (Vec2.Dist(pos, MarchPoint) > 1.5f) MoveEnemy(s, k, pos, (MarchPoint - pos).Normalized, step, events);
                return;
            }

            // 2. Where to? The goal, or the nearest thing of the kind it hunts (looked up again once a second).
            PickDestination(s, k, pos, out Vec2 dest, out int destBuilding, out float destHalf, out bool chasing);

            // 3. Close enough to the destination building: hit it.
            if (StrikesDestination(s, k, pos, reach, destBuilding, destHalf, rolling, onSoil, events)) return;

            // 4. Walk.
            if (PicksWay(s, k, pos, dest, destBuilding, destHalf, chasing, onSoil, events, out Vec2 dir)) return;
            // Level 11: held off a wall's line, often a tile back where the look above does not see it: it strikes the wall that holds it.
            int holder = k.AttacksNothing || (Rules >= RulesShooterPath && Shooter(k)) ? 0 : WallHolding(k, pos, dir, step);   // rules 33: a shooter rounding a line's end walks on (its road says which wall to shoot)
            if (holder != 0 && Rules >= RulesPilersGoRound && k.PileClimbs && !WallBlocksRoad(s, k, pos, holder)) holder = 0;   // rules 63: a runner rounding a wall's end walks on
            if (holder != 0 && holder != e.ignoreUnit[s]) { AttackBlocker(s, k, holder, events); return; }
            if (Hooks.HoldsStep(this, s, k, pos, ref dir, step, events)) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return; }   // rules 49: the game layer holds it
            MoveEnemy(s, k, pos, dir, step, events);
        }

        /// <summary>The start of an enemy's turn: the light and its burns hurt it, its status effects wear off (fx: the ones on it now). True: it does nothing more this tick (dead, frozen or stunned).</summary>
        bool WearEffects(int s, EnemyKind k, EventBuffer events, out byte fx)
        {
            float dt = SimTime.Dt; var e = Enemies;
            // Status effects wear off; burning hurts every tick (fire damage, no hit event to keep events few).
            fx = 0;
            if (Daylight && (Rules < RulesMoons || DawnBurns) && !e.doomed[s] && !k.Stationary && !OnDeadSoil(new Vec2(e.x[s], e.y[s])) && !(e.gatherer[s] && Rules >= RulesGroups)) // 10 Nov: the dead soil shelters it by day (level 12: and one sheltering until the dark, pushed off its edge)
            {
                e.doomed[s] = true;
                e.doomLeft[s] = LightKillSeconds;
                events.Add(CoreEvents.LightBurnStarted, e.IdOf(s), e.kind[s], 0, LightKillSeconds, new Vec2(e.x[s], e.y[s]));
            }
            if (e.doomLeft[s] > 0)
            {
                e.doomLeft[s] -= dt;
                e.hp[s] -= e.maxHp[s] / LightKillSeconds * dt; // ignores resistances and the benchmark's immortality: the light always wins
                if (e.doomLeft[s] <= 0) e.hp[s] = 0;
                fx |= (byte)Effects.Burning;
                if (e.hp[s] <= 0) { e.effects[s] = fx; return true; }
            }
            if (e.burnLeft[s] > 0)
            {
                e.burnLeft[s] -= dt;
                if (!EnemiesImmortal) e.hp[s] -= e.burnDps[s] * (Rules >= RulesVsAll ? 1f : k.DamageMultiplier[(int)DamageKind.Fire]) * dt;   // rules 60: the burn took its class share when it was lit
                fx |= (byte)Effects.Burning;
                if (e.burnLeft[s] <= 0) e.burnDps[s] = 0;
            }
            if (e.slowLeft[s] > 0) { e.slowLeft[s] -= dt; fx |= (byte)Effects.Slowed; }
            if (e.freezeLeft[s] > 0) { e.freezeLeft[s] -= dt; fx |= (byte)Effects.Frozen; }
            if (e.stunLeft[s] > 0) { e.stunLeft[s] -= dt; fx |= (byte)Effects.Stunned; }
            e.effects[s] = fx;
            return (fx & (byte)(Effects.Frozen | Effects.Stunned)) != 0;
        }

        /// <summary>The fire arrow's draw (11 Nov evening): it stands still with the bow drawn, then the arrow flies at what it aimed at.</summary>
        void StepDraw(int s, EnemyKind k, EventBuffer events)
        {
            float dt = SimTime.Dt; var e = Enemies;
            // The fire arrow's draw (11 Nov evening): it stands still with the bow drawn, then the arrow flies at what it aimed at.
            e.state[s] = (byte)EnemyState.Attacking;
            e.drawLeft[s] -= dt;
            if (e.drawLeft[s] <= 0)
            {
                e.drawLeft[s] = 0;
                if (Buildings.TryResolve(e.drawTarget[s], out int dbs) && !Buildings.items[dbs].Wrecked && !(Rules >= RulesSoilHold && !k.Flies && OnDeadSoil(new Vec2(e.x[s], e.y[s]))) && ShotClear(k, new Vec2(e.x[s], e.y[s]), Buildings.items[dbs].Pos)) {   // rules 31: not from its dead soil, not through the ridge
                    loosing = true; AttackBuilding(s, k, ref Buildings.items[dbs], events); loosing = false; }
            }
        }

        /// <summary>Part 1 of an enemy's turn: a unit within reach (the one found, -1 none), it fights it, or the wall that shields it. True: it did.</summary>
        bool FightUnit(int s, EnemyKind k, Vec2 pos, int victim, EventBuffer events)
        {
            float dt = SimTime.Dt; var e = Enemies;
            if (victim >= 0 && !ShotClear(k, pos, new Vec2(Units.x[victim], Units.y[victim]))) victim = -1;
            if (victim >= 0 && Units.IdOf(victim) == e.ignoreUnit[s]) victim = -1; // gave up on that one: walk on
            if (victim >= 0 && !k.Great && !k.Flies && k.AttackRange <= MeleeRange)
            {
                // A wall shields whoever stands behind it (8 Nov night): a plain melee blow at someone on the far side of a standing wall piece lands on the wall.
                int shield = WallOnLine(pos, new Vec2(Units.x[victim], Units.y[victim]));
                if (shield != 0) { AttackBlocker(s, k, shield, events); return true; }
            }
            if (victim >= 0)
            {
                // Three seconds of hitting something it cannot hurt (an invulnerable unit, or no damage at all): give up on it.
                if (Units.invulnerable[victim] || k.Damage <= 0)
                {
                    e.futile[s] += dt;
                    if (e.futile[s] >= 3f) { e.ignoreUnit[s] = Units.IdOf(victim); e.futile[s] = 0; }
                }
                else e.futile[s] = 0;
                e.state[s] = (byte)EnemyState.Attacking;
                e.targetId[s] = Units.IdOf(victim);
                FaceEnemy(s, new Vec2(Units.x[victim] - pos.x, Units.y[victim] - pos.y));
                if (ReadyToStrike(s, k, new Vec2(Units.x[victim], Units.y[victim]), events))
                {
                    HurtUnitBy(s, k, victim, events);
                    e.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
                }
                return true;
            }
            return false;
        }

        /// <summary>Part 2a of an enemy's turn: a breaker smashes the nearest wall or building it sees on its way (looked up again once a second). True: it struck or walked to it.</summary>
        bool BreakerStep(int s, EnemyKind k, Vec2 pos, float reach, float step, EventBuffer events)
        {
            var e = Enemies; float cell = Grid.CellSize;
            if ((Tick + s) % SimTime.TicksPerSecond == 0 || !SmashAlive(e.smashId[s])) e.smashId[s] = FindSmash(pos, BreakerSight, k);
            int sid = e.smashId[s];
            if (sid != 0)
            {
                Vec2 at;
                float gap;
                if (Buildings.TryResolve(sid, out int sb))
                {
                    ref Building tb = ref Buildings.items[sb];
                    gap = RectGap(pos, tb);
                    at = tb.Pos;
                    if (gap <= reach) { AttackBuilding(s, k, ref tb, events); return true; }
                }
                else if (Walls.TryResolve(sid, out int ws))
                {
                    ref readonly Wall tw = ref Walls.items[ws];
                    at = ClosestOnSegment(pos, tw.From, tw.To);
                    gap = Vec2.Dist(pos, at);
                    if (gap <= reach + 0.3f) { AttackBlocker(s, k, sid, events); return true; }
                }
                else if (BeltPieces.TryResolve(sid, out int bp))
                {
                    ref BeltPiece tp = ref BeltPieces.items[bp];
                    at = ClosestOnSegment(pos, tp.From, tp.To);
                    gap = Vec2.Dist(pos, at);
                    if (gap <= reach + 0.3f) { HitBeltThing(s, k, ref tp.Hp, sid, at, events); return true; }
                }
                else
                {
                    Splitters.TryResolve(sid, out int sp);
                    ref Splitter ts = ref Splitters.items[sp];
                    at = ts.Pos;
                    gap = Vec2.Dist(pos, at);
                    if (gap <= reach + 0.3f) { HitBeltThing(s, k, ref ts.Hp, sid, at, events); return true; }
                }
                var sdir = (at - pos).Normalized;
                int ahead = Grid.CellOf(pos + sdir * (cell * 0.5f + k.Radius + AheadExtra));
                int abl = ThingAhead(k, Grid.CellOf(pos), ahead);
                if (abl != 0 && abl != GoalId && abl != sid) { AttackBlocker(s, k, abl, events); return true; }
                MoveEnemy(s, k, pos, sdir, step, events);
                return true;
            }
            return false;
        }

        /// <summary>Part 2 of an enemy's turn: where to. The goal, or the nearest thing of the kind it hunts (looked up again once a second).</summary>
        void PickDestination(int s, EnemyKind k, Vec2 pos, out Vec2 dest, out int destBuilding, out float destHalf, out bool chasing)
        {
            float dt = SimTime.Dt; var e = Enemies; float cell = Grid.CellSize;
            dest = GoalPos;
            destBuilding = goalSlot;
            destHalf = goalHalf;
            chasing = false;
            var targets = k.Targets;
            if (k.DiveEverySeconds > 0 && targets == EnemyTarget.Goal) targets = EnemyTarget.Refiners;
            if (k.Swims == 2)
            {
                // The eel swims to its landing tile, comes ashore there and goes for the nearest building from then on.
                if (!e.landed[s] && LandingCell >= 0 && Vec2.Dist(pos, Grid.CellCentre(LandingCell)) <= cell * 1.5f + k.Radius) e.landed[s] = true;
                targets = e.landed[s] ? EnemyTarget.AnyBuilding : EnemyTarget.Goal; // in the water it follows its own road to the landing tile
            }
            if (k.DiveEverySeconds > 0 && e.abilityIn[s] <= 0 && DiveSpot(k, pos, EnemyKind.DiveSight, out var loot))
            {
                // The carrion kite (8 Nov): belts and makers holding items first when its dive is ready; between dives (10 Nov: it hovered
                // over the belts the whole night and hurt nothing) it goes for buildings like any hunter.
                dest = loot; destBuilding = -1; destHalf = 0; chasing = true;
            }
            else if (Tramples(k))
            {
                // A big boss walks the road to the core; it only turns aside for what its stall guard picked.
                int cid = e.chaseId[s];
                if (cid != 0 && Buildings.TryResolve(cid, out int cb) && Working(cb)) { destBuilding = cb; dest = Buildings.items[cb].Pos; destHalf = Buildings.items[cb].Half; chasing = true; }
                else e.chaseId[s] = 0; // what it went for is down: back on the road
            }
            else if (targets != EnemyTarget.Goal && targets != EnemyTarget.Nothing)
            {
                e.retargetIn[s] -= dt;
                if (e.retargetIn[s] <= 0 || !ChaseAlive(e.chaseId[s]))
                {
                    // The archer (tower_or_refiner) only turns to one within its range; till then it walks the road to the core like a runner.
                    e.chaseId[s] = FindChase(targets, pos, targets == EnemyTarget.TowerOrRefiner ? k.AttackRange + k.Radius : float.MaxValue, k);
                    e.retargetIn[s] = 1f;
                }
                int cid = e.chaseId[s];
                if (cid != 0 && Buildings.TryResolve(cid, out int cb))
                {
                    destBuilding = cb; dest = Buildings.items[cb].Pos; destHalf = Buildings.items[cb].Half; chasing = cb != goalSlot;
                }
                else if (cid != 0 && Units.TryResolve(cid, out int cu))
                {
                    destBuilding = -1; dest = new Vec2(Units.x[cu], Units.y[cu]); destHalf = 0; chasing = true;
                }
            }
        }

        /// <summary>Part 3 of an enemy's turn: close enough to the building it goes for, it hits it. True: it did.</summary>
        bool StrikesDestination(int s, EnemyKind k, Vec2 pos, float reach, int destBuilding, float destHalf, bool rolling, bool onSoil, EventBuffer events)
        {
            if (destBuilding >= 0 && Working(destBuilding))
            {
                ref Building db = ref Buildings.items[destBuilding];
                bool near = k.Damage <= 0 && k.SmashRadius > 0
                    ? RectGap(pos, db) <= reach // a crusher measures as its crush does, round, or it stops at a corner just out of it
                    : Math.Abs(pos.x - db.Pos.x) <= destHalf + reach && Math.Abs(pos.y - db.Pos.y) <= destHalf + reach;
                if (near && rolling) near = false;   // rules 79: sent on, it comes on till the game layer stops it close
                if (near && !onSoil && MeleeReaches(k, pos, db.Pos) && ShotClear(k, pos, db.Pos)) // below a cliff it walks on (the road goes by the ramp) instead of swinging at it
                {
                    AttackBuilding(s, k, ref db, events);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Part 4 of an enemy's turn, the walk: which way it goes (straight for a flyer or a hunter, else its road). True: something stood in the way and it struck that instead (its turn is done).</summary>
        bool PicksWay(int s, EnemyKind k, Vec2 pos, Vec2 dest, int destBuilding, float destHalf, bool chasing, bool onSoil, EventBuffer events, out Vec2 dir)
        {
            var e = Enemies; float cell = Grid.CellSize;
            dir = default;
            if (k.Flies || goalSlot < 0 || chasing)
            {
                dir = (dest - pos).Normalized;
                // A hunter on foot whose straight line crosses water, rock or woods (a hound after a unit over the river, his 23:05 game):
                // the shortest walk round within ChaseSearch tiles, till the line is clear again. None found: the straight line as before.
                if (chasing && !k.Flies && !LineWalkable(k, pos, dest))
                {
                    int round = ChaseNextCell(k, Grid.CellOf(pos), dest, destHalf);
                    if (round >= 0) dir = (Grid.CellCentre(round) - pos).Normalized;
                }
                e.goalDistance[s] = Vec2.Dist(pos, GoalPos) * (FlowField.StraightCost / cell);
                if (chasing && !k.Flies && !k.Ethereal)
                {
                    // A walker off the main road still cannot pass through walls: break what is right ahead.
                    int ahead = Grid.CellOf(pos + dir * (cell * 0.5f + k.Radius + AheadExtra));
                    int bl = ThingAhead(k, Grid.CellOf(pos), ahead);
                    if (bl != 0 && bl != GoalId && bl != e.ignoreUnit[s] && (destBuilding < 0 || bl != Buildings.items[destBuilding].Id)) { AttackBlocker(s, k, bl, events); return true; }
                }
            }
            else
            {
                // The quickest road in time for this kind: going round costs walking, a wall or building in the way costs the time to break it.
                int c = Grid.CellOf(pos);
                var field = FieldAt(e.kind[s], c);
                int distHere = field.dist[c];
                int next = field.NextCell(c);
                e.goalDistance[s] = distHere == FlowField.Unreachable ? float.MaxValue : distHere;
                Vec2 laneDir = default;
                bool inLane = next >= 0 && (Rules >= RulesGroups ? CorridorStep(s, k, field, pos, ref next, out laneDir) : LaneStep(s, k, field, pos, ref next, out laneDir));
                if (next < 0)
                {
                    dir = (dest - pos).Normalized; // no path known: head straight for it
                }
                else
                {
                    // 17 Nov, rules 21 (Yassine: archers should shoot the walls too): one that shoots, with a wall on its road within its range and
                    // nothing nearer to shoot (a unit or a building it hunts in range came first above), shoots the wall from where it stands.
                    if (Rules >= RulesArcherWalls && k.AttackRange > MeleeRange && !k.Ethereal && !k.AttacksNothing && !onSoil)
                    {
                        int far = WallOnRoad(k, field, c, next, pos, k.AttackRange + k.Radius);
                        // 18 Nov, rules 46 (his abbey run 23:06: archers shot a stone gate all night from ten metres): a wall it cannot burn
                        // is not shot from afar. It walks up to it, so the towers and buildings behind come into reach (ShooterPick above);
                        // only standing at it with nothing else to shoot does it fall back to the wall (the blocker below).
                        if (far != 0 && Rules >= RulesArcherBurnOnly && Shooter(k) && !WallBurns(far) && !k.Lobs(Rules)) far = 0;
                        if (far != 0 && far != e.ignoreUnit[s] && CanHurt(s, k, far)) { AttackBlocker(s, k, far, events); return true; }
                    }
                    int bl = ThingAhead(k, c, next);
                    if (bl != 0 && bl != GoalId && !k.Ethereal && bl != e.ignoreUnit[s])
                    {
                        // Something stands in the way. Walk up to it, then break it (a ghost just passes through).
                        var nc = Grid.CellCentre(next);
                        float reachIn = 0.3f + AheadExtra + Club(k);   // level 11: the body stops 0.4 m off the line, so it strikes from there
                        if (Math.Abs(nc.x - pos.x) <= cell * 0.5f + k.Radius + reachIn && Math.Abs(nc.y - pos.y) <= cell * 0.5f + k.Radius + reachIn)
                        {
                            AttackBlocker(s, k, bl, events);
                            return true;
                        }
                        dir = (nc - pos).Normalized;
                    }
                    else
                    {
                        dir = inLane ? laneDir : BlendedDirection(field, pos, c);
                        // The blend of the four cells around can point into a tree or rock beside the road: then the road's own next cell.
                        if (!k.Flies && !CanStep(k, pos, pos + dir * (cell * 0.5f))) dir = (Grid.CellCentre(next) - pos).Normalized;
                    }
                }
            }
            return false;
        }

        /// <summary>This wall or gate piece burns (wood, plank); false for stone, Ironbound, or one already gone.</summary>
        bool WallBurns(int wallId) => Walls.TryResolve(wallId, out int ws) && Tables.Walls[Walls.items[ws].Kind].Burns;

        /// <summary>17 Nov, rules 21: the first wall piece on this kind's road from cell c (next its next cell) whose crossing is within range of pos; 0: none (or something else blocks first).</summary>
        int WallOnRoad(EnemyKind k, FlowField field, int c, int next, Vec2 pos, float range)
        {
            int a = c, b = next;
            for (int guard = 0; guard < 64 && b >= 0 && b != a; guard++)
            {
                var mid = (Grid.CellCentre(a) + Grid.CellCentre(b)) * 0.5f;
                if (Vec2.Dist(pos, mid) > range) return 0;
                int bl = ThingAhead(k, a, b);
                if (bl != 0) return Ids.Kind(bl) == Ids.KindWall ? bl : 0;
                a = b; b = field.NextCell(a);
            }
            return 0;
        }

        const float LaneFadeDistance = 16f;    // this near the goal a lane closes on the road

        /// <summary>
        /// A wave stays a front: an enemy with a lane reads the road's direction where its place on the centre line would be, so it walks beside the road
        /// and not into it. next becomes the tile that way. Rock, water, a cliff or a tile with no road ends the lane for good, so a pass is walked in file.
        /// </summary>
        bool LaneStep(int s, EnemyKind k, FlowField field, Vec2 pos, ref int next, out Vec2 dir)
        {
            dir = Vec2.Zero;
            var e = Enemies;
            if (e.laneX[s] == 0 && e.laneY[s] == 0) return false;
            float fade = Math.Min(1f, Vec2.Dist(pos, GoalPos) / LaneFadeDistance);
            var ghost = new Vec2(pos.x - e.laneX[s] * fade, pos.y - e.laneY[s] * fade);
            dir = BlendedDirection(field, ghost, Grid.CellOf(ghost));
            if (dir.LengthSq < 1e-6f) return false;
            float cell = Grid.CellSize;
            int ahead = Grid.CellOf(pos + dir * cell);
            if (!CanStep(k, pos, pos + dir * (cell * 0.5f)) || !Grid.InMap(pos + dir * cell) || Grid.Solid(ahead, lakesFrozen) || field.dist[ahead] == FlowField.Unreachable)
            {
                e.laneX[s] = 0; e.laneY[s] = 0;
                return false;
            }
            if (ahead != Grid.CellOf(pos)) next = ahead;
            return true;
        }

        /// <summary>Level 12: how far a marcher keeps its body from a cliff, rock or water beside the road, and how far to each side it looks for them.</summary>
        internal const float GroupClearance = 1f, CorridorLook = 16f;
        /// <summary>Level 12: a marcher looks to its sides once in this many ticks (staggered), 0.4 s.</summary>
        const int CorridorEvery = 8;

        /// <summary>How far this kind could walk from a in this direction, in steps of this length, up to max: open floor before the first cliff, rock, water or wall.</summary>
        internal float FreeAlong(EnemyKind k, Vec2 a, Vec2 dir, float max, float stepLength = 0.5f)
        {
            var prev = a;
            for (float d = stepLength; d <= max + 1e-3f; d += stepLength)
            {
                var p = a + dir * d;
                if (!Grid.InMap(p) || !CanStep(k, prev, p)) return d - stepLength;
                prev = p;
            }
            return max;
        }

        /// <summary>
        /// Level 12 (15 Nov, Yassine: "they should avoid the side walls (the canyon)", "organized huge groups"): a marcher keeps its place across the
        /// floor as a share of its width there, so a group narrows through a pass and widens after it in the same order, and stays GroupClearance off
        /// a cliff or rock beside the road. Where the floor is open on a side (wider than CorridorLook) it only keeps clear of the near side. It never
        /// gives its lane up: where its step would not go, it follows the road this tick.
        /// </summary>
        bool CorridorStep(int s, EnemyKind k, FlowField field, Vec2 pos, ref int next, out Vec2 dir)
        {
            dir = Vec2.Zero;
            var e = Enemies;
            if (e.laneX[s] == 0 && e.laneY[s] == 0) return false;
            int c = Grid.CellOf(pos);
            var d = BlendedDirection(field, pos, c);
            if (d.LengthSq < 1e-6f) return false;
            d = d.Normalized;
            var a = new Vec2(-d.y, d.x);
            // The look to the sides every CorridorEvery ticks (staggered by slot), the point it steers for kept in between.
            if (float.IsNaN(e.laneTX[s]) || (Tick + s) % CorridorEvery == 0)
            {
                float l = FreeAlong(k, pos, a * -1f, CorridorLook, 1f), r = FreeAlong(k, pos, a, CorridorLook, 1f);
                float margin = k.Radius + GroupClearance;
                float across = 0f;
                if (l < CorridorLook || r < CorridorLook)
                {
                    // The floor as far as it looks: an open side counts as CorridorLook away, so beside one wall a group spreads out from it up to
                    // twice that, and the inside of a bend is not hugged (it was, when only the near wall counted).
                    float half = Math.Max(0f, (l + r) * 0.5f - margin);
                    float fade = Math.Min(1f, Vec2.Dist(pos, GoalPos) / LaneFadeDistance);
                    across = (r - l) * 0.5f + e.laneFrac[s] * half * fade;
                    e.laneTX[s] = pos.x + a.x * across; e.laneTY[s] = pos.y + a.y * across;
                }
                else { e.laneTX[s] = 0f; e.laneTY[s] = float.PositiveInfinity; }   // open both sides: its old lane until the next look
            }
            float want = (e.laneTX[s] - pos.x) * a.x + (e.laneTY[s] - pos.y) * a.y;   // how far across (toward a) it should be from where it stands
            if (float.IsInfinity(e.laneTY[s]))
            {
                // No wall in sight either side: it keeps its lane off the road as before level 12 (the road read where its place on the centre
                // line would be), so a front on open ground keeps its width.
                float fade = Math.Min(1f, Vec2.Dist(pos, GoalPos) / LaneFadeDistance);
                var ghost = new Vec2(pos.x - e.laneX[s] * fade, pos.y - e.laneY[s] * fade);
                if (Grid.InMap(ghost))
                {
                    var g = BlendedDirection(field, ghost, Grid.CellOf(ghost));
                    if (g.LengthSq > 1e-6f) d = g.Normalized;
                }
                want = 0f;
            }
            float steer = Math.Abs(want) < 0.15f ? 0f : Math.Max(-1f, Math.Min(1f, want * 0.4f));
            dir = (d + a * steer).Normalized;
            if (!CanStep(k, pos, pos + dir * (Grid.CellSize * 0.5f))) dir = d;
            int ahead = Grid.CellOf(pos + dir * Grid.CellSize);
            if (ahead != c && Grid.InMap(pos + dir * Grid.CellSize) && field.dist[ahead] != FlowField.Unreachable) next = ahead;
            return true;
        }

        /// <summary>How far round, in cells each way, a hunter on foot looks for a walk to its quarry when the straight line is blocked.</summary>
        public const int ChaseSearch = 32;

        // The hunter's search buffers: made once, reused every tick (a stamp per search, so nothing is cleared).
        int[] chaseSeen, chaseFrom, chaseQueue;
        int chaseStamp;

        /// <summary>Can a walker of this kind walk the straight line from a to b (a quarter cell at a time)? Walls do not count: it breaks those.</summary>
        internal bool LineWalkable(EnemyKind k, Vec2 a, Vec2 b)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            var prev = a;
            for (int i = 1; i <= steps; i++)
            {
                var p = a + (b - a) * (i / (float)steps);
                int ca = Grid.CellOf(prev), cb = Grid.CellOf(p);
                if (ca != cb && Grid.InMap(p))
                {
                    if (Grid.Solid(cb, lakesFrozen) && !SwimsIn(k, cb)) return false;
                    if (!k.Climbs && Grid.CliffBetween(ca, cb)) return false;
                    if (DiagonalCorner(ca, cb, out int s1, out int s2) && ((Grid.Solid(s1, lakesFrozen) && !SwimsIn(k, s1)) || (Grid.Solid(s2, lakesFrozen) && !SwimsIn(k, s2)))) return false;
                }
                prev = p;
            }
            return true;
        }

        /// <summary>
        /// The first cell of the shortest four way walk from cell from to within reach of dest (half plus a cell and a half), through ground this kind
        /// can step on (walls count as open: it breaks them), within ChaseSearch cells; beyond that, toward the reachable cell nearest dest.
        /// -1 when it already stands as near as it can get.
        /// </summary>
        int[] chaseDist;

        /// <summary>
        /// 11 Nov night, walking distance target choice: the walk, in cells, from cell from to every cell this kind can reach within ChaseSearch cells
        /// (four ways, the same ground rule as ChaseNextCell: walls open, cliffs closed unless it climbs). Read with WalkCells; a fresh stamp each call.
        /// </summary>
        int WalkFill(EnemyKind k, int from)
        {
            int n = Grid.Width * Grid.Height;
            if (chaseSeen == null || chaseSeen.Length != n) { chaseSeen = new int[n]; chaseFrom = new int[n]; chaseQueue = new int[n]; chaseStamp = 0; }
            if (chaseDist == null || chaseDist.Length != n) chaseDist = new int[n];
            int stamp = ++chaseStamp;
            int fx = from % Grid.Width, fy = from / Grid.Width;
            int head = 0, tail = 0;
            chaseSeen[from] = stamp; chaseDist[from] = 0; chaseQueue[tail++] = from;
            while (head < tail)
            {
                int c = chaseQueue[head++];
                for (int d = 0; d < 4; d++)
                {
                    int nb = Neighbour(c, d);
                    if (nb < 0 || chaseSeen[nb] == stamp) continue;
                    int x = nb % Grid.Width, y = nb / Grid.Width;
                    if (Math.Abs(x - fx) > ChaseSearch || Math.Abs(y - fy) > ChaseSearch) continue;
                    if (Grid.Solid(nb, lakesFrozen) && !SwimsIn(k, nb)) continue;
                    if (!k.Climbs && Grid.CliffBetween(c, nb)) continue;
                    chaseSeen[nb] = stamp; chaseDist[nb] = chaseDist[c] + 1; chaseQueue[tail++] = nb;
                }
            }
            return stamp;
        }

        /// <summary>The walk in cells to this cell from the last WalkFill, or -1 when it was not reached.</summary>
        int WalkCells(int stamp, int cell) => cell >= 0 && chaseSeen[cell] == stamp ? chaseDist[cell] : -1;

        int ChaseNextCell(EnemyKind k, int from, Vec2 dest, float half)
        {
            int n = Grid.Width * Grid.Height;
            if (chaseSeen == null || chaseSeen.Length != n) { chaseSeen = new int[n]; chaseFrom = new int[n]; chaseQueue = new int[n]; chaseStamp = 0; }
            int stamp = ++chaseStamp;
            int fx = from % Grid.Width, fy = from / Grid.Width;
            float reach = half + Grid.CellSize * 1.5f;
            int head = 0, tail = 0, found = -1, closest = from;
            float closestD = Vec2.DistSq(Grid.CellCentre(from), dest);
            chaseSeen[from] = stamp; chaseFrom[from] = -1; chaseQueue[tail++] = from;
            while (head < tail && found < 0)
            {
                int c = chaseQueue[head++];
                for (int d = 0; d < 4; d++)
                {
                    int nb = Neighbour(c, d);
                    if (nb < 0 || chaseSeen[nb] == stamp) continue;
                    int x = nb % Grid.Width, y = nb / Grid.Width;
                    if (Math.Abs(x - fx) > ChaseSearch || Math.Abs(y - fy) > ChaseSearch) continue;
                    if (Grid.Solid(nb, lakesFrozen) && !SwimsIn(k, nb)) continue;
                    if (!k.Climbs && Grid.CliffBetween(c, nb)) continue;
                    chaseSeen[nb] = stamp; chaseFrom[nb] = c; chaseQueue[tail++] = nb;
                    float dd = Vec2.DistSq(Grid.CellCentre(nb), dest);
                    if (dd <= reach * reach) { found = nb; break; }
                    if (dd < closestD) { closestD = dd; closest = nb; }
                }
            }
            if (found < 0) found = closest;                                   // the quarry is beyond the search: the reachable cell nearest it
            if (found == from) return -1;
            while (chaseFrom[found] != from && chaseFrom[found] >= 0) found = chaseFrom[found];
            return found;
        }

        /// <summary>Can a walker of this kind step from a to b? Not into rock, woods or open water, and not over a cliff unless it climbs.</summary>
        bool CanStep(EnemyKind k, Vec2 a, Vec2 b)
        {
            if (!Grid.InMap(b)) return !Grid.InMap(a); // spawned outside the map: free to walk in
            int ca = Grid.CellOf(a), cb = Grid.CellOf(b);
            if (ca == cb) return true;
            // Never into a blocked cell. One that ends up inside one (pushed into a tree) may only step out onto open ground, never
            // on through more rock or woods (that let a runner cross a sealed pass).
            if (Grid.Solid(cb, lakesFrozen) && !SwimsIn(k, cb)) return false;
            if (!k.Ethereal && Grid.WallBetween(ca, cb) != 0) return false;
            if (!k.Climbs && Grid.CliffBetween(ca, cb)) return false;
            // Across a corner: both side cells must be open too, or a walker slips between two rocks touching at a corner.
            if (DiagonalCorner(ca, cb, out int s1, out int s2) && !Grid.Solid(ca, lakesFrozen))
            {
                if ((Grid.Solid(s1, lakesFrozen) && !SwimsIn(k, s1)) || (Grid.Solid(s2, lakesFrozen) && !SwimsIn(k, s2))) return false;
                if (!k.Climbs && (Grid.CliffBetween(ca, s1) || Grid.CliffBetween(ca, s2))) return false;
            }
            return true;
        }

        /// <summary>The first standing wall piece (not a gate it could break any more easily than a wall: gates count too) crossed by the straight line from a to b, or 0.</summary>
        int WallOnLine(Vec2 a, Vec2 b)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            int prev = Grid.CellOf(a);
            for (int i = 1; i <= steps; i++)
            {
                var p = a + (b - a) * (i / (float)steps);
                int c = Grid.CellOf(p);
                if (c == prev) continue;
                int w = Grid.WallBetween(prev, c);
                if (w == 0 && prev % Grid.Width != c % Grid.Width && prev / Grid.Width != c / Grid.Width)
                {
                    // A diagonal step past a corner: shielded when both ways round the corner cross a wall.
                    DiagonalCorner(prev, c, out int s1, out int s2);
                    int w1 = Grid.WallBetween(prev, s1) != 0 ? Grid.WallBetween(prev, s1) : Grid.WallBetween(s1, c);
                    int w2 = Grid.WallBetween(prev, s2) != 0 ? Grid.WallBetween(prev, s2) : Grid.WallBetween(s2, c);
                    w = w1 != 0 && w2 != 0 ? w1 : 0;
                }
                if (w != 0 && Walls.TryResolve(w, out int ws) && Walls.items[ws].Hp > 0) return w;
                prev = c;
            }
            return 0;
        }

        /// <summary>A swimmer goes into lake and river water (and under ice).</summary>
        bool SwimsIn(EnemyKind k, int cell) => k.Swims != 0 && Grid.Swimmable(cell);

        /// <summary>A swimmer in the water now (lake or river, or a ford), for the harpoon pier and the skimming barrel.</summary>
        bool InWater(int s) => Tables.Enemies[Enemies.kind[s]].Swims != 0 && Grid.Swimmable(Grid.CellOf(Enemies.x[s], Enemies.y[s]));

        /// <summary>True when a and b touch only at a corner; s1 and s2 are the two cells beside that corner.</summary>
        bool DiagonalCorner(int a, int b, out int s1, out int s2)
        {
            int w = Grid.Width, ax = a % w, ay = a / w, bx = b % w, by = b / w;
            s1 = ay * w + bx; s2 = by * w + ax;
            return ax != bx && ay != by;
        }

        void MoveEnemy(int s, EnemyKind k, Vec2 pos, Vec2 dir, float step, EventBuffer events)
        {
            Enemies.windup[s] = 0; // on the move: a swing being wound up is dropped
            var e = Enemies;
            var to = new Vec2(F32.MulAdd(dir.x, step, pos.x), F32.MulAdd(dir.y, step, pos.y));   // rounded at each step on every runtime (F32)
            if (!k.Flies && !CanStep(k, pos, to))
            {
                // Rock, woods, water or a cliff ahead (a walker with no road heads straight on): slide along it, or stand.
                var alongX = new Vec2(to.x, pos.y);
                var alongY = new Vec2(pos.x, to.y);
                if (CanStep(k, pos, alongX)) to = alongX;
                else if (CanStep(k, pos, alongY)) to = alongY;
                else to = pos;
            }
            if (!k.Flies && !k.Ethereal && Rules >= RulesWallStandOff) to = KeepOffWalls(k, pos, to);
            e.x[s] = to.x;
            e.y[s] = to.y;
            if (k.IgnitesOnTouch) IgniteBelts(new Vec2(e.x[s], e.y[s]), k.Radius + 0.4f, e.IdOf(s), events);
            FaceEnemy(s, dir);
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
        }

        /// <summary>How far a breaker looks for something to smash, in metres: as it walks, that sweeps a corridor this wide on each side of its path.</summary>
        public float BreakerSight = 4f;


        void FreezeTowersNear(int s, EnemyKind k, Vec2 pos, float reach, float seconds, int enemyId, EventBuffer events)
        {
            int memory = s * EnemyStore.FrozenMemory;
            // 14 Nov evening (the audit after FindSmash): only the buildings on the tiles within reach, taken in slot order as the whole scan took them.
            var near = SlotsNear(pos, reach + 4f, buildings: true);
            foreach (int b in near)
            {
                if (!Working(b)) continue;
                ref Building t = ref Buildings.items[b];
                if (Tables.Buildings[t.Kind].Role != BuildingRole.Tower || RectGap(pos, t) > reach || !Joined(pos, t.Pos)) continue; // 11 Nov night: an aura, its own floor only
                if (k.FreezeOncePerTower)
                {
                    bool done = false;
                    for (int f = 0; f < EnemyStore.FrozenMemory; f++) if (Enemies.frozenTowers[memory + f] == t.Id) done = true;
                    if (done) continue;
                    // Remember it: shift the memory along, newest first.
                    for (int f = EnemyStore.FrozenMemory - 1; f > 0; f--) Enemies.frozenTowers[memory + f] = Enemies.frozenTowers[memory + f - 1];
                    Enemies.frozenTowers[memory] = t.Id;
                }
                if (t.FrozenLeft <= 0) events.Add(CoreEvents.TowerFrozen, t.Id, t.Kind, enemyId, seconds, t.Pos);
                t.FrozenLeft = Math.Max(t.FrozenLeft, seconds); // a freeze refreshes, it never adds up
            }
        }

        bool SmashAlive(int id)
        {
            if (id == 0) return false;
            if (Buildings.TryResolve(id, out int b)) return !Buildings.items[b].Wrecked;
            return Walls.TryResolve(id, out _) || BeltPieces.TryResolve(id, out _) || Splitters.TryResolve(id, out _);
        }

        /// <summary>
        /// What a breaker goes for, of everything of ours within sight: walls first, then buildings, then belt pieces and splitters last,
        /// so a wall in front of a belt protects it. The nearest within that class; ties go to the lower id. 0 when nothing is in sight.
        /// </summary>
        /// <summary>
        /// 14 Nov evening (his cold-months game, 1383 roamers on the dead soil, 70 ms a tick in FindSmash): per block of BlockTiles by BlockTiles
        /// tiles, whether any wall, building, belt tile, bridge or fork stands on it, remade when the layout changes. A query asks a handful of
        /// blocks instead of every tile, or every structure, round an enemy.
        /// </summary>
        [SaveAdded] bool[] structureBlocks;
        [SaveAdded] int structureBlocksVersion = -1;
        const int BlockTiles = 8;

        bool BlocksHoldStructures(int x0, int y0, int x1, int y1)
        {
            int bw = (Grid.Width + BlockTiles - 1) / BlockTiles, bh = (Grid.Height + BlockTiles - 1) / BlockTiles;
            if (structureBlocks == null || structureBlocks.Length != bw * bh || structureBlocksVersion != LayoutVersion)
            {
                if (structureBlocks == null || structureBlocks.Length != bw * bh) structureBlocks = new bool[bw * bh];
                Array.Clear(structureBlocks, 0, structureBlocks.Length);
                for (int c = 0; c < Grid.CellCount; c++)
                    if (buildingAt[c] != 0 || beltAt[c] != 0 || bridgeAt[c] != 0 || forkAt[c] != 0 || Grid.edgeNorth[c] != 0 || Grid.edgeEast[c] != 0)
                        structureBlocks[(c / Grid.Width) / BlockTiles * bw + (c % Grid.Width) / BlockTiles] = true;
                structureBlocksVersion = LayoutVersion;
            }
            int bx0 = Math.Max(0, x0 - 1) / BlockTiles, by0 = Math.Max(0, y0 - 1) / BlockTiles;   // a wall on an edge belongs to the tile below or left of it
            int bx1 = Math.Min(Grid.Width - 1, x1) / BlockTiles, by1 = Math.Min(Grid.Height - 1, y1) / BlockTiles;
            for (int by = by0; by <= by1; by++)
                for (int bx = bx0; bx <= bx1; bx++)
                    if (structureBlocks[by * bw + bx]) return true;
            return false;
        }

        [ThreadStatic] static List<int> wallsNear;

        /// <summary>The wall piece slots on the tile edges within this many metres of a point, each once, smallest slot first. Reused.</summary>
        List<int> WallSlotsNear(Vec2 pos, float metres)
        {
            var list = wallsNear ??= new List<int>(32);
            list.Clear();
            int r = (int)Math.Ceiling(metres / Grid.CellSize) + 1;
            int cx = Grid.CellX(pos.x), cy = Grid.CellY(pos.y);
            if (!BlocksHoldStructures(cx - r, cy - r, cx + r, cy + r)) return list;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(Grid.Height - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(Grid.Width - 1, cx + r); x++)
                {
                    int c = y * Grid.Width + x;
                    if (Grid.edgeNorth[c] != 0 && Walls.TryResolve(Grid.edgeNorth[c], out int a)) list.Add(a);
                    if (Grid.edgeEast[c] != 0 && Walls.TryResolve(Grid.edgeEast[c], out int b)) list.Add(b);
                }
            list.Sort();
            int n = 0;
            for (int i = 0; i < list.Count; i++) if (n == 0 || list[n - 1] != list[i]) list[n++] = list[i];
            list.RemoveRange(n, list.Count - n);
            return list;
        }

        [ThreadStatic] static List<int> slotsNear;

        /// <summary>
        /// The building slots (or belt piece slots, bridges included) standing on the tiles within this many metres of a point, each once, smallest
        /// slot first: what a loop over the whole list would meet, in its order, among the near ones. Reused: read it before the next call.
        /// </summary>
        List<int> SlotsNear(Vec2 pos, float metres, bool buildings)
        {
            var list = slotsNear ??= new List<int>(64);
            list.Clear();
            int r = (int)Math.Ceiling(metres / Grid.CellSize) + 1;
            int cx = Grid.CellX(pos.x), cy = Grid.CellY(pos.y);
            if (!BlocksHoldStructures(cx - r, cy - r, cx + r, cy + r)) return list;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(Grid.Height - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(Grid.Width - 1, cx + r); x++)
                {
                    int c = y * Grid.Width + x;
                    if (buildings) { if (buildingAt[c] != 0) list.Add(buildingAt[c] - 1); }
                    else { if (beltAt[c] != 0) list.Add(beltAt[c] - 1); if (bridgeAt[c] != 0) list.Add(bridgeAt[c] - 1); }
                }
            list.Sort();
            int n = 0;
            for (int i = 0; i < list.Count; i++) if (n == 0 || list[n - 1] != list[i]) list[n++] = list[i];
            list.RemoveRange(n, list.Count - n);
            return list;
        }

        /// <summary>Tests only: FindSmash as it was, every structure of the map scanned; the tile scan must give the same answer.</summary>
        internal int FindSmashEverywhere(Vec2 pos, float sight, EnemyKind by = null)
        {
            int best = 0, bestClass = int.MaxValue;
            float bestD = float.MaxValue;
            void Consider(int id, int cls, float d, Vec2 at)
            {
                if (d > sight) return;
                if (by != null && !MeleeReaches(by, pos, at)) return;
                if (cls < bestClass || (cls == bestClass && (d < bestD || (d == bestD && id < best)))) { best = id; bestClass = cls; bestD = d; }
            }
            for (int w = 0; w < Walls.High; w++)
                if (Walls.IsAlive(w)) Consider(Walls.items[w].Id, 0, DistPointSegment(pos, Walls.items[w].From, Walls.items[w].To), WallSpot(pos, Walls.items[w].From, Walls.items[w].To));
            for (int b = 0; b < Buildings.High; b++)
                if (Working(b)) Consider(Buildings.items[b].Id, 1, RectGap(pos, Buildings.items[b]), Buildings.items[b].Pos);
            for (int p = 0; p < BeltPieces.High; p++)
                if (BeltPieces.IsAlive(p)) Consider(BeltPieces.items[p].Id, 2, DistPointSegment(pos, BeltPieces.items[p].From, BeltPieces.items[p].To), BeltPieces.items[p].Pos);
            for (int p = 0; p < Splitters.High; p++)
                if (Splitters.IsAlive(p)) Consider(Splitters.items[p].Id, 2, Vec2.Dist(pos, Splitters.items[p].Pos), Splitters.items[p].Pos);
            return best;
        }

        internal int FindSmashNear(Vec2 pos, float sight, EnemyKind by = null) => FindSmash(pos, sight, by);

        int FindSmash(Vec2 pos, float sight, EnemyKind by = null)
        {
            int best = 0, bestClass = int.MaxValue;
            float bestD = float.MaxValue;
            void Consider(int id, int cls, float d, Vec2 at)
            {
                if (d > sight) return;
                if (by != null && !MeleeReaches(by, pos, at)) return; // 11 Nov night: on another floor, it cannot hit it from here
                if (cls < bestClass || (cls == bestClass && (d < bestD || (d == bestD && id < best)))) { best = id; bestClass = cls; bestD = d; }
            }
            // 14 Nov evening (Yassine: "don't we have that map built ... Can't we reuse something like that?"): only the tiles within sight are
            // asked, through the tile maps the world keeps (buildings, belt tiles, bridges, forks, wall edges), not every structure of the map.
            // Anything within sight touches a tile whose centre is within sight plus half a tile's diagonal, so the answer is the same as the
            // whole scan (ties still go to the smaller id): no rules level.
            int r = (int)Math.Ceiling(sight / Grid.CellSize) + 1;
            int cx = Grid.CellX(pos.x), cy = Grid.CellY(pos.y);
            // First the coarse map (an 8 by 8 tile block holds a structure or not): nothing in the blocks round it, nothing to find.
            if (!BlocksHoldStructures(cx - r, cy - r, cx + r, cy + r)) return 0;
            int bw = (Grid.Width + BlockTiles - 1) / BlockTiles;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(Grid.Height - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(Grid.Width - 1, cx + r); x++)
                {
                    if (!structureBlocks[y / BlockTiles * bw + x / BlockTiles]) { x = (x / BlockTiles + 1) * BlockTiles - 1; continue; }   // an empty block: on to the next one
                    int c = y * Grid.Width + x;
                    int en = Grid.edgeNorth[c], ee = Grid.edgeEast[c];
                    if (en != 0 && Walls.TryResolve(en, out int wn)) Consider(en, 0, DistPointSegment(pos, Walls.items[wn].From, Walls.items[wn].To), WallSpot(pos, Walls.items[wn].From, Walls.items[wn].To));
                    if (ee != 0 && Walls.TryResolve(ee, out int we)) Consider(ee, 0, DistPointSegment(pos, Walls.items[we].From, Walls.items[we].To), WallSpot(pos, Walls.items[we].From, Walls.items[we].To));
                    int b = buildingAt[c] - 1;
                    if (b >= 0 && Working(b)) Consider(Buildings.items[b].Id, 1, RectGap(pos, Buildings.items[b]), Buildings.items[b].Pos);
                    int bp = beltAt[c] - 1;
                    if (bp >= 0 && BeltPieces.IsAlive(bp)) Consider(BeltPieces.items[bp].Id, 2, DistPointSegment(pos, BeltPieces.items[bp].From, BeltPieces.items[bp].To), BeltPieces.items[bp].Pos);
                    int up = bridgeAt[c] - 1;
                    if (up >= 0 && BeltPieces.IsAlive(up)) Consider(BeltPieces.items[up].Id, 2, DistPointSegment(pos, BeltPieces.items[up].From, BeltPieces.items[up].To), BeltPieces.items[up].Pos);
                    int fk = forkAt[c] - 1;
                    if (fk >= 0 && Splitters.IsAlive(fk)) Consider(Splitters.items[fk].Id, 2, Vec2.Dist(pos, Splitters.items[fk].Pos), Splitters.items[fk].Pos);
                }
            return best;
        }

        /// <summary>
        /// May this enemy's melee hit land now? Its cooldown must be over; a kind with a wind-up then starts the swing (AttackWindup
        /// event) and lands it only when the wind-up has run out. Walking away cancels a swing (MoveEnemy).
        /// </summary>
        bool ReadyToStrike(int s, EnemyKind k, Vec2 target, EventBuffer events)
        {
            if (Enemies.attackCooldown[s] > 0) return false;
            if (LightFuse(s, k, events)) return false;   // rules 54: a kind with a blast lights its fuse instead of striking
            if (k.WindupSeconds <= 0) return true;
            if (Enemies.windup[s] <= 0)
            {
                Enemies.windup[s] = k.WindupSeconds;
                events.Add(CoreEvents.AttackWindup, Enemies.IdOf(s), Enemies.kind[s], (int)Math.Round(k.WindupSeconds * SimTime.TicksPerSecond), k.WindupSeconds, target);
                return false;
            }
            Enemies.windup[s] -= SimTime.Dt;
            if (Enemies.windup[s] > 0) return false;
            Enemies.windup[s] = 0;
            return true;
        }

        void HitBeltThing(int s, EnemyKind k, ref float hp, int id, Vec2 at, EventBuffer events)
        {
            Enemies.state[s] = (byte)EnemyState.Attacking;
            Enemies.targetId[s] = id;
            if (!MeleeReaches(k, new Vec2(Enemies.x[s], Enemies.y[s]), at)) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
            if (!ReadyToStrike(s, k, at, events)) return;
            float hit = StructureHit(s, k);
            hp -= hit;
            Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
            events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, Enemies.IdOf(s), hit, at);
        }

        /// <summary>Distance from a point to the edge of a building's footprint (0 inside).</summary>
        internal static float RectGap(Vec2 p, in Building b)
        {
            float dx = Math.Max(0f, Math.Abs(p.x - b.Pos.x) - b.Half), dy = Math.Max(0f, Math.Abs(p.y - b.Pos.y) - b.Half);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        internal static Vec2 ClosestOnSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSq;
            if (l2 < 1e-8f) return a;
            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2;
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return new Vec2(a.x + ab.x * t, a.y + ab.y * t);
        }

        /// <summary>Enemies push apart so a crowd spreads out instead of piling on one spot, each against every neighbour close enough to touch.</summary>
        public bool CrowdSpacing = true;
        /// <summary>Multiplies how far apart two enemies stand: 1 is body against body, more leaves a gap. Goes with the save: change it and a replay plays differently.</summary>
        public float CrowdSpacingScale = 1f;

        const int SpacingNeighbours = 24;
        const float MaxPushPerTick = 0.4f;
        const float SpacingSlop = 0.01f; // aims just past touching, so two bodies finish apart instead of closing on it for ever

        /// <summary>Does not give way in a shove: it cannot move, or it is hitting something. Whoever is walking steps round it.</summary>
        bool HoldsGround(int s, EnemyKind k) => k.Stationary || (Enemies.effects[s] & (byte)(Effects.Frozen | Effects.Stunned)) != 0 || Enemies.state[s] == (byte)EnemyState.Attacking;

        /// <summary>17 Nov, right of way: content's "rank" when given, else 2 a boss, 1 the front line (a shield), 0 the rest.</summary>
        static int RankOf(EnemyKind k) => k.Rank >= 0 ? k.Rank : k.Great ? 2 : k.ShieldArcDegrees > 0 ? 1 : 0;

        void SpaceOutEnemies()
        {
            var e = Enemies;
            float widest = 0;
            for (int i = 0; i < Tables.Enemies.Count; i++) widest = Math.Max(widest, Tables.Enemies[i].Radius);
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                var k = Tables.Enemies[e.kind[s]];
                if (k.Stationary || (e.effects[s] & (byte)(Effects.Frozen | Effects.Stunned)) != 0) continue;
                if (k.PileClimbs && Climbing(e.IdOf(s))) continue;   // rules 61: a climber is not jostled off its line
                var pos = new Vec2(e.x[s], e.y[s]);
                bool holds = HoldsGround(s, k);
                int n = enemyBuckets.QueryNear(pos, (k.Radius + widest) * CrowdSpacingScale, e.x, e.y, queryBuffer, SpacingNeighbours);
                float px = 0, py = 0;
                for (int i = 0; i < n; i++)
                {
                    int o = queryBuffer[i];
                    if (o == s || !e.IsAlive(o)) continue;
                    var ko = Tables.Enemies[e.kind[o]];
                    if (ko.Flies != k.Flies) continue; // flyers pass over walkers
                    float dx = pos.x - e.x[o], dy = pos.y - e.y[o];
                    float min = (k.Radius + ko.Radius) * CrowdSpacingScale;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= min * min) continue;
                    if (d2 < 1e-6f) { px += o < s ? 0.05f : -0.05f; continue; } // same spot: split by slot order
                    bool otherHolds = HoldsGround(o, ko);
                    // 17 Nov, rules 28 (his night 5: a big one held behind the small ones at his wall, another held by the pack where they come out): right of
                    // way. A higher rank never gives way to a lower one, holding ground or not; the lower one steps aside, all of the push its own.
                    int rankDiff = Rules >= RulesRightOfWay ? RankOf(k) - RankOf(ko) : 0;
                    if (rankDiff > 0) continue;
                    if (rankDiff == 0 && holds && !otherHolds) continue;        // the other one steps aside
                    bool big = Tramples(k), otherBig = Tramples(ko);
                    if (big && !otherBig) continue;                             // a trampler never gives way to the small ones (it always has a way)
                    float d = (float)Math.Sqrt(d2);
                    float push = (min + SpacingSlop - d) / d * (rankDiff < 0 || (otherHolds && !holds) || (otherBig && !big) ? 1f : 0.5f);
                    px += dx * push; py += dy * push;
                }
                float len2 = px * px + py * py;
                if (len2 < 1e-8f) continue;
                if (len2 > MaxPushPerTick * MaxPushPerTick) { float f = MaxPushPerTick / (float)Math.Sqrt(len2); px *= f; py *= f; }
                float nx = pos.x + px, ny = pos.y + py;
                if (!k.Flies)
                {
                    int c = Grid.CellOf(nx, ny);
                    if (Grid.SolidGround(c, lakesFrozen) && !SwimsIn(k, c)) continue;
                    if (!k.Climbs && Grid.CliffBetween(Grid.CellOf(pos), c)) continue;
                    if (!k.Ethereal && Grid.WallBetween(Grid.CellOf(pos), c) != 0) continue;
                    int bl = Grid.blocker[c];
                    if (bl != 0 && bl != GoalId && !k.Ethereal && bl != Grid.blocker[Grid.CellOf(pos)]) continue; // never pushed into a wall
                }
                if (!k.Flies && !k.Ethereal && Rules >= RulesWallStandOff) { var kept = KeepOffWalls(k, pos, new Vec2(nx, ny)); nx = kept.x; ny = kept.y; }
                e.x[s] = nx; e.y[s] = ny;
            }
        }

                /// <summary>How long a belt piece burns after a fire walker touches it.</summary>
        public float BeltBurnSeconds = 5f;

        void IgniteBelts(Vec2 pos, float reach, int enemyId, EventBuffer events)
        {
            // 14 Nov evening (the audit after FindSmash): only the belt tiles within reach, in slot order as the whole scan took them.
            foreach (int p in SlotsNear(pos, reach, buildings: false))
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                if (DistPointSegment(pos, piece.From, piece.To) > reach) continue;
                if (piece.BurnLeft <= 0) events.Add(CoreEvents.BeltIgnited, piece.Id, -1, enemyId, 0, pos);
                piece.BurnLeft = BeltBurnSeconds;
            }
        }

        /// <summary>The flow directions of the four cells around a spot, mixed by distance, so walkers curve instead of zigzag.</summary>
        Vec2 BlendedDirection(FlowField field, Vec2 pos, int ownCell)
        {
            float fx = (pos.x - Grid.Origin.x) / Grid.CellSize - 0.5f, fy = (pos.y - Grid.Origin.y) / Grid.CellSize - 0.5f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            float sx = 0, sy = 0;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    int cx = x0 + i, cy = y0 + j;
                    if (cx < 0 || cy < 0 || cx >= Grid.Width || cy >= Grid.Height) continue;
                    int c = cy * Grid.Width + cx;
                    byte d = field.dir[c];
                    if (d == FlowField.NoDirection) continue;
                    if (Grid.blocker[c] != 0 && Grid.blocker[c] != GoalId) continue;
                    float w = (i == 0 ? 1 - tx : tx) * (j == 0 ? 1 - ty : ty);
                    sx += FlowField.DirX[d] * w; sy += FlowField.DirY[d] * w;
                }
            var v = new Vec2(sx, sy);
            if (v.LengthSq < 1e-6f)
            {
                byte d = field.dir[ownCell];
                if (d == FlowField.NoDirection) return Vec2.Zero;
                return new Vec2(FlowField.DirX[d], FlowField.DirY[d]);
            }
            return v.Normalized;
        }

        int NearestUnit(Vec2 pos, float radius, EnemyKind by = null)
        {
            if (Units.Count == 0) return -1;
            int n = unitBuckets.Query(pos, radius, queryBuffer);
            int best = -1;
            float bestD = radius * radius;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!Units.IsAlive(s) || Units.hp[s] <= 0) continue;
                if (by != null && !MeleeReaches(by, pos, new Vec2(Units.x[s], Units.y[s]))) continue; // above or below a cliff: not in reach
                float d2 = Vec2.DistSq(pos, new Vec2(Units.x[s], Units.y[s]));
                if (d2 < bestD || (d2 == bestD && s < best)) { bestD = d2; best = s; }
            }
            return best;
        }

        bool ChaseAlive(int id) => id != 0 && ((Buildings.TryResolve(id, out int b) && !Buildings.items[b].Wrecked) || Units.TryResolve(id, out _));

        /// <summary>The id of the nearest thing of the hunted sort, or 0 (then it goes for the goal).</summary>
        /// <summary>
        /// 19 Nov, rules 53 (Yassine via design, "Spice" 3: bats as saboteurs): the working building, not a tower, that the fewest working towers
        /// able to shoot the sky have in reach; among the equally bare, the nearest. 0 when there is none.
        /// </summary>
        int LeastGuarded(Vec2 pos, float within)
        {
            int best = 0, bestCover = int.MaxValue;
            float bestD = float.MaxValue;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                var bk = Tables.Buildings[b.Kind];
                if (bk.Role == BuildingRole.Tower || b.Id == GoalId) continue;
                if (within < float.MaxValue && RectGap(pos, b) > within) continue;
                int cover = 0;
                for (int g = 0; g < Buildings.High && cover <= bestCover; g++)
                {
                    if (!Working(g)) continue;
                    ref readonly Building tb = ref Buildings.items[g];
                    var tk = Tables.Buildings[tb.Kind];
                    if (tk.Role != BuildingRole.Tower || !tk.HitsAir) continue;
                    if (RectGap(tb.Pos, b) <= TowerReach(tb)) cover++;
                }
                float d2 = Vec2.DistSq(pos, b.Pos);
                if (cover < bestCover || (cover == bestCover && d2 < bestD)) { best = b.Id; bestCover = cover; bestD = d2; }
            }
            return best;
        }

        int FindChase(EnemyTarget t, Vec2 pos, float within = float.MaxValue, EnemyKind by = null)
        {
            int best = 0;
            float bestD = float.MaxValue;
            // 11 Nov night, walking distance: one on foot that hits in melee picks the quarry nearest by its walk (WalkFill, ChaseSearch cells round),
            // so it never stands under a cliff swinging at the air. Past the search, only what is on its own floor, nearest in a straight line;
            // with none it takes the road (which knows the ramps). Shooters and flyers keep the straight line.
            bool byWalk = by != null && !by.Flies && !by.Ethereal && by.AttackRange <= MeleeRange;
            int here = Grid.CellOf(pos);
            byte floor = Grid.level[here];
            int stamp = byWalk ? WalkFill(by, here) : 0;
            float Score(Vec2 at)
            {
                float d2 = Vec2.DistSq(pos, at);
                if (!byWalk) return d2;
                int c = Grid.CellOf(at);
                int walk = WalkCells(stamp, c);
                if (walk >= 0) return walk;                                  // in cells: always below the fallback
                return Grid.level[c] == floor ? 1e7f + d2 : float.MaxValue;   // beyond the search: own floor only
            }
            if (t == EnemyTarget.Units)
            {
                for (int s = 0; s < Units.High; s++)
                {
                    if (!Units.IsAlive(s) || Units.hp[s] <= 0) continue;
                    float d2 = Score(new Vec2(Units.x[s], Units.y[s]));
                    if (d2 < bestD) { bestD = d2; best = Units.IdOf(s); }
                }
                return best;
            }
            if (t == EnemyTarget.LeastGuarded && Rules < RulesSaboteur) t = EnemyTarget.Extractors;   // before rules 53: the bat's old way
            if (t == EnemyTarget.LeastGuarded) return LeastGuarded(pos, within);
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (t == EnemyTarget.Extractors && Tables.Buildings[b.Kind].Role != BuildingRole.Extractor) continue;
                if (t == EnemyTarget.TowerOrRefiner && Tables.Buildings[b.Kind].Role != BuildingRole.Tower && Tables.Buildings[b.Kind].Role != BuildingRole.Refiner) continue;
                if (t == EnemyTarget.Refiners && Tables.Buildings[b.Kind].Role != BuildingRole.Refiner) continue;
                if (within < float.MaxValue && RectGap(pos, b) > within) continue;
                float d2 = Score(b.Pos);
                if (d2 < bestD) { bestD = d2; best = b.Id; }
            }
            return best;
        }

        const float MeleeRange = 1f;        // the kind's default reach; more is a ranged kind
        /// <summary>A unit whose reach is this or less fights hand to hand (a 1.5 m reach); more is a shooter.</summary>
        internal const float UnitMeleeRange = 3f;
        /// <summary>13 Nov: what a melee unit's reach adds for the two bodies touching (sizes near 0.9 m and 0.8 m, half each, and a little).</summary>
        internal const float MeleeBodies = 1f;
        /// <summary>How far an enemy's edge stays from a wall's line when it walks up to strike it: 0.15 m, 0.4 m from rules level 11 (14 Nov, HisBuilds 16: bodies drawn in the planks).</summary>
        float WallTouchMargin => Rules >= RulesWallStandOff ? WallStandOff : 0.15f;
        const float WallStandOff = 0.4f;
        /// <summary>How far a body nearer than the stand-off is eased out per step (1 m a second at 20 ticks).</summary>
        const float StandOffEase = 0.05f;
        /// <summary>Level 11, per wall slot: how many struck it last tick, and how many of those have struck again this tick (their places are kept for them).</summary>
        [SaveAdded(2)] int[] wallHeldLast, wallHeldSeen;
        /// <summary>What the look one tile ahead for a blocker adds from level 11: a body held 0.4 m off the line still sees the wall it faces, even walking at a slant.</summary>
        float AheadExtra => Rules >= RulesWallStandOff ? WallStandOff + 0.1f : 0f;

        /// <summary>
        /// Level 11: the wall that would hold this body back if it stepped this way now (it stands off the line, often a tile back from it, where
        /// the look at the next tile does not see the wall), else 0. Such a body strikes that wall: it is as near as it gets.
        /// </summary>
        int WallHolding(EnemyKind k, Vec2 pos, Vec2 dir, float step)
        {
            if (Rules < RulesWallStandOff || k.Flies || k.Ethereal) return 0;
            float len = Math.Max(step, 0.05f);
            var to = pos + dir * len;
            var kept = KeepOffWalls(k, pos, to, out int held);
            return held != 0 && Vec2.Dist(kept, to) >= len * 0.5f ? held : 0;   // walking into it, not along it
        }

        /// <summary>
        /// 14 Nov (Yassine, HisBuilds 16: "the wall should have a hit box"): from level 11 a move from a to b that would bring the body's edge nearer than
        /// WallStandOff to the line of a wall on an edge of b's tile keeps that distance from the line instead (it slides along the wall). A body already
        /// nearer is never pushed further in.
        /// </summary>
        Vec2 KeepOffWalls(EnemyKind k, Vec2 a, Vec2 b) => KeepOffWalls(k, a, b, out _);

        /// <param name="held">The wall that held the move back (its id), else 0.</param>
        Vec2 KeepOffWalls(EnemyKind k, Vec2 a, Vec2 b, out int held)
        {
            held = 0;
            int c0 = Grid.CellOf(b);
            float half = Grid.CellSize * 0.5f, need = k.Radius + WallStandOff;
            int reachCells = (int)Math.Ceiling(need / Grid.CellSize);   // a big body reaches a wall a tile or two beyond its own
            for (int side = 0; side < 4; side++)
            {
                int c = c0;
                for (int step = 0; step < reachCells && c >= 0; step++)
                {
                    int n = Neighbour(c, side);
                    if (n < 0) break;
                    int wall = Grid.WallBetween(c, n);
                    if (wall == 0) { c = n; continue; }
                    var centre = Grid.CellCentre(c);
                    bool alongY = side == 0 || side == 2;                                     // the wall runs east-west: keep off it in y
                    float line = alongY ? centre.y + (side == 0 ? half : -half) : centre.x + (side == 1 ? half : -half);
                    float sign = (side == 0 || side == 1) ? -1f : 1f;                          // the way away from the wall, back toward the body
                    float db = ((alongY ? b.y : b.x) - line) * sign, da = ((alongY ? a.y : a.x) - line) * sign;
                    if (db < need)
                    {
                        // Too near: coming nearer it stops where it was (held by the wall); already too near (it came round the wall's end and
                        // slides along it) it is eased out, 0.05 m a step, never pushed further in.
                        float keepD = Math.Max(db, Math.Min(need, Math.Max(da, 0f) + StandOffEase));
                        if (db < da) held = wall;
                        float keep = line + sign * keepD;
                        if (alongY) b = new Vec2(b.x, keep); else b = new Vec2(keep, b.y);
                    }
                    break;   // the nearest wall that way is the one that counts
                }
            }
            return b;
        }

        // ----- height (11 Nov night, DESIGN.md "height, one rule set") -----

        /// <summary>Do these two spots touch: the same floor, or both on a ramp (Grid.Joined)?</summary>
        internal bool Joined(Vec2 a, Vec2 b) => Grid.Joined(Grid.CellOf(a), Grid.CellOf(b));

        /// <summary>Rules 70: how much further this kind's blow lands than its body reaches (its club), 0 for most.</summary>
        float Club(EnemyKind k) => Rules >= RulesClub ? k.ClubReach : 0f;

        /// <summary>
        /// May this enemy's blow from "from" land on something at "to"? Flyers and ghosts change floor freely and reach anything; a ranged kind
        /// shoots across a cliff; everything else on foot only reaches what is on its own floor or with it on a ramp.
        /// </summary>
        internal bool MeleeReaches(EnemyKind k, Vec2 from, Vec2 to) => k.Flies || k.Ethereal || k.AttackRange > MeleeRange || Joined(from, to);

        /// <summary>A plain blow with no armour, kind or effect: what ForceHit lands on an enemy.</summary>
        static readonly ShotKind ForcedBlow = new ShotKind { Projectile = -1, DamageKind = DamageKind.Physical, ArmorPierce = true };

        /// <summary>
        /// 11 Nov night, for the parade check (a scene that walks every kind through get hit and die): a hit of this many points on anything with
        /// an id (an enemy, a unit, a building, a wall, a belt piece, a junction), through the normal path, so the same Hit event follows and a
        /// death is the normal death on the next step. kill: as many points as it has left (a sure death). False when the id is gone or has no health.
        /// </summary>
        public bool ForceHit(int id, float amount, bool kill, EventBuffer events)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindEnemy:
                    {
                        if (!Enemies.TryResolve(id, out int s) || Enemies.hp[s] <= 0) return false;
                        if (kill) { float left = Enemies.hp[s]; Enemies.hp[s] = 0; events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, left, new Vec2(Enemies.x[s], Enemies.y[s])); return true; }
                        hitSource = 0;
                        DamageEnemy(s, amount, ForcedBlow, events);
                        return true;
                    }
                case Ids.KindUnit:
                    {
                        if (!Units.TryResolve(id, out int s) || Units.hp[s] <= 0) return false;
                        float d = kill ? Units.hp[s] : amount;
                        Units.hp[s] -= d;
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, d, new Vec2(Units.x[s], Units.y[s]));
                        return true;
                    }
                case Ids.KindBuilding:
                    {
                        if (!Buildings.TryResolve(id, out int s) || Buildings.items[s].Wrecked) return false;
                        ref Building b = ref Buildings.items[s];
                        float d = kill ? b.Hp : amount;
                        HurtBuilding(ref b, d);
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, d, b.Pos);
                        return true;
                    }
                case Ids.KindWall:
                    {
                        if (!Walls.TryResolve(id, out int s)) return false;
                        ref Wall w = ref Walls.items[s];
                        float d = kill ? w.Hp : amount;
                        w.Hp -= d;
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, d, (w.From + w.To) * 0.5f);
                        return true;
                    }
                case Ids.KindBelt:
                    {
                        if (!BeltPieces.TryResolve(id, out int s)) return false;
                        ref BeltPiece p = ref BeltPieces.items[s];
                        float d = kill ? p.Hp : amount;
                        p.Hp -= d;
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, d, p.Pos);
                        return true;
                    }
                case Ids.KindSplitter:
                    {
                        if (!Splitters.TryResolve(id, out int s)) return false;
                        ref Splitter p = ref Splitters.items[s];
                        float d = kill ? p.Hp : amount;
                        p.Hp -= d;
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, d, p.Pos);
                        return true;
                    }
            }
            return false;
        }

        /// <summary>The floor rule for our side, in one place (11 Nov night): does a blow, a burst or a swing at "from" reach this enemy? One that flies or is a ghost always; one on foot on the same floor or a shared ramp. Every hit then lands through DamageEnemy, the one place for armour, resist, weakness, the rock rule and shields.</summary>
        bool OurBlowReaches(Vec2 from, int enemySlot)
        {
            var k = Tables.Enemies[Enemies.kind[enemySlot]];
            return k.Flies || k.Ethereal || Joined(from, new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]));
        }

        /// <summary>Where a wall piece stands for a blow from "from": just past its line on the far side (a wall on a cliff edge belongs to the floor beyond it).</summary>
        Vec2 WallSpot(Vec2 from, Vec2 a, Vec2 b)
        {
            var at = ClosestOnSegment(from, a, b);
            var d = at - from;
            return d.LengthSq < 1e-6f ? at : at + d.Normalized * 0.3f;
        }

        /// <summary>A spot near "want" on the same floor as "home": want itself when it is, else home (a child spawned beside its parent, a landing).</summary>
        Vec2 SameFloorSpot(Vec2 home, Vec2 want) => Joined(home, want) ? want : home;

        /// <summary>
        /// What an enemy's blow does to a building, a wall or a belt: damageToBuildings when the kind has it, else its damage, times tonight's strength.
        /// The one place every blow on a structure reads its number (11 Nov night).
        /// </summary>
        float StructureHit(int s, EnemyKind k) => EnemyDamage(s, k.DamageToBuildings >= 0 ? k.DamageToBuildings : k.Damage);

        /// <summary>
        /// The one damage function (11 Nov night, DESIGN.md "audit": one damage function every attack goes through). What an enemy's hit of this
        /// size does: times tonight's strength, then, on a unit, times what that unit takes of the damage kind. Every blow, arrow, charge, crush and
        /// breath an enemy deals reads its number here; which floor it may reach is MeleeReaches, the one floor rule.
        /// </summary>
        /// <summary>18 Nov: content's tuning knobs (limits.json enemyHpScale, enemyDamageScale), set by the game at start and resume, never saved; 0 means 1.</summary>
        [NotSaved] public float EnemyHpScale, EnemyDamageScale;

        internal float EnemyDamage(int s, float amount, int unitSlot = -1, DamageKind kind = DamageKind.Physical)
        {
            float d = amount * Enemies.strength[s] * FormMul(s, 1);   // 17: the day form hits a bit softer, a moon harder
            if (EnemyDamageScale > 0) d *= EnemyDamageScale;   // 18 Nov: a tuning knob from content (0, unset: 1)
            if (unitSlot >= 0) d *= Tables.Units[Units.kind[unitSlot]].DamageMultiplier[(int)kind];
            return d;
        }

        /// <summary>
        /// 14 Nov (Yassine: enemies queued behind the ones breaking a wall piece stood waiting): the spot in front of the nearest piece of the same
        /// wall within SidestepReach, on this enemy's side and floor, reachable in a straight line, with no other enemy's body on it and, by this
        /// tick's count, room for one more attacker. False when there is none.
        /// </summary>
        bool WallSpotWithRoom(int s, EnemyKind k, int wallSlot, out Vec2 spot)
        {
            spot = default;
            ref readonly Wall w = ref Walls.items[wallSlot];
            var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
            var mid = (w.From + w.To) * 0.5f;
            bool across = Math.Abs(w.To.x - w.From.x) > Math.Abs(w.To.y - w.From.y);   // the wall runs east west
            float side = across ? Math.Sign(pos.y - mid.y) : Math.Sign(pos.x - mid.x);
            if (side == 0) return false;
            var normal = across ? new Vec2(0, side) : new Vec2(side, 0);
            if (Vec2.Dist(pos, ClosestOnSegment(pos, w.From, w.To)) <= k.Radius + WallTouchMargin + 0.1f) return false;   // touching it: it hits it
            float bestD = float.MaxValue;
            bool found = false;
            // 14 Nov evening (the audit): only the wall pieces on the tile edges round this one, in slot order as the whole scan met them.
            foreach (int o in WallSlotsNear(mid, SidestepReach + 1f))
            {
                if (o == wallSlot || !Walls.IsAlive(o)) continue;
                ref readonly Wall a = ref Walls.items[o];
                if (a.Hp <= 0) continue;
                bool aAcross = Math.Abs(a.To.x - a.From.x) > Math.Abs(a.To.y - a.From.y);
                if (aAcross != across) continue;
                var am = (a.From + a.To) * 0.5f;
                if ((across ? Math.Abs(am.y - mid.y) : Math.Abs(am.x - mid.x)) > 0.01f) continue;   // the same line
                if ((across ? Math.Abs(am.x - mid.x) : Math.Abs(am.y - mid.y)) > SidestepReach) continue;
                int cap = Tables.Walls[a.Kind].MaxAttackersPerEdge;
                if (cap > 0 && a.AttackersTick == Tick && a.Attackers >= cap) continue;
                var at = am + normal * (k.Radius + WallTouchMargin + 0.3f);   // just short of it: its own walk takes it the last step and it strikes
                float d = Vec2.DistSq(pos, at);
                if (d >= bestD || !Joined(pos, at) || !LineWalkable(k, pos, at) || BodyOn(s, at, k.Radius)) continue;
                bestD = d; spot = at; found = true;
            }
            return found;
        }

        /// <summary>Another living enemy's body overlaps a circle of this radius here (from the tick's bucket grid, read at today's places).</summary>
        bool BodyOn(int self, Vec2 at, float radius)
        {
            var e = Enemies;
            int n = enemyBuckets.QueryNear(at, radius + 2f, e.x, e.y, bodyNear, bodyNear.Length);
            for (int i = 0; i < n; i++)
            {
                int o = bodyNear[i];
                if (o == self || !e.IsAlive(o)) continue;
                float r = radius + Tables.Enemies[e.kind[o]].Radius;
                if (Vec2.DistSq(new Vec2(e.x[o], e.y[o]), at) < r * r * 0.81f) return true;
            }
            return false;
        }

        [SaveAdded] readonly int[] bodyNear = new int[64];   // BodyOn's scratch: never read across ticks

        /// <summary>How far along a wall an enemy held up at one piece looks for another (world units); and how long it stands first.</summary>
        const float SidestepReach = 8f, WallQueueSeconds = 1.5f;

        /// <summary>One blow or arrow of this enemy on a wall of this kind; from rules 30 a shooter's arrow is scaled by the kind's ArrowTakes.</summary>
        float WallHit(int s, EnemyKind k, int wallKind)
        {
            float hit = StructureHit(s, k) * k.WallDamageScale;
            if (Rules >= RulesWallKindScale && k.WallKindScale != null && wallKind < k.WallKindScale.Length) hit *= k.WallKindScale[wallKind];   // 18 Nov: the ram carrier on stone
            if (Rules >= RulesMaterials && k.VsMaterial != null) hit *= k.VsMaterial[Tables.Walls[wallKind].Material];   // 19 Nov night: by what the wall is made of
            return Rules >= RulesShooterOrder && Shooter(k) && !k.Lobs(Rules) ? hit * Tables.Walls[wallKind].ArrowTakes : hit;   // rules 55: a lobbed rock is no arrow
        }

        /// <summary>
        /// 17 Nov, rules 31 (his abbey day attack, shooters hitting his mines over the ridge): a ground shooter's shot is stopped by rock and by a
        /// change of floor on its line (the ridge is a wall, as rules 20 made it for walkers). Melee, flyers and older rules: always clear.
        /// </summary>
        /// <summary>Rules 69: how many rock cells deep a cliff face may be for an arrow to go up over it.</summary>
        const int CliffFaceCells = 3;

        bool ShotClear(EnemyKind k, Vec2 a, Vec2 b)
        {
            if (Rules < RulesSoilHold || !Shooter(k)) return true;
            if (Rules >= RulesLobs && k.Lobs(Rules)) return true;   // 19 Nov night, rules 65 (his night 6: the lobbers stood mute behind a ridge): a lobbed rock flies over rock and cliffs
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            int prev = Grid.CellOf(a);
            bool wentDown = false;
            int rockRun = 0, last = prev;
            for (int i = 1; i <= steps; i++)
            {
                var p = a + (b - a) * (i / (float)steps);
                if (!Grid.InMap(p)) continue;
                int c = Grid.CellOf(p);
                if (c == prev || c == last) continue;
                last = c;
                // 19 Nov night, rules 69 (his night 6: archers stood under his tower plateau 3 m from the towers and never shot, while the towers
                // shot down at them): an arrow climbs onto higher ground toward its target, over the rock face of the cliff (up to CliffFaceCells of
                // rock that end on higher ground); rock on level ground, or a step down after a step up (a ridge), still stops it.
                if (Grid.terrain[c] == Grid.Mountain)
                {
                    if (Rules < RulesShootUp || ++rockRun > CliffFaceCells) return false;
                    continue;   // prev stays the last open cell before the rock
                }
                if (rockRun > 0 && Grid.level[c] <= Grid.level[prev]) return false;   // rock that leads nowhere higher: an outcrop
                rockRun = 0;
                if (Grid.level[c] != Grid.level[prev] && !(Rules >= RulesShootUp && Grid.level[c] > Grid.level[prev] && !wentDown)) return false;
                if (Grid.level[c] < Grid.level[prev]) wentDown = true;
                prev = c;
            }
            return true;
        }

        /// <summary>17 Nov, rules 30: a walker that shoots from range (not a ghost, not one that hits nothing).</summary>
        internal static bool Shooter(EnemyKind k) => k.AttackRange > MeleeRange && !k.Flies && !k.Ethereal && !k.AttacksNothing;

        /// <summary>17 Nov, rules 30: its hit on this thing is a hurt (above 0 and at least its kind's HurtFloor). Buildings and units: always.</summary>
        bool CanHurt(int s, EnemyKind k, int id)
        {
            if (Rules < RulesShooterOrder || Ids.Kind(id) != Ids.KindWall || !Walls.TryResolve(id, out int ws)) return true;
            // 19 Nov, rules 59 (world's scene: content's exploder has "damage": 0 and stood off a wooden wall, never lighting): its blast hurts.
            if (Rules >= RulesBlastHurts && k.BlastRadius > 0 && k.BlastWallDamage > 0) return true;
            float hit = WallHit(s, k, Walls.items[ws].Kind);
            return hit > 0 && hit >= k.HurtFloor;
        }

        /// <summary>
        /// 17 Nov, rules 30 (Yassine via design): a shooter's order. Traps took its fire arrow already (CatchFireArrow), units came first above;
        /// then a tower in range, then any other building in range, then a wooden wall or gate in range. Stone is shot only when it is the
        /// only thing in its way: with something better within twice its range it walks for a line on that instead. True: it acted.
        /// </summary>
        const float StuckLobSeconds = 2f, StuckLobMetres = 3f;

        /// <summary>Rules 74: a building or wall one that lobs may hit is within its reach (its stuck stretch included).</summary>
        bool LobHasMark(int s, EnemyKind k, Vec2 pos, float reach)
        {
            if (Enemies.stillFor[s] >= StuckLobSeconds || Enemies.state[s] == (byte)EnemyState.Attacking) reach += StuckLobMetres;
            for (int b = 0; b < Buildings.High; b++) if (Working(b) && RectGap(pos, Buildings.items[b]) <= reach) return true;
            for (int w = 0; w < Walls.High; w++) if (Walls.IsAlive(w) && Vec2.Dist(pos, ClosestOnSegment(pos, Walls.items[w].From, Walls.items[w].To)) <= reach && CanHurt(s, k, Walls.items[w].Id)) return true;
            return false;
        }

        bool ShooterPick(int s, EnemyKind k, Vec2 pos, float reach, float step, EventBuffer events)
        {
            // 19 Nov night, rules 74 (content's night 6: siege engines stood all night 0.7 m short of their reach, the ones behind blocked by the one in
            // front): a siege engine held still StuckLobSeconds, or already lobbing, reaches StuckLobMetres further.
            if (Rules >= RulesStuckLob && k.Lobs(Rules) && (Enemies.stillFor[s] >= StuckLobSeconds || Enemies.state[s] == (byte)EnemyState.Attacking)) reach += StuckLobMetres;
            int best = -1, bestRank = int.MaxValue; float bestGap = float.MaxValue;
            int near = -1; float nearD = float.MaxValue;
            bool prefers = Rules >= RulesWaveRows && k.Prefers != null && k.Prefers.Length > 0;
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Working(b)) continue;
                ref readonly Building bb = ref Buildings.items[b];
                float gap = RectGap(pos, bb);
                if (gap <= reach * 2f && gap < nearD) { nearD = gap; near = b; }
                if (gap > reach || !MeleeReaches(k, pos, bb.Pos) || !ShotClear(k, pos, bb.Pos)) continue;
                // A kind it prefers first (rules 52: the archers and the ballista, the only dome piercer), then a tower, then the rest.
                int rank = prefers && Array.IndexOf(k.Prefers, bb.Kind) >= 0 ? 0 : Tables.Buildings[bb.Kind].Role == BuildingRole.Tower ? 1 : 2;
                if (rank < bestRank || (rank == bestRank && gap < bestGap)) { best = b; bestRank = rank; bestGap = gap; }
            }
            if (best >= 0) { AttackBuilding(s, k, ref Buildings.items[best], events); return true; }
            // 19 Nov, rules 55 (the skeleton siege engine): a siege shooter, with nothing better in reach, lobs at the nearest wall or gate piece in
            // reach, stone and Ironbound too.
            if (k.Lobs(Rules))
            {
                int any = 0; float anyD = float.MaxValue;
                for (int w = 0; w < Walls.High; w++)
                {
                    if (!Walls.IsAlive(w) || Walls.items[w].Id == Enemies.ignoreUnit[s]) continue;
                    ref readonly Wall ww = ref Walls.items[w];
                    float d = Vec2.Dist(pos, ClosestOnSegment(pos, ww.From, ww.To));
                    if (d <= reach && d < anyD && ShotClear(k, pos, ClosestOnSegment(pos, ww.From, ww.To)) && CanHurt(s, k, ww.Id)) { anyD = d; any = ww.Id; }
                }
                if (any != 0) { AttackBlocker(s, k, any, events); return true; }
            }
            int wood = 0; float woodD = float.MaxValue;
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall ww = ref Walls.items[w];
                if (!Tables.Walls[ww.Kind].Burns || Walls.items[w].Id == Enemies.ignoreUnit[s]) continue;
                float d = Vec2.Dist(pos, ClosestOnSegment(pos, ww.From, ww.To));
                if (d <= reach && d < woodD && CanHurt(s, k, ww.Id)) { woodD = d; wood = ww.Id; }
            }
            if (wood != 0 && Rules < RulesShooterPath) { AttackBlocker(s, k, wood, events); return true; }   // rules 33: a wall only when it is on its road
            if (near < 0 || (Rules >= RulesSoilHold && !LineWalkable(k, pos, Buildings.items[near].Pos))) return false;   // rules 31: no straight walk to it: the road finds the line
            // Something better a little further: walk for a line on it (a stone wall right ahead is shot only if it holds it there).
            var to = Buildings.items[near].Pos;
            var dir = (to - pos).Normalized;
            int ahead = Grid.CellOf(pos + dir * (Grid.CellSize * 0.5f + k.Radius + AheadExtra));
            int bl = ThingAhead(k, Grid.CellOf(pos), ahead);
            if (bl != 0 && bl != GoalId) return false;   // walled off that way: its road decides
            MoveEnemy(s, k, pos, dir, step, events);
            // 19 Nov night, rules 65 (his night 6: ten siege engines and an archer stood all night in a rock corner, pushing at the rock toward a
            // building beyond it): a straight step that goes nowhere is no line; its road decides.
            if (Rules >= RulesLobs && Enemies.x[s] == pos.x && Enemies.y[s] == pos.y) return false;
            return true;
        }

        void AttackBlocker(int s, EnemyKind k, int blockerId, EventBuffer events)
        {
            if (k.AttacksNothing) return;
            if (Ids.Kind(blockerId) == Ids.KindWall)
            {
                if (!Walls.TryResolve(blockerId, out int ws)) return;
                if (!CanHurt(s, k, blockerId)) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; }   // rules 30: no hurt, no blow (the night cap lists it)
                {
                    var from = new Vec2(Enemies.x[s], Enemies.y[s]);
                    if (!MeleeReaches(k, from, WallSpot(from, Walls.items[ws].From, Walls.items[ws].To))) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
                }
                if (StartLeap(s, k, blockerId, events)) return; // a low wall: over it, not through it
                if (StartClimb(s, k, blockerId, events)) return; // rules 51: over the pile of its own kind
                if (PileJoin(s, k, blockerId, events)) return;   // rules 61: a spot in the rows at the wall
                ref Wall w = ref Walls.items[ws];
                // Melee only reaches what its body touches: it walks on up to the wall, and those behind the first line wait behind it.
                if (k.AttackRange <= MeleeRange)
                {
                    var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
                    var at = ClosestOnSegment(pos, w.From, w.To);
                    float gap = Vec2.Dist(pos, at) - k.Radius - WallTouchMargin - Club(k);   // rules 70: a club strikes from further off
                    if (gap > (Rules >= RulesWallStandOff ? 0.01f : 0f))   // level 11: held off the line by KeepOffWalls, a float hair short must not keep it walking
                    {
                        float pace = k.Speed * FormMul(s, 0) * ((Enemies.effects[s] & (byte)Effects.Slowed) != 0 ? Enemies.slowFactor[s] : 1f) * SimTime.Dt;
                        MoveEnemy(s, k, pos, (at - pos).Normalized, Math.Min(pace, gap), events);
                        if (Enemies.x[s] != pos.x || Enemies.y[s] != pos.y) return;
                        // Something solid holds it short of the wall: this is as near as it gets.
                    }
                }
                int cap = Tables.Walls[w.Kind].MaxAttackersPerEdge;
                if (cap > 0 && !(Rules >= RulesArcherWalls && k.AttackRange > MeleeRange))   // rules 21: one shooting from range needs no room on the edge
                {
                    bool keeps = Rules >= RulesWallStandOff;   // level 11: who holds a place keeps it; a newcomer takes only a free one
                    bool holder = keeps && Enemies.state[s] == (byte)EnemyState.Attacking && Enemies.targetId[s] == blockerId;
                    if (keeps && (wallHeldLast == null || wallHeldLast.Length < Walls.High)) { Array.Resize(ref wallHeldLast, Math.Max(64, Walls.High * 2)); Array.Resize(ref wallHeldSeen, wallHeldLast.Length); }
                    if (w.AttackersTick != Tick)
                    {
                        if (keeps) { wallHeldLast[ws] = w.AttackersTick == Tick - 1 ? w.Attackers : 0; wallHeldSeen[ws] = 0; }
                        w.AttackersTick = Tick; w.Attackers = 0;
                    }
                    int reserved = 0;
                    if (keeps) { if (holder) wallHeldSeen[ws]++; else reserved = Math.Max(0, wallHeldLast[ws] - wallHeldSeen[ws]); }
                    // 15 Nov: under 11 the first ones by slot took the places afresh each tick, so a late arrival with a lower slot displaced a holder
                    // and struck at once (four opening blows for two places; a capped piece fell 2 s sooner than under 10).
                    if (w.Attackers + reserved >= cap) // the first ones by slot hold the edge (from level 11: the ones already on it); the rest wait
                    {
                        if (Rules >= RulesWallQueue && WallSpotWithRoom(s, k, ws, out var room)) { Enemies.unstickX[s] = room.x; Enemies.unstickY[s] = room.y; Enemies.unstickLeft[s] = Vec2.Dist(new Vec2(Enemies.x[s], Enemies.y[s]), room) / Math.Max(0.1f, k.Speed) + 1f; }   // 14 Nov: next tick it walks to a piece with room
                        Enemies.state[s] = (byte)EnemyState.Idle;
                        Enemies.targetId[s] = 0;
                        Enemies.windup[s] = 0;
                        return;
                    }
                    w.Attackers++;
                }
                Enemies.state[s] = (byte)EnemyState.Attacking;
                Enemies.targetId[s] = blockerId;
                FaceEnemy(s, ClosestOnSegment(new Vec2(Enemies.x[s], Enemies.y[s]), w.From, w.To) - new Vec2(Enemies.x[s], Enemies.y[s]));
                if (Rules >= RulesShooterPath && k.FireArrowEverySeconds > 0 && Shooter(k) && Tables.Walls[w.Kind].Burns)
                {
                    // 18 Nov, rules 33 (his abbey run 00:59: 636 plain arrows on wood, no fire arrow): a wooden wall or gate takes the fire arrow,
                    // whole, and burns for one arrow's cycle at the same damage again; between arrows it waits, as at a building.
                    if (Enemies.fireArrowIn[s] > 0) return;
                    float fd = EnemyDamage(s, k.FireArrowDamage) * Tables.Walls[w.Kind].ArrowTakes;
                    var fm = (w.From + w.To) * 0.5f;
                    w.Hp -= fd;
                    w.BurnLeft = Math.Max(w.BurnLeft, k.FireArrowEverySeconds);
                    w.BurnDps = Math.Max(w.BurnDps, fd / k.FireArrowEverySeconds);
                    Enemies.fireArrowIn[s] = k.FireArrowEverySeconds;
                    events.Add(CoreEvents.FireArrow, Enemies.IdOf(s), Enemies.kind[s], blockerId, fd, fm);
                    events.Add(CoreEvents.EnemyStruck, Enemies.IdOf(s), Enemies.kind[s], blockerId, fd, fm);
                    events.Add(CoreEvents.Hit, blockerId, (int)DamageKind.Fire, Enemies.IdOf(s), fd, fm);
                    return;
                }
                if (ChargeInsteadOfBlow(s, k, ws, events)) return;   // rules 45: never a plain blow with the charge ready
                if (!ReadyToStrike(s, k, (w.From + w.To) * 0.5f, events)) return;
                // rules 68: a live one in the sling, aimed two tiles past the wall so it comes down beyond it
                { var me = new Vec2(Enemies.x[s], Enemies.y[s]); var on = ClosestOnSegment(me, w.From, w.To); if (TryThrow(s, k, on + (on - me).Normalized * (2f * Grid.CellSize), events)) return; }
                float wallHit = WallHit(s, k, w.Kind);
                w.Hp -= k.Great ? wallHit * Tables.Walls[w.Kind].GreatTakes : wallHit;   // 18 Nov: the wall kind's own share
                WideHit(k, ClosestOnSegment(new Vec2(Enemies.x[s], Enemies.y[s]), w.From, w.To), wallHit, blockerId);
                if (k.IgnitesOnTouch && Tables.Walls[w.Kind].Burns) { w.BurnLeft = Math.Max(w.BurnLeft, 5f); w.BurnDps = Math.Max(w.BurnDps, k.BurnPerSecondOnBuildings); }
                Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
                var mid = new Vec2((w.From.x + w.To.x) * 0.5f, (w.From.y + w.To.y) * 0.5f);
                if (Rules >= RulesArcherWalls && k.AttackRange > MeleeRange) events.Add(CoreEvents.EnemyShot, Enemies.IdOf(s), Enemies.kind[s], blockerId, wallHit, new Vec2(Enemies.x[s], Enemies.y[s]));   // its arrow, to be drawn
                events.Add(CoreEvents.Hit, blockerId, (int)DamageKind.Physical, Enemies.IdOf(s), wallHit, mid);
                events.Add(CoreEvents.EnemyStruck, Enemies.IdOf(s), Enemies.kind[s], blockerId, wallHit, mid);
            }
            else if (Ids.Kind(blockerId) == Ids.KindUnit)
            {
                if (!Units.TryResolve(blockerId, out int us)) return;
                if (!MeleeReaches(k, new Vec2(Enemies.x[s], Enemies.y[s]), new Vec2(Units.x[us], Units.y[us]))) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
                Enemies.state[s] = (byte)EnemyState.Attacking;
                Enemies.targetId[s] = blockerId;
                // Same rule as a unit in reach: three seconds on one it cannot hurt, and it walks through past it.
                if (Units.invulnerable[us] || k.Damage <= 0)
                {
                    Enemies.futile[s] += SimTime.Dt;
                    if (Enemies.futile[s] >= 3f) { Enemies.ignoreUnit[s] = blockerId; Enemies.futile[s] = 0; return; }
                }
                else Enemies.futile[s] = 0;
                FaceEnemy(s, new Vec2(Units.x[us] - Enemies.x[s], Units.y[us] - Enemies.y[s]));
                if (!ReadyToStrike(s, k, new Vec2(Units.x[us], Units.y[us]), events)) return;
                HurtUnitBy(s, k, us, events);
                Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
            }
            else if (Ids.Kind(blockerId) == Ids.KindBuilding)
            {
                if (!Buildings.TryResolve(blockerId, out int bs)) return;
                AttackBuilding(s, k, ref Buildings.items[bs], events);
            }
            else if (Ids.Kind(blockerId) == Ids.KindBelt)
            {
                if (!BeltPieces.TryResolve(blockerId, out int bp)) return;
                if (k.IgnitesOnTouch) IgniteBelts(BeltPieces.items[bp].Pos, 0f, Enemies.IdOf(s), events);
                HitBeltThing(s, k, ref BeltPieces.items[bp].Hp, blockerId, BeltPieces.items[bp].Pos, events);
            }
            else if (Ids.Kind(blockerId) == Ids.KindSplitter)
            {
                if (Splitters.TryResolve(blockerId, out int sp)) HitBeltThing(s, k, ref Splitters.items[sp].Hp, blockerId, Splitters.items[sp].Pos, events);
            }
        }

        /// <summary>
        /// An enemy's blow or arrow lands on a unit: its kind's damage times the night's strength, times what the unit takes of that damage kind
        /// (a ranged enemy shoots pierce, which heavy armour shrugs off; a blow is physical). A shot raises EnemyShot (Other the unit).
        /// </summary>
        void HurtUnitBy(int s, EnemyKind k, int us, EventBuffer events)
        {
            bool shot = k.AttackRange > MeleeRange;
            var kind = shot ? DamageKind.Pierce : DamageKind.Physical;
            float dmg = EnemyDamage(s, k.Damage, us, kind);
            var at = new Vec2(Units.x[us], Units.y[us]);
            if (shot) events.Add(CoreEvents.EnemyShot, Enemies.IdOf(s), Enemies.kind[s], Units.IdOf(us), dmg, new Vec2(Enemies.x[s], Enemies.y[s]));
            if (!Units.invulnerable[us]) Units.hp[us] -= dmg;
            events.Add(CoreEvents.Hit, Units.IdOf(us), (int)kind, Enemies.IdOf(s), dmg, at);
        }

        /// <summary>True while a drawn fire arrow is let go: AttackBuilding then fires at once, with no new draw or wind-up.</summary>
        bool loosing;

        internal void AttackBuilding(int s, EnemyKind k, ref Building b, EventBuffer events)
        {
            if (k.AttacksNothing || b.Wrecked) { Enemies.state[s] = (byte)EnemyState.Idle; return; }
            if (!loosing && !MeleeReaches(k, new Vec2(Enemies.x[s], Enemies.y[s]), b.Pos)) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
            if (Rules >= RulesOxBuildings && ChargeInsteadOfBuildingBlow(s, k, b, events)) return;   // rules 76: the ox charges a building it comes to strike
            Enemies.state[s] = (byte)EnemyState.Attacking;
            Enemies.targetId[s] = b.Id;
            FaceEnemy(s, new Vec2(b.Pos.x - Enemies.x[s], b.Pos.y - Enemies.y[s]));
            // The fire arrow (10 Nov): a building only ever takes its hard hit, once every FireArrowEverySeconds; it waits in between.
            if (k.FireArrowEverySeconds > 0 && Enemies.fireArrowIn[s] > 0) return;
            if (k.FireArrowEverySeconds > 0 && k.FireArrowDrawSeconds > 0 && !loosing)
            {
                // The draw first (11 Nov evening): the arrow flies when it ends, from the enemy step.
                if (Enemies.attackCooldown[s] > 0) return;
                Enemies.drawLeft[s] = k.FireArrowDrawSeconds;
                Enemies.drawTarget[s] = b.Id;
                Enemies.windup[s] = 0;
                events.Add(CoreEvents.FireArrowDraw, Enemies.IdOf(s), Enemies.kind[s], b.Id, k.FireArrowDrawSeconds, b.Pos);
                return;
            }
            if (!loosing && !ReadyToStrike(s, k, b.Pos, events)) return;
            if (TryThrow(s, k, b.Pos, events)) return;   // rules 68: a live one in the sling instead of its shot
            float dmg = k.FireArrowEverySeconds > 0 ? EnemyDamage(s, k.FireArrowDamage) : StructureHit(s, k);
            if (Rules >= RulesMaterials && k.VsMaterial != null) dmg *= k.VsMaterial[Math.Min(b.Material, (byte)2)];   // 19 Nov night: by what the building is made of
            if (k.FireArrowEverySeconds > 0)
            {
                Enemies.fireArrowIn[s] = loosing ? Math.Max(0f, k.FireArrowEverySeconds - k.FireArrowDrawSeconds) : k.FireArrowEverySeconds; // the draw is part of the cycle: one arrow every FireArrowEverySeconds still
                events.Add(CoreEvents.FireArrow, Enemies.IdOf(s), Enemies.kind[s], b.Id, dmg, b.Pos);
            }
            else if (k.AttackRange > MeleeRange) events.Add(CoreEvents.EnemyShot, Enemies.IdOf(s), Enemies.kind[s], b.Id, dmg, new Vec2(Enemies.x[s], Enemies.y[s])); // an archer's arrow, over any wall
            if (k.Shot != null && FireAtBuilding(k.Shot, dmg, Enemies.IdOf(s), new Vec2(Enemies.x[s], Enemies.y[s]), b.Id, b.Pos, events))
            {
                Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
                return; // the damage lands when the arrow does (StepProjectiles)
            }
            HurtBuilding(ref b, dmg, Enemies.kind[s]);
            var struck = ClosestOnRect(new Vec2(Enemies.x[s], Enemies.y[s]), b);
            events.Add(CoreEvents.EnemyStruck, Enemies.IdOf(s), Enemies.kind[s], b.Id, dmg, struck);   // 17 Nov (world): every blow, to be drawn
            WideHit(k, struck, dmg, b.Id);
            if (k.FreezesTowerSeconds > 0 && Tables.Buildings[b.Kind].Role == BuildingRole.Tower)
            {
                if (b.FrozenLeft <= 0) events.Add(CoreEvents.TowerFrozen, b.Id, b.Kind, Enemies.IdOf(s), k.FreezesTowerSeconds, b.Pos);
                b.FrozenLeft = Math.Max(b.FrozenLeft, k.FreezesTowerSeconds);
            }
            Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
        }

        // ----- projectiles -----

        /// <summary>An enemy's projectile at a building (the bone archer, 8 Nov): flies to its centre, the damage lands on arrival. False when the store is full.</summary>
        bool FireAtBuilding(ShotKind shot, float damage, int sourceId, Vec2 from, int buildingId, Vec2 at, EventBuffer events)
        {
            var ps = Projectiles;
            if (!ps.slots.TryAlloc(out int p, out _)) return false;
            RegisterShot(shot);
            events.Add(CoreEvents.ShotFired, sourceId, shot.Projectile, buildingId, 0, from);
            ps.kind[p] = shot.Projectile;
            ps.shot[p] = shot.Index;
            ps.x[p] = from.x; ps.y[p] = from.y;
            ps.startX[p] = from.x; ps.startY[p] = from.y; ps.age[p] = 0;
            var dir = (at - from).Normalized;
            ps.vx[p] = dir.x * shot.ProjectileSpeed; ps.vy[p] = dir.y * shot.ProjectileSpeed;
            ps.targetX[p] = at.x; ps.targetY[p] = at.y;
            ps.targetId[p] = buildingId;
            ps.sourceId[p] = sourceId;
            ps.damage[p] = damage;
            ps.hitsAir[p] = false;
            ps.pending[p] = 0;
            return true;
        }

        void StepProjectiles(EventBuffer events)
        {
            float dt = SimTime.Dt;
            var p = Projectiles;
            for (int s = 0; s < p.High; s++)
            {
                if (!p.IsAlive(s)) continue;
                var shot = shots[p.shot[s]];
                int target = -1;
                bool targetLives = Enemies.TryResolve(p.targetId[s], out int ts);
                // A thrown pot or rock (splash) lands where it was aimed (8 Nov evening, the slow rock): it never follows its target.
                if (targetLives && Enemies.hp[ts] > 0 && shot.Splash > 0) target = ts;
                else if (targetLives && Enemies.hp[ts] > 0)
                {
                    target = ts;
                    p.targetX[s] = Enemies.x[ts];
                    p.targetY[s] = Enemies.y[ts];
                }
                float dx = F32.Sub(p.targetX[s], p.x[s]), dy = F32.Sub(p.targetY[s], p.y[s]);
                float d = F32.Sqrt(F32.SumSquares(dx, dy));
                float step = F32.Mul(shot.ProjectileSpeed, dt);
                if (d <= step + 0.3f)
                {
                    // Arrived. A lost target (it died first) only matters for splash shots, which still burst on the spot.
                    var at = new Vec2(p.targetX[s], p.targetY[s]);
                    if (targetLives) Enemies.pending[ts] = Math.Max(0f, Enemies.pending[ts] - p.pending[s]); // no longer in flight
                    hitSource = p.sourceId[s];
                    if (Ids.Kind(p.targetId[s]) == Ids.KindBuilding)
                    {
                        // An enemy's arrow at a building: it lands on it if it still stands.
                        if (Buildings.TryResolve(p.targetId[s], out int hb) && Working(hb))
                            HurtBuilding(ref Buildings.items[hb], p.damage[s], Enemies.TryResolve(p.sourceId[s], out int es) ? Enemies.kind[es] : -1);
                    }
                    else if (target >= 0 || shot.Splash > 0) { Hooks.ShotLands(this, shot, at, p.sourceId[s], events); Land(shot, p.damage[s], target, at, p.hitsAir[s], events); }
                    // Where it came down, hit or miss, for scorch and rime marks.
                    events.Add(CoreEvents.ProjectileLanded, p.sourceId[s], shot.Projectile, (int)(shot.EffectSeconds * 1000), shot.Splash, at);
                    p.slots.Free(s);
                    continue;
                }
                p.age[s] += dt;
                p.vx[s] = F32.Mul(F32.Div(dx, d), shot.ProjectileSpeed);
                p.vy[s] = F32.Mul(F32.Div(dy, d), shot.ProjectileSpeed);
                p.x[s] = F32.MulAdd(F32.Div(dx, d), step, p.x[s]);
                p.y[s] = F32.MulAdd(F32.Div(dy, d), step, p.y[s]);
            }
        }

        // ----- walls burning -----

        void StepWalls()
        {
            float dt = SimTime.Dt;
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref Wall w = ref Walls.items[s];
                if (w.BurnLeft > 0) { w.BurnLeft -= dt; w.Hp -= w.BurnDps * Tables.Walls[w.Kind].BurnRate * dt; if (w.BurnLeft <= 0) w.BurnDps = 0; }   // 18 Nov: burnRate, the plank wall burns slower
            }
            StepBuildingFires();
            StepUnitFires();
        }

        // ----- day roamers -----

        /// <summary>How near a day roamer notices a unit (a special one too), a building or a belt and goes for it.</summary>
        public const float RoamSight = 8f;

        /// <summary>Is this point on dead soil (daylight spares an enemy there).</summary>
        /// <summary>
        /// 15 Nov, level 12 (his day 5: 1839 runners standing on the dead soil): at dawn, of the night's wave still alive on the dead soil, the first
        /// cap of each spawn point (the nearest one, by slot) wait there on a short leash until the dark and march first then; the rest burn as off it.
        /// The gathering by day is gone, so this is all that stands on the map by day besides the day roamers.
        /// </summary>
        public void ShelterAtDawn(List<Vec2> portals, int cap, EventBuffer events)
        {
            Releasing = false;
            if (portals.Count == 0) return;
            var kept = new int[portals.Count];
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0 || e.doomed[s] || e.tag[s] <= 0) continue;   // a wave's (a negative tag is spared by day anyway)
                var k = Tables.Enemies[e.kind[s]];
                if (k.Stationary) continue;
                var p = new Vec2(e.x[s], e.y[s]);
                if (!OnDeadSoil(p)) continue;                                                  // off it, daylight burns it as ever
                int near = 0;
                for (int r = 1; r < portals.Count; r++) if (Vec2.DistSq(p, portals[r]) < Vec2.DistSq(p, portals[near])) near = r;
                if (kept[near] < cap)
                {
                    kept[near]++;
                    e.homeX[s] = p.x; e.homeY[s] = p.y; e.homeR[s] = ShelterLeash; e.wanderIn[s] = 0;
                    e.gatherer[s] = true; e.releaseIn[s] = 0;
                }
                else
                {
                    e.doomed[s] = true;
                    e.doomLeft[s] = LightKillSeconds;
                    events.Add(CoreEvents.LightBurnStarted, e.IdOf(s), e.kind[s], 0, LightKillSeconds, p);
                }
            }
        }

        /// <summary>How far a sheltering leftover strays from where dawn found it.</summary>
        const float ShelterLeash = 6f;

        /// <summary>16 Nov, rules 17: tonight's form for every enemy at night (Forms.Night, FullMoon or BloodMoon), set by the game at the night's start.</summary>
        [SaveAdded(7)] public byte MoonTonight = Forms.Night;
        /// <summary>16 Nov: daylight still burns enemies in this game though the rules have day forms (a guided game: its scripted nights end on a dawn that clears them).</summary>
        [SaveAdded(8)] public bool DawnBurns;

        /// <summary>An enemy's form now: by day the day form, on its dead soil the night form; at night tonight's (a moon's on a moon night).</summary>
        public byte FormOf(int s)
        {
            if (!Daylight) return Rules >= RulesMoons ? MoonTonight : Forms.Night;
            return Rules >= RulesMoons && OnDeadSoil(new Vec2(Enemies.x[s], Enemies.y[s])) ? Forms.Night : Forms.Day;
        }

        /// <summary>The form's number for this enemy (0 speed, 1 damage, 2 hp, 3 size); 1 before rules 17.</summary>
        public float FormMul(int s, int what) => Rules < RulesMoons ? 1f : Tables.FormValue(FormOf(s), what);

        public bool OnDeadSoil(Vec2 p)
        {
            int c = Grid.CellOf(p);
            return c >= 0 && Grid.deadSoil[c];
        }

        /// <summary>Makes this enemy a day roamer (10 Nov): it stays within radius metres of home and goes for what comes close.</summary>
        public void SetHome(int id, Vec2 home, float radius)
        {
            if (!Enemies.TryResolve(id, out int s)) return;
            Enemies.homeX[s] = home.x; Enemies.homeY[s] = home.y; Enemies.homeR[s] = Math.Max(0.1f, radius); Enemies.wanderIn[s] = 0;
        }

        /// <summary>
        /// A day roamer: a unit (a special one too) within RoamSight and not far past its leash, it goes for (the fight itself is the plain unit-in-reach
        /// rule); else the nearest building, wall or belt within RoamSight, it walks up to and hits; else it strolls to a random point within its leash.
        /// </summary>
        void StepRoamer(int s, EnemyKind k, Vec2 pos, float reach, float step, EventBuffer events)
        {
            var e = Enemies;
            var home = new Vec2(e.homeX[s], e.homeY[s]);
            float leash = e.homeR[s];
            int u = NearestUnit(pos, RoamSight);
            if (u >= 0 && Vec2.Dist(home, new Vec2(Units.x[u], Units.y[u])) <= leash + RoamSight)
            {
                MoveEnemy(s, k, pos, (new Vec2(Units.x[u], Units.y[u]) - pos).Normalized, step, events);
                return;
            }
            int sid = k.AttacksNothing ? 0 : FindSmash(pos, RoamSight, k);
            if (sid != 0 && sid != GoalId)
            {
                Vec2 at;
                if (Buildings.TryResolve(sid, out int sb))
                {
                    ref Building tb = ref Buildings.items[sb];
                    at = tb.Pos;
                    if (RectGap(pos, tb) <= reach) { AttackBuilding(s, k, ref tb, events); return; }
                }
                else if (Walls.TryResolve(sid, out int ws))
                {
                    at = ClosestOnSegment(pos, Walls.items[ws].From, Walls.items[ws].To);
                    if (Vec2.Dist(pos, at) <= reach + 0.3f) { AttackBlocker(s, k, sid, events); return; }
                }
                else if (BeltPieces.TryResolve(sid, out int bp))
                {
                    ref BeltPiece tp = ref BeltPieces.items[bp];
                    at = ClosestOnSegment(pos, tp.From, tp.To);
                    if (Vec2.Dist(pos, at) <= reach + 0.3f) { HitBeltThing(s, k, ref tp.Hp, sid, at, events); return; }
                }
                else if (Splitters.TryResolve(sid, out int sp))
                {
                    ref Splitter ts = ref Splitters.items[sp];
                    at = ts.Pos;
                    if (Vec2.Dist(pos, at) <= reach + 0.3f) { HitBeltThing(s, k, ref ts.Hp, sid, at, events); return; }
                }
                else at = pos;
                if (Vec2.DistSq(at, pos) > 1e-4f) { MoveEnemy(s, k, pos, (at - pos).Normalized, step, events); return; }
            }
            // Nothing near: stroll. A new point every 8 s or on arrival; one it cannot reach is given up when the time runs out.
            e.wanderIn[s] -= SimTime.Dt;
            var to = new Vec2(e.wanderX[s], e.wanderY[s]);
            if (e.wanderIn[s] <= 0 || Vec2.Dist(pos, to) < 1f)
            {
                float a = Rng.Range(0f, 6.2831853f), r = leash * (float)Math.Sqrt(Rng.Range(0f, 1f));
                to = new Vec2(home.x + DetMath.Cos(a) * r, home.y + DetMath.Sin(a) * r);
                e.wanderX[s] = to.x; e.wanderY[s] = to.y; e.wanderIn[s] = 8f;
            }
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
            if (Vec2.Dist(pos, to) > 0.5f) MoveEnemy(s, k, pos, (to - pos).Normalized, step * 0.6f, events); // a stroll, not a march
        }

        // ----- the dead -----

        const int MaxCorpses = 256;
        readonly List<Corpse> corpses = new List<Corpse>(MaxCorpses);
        /// <summary>The bodies on the ground, oldest first (10 Nov): draw them; a necromancer stands them up.</summary>
        public IReadOnlyList<Corpse> Corpses => corpses;

        /// <summary>A plain enemy's body stays where it fell for CorpseSeconds; a boss, a flyer or one already raised once leaves none.</summary>
        void LeaveCorpse(int s)
        {
            var k = Tables.Enemies[Enemies.kind[s]];
            if (k.Great || k.Flies || Enemies.raised[s]) return;
            if (corpses.Count >= MaxCorpses) corpses.RemoveAt(0);
            corpses.Add(new Corpse { Kind = Enemies.kind[s], Pos = new Vec2(Enemies.x[s], Enemies.y[s]), SecondsLeft = EnemyKind.CorpseSeconds });
        }

        void AgeCorpses(float dt)
        {
            int keep = 0;
            for (int i = 0; i < corpses.Count; i++)
            {
                var c = corpses[i];
                c.SecondsLeft -= dt;
                if (c.SecondsLeft > 0) corpses[keep++] = c;
            }
            if (keep < corpses.Count) corpses.RemoveRange(keep, corpses.Count - keep);
        }

        /// <summary>
        /// The necromancer's call (10 Nov): every RaiseEverySeconds, each body within RaiseRadius stands up again as its own kind at full health of
        /// the night's strength, and the body is gone. EnemySpawned per raised one (Amount 1), then BossSpecial with the count.
        /// </summary>
        void Raise(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            e.raiseIn[s] -= SimTime.Dt;
            if (e.raiseIn[s] > 0) return;
            e.raiseIn[s] += k.RaiseEverySeconds;
            float r2 = k.RaiseRadius * k.RaiseRadius;
            int count = 0, keep = 0;
            for (int i = 0; i < corpses.Count; i++)
            {
                var c = corpses[i];
                if (Vec2.DistSq(c.Pos, pos) > r2 || !Joined(pos, c.Pos)) { corpses[keep++] = c; continue; } // 11 Nov night: an aura, its own floor only
                int child = SpawnEnemy(c.Kind, c.Pos, e.tag[s]);
                if (child == 0) { corpses[keep++] = c; Stats.SpawnsDelayed++; continue; }
                if (Enemies.TryResolve(child, out int cs)) e.raised[cs] = true;
                events.Add(CoreEvents.EnemySpawned, child, c.Kind, e.IdOf(s), 1f, c.Pos);
                count++;
            }
            if (keep < corpses.Count) corpses.RemoveRange(keep, corpses.Count - keep);
            if (count > 0) Hooks.Raised(this, s, count, k.RaiseRadius, pos, events);
        }

        /// <summary>
        /// The necromancer's summons (10 Nov): every SummonEverySeconds the next kind of its Summons list stands up beside it at the night's
        /// strength, once each, weakest first, then no more. EnemySpawned (Other the caller, Amount 2) then Summoned.
        /// </summary>
        void Summon(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            e.summonIn[s] -= SimTime.Dt;
            if (e.summonIn[s] > 0) return;
            int n = e.summonNext[s];
            float a = n * 2.4f;                                                  // each one on another side
            var at = SameFloorSpot(pos, pos + new Vec2(DetMath.Cos(a), DetMath.Sin(a)) * (k.Radius + 2f));
            int child = SpawnEnemy(k.Summons[n], at, e.tag[s]);
            if (child == 0) { e.summonIn[s] = 1f; Stats.SpawnsDelayed++; return; } // the store is full: try again in a second
            e.summonIn[s] += k.SummonEverySeconds;
            e.summonNext[s] = n + 1;
            e.nextSummon[s] = n + 1 < k.Summons.Length ? k.Summons[n + 1] : -1;
            if (e.nextSummon[s] < 0) e.summonIn[s] = 0;                          // the list is done: nothing more to count down
            if (Enemies.TryResolve(child, out int cs)) e.raised[cs] = true;      // no body to raise again
            events.Add(CoreEvents.EnemySpawned, child, k.Summons[n], e.IdOf(s), 2f, at);
            events.Add(CoreEvents.Summoned, e.IdOf(s), k.Summons[n], child, n + 1, at);
        }

        /// <summary>A living enemy whose kind holds the phase open (HoldsPhase).</summary>
        public bool PhaseHeld()
        {
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && e.hp[s] > 0 && Tables.Enemies[e.kind[s]].HoldsPhase) return true;
            return false;
        }

        void SweepDead(EventBuffer events)
        {
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] > 0) continue;
                Stats.EnemiesKilled++;
                bool blew = BlastOnDeath(s, events);   // rules 54: killed with its fuse burning, it blows up; blown up, it leaves no body
                events.Add(CoreEvents.Died, e.IdOf(s), e.kind[s], 1, 0, new Vec2(e.x[s], e.y[s]));
                if (!blew) LeaveCorpse(s);
                LeaveKin(s, events);
                OnEnemyDied?.Invoke(e.IdOf(s), e.kind[s], e.tag[s]);
                e.slots.Free(s);
            }
            var u = Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s) || u.hp[s] > 0) continue;
                if (!u.special[s]) Stats.UnitsLost++;
                events.Add(CoreEvents.Died, u.IdOf(s), u.kind[s], u.special[s] ? 3 : 2, 0, new Vec2(u.x[s], u.y[s])); // 3: a special unit (the game says more)
                u.slots.Free(s);
            }
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref Building b = ref Buildings.items[s];
                // At most one BuildingDamaged per building per second, carrying everything taken since the last one.
                if (b.PendingDamage > 0 && Tick - b.LastDamageEventTick >= SimTime.TicksPerSecond)
                {
                    events.Add(CoreEvents.BuildingDamaged, b.Id, b.Kind, 0, b.PendingDamage, b.Pos);
                    b.PendingDamage = 0;
                    b.LastDamageEventTick = Tick;
                }
                if (b.Hp > 0 || b.Protected) continue;
                WreckBuilding(s, events);
            }
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p) || BeltPieces.items[p].Hp > 0) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                events.Add(CoreEvents.BeltDestroyed, piece.Id, 0, piece.Bridge ? 1 : 0, 0, new Vec2((piece.From.x + piece.To.x) * 0.5f, (piece.From.y + piece.To.y) * 0.5f));
                beltGaps.Add(new BeltGap { From = piece.From, To = piece.To, Pos = piece.Pos, Out = piece.Out });
                FreeBeltTile(p, false, piece.Id, piece.Pos); // the items are lost
            }
            for (int p = 0; p < Splitters.High; p++)
            {
                if (!Splitters.IsAlive(p) || Splitters.items[p].Hp > 0) continue;
                events.Add(CoreEvents.BeltDestroyed, Splitters.items[p].Id, 1, 0, 0, Splitters.items[p].Pos);
                FreeForkTile(p);
            }
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref Wall w = ref Walls.items[s];
                if (WallsHold && !w.Rising) { w.Hp = w.MaxHp; w.BurnLeft = 0; w.BurnDps = 0; continue; }   // the Range: blows land, nothing falls
                if (w.Hp > 0) continue;
                Stats.WallsLost++;
                events.Add(CoreEvents.WallDestroyed, w.Id, w.Kind, w.BurnLeft > 0 ? 1 : 0, 0, new Vec2((w.From.x + w.To.x) * 0.5f, (w.From.y + w.To.y) * 0.5f));
                LeaveRuin(w);   // rules 40: a ruin stays on its edge, blocking nothing
                Walls.slots.Free(s);
                StructureChanged(fell: true);
            }
        }

        /// <summary>Called when an enemy dies: (id, kind, tag). Set once by the game layer at creation; must not allocate.</summary>
        public Action<int, int, int> OnEnemyDied;
    }
}
