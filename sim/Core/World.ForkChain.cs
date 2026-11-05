using System;

namespace Hollowtide.Core
{
    // Forks and merges touching, no belts between: a fork passes items to the fork beside it, a fork touching a merge's taking side feeds
    // the merge, a merge's giving side on a fork feeds the fork, a merge on a merge feeds it. A chain of forks shares by what lies behind
    // each way, so a column of four forks beside four towers gives each tower a quarter.
    public sealed partial class World
    {
        int[] chainQueue = new int[0];

        /// <summary>After the belt links: forks on merges, forks next to forks (fed side first), and every fork's weight.</summary>
        void LinkForkChains()
        {
            int n = Splitters.High;
            for (int s = 0; s < n; s++)
            {
                if (!Splitters.IsAlive(s)) continue;
                ref Splitter sp = ref Splitters.items[s];
                sp.NextCount = 0; sp.Up = -1; sp.Weight = 1;
            }
            // Which forks are fed from outside the chain: a belt, a building's exit or a merge.
            if (chainQueue.Length < n) chainQueue = new int[Math.Max(16, n)];
            int head = 0, tail = 0;
            for (int s = 0; s < n; s++)
            {
                if (!Splitters.IsAlive(s)) continue;
                bool fed = false;
                for (int p = 0; p < BeltPieces.High && !fed; p++) if (BeltPieces.IsAlive(p) && BeltPieces.items[p].NextType == BeltNext.Splitter && BeltPieces.items[p].NextSlot == s) fed = true;
                for (int b = 0; b < Buildings.High && !fed; b++)
                    if (Buildings.IsAlive(b))
                        for (int w = 0; w < Buildings.items[b].OutWayCount && !fed; w++)
                            fed = Buildings.items[b].OutWays[w].Kind == OutWayKind.Fork && Buildings.items[b].OutWays[w].Slot == s;
                if (fed) { Splitters.items[s].Up = s; chainQueue[tail++] = s; } // its own mark: visited, fed from outside
            }
            // Out from the fed forks to their neighbours, each fork once.
            while (head < tail)
            {
                int f = chainQueue[head++];
                for (int side = 0; side < 4; side++)
                {
                    int c = Neighbour(Splitters.items[f].Cell, side);
                    if (c < 0 || forkAt[c] == 0) continue;
                    int o = forkAt[c] - 1;
                    if (Splitters.items[o].Up != -1) continue;
                    ref Splitter from = ref Splitters.items[f];
                    from.Next[from.NextCount++] = o;
                    Splitters.items[o].Up = f;
                    chainQueue[tail++] = o;
                }
            }
            // Weights, the far end of each chain first (the queue order reversed).
            for (int i = tail - 1; i >= 0; i--)
            {
                ref Splitter sp = ref Splitters.items[chainQueue[i]];
                int w = sp.OutCount + sp.IntoCount;
                for (int k = 0; k < sp.NextCount; k++) w += Splitters.items[sp.Next[k]].Weight;
                sp.Weight = Math.Max(1, w);
            }
        }

        /// <summary>
        /// A fork's held item to its next way, sharing by weight (smooth weighted turns among the ways that can take it now): its belts
        /// and its building count one each, a fork after it counts its own weight.
        /// </summary>
        void StepFork(int s, float spacing, EventBuffer events)
        {
            ref Splitter sp = ref Splitters.items[s];
            int ways = sp.OutCount + sp.IntoCount + sp.NextCount; // belts, buildings, next forks
            if (sp.Held < 0) return;
            int total = 0, best = -1;
            for (int w = 0; w < ways; w++)
            {
                int weight = WayWeight(ref sp, w, spacing);
                if (weight <= 0) continue;
                total += weight;
                sp.Credit[w] += weight;
                if (best < 0 || sp.Credit[w] > sp.Credit[best]) best = w;
            }
            if (best < 0) return;
            sp.Credit[best] -= total;
            int item = sp.Held;
            if (best < sp.OutCount) { if (AppendItem(sp.Outs[best], item, 0f)) sp.Held = -1; }
            else if (best < sp.OutCount + sp.IntoCount) { if (Insert(ref Buildings.items[sp.Into[best - sp.OutCount]], item, events)) sp.Held = -1; }
            else { Splitters.items[sp.Next[best - sp.OutCount - sp.IntoCount]].Held = item; sp.Held = -1; }
        }

