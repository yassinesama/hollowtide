using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Which way a belt flows: drawn backwards or not, what its ends say, whether it is fed.
    public sealed partial class World
    {
        // ----- which way a belt flows -----

        /// <summary>
        /// A belt flows from what gives to what takes, whichever way it was drawn. True when its two end tiles say first and last are the
        /// wrong way round: more of them speak for the other direction. No word from either end, or a tie, keeps the order drawn.
        /// </summary>
        /// <param name="firstSaysOwn">13 Nov evening (PlaceBelt.PressedOn 0): the first end speaks only for what stands on its own tile, not for the
        /// buildings beside it. lastSaysOwn: the same for the last end (ReleasedOn 0).</param>
        public bool BeltDrawnBackwards(int first, int last, bool firstSaysOwn = false, bool lastSaysOwn = false)
        {
            bool firstGives, firstTakes, lastGives, lastTakes;
            if (firstSaysOwn) TileSays(first, out firstGives, out firstTakes); else EndSays(first, out firstGives, out firstTakes);
            if (lastSaysOwn) TileSays(last, out lastGives, out lastTakes); else EndSays(last, out lastGives, out lastTakes);
            // 12 Nov (the router's sawmill to a fed junction, refused no_input after it was turned round): drawn from a building that gives into
            // a junction with a free side, it runs as drawn; a junction takes on any free side, fed or not.
            if (firstGives && buildingAt[first] > 0 && buildingAt[last] > 0 && IsJunction(buildingAt[last] - 1))
                for (int s = 0; s < 4; s++) if (SideFree(buildingAt[last] - 1, s)) return false;
            int along = (firstGives ? 1 : 0) + (lastTakes ? 1 : 0), against = (firstTakes ? 1 : 0) + (lastGives ? 1 : 0);
            return against > along;
        }

        /// <summary>
        /// What a tile says about a belt ending on it. Gives: a building that gives, a fed fork, a belt's open end. Takes: a building that
        /// takes, the first tile of a belt. A fork nothing feeds, or a belt tile with both a feeder and a way on, says nothing. An empty tile
        /// speaks for what touches it: a building's side, a fed fork.
        /// </summary>
        public void EndSays(int cell, out bool gives, out bool takes)
        {
            gives = takes = false;
            if (TileSays(cell, out gives, out takes)) return;
            for (int s = 0; s < 4; s++)
            {
                int n = Neighbour(cell, s);
                if (n < 0) continue;
                if (forkAt[n] > 0 && ForkFed(forkAt[n] - 1)) gives = true;
                if (buildingAt[n] == 0) continue;
                int b = buildingAt[n] - 1;
                bool free = SideFree(b, Opposite(s));
                if (IsJunction(b)) { gives |= free; takes |= free && !JunctionFed(b); continue; }
                gives |= GivesOn(b, Opposite(s)) && free;
                takes |= TakesOn(b, Opposite(s)) && free;
            }
        }

        /// <summary>
        /// 12 Nov (world drew belt start caps from its own guess): something feeds this belt tile on its in side (a belt behind or on a flank,
        /// a building or fork giving into it). False: the belt starts here (draw its cap). False off a belt; a bridge tile always true.
        /// </summary>
        public bool BeltFedAt(Vec2 pos)
        {
            if (!Grid.InMap(pos)) return false;
            int c = Grid.CellOf(pos);
            if (beltAt[c] == 0) return false;
            if (bridgeAt[c] > 0) return true;
            TileSays(c, out _, out bool takes);
            return !takes;
        }

        /// <summary>The same, for what stands on the tile itself. False when nothing does.</summary>
        public bool TileSays(int cell, out bool gives, out bool takes)
        {
            gives = takes = false;
            if (buildingAt[cell] > 0)
            {
                int b = buildingAt[cell] - 1, k = Buildings.items[b].Kind;
                gives = GivesOutput(k); takes = TakesInput(k);
                if (IsJunction(b)) takes = !JunctionFed(b); // fed, a belt flows out of it like out of a fed fork; not yet, the way it was drawn
                return true;
            }
            if (forkAt[cell] > 0) { gives = ForkFed(forkAt[cell] - 1); return true; }
            int o = TileOut(cell);
            if (o < 0) return false;
            if (bridgeAt[cell] > 0) return true; // two belts run through it: it says nothing
            bool hasNext = TileHasNext(cell, o), fed = false;
            for (int s = 0; s < 4; s++)
            {
                if (s == o) continue;
                int n = Neighbour(cell, s);
                if (FedFrom(cell, s) || FreeGiverOn(cell, s) || (n >= 0 && forkAt[n] > 0)) fed = true;
            }
            gives = !hasNext;
            takes = !fed;
            return true;
        }

        /// <summary>
        /// Something really feeds this fork: a building, a belt that does not come out of a dead fork, or the fork before it in a chain. The
        /// chain links alone do not tell: a belt out of a dead fork makes the next fork count as fed, and that one then lists the dead fork
        /// as its follower. A loop feeds nothing.
        /// </summary>
        bool ForkFed(int fork, int depth = 0)
        {
            if (depth > 64) return false;
            int c = Splitters.items[fork].Cell;
            for (int s = 0; s < 4; s++)
            {
                int n = Neighbour(c, s);
                if (n < 0) continue;
                if (buildingAt[n] > 0 && GivesOn(buildingAt[n] - 1, Opposite(s))) return true;
                if (OutOn(n, Opposite(s)) == Opposite(s) && BeltFed(n, Opposite(s), depth + 1)) return true;
            }
            int up = Splitters.items[fork].Up;
            return up >= 0 && up != fork && Splitters.IsAlive(up) && ForkFed(up, depth + 1);
        }

        /// <summary>A belt tile is fed unless, walking back up it, it comes out of a dead fork or runs in a loop.</summary>
        bool BeltFed(int cell, int outSide, int depth)
        {
            for (int steps = 0; steps < Grid.CellCount; steps++)
            {
                int side = InSide(cell, outSide);
                int n = Neighbour(cell, side);
                if (n < 0) return true;
                if (forkAt[n] > 0) return ForkFed(forkAt[n] - 1, depth + 1);
                if (OutOn(n, Opposite(side)) != Opposite(side)) return true;
                cell = n;
                outSide = Opposite(side);
            }
            return false;
        }
    }
}
