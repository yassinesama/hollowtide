using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Walls: may a piece stand on an edge, what it costs, repair, adding one, its health, swapping its kind, and what a wall or cliff keeps a belt from passing.
    public sealed partial class World
    {
        // ----- walls -----

        /// <summary>Null when one wall piece can stand on the edge from a to b (one tile long), otherwise the reason. A wall may run along rock or water on one side.</summary>
        public string CheckWall(int kind, Vec2 a, Vec2 b)
        {
            if (!Grid.EdgeAt(a, b, out int cell, out bool north)) return Vec2.Dist(a, b) > Grid.CellSize * 1.01f || Vec2.Dist(a, b) < 0.5f ? "bad_shape" : "blocked";
            int other = Neighbour(cell, north ? 0 : 1);
            if (!Buildable(cell) && !Buildable(other)) return Unbuildable(cell);            if (!Tables.Walls[kind].BeltsCross && BeltCrosses(cell, other)) return "blocked";
            return null;
        }

        /// <summary>A belt goes from one of these touching tiles into the other, so a wall between them must be a gate.</summary>
        bool BeltCrosses(int a, int b)
        {
            int s = SideToward(a, b);
            bool Over(int from, int to, int side)
            {
                if (OutOn(from, side) == side) return true;
                int o = OutOn(to, Opposite(side));
                return forkAt[from] > 0 && o >= 0 && InSide(to, o) == Opposite(side);
            }
            return Over(a, b, s) || Over(b, a, Opposite(s));
        }

        /// <summary>A wall that is no gate stands between these touching tiles: nothing on a belt passes.</summary>
        bool WallBars(int a, int b) => Grid.EdgeWall(a, b) != 0 && !Grid.EdgeIsGate(a, b);

        /// <summary>
        /// 19 Nov night, rules 83 (Yassine: "A belt can't teleport resources. It can't handle more than a certain height ... Just don't go that
        /// way"): what keeps two tiles' belt link apart: a wall, or ground steeper than a ramp between them (a cliff). Belt to belt, a building
        /// handing onto a belt or a belt into a building alike; a belt laid before the ground rose stops carrying there.
        /// </summary>
        bool BeltBars(int a, int b) => WallBars(a, b) || (Rules >= RulesBeltSteps && Grid.CliffBetween(a, b) && !ElevatorJoins(a, b));   // rules 147: an elevator's two tiles pass things across

        /// <summary>What one piece costs: a fixed price, or the kind's price per tile.</summary>
        public Cost WallCost(int kind, Vec2 from, Vec2 to, out float scale)
        {
            var k = Tables.Walls[kind];
            scale = 1f;
            if (k.FixedCost.IsFree) return k.CostPerTile;
            // 18 Nov, rules 47 (his abbey run 23:06: a gate into his Ironbound line charged the whole gate's price for each of its three
            // pieces, ran out of iron and left one piece): a gate's "cost" is for the whole gate, each piece pays its share (rounded up).
            if (Rules >= RulesWholeGate && k.FixedLength > 0) scale = 1f / Math.Max(1, (int)Math.Round(k.FixedLength));
            return k.FixedCost;
        }

        /// <summary>Hand repair: one item onto a damaged wall. Returns the hit points mended, 0 when it does not take it (wrong item, already whole).</summary>
        public float RepairWall(int wallId, int item)
        {
            if (!Walls.TryResolve(wallId, out int s)) return 0;
            ref Wall w = ref Walls.items[s];
            var k = Tables.Walls[w.Kind];
            if (item != k.RepairItem || w.Hp >= w.MaxHp) return 0;
            float before = w.Hp;
            w.Hp = Math.Min(w.MaxHp, w.Hp + k.RepairPerItem);
            return w.Hp - before;
        }

        public int AddWall(int kind, Vec2 from, Vec2 to)
        {
            if (!Grid.EdgeAt(from, to, out int cell, out bool north)) throw new InvalidOperationException("a wall piece is one tile edge");
            if (!Walls.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many walls");
            float hp = Tables.Walls[kind].Hp;
            Walls.items[slot] = new Wall { Id = id, Kind = kind, From = from, To = to, Cell = cell, North = north, Hp = hp, MaxHp = hp, UpgradedFrom = -1 };
            ClearRuinOn(cell, north);   // rules 40: a wall laid on a ruin's edge takes its place
            StructureChanged();
            return id;
        }

        /// <summary>A wall with its own full health in place of its kind's (a prebuilt wall).</summary>
        public void SetWallHealth(int id, float hp)
        {
            Walls.TryResolve(id, out int s);
            Walls.items[s].Hp = Walls.items[s].MaxHp = hp;
            StructureChanged();
        }

        /// <summary>A wall of another kind in this one's place, with the same share of its health. Nothing is paid here. Returns the new id.</summary>
        public int SwapWall(int id, int kind)
        {
            Walls.TryResolve(id, out int s);
            ref readonly Wall old = ref Walls.items[s];
            float share = old.Hp / old.MaxHp;
            Vec2 from = old.From, to = old.To;
            Walls.slots.Free(s);
            int made = AddWall(kind, from, to);
            Walls.TryResolve(made, out int m);
            Walls.items[m].Hp = Walls.items[m].MaxHp * share;
            return made;
        }
    }
}
