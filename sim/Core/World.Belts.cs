using System;

namespace Hollowtide.Core
{
    // Extractors, refiners, barracks, belts and splitters. Rule: an item never vanishes.
    // A belt whose front item cannot leave stops, and everything behind it bunches up at the spacing: a stopped belt is a full belt.
    public sealed partial class World
    {
        void StepProduction(EventBuffer events)
        {
            float dt = SimTime.Dt;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref Building b = ref Buildings.items[s];
                var k = Tables.Buildings[b.Kind];
                switch (k.Role)
                {
                    case BuildingRole.Extractor:
                        {
                            if (k.WorkRadius > 0 && b.NodeKind >= 0)
                            {
                                // Working a circle: when the node it works is bare (or gone), the nearest other with something left, checked once a second.
                                bool bare = b.NodeSlot < 0 || !Nodes.IsAlive(b.NodeSlot) || Nodes.items[b.NodeSlot].Remaining < 1f || Nodes.items[b.NodeSlot].Kind != b.NodeKind;
                                if (bare && (Tick + s) % SimTime.TicksPerSecond == 0) b.NodeSlot = CircleNode(b.Pos, b.Half, k.WorkRadius, b.NodeKind, out _, out _);
                                if (b.NodeSlot < 0 || !Nodes.IsAlive(b.NodeSlot)) { b.Stall = StallReason.NodeEmpty; break; }
                            }
                            if (b.NodeSlot < 0) break;
                            ref Node n = ref Nodes.items[b.NodeSlot];
                            b.Stall = n.Remaining < 1f ? StallReason.NodeEmpty : b.OutTotal >= k.OutputCap ? StallReason.OutputFull : StallReason.None;
                            // Waiting with its item: the next one starts from nothing once that one leaves (a full cycle, its usual spacing).
                            if (b.Stall == StallReason.OutputFull) { b.ExtractCarry = 0; b.Progress = 0; }
                            if (b.Stall != StallReason.None) break;
                            b.ExtractCarry += dt * n.Purity / Math.Max(0.01f, n.SecondsPerItem > 0 ? n.SecondsPerItem : k.SecondsPerItem);
                            b.Progress = b.ExtractCarry;
                            while (b.ExtractCarry >= 1f && n.Remaining >= 1f && b.OutTotal < k.OutputCap)
                            {
                                b.ExtractCarry -= 1f;
                                n.Remaining -= 1f;
                                b.Out[n.Item]++;
                                b.OutTotal++;
                                Stats.ItemsProduced++;
                                events.Add(CoreEvents.ItemProduced, b.Id, n.Item, 0, 1, b.Pos);
                                if (n.Remaining < 1f) events.Add(CoreEvents.NodeEmptied, n.Id, n.Item, b.Id, 0, n.Pos);
                            }
                            break;
                        }
                    case BuildingRole.Refiner:
                    case BuildingRole.Barracks:
                        StepRecipe(ref b, k, events);
                        break;
                }
            }
        }

        /// <summary>
        /// Two or more different items wait inside, and no recipe takes any two of them together: more of the same will never start
        /// anything (fed A and C when the recipes are A plus B and B plus C).
        /// </summary>
        static bool HoldsUnmatchedPair(in Building b, BuildingKind k)
        {
            int kinds = 0;
            for (int i = 0; i < b.Stock.Length; i++) if (b.Stock[i] > 0) kinds++;
            if (kinds < 2) return false;
            foreach (var rec in k.Recipes)
            {
                int held = 0;
                for (int i = 0; i < rec.In.Length; i++) if (b.Stock[rec.In[i]] > 0) held++;
                if (held >= 2) return false; // some recipe takes two of them: it is only waiting for the rest
            }
            return true;
        }

