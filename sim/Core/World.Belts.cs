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
            foreach (int s in ReadySlots())
            {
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
                                if (bare && (Tick + s) % SimTime.TicksPerSecond == 0) b.NodeSlot = CircleNode(b.Pos, FootRadius(b), k.WorkRadius, b.NodeKind, out _, out _);
                                if (b.NodeSlot < 0 || !Nodes.IsAlive(b.NodeSlot)) { b.Stall = StallReason.NodeEmpty; break; }
                            }
                            if ((Tick + s) % SimTime.TicksPerSecond == 0) PullNode(ref b, k, events); if (b.NodeSlot < 0) { b.Stall = StallReason.NodeEmpty; break; }   // FTT-371: a bare node pulls the next one onto its spot
                            ref Node n = ref Nodes.items[b.NodeSlot];
                            b.Stall = n.Remaining < 1f ? StallReason.NodeEmpty : CountedOut(b) >= k.OutputCap ? StallReason.OutputFull : StallReason.None;
                            // Waiting with its item: the next one starts from nothing once that one leaves (a full cycle, its usual spacing).
                            if (b.Stall == StallReason.OutputFull) { b.ExtractCarry = 0; b.Progress = 0; }
                            if (b.Stall == StallReason.None && b.Paused && b.ExtractCarry <= 0f) { b.Stall = StallReason.Paused; b.Progress = 0; } // paused: no new item; one under way finishes
                            if (b.Stall != StallReason.None) break;
                            b.ExtractCarry += dt * GatherSpeed(b, k) * n.Purity / Math.Max(0.01f, n.SecondsPerItem > 0 ? n.SecondsPerItem : k.SecondsPerItem);
                            b.Progress = b.ExtractCarry;
                            while (b.ExtractCarry >= 1f && n.Remaining >= 1f && CountedOut(b) < k.OutputCap)
                            {
                                b.ExtractCarry -= 1f;
                                if (!Unlimited(n.Kind)) n.Remaining -= 1f;   // 14 Nov: a deposit never runs out
                                b.Out[n.Item]++;
                                b.OutTotal++;
                                Stats.ItemsProduced++;
                                CountRate(ref b, 0, n.Item, 1);
                                events.Add(CoreEvents.ItemProduced, b.Id, n.Item, 0, 1, b.Pos);
                                if (n.Remaining < 1f) events.Add(CoreEvents.NodeEmptied, n.Id, n.Item, b.Id, 0, n.Pos);
                                if (b.Paused) { b.ExtractCarry = 0f; b.Progress = 0f; break; }
                            }
                            break;
                        }
                    case BuildingRole.Refiner:
                    case BuildingRole.Barracks:
                        StepRecipe(ref b, k, events); StepLaneTwo(ref b, k, events);   // rules 148: the second cutter, when lane two is open
                        break;
                    default:
                        StepGivers(ref b, k, dt);   // the unloader, and from rules 123 a store with its own stock
                        break;
                }
            }
        }

        /// <summary>Nothing vanishes: the item leaves the pile into the unloader's output, and dismantling it hands that back.</summary>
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
            if (PassesThrough(k))
            {
                // 15 Nov, rules 14: a sawmill left standing from before one wood hands on what it took, one item a tick, as it came.
                if (b.Paused) { b.Stall = StallReason.Paused; return; }
                int it = FirstStocked(b.Stock);
                if (it < 0) { b.Stall = StallReason.NoInput; return; }
                if (CountedOut(b) >= k.OutputCap) { b.Stall = StallReason.OutputFull; return; }
                b.Stall = StallReason.None;
                b.Stock[it]--; b.StockTotal--; b.Out[it]++; b.OutTotal++;
                CountRate(ref b, 1, it, 1); CountRate(ref b, 0, it, 1);
                return;
            }
            if (b.Recipe < 0 && b.Paused) { b.Stall = StallReason.Paused; return; } // paused: no new batch (one under way finishes below)
            if (b.Recipe < 0)
            {
                bool capped = false, outFull = false;
                // A maker picks the most advanced recipe whose inputs are all here (they are listed simplest first). A barracks takes turns
                // (9 Nov): of those ready, the one it started least recently, the more advanced on a tie.
                bool turns = k.Role == BuildingRole.Barracks && b.RecipeStartedAt != null && b.RecipeStartedAt.Length == k.Recipes.Length;
                int pick = k.Garrison ? GarrisonPick(b, k) : -1;   // FTT-307: a garrison makes in its list's order (World.Garrison.cs)
                for (int r = k.Garrison ? -1 : k.Recipes.Length - 1; r >= 0; r--)
                {
                    var rec = k.Recipes[r];
                    bool ok = RecipeOpen(rec);
                    for (int i = 0; i < rec.In.Length; i++) if (b.Stock[rec.In[i]] < rec.InCount[i]) { ok = false; break; }
                    if (!ok) continue;
                    if (rec.UnitKind >= 0 && (OrdinaryUnitCount >= UnitCap || Units.slots.IsFull)) { capped = true; continue; }
                    // 10 Nov: a recipe whose output would not fit is not started, so no input is used for something that cannot come out.
                    if (rec.UnitKind < 0 && CountedOut(b) + OutCountOf(rec) > k.OutputCap) { outFull = true; continue; }
                    if (pick < 0 || (turns && b.RecipeStartedAt[r] < b.RecipeStartedAt[pick])) pick = r;
                    if (!turns) break;
                }
                if (pick >= 0)
                {
                    var rec = k.Recipes[pick];
                    for (int i = 0; i < rec.In.Length; i++) { b.Stock[rec.In[i]] -= rec.InCount[i]; b.StockTotal -= rec.InCount[i]; CountRate(ref b, 1, rec.In[i], rec.InCount[i]); }
                    b.Recipe = pick;
                    b.Progress = 0;
                    if (turns) b.RecipeStartedAt[pick] = ++b.RecipeTurn;
                }
                if (b.Recipe < 0) { b.Stall = capped ? StallReason.UnitCap : outFull ? StallReason.OutputFull : HoldsUnmatchedPair(b, k) ? StallReason.NoRecipe : StallReason.NoInput; return; }
            }
            b.Stall = StallReason.None;
            var cur = k.Recipes[b.Recipe];
            b.Progress += SimTime.Dt * MakerSpeed(b, k) /Math.Max(0.01f, cur.Seconds);
            if (b.Progress < 1f) return;
            b.Progress = 1f;
            if (cur.UnitKind >= 0)
            {
                if (!k.Garrison && OrdinaryUnitCount >= UnitCap) { b.Stall = StallReason.UnitCap; return; } // wait for room (a garrison's soldiers are not counted)
                // Spread at the rally point (9 Nov: three units on one spot looked like one): the n-th of this building's living units stands on a spiral round it.
                int made = 0;
                for (int s = 0; s < Units.High; s++) if (Units.IsAlive(s) && Units.madeBy[s] == b.Id) made++;
                float angle = made * 2.3999632f, radius = made == 0 ? 0f : 0.8f + 0.3f * (made / 6);
                var spot = new Vec2(b.Rally.x + DetMath.Cos(angle) * radius, b.Rally.y + DetMath.Sin(angle) * radius);
                if (!Grid.InMap(spot) || Grid.Solid(Grid.CellOf(spot), lakesFrozen)) spot = b.Rally;
                int id = SpawnUnit(ArmsFor(b, k, cur.UnitKind), b.Pos, spot);   // FTT-330: the better unit when its arms are in (World.Garrison.Arms.cs)
                if (id == 0) return;
                Units.TryResolve(id, out int us);
                Units.madeBy[us] = b.Id; if (k.Garrison) { MarkSoldier(id, b.Id); TakeArms(ref b, k, Units.kind[us]); }
                events.Add(CoreEvents.UnitMade, id, Units.kind[us], b.Id, 0, b.Pos);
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
                    CountRate(ref b, 0, cur.Out[i], cur.OutCount[i]);
                    events.Add(CoreEvents.ItemProduced, b.Id, cur.Out[i], 0, cur.OutCount[i], b.Pos);
                }
            }
            b.Recipe = -1;
            b.Progress = 0;
        }

        static bool UsedByAny(BuildingKind k, int item)
        {
            for (int r = 0; r < k.Recipes.Length; r++) if (k.Recipes[r].Uses(item)) return true;
            return false;
        }

        static int OutCountOf(Recipe rec)
        {
            int n = 0;
            for (int i = 0; i < rec.OutCount.Length; i++) n += rec.OutCount[i];
            return n;
        }

        /// <summary>Can this building take one of this item right now?</summary>
        public bool Accepts(in Building b, int item)
        {
            if (b.Wrecked || b.Rising) return false;
            if (Hooks.NothingTakes(this, item)) return false;   // rules 86: it blocks the belt it rides until a filter turns it aside
            var k = Tables.Buildings[b.Kind];
            switch (k.Role)
            {
                case BuildingRole.Tower:
                    if (!ItemOpen(item)) return false;
                    if (k.FeedByItem[item] == null) return false;
                    // A store feed: room for one item's shots. Otherwise one hopper per ammo kind, each up to hopperMax.
                    if (k.FeedByItem[item].StoreMax > 0) return b.Shots[item] + k.FeedByItem[item].ShotsPerItem <= StoreOf(b, k, item);
                    return b.Stock[item] < k.HopperMax;
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                    if (b.Paused) return false; // 11 Nov: a paused maker takes nothing, so its belt backs up
                    // 10 Nov: a barracks at the unit cap takes nothing more, so the belt backs up instead of filling it for units it cannot send out.
                    if (k.Garrison) return GarrisonTakes(b, k, item); if (k.Role == BuildingRole.Barracks && OrdinaryUnitCount >= UnitCap) return false;
                    if (PassesThrough(k)) return (item == WoodItem || UsedByAny(k, item)) && b.Stock[item] < k.CapOf(item);
                    for (int r = 0; r < k.Recipes.Length; r++)
                        if (k.Recipes[r].Uses(item) && RecipeOpen(k.Recipes[r])) return b.Stock[item] < k.CapOf(item);
                    return false;
                case BuildingRole.Storehouse:
                    return StoreTakes(b, k, item);
                case BuildingRole.Sink:
                    for (int i = 0; i < k.Accepts.Length; i++) if (k.Accepts[i] == item) return true;
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>Hands one item to a building. Returns false (and keeps nothing) when it does not take it.</summary>
        public bool Insert(ref Building b, int item, EventBuffer events) => Insert(ref b, item, events, b.Pos);

        /// <summary>The same, from a place (17 Nov, world: the belt tile it left, so the hop into a tower can be drawn).</summary>
        public bool Insert(ref Building b, int item, EventBuffer events, Vec2 from)
        {
            if (LaneTwoTakes(ref b, item, events, from) is bool lane2) return lane2; if (!Accepts(b, item)) return false;   // rules 148: an item for lane two goes to its own stock
            b.ArrivedTick = Tick;
            var bk = Tables.Buildings[b.Kind];
            var role = bk.Role;
            if (role == BuildingRole.Tower && bk.FeedByItem[item].StoreMax > 0)
            {
                // Into a store: the item turns into its shots at once.
                b.Shots[item] += bk.FeedByItem[item].ShotsPerItem; b.ArrivedThisTick += bk.FeedByItem[item].ShotsPerItem; // counted in shots
                b.Ammo = BestAmmo(b, bk);
                events.Add(CoreEvents.ItemArrived, b.Id, item, 0, 1, from);   // 17 Nov (world): a store feed says so too, Pos where it came from
                return true;
            }
            if (role == BuildingRole.Storehouse) PutInStore(ref b, bk, item); else if (item == bk.FedItem && bk.Garrison) FedOne(b.Id, bk);   // FTT-324: eaten as it comes
            else
            {
                b.Stock[item]++;
                b.StockTotal++;
                if (role == BuildingRole.Tower) { b.ArrivedThisTick += bk.FeedByItem[item].ShotsPerItem; b.Ammo = BestAmmo(b, Tables.Buildings[b.Kind]); }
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
                if (b.OutTotal == 0 && !LaneTwoHolds(b)) continue;
                for (int tries = 0; tries < b.OutWayCount && (b.OutTotal > 0 || LaneTwoHolds(b)); tries++)
                {
                    var way = b.OutWays[b.OutRoundRobin % b.OutWayCount];
                    bool two = WayIsLaneTwo(b, way); int item = two ? LaneTwoFirst(b) : FirstGiveable(b);   // rules 148: each lane gives on its own exit
                    if (TurnWaits(b, item, two)) break;   // rules 153: all it holds waits for its hand-over; the turn stays with this way
                    b.OutRoundRobin++;
                    // 13 Nov (ui's seed 7, tower 2 starved for 3 minutes): a touching junction pulls the item itself (StepMerges, after this). Its turn
                    // used to be skipped for the next belt, so beside other belts it got nothing until they all filled. On its turn the item waits for it.
                    if (IntoJunction(way)) break;
                    if (item < 0 || !GiveOut(way, item, spacing, b.Pos, events)) continue;
                    if (two) TakeLaneTwoOut(b, item); else { b.Out[item]--;
                    b.OutTotal--; }
                    // 10 Nov: the out hop plays when the item really leaves, never for one still inside.
                    int to = way.Kind == OutWayKind.BeltStart ? BeltPieces.IdOf(way.Slot) : way.Kind == OutWayKind.Fork ? Splitters.IdOf(way.Slot) : Buildings.IdOf(way.Slot);
                    var at = way.Kind == OutWayKind.BeltStart ? BeltPieces.items[way.Slot].From : way.Kind == OutWayKind.Fork ? Splitters.items[way.Slot].Pos : Buildings.items[way.Slot].Pos;
                    events.Add(CoreEvents.ItemOut, b.Id, item, to, 1, at);
                }
            }

            // 2. Forks slide their items across the tile and pass them to the next free way, taking turns.
            float crossStep = Tables.Belt.Speed * BeltSpeedScale * dt;
            for (int s = 0; s < Splitters.High; s++)
            {
                if (!Splitters.IsAlive(s)) continue;
                StepFork(s, crossStep, spacing, events);
            }

            // 2b. Merges take, in turn, from whatever feeds them and give to whatever they feed (World.ForkChain.cs).
            StepMerges(spacing, dt, events);

            // 3. Items move forward. The front item of a piece tries to leave; the others keep their spacing.
            // 14 Nov evening (shift-sound reading the belts for Yassine's page): in slot order (the order he built in) an item handed on to a tile
            // stepped later moved twice that tick. From level 9 the tiles step downstream first (BeltOrderFresh), so a hand over never moves twice.
            bool headFirst = Rules >= RulesRouterFlow;
            if (headFirst) BeltOrderFresh();
            int beltSteps = headFirst ? beltOrderCount : BeltPieces.High;
            for (int k = 0; k < beltSteps; k++)
            {
                int p = headFirst ? beltOrder[k] : k;
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                if (piece.BurnLeft > 0)
                {
                    piece.BurnLeft -= dt;
                    piece.Hp -= piece.BurnDps * dt; // a breath's fire eats the tile; a walker's only stops it
                    if (piece.BurnLeft <= 0) piece.BurnDps = 0;
                    piece.Stopped = piece.ItemCount > 0;
                    continue;
                }
                if (piece.ItemCount == 0) { piece.Stopped = false; continue; }
                // 18 Nov, rules 43 (Yassine, his abbey run 22:04: towers beside a stopped belt of wood took nothing until he cut the belt): a
                // tower beside the tile takes its front item whether it moves or not, a line backed up or ending open included.
                if (Rules >= RulesStillTake && !piece.Bridge && piece.NextType != BeltNext.None && SideTake(ref piece, piece.Head, bi.item[piece.Head], events) && piece.ItemCount == 0) { piece.Stopped = false; continue; }
                float step = piece.Speed * BeltSpeedScale * dt;
                float limit = piece.Length;
                // A stopped tile ahead: its last item is the one to keep a spacing from, over the edge between the two tiles.
                if (piece.NextType == BeltNext.Piece && BeltPieces.items[piece.NextSlot].ItemCount > 0)
                {
                    float tail = bi.dist[BeltPieces.items[piece.NextSlot].Tail];
                    if (tail < spacing) limit = piece.Length - (spacing - tail);
                }
                int it = piece.Head;
                bool front = true;
                piece.Stopped = false;
                while (it != -1)
                {
                    int behind = bi.next[it];
                    float d = bi.dist[it] + step;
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
                    if (d > limit) { d = limit; if (front) piece.Stopped = true; }
                    if (d < bi.dist[it]) d = bi.dist[it]; // never roll backwards
                    bi.dist[it] = d;
                    limit = d - spacing;
                    front = false;
                    it = behind;
                }
            }
        }

        /// <summary>Level 9's belt step order: live belt tiles, downstream first (a tile before the tile that gives into it). Remade after a relink.</summary>
        [SaveAdded] int[] beltOrder, beltDepth;
        [SaveAdded] int beltOrderCount, beltOrderVersion = -1, beltOrderHigh;

        void BeltOrderFresh()
        {
            int high = BeltPieces.High;
            if (beltOrder != null && beltOrderVersion == LinkVersion && beltOrderHigh == high) return;
            if (beltOrder == null || beltOrder.Length < high) { beltOrder = new int[Math.Max(64, high * 2)]; beltDepth = new int[beltOrder.Length]; }
            for (int p = 0; p < high; p++) beltDepth[p] = -1;
            // Each tile's distance from the end of its line, following each line to a tile already known, a tile it does not give into, or itself.
            for (int p = 0; p < high; p++)
            {
                if (!BeltPieces.IsAlive(p) || beltDepth[p] >= 0) continue;
                int q = p, steps = 0;
                while (BeltPieces.IsAlive(q) && beltDepth[q] < 0 && steps < high)
                {
                    beltDepth[q] = -2;                                                  // on the walk now
                    ref readonly BeltPiece t = ref BeltPieces.items[q];
                    if (t.NextType != BeltNext.Piece || !BeltPieces.IsAlive(t.NextSlot) || beltDepth[t.NextSlot] == -2) break;
                    q = t.NextSlot; steps++;
                }
                int d = BeltPieces.IsAlive(q) && beltDepth[q] >= 0 ? beltDepth[q] : -1;
                // walk again from p, numbering back from the end
                int len = 0; for (int r = p; ; ) { len++; if (r == q) break; r = BeltPieces.items[r].NextSlot; }
                int at = d + len;
                for (int r = p; ; ) { if (beltDepth[r] == -2) beltDepth[r] = at; at--; if (r == q) break; r = BeltPieces.items[r].NextSlot; }
            }
            int n = 0;
            for (int p = 0; p < high; p++) if (BeltPieces.IsAlive(p)) beltOrder[n++] = p;
            for (int i = 0; i < n; i++) beltOrderKeys[i] = (long)beltDepth[beltOrder[i]] << 32 | (uint)beltOrder[i];
            Array.Sort(beltOrderKeys, 0, n);
            for (int i = 0; i < n; i++) beltOrder[i] = (int)(beltOrderKeys[i] & 0xffffffff);
            beltOrderCount = n; beltOrderVersion = LinkVersion; beltOrderHigh = high;
        }
        long[] beltOrderKeys => beltKeys == null || beltKeys.Length < beltOrder.Length ? (beltKeys = new long[beltOrder.Length]) : beltKeys;
        [SaveAdded] long[] beltKeys;

        /// <summary>One item from a building down one of its ways. False when that way cannot take it now.</summary>
        bool GiveOut(OutWay way, int item, float spacing, Vec2 giver, EventBuffer events, float startAt = 0f, bool carried = false)
        {
            switch (way.Kind)
            {
                case OutWayKind.BeltStart:
                    return CanAppend(way.Slot, CarriedSpacing(way.Slot, carried, startAt, spacing)) && AppendItem(way.Slot, item, startAt - CarriedStep(way.Slot, carried), -CarriedStep(way.Slot, carried));   // rules 158: a carried item is not stepped twice
                case OutWayKind.Fork:
                    if (!ForkRoom(way.Slot, spacing)) return false;
                    EnterFork(way.Slot, item, SideNearest(Splitters.items[way.Slot].Pos, Grid.CellSize * 0.5f, giver));
                    return true;
                default:
                    // Straight into the building it touches (a merge pulls for itself instead).
                    return Working(way.Slot) && Tables.Buildings[Buildings.items[way.Slot].Kind].Role != BuildingRole.Merge && (Insert(ref Buildings.items[way.Slot], item, events) || JunctionPass(way.Slot, item, giver, spacing, events));   // rules 154
            }
        }

        static int FirstStocked(int[] counts)
        {
            for (int i = 0; i < counts.Length; i++) if (counts[i] > 0) return i;
            return -1;
        }

        internal bool CanAppend(int pieceSlot, float spacing)
        {
            if (!BeltPieces.IsAlive(pieceSlot)) return false;
            ref readonly BeltPiece p = ref BeltPieces.items[pieceSlot];
            if (p.Rising) return false;
            // Level 9 (router review C3): a hair of rounding no longer holds an item back a whole tick.
            return p.ItemCount == 0 || BeltItems.dist[p.Tail] >= spacing - (Rules >= RulesRouterFlow ? 1e-3f : 0f);
        }

        /// <summary>Adds an item at the back (start) of a piece. False when the belt item store is full: the sender keeps it.</summary>
        internal bool AppendItem(int pieceSlot, int item, float dist, float floor = 0f)
        {
            if (!BeltItems.slots.TryAlloc(out int s, out _)) return false;
            ref BeltPiece p = ref BeltPieces.items[pieceSlot];
            BeltItems.item[s] = item;
            BeltItems.piece[s] = pieceSlot;
            BeltItems.next[s] = -1;
            float maxDist = p.ItemCount == 0 ? p.Length : BeltItems.dist[p.Tail] - Tables.Belt.Spacing;
            BeltItems.dist[s] = Math.Max(floor, Math.Min(dist, maxDist));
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

        /// <summary>Tests: takes the front item off a belt piece and throws it away.</summary>
        internal void DropFrontItem(int pieceSlot)
        {
            ref BeltPiece p = ref BeltPieces.items[pieceSlot];
            if (p.ItemCount == 0) return;
            int h = p.Head;
            PopHead(ref p);
            BeltItems.slots.Free(h);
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
            // A belt running on past a tower (not an open end beside one: 12 Nov, "to feed it, draw the end into it").
            if (Rules >= RulesTowerSideTake && !piece.Bridge && piece.NextType != BeltNext.None && SideTake(ref piece, it, item, events)) return true;
            switch (piece.NextType)
            {
                case BeltNext.Building:
                    {
                        if (!Buildings.IsAlive(piece.NextSlot)) return false;
                        ref Building b = ref Buildings.items[piece.NextSlot];
                        if (!Insert(ref b, item, events, piece.Pos) && !PassOn(ref b, item, events, piece.Pos)) return false;   // rules 154: a refiner never blocks its entry
                        PopHead(ref piece);
                        BeltItems.slots.Free(it);
                        return true;
                    }
                case BeltNext.Splitter:
                    {
                        if (!Splitters.IsAlive(piece.NextSlot)) return false;
                        if (!ForkRoom(piece.NextSlot, Tables.Belt.Spacing)) return false;
                        EnterFork(piece.NextSlot, item, piece.To);
                        PopHead(ref piece);
                        BeltItems.slots.Free(it);
                        return true;
                    }
                case BeltNext.Piece:
                    {
                        int q = piece.NextSlot;
                        if (!CanAppend(q, Tables.Belt.Spacing)) return false;
                        int me = BeltItems.piece[it];
                        // Two feeders on one tile (its own belt and a side join, 9 Nov): the one that went last waits while the other has an item ready.
                        if (BeltPieces.items[q].LastFromPlus1 == me + 1 && OtherFeederWaiting(q, me)) return false;
                        // Move the same item slot onto the next piece.
                        PopHead(ref piece);
                        ref BeltPiece next = ref BeltPieces.items[q];
                        next.LastFromPlus1 = me + 1;
                        BeltItems.piece[it] = q;
                        BeltItems.next[it] = -1;
                        float maxDist = next.ItemCount == 0 ? next.Length : BeltItems.dist[next.Tail] - Tables.Belt.Spacing;
                        BeltItems.dist[it] = Math.Max(0f, Math.Min(overflow, maxDist));
                        if (next.ItemCount == 0) { next.Head = it; next.Tail = it; }
                        else { BeltItems.next[next.Tail] = it; next.Tail = it; }
                        next.ItemCount++;
                        return true;
                    }
                default:
                    // rules 86: an item nothing takes falls off at an open end (a filter's spur leading nowhere clears it)
                    if (piece.NextType == BeltNext.None && Hooks.NothingTakes(this, item))
                    {
                        Hooks.FellOffBelt(this, BeltPieces.IdOf(BeltItems.piece[it]), item, piece.Pos, events);
                        PopHead(ref piece);
                        BeltItems.slots.Free(it);
                        return true;
                    }
                    return false;
            }
        }

        /// <summary>
        /// 17 Nov, rules 23 (Yassine's choice B): a tower beside this tile (not the tile it comes from, not the one it gives to) takes the item when it
        /// has room for it; a full store lets it go on down the belt, so one line can run past several towers to a store or the fire.
        /// </summary>
        bool SideTake(ref BeltPiece piece, int it, int item, EventBuffer events)
        {
            for (int side = 0; side < 4; side++)
            {
                if (side == piece.In || side == piece.Out) continue;
                int n = Neighbour(piece.Cell, side);
                if (n < 0) continue;
                int bs = BuildingOn(n);
                if (bs < 0 || !Buildings.IsAlive(bs)) continue;
                ref Building b = ref Buildings.items[bs];
                if ((Tables.Buildings[b.Kind].Role != BuildingRole.Tower && item != Tables.Buildings[b.Kind].FedItem) || !Insert(ref b, item, events, piece.Pos)) continue;   // FTT-324: a fed barracks takes its fed item from beside it too
                PopHead(ref piece);
                BeltItems.slots.Free(it);
                return true;
            }
            return false;
        }

        /// <summary>Another belt piece ending on this one has its front item at its end, waiting to hand over.</summary>
        bool OtherFeederWaiting(int target, int me)
        {
            int cell = BeltPieces.items[target].Cell;
            for (int side = 0; side < 4; side++)
            {
                int n = Neighbour(cell, side);
                if (n < 0 || beltAt[n] == 0) continue;
                int p = beltAt[n] - 1;
                if (p == me || !BeltPieces.IsAlive(p)) continue;
                ref readonly BeltPiece f = ref BeltPieces.items[p];
                if (f.NextType == BeltNext.Piece && f.NextSlot == target && f.ItemCount > 0 && BeltItems.dist[f.Head] >= f.Length - Tables.Belt.Spacing - 1e-3f) return true; // held back a spacing from the tile ahead counts as waiting
            }
            return false;
        }

        /// <summary>Where a belt item is on the map right now: along the curve from the side it came in by, past the centre, to the side it leaves by.</summary>
        public Vec2 BeltItemPosition(int itemSlot)
        {
            ref readonly BeltPiece p = ref BeltPieces.items[BeltItems.piece[itemSlot]];
            float t = p.Length > 0 ? BeltItems.dist[itemSlot] / p.Length : 0, u = 1f - t;
            return new Vec2(u * u * p.From.x + 2 * u * t * p.Pos.x + t * t * p.To.x, u * u * p.From.y + 2 * u * t * p.Pos.y + t * t * p.To.y);
        }
    }
}