        /// <summary>
        /// Each merge, when there is room on its way out (a free slot on its belt, a fork with nothing held, a building that takes the
        /// item, one item per belt spacing), takes the waiting item of its next feeder in turn: a belt's front item, a pressed building's
        /// output, a fork's held item, or what a merge pressed into it would give. A merge whose way out is another merge waits to be pulled.
        /// </summary>
        void StepMerges(float spacing, float dt, EventBuffer events)
        {
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref Building m = ref Buildings.items[s];
                if (Tables.Buildings[m.Kind].Role != BuildingRole.Merge) continue;
                if (m.OutWayCount == 0) continue;
                var way = m.OutWays[0]; // one giving side, one way
                if (way.Kind == OutWayKind.Building && Working(way.Slot) && Tables.Buildings[Buildings.items[way.Slot].Kind].Role == BuildingRole.Merge) continue;
                if (m.Cooldown > 0) { m.Cooldown -= dt; continue; }
                int outP = way.Kind == OutWayKind.BeltStart ? way.Slot : -1;
                int outFork = way.Kind == OutWayKind.Fork && Splitters.IsAlive(way.Slot) ? way.Slot : -1;
                int outB = way.Kind == OutWayKind.Building && Working(way.Slot) ? way.Slot : -1;
                if (way.Kind == OutWayKind.BeltSide) { outP = way.Slot; if (!CanInsertAt(outP, BeltPieces.items[outP].Length * 0.5f)) continue; }
                else
                if (outP >= 0) { if (!CanAppend(outP, spacing)) continue; }
                else if (outFork >= 0) { if (Splitters.items[outFork].Held >= 0) continue; }
                else if (outB < 0) continue;
                int item = MergePeek(s, 0, out int feeder);
                if (item < 0) continue;
                if (outP < 0 && outFork < 0 && !Accepts(Buildings.items[outB], item)) continue;
                MergeTake(s, feeder, 0);
                if (way.Kind == OutWayKind.BeltSide) GiveOut(way, item, spacing, events);
                else if (outP >= 0) AppendItem(outP, item, 0f);
                else if (outFork >= 0) Splitters.items[outFork].Held = item;
                else { Insert(ref Buildings.items[outB], item, events); m.Cooldown = spacing / Math.Max(0.01f, Tables.Belt.Speed * BeltSpeedScale); }
            }
        }

        /// <summary>The item a merge would take next and from which of its feeders (its turn order), without taking it; -1 when none waits.</summary>
        int MergePeek(int s, int depth, out int way)
        {
            way = -1;
            ref Building m = ref Buildings.items[s];
            int ways = m.InPieceCount + m.InFromCount + m.InForkCount;
            if (ways == 0 || depth > 8) return -1;
            for (int tries = 0; tries < ways; tries++)
            {
                int idx = (m.InRoundRobin + tries) % ways;
                int item = -1;
                if (idx < m.InPieceCount)
                {
                    int p = m.InPieces[idx];
                    if (!BeltPieces.IsAlive(p)) continue;
                    ref BeltPiece inp = ref BeltPieces.items[p];
                    if (inp.Head != -1 && BeltItems.dist[inp.Head] >= inp.Length - 0.02f) item = BeltItems.item[inp.Head];
                }
                else if (idx < m.InPieceCount + m.InFromCount)
                {
                    int fs = m.InFrom[idx - m.InPieceCount];
                    if (!Working(fs)) continue;
                    if (Tables.Buildings[Buildings.items[fs].Kind].Role == BuildingRole.Merge) item = MergePeek(fs, depth + 1, out _);
                    else item = FirstStocked(Buildings.items[fs].Out);
                }
                else
                {
                    int f = m.InForks[idx - m.InPieceCount - m.InFromCount];
                    if (Splitters.IsAlive(f)) item = Splitters.items[f].Held;
                }
                if (item >= 0) { way = idx; return item; }
            }
            return -1;
        }

        /// <summary>Takes the item MergePeek found from that feeder and moves the merge's turn on.</summary>
        void MergeTake(int s, int way, int depth)
        {
            ref Building m = ref Buildings.items[s];
            int ways = m.InPieceCount + m.InFromCount + m.InForkCount;
            if (way < m.InPieceCount)
            {
                ref BeltPiece inp = ref BeltPieces.items[m.InPieces[way]];
                int h = inp.Head;
                PopHead(ref inp);
                BeltItems.slots.Free(h);
            }
            else if (way < m.InPieceCount + m.InFromCount)
            {
                int fs = m.InFrom[way - m.InPieceCount];
                ref Building f = ref Buildings.items[fs];
                if (Tables.Buildings[f.Kind].Role == BuildingRole.Merge) { MergePeek(fs, depth + 1, out int inner); if (inner >= 0) MergeTake(fs, inner, depth + 1); }
                else { int it = FirstStocked(f.Out); if (it >= 0) { f.Out[it]--; f.OutTotal--; } }
            }
            else Splitters.items[m.InForks[way - m.InPieceCount - m.InFromCount]].Held = -1;
            m.InRoundRobin = way + 1;
        }

        /// <summary>The weight of one of a fork's ways when it can take the held item now, else 0.</summary>
        int WayWeight(ref Splitter sp, int w, float spacing)
        {
            if (w < sp.OutCount) return CanAppend(sp.Outs[w], spacing) ? 1 : 0;
            if (w < sp.OutCount + sp.IntoCount) return Buildings.IsAlive(sp.Into[w - sp.OutCount]) && Accepts(Buildings.items[sp.Into[w - sp.OutCount]], sp.Held) ? 1 : 0;
            ref Splitter next = ref Splitters.items[sp.Next[w - sp.OutCount - sp.IntoCount]];
            return next.Held < 0 ? next.Weight : 0;
        }
    }
}