        void StepRecipe(ref Building b, BuildingKind k, EventBuffer events)
        {
            if (b.Recipe < 0)
            {
                // Pick the most advanced recipe whose inputs are all here (they are listed simplest first).
                for (int r = k.Recipes.Length - 1; r >= 0; r--)
                {
                    var rec = k.Recipes[r];
                    bool ok = true;
                    for (int i = 0; i < rec.In.Length; i++) if (b.Stock[rec.In[i]] < rec.InCount[i]) { ok = false; break; }
                    if (!ok) continue;
                    if (rec.UnitKind >= 0 && (OrdinaryUnitCount >= UnitCap || Units.slots.IsFull)) continue;
                    for (int i = 0; i < rec.In.Length; i++) { b.Stock[rec.In[i]] -= rec.InCount[i]; b.StockTotal -= rec.InCount[i]; }
                    b.Recipe = r;
                    b.Progress = 0;
                    break;
                }
                if (b.Recipe < 0) { b.Stall = HoldsUnmatchedPair(b, k) ? StallReason.NoRecipe : StallReason.NoInput; return; }
            }
            b.Stall = StallReason.None;
            var cur = k.Recipes[b.Recipe];
            b.Progress += SimTime.Dt / Math.Max(0.01f, cur.Seconds);
            if (b.Progress < 1f) return;
            b.Progress = 1f;
            if (cur.UnitKind >= 0)
            {
                if (OrdinaryUnitCount >= UnitCap) { b.Stall = StallReason.OutputFull; return; } // wait for room
                int id = SpawnUnit(cur.UnitKind, b.Pos, b.Rally);
                if (id == 0) return;
                Units.TryResolve(id, out int us);
                Units.madeBy[us] = b.Id;
                events.Add(CoreEvents.UnitMade, id, cur.UnitKind, b.Id, 0, b.Pos);
            }
            else
            {
                int outCount = 0;
                for (int i = 0; i < cur.OutCount.Length; i++) outCount += cur.OutCount[i];
                if (b.OutTotal + outCount > k.OutputCap) { b.Stall = StallReason.OutputFull; return; } // wait until the output belt takes some
                for (int i = 0; i < cur.Out.Length; i++)
                {
                    b.Out[cur.Out[i]] += cur.OutCount[i];
                    b.OutTotal += cur.OutCount[i];
                    Stats.ItemsProduced += cur.OutCount[i];
                    events.Add(CoreEvents.ItemProduced, b.Id, cur.Out[i], 0, cur.OutCount[i], b.Pos);
                }
            }
            b.Recipe = -1;
            b.Progress = 0;
        }

