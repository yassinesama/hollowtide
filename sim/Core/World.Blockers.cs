#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 23 Nov (his: "when it tries to build somewhere there is a tree or smtg on the way, when it can't it says why + give coordinate ... if
    /// multiple things block, they should be shown and passed"): one thing in the way of a placement or a belt. Kind: "map_edge", "rock",
    /// "forest", "water", "cliff", "tree" (Id: the node, Remove takes it down), "node" (an ore or stone node, Id: the node), "building",
    /// "belt", "fork", "wall" (Id: the piece), "far" (outside the build circle), "fog". At: the tile's centre, or the thing's own spot for one
    /// with an id (listed once however many tiles it holds).
    /// </summary>
    public struct Blocker
    {
        public string Kind;
        public int Id;
        public Vec2 At;
        public override string ToString() => Id != 0 ? $"{Kind} {Id} at ({At.x:0.#},{At.y:0.#})" : $"{Kind} at ({At.x:0.#},{At.y:0.#})";
    }

    public sealed partial class World
    {
        [NotSaved] readonly List<int> blockerCells = new List<int>();

        /// <summary>Everything in the way of a building of this kind here, over its whole footprint (not only the first): the tiles' ground, cliffs, trees and nodes, buildings, belts, forks and walls across it.</summary>
        public void FootprintBlockers(int kind, Vec2 pos, List<Blocker> into, int rotation = 0)
        {
            into.Clear();
            var k = Tables.Buildings[kind];
            var half = FootHalf(kind, rotation);   // 26 Nov: a 2 by 1 too
            int RawX(float x) => (int)Math.Floor((x - Grid.Origin.x) / Grid.CellSize);
            int RawY(float y) => (int)Math.Floor((y - Grid.Origin.y) / Grid.CellSize);
            int x0 = RawX(pos.x - half.x + 0.01f), x1 = RawX(pos.x + half.x - 0.01f), y0 = RawY(pos.y - half.y + 0.01f), y1 = RawY(pos.y + half.y - 0.01f);
            blockerCells.Clear();
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) { Add(into, "map_edge", 0, new Vec2(Grid.Origin.x + (x + 0.5f) * Grid.CellSize, Grid.Origin.y + (y + 0.5f) * Grid.CellSize)); continue; }
                    blockerCells.Add(y * Grid.Width + x);
                }
            int foot = Grid.CellOf(pos);
            foreach (int c in blockerCells)
            {
                TileGround(c, k.ShorePlacement, into);
                if (foot >= 0 && Grid.level[c] != Grid.level[foot] && !Grid.ramp[c] && !Grid.ramp[foot]) Add(into, "cliff", 0, Grid.CellCentre(c));
                TileHeld(c, into);
                int cx = c % Grid.Width, cy = c / Grid.Width;
                if (cx < x1 && Grid.WallBetween(c, c + 1) is int w1 && w1 != 0) Add(into, "wall", w1, Grid.CellCentre(c));
                if (cy < y1 && Grid.WallBetween(c, c + Grid.Width) is int w2 && w2 != 0) Add(into, "wall", w2, Grid.CellCentre(c));
            }
            NodesOn(k.Role == BuildingRole.Extractor ? kind : -1, into);
        }

        /// <summary>
        /// Everything in the way of a belt along the straight line from a to b (its best attempt when no way was found): ground it cannot lie on
        /// (water for a plain belt), cliffs crossed off a slope, trees and nodes, buildings (skip and skip2 excepted: its own ends), forks and
        /// walls crossed. Belts are left out: a belt may bridge them.
        /// </summary>
        public void LineBlockers(Vec2 a, Vec2 b, bool water, int skip, int skip2, List<Blocker> into)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            int last = -1;
            blockerCells.Clear();
            for (int i = 0; i <= steps; i++)
            {
                var p = a + (b - a) * (i / (float)steps);
                if (!Grid.InMap(p)) { Add(into, "map_edge", 0, p); continue; }
                int c = Grid.CellOf(p);
                if (c == last) continue;
                if (last >= 0)
                {
                    if (Grid.CliffBetween(last, c)) Add(into, "cliff", 0, Grid.CellCentre(c));
                    int wall = Grid.WallBetween(last, c);
                    if (wall != 0) Add(into, "wall", wall, Grid.CellCentre(c));
                }
                last = c;
                blockerCells.Add(c);
                if (!water || !OpenWater(c)) TileGround(c, water, into);
                int bs = buildingAt[c] - 1;
                if (bs >= 0 && Buildings.items[bs].Id != skip && Buildings.items[bs].Id != skip2) Add(into, "building", Buildings.items[bs].Id, Buildings.items[bs].Pos);
                if (forkAt[c] > 0) Add(into, "fork", Splitters.items[forkAt[c] - 1].Id, Grid.CellCentre(c));
            }
            NodesOn(-1, into);
        }

        /// <summary>The ground of one tile, when nothing may stand on it: rock, thick forest, water (unless shore is true: half in it is fine).</summary>
        void TileGround(int c, bool shore, List<Blocker> into)
        {
            if (Buildable(c)) return;
            if (shore && OpenWater(c)) return;
            string kind = Grid.terrain[c] == Grid.Mountain ? "rock" : Grid.terrain[c] == Grid.Forest ? "forest" : OpenWater(c) ? "water" : "blocked";
            Add(into, kind, 0, Grid.CellCentre(c));
        }

        /// <summary>A building, belt piece or fork on this tile.</summary>
        void TileHeld(int c, List<Blocker> into)
        {
            int bs = buildingAt[c] - 1;
            if (bs >= 0 && !Lifted(Buildings.items[bs].Id)) Add(into, "building", Buildings.items[bs].Id, Buildings.items[bs].Pos);
            if (beltAt[c] > 0) Add(into, "belt", BeltPieces.items[beltAt[c] - 1].Id, Grid.CellCentre(c));
            if (forkAt[c] > 0) Add(into, "fork", Splitters.items[forkAt[c] - 1].Id, Grid.CellCentre(c));
        }

        /// <summary>Every standing tree and every other node holding one of blockerCells, once each (an extractor of workerKind stands on what it works).</summary>
        void NodesOn(int workerKind, List<Blocker> into)
        {
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || (Blocks(n.Kind) && n.Remaining < 1f)) continue;   // a stump holds no tile
                if (workerKind >= 0 && Tables.Buildings[workerKind].Works(n.Kind)) continue;
                foreach (int c in blockerCells)
                    if (NodeHolds(n.Pos, n.Radius, c)) { Add(into, Blocks(n.Kind) ? "tree" : "node", n.Id, n.Pos); break; }
            }
        }

        /// <summary>Adds one, once: a thing with an id once in all, a tile's ground or cliff once per tile.</summary>
        static void Add(List<Blocker> into, string kind, int id, Vec2 at)
        {
            foreach (var b in into)
                if (b.Kind == kind && (id != 0 ? b.Id == id : b.Id == 0 && Vec2.DistSq(b.At, at) < 1e-4f)) return;
            into.Add(new Blocker { Kind = kind, Id = id, At = at });
        }
    }
}
