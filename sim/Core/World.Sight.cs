#nullable enable
using System;

namespace Hollowtide.Core
{
    // 20 Nov, rules 95 (his pick A, board hollowtide/tower-sight): what a tower sees. A wall standing between a ground tower and a ground
    // target hides it; a tower on higher ground sees over the walls below it and reaches further down; flyers are always seen.
    public sealed partial class World
    {
        /// <summary>How high a cell's ground stands, in steps: 1 on a plateau, 0 on the low ground.</summary>
        int GroundTier(int cell) => Grid.level[cell] > 0 ? 1 : 0;

        /// <summary>
        /// The tower sees this enemy: one in the air always; one on the ground unless a standing wall crosses the line between them whose base
        /// stands as high as the tower's ground or higher (a tower on a plateau sees over the walls below it). A kind that sees over walls
        /// (BuildingKind.OverWalls) sees every enemy. Below rules 95, every one.
        /// </summary>
        public bool InSight(in Building b, int enemySlot)
        {
            var ek = Tables.Enemies[Enemies.kind[enemySlot]];
            return ek.Flies || Aloft(enemySlot) || InSightAt(b, new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]));
        }

        /// <summary>
        /// The tower sees a point on the ground (InSight's rule for any spot, for tools and drawings that ask about the map): no standing wall or
        /// gate crosses the line to it whose base stands as high as the tower's ground or higher; a kind with OverWalls sees every spot. Below
        /// rules 95, every spot.
        /// </summary>
        public bool InSightAt(in Building b, Vec2 at)
        {
            if (Rules < RulesTowerSight || Tables.Buildings[b.Kind].OverWalls) return true;
            return WallOnLine(b.Pos, at, GroundTier(Grid.CellOf(b.Pos))) == 0;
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
            return d2 <= r * r && InSight(b, enemySlot);
        }

        /// <summary>How far round a tower to look for enemies: HighestReach from rules 95, else its reach.</summary>
        float SearchReach(in Building b, float reach) => Rules >= RulesTowerSight ? HighestReach(b, reach) : reach;
    }
}
