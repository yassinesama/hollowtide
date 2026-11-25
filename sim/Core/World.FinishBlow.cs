#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// 25 Nov, rules 118 (the owner's: "it first finishes what it was doing", and only then turns to whoever is the closest): a kind whose row
    /// says "finishesBlow" does not leave a blow on a wall, building or belt
    /// for one of our units. Its blow is the wind-up and the recovery after it lands; once that is over it turns to the unit only when the unit
    /// is nearer than what it strikes (or, walking, than the thing it goes for).
    /// </summary>
    public sealed partial class World
    {
        /// <summary>This enemy leaves the unit it found (victim's slot, -1 none) alone this tick: it ends its blow first, or has something nearer.</summary>
        bool KeepsToItsBlow(int s, EnemyKind k, Vec2 pos, int victim)
        {
            if (victim < 0 || !k.FinishesBlow || Rules < RulesFinishBlow) return false;
            bool striking = Enemies.state[s] == (byte)EnemyState.Attacking && StructureGap(Enemies.targetId[s], pos, out _);
            if (striking && (Enemies.windup[s] > 0 || Enemies.attackCooldown[s] > 0)) return true;
            int mark = striking ? Enemies.targetId[s] : Enemies.smashId[s];
            return StructureGap(mark, pos, out float gap) && gap <= Vec2.Dist(pos, new Vec2(Units.x[victim], Units.y[victim]));
        }

        /// <summary>How far this spot is from a standing building, wall, belt or fork of ours; false when the id is none of them.</summary>
        bool StructureGap(int id, Vec2 pos, out float gap)
        {
            gap = 0f;
            if (id == 0) return false;
            if (Buildings.TryResolve(id, out int b)) { gap = RectGap(pos, Buildings.items[b]); return !Buildings.items[b].Wrecked; }
            if (Walls.TryResolve(id, out int w)) { gap = Vec2.Dist(pos, ClosestOnSegment(pos, Walls.items[w].From, Walls.items[w].To)); return Walls.items[w].Hp > 0; }
            if (BeltPieces.TryResolve(id, out int p)) { gap = Vec2.Dist(pos, ClosestOnSegment(pos, BeltPieces.items[p].From, BeltPieces.items[p].To)); return true; }
            if (!Splitters.TryResolve(id, out int f)) return false;
            gap = Vec2.Dist(pos, Splitters.items[f].Pos);
            return true;
        }
    }
}
