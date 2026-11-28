using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Towers, their ammunition, and what a shot does when it lands (splash, cone, pierce, shields, damage).
    public sealed partial class World
    {
        // ----- towers -----

        /// <summary>What a tower's damage is multiplied by where it stands on its upgrade ladder (1 as built).</summary>
        public float TowerDamageScale(in Building b) => TierOf(b, Tables.Buildings[b.Kind])?.DamageScale ?? 1f;
        /// <summary>What a building's pace is multiplied by where it stands on its upgrade ladder (1 as built): a tower's rate of fire, and from rules 125 how fast a giving building gives out (World.StepGiveOut).</summary>
        public float TowerRateScale(in Building b) => TierOf(b, Tables.Buildings[b.Kind])?.RateScale ?? 1f;
        /// <summary>What a giving building's pace (the unloader, a storehouse with a belt out) is multiplied by: its step's rateScale from rules 125, 1 before. Read by StepGiveOut and by the card's rated figure (State.Rated), so the card says what really moves.</summary>
        public float GiveRateScale(in Building b) => Rules >= RulesGiveRate ? TowerRateScale(b) : 1f;

        /// <summary>A tower's reach where it stands on its ladder (its step's rangeScale times the row's range), plus the reach every tower gets.</summary>
        public float TowerReach(in Building b)
        {
            var k = Tables.Buildings[b.Kind];
            return k.Range * (TierOf(b, k)?.RangeScale ?? 1f) + TowerRangeAdd;
        }

        void StepTowers(EventBuffer events)
        {
            float dt = SimTime.Dt;
            foreach (int s in ReadySlots())
            {
                ref Building b = ref Buildings.items[s];
                var k = Tables.Buildings[b.Kind];
                if (k.WallRepairPerSecond > 0 && !WallsShut) RepairWalls(b.Pos, k.Range, k.WallRepairPerSecond / WorkSlow * dt, b.Id, k.WallRepairPerSecond / WorkSlow, events);   // rules 101: slower at night
                if (k.Role != BuildingRole.Tower) continue;
                TrackFed(ref b, k);
                if (b.FrozenLeft > 0) { b.FrozenLeft -= dt; b.Stall = StallReason.Frozen; b.HoldFire = HoldFire.None; continue; }
                b.Stall = BestAmmo(b, k) < 0 ? StallReason.NoInput : StallReason.None; Intercept(ref b, k, events);   // rules 134: a stone or meteor in the air, whatever its reload (World.Intercepts.cs)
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
                SpendCharge(ref b, k, ammo);
                float damage = TowerShotDamage(b, shot);   // 17 Nov: its ladder step; 18 Nov: its family's boosts; 26 Nov: one reader with the card (World.TowerPace.cs)
                Fire(shot, damage, b.Id, b.Pos, target, k.HitsAir, range, events);
                CountRate(ref b, 2, -1, 1);
                if (!k.HitsGround)
                    for (int extra = 1; extra < AirShotsPerShot; extra++)
                    {
                        // A second bolt at the next flyer in reach (or the same one).
                        int next = FindFocused(b.FocusFirst, b.Pos, range, k.MinRange, k.HitsAir, b.Rule, s, true, k.HitsGround, k.HitsWaterOnly);
                        Fire(shot, damage, b.Id, b.Pos, next >= 0 ? next : target, k.HitsAir, range, events);
                    }
                b.Cooldown += TowerReloadSeconds(b, shot);
                b.ReloadSeconds = b.Cooldown;
            }
        }

        /// <summary>
        /// 17 Nov (the volley tower): of the enemies it could aim at and hurt, past its least range, the one with the most such others within the
        /// splash of the ammo it would use (ties: the lower id). -1: none.
        /// </summary>
        int Densest(ref Building b, BuildingKind k, float range)
        {
            int n = enemyBuckets.Query(b.Pos, SearchReach(b, range), queryBuffer);
            if (n == 0) return -1;
            var near = densestScratch ??= new List<int>();
            near.Clear();
            float r2 = range * range, min2 = k.MinRange * k.MinRange;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!TowerSees(b, k, s, out float d2) || !InTowerReach(b, range, s, d2) || d2 < min2 || !CanHurt(b, Enemies.kind[s])) continue;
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

        /// <summary>A tower of kind k could aim at this enemy (standing, air or ground or water as it hits); d2 is the square of its distance.</summary>
        bool TowerSees(in Building b, BuildingKind k, int s, out float d2)
        {
            float dx = Enemies.x[s] - b.Pos.x, dy = Enemies.y[s] - b.Pos.y;
            d2 = dx * dx + dy * dy;
            return StandingEnemy(s, out var ek) && AimsAt(k, ek, s);
        }

        /// <summary>
        /// Why a tower with ammo found no target (11 Nov evening): of the enemies in its range it could aim at (air, ground, water as its kind allows),
        /// one it could hurt inside its minimum range gives TooClose; otherwise any it cannot hurt gives OnlyImmune; none at all gives None.
        /// </summary>
        HoldFire WhyHold(int towerSlot, BuildingKind k, float range)
        {
            ref Building b = ref Buildings.items[towerSlot];
            int n = enemyBuckets.Query(b.Pos, SearchReach(b, range), queryBuffer);
            float min2 = k.MinRange * k.MinRange;
            bool immune = false;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!TowerSees(b, k, s, out float d2) || !InTowerReach(b, range, s, d2)) continue;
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
            if (!InTowerReach(b, range, es, d2) || d2 < k.MinRange * k.MinRange || !CanHurt(b, Enemies.kind[es])) return -1;
            return es;
        }

        /// <summary>
        /// Keeps ten one second buckets per tower: shots delivered (items times ShotsPerItem) against shots it could have fired while it had room.
        /// FedPercent is their ratio over the last ten seconds: 100 means the belt keeps up with full fire (or the hopper stayed full), 0 means starving.
        /// </summary>
        void TrackFed(ref Building b, BuildingKind k)
        {
            float sps = 0;
            var feed = b.Ammo >= 0 ? k.FeedByItem[b.Ammo] : null;
            if (feed == null) for (int i = 0; i < k.FeedByItem.Length && feed == null; i++) feed = k.FeedByItem[i];
            if (feed != null) sps = b.RateScale / TowerReloadSeconds(b, feed);   // 26 Nov: the pace the shot itself keeps (step, techs; World.TowerPace.cs)
            int bucket = (Tick / SimTime.TicksPerSecond) % FedBuckets;
            if (Tick % SimTime.TicksPerSecond == 0) { b.FedDelivered[bucket] = 0; b.FedPossible[bucket] = 0; }
            b.FedDelivered[bucket] += b.ArrivedThisTick;
            b.ArrivedThisTick = 0;
            // A full hopper asks for nothing, so time spent full does not count against the belt.
            int fedItem = b.Ammo >= 0 ? b.Ammo : (k.FeedPriority.Length > 0 ? k.FeedPriority[0] : -1);
            // A store counts as full when one more item would not fit.
            bool full = fedItem >= 0 && (k.FeedByItem[fedItem] != null && k.FeedByItem[fedItem].StoreMax > 0
                ? b.Shots[fedItem] + k.FeedByItem[fedItem].ShotsPerItem > StoreOf(b, k, fedItem)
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
        float ExpectedDamage(ShotKind s, EnemyKind e, int rules)
        {
            float mult = Mult(e, s, rules);
            float d = s.Damage * mult;
            d = AfterArmor(d, s, e.Armor);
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
            if (rules >= RulesNewMonsters && e.PassesThrough(s.DamageKind)) return 0f; if (rules < RulesVsAll) return e.DamageMultiplier[(int)s.DamageKind];   // rules 133: hurtOnlyBy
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
            float aim = DetMath.Degrees(tp.y - from.y, tp.x - from.x);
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
            float walk = WalkSpeed(s);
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
            amount = AfterArmor(amount, shot, k.Armor);
            return amount;
        }

        internal void ConeHit(ShotKind shot, float damage, Vec2 from, Vec2 toward, float range, bool hitsAir, EventBuffer events)
        {
            var aim = (toward - from).Normalized;
            float cosHalf = DetMath.Cos(shot.ConeDegrees * 0.5f * 3.14159265f / 180f);
            int n = enemyBuckets.Query(from, range, queryBuffer);
            float r2 = range * range;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!Hittable(s, hitsAir)) continue;
                float dx = Enemies.x[s] - from.x, dy = Enemies.y[s] - from.y;
                float d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;
                float d = (float)Math.Sqrt(d2);
                if (d > 0.01f && (dx * aim.x + dy * aim.y) / d < cosHalf) continue;
                if ((shot.Swing || HeightAround) && !Reaches(from, s, ReachWay.Floor)) continue; // 11 Nov night: a blade stays on its floor; rules 124: a flame cone too
                var k = Tables.Enemies[Enemies.kind[s]];
                bool shielded = shot.Swing && Shielded(s, k, shot.DamageKind);
                DamageEnemy(s, damage, shot, events);
                if (shot.Swing && !shielded && !GoesThrough(k, shot.DamageKind)) Stagger(s, events);   // FTT-237: a blade through a wraith does nothing to it
            }
        }

        /// <summary>Rules 133 (the wraith's hurtOnlyBy): a hit of this kind passes through this enemy, no hurt and no effect.</summary>
        bool GoesThrough(EnemyKind k, DamageKind kind) => Rules >= RulesNewMonsters && k.PassesThrough(kind);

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
                    if (!Hittable(s, hitsAir)) continue;
                    if (shot.Skims && !InWater(s)) continue; // a skimming barrel bursts on the water: only swimmers in it
                    if (!Reaches(at, s, ReachWay.Floor)) continue; // 11 Nov night: the burst stays on the floor it lands on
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
                    if (!Hittable(s, hitsAir)) continue;
                    if (AlreadyHit(s, hits)) continue;
                    float d2 = Vec2.DistSq(p, new Vec2(Enemies.x[s], Enemies.y[s]));
                    if (d2 < bestD || (d2 == bestD && best >= 0 && s < best)) { bestD = d2; best = s; }
                }
                if (best < 0) break;
                chainHit[hits++] = best;
                DamageEnemy(best, damage, shot, events);
                from = best;
            }
        }

        // how far behind and how wide a bolt goes on is its shot's PierceReach and PierceWidth (the feed's row)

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
                int n = enemyBuckets.Query(at, shot.PierceReach + shot.PierceWidth, queryBuffer);
                int best = -1;
                float bestAlong = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    int s = queryBuffer[i];
                    if (!StandingEnemy(s, out var ek)) continue;
                    if ((ek.Flies || Aloft(s)) != flyer || (flyer && !hitsAir)) continue;
                    if (AlreadyHit(s, hits)) continue;
                    float dx = Enemies.x[s] - at.x, dy = Enemies.y[s] - at.y;
                    float along = dx * dir.x + dy * dir.y, side = Math.Abs(dx * dir.y - dy * dir.x);
                    if (along < 0 || along > shot.PierceReach || side > shot.PierceWidth + ek.Radius) continue;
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

        // a rock never does less than its shot's FullUpToFloor to a big one (the rock rule's floor, the feed's "fullUpToFloor")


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
            float mult = Rules >= RulesVs ? (shot.Vs != null && k.Class >= 0 && k.Class < shot.Vs.Length ? shot.Vs[k.Class] : 1f) : k.DamageMultiplier[(int)shot.DamageKind]; bool passes = GoesThrough(k, shot.DamageKind); if (passes) mult = 0f;   // rules 133: it goes through
            // A rock (Yassine, 8 Nov evening): full damage up to FullUpToHp of max health, above that scaled by FullUpToHp over it, never under 4.
            if (shot.FullUpToHp > 0 && Enemies.maxHp[s] > shot.FullUpToHp) damage = Math.Max(Math.Min(damage, shot.FullUpToFloor), damage * shot.FullUpToHp / Enemies.maxHp[s]);
            float amount = damage * mult;
            amount = AfterArmor(amount, shot, k.Armor);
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
            else amount *= Takes(k, hitSource);   // rules 98: its share from this source
            if (!EnemiesImmortal) Enemies.hp[s] -= amount;
            var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
            events.Add(CoreEvents.Hit, Enemies.IdOf(s), (int)shot.DamageKind, hitSource, amount, pos); // Other: who shot (11 Nov, for the bench's kill count)
            if (amount <= 0f && damage > 0f) events.Add(passes ? CoreEvents.PassedThrough : CoreEvents.Bounced,Enemies.IdOf(s), shot.Projectile, hitSource, 0, pos); // the tink: immune or armoured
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
                case OnHit.Stun: Stun(s, sec, shot); break;   // rules 134: never a great enemy; 136: lightning shocks (World.Shock.cs)
            }
            return amount;
        }

        /// <summary>Fills a tower with its plainest ammo, this share of its store; a maker or barracks with this share of what its recipes need. Anything else is left as it is.</summary>
        public void FillTower(int id, float share)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            var k = Tables.Buildings[b.Kind];
            share = Math.Max(0f, Math.Min(1f, share));
            if ((k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Barracks) && k.Recipes != null)
            {
                // A maker or barracks (9 Nov): each item its open recipes use, share times what they need of it together, up to its input cap.
                // At 1.0 each recipe can run once, one after the other (an item two recipes use gets both amounts).
                for (int item = 0; item < b.Stock.Length; item++)
                {
                    int need = 0;
                    for (int r = 0; r < k.Recipes.Length; r++)
                    {
                        var rec = k.Recipes[r];
                        if (!RecipeOpen(rec)) continue;
                        for (int i = 0; i < rec.In.Length; i++) if (rec.In[i] == item) need += rec.InCount[i];
                    }
                    int put = Math.Min(k.InputCap, (int)Math.Round(need * share)) - b.Stock[item];
                    if (put <= 0) continue;
                    b.Stock[item] += put; b.StockTotal += put;
                }
                return;
            }
            if (k.Role != BuildingRole.Tower) return;
            for (int i = k.FeedPriority.Length - 1; i >= 0; i--)
            {
                int item = k.FeedPriority[i];
                if (item < 0 || k.FeedByItem[item] == null) continue;
                var feed = k.FeedByItem[item];
                if (feed.StoreMax > 0) b.Shots[item] = (int)Math.Round(StoreOf(b, k, item) * share);
                else { b.Stock[item] = (int)Math.Round(k.HopperMax * share); b.StockTotal += b.Stock[item]; }
                return;
            }
        }
    }
}
