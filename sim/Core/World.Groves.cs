#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Groves: trees placed together that grow back from their edge.
    public sealed partial class World
    {
        // ----- groves -----

        // A grove is trees placed together. It holds the count it started with: a tree gone for good is replaced at one tree's regrowth
        // time, on a free tile touching one of its trees with wood, so a wood spreads back from its edge and never under what was built.

        readonly List<int> groveMost = new List<int>();
        readonly List<float> groveRate = new List<float>(), groveCarry = new List<float>();
        readonly List<Vec2> sproutSpots = new List<Vec2>();
        int[] groveTrees = new int[0];
        bool[] nodeOnTile;

        /// <summary>A new empty grove: its index for JoinGrove.</summary>
        public int AddGrove()
        {
            groveMost.Add(0); groveRate.Add(0); groveCarry.Add(0);
            groveTrees = new int[groveMost.Count];
            return groveMost.Count - 1;
        }

        /// <summary>At map load: this tree belongs to the grove, whose most and pace (its share of a tree's wood back per second) come from its trees.</summary>
        public void JoinGrove(int nodeId, int grove)
        {
            if (!Nodes.TryResolve(nodeId, out int s)) return;
            ref Node n = ref Nodes.items[s];
            n.Grove = grove;
            groveMost[grove]++;
            if (n.MaxAmount > 0) groveRate[grove] = n.RegrowPerSecond / n.MaxAmount;
        }

        /// <summary>True when a tree sprouted. A stump still counts toward the most, it grows back by itself; it just cannot seed a neighbour.</summary>
        bool StepGroves(EventBuffer events)
        {
            if (groveMost.Count == 0) return false;
            Array.Clear(groveTrees, 0, groveTrees.Length);
            for (int s = 0; s < Nodes.High; s++)
                if (Nodes.IsAlive(s) && Nodes.items[s].Grove >= 0) groveTrees[Nodes.items[s].Grove]++;
            bool sprouted = false, tilesKnown = false;
            for (int g = 0; g < groveMost.Count; g++)
            {
                if (groveTrees[g] >= groveMost[g] || groveTrees[g] == 0) { groveCarry[g] = 0; continue; }
                groveCarry[g] = Math.Min(1f, groveCarry[g] + groveRate[g] * RegrowMultiplier);
                if (groveCarry[g] < 1f) continue;
                if (!tilesKnown) { StampNodeTiles(); tilesKnown = true; }
                if (!Sprout(g, events)) continue;                // no room: it waits with its tree ready
                groveCarry[g] = 0;
                sprouted = true;
            }
            return sprouted;
        }

        void StampNodeTiles()
        {
            nodeOnTile = nodeOnTile ?? new bool[Grid.CellCount];
            Array.Clear(nodeOnTile, 0, nodeOnTile.Length);
            for (int s = 0; s < Nodes.High; s++)
                if (Nodes.IsAlive(s) && Nodes.items[s].Kind >= 0) MarkNodeTiles(Nodes.items[s].Pos, Nodes.items[s].Radius);
        }

        void MarkNodeTiles(Vec2 pos, float radius)
        {
            NodeBox(pos, radius, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (NodeHolds(pos, radius, y * Grid.Width + x)) nodeOnTile[y * Grid.Width + x] = true;
        }

        /// <summary>Every tile a tree at pos would hold is free to sprout on, and inside the map.</summary>
        bool SproutFits(Vec2 pos, float radius)
        {
            if (!Grid.InMap(pos)) return false;
            NodeBox(pos, radius, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (NodeHolds(pos, radius, y * Grid.Width + x) && !SproutFree(y * Grid.Width + x)) return false;
            return true;
        }

        /// <summary>
        /// A new tree one tree's width from a standing one of the grove (a tree of radius 1 holds 2 by 2 tiles, so it lands 2 tiles away,
        /// on the same corner grid), on ground where every tile it would hold is free and shutting them costs no road end its way.
        /// </summary>
        bool Sprout(int grove, EventBuffer events)
        {
            sproutSpots.Clear();
            int parent = -1;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s) || Nodes.items[s].Grove != grove || Nodes.items[s].Remaining < 1f) continue;
                parent = s;
                ref readonly Node t = ref Nodes.items[s];
                float step = Math.Max(1, (int)Math.Round(2f * t.Radius / Grid.CellSize)) * Grid.CellSize;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        var at = new Vec2(t.Pos.x + dx * step, t.Pos.y + dy * step);
                        bool seen = false;
                        for (int i = 0; i < sproutSpots.Count && !seen; i++) seen = Vec2.DistSq(sproutSpots[i], at) < 1e-4f;
                        if (!seen && SproutFits(at, t.Radius)) sproutSpots.Add(at);
                    }
            }
            if (parent < 0) return false;
            float radius = Nodes.items[parent].Radius;
            // A spot that would cost an open road end its way to the goal stays free, for now.
            int pick = -1;
            while (pick < 0 && sproutSpots.Count > 0)
            {
                int i = Rng.NextInt(sproutSpots.Count);
                HeldBox(sproutSpots[i], radius, out int x0, out int y0, out int x1, out int y1);
                if (RoadsHold(x0, y0, x1, y1)) pick = i;
                else sproutSpots.RemoveAt(i);
            }
            if (pick < 0) return false;
            var spot = sproutSpots[pick];
            ref readonly Node p = ref Nodes.items[parent];
            int id = AddNode(p.Kind, p.Item, spot, p.Radius, p.MaxAmount, p.Purity);
            Nodes.TryResolve(id, out int made);
            ref Node n = ref Nodes.items[made];
            n.RegrowPerSecond = p.RegrowPerSecond; n.MaxAmount = p.MaxAmount; n.SecondsPerItem = p.SecondsPerItem; n.Grove = grove;
            MarkNodeTiles(spot, n.Radius);
            events.Add(CoreEvents.NodeSprouted, id, n.Item, 0, 0, n.Pos);
            return true;
        }

        /// <summary>Ground with nothing on it: no node, nothing built, no wall on its edges, nobody of ours standing there.</summary>
        bool SproutFree(int cell)
        {
            if (nodeOnTile[cell] || !Buildable(cell) || !TileEmpty(cell)) return false;
            for (int side = 0; side < 4; side++)
            {
                int n = Neighbour(cell, side);
                if (n >= 0 && Grid.EdgeWall(cell, n) != 0) return false;
            }
            for (int s = 0; s < Units.High; s++)
                if (Units.IsAlive(s) && Grid.CellOf(new Vec2(Units.x[s], Units.y[s])) == cell) return false;
            return true;
        }
    }
}
