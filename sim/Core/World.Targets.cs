#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Picking a target: what a tower or a unit shoots at, by its rule and its "Focus first" choice.
    public sealed partial class World
    {
        /// <summary>20 Nov: an enemy alive with hit points left, and up in the air only when the shot hits air (the checks every shot made again).</summary>
        bool Hittable(int s, bool hitsAir) => StandingEnemy(s, out var ek) && (hitsAir || !(ek.Flies || Aloft(s)));

        /// <summary>20 Nov: a tower of kind k can aim at this enemy of kind ek: air or ground as it hits, in the water when it hits only there.</summary>
        bool AimsAt(BuildingKind k, EnemyKind ek, int s) => (ek.Flies || Aloft(s) ? k.HitsAir : k.HitsGround) && (!k.HitsWaterOnly || InWater(s));

        /// <summary>20 Nov: this enemy is among the first hits of the chain or pierce under way (chainHit).</summary>
        bool AlreadyHit(int s, int hits)
        {
            for (int h = 0; h < hits; h++) if (chainHit[h] == s) return true;
            return false;
        }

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

        /// <summary>23 Nov, rules 110: set while the unit the player steers picks by the default rule; "closest to the goal" is then the straight line to the goal, not the road left.</summary>
        bool goalByLine;
        /// <summary>23 Nov, rules 113: set while one of our units picks: the projectile with a flight its shot flies (-1: none); a target its flight would not reach over the ground is skipped.</summary>
        int unitFlight = -1;

        /// <summary>One of our units' hit lands on this enemy: a blow (a reach of UnitMeleeRange or less) never across a cliff on one on foot (11 Nov night); from rules 113 an arrow only on a flight over the ground.</summary>
        bool UnitReaches(Vec2 pos, float range, int s) => (range > UnitMeleeRange || Reaches(pos, s, ReachWay.Floor)) && (unitFlight < 0 || Reaches(pos, s, ReachWay.Flight, Tables.UnitShotFromMetres, unitFlight));

        /// <summary>The flight of this unit's shot, from rules 113 (-1: none).</summary>
        int UnitFlightOf(int s) => Rules >= RulesAllArrowsFly && Units.shot[s] >= 0 && Units.shot[s] < shots.Count && Tables.HasFlight(shots[Units.shot[s]].Projectile) ? shots[Units.shot[s]].Projectile : -1;

        /// <summary>FindFocused for one of the player's own units: what its shots can hurt first.</summary>
        int FindForUnit(int s, Vec2 pos, float range)
        {
            var u = Units;
            aimKind = u.shot[s] >= 0 && u.shot[s] < shots.Count ? (int)shots[u.shot[s]].DamageKind : -1;
            goalByLine = u.special[s] && Rules >= RulesSteeredGoalFirst;
            unitFlight = UnitFlightOf(s);
            try { return FindFocused(u.focusFirst[s], pos, range, 0f, u.hitsAir[s], (TargetRule)u.rule[s], -1, false); }
            finally { aimKind = -1; goalByLine = false; unitFlight = -1; }
        }

        /// <summary>The same as FindTarget for a unit in this slot (the auto aim of a unit that follows).</summary>
        public int FindTargetForUnit(int unitSlot, Vec2 pos, float range, TargetRule rule)
        {
            aimKind = Units.shot[unitSlot] >= 0 && Units.shot[unitSlot] < shots.Count ? (int)shots[Units.shot[unitSlot]].DamageKind : -1;
            unitFlight = UnitFlightOf(unitSlot);
            try { return FindTarget(pos, range, 0f, Units.hitsAir[unitSlot], rule); }
            finally { aimKind = -1; unitFlight = -1; }
        }

        /// <summary>The same for a tower; for the tower in this building slot, only enemies its held ammo can hurt (towerSlot -1: any).</summary>
        int FindTarget(Vec2 pos, float range, float minRange, bool hitsAir, TargetRule rule, int towerSlot, bool tower = true, bool hitsGround = true, bool waterOnly = false)
        {
            bool sight = tower && towerSlot >= 0 && Rules >= RulesTowerSight;   // rules 95: walls in the way, high ground's reach
            int n = enemyBuckets.Query(pos, sight ? SearchReach(Buildings.items[towerSlot], range) : range, queryBuffer);
            float r2 = range * range, min2 = minRange * minRange;
            int best = -1, spare = -1, bestTier = 0, spareTier = 0;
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
                if (sight ? !InTowerReach(Buildings.items[towerSlot], range, s, d2) : d2 > r2) continue;
                if (d2 < min2) continue;
                if (towerSlot >= 0 && !CanHurt(Buildings.items[towerSlot], Enemies.kind[s])) continue;
                if (towerSlot >= 0 && tower && Hooks.TowerSkips(this, s, towerSlot)) continue;   // rules 90: what its shot would do nothing to, it does not aim at
                // our units: UnitReaches (a blow not across a cliff, an arrow not through the ground)
                if (!tower && !UnitReaches(pos, range, s)) continue;
                if (focusFilter != FocusNone && (!FocusMatches(focusFilter, Enemies.kind[s]) || (!tower && k.OnlyTowersHurt))) continue;
                float score;
                switch (rule)
                {
                    case TargetRule.Strongest: score = -Enemies.hp[s]; break;
                    case TargetRule.Weakest: score = Enemies.hp[s]; break;
                    case TargetRule.Nearest: score = d2; break;
                    case TargetRule.FlyersFirst: score = Math.Min(Enemies.goalDistance[s], 1e9f) - (k.Flies ? 2e9f : 0f); break; // any flyer before the rest (goalDistance is huge for one with no road)
                    default: score = goalByLine ? Vec2.DistSq(new Vec2(Enemies.x[s], Enemies.y[s]), GoalPos) : Enemies.goalDistance[s]; break;
                }
                // 11 Nov: a tower whose shots hit one that holds the night twice as hard or more (the light tower and the necromancer) takes him first, whatever its rule.
                // 11 Nov evening: then whatever is attacking it (the archer counter), unless the player set it a focus.
                // 23 Nov, rules 106 (the live necromancer stands back throwing meteors, no road, so its score is the float's top and taking 1e30 off
                // left it there: the tower shot the crowd): these come first by a rank compared before the score, not by a sum.
                int tier = 2;
                if (towerSlot >= 0 && k.HoldsPhase && HitsDoubly(Buildings.items[towerSlot], k)) { if (Rules >= RulesTargetRank) tier = 0; else score -= 1e30f; }
                else if (towerSlot >= 0 && !focusSet && Enemies.targetId[s] == Buildings.items[towerSlot].Id && (Enemies.state[s] == (byte)EnemyState.Attacking || Enemies.drawLeft[s] > 0)) { if (Rules >= RulesTargetRank) tier = 1; else score -= 1e29f; }
                int id = Enemies.IdOf(s);
                if (!tower && (k.OnlyTowersHurt || (aimKind >= 0 && Rules >= RulesAimHurtable && Rules < RulesVsAll && k.DamageMultiplier[aimKind] <= 0f)))   // rules 60: no class is immune
                {
                    // Its shots would do nothing: kept only for when nothing else is in range.
                    if (spare < 0 || Before(tier, score, id, spareTier, spareScore, spareId)) { spare = s; spareScore = score; spareId = id; spareTier = tier; }
                    continue;
                }
                // Lower score wins; ties go to the lower id so the choice never depends on bucket order.
                if (best < 0 || Before(tier, score, id, bestTier, bestScore, bestId)) { best = s; bestScore = score; bestId = id; bestTier = tier; }
            }
            return best >= 0 ? best : spare;
        }

        /// <summary>A target pick: the lower rank first (rules 106), then the lower score, then the lower id.</summary>
        static bool Before(int tier, float score, int id, int otherTier, float otherScore, int otherId)
            => tier != otherTier ? tier < otherTier : score != otherScore ? score < otherScore : id < otherId;
    }
}
