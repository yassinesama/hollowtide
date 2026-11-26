#nullable enable
using System;

namespace Hollowtide.Core
{
    // 20 Nov, rules 95 (board hollowtide/tower-sight; 21 Nov, his final word: "towers shoot always, except when a cliff in front of them
    // prevents them; they shoot through trees, players' walls and other turrets. Don't make it too realistic"): what a tower sees. Only a
    // cliff hides: a tower below a plateau cannot hit what stands on it or beyond it. Walls, gates, trees and buildings never hide anything;
    // flyers are always seen; a tower on a plateau reaches further down.
    public sealed partial class World
    {
        /// <summary>How high a cell's ground stands, in steps: 1 on a plateau, 0 on the low ground.</summary>
        int GroundTier(int cell) => Grid.level[cell] > 0 ? 1 : 0;

        /// <summary>The tower sees this enemy: one in the air always, one on the ground unless a cliff stands in the way (InSightAt).</summary>
        public bool InSight(in Building b, int enemySlot)
        {
            var ek = Tables.Enemies[Enemies.kind[enemySlot]];
            return ek.Flies || Aloft(enemySlot) || InSightAt(b, new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]));
        }

        /// <summary>
        /// The tower sees a point on the ground (InSight's rule for any spot, for tools and drawings that ask about the map): no ground higher
        /// than the tower's own lies on the straight line to it, the point included (a cliff in front of a tower below a plateau hides what
        /// stands on the plateau or beyond it). Below rules 95, every spot.
        /// </summary>
        public bool InSightAt(in Building b, Vec2 at)
        {
            if (Rules < RulesTowerSight) return true;
            if (Rules >= RulesRockTop && Tables.FlightOf(b.Kind) is int flight && flight >= 0) return TowerFlightClear(b, flight, at);   // rules 122: one rule for picks and tools
            int own = GroundTier(Grid.CellOf(b.Pos));
            if (own > 0) return true;   // nothing stands higher than a plateau
            float len = Vec2.Dist(b.Pos, at);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            int last = -1;
            for (int i = 1; i <= steps; i++)
            {
                int c = Grid.CellOf(b.Pos + (at - b.Pos) * (i / (float)steps));
                if (c == last) continue;
                last = c;
                if (GroundTier(c) > own) return false;
            }
            return true;
        }

        /// <summary>
        /// How far this tower reaches this enemy: its reach, plus Tables.HighGroundReachPct percent per step of ground it stands above the
        /// ground under the enemy (limits.json "highGroundReachPct"). Below rules 95, its reach.
        /// </summary>
        public float ReachTo(in Building b, float reach, int enemySlot) => ReachAt(b, reach, new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]));

        /// <summary>The same for any spot on the map (the ground under it): ReachTo's rule, for tools and drawings that ask about the map.</summary>
        public float ReachAt(in Building b, float reach, Vec2 at)
        {
            if (Rules < RulesTowerSight) return reach;
            int above = GroundTier(Grid.CellOf(b.Pos)) - GroundTier(Grid.CellOf(at));
            return above > 0 ? reach * (1f + above * Tables.HighGroundReachPct / 100f) : reach;
        }

        /// <summary>The farthest this tower can reach anything: its reach over the lowest ground it could look down on.</summary>
        public float HighestReach(in Building b, float reach) => GroundTier(Grid.CellOf(b.Pos)) > 0 ? reach * (1f + Tables.HighGroundReachPct / 100f) : reach;

        /// <summary>
        /// Every tower's pick (FindTarget, the volley's crowd, the reasons it holds fire, the player's focus) asks this: the enemy (d2: the
        /// square of its distance) is within this tower's reach of it and, from rules 95, in its sight.
        /// </summary>
        bool InTowerReach(in Building b, float reach, int enemySlot, float d2)
        {
            float r = ReachTo(b, reach, enemySlot);
            if (d2 > r * r) return false;
            int flight = Rules >= RulesAllArrowsFly ? Tables.FlightOf(b.Kind) : -1;   // rules 113: an arrow tower's flight, not the straight line, decides
            return flight >= 0 ? OurFlightClear(b.Pos, Tables.TowerShotFromMetres, flight, enemySlot) : InSight(b, enemySlot);
        }

        /// <summary>
        /// 25 Nov, rules 122 (card towers-rock: "tower range and target choice must agree"): a tower whose shots fly sees a spot on the ground
        /// exactly when its shot's flight reaches it (World.FlightClear, rock tiles at their own heights), so the bots' and tools' InSightAt
        /// says what its pick does.
        /// </summary>
        bool TowerFlightClear(in Building b, int flight, Vec2 at)
        {
            int ca = Grid.CellOf(b.Pos), cb = Grid.CellOf(at);
            return ca < 0 || cb < 0 || FlightClear(b.Pos, Grid.GroundHeight(ca) + Tables.TowerShotFromMetres, at, Grid.GroundHeight(cb) + Tables.AimAtEnemyMetres, Tables.FlightArcPerMetre[flight], Tables.FlightArcMax[flight]);
        }

        /// <summary>How far round a tower to look for enemies: HighestReach from rules 95, else its reach.</summary>
        float SearchReach(in Building b, float reach) => Rules >= RulesTowerSight ? HighestReach(b, reach) : reach;
    }
}