        /// <summary>Can this building take one of this item right now?</summary>
        public bool Accepts(in Building b, int item)
        {
            if (b.Wrecked) return false;
            var k = Tables.Buildings[b.Kind];
            switch (k.Role)
            {
                case BuildingRole.Tower:
                    if (item == k.TipItem) return b.Tips + k.TipPerItem <= k.TipMax;
                    if (k.FeedByItem[item] == null) return false;
                    // A store feed: room for one item's shots. Otherwise one hopper per ammo kind, each up to hopperMax.
                    if (k.FeedByItem[item].StoreMax > 0) return b.Shots[item] + k.FeedByItem[item].ShotsPerItem <= k.FeedByItem[item].StoreMax;
                    return b.Stock[item] < k.HopperMax;
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                    for (int r = 0; r < k.Recipes.Length; r++)
                        if (k.Recipes[r].Uses(item)) return b.Stock[item] < k.InputCap;
                    return false;
                case BuildingRole.Storehouse:
                    return true;
                case BuildingRole.Sink:
                    for (int i = 0; i < k.Accepts.Length; i++) if (k.Accepts[i] == item) return true;
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>Hands one item to a building. Returns false (and keeps nothing) when it does not take it.</summary>
        public bool Insert(ref Building b, int item, EventBuffer events)
        {
            if (!Accepts(b, item)) return false;
            var bk = Tables.Buildings[b.Kind];
            var role = bk.Role;
            if (role == BuildingRole.Tower && (item == bk.TipItem || bk.FeedByItem[item].StoreMax > 0))
            {
                // Into a store: the item turns into its shots (or its tips) at once.
                if (item == bk.TipItem) b.Tips += bk.TipPerItem;
                else { b.Shots[item] += bk.FeedByItem[item].ShotsPerItem; b.ArrivedThisTick += bk.FeedByItem[item].ShotsPerItem; } // counted in shots
                b.Ammo = BestAmmo(b, bk);
                return true;
            }
            if (role == BuildingRole.Storehouse) AddToPile(item, 1, b.Id, b.Pos);
            else
            {
                b.Stock[item]++;
                b.StockTotal++;
                if (role == BuildingRole.Tower) { b.ArrivedThisTick++; b.Ammo = BestAmmo(b, Tables.Buildings[b.Kind]); }
            }
            events.Add(CoreEvents.ItemArrived, b.Id, item, 0, 1, b.Pos);
            return true;
        }

        void StepBelts(EventBuffer events)
        {
            float dt = SimTime.Dt;
            float spacing = Tables.Belt.Spacing;
            var bi = BeltItems;

            // 1. Buildings push their output onto the belts that leave them.
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref Building b = ref Buildings.items[s];
                if (b.OutTotal == 0) continue;
                // Straight into a building pressed against its output (a merge pulls for itself instead).
                if (b.OutInto >= 0 && Working(b.OutInto) && Tables.Buildings[Buildings.items[b.OutInto].Kind].Role != BuildingRole.Merge)
                {
                    int di = FirstStocked(b.Out);
                    if (di >= 0 && Insert(ref Buildings.items[b.OutInto], di, events)) { b.Out[di]--; b.OutTotal--; }
                }
                if (b.OutTotal == 0) continue;
                // Straight into a fork sitting on its output socket.
                if (b.OutSplitter >= 0 && Splitters.IsAlive(b.OutSplitter) && Splitters.items[b.OutSplitter].Held < 0)
                {
                    int fi = FirstStocked(b.Out);
                    if (fi >= 0) { Splitters.items[b.OutSplitter].Held = fi; b.Out[fi]--; b.OutTotal--; }
                }
                if (b.OutTotal == 0 || b.OutPieceCount == 0) continue;
                for (int tries = 0; tries < b.OutPieceCount && b.OutTotal > 0; tries++)
                {
                    int p = b.OutPieces[b.OutRoundRobin % b.OutPieceCount];
                    b.OutRoundRobin++;
                    if (!CanAppend(p, spacing)) continue;
                    int item = FirstStocked(b.Out);
                    if (item < 0 || !AppendItem(p, item, 0f)) continue;
                    b.Out[item]--;
                    b.OutTotal--;
                }
            }

            // 2. Splitters pass their held item to the next free output, taking turns.
            for (int s = 0; s < Splitters.High; s++)
            {
                if (!Splitters.IsAlive(s)) continue;
                ref Splitter sp = ref Splitters.items[s];
                int ways = sp.OutCount + (sp.IntoBuilding >= 0 ? 1 : 0);
                if (sp.Held < 0 || ways == 0) continue;
                for (int tries = 0; tries < ways; tries++)
                {
                    int w = sp.RoundRobin % ways;
                    sp.RoundRobin++;
                    if (w == sp.OutCount)
                    {
                        // The building whose input socket it sits on, as one more way out.
                        if (Buildings.IsAlive(sp.IntoBuilding) && Insert(ref Buildings.items[sp.IntoBuilding], sp.Held, events)) { sp.Held = -1; break; }
                        continue;
                    }
                    int p = sp.Outs[w];
                    if (CanAppend(p, spacing) && AppendItem(p, sp.Held, 0f)) { sp.Held = -1; break; }
                }
            }

            // 2b. Merges: for each free slot at the start of the output belt, the waiting item at the end of the next input in turn
            // (inputs with nothing waiting are skipped). Nothing is held inside; an input whose item cannot go yet simply waits, full belt rule.
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref Building m = ref Buildings.items[s];
                if (Tables.Buildings[m.Kind].Role != BuildingRole.Merge) continue;
                int ways = m.InPieceCount + m.InFromCount;
                bool toBuilding = m.OutInto >= 0 && Working(m.OutInto);
                if (ways == 0 || (m.OutPieceCount == 0 && !toBuilding)) continue;
                // Room on the way out: a free slot on its output belt, or (pressed against a building) one item per belt spacing.
                if (m.Cooldown > 0) { m.Cooldown -= dt; continue; }
                int outP = m.OutPieceCount > 0 ? m.OutPieces[0] : -1;
                if (outP >= 0 && !CanAppend(outP, spacing)) continue;
                for (int tries = 0; tries < ways; tries++)
                {
                    int idx = (m.InRoundRobin + tries) % ways;
                    int item;
                    if (idx < m.InPieceCount)
                    {
                        int p = m.InPieces[idx];
                        if (!BeltPieces.IsAlive(p)) continue;
                        ref BeltPiece inp = ref BeltPieces.items[p];
                        int h = inp.Head;
                        if (h == -1 || BeltItems.dist[h] < inp.Length - 0.02f) continue; // nothing waiting at its end yet
                        item = BeltItems.item[h];
                        if (outP < 0 && !Accepts(Buildings.items[m.OutInto], item)) continue;
                        PopHead(ref inp);
                        BeltItems.slots.Free(h);
                    }
                    else
                    {
                        // A building pressed against one of its inputs (a camp, a refiner): its waiting item.
                        int fs = m.InFrom[idx - m.InPieceCount];
                        if (!Working(fs)) continue;
                        ref Building f = ref Buildings.items[fs];
                        item = FirstStocked(f.Out);
                        if (item < 0 || (outP < 0 && !Accepts(Buildings.items[m.OutInto], item))) continue;
                        f.Out[item]--; f.OutTotal--;
                    }
                    if (outP >= 0) AppendItem(outP, item, 0f);
                    else { Insert(ref Buildings.items[m.OutInto], item, events); m.Cooldown = spacing / Math.Max(0.01f, Tables.Belt.Speed * BeltSpeedScale); }
                    m.InRoundRobin = idx + 1;
                    break;
                }
            }

            // 3. Items move forward. The front item of a piece tries to leave; the others keep their spacing.
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                if (piece.BurnLeft > 0)
                {
                    piece.BurnLeft -= dt;
                    piece.Stopped = piece.ItemCount > 0;
                    continue;
                }
                if (piece.ItemCount == 0) { piece.Stopped = false; continue; }
                float step = piece.Speed * BeltSpeedScale * dt;
                float limit = piece.Length;
                int it = piece.Head;
                bool front = true;
                piece.Stopped = false;
                // A side belt waiting (asked this tick or the last): taking turns, the trunk's items wait one spacing short of the join.
                bool merging = piece.MergeWant >= 0 && piece.MergeWantTick >= Tick - 1;
                if (!merging) { piece.MergeWant = -1; piece.SideTurn = true; }
                float holdAt = piece.MergeWant - spacing;
                while (it != -1)
                {
                    int behind = bi.next[it];
                    float d = bi.dist[it] + step;
                    if (merging)
                    {
                        float was = bi.dist[it];
                        if (piece.SideTurn && was <= holdAt + 1e-4f && d > holdAt) d = holdAt;
                        else if (!piece.SideTurn && was < piece.MergeWant && d >= piece.MergeWant) piece.SideTurn = true; // the trunk had its turn
                    }
                    if (front && d >= piece.Length)
                    {
                        if (HandOver(ref piece, it, d - piece.Length, events))
                        {
                            // Gone from this piece. The item behind becomes the front and may also reach the end next tick.
                            it = behind;
                            continue;
                        }
                        d = piece.Length;
                        piece.Stopped = true;
                    }
                    if (d > limit) d = limit;
                    if (d < bi.dist[it]) d = bi.dist[it]; // never roll backwards
                    bi.dist[it] = d;
                    limit = d - spacing;
                    front = false;
                    it = behind;
                }
            }
        }

        static int FirstStocked(int[] counts)
        {
            for (int i = 0; i < counts.Length; i++) if (counts[i] > 0) return i;
            return -1;
        }

        bool CanAppend(int pieceSlot, float spacing)
        {
            if (!BeltPieces.IsAlive(pieceSlot)) return false;
            ref readonly BeltPiece p = ref BeltPieces.items[pieceSlot];
            return p.ItemCount == 0 || BeltItems.dist[p.Tail] >= spacing;
        }

        /// <summary>Adds an item at the back (start) of a piece. False when the belt item store is full: the sender keeps it.</summary>
        internal bool AppendItem(int pieceSlot, int item, float dist)
        {
            if (!BeltItems.slots.TryAlloc(out int s, out _)) return false;
            ref BeltPiece p = ref BeltPieces.items[pieceSlot];
            BeltItems.item[s] = item;
            BeltItems.piece[s] = pieceSlot;
            BeltItems.next[s] = -1;
            float maxDist = p.ItemCount == 0 ? p.Length : BeltItems.dist[p.Tail] - Tables.Belt.Spacing;
            BeltItems.dist[s] = Math.Max(0f, Math.Min(dist, maxDist));
            if (p.ItemCount == 0) { p.Head = s; p.Tail = s; }
            else { BeltItems.next[p.Tail] = s; p.Tail = s; }
            p.ItemCount++;
            return true;
        }

        /// <summary>Puts an item on a belt piece directly (tools and tests). False when the piece is full there or the store is full.</summary>
        internal bool SeedBeltItem(int pieceId, int item, float dist)
        {
            if (!BeltPieces.TryResolve(pieceId, out int slot)) return false;
            ref readonly BeltPiece p = ref BeltPieces.items[slot];
            if (p.ItemCount > 0 && BeltItems.dist[p.Tail] - Tables.Belt.Spacing < dist - 1e-4f) return false;
            return AppendItem(slot, item, dist);
        }

        /// <summary>Removes the front item of a piece from its queue (does not free it).</summary>
        void PopHead(ref BeltPiece p)
        {
            int h = p.Head;
            p.Head = BeltItems.next[h];
            p.ItemCount--;
            if (p.ItemCount == 0) { p.Head = -1; p.Tail = -1; }
            BeltItems.next[h] = -1;
        }

        /// <summary>Tries to pass the front item of a piece on to what its end touches.</summary>
        bool HandOver(ref BeltPiece piece, int it, float overflow, EventBuffer events)
        {
            int item = BeltItems.item[it];
            switch (piece.NextType)
            {
                case BeltNext.Building:
                    {
                        if (!Buildings.IsAlive(piece.NextSlot)) return false;
                        ref Building b = ref Buildings.items[piece.NextSlot];
                        if (!Insert(ref b, item, events)) return false;
                        PopHead(ref piece);
                        BeltItems.slots.Free(it);
                        return true;
                    }
                case BeltNext.Splitter:
                    {
                        if (!Splitters.IsAlive(piece.NextSlot)) return false;
                        ref Splitter sp = ref Splitters.items[piece.NextSlot];
                        if (sp.Held >= 0) return false;
                        sp.Held = item;
                        PopHead(ref piece);
                        BeltItems.slots.Free(it);
                        return true;
                    }
                case BeltNext.Piece:
                    {
                        int q = piece.NextSlot;
                        if (!CanAppend(q, Tables.Belt.Spacing)) return false;
                        // Move the same item slot onto the next piece.
                        PopHead(ref piece);
                        ref BeltPiece next = ref BeltPieces.items[q];
                        BeltItems.piece[it] = q;
                        BeltItems.next[it] = -1;
                        float maxDist = next.ItemCount == 0 ? next.Length : BeltItems.dist[next.Tail] - Tables.Belt.Spacing;
                        BeltItems.dist[it] = Math.Max(0f, Math.Min(overflow, maxDist));
                        if (next.ItemCount == 0) { next.Head = it; next.Tail = it; }
                        else { BeltItems.next[next.Tail] = it; next.Tail = it; }
                        next.ItemCount++;
                        return true;
                    }
                case BeltNext.Merge:
                    {
                        int q = piece.NextSlot;
                        if (!BeltPieces.IsAlive(q)) return false;
                        ref BeltPiece trunk = ref BeltPieces.items[q];
                        if (!CanInsertAt(q, piece.MergeDist))
                        {
                            // Ask the trunk for a turn: it will hold its items short of the join until this one is in.
                            trunk.MergeWant = piece.MergeDist;
                            trunk.MergeWantTick = Tick;
                            return false;
                        }
                        PopHead(ref piece);
                        InsertAt(q, it, piece.MergeDist);
                        trunk.SideTurn = false; // the trunk's turn next
                        trunk.MergeWant = -1;
                        return true;
                    }
                default:
                    return false;
            }
        }

        /// <summary>Is there room on a piece at this distance (spacing to the items ahead and behind)?</summary>
        bool CanInsertAt(int pieceSlot, float d)
        {
            float spacing = Tables.Belt.Spacing;
            for (int it = BeltPieces.items[pieceSlot].Head; it != -1; it = BeltItems.next[it])
                if (Math.Abs(BeltItems.dist[it] - d) < spacing) return false;
            return true;
        }

        /// <summary>Puts an item into a piece's queue at a distance, keeping the queue ordered front first.</summary>
        void InsertAt(int pieceSlot, int item, float d)
        {
            ref BeltPiece p = ref BeltPieces.items[pieceSlot];
            BeltItems.piece[item] = pieceSlot;
            BeltItems.dist[item] = d;
            int prev = -1, cur = p.Head;
            while (cur != -1 && BeltItems.dist[cur] > d) { prev = cur; cur = BeltItems.next[cur]; }
            BeltItems.next[item] = cur;
            if (prev == -1) p.Head = item; else BeltItems.next[prev] = item;
            if (cur == -1) p.Tail = item;
            p.ItemCount++;
        }

        /// <summary>Where a belt item is on the map right now.</summary>
        public Vec2 BeltItemPosition(int itemSlot)
        {
            ref readonly BeltPiece p = ref BeltPieces.items[BeltItems.piece[itemSlot]];
            float t = p.Length > 0 ? BeltItems.dist[itemSlot] / p.Length : 0;
            return new Vec2(p.From.x + (p.To.x - p.From.x) * t, p.From.y + (p.To.y - p.From.y) * t);
        }
    }
}
