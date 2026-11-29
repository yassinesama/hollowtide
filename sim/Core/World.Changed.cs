#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // What is worked out again when something is built or falls: the layout and link versions, the stamped obstacles, the blocking units, the ramp tiles.
    public sealed partial class World
    {
        /// <summary>
        /// 29 Nov, rules 159, FTT-502 (his answer FTT-491: melee soldiers block monsters, he never accepted the walk-through): a standing barracks soldier
        /// whose unit row says it blocks blocks the road again, like any unit of that kind. From FTT-323 (rules before 159) no soldier ever blocked.
        /// </summary>
        public const int RulesSoldiersBlock = 159;

        /// <summary>Goes up by one every time a building, belt, splitter or wall is added, removed, wrecked or rebuilt.</summary>
        public int LayoutVersion { get; private set; }

        void LinksChanged() { linksDirty = true; LayoutVersion++; }
        /// <summary>
        /// 19 Nov night (design: so world can prove its drawn ground matches): every ramp tile, its centre, its level and its rise (0 at the foot,
        /// 1 at the top), in cell order. The ground is level plus rise on a ramp; two tiles are a cliff apart when Grid.CliffBetween says so.
        /// </summary>
        public void RampCells(List<(Vec2 at, int level, float rise)> into)
        {
            into.Clear();
            for (int c = 0; c < Grid.CellCount; c++) if (Grid.ramp[c]) into.Add((Grid.CellCentre(c), Grid.level[c], Grid.RampRise[c]));
        }

        /// <summary>The belt links worked out again next tick (the ground under them changed: tests, a map edit).</summary>
        internal void MarkLinksDirty() => LinksChanged();

        void FreeForkTile(int slot)
        {
            forkAt[Splitters.items[slot].Cell] = 0;
            Splitters.slots.Free(slot);
            LinksChanged();
        }

        /// <summary>Something went up or came down. fell: enemies broke it. A road that does not weigh what stands on it stays as it is then, so a battle does not rebuild the fields at every wall.</summary>
        internal void StructureChanged(bool fell = false)
        {
            LayoutVersion++;
            StampBuildingTiles();
            Grid.ClearBlockers();
            StampTrees();
            const float perHp = 1f; // the grid holds hit points; each field turns them into time
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue; // a ruin is rubble: walked over, not a blocker
                ref readonly Building b = ref Buildings.items[s];
                if (Tables.Buildings[b.Kind].Role == BuildingRole.Merge) continue; // like a belt or a fork: walked over
                Grid.StampRect(FootMin(b), FootMax(b), b.Id, (int)(b.MaxHp * perHp));
            }
            // Walls stand on the edges between tiles.
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref readonly Wall w = ref Walls.items[s];
                Grid.StampEdge(w.Cell, w.North, w.Id, (int)(w.MaxHp * perHp), Tables.Walls[w.Kind].BeltsCross);
            }
            // Blocking units standing still (a soldier holding a gap) are obstacles too, worth their hit points.
            for (int i = 0; i < blockingCount; i++)
            {
                int c = blockingCells[i];
                if (Grid.blocker[c] == 0) { Grid.blocker[c] = blockingIds[i]; Grid.blockerCost[c] = blockingHp[i]; }
            }
            if (!fell || classSeeksWeakSpot.Contains(true) || (Rules >= RulesOxRoute && classCharger.Contains(true))) flowDirty = true;
            LinksChanged();
            structureVersion++;
        }

        // The blocking units as they stood at the last check, sorted by unit slot.
        int[] blockingCells, blockingIds, blockingHp, scratchCells;
        internal int blockingCount;   // internal: FTT-323 GarrisonNightTests reads it

        /// <summary>Once a second: if a blocking unit has stopped, moved or died since the last check, the obstacles are stamped again.</summary>
        void CheckBlockingUnits()
        {
            if (blockingCells == null)
            {
                int cap = Units.Capacity;
                blockingCells = new int[cap]; blockingIds = new int[cap]; blockingHp = new int[cap]; scratchCells = new int[cap];
            }
            int n = 0;
            bool changed = false;
            for (int s = 0; s < Units.High; s++)
            {
                if (!Units.IsAlive(s) || Units.special[s] || !Tables.Units[Units.kind[s]].Blocks || (Rules < RulesSoldiersBlock && IsSoldier(Units.IdOf(s)))) continue;   // FTT-323: no soldier blocked the road before rules 159
                if (Units.state[s] == (byte)UnitState.Walking) continue;
                int c = Grid.CellOf(Units.x[s], Units.y[s]);
                if (n >= blockingCount || blockingCells[n] != c || blockingIds[n] != Units.IdOf(s)) changed = true;
                scratchCells[n] = c;
                blockingIds[n] = Units.IdOf(s);
                blockingHp[n] = (int)Units.hp[s];
                n++;
            }
            if (n != blockingCount) changed = true;
            if (!changed) return;
            Array.Copy(scratchCells, blockingCells, n);
            blockingCount = n;
            StructureChanged();
        }

        /// <summary>Goes up every time the belt links are worked out again (after a layout change, at the next tick).</summary>
        public int LinkVersion { get; private set; }
    }
}
