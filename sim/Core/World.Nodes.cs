#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Resource nodes: the tiles a node holds, standing trees, regrowth, cleared and taken down nodes.
    public sealed partial class World
    {
        /// <summary>
        /// Marks the path cells under every standing tree (a blocking node kind with at least one item left and no camp on it): the cell
        /// holding its centre and any cell whose centre lies within its radius. A camp on it is a building, a blocker of its own.
        /// </summary>
        void StampTrees()
        {
            StampRocks();   // rules 162: the rocks' tiles, for belts (World.RockBelts.cs)
            Array.Clear(Grid.tree, 0, Grid.tree.Length);
            treeCount = 0;
            if (Tables.BlockingNodeKinds.Length == 0) return;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (!TreeStands(n)) continue;
                treeCount++;
                NodeBox(n.Pos, n.Radius, out int x0, out int y0, out int x1, out int y1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if (NodeHolds(n.Pos, n.Radius, y * Grid.Width + x)) Grid.tree[y * Grid.Width + x] = true;
            }
        }

        /// <summary>
        /// A node holds the tile under its centre and every tile whose centre lies within its radius: a tree of radius 1 on a tile corner
        /// holds the four tiles round that corner.
        /// </summary>
        public bool NodeHolds(Vec2 pos, float radius, int cell) => Grid.CellOf(pos) == cell || InNodeCircle(pos, HeldRadius(radius), Grid.CellCentre(cell));   // rules 161: its body only (World.NodeBody.cs)

        /// <summary>FTT-411: the point p lies inside the circle of a node at centre (flat: a node's circle is drawn on its own floor).</summary>
        static bool InNodeCircle(Vec2 centre, float radius, Vec2 p) => Vec2.DistSq(p, centre) <= radius * radius;

        /// <summary>The cells that may hold a node at pos (NodeHolds says which do), clamped to the map.</summary>
        void NodeBox(Vec2 pos, float radius, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Grid.CellX(pos.x - radius); x1 = Grid.CellX(pos.x + radius); y0 = Grid.CellY(pos.y - radius); y1 = Grid.CellY(pos.y + radius);
        }

        /// <summary>The smallest box round the cells a node at pos holds.</summary>
        void HeldBox(Vec2 pos, float radius, out int x0, out int y0, out int x1, out int y1)
        {
            NodeBox(pos, radius, out int bx0, out int by0, out int bx1, out int by1);
            x0 = bx1; y0 = by1; x1 = bx0; y1 = by0;
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++)
                    if (NodeHolds(pos, radius, y * Grid.Width + x)) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        }

        /// <summary>Something built on any tile the node holds.</summary>
        bool BuiltOnNode(in Node n)
        {
            NodeBox(n.Pos, n.Radius, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (NodeHolds(n.Pos, n.Radius, y * Grid.Width + x) && !TileEmpty(y * Grid.Width + x)) return true;
            return false;
        }

        int treeCount;

        /// <summary>A node kind that stands in the way (a tree).</summary>
        public bool Blocks(int nodeKind) => Array.IndexOf(Tables.BlockingNodeKinds, nodeKind) >= 0;

        bool TreeStands(in Node n)
        {
            if (n.Kind < 0 || n.Remaining < 1f || n.OccupiedBy != 0) return false;
            return Array.IndexOf(Tables.BlockingNodeKinds, n.Kind) >= 0;
        }

        /// <summary>Scale on every node's regrowth (the game sets it per period; 0: nothing grows).</summary>
        public float RegrowMultiplier = 1f;

        /// <summary>
        /// Once a second: nodes that regrow gain their second's worth, up to their most; a bare one that has one again says so. A stump with
        /// something built on its tile is gone. Groves fill their gaps. A tree back on its feet takes its tile at once, so nothing is laid there in the meantime.
        /// </summary>
        void StepRegrow(EventBuffer events)
        {
            bool grew = false;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref Node n = ref Nodes.items[s];
                bool wasBare = n.Remaining < 1f; if (n.OccupiedBy != 0 && Rules >= RulesOnNode && Rules < RulesBeside) continue;   // FTT-371: a node a gatherer stands on neither regrows nor goes; its gatherer pulls the next one (rules 156: it stands beside, every tree grows)
                if (wasBare && Blocks(n.Kind) && BuiltOnNode(n)) { RemoveNode(s, events); continue; }
                if (RegrowMultiplier <= 0 || n.RegrowPerSecond <= 0 || n.Remaining >= n.MaxAmount) continue;
                n.Remaining = Math.Min(n.MaxAmount, n.Remaining + n.RegrowPerSecond * RegrowMultiplier);
                // 23 Nov, rules 114 (the stuck leader: a tree grew back on the tile he stood on): it waits while one of ours or a monster stands there
                if (wasBare && n.Remaining >= 1f && Rules >= RulesClosedTile && Blocks(n.Kind) && SomeoneOnNode(n)) { n.Remaining = 0.99f; continue; }
                if (wasBare && n.Remaining >= 1f)
                {
                    events.Add(CoreEvents.NodeRegrown, n.Id, n.Item, 0, 0, n.Pos);
                    grew = grew || Blocks(n.Kind);
                }
            }
            if (RegrowMultiplier > 0 && StepGroves(events)) grew = true;
            if (grew) StructureChanged();
        }

        /// <summary>Trees a camp cleared when it went up (placing has no event buffer): the next tick says so.</summary>
        readonly List<(int id, int item, Vec2 pos)> clearedNodes = new List<(int, int, Vec2)>();

        /// <summary>The map as it starts says nothing about what it lost on the way: call after the pieces placed at load.</summary>
        public void ForgetClearedNodes() => clearedNodes.Clear();

        void SayClearedNodes(EventBuffer events)
        {
            for (int i = 0; i < clearedNodes.Count; i++) events.Add(CoreEvents.NodeRemoved, clearedNodes[i].id, clearedNodes[i].item, 0, 0, clearedNodes[i].pos);
            clearedNodes.Clear();
        }

        /// <summary>Takes a tree off the map: its tile is free at once, and its grove may sprout another later.</summary>
        public void TakeDownNode(int slot, EventBuffer events)
        {
            RemoveNode(slot, events);
            StructureChanged();
        }

        void RemoveNode(int slot, EventBuffer events)
        {
            ref readonly Node n = ref Nodes.items[slot];
            events.Add(CoreEvents.NodeRemoved, n.Id, n.Item, 0, 0, n.Pos);
            Nodes.slots.Free(slot);
        }

        /// <summary>Once a second: a tree cut down to nothing frees its ground (the flow fields are redone).</summary>
        void CheckTreesFelled()
        {
            if (Tables.BlockingNodeKinds.Length == 0 || Tick % SimTime.TicksPerSecond != 0) return;
            int standing = 0;
            for (int s = 0; s < Nodes.High; s++) if (Nodes.IsAlive(s) && TreeStands(Nodes.items[s])) standing++;
            if (standing != treeCount) StructureChanged();
        }
    }
}
