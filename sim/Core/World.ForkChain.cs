using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Forks and junctions touching, no belts between: a fork passes items to the fork beside it, a fork touching a junction feeds it, a
    // junction gives into a fork beside it. Since 7 Nov forks are no longer placed (the junction does both); their code stays for old worlds. A chain of forks shares by what lies behind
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
                // The ways changed: what crosses chooses again from the centre.
                for (int i = 0; i < sp.CrossCount; i++)
                {
                    ref ForkItem f = ref sp.Crossing[i];
                    f.Way = -1; f.To = sp.Pos; f.Leg2 = 0; f.Dist = Math.Min(f.Dist, f.Leg1); f.Back = false;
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

        /// <summary>Room for the items of one tile at the belt's spacing, and one more on the way out.</summary>
        ForkItem[] NewCrossing() => new ForkItem[(int)(Grid.CellSize / Math.Max(0.1f, Tables.Belt.Spacing)) + 2];

        /// <summary>Where an item crossing a tile with this centre is now.</summary>
        public static Vec2 CrossPoint(in ForkItem f, Vec2 centre)
        {
            if (f.Dist < f.Leg1) return f.From + (centre - f.From) * (f.Dist / f.Leg1);
            return f.Leg2 > 0 ? centre + (f.To - centre) * Math.Min(1f, (f.Dist - f.Leg1) / f.Leg2) : centre;
        }

        /// <summary>The middle of the side of a square that faces a point beside it.</summary>
        static Vec2 SideNearest(Vec2 pos, float half, Vec2 other)
        {
            float dx = other.x - pos.x, dy = other.y - pos.y;
            if (Math.Abs(dx) > Math.Abs(dy)) return SidePoint(pos, half, dx > 0 ? 1 : 3);
            return SidePoint(pos, half, dy > 0 ? 0 : 2);
        }

        /// <summary>The next item can come in: the last one has gone a spacing, as on a belt.</summary>
        bool ForkRoom(int s, float spacing)
        {
            if (!Splitters.IsAlive(s)) return false;
            ref readonly Splitter sp = ref Splitters.items[s];
            if (sp.Rising) return false;
            return sp.CrossCount == 0 || (sp.CrossCount < sp.Crossing.Length && sp.Crossing[sp.CrossCount - 1].Dist >= spacing);
        }

        void EnterFork(int s, int item, Vec2 from)
        {
            ref Splitter sp = ref Splitters.items[s];
            sp.Crossing[sp.CrossCount++] = new ForkItem { Item = item, From = from, To = sp.Pos, Way = -1, Leg1 = Vec2.Dist(from, sp.Pos) };
        }

        static void DropLead(ForkItem[] items, ref int count)
        {
            count--;
            Array.Copy(items, 1, items, 0, count);
        }

        /// <summary>
        /// A fork's items slide at belt speed. Each one chooses its way at the centre, sharing by weight (smooth weighted turns among the ways
        /// that can take it now): its belts and its building count one each, a fork after it counts its own weight. It waits at the centre
        /// while no way can. At the far side the lead item leaves; if its way has filled since and another can take it, it slides back to the
        /// centre and chooses again, so it never lands on another side without passing the centre.
        /// </summary>
        void StepFork(int s, float step, float spacing, EventBuffer events)
        {
            ref Splitter sp = ref Splitters.items[s];
            if (sp.CrossCount == 0) return;
            for (int i = 0; i < sp.CrossCount; i++)
            {
                ref ForkItem f = ref sp.Crossing[i];
                if (f.Back)
                {
                    f.Dist = Math.Max(f.Leg1, f.Dist - step);
                    f.Back = f.Dist > f.Leg1;
                    if (f.Back) continue;
                }
                float stop = f.Way < 0 ? f.Leg1 : f.Leg1 + f.Leg2;
                if (i > 0) stop = Math.Min(stop, sp.Crossing[i - 1].Dist - spacing);
                if (f.Dist + step <= stop) f.Dist += step;
                else if (stop > f.Dist) f.Dist = stop;
                if (f.Way < 0 && f.Dist >= f.Leg1) ChooseWay(ref sp, ref f, spacing);
            }
            ref ForkItem lead = ref sp.Crossing[0];
            if (lead.Way < 0 || lead.Dist < lead.Leg1 + lead.Leg2) return;
            if (LeaveFork(ref sp, ref lead, spacing, events)) DropLead(sp.Crossing, ref sp.CrossCount);
            else if ((lead.Way < sp.OutCount + sp.IntoCount || WayFull(ref sp, lead.Way)) && OtherWayTakes(ref sp, lead.Way, lead.Item, spacing)) { lead.Way = -1; lead.Back = true; }
        }

        bool OtherWayTakes(ref Splitter sp, int way, int item, float spacing)
        {
            int ways = sp.OutCount + sp.IntoCount + sp.NextCount;
            for (int w = 0; w < ways; w++)
                if (w != way && WayWeight(ref sp, w, item, spacing) > 0) return true;
            return false;
        }

        void ChooseWay(ref Splitter sp, ref ForkItem f, float spacing)
        {
            int ways = sp.OutCount + sp.IntoCount + sp.NextCount; // belts, buildings, next forks
            int total = 0, best = -1;
            for (int w = 0; w < ways; w++)
            {
                int weight = WayWeight(ref sp, w, f.Item, spacing);
                if (weight <= 0) continue;
                total += weight;
                sp.Credit[w] += weight;
                if (best < 0 || sp.Credit[w] > sp.Credit[best]) best = w;
            }
            if (best < 0 && (best = PassWay(ref sp, f.Item)) >= 0) total = 0;   // rules 154: nothing else takes it, a refiner lets it ride through
            if (best < 0) return;
            sp.Credit[best] -= total;
            float half = Grid.CellSize * 0.5f;
            f.Way = best;
            if (best < sp.OutCount) f.To = BeltPieces.items[sp.Outs[best]].From;
            else if (best < sp.OutCount + sp.IntoCount) f.To = SideNearest(sp.Pos, half, Buildings.items[sp.Into[best - sp.OutCount]].Pos);
            else f.To = SideNearest(sp.Pos, half, Splitters.items[sp.Next[best - sp.OutCount - sp.IntoCount]].Pos);
            f.Leg2 = Vec2.Dist(sp.Pos, f.To);
        }

        bool LeaveFork(ref Splitter sp, ref ForkItem f, float spacing, EventBuffer events)
        {
            int w = f.Way;
            if (w < sp.OutCount) return CanAppend(sp.Outs[w], spacing) && AppendItem(sp.Outs[w], f.Item, 0f);
            if (w < sp.OutCount + sp.IntoCount) return Insert(ref Buildings.items[sp.Into[w - sp.OutCount]], f.Item, events) || (!OtherWayTakes(ref sp, w, f.Item, spacing) && PassOn(ref Buildings.items[sp.Into[w - sp.OutCount]], f.Item, events, sp.Pos));   // rules 154
            int next = sp.Next[w - sp.OutCount - sp.IntoCount];
            if (!ForkRoom(next, spacing)) return false;
            EnterFork(next, f.Item, f.To);
            return true;
        }

        /// <summary>
        /// A junction's items slide at belt speed from where they came in, through the centre, to the side of the way they leave by. It takes
        /// the waiting item of its next feeder in turn, one spacing after the last (a belt's front item, a pressed building's output, a fork's
        /// waiting item), and gives it to its next way out in turn that has room now: 1 in 2 out is a fork, 3 in 1 out a merge. With no way
        /// out, or none open, it takes nothing and the items wait on their belts.
        /// </summary>
        void StepMerges(float spacing, float dt, EventBuffer events)
        {
            if (Rules >= RulesGates) StepWatchers(events);
            float step = Tables.Belt.Speed * BeltSpeedScale * dt;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Ready(s)) continue;
                ref Building m = ref Buildings.items[s];
                if (Tables.Buildings[m.Kind].Role != BuildingRole.Merge) continue;
                bool level9 = Rules >= RulesRouterFlow;
                // 14 Nov evening (router review C2, his teleport): a relink forgets each crossing item's exit; from level 9 it takes back the way on
                // the side its path already leads to, and only an item whose side is gone chooses again.
                if (level9) for (int i = 0; i < m.CrossCount; i++) if (m.Crossing[i].Way < 0) m.Crossing[i].Way = WayOnSide(ref m, SideToward(m.Pos, m.Crossing[i].To));
                float leadOver = 0f;
                for (int i = 0; i < m.CrossCount; i++)
                {
                    ref ForkItem f = ref m.Crossing[i];
                    float stop = f.Leg1 + f.Leg2;
                    if (i > 0) stop = Math.Min(stop, stop - CrossLeft(m.Crossing[i - 1]) - spacing); // ways in differ: spacing is what is left to go
                    if (i == 0 && level9) leadOver = Math.Max(0f, f.Dist + step - stop);   // level 9: what the lead has left of its step goes on with it out
                    if (level9 && f.Dist + step > stop - 1e-3f && stop > f.Dist) f.Dist = stop;   // level 9: steps adding up a hair short of the end are at it
                    else if (f.Dist + step <= stop) f.Dist += step;
                    else if (stop > f.Dist) f.Dist = stop;
                }
                if (m.OutWayCount == 0) continue;
                if (MergeLeadWaiting(ref m))
                {
                    ref ForkItem lead = ref m.Crossing[0];
                    if (lead.Way < 0 || lead.Way >= m.OutWayCount)
                    {
                        lead.Way = OpenWay(ref m, lead.Item, spacing, true); // the ways changed under it
                        // Level 9: its path follows the new way (the review's B1: the old To was kept and the item was drawn going one way, given another).
                        if (level9 && lead.Way >= 0) { lead.To = SideNearest(m.Pos, m.Half, WayPoint(m.OutWays[lead.Way])); lead.Leg2 = Vec2.Dist(m.Pos, lead.To); }
                    }
                    // Into a touching junction (8 Nov): that one pulls it in its own turn (MergePeek, MergeTake); this one only waits for it to.
                    bool toJunction = lead.Way >= 0 && IntoJunction(m.OutWays[lead.Way]);
                    bool gone = !toJunction && lead.Way >= 0 && GiveOut(m.OutWays[lead.Way], lead.Item, spacing, m.Pos, events, leadOver, true);
                    if (!gone && !toJunction && !level9)   // level 9 (review B2): it waits for its own way, it is never handed to another at the edge
                    {
                        // Its way filled while it crossed: another way with room now takes it, so one full belt never stops the others.
                        int other = OpenWay(ref m, lead.Item, spacing, true);
                        if (other >= 0 && other != lead.Way && GiveOut(m.OutWays[other], lead.Item, spacing, m.Pos, events)) { lead.Way = other; gone = true; }
                    }
                    if (!gone && !toJunction) m.Stall = NoWayTakes(ref m, lead.Item) ? StallReason.NoTaker : StallReason.OutputFull;   // the card says why it holds it
                    // 14 Nov evening (his tower column's head: "I deleted the router and re-created it and then it worked"; his rule: a full exit
                    // never holds up the others): from level 10 a lead that has waited 1 s at its exit gives it up when another can take it now, and
                    // slides from where it stands back through the centre to that one.
                    if (!gone && Rules >= RulesExitGiveUp)
                    {
                        if (leadWaited == null || leadWaited.Length < Buildings.High) Array.Resize(ref leadWaited, Math.Max(64, Buildings.High * 2));
                        leadWaited[s] += dt;
                        if (leadWaited[s] >= 1f)
                        {
                            int other = OpenWayBut(ref m, lead.Item, spacing, lead.Way);
                            if (other >= 0)
                            {
                                var here = lead.To;
                                lead.Way = other;
                                lead.From = here;
                                lead.To = SideNearest(m.Pos, m.Half, WayPoint(m.OutWays[other]));
                                lead.Leg1 = Vec2.Dist(here, m.Pos); lead.Leg2 = Vec2.Dist(m.Pos, lead.To);
                                lead.Dist = 0f;
                                leadWaited[s] = 0f;
                            }
                        }
                    }
                    if (gone && leadWaited != null && s < leadWaited.Length) leadWaited[s] = 0f;
                    if (gone)
                    {
                        m.LastOutSide = (byte)SideToward(m.Pos, WayPoint(m.OutWays[lead.Way]));
                        bool intoBuilding = m.OutWays[lead.Way].Kind == OutWayKind.Building;
                        DropLead(m.Crossing, ref m.CrossCount);
                        if (intoBuilding && !level9) m.Cooldown = spacing / Math.Max(0.01f, Tables.Belt.Speed * BeltSpeedScale);   // level 9 (C3): no pause after a building
                    }
                }
                if (m.Cooldown > 0) { m.Cooldown -= dt; continue; }
                if (m.CrossCount == m.Crossing.Length) continue;
                int item = MergePeek(s, out int feeder);
                if (item < 0) { if (m.CrossCount == 0) m.Stall = StallReason.None; continue; }
                filterInSide = SideToward(m.Pos, MergeFeederPoint(ref m, feeder));   // rules 32: the filter's straight way is the one opposite
                if (!PieceTakes(m, item)) { m.InRoundRobin++; if (m.CrossCount == 0) m.Stall = StallReason.NoTaker; continue; }   // rules 32: a closed gate, a filter for another item: the belt behind backs up
                int way = OpenWay(ref m, item, spacing);
                // 14 Nov evening (his iron arrows packed at a router whose every exit led to a flame tower): the card says why it takes nothing in.
                if (way < 0) { PassOverFeeder(ref m, feeder, item); if (m.CrossCount == 0) m.Stall = NoWayTakes(ref m, item) ? StallReason.NoTaker : StallReason.OutputFull; continue; }
                if (!MergeLeadWaiting(ref m)) m.Stall = StallReason.None;   // 15 Nov: a lead still held at its exit keeps the card's reason (it read None between items, his day 5 save)
                var from = MergeFeederPoint(ref m, feeder);
                var to = SideNearest(m.Pos, m.Half, WayPoint(m.OutWays[way]));
                var next = new ForkItem { Item = item, From = from, To = to, Way = way, Leg1 = Vec2.Dist(from, m.Pos), Leg2 = Vec2.Dist(m.Pos, to), Dist = peekLeft };
                // Level 9: ten steps of a spacing come to a hair under it in floats; that hair no longer holds the next item back a tick.
                if (m.CrossCount > 0 && CrossLeft(m.Crossing[m.CrossCount - 1]) + spacing > next.Leg1 + next.Leg2 + (level9 ? 1e-3f : 0f)) continue;
                MergeTake(s, feeder);
                m.OutRoundRobin = way + 1;
                m.Crossing[m.CrossCount++] = next;
            }
        }

        /// <summary>
        /// A junction's next way out in turn that can take this item (a belt with room or still moving, a fork with room, a building that
        /// wants it), or -1. Now: only a belt with room at its start this tick counts.
        /// </summary>
        internal int OpenWay(ref Building m, int item, float spacing, bool now = false)
        {
            int w = OwnOpenWay(ref m, item, spacing, now);
            return w >= 0 ? (!now && WayRoomTaken(ref m, w, item) ? OtherWayWithRoom(ref m, w, item, spacing) : w) : PassWay(ref m, item);   // rules 155: a refiner's room already on its way in   // rules 154: nothing takes it, a refiner at its exit lets it ride through
        }

        int OwnOpenWay(ref Building m, int item, float spacing, bool now)
        {
            int front = -1;
            bool avoid = AvoidsDeadEnds(ref m, item);
            if (Rules >= RulesGates && Tables.Buildings[m.Kind].BeltGate)
            {
                // 17 Nov, rules 32: a gate sits in a line and gives out of its front only.
                int fs = Sides.FirstSide(Sides.Rotate(Tables.Buildings[m.Kind].FrontSide, m.Rotation));
                for (int w = 0; w < m.OutWayCount; w++)
                    if (SideToward(m.Pos, WayPoint(m.OutWays[w])) == fs) return WayOpen(ref m, m.OutWays[w], item, spacing, now) ? w : -1;
                return -1;
            }
            if (Rules >= RulesGates && Tables.Buildings[m.Kind].BeltFilter)
            {
                // 17 Nov, rules 32 (Yassine: "like a transistor"): everything carries on straight through (out of the side opposite the one it came
                // in by); its chosen item turns out of the yellow arrow side (its front, turned with R), or straight on when that way is missing (or full, before rules 137; from 137 it waits).
                int straight = (filterInSide + 2) % 4, yellow = Sides.FirstSide(Sides.Rotate(Tables.Buildings[m.Kind].FrontSide, m.Rotation));
                int sw = -1, yw = -1;
                for (int w = 0; w < m.OutWayCount; w++)
                {
                    int side = SideToward(m.Pos, WayPoint(m.OutWays[w]));
                    if (side == straight && (side != yellow || Rules < RulesFilterSideOnly)) sw = w; else if (side == yellow) yw = w;   // FTT-378: the arrow side is never straight on
                }
                if (item == FilterOf(m.Id) && yw >= 0) { if (WayOpen(ref m, m.OutWays[yw], item, spacing, now)) return yw; if (Rules >= RulesFilterHolds) return -1; }   // rules 137 (his: "it should really block"): its lane full, it holds the item
                return sw >= 0 && WayOpen(ref m, m.OutWays[sw], item, spacing, now) ? sw : -1;
            }
            if (Tables.Buildings[m.Kind].Switch)
            {
                // 17 Nov, the belt switch: its resting exit (the front) while its lever stands, the other ways while it is pulled; it waits for that way.
                int rest = Sides.FirstSide(Sides.Rotate(Tables.Buildings[m.Kind].FrontSide, m.Rotation));
                bool pulled = SwitchPulled(m);
                for (int t = 0; t < m.OutWayCount; t++)
                {
                    int w = (m.OutRoundRobin + t) % m.OutWayCount;
                    bool isRest = SideToward(m.Pos, WayPoint(m.OutWays[w])) == rest;
                    if (isRest != pulled && WayOpen(ref m, m.OutWays[w], item, spacing, now)) return w;
                }
                return -1;
            }
            if (Tables.Buildings[m.Kind].Overflow)
            {
                // The overflow junction: its front first, every time it has room; the others in turn only when it has none.
                int side = Sides.FirstSide(Sides.Rotate(Tables.Buildings[m.Kind].FrontSide, m.Rotation));
                for (int w = 0; w < m.OutWayCount; w++)
                    if (SideToward(m.Pos, WayPoint(m.OutWays[w])) == side) { front = w; break; }
                if (front >= 0 && !(avoid && DeadEndFor(m.OutWays[front], item)) && WayOpen(ref m, m.OutWays[front], item, spacing, now)) return front; // the front still moves: it waits its turn there; backed up, it overflows
            }
            for (int tries = 0; tries < m.OutWayCount; tries++)
            {
                int w = (m.OutRoundRobin + tries) % m.OutWayCount;
                if (w == front || (avoid && DeadEndFor(m.OutWays[w], item))) continue;   // rules 154: never down a dead end while another way takes it
                bool open = WayOpen(ref m, m.OutWays[w], item, spacing, now);
                if (open) return w;
            }
            return -1;
        }

        /// <summary>
        /// 17 Nov, rules 32: gates and filters. Their state lives beside the buildings (the building's saved shape stays): the gates closed, and
        /// the item each filter takes. A gate's state is one flag: anything (the player's FlipGate, later a watcher block) drives it with SetGate.
        /// </summary>
        [SaveAdded(13)] HashSet<int> gatesClosed;
        [SaveAdded(13)] Dictionary<int, int> filterOf;
        /// <summary>A gate's state now: with a signal block on any side, open while any of them is on; with none, as the player last set it.</summary>
        public bool GateOpen(int id)
        {
            if (Rules >= RulesGates && Buildings.TryResolve(id, out int g) && Tables.Buildings[Buildings.items[g].Kind].BeltGate)
            {
                int cell = Grid.CellOf(Buildings.items[g].Pos);
                bool watched = false;
                for (int side = 0; side < 4; side++)
                {
                    int n = Neighbour(cell, side);
                    if (n < 0 || buildingAt[n] == 0) continue;
                    ref readonly Building o = ref Buildings.items[buildingAt[n] - 1];
                    if (!Tables.Buildings[o.Kind].Watcher || o.Rising || o.Wrecked) continue;
                    watched = true;
                    if (SignalOn(o.Id)) return true;
                }
                if (watched) return false;
            }
            return gatesClosed == null || !gatesClosed.Contains(id);
        }

        /// <summary>18 Nov (ui via world): does this gate's or filter's front give into something (a belt, a fork, a building)? True for any other kind.</summary>
        public bool FrontLinked(in Building m)
        {
            var k = Tables.Buildings[m.Kind];
            if (!k.BeltGate && !k.BeltFilter) return true;
            int fs = Sides.FirstSide(Sides.Rotate(k.FrontSide, m.Rotation));
            for (int w = 0; w < m.OutWayCount; w++) if (SideToward(m.Pos, WayPoint(m.OutWays[w])) == fs) return true;
            return false;
        }

        /// <summary>
        /// 18 Nov (his abbey run 22:30: stone stood on two belt ends running along a point maker's side, which feeds nothing by the 12 Nov rule
        /// "to feed it, draw the end into it"): the building slots that have an open belt end beside them, not pointed into them, holding an
        /// item they would take. Fills into (cleared first).
        /// </summary>
        public void EndsBeside(HashSet<int> into)
        {
            into.Clear();
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref readonly BeltPiece piece = ref BeltPieces.items[p];
                if (piece.NextType != BeltNext.None || piece.ItemCount == 0 || piece.Bridge) continue;
                int item = BeltItems.item[piece.Head];
                for (int side = 0; side < 4; side++)
                {
                    if (side == piece.In) continue;
                    int n = Neighbour(piece.Cell, side);
                    if (n < 0) continue;
                    int b = BuildingOn(n);
                    if (b < 0 || !Buildings.IsAlive(b) || into.Contains(b)) continue;
                    if (Accepts(Buildings.items[b], item)) into.Add(b);
                }
            }
        }

        /// <summary>18 Nov: does this watcher's front tile hold a belt (the tile it watches)? True for any other kind.</summary>
        public bool WatchesBelt(in Building w)
        {
            var k = Tables.Buildings[w.Kind];
            if (!k.Watcher) return true;
            int front = Neighbour(Grid.CellOf(w.Pos), Sides.FirstSide(Sides.Rotate(k.FrontSide, w.Rotation)));
            return front >= 0 && BeltOn(front) >= 0;
        }

        /// <summary>17 Nov: per watcher, the ticks its tile has stood empty. One flag per signal block, read by SignalOn: an inverter or gauge can come later.</summary>
        [SaveAdded(13)] Dictionary<int, int> emptyTicks;

        /// <summary>Is this signal block on (a watcher: its tile empty for its EmptySeconds)?</summary>
        public bool SignalOn(int id)
        {
            if (!Buildings.TryResolve(id, out int s)) return false;
            var k = Tables.Buildings[Buildings.items[s].Kind];
            if (!k.Watcher) return false;
            int t = emptyTicks != null && emptyTicks.TryGetValue(id, out int e) ? e : 0;
            return t >= (int)Math.Ceiling(k.EmptySeconds * SimTime.TicksPerSecond - 1e-3f);
        }

        void StepWatchers(EventBuffer events)
        {
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Ready(s)) continue;
                ref Building w = ref Buildings.items[s];
                var k = Tables.Buildings[w.Kind];
                if (!k.Watcher) continue;
                int cell = Grid.CellOf(w.Pos);
                int front = Neighbour(cell, Sides.FirstSide(Sides.Rotate(k.FrontSide, w.Rotation)));
                int belt = front >= 0 ? BeltOn(front) : -1;
                bool item = belt >= 0 && BeltPieces.items[belt].ItemCount > 0;
                bool was = SignalOn(w.Id);
                emptyTicks ??= new Dictionary<int, int>();
                emptyTicks.TryGetValue(w.Id, out int t);
                emptyTicks[w.Id] = item ? 0 : Math.Min(t + 1, 1 << 30);
                bool now = SignalOn(w.Id);
                if (now != was) events.Add(CoreEvents.SignalChanged, w.Id, now ? 1 : 0, 0, 0, w.Pos);
            }
        }
        public void SetGate(int id, bool open) { if (open) gatesClosed?.Remove(id); else (gatesClosed ??= new HashSet<int>()).Add(id); }
        /// <summary>The side the item now deciding at a filter came in by (set before OpenWay; not saved, read the same tick).</summary>
        [NotSaved] int filterInSide;
        /// <summary>The side a filter turns its chosen item out of (its yellow arrow, 0 north to 3 west).</summary>
        public int FilterSide(in Building m) => Sides.FirstSide(Sides.Rotate(Tables.Buildings[m.Kind].FrontSide, m.Rotation));
        /// <summary>The item this filter turns aside, -1: none (a plain belt).</summary>
        public int FilterOf(int id) => filterOf != null && filterOf.TryGetValue(id, out int i) ? i : -1;
        public void SetFilter(int id, int item) { if (item < 0) filterOf?.Remove(id); else (filterOf ??= new Dictionary<int, int>())[id] = item; }

        /// <summary>Does this junction piece take this item in now: a closed gate nothing, a filter only its item, any other piece everything.</summary>
        bool PieceTakes(in Building m, int item)
        {
            if (Rules < RulesGates) return true;
            var k = Tables.Buildings[m.Kind];
            if (k.BeltGate) return GateOpen(m.Id);
            return true;
        }

        /// <summary>17 Nov: is this switch's lever pulled (no lever, or one taken down: no)?</summary>
        public bool SwitchPulled(in Building m) => LeverPulled(LeverOf(m.Id));

        /// <summary>
        /// 17 Nov, the lever switch: switch id to its lever id (the rope), and the levers pulled. Kept beside the buildings, not in them, so the
        /// building's saved shape (and every save of the build he plays) stays as it was. A lever taken down: its switches read standing.
        /// </summary>
        [SaveAdded(11)] Dictionary<int, int> leverOfSwitch;
        [SaveAdded(11)] HashSet<int> leversPulled;
        public int LeverOf(int switchId) => leverOfSwitch != null && leverOfSwitch.TryGetValue(switchId, out int l) && Buildings.TryResolve(l, out _) ? l : 0;
        public bool LeverPulled(int leverId) => leverId != 0 && leversPulled != null && leversPulled.Contains(leverId) && Buildings.TryResolve(leverId, out _);
        public void SetLever(int switchId, int leverId) { if (leverId == 0) leverOfSwitch?.Remove(switchId); else (leverOfSwitch ??= new Dictionary<int, int>())[switchId] = leverId; }
        public bool FlipLever(int leverId) { leversPulled ??= new HashSet<int>(); if (!leversPulled.Remove(leverId)) { leversPulled.Add(leverId); return true; } return false; }

        /// <summary>The side a switch sends items out of now (0 north to 3 west): its resting exit, or the opposite side while pulled (where items go when pulled is any other way).</summary>
        public int SwitchLiveSide(in Building m)
        {
            int rest = Sides.FirstSide(Sides.Rotate(Tables.Buildings[m.Kind].FrontSide, m.Rotation));
            if (!SwitchPulled(m)) return rest;
            for (int w = 0; w < m.OutWayCount; w++) { int side = SideToward(m.Pos, WayPoint(m.OutWays[w])); if (side != rest) return side; }
            return (rest + 2) % 4;
        }

        /// <summary>A way out into a touching junction (it pulls the item itself).</summary>
        bool IntoJunction(OutWay way) => way.Kind == OutWayKind.Building && Buildings.IsAlive(way.Slot) && Tables.Buildings[Buildings.items[way.Slot].Kind].Role == BuildingRole.Merge;

        /// <summary>Can this way out of a junction take the item (now: a belt with room at its start this tick)?</summary>
        bool WayOpen(ref Building m, OutWay way, int item, float spacing, bool now)
        {
            bool open;
                switch (way.Kind)
                {
                    case OutWayKind.BeltStart: open = CanAppend(way.Slot, spacing) || (!now && BeltPieces.IsAlive(way.Slot) && !BeltPieces.items[way.Slot].Rising && !BeltPieces.items[way.Slot].Stopped); break;
                    case OutWayKind.Fork: open = Splitters.IsAlive(way.Slot) && ForkRoom(way.Slot, spacing); break;
                    default:
                        if (IntoJunction(way)) open = Ready(way.Slot) && Buildings.items[way.Slot].CrossCount < Buildings.items[way.Slot].Crossing.Length - 1 && PieceTakes(Buildings.items[way.Slot], item);
                        else open = Working(way.Slot) && Accepts(Buildings.items[way.Slot], item);
                        break;
                }
            return open;
        }

        /// <summary>The side of a square at from that faces to: 0 north, 1 east, 2 south, 3 west.</summary>
        static int SideToward(Vec2 from, Vec2 to)
        {
            float dx = to.x - from.x, dy = to.y - from.y;
            if (Math.Abs(dx) >= Math.Abs(dy)) return dx >= 0 ? 1 : 3;
            return dy >= 0 ? 0 : 2;
        }

        /// <summary>Where a way out lies, for the side an item crosses to.</summary>
        /// <summary>
        /// 14 Nov evening (the router review, point C6: his router showed a grey arrow west toward a router it does pass items to): a router's links
        /// exactly as items move, read from the links themselves. Each: the side of the router, the other thing's id, and whether items leave by it.
        /// A touching router counts as a way in when that router lists this one among its ways out. Read only.
        /// </summary>
        public void MergeLinks(int slot, List<(int side, int otherId, bool output)> into)
        {
            into.Clear();
            if (!Buildings.IsAlive(slot)) return;
            ref readonly Building m = ref Buildings.items[slot];
            int cell = Grid.CellOf(m.Pos);
            for (int i = 0; i < m.OutWayCount; i++)
            {
                var w = m.OutWays[i];
                int other = w.Kind == OutWayKind.BeltStart ? BeltPieces.items[w.Slot].Cell : w.Kind == OutWayKind.Fork ? Splitters.items[w.Slot].Cell : -1;
                int id = w.Kind == OutWayKind.BeltStart ? BeltPieces.items[w.Slot].Id : w.Kind == OutWayKind.Fork ? Splitters.items[w.Slot].Id : Buildings.items[w.Slot].Id;
                int side = other >= 0 ? SideToward(cell, other) : SideTouching(cell, w.Slot);
                if (side >= 0) into.Add((side, id, true));
            }
            for (int i = 0; i < m.InPieceCount; i++) { int p = m.InPieces[i]; into.Add((SideToward(cell, BeltPieces.items[p].Cell), BeltPieces.items[p].Id, false)); }
            for (int i = 0; i < m.InFromCount; i++) { int b = m.InFrom[i]; int side = SideTouching(cell, b); if (side >= 0) into.Add((side, Buildings.items[b].Id, false)); }
            for (int i = 0; i < m.InForkCount; i++) { int f = m.InForks[i]; into.Add((SideToward(cell, Splitters.items[f].Cell), Splitters.items[f].Id, false)); }
            for (int s = 0; s < 4; s++)
            {
                int n = Neighbour(cell, s);
                if (n < 0 || buildingAt[n] == 0) continue;
                int o = buildingAt[n] - 1;
                if (o == slot || Tables.Buildings[Buildings.items[o].Kind].Role != BuildingRole.Merge) continue;
                ref readonly Building other = ref Buildings.items[o];
                bool listed = false;
                foreach (var l in into) if (l.otherId == other.Id) listed = true;   // already a feeder (InFrom): once only
                if (listed) continue;
                for (int i = 0; i < other.OutWayCount; i++)
                    if (other.OutWays[i].Kind == OutWayKind.Building && other.OutWays[i].Slot == slot) { into.Add((s, other.Id, false)); break; }
            }
        }

        /// <summary>The side of this cell touched by the building in this slot, or -1.</summary>
        int SideTouching(int cell, int slot)
        {
            for (int s = 0; s < 4; s++) { int n = Neighbour(cell, s); if (n >= 0 && buildingAt[n] == slot + 1) return s; }
            return -1;
        }

        /// <summary>
        /// None of this merge's ways out could ever take this item, room or not: each way, followed along its belt and on through routers (a few
        /// deep), ends at a building that does not take it, or nowhere. A fork or an open belt end counts as taking (it may later).
        /// </summary>
        bool NoWayTakes(ref Building m, int item) => !AnyWayTakes(ref m, item, 4);

        bool AnyWayTakes(ref Building m, int item, int depth)
        {
            for (int i = 0; i < m.OutWayCount; i++)
            {
                var w = m.OutWays[i];
                if (w.Kind == OutWayKind.Fork) return true;
                int slot;
                if (w.Kind == OutWayKind.BeltStart)
                {
                    int p = w.Slot, hops = 0;
                    while (BeltPieces.IsAlive(p) && BeltPieces.items[p].NextType == BeltNext.Piece && hops++ < 4096) p = BeltPieces.items[p].NextSlot;
                    if (!BeltPieces.IsAlive(p)) continue;
                    ref readonly BeltPiece end = ref BeltPieces.items[p];
                    if (end.NextType != BeltNext.Building) return true;                     // an open end or a fork: it may take later
                    slot = end.NextSlot;
                }
                else slot = w.Slot;
                if (!Buildings.IsAlive(slot)) continue;
                if (IsJunction(slot)) { if (depth <= 0 || AnyWayTakes(ref Buildings.items[slot], item, depth - 1)) return true; continue; }
                if (KindTakes(Tables.Buildings[Buildings.items[slot].Kind], item)) return true;
            }
            return false;
        }

        /// <summary>Per router (building slot): seconds its lead has waited at its exit (level 10; at 1 s it gives that exit up). Out of the hash.</summary>
        [SaveAdded(2)] float[] leadWaited;

        /// <summary>A way out other than this one that can take the item now (room on a belt, a building that takes it), in turn from the round robin; -1 for none.</summary>
        int OpenWayBut(ref Building m, int item, float spacing, int but)
        {
            // Rules 32: a gate keeps to its front, a filter's held item to its straight way (it came in from the back): no other way.
            if (Rules >= RulesGates && (Tables.Buildings[m.Kind].BeltGate || Tables.Buildings[m.Kind].BeltFilter)) return -1;
            for (int t = 0; t < m.OutWayCount; t++)
            {
                int i = (m.OutRoundRobin + t) % m.OutWayCount;
                if (i == but) continue;
                var w = m.OutWays[i];
                if (AvoidsDeadEnds(ref m, item) && DeadEndFor(w, item)) continue;   // rules 154
                bool can = w.Kind == OutWayKind.BeltStart ? CanAppend(w.Slot, spacing)
                    : w.Kind == OutWayKind.Fork ? ForkRoom(w.Slot, spacing)
                    : Working(w.Slot) && !IsJunction(w.Slot) && Accepts(Buildings.items[w.Slot], item);
                if (can) { m.OutRoundRobin = i + 1; return i; }
            }
            return -1;
        }

        /// <summary>The way out of this merge on this side of it, or -1.</summary>
        int WayOnSide(ref Building m, int side)
        {
            for (int i = 0; i < m.OutWayCount; i++) if (SideToward(m.Pos, WayPoint(m.OutWays[i])) == side) return i;
            return -1;
        }

        Vec2 WayPoint(OutWay way)
        {
            switch (way.Kind)
            {
                case OutWayKind.BeltStart: return BeltPieces.items[way.Slot].Pos;
                case OutWayKind.Fork: return Splitters.items[way.Slot].Pos;
                default: return Buildings.items[way.Slot].Pos;
            }
        }

        static float CrossLeft(in ForkItem f) => f.Leg1 + f.Leg2 - f.Dist;

        static bool MergeLeadWaiting(ref Building m) => m.CrossCount > 0 && m.Crossing[0].Dist >= m.Crossing[0].Leg1 + m.Crossing[0].Leg2;

        /// <summary>Where the item of a merge's feeder comes in from.</summary>
        Vec2 MergeFeederPoint(ref Building m, int way)
        {
            if (way < m.InPieceCount) return BeltPieces.items[m.InPieces[way]].To;
            if (way < m.InPieceCount + m.InFromCount) return SideNearest(m.Pos, m.Half, Buildings.items[m.InFrom[way - m.InPieceCount]].Pos);
            return Splitters.items[m.InForks[way - m.InPieceCount - m.InFromCount]].Pos; // from the centre of the fork, where it waited
        }

        /// <summary>The item a merge would take next and from which of its feeders (its turn order), without taking it; -1 when none waits.</summary>
        /// <summary>What MergePeek's belt item has left of its step this tick (level 9), carried into the router.</summary>
        float peekLeft;

        int MergePeek(int s, out int way)
        {
            way = -1;
            peekLeft = 0f;
            ref Building m = ref Buildings.items[s];
            int ways = m.InPieceCount + m.InFromCount + m.InForkCount;
            if (ways == 0) return -1;
            for (int tries = 0; tries < ways; tries++)
            {
                int idx = (m.InRoundRobin + tries) % ways;
                int item = -1;
                if (idx < m.InPieceCount)
                {
                    int p = m.InPieces[idx];
                    if (!BeltPieces.IsAlive(p)) continue;
                    ref BeltPiece inp = ref BeltPieces.items[p];
                    // Level 9 (router review C3): the item that reaches the tile's end this tick is taken this tick, with what is left of its step.
                    float reach = Rules >= RulesRouterFlow ? inp.Speed * BeltSpeedScale * SimTime.Dt : 0.02f;
                    if (inp.Head != -1 && BeltItems.dist[inp.Head] >= inp.Length - reach)
                    {
                        item = BeltItems.item[inp.Head];
                        peekLeft = Rules >= RulesRouterFlow ? Math.Max(0f, BeltItems.dist[inp.Head] + reach - inp.Length) : 0f;
                    }
                }
                else if (idx < m.InPieceCount + m.InFromCount)
                {
                    int fs = m.InFrom[idx - m.InPieceCount];
                    if (!Working(fs)) continue;
                    ref Building f = ref Buildings.items[fs];
                    if (Tables.Buildings[f.Kind].Role == BuildingRole.Merge) item = MergeLeadWaiting(ref f) ? f.Crossing[0].Item : -1;
                    else item = FirstStocked(f.Out);
                }
                else
                {
                    int fk = m.InForks[idx - m.InPieceCount - m.InFromCount];
                    if (Splitters.IsAlive(fk) && Splitters.items[fk].CrossCount > 0)
                    {
                        ref ForkItem lead = ref Splitters.items[fk].Crossing[0];
                        if (lead.Way < 0 && !lead.Back && lead.Dist >= lead.Leg1) item = lead.Item; // at its centre, with no way of its own
                    }
                }
                if (item >= 0) { way = idx; return item; }
            }
            return -1;
        }

        /// <summary>Takes the item MergePeek found from that feeder and moves the merge's turn on.</summary>
        void MergeTake(int s, int way)
        {
            ref Building m = ref Buildings.items[s];
            if (way < m.InPieceCount)
            {
                ref BeltPiece inp = ref BeltPieces.items[m.InPieces[way]];
                int h = inp.Head;
                PopHead(ref inp);
                BeltItems.slots.Free(h);
            }
            else if (way < m.InPieceCount + m.InFromCount)
            {
                ref Building f = ref Buildings.items[m.InFrom[way - m.InPieceCount]];
                if (Tables.Buildings[f.Kind].Role == BuildingRole.Merge) DropLead(f.Crossing, ref f.CrossCount);
                else { int it = FirstStocked(f.Out); if (it >= 0) { f.Out[it]--; f.OutTotal--; } }
            }
            else
            {
                ref Splitter fork = ref Splitters.items[m.InForks[way - m.InPieceCount - m.InFromCount]];
                DropLead(fork.Crossing, ref fork.CrossCount);
            }
            m.InRoundRobin = way + 1;
        }

        /// <summary>The next fork on this way cannot be waited for. Otherwise it is only a moment until the one before it has moved a spacing.</summary>
        bool WayFull(ref Splitter sp, int w)
        {
            ref readonly Splitter next = ref Splitters.items[sp.Next[w - sp.OutCount - sp.IntoCount]];
            return next.CrossCount >= next.Crossing.Length - 1;
        }

        /// <summary>The weight of one of a fork's ways when it can take the held item now, else 0.</summary>
        int WayWeight(ref Splitter sp, int w, int item, float spacing)
        {
            if (w < sp.OutCount) return CanAppend(sp.Outs[w], spacing) ? 1 : 0;
            if (w < sp.OutCount + sp.IntoCount) return Buildings.IsAlive(sp.Into[w - sp.OutCount]) && Accepts(Buildings.items[sp.Into[w - sp.OutCount]], item) ? 1 : 0;
            return WayFull(ref sp, w) ? 0 : Splitters.items[sp.Next[w - sp.OutCount - sp.IntoCount]].Weight;
        }
    }
}
