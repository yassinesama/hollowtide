#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// 24 Nov, rules 117 (his words: "Once the wall is broke enough for giant to pass, monster shouldn't focus at all on walls that don't block
    /// them and go to the next"; the exploders blew up at walls already opened): one rule for every monster that hits walls. A wall piece is a
    /// target only when it stands on that monster's own road. Every road takes an open way before it crosses a wall, up to the runners' 30 tiles longer (a crossing
    /// adds OpenWayFirst; the strength of the piece counts only for kinds that seek a weak spot); a wide body's road keeps its body off wall lines, so a
    /// hole narrower than it is no way for it. So: a body held by a piece beside a hole it fits walks on; one whose own road has no way here
    /// (a hole too narrow) strikes the piece that holds it, widening that hole; a breaker picks a wall in sight only when it is on its road,
    /// else the nearest building or belt in sight, else its road.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>What crossing a wall adds to a road from rules 117, on top of its strength: the runners' detour (rules 63, PilerDetourTiles), now every kind's. A way round up to that much longer is taken first.</summary>
        const int OpenWayFirst = PilerDetourTiles * FlowField.StraightCost;

        /// <summary>The cost per hit point a road that did not weigh walls gives them from rules 117: above nothing, so OpenWayFirst applies, and too small to tell pieces apart.</summary>
        const float WallFlat = 1e-6f;

        /// <summary>While a hunter looks for its way round (ChaseNextCell): walls are shut, so the way goes through a hole within ChaseSearch tiles.</summary>
        [NotSaved] bool chaseWallsShut;

        /// <summary>What a breaker goes for now (BreakerStep, once a second): FindSmash, a wall only when it stands on its own road.</summary>
        int BreakerPick(int s, EnemyKind k, Vec2 pos)
        {
            int sid = FindSmash(pos, Tables.BreakerSight, k);
            if (Rules < RulesOwnWay || sid == 0 || Ids.Kind(sid) != Ids.KindWall || OnALane(s) || WallBlocksRoad(s, k, pos, sid)) return sid;
            return FindSmash(pos, Tables.BreakerSight, k, walls: false);
        }

        /// <summary>
        /// A wall holding this body back that is not on its road is walked past: a runner from rules 63, every kind from rules 117, unless its
        /// own road (its body's) has no way where it stands: then the hole it presses at is too narrow for it, and it widens it.
        /// </summary>
        bool WalksPast(int s, EnemyKind k, Vec2 pos, int holder)
            => (k.PileClimbs ? Rules >= RulesPilersGoRound : Rules >= RulesOwnWay) && !WallBlocksRoad(s, k, pos, holder) && (Rules < RulesOwnWay || (OwnRoadHere(s, k, pos) && !OnALane(s)));

        /// <summary>One walking a lane (the Range): its way is its lane, so a wall across the lane is in its way.</summary>
        bool OnALane(int s) => laneOf != null && laneOf.ContainsKey(Enemies.IdOf(s));

        /// <summary>Its own road (a wide body's, not the point walkers' it falls back on) reaches a tile within its body's reach of where it stands.</summary>
        bool OwnRoadHere(int s, EnemyKind k, Vec2 pos)
        {
            var f = FieldFor(Enemies.kind[s]);
            int r = (int)System.Math.Ceiling((k.Radius + WallStandOff) / Grid.CellSize) + 1, cx = Grid.CellX(pos.x), cy = Grid.CellY(pos.y);
            for (int y = System.Math.Max(0, cy - r); y <= System.Math.Min(Grid.Height - 1, cy + r); y++)
                for (int x = System.Math.Max(0, cx - r); x <= System.Math.Min(Grid.Width - 1, cx + r); x++)
                    if (f.dist[y * Grid.Width + x] != FlowField.Unreachable) return true;
            return false;
        }
    }
}
