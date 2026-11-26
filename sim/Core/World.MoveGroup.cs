using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 15 Nov (agreed with ui on 14 Nov, ui 556bff6): a box of buildings and belt tiles picked up together and put down elsewhere. First turns quarter
    // turns clockwise inside the box (Blueprint.Turned: a piece n tiles square at lower left (x, y) of a box w wide goes to (y, w - n - x), then the
    // box's sides swap), then a shift of dx, dy tiles. All or nothing: one reason refuses the whole move. Walls are never moved.
    public sealed partial class World
    {
        /// <summary>While CheckMoveGroup runs: the buildings (ids) and belt tiles (cells) of the group, which do not stand in their own way.</summary>
        [SaveAdded(2)] readonly HashSet<int> liftedIds = new HashSet<int>();
        [SaveAdded(2)] readonly HashSet<int> liftedCells = new HashSet<int>();

        bool Lifted(int id) => id != 0 && (id == moveIgnore || liftedIds.Contains(id));
        bool LiftedBelt(int cell) => liftedCells.Count > 0 && liftedCells.Contains(cell);

        /// <summary>Where a group's building or belt tile goes.</summary>
        public struct GroupPlace
        {
            public int Slot;         // building or belt piece slot
            public Vec2 Pos;         // new centre
            public int Rotation;     // a building's new rotation (degrees)
            public int NodeSlot;     // a building's node at its new place
            public int Cell;         // a belt tile's new cell
            public bool Above;       // a belt tile that is a bridge over the belt on its tile
        }

        /// <summary>A point of the box moved as the group moves: turned clockwise inside the box, then shifted (world units).</summary>
        public Vec2 GroupPoint(Vec2 p, int turns, int dx, int dy, int boxX, int boxY, int boxW, int boxH)
        {
            float cs = Grid.CellSize;
            float lx = p.x / cs - boxX, ly = p.y / cs - boxY;
            int w = boxW, h = boxH;
            for (int k = 0; k < turns; k++) { float nx = ly, ny = w - lx; lx = nx; ly = ny; int sw = w; w = h; h = sw; }
            return new Vec2((boxX + dx + lx) * cs, (boxY + dy + ly) * cs);
        }

        /// <summary>
        /// Null when the whole group can stand at its new place, else the first reason: no_target (an unknown id, or nothing to move), not_movable,
        /// wrecked, bridge (a bridge whose belt below stays behind), or any reason placing it there would give (blocked, rock, forest, water, cliff...).
        /// Fills buildings and belts with where each goes. Read only.
        /// </summary>
        public string CheckMoveGroup(IReadOnlyList<int> buildingIds, IReadOnlyList<int> beltIds, int dx, int dy, int turns, int boxX, int boxY, int boxW, int boxH,
            List<GroupPlace> buildings, List<GroupPlace> belts)
        {
            buildings.Clear(); belts.Clear();
            turns = ((turns % 4) + 4) % 4;
            int nb = buildingIds?.Count ?? 0, nt = beltIds?.Count ?? 0;
            if (nb + nt == 0) return "no_target";
            liftedIds.Clear(); liftedCells.Clear();
            try
            {
                for (int i = 0; i < nb; i++)
                {
                    if (!Buildings.TryResolve(buildingIds[i], out int s)) return "no_target";
                    if (Buildings.items[s].Protected) return "not_movable";
                    if (Buildings.items[s].Wrecked) return "wrecked";
                    liftedIds.Add(buildingIds[i]);
                }
                var slots = new HashSet<int>();
                for (int i = 0; i < nt; i++)
                {
                    if (!BeltPieces.TryResolve(beltIds[i], out int p)) return "no_target";
                    slots.Add(p);
                    liftedCells.Add(BeltPieces.items[p].Cell);
                }
                // A bridge goes with the belt below it, or not at all.
                foreach (int p in slots)
                {
                    int c = BeltPieces.items[p].Cell;
                    if (bridgeAt[c] == p + 1 && beltAt[c] > 0 && !slots.Contains(beltAt[c] - 1)) return "bridge";
                    if (beltAt[c] == p + 1 && bridgeAt[c] > 0 && !slots.Contains(bridgeAt[c] - 1)) return "bridge";
                }
                for (int i = 0; i < nb; i++)
                {
                    Buildings.TryResolve(buildingIds[i], out int s);
                    ref readonly Building b = ref Buildings.items[s];
                    var to = GroupPoint(b.Pos, turns, dx, dy, boxX, boxY, boxW, boxH);
                    string why = CheckBuilding(b.Kind, to, out int node, (b.Rotation + 90 * turns) % 360);
                    if (why != null) return why;
                    buildings.Add(new GroupPlace { Slot = s, Pos = to, Rotation = (b.Rotation + 90 * turns) % 360, NodeSlot = node });
                }
                foreach (int p in slots)
                {
                    ref readonly BeltPiece q = ref BeltPieces.items[p];
                    var to = GroupPoint(q.Pos, turns, dx, dy, boxX, boxY, boxW, boxH);
                    if (!Grid.InMap(to)) return "blocked";
                    int c = Grid.CellOf(to);
                    if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(to)) return "out_of_fog";
                    string wet = BeltWaterWhy(c, q.Water, true);
                    if (wet != null) return wet;
                    if (!q.Water && !BeltGround(c)) return Unbuildable(c);
                    if (forkAt[c] > 0) return "blocked";
                    if (buildingAt[c] > 0 && !Lifted(Buildings.items[buildingAt[c] - 1].Id)) return "blocked";
                    if ((beltAt[c] > 0 && !slots.Contains(beltAt[c] - 1)) || (bridgeAt[c] > 0 && !slots.Contains(bridgeAt[c] - 1))) return "blocked";
                    if (Grid.tree[c] && !(beltAt[c] > 0)) return "forest";
                    int outSide = (q.Out + turns) % 4, inSide = (q.In + turns) % 4;
                    int ahead = Neighbour(c, outSide), behind = Neighbour(c, inSide);
                    if ((ahead >= 0 && WallBars(c, ahead)) || (behind >= 0 && WallBars(c, behind))) return "blocked";   // walls stay: a belt may not run into one
                    belts.Add(new GroupPlace { Slot = p, Pos = Grid.CellCentre(c), Cell = c, Above = bridgeAt[q.Cell] == p + 1 });
                }
                // The moved buildings' new footprints stand clear of the moved belts' new tiles (true when they were clear before; checked all the same).
                foreach (var t in belts)
                    foreach (var bp in buildings)
                    {
                        ref readonly Building b = ref Buildings.items[bp.Slot];
                        var h = FootHalf(b.Kind, bp.Rotation); if (Math.Abs(t.Pos.x - bp.Pos.x) < h.x && Math.Abs(t.Pos.y - bp.Pos.y) < h.y && Tables.Buildings[b.Kind].Role != BuildingRole.Merge) return "blocked";
                    }
                return null;
            }
            finally { liftedIds.Clear(); liftedCells.Clear(); }
        }

        /// <summary>Moves a group checked by CheckMoveGroup: ids kept, items on belts and inside buildings kept, links made again.</summary>
        public void MoveGroup(List<GroupPlace> buildings, List<GroupPlace> belts, int dx, int dy, int turns, int boxX, int boxY, int boxW, int boxH)
        {
            turns = ((turns % 4) + 4) % 4;
            // Belt tiles: all lifted first, then all put down, so one may land where another stood.
            foreach (var t in belts)
            {
                ref BeltPiece q = ref BeltPieces.items[t.Slot];
                if (bridgeAt[q.Cell] == t.Slot + 1) bridgeAt[q.Cell] = 0;
                if (beltAt[q.Cell] == t.Slot + 1) beltAt[q.Cell] = 0;
            }
            foreach (var t in belts)
            {
                ref BeltPiece q = ref BeltPieces.items[t.Slot];
                q.Cell = t.Cell;
                q.Pos = t.Pos;
                q.Out = (byte)((q.Out + turns) % 4);
                q.In = (byte)((q.In + turns) % 4);
                int drawn = q.DrawnInPlus1 & 7;
                if (drawn != 0) q.DrawnInPlus1 = (byte)((q.DrawnInPlus1 & ~7) | (((drawn - 1 + turns) % 4) + 1));
                SetBeltEnds(ref q);
                if (t.Above) bridgeAt[t.Cell] = t.Slot + 1; else beltAt[t.Cell] = t.Slot + 1;
            }
            foreach (var bp in buildings)
            {
                ref Building b = ref Buildings.items[bp.Slot];
                if (b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot) && Nodes.items[b.NodeSlot].OccupiedBy == b.Id) Nodes.items[b.NodeSlot].OccupiedBy = 0;
            }
            foreach (var bp in buildings)
            {
                ref Building b = ref Buildings.items[bp.Slot];
                // What crosses a router keeps its place on the tile, turned with it.
                for (int i = 0; i < b.CrossCount; i++)
                {
                    b.Crossing[i].From = GroupPoint(b.Crossing[i].From, turns, dx, dy, boxX, boxY, boxW, boxH);
                    b.Crossing[i].To = GroupPoint(b.Crossing[i].To, turns, dx, dy, boxX, boxY, boxW, boxH);
                }
                b.Pos = bp.Pos;
                b.Rotation = bp.Rotation;
                b.Rally = bp.Pos;
                b.NodeSlot = bp.NodeSlot;
                if (bp.NodeSlot >= 0) Nodes.items[bp.NodeSlot].OccupiedBy = b.Id;
            }
            StructureChanged();
            foreach (var bp in buildings) TurnOpenEndsInto(bp.Slot);
        }
    }
}
