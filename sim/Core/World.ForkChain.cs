using System;

namespace Hollowtide.Core
{
    // Forks and merges pressed together, no belts between: a fork passes items to the fork next to it (1 or 2 m away on a line), a fork
    // on a merge's taking socket feeds the merge, a merge's giving socket on a fork feeds the fork, a merge on a merge feeds it. A chain of
    // forks shares by what lies behind each way, so a column of four forks beside four towers gives each tower a quarter.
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
                // A fork on a merge's taking socket: the merge pulls from it.
                if (sp.IntoBuilding >= 0 && Tables.Buildings[Buildings.items[sp.IntoBuilding].Kind].Role == BuildingRole.Merge)
                {
                    ref Building m = ref Buildings.items[sp.IntoBuilding];
                    if (m.InForkCount < m.InForks.Length) m.InForks[m.InForkCount++] = s;
                    sp.IntoBuilding = -1;
                }
            }
            // Which forks are fed from outside the chain: a belt, a building's exit or a merge.
            if (chainQueue.Length < n) chainQueue = new int[Math.Max(16, n)];
            int head = 0, tail = 0;
            for (int s = 0; s < n; s++)
            {
                if (!Splitters.IsAlive(s)) continue;
                bool fed = false;
                for (int p = 0; p < BeltPieces.High && !fed; p++) if (BeltPieces.IsAlive(p) && BeltPieces.items[p].NextType == BeltNext.Splitter && BeltPieces.items[p].NextSlot == s) fed = true;
                for (int b = 0; b < Buildings.High && !fed; b++) if (Buildings.IsAlive(b) && Buildings.items[b].OutSplitter == s) fed = true;
                if (fed) { Splitters.items[s].Up = s; chainQueue[tail++] = s; } // its own mark: visited, fed from outside
            }
            // Out from the fed forks to their neighbours, each fork once.
            while (head < tail)
            {
                int f = chainQueue[head++];
                var at = Splitters.items[f].Pos;
                for (int o = 0; o < n; o++)
                {
                    if (o == f || !Splitters.IsAlive(o) || Splitters.items[o].Up != -1) continue;
                    var d = Splitters.items[o].Pos - at;
                    bool onLine = (Math.Abs(d.x) < 0.01f && Math.Abs(d.y) <= 2.05f) || (Math.Abs(d.y) < 0.01f && Math.Abs(d.x) <= 2.05f);
                    if (!onLine || d.LengthSq < 0.25f) continue;
                    ref Splitter from = ref Splitters.items[f];
                    if (from.NextCount >= from.Next.Length) break;
                    from.Next[from.NextCount++] = o;
                    Splitters.items[o].Up = f;
                    chainQueue[tail++] = o;
                }
            }
            // Weights, the far end of each chain first (the queue order reversed).
            for (int i = tail - 1; i >= 0; i--)
            {
                ref Splitter sp = ref Splitters.items[chainQueue[i]];
                int w = sp.OutCount + (sp.IntoBuilding >= 0 ? 1 : 0);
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
            int ways = sp.OutCount + 1 + sp.NextCount; // belts, building (slot OutCount), next forks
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
            else if (best == sp.OutCount) { if (Insert(ref Buildings.items[sp.IntoBuilding], item, events)) sp.Held = -1; }
            else { Splitters.items[sp.Next[best - sp.OutCount - 1]].Held = item; sp.Held = -1; }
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
                if (m.OutInto >= 0 && Working(m.OutInto) && Tables.Buildings[Buildings.items[m.OutInto].Kind].Role == BuildingRole.Merge) continue;
                if (m.Cooldown > 0) { m.Cooldown -= dt; continue; }
                int outP = m.OutPieceCount > 0 ? m.OutPieces[0] : -1;
                int outFork = m.OutSplitter >= 0 && Splitters.IsAlive(m.OutSplitter) ? m.OutSplitter : -1;
                int outB = m.OutInto >= 0 && Working(m.OutInto) ? m.OutInto : -1;
                if (outP >= 0) { if (!CanAppend(outP, spacing)) continue; }
                else if (outFork >= 0) { if (Splitters.items[outFork].Held >= 0) continue; }
                else if (outB < 0) continue;
                int item = MergePeek(s, 0, out int way);
                if (item < 0) continue;
                if (outP < 0 && outFork < 0 && !Accepts(Buildings.items[outB], item)) continue;
                MergeTake(s, way, 0);
                if (outP >= 0) AppendItem(outP, item, 0f);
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
            if (w == sp.OutCount) return sp.IntoBuilding >= 0 && Buildings.IsAlive(sp.IntoBuilding) && Accepts(Buildings.items[sp.IntoBuilding], sp.Held) ? 1 : 0;
            ref Splitter next = ref Splitters.items[sp.Next[w - sp.OutCount - 1]];
            return next.Held < 0 ? next.Weight : 0;
        }
    }
}
