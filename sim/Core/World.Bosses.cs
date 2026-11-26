using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // What the big ones do besides walking and hitting (DESIGN.md, 8 Nov, "Each boss breaks a basic base its own way"): a leap over a low wall,
    // a charge that bursts a wall piece, a fire breath that sets wood alight, a crush that kills the units around it, hits as wide as the body,
    // kin left behind on death, and hide only towers get through. Each is a field on the enemy kind; a kind without them does none of it.
    public sealed partial class World
    {
        /// <summary>A charge needs at least this much run (metres between its body and the wall piece); closer, it just hits.</summary>
        public const float MinChargeRun = 1f;

        /// <summary>
        /// A leap or a charge under way, the breath, the crush, the start of a charge. True when the enemy does nothing else this tick.
        /// Allocates nothing.
        /// </summary>
        bool StepAbilities(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            float dt = SimTime.Dt;
            if (k.BlastRadius > 0 && StepFuse(s, k, events)) return true;   // rules 54: the fuse burning, it stands
            if (k.PileClimbs && Rules >= RulesPileRows && PileStep(s, k, events)) return true;   // rules 61: its spot in the pile, or its climb
            if (e.leapLeft[s] > 0)
            {
                e.leapLeft[s] -= dt;
                float air = k.LeapsWallLevel <= 0 && k.PileClimbs ? k.ClimbSeconds : k.LeapSeconds;   // rules 51: a climber's own time over
                float t = air > 0 ? Math.Min(1f, 1f - e.leapLeft[s] / air) : 1f;
                if (e.leapLeft[s] <= 0) t = 1f;
                e.x[s] = e.leapFromX[s] + (e.leapToX[s] - e.leapFromX[s]) * t;
                e.y[s] = e.leapFromY[s] + (e.leapToY[s] - e.leapFromY[s]) * t;
                e.state[s] = (byte)EnemyState.Walking;
                e.targetId[s] = 0;
                return true;
            }
            if (e.backLeft[s] > 0) { StepBackOff(s, k, pos, events); return true; }
            if (e.chargeLeft[s] > 0) { StepCharge(s, k, pos, events); return true; }
            if (k.Great) FaceTarget(s, pos); // a great one turns to what it hits, so its breath or charge goes that way
            if (e.abilityIn[s] > 0) { e.abilityIn[s] -= dt; return false; }
            if (k.BreathLength > 0 && k.BreathEverySeconds > 0 && (e.state[s] != (byte)EnemyState.Walking || Rules >= RulesMaterials) && Breathe(s, k, pos, events)) e.abilityIn[s] = k.BreathEverySeconds; // it breathes standing (hitting or held), never mid run; rules 64: on the move too
            if (k.SmashRadius > 0 && k.SmashEverySeconds > 0 && Crush(s, k, pos, events)) e.abilityIn[s] = k.SmashEverySeconds;
            if (k.ChargeWithin > 0 && k.ChargeDamage > 0 && StartCharge(s, k, pos, events)) return true;
            if (k.DiveEverySeconds > 0) StepDive(s, k, pos, events);
            return false;
        }

        /// <summary>
        /// The dive with its wind-up (feel, 8 Nov): something to take in reach, an AttackWindup (Kind its kind, Amount the seconds, Pos what it dives at),
        /// then WindupSeconds later (0.5 s when the kind has none) it takes the items, if they are still in reach.
        /// </summary>
        void StepDive(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            float wind = k.WindupSeconds > 0 ? k.WindupSeconds : 0.5f;
            if (e.diveIn[s] > 0)
            {
                e.diveIn[s] -= SimTime.Dt;
                if (e.diveIn[s] > 0) return;
                e.diveIn[s] = 0;
                Dive(s, k, pos, events);
                e.abilityIn[s] = k.DiveEverySeconds;
                return;
            }
            if (!DiveSpot(k, pos, k.Radius + k.DiveReach, out var at)) return;
            e.diveIn[s] = wind;
            events.Add(CoreEvents.AttackWindup, e.IdOf(s), e.kind[s], (int)Math.Round(wind * SimTime.TicksPerSecond), wind, at);
        }

        /// <summary>The nearest thing holding an item within reach metres (a belt tile or a maker), or false.</summary>
        internal bool DiveSpot(EnemyKind k, Vec2 pos, float reach, out Vec2 at)
        {
            at = default;
            float best = float.MaxValue;
            if (k.DiveBelts)
                for (int p = 0; p < BeltPieces.High; p++)
                {
                    if (!BeltPieces.IsAlive(p) || BeltPieces.items[p].ItemCount == 0) continue;
                    float d = DistPointSegment(pos, BeltPieces.items[p].From, BeltPieces.items[p].To);
                    if (d <= reach && d < best) { best = d; at = BeltPieces.items[p].Pos; }
                }
            if (k.DiveRefiners)
                for (int b = 0; b < Buildings.High; b++)
                {
                    if (!Working(b) || Tables.Buildings[Buildings.items[b].Kind].Role != BuildingRole.Refiner) continue;
                    ref readonly Building tb = ref Buildings.items[b];
                    if (tb.OutTotal + tb.StockTotal <= 0) continue;
                    float d = RectGap(pos, tb);
                    if (d <= reach && d < best) { best = d; at = tb.Pos; }
                }
            return best < float.MaxValue;
        }

        // ----- the dive (the carrion kite) -----

        /// <summary>
        /// Takes up to DiveTakes items from what is within DiveReach of its body: the front items of belt tiles first (nearest tile first), then a maker's
        /// finished items, then what waits in its hoppers. One ItemLost per item. False when nothing in reach holds an item.
        /// </summary>
        bool Dive(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            float reach = k.Radius + k.DiveReach;
            int left = k.DiveTakes, id = Enemies.IdOf(s);
            if (k.DiveBelts)
                while (left > 0)
                {
                    int best = -1;
                    float bestD = float.MaxValue;
                    for (int p = 0; p < BeltPieces.High; p++)
                    {
                        if (!BeltPieces.IsAlive(p) || BeltPieces.items[p].ItemCount == 0) continue;
                        float d = DistPointSegment(pos, BeltPieces.items[p].From, BeltPieces.items[p].To);
                        if (d <= reach && d < bestD) { bestD = d; best = p; }
                    }
                    if (best < 0) break;
                    ref BeltPiece q = ref BeltPieces.items[best];
                    int h = q.Head, item = BeltItems.item[h];
                    PopHead(ref q);
                    BeltItems.slots.Free(h);
                    events.Add(CoreEvents.ItemLost, q.Id, item, id, 1, q.Pos);
                    Enemies.carry[s] = item;
                    left--;
                }
            if (k.DiveRefiners)
                for (int b = 0; b < Buildings.High && left > 0; b++)
                {
                    if (!Working(b) || Tables.Buildings[Buildings.items[b].Kind].Role != BuildingRole.Refiner) continue;
                    ref Building tb = ref Buildings.items[b];
                    if (RectGap(pos, tb) > reach) continue;
                    for (int i = 0; i < tb.Out.Length && left > 0; i++)
                        while (tb.Out[i] > 0 && left > 0) { tb.Out[i]--; tb.OutTotal--; left--; Enemies.carry[s] = i; events.Add(CoreEvents.ItemLost, tb.Id, i, id, 1, tb.Pos); }
                    for (int i = 0; i < tb.Stock.Length && left > 0; i++)
                        while (tb.Stock[i] > 0 && left > 0) { tb.Stock[i]--; tb.StockTotal--; left--; Enemies.carry[s] = i; events.Add(CoreEvents.ItemLost, tb.Id, i, id, 1, tb.Pos); }
                }
            return left < k.DiveTakes;
        }

        /// <summary>The way it heads, for the rules (the breath's cone, a charge, a leap): a unit vector kept beside the screen's facing angle.</summary>
        Vec2 Facing(int s) => new Vec2(Enemies.headX[s], Enemies.headY[s]);

        /// <summary>Turns an enemy toward d: the rules' heading and the screen's facing. Nothing when d is zero.</summary>
        internal void FaceEnemy(int s, Vec2 d)
        {
            if (d.LengthSq <= 1e-12f) return;
            var n = d.Normalized;
            Enemies.headX[s] = n.x; Enemies.headY[s] = n.y;
            Enemies.facing[s] = d.AngleDegrees;
        }

        /// <summary>
        /// A wall this kind leaps instead of breaking: it takes off from where it stands and lands just past the wall, LeapSeconds later.
        /// False when it does not leap this one (too high a level, or nothing to land on past it).
        /// </summary>
        bool StartLeap(int s, EnemyKind k, int wallId, EventBuffer events)
        {
            if (k.LeapsWallLevel <= 0 || !Walls.TryResolve(wallId, out int ws)) return false;
            if (Tables.Walls[Walls.items[ws].Kind].Level > k.LeapsWallLevel) return false;
            return LeapOver(s, k, wallId, k.LeapSeconds, events);
        }

        /// <summary>
        /// 19 Nov, rules 51 (Yassine via design, "Spice" 2): one of a piling kind at a wall piece climbs over it when at least the piece's
        /// PileToClimb others of piling kinds press on it (within a body and a metre and a half of it, on its side). PileFormed the first time a
        /// piece's pile is high enough; each climber raises EnemyLeapt as a leap does.
        /// </summary>
        bool StartClimb(int s, EnemyKind k, int wallId, EventBuffer events)
        {
            if (Rules < RulesPile || Rules >= RulesPileRows || !k.PileClimbs || !Walls.TryResolve(wallId, out int ws)) return false;   // rules 61: the rows replace it
            ref readonly Wall w = ref Walls.items[ws];
            int need = Tables.Walls[w.Kind].PileToClimb;
            if (need <= 0) return false;
            var e = Enemies;
            var pos = new Vec2(e.x[s], e.y[s]);
            var spot = ClosestOnSegment(pos, w.From, w.To);
            var side = pos - spot;
            int pile = 0;
            for (int j = 0; j < e.High && pile < need; j++)
            {
                if (j == s || !e.IsAlive(j) || e.hp[j] <= 0 || e.leapLeft[j] > 0) continue;
                var jk = Tables.Enemies[e.kind[j]];
                if (!jk.PileClimbs) continue;
                var p = new Vec2(e.x[j], e.y[j]);
                var at = ClosestOnSegment(p, w.From, w.To);
                if (Vec2.Dist(p, at) > jk.Radius + 1.5f) continue;
                var off = p - at;
                if (off.x * side.x + off.y * side.y < 0) continue;   // the far side: not this pile
                pile++;
            }
            if (pile < need) return false;
            if (!LeapOver(s, k, wallId, k.ClimbSeconds, events)) return false;
            if ((piledWalls ??= new HashSet<int>()).Add(wallId)) events.Add(CoreEvents.PileFormed, wallId, w.Kind, e.IdOf(s), pile, spot);
            return true;
        }

        /// <summary>The wall pieces a pile has climbed (for PileFormed once a piece); screen only.</summary>
        [NotSaved] HashSet<int> piledWalls;

        bool LeapOver(int s, EnemyKind k, int wallId, float seconds, EventBuffer events)
        {
            if (!Walls.TryResolve(wallId, out int ws)) return false;
            ref readonly Wall w = ref Walls.items[ws];
            var e = Enemies;
            var pos = new Vec2(e.x[s], e.y[s]);
            var at = ClosestOnSegment(pos, w.From, w.To);
            var away = at - pos;
            if (away.LengthSq < 1e-6f) away = Facing(s);
            var land = at + away.Normalized * (k.Radius + 0.5f);
            if (!Grid.InMap(land) || Grid.Solid(Grid.CellOf(land), lakesFrozen)) return false;
            if (!k.Flies && !k.Ethereal && !Reaches(pos, land, ReachWay.Floor)) return false; // 11 Nov night: a leap lands on the floor it left
            e.leapLeft[s] = Math.Max(SimTime.Dt, seconds);
            e.leapFromX[s] = pos.x; e.leapFromY[s] = pos.y;
            e.leapToX[s] = land.x; e.leapToY[s] = land.y;
            FaceEnemy(s, away);
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
            e.windup[s] = 0;
            events.Add(CoreEvents.EnemyLeapt, e.IdOf(s), e.kind[s], wallId, seconds, land);
            return true;
        }

        // ----- trampling (DESIGN.md, 8 Nov, "Big bosses trample trees") -----

        /// <summary>A walker that treads trees down (its row's "tramples"; 25 Nov, it was any walker 4 tiles wide or more): only rock, water and the map's edge stop its wide road.</summary>
        bool Tramples(EnemyKind k) => k.Tramples && !k.Flies && !k.Ethereal;

        /// <summary>A big boss that has not moved this far in StallSeconds is stalled.</summary>
        const float StallMove = 0.3f, StallSeconds = 3f;

        /// <summary>
        /// The stall guard (Yassine, 8 Nov, "a big boss always has a way"): a big boss that has not moved in 3 s goes for the nearest building
        /// toward the core (ahead of it, the core's side of a line through it), or the core itself when there is none. It walks straight at it and
        /// breaks what stands between. It keeps to that until the building is down, then takes the road again; the core, it keeps to.
        /// </summary>
        void GuardStall(int s, Vec2 pos)
        {
            var e = Enemies;
            if (Vec2.Dist(pos, new Vec2(e.stillX[s], e.stillY[s])) > StallMove) { e.stillX[s] = pos.x; e.stillY[s] = pos.y; e.stillFor[s] = 0; return; }
            e.stillFor[s] += SimTime.Dt;
            if (e.stillFor[s] < StallSeconds) return;
            e.stillFor[s] = 0;
            var toCore = GoalPos - pos;
            int best = -1;
            float bestD = float.MaxValue;
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Working(b) || b == goalSlot) continue;
                var d = Buildings.items[b].Pos - pos;
                if (d.x * toCore.x + d.y * toCore.y <= 0) continue;
                float gap = RectGap(pos, Buildings.items[b]);
                if (gap < bestD) { bestD = gap; best = b; }
            }
            e.chaseId[s] = best >= 0 ? Buildings.items[best].Id : GoalId; // nothing ahead: the straight line to the core
        }

        /// <summary>
        /// A walker that has not moved StallMove in StallSeconds while walking (not while hitting something) is stalled: it picks a road tile, the
        /// field's way three tiles on when it stands on a road (something in the way it cannot break), else the nearest tile with a road within 40,
        /// and walks straight there (StepUnstick), passing trees, thick woods and banks but never mountain rock or water. No road within 40: it stays (a sealed pass).
        /// </summary>
        void WatchStall(int s, EnemyKind k, Vec2 pos)
        {
            var e = Enemies;
            if (e.state[s] == (byte)EnemyState.Attacking || Vec2.Dist(pos, new Vec2(e.stillX[s], e.stillY[s])) > StallMove) { e.stillX[s] = pos.x; e.stillY[s] = pos.y; e.stillFor[s] = 0; return; }
            e.stillFor[s] += SimTime.Dt;
            // 14 Nov (Yassine: the ones behind a wall's breakers stood waiting): held up WallQueueSeconds with a wall on its road just ahead, it
            // walks along to a piece of that wall with nobody in front (WallSpotWithRoom), looked for once a second.
            if (Rules >= RulesWallQueue && e.stillFor[s] >= WallQueueSeconds && (Tick + s) % SimTime.TicksPerSecond == 0 && WallAhead(s, pos) is int wallSlot && WallSpotWithRoom(s, k, wallSlot, out var room))
            {
                e.stillFor[s] = 0;
                e.unstickX[s] = room.x; e.unstickY[s] = room.y;
                e.unstickLeft[s] = Vec2.Dist(pos, room) / Math.Max(0.1f, k.Speed) + 1f;
                return;
            }
            if (e.stillFor[s] < StallSeconds) return;
            e.stillFor[s] = 0;
            int c = Grid.CellOf(pos), to = -1;
            var field = FieldAt(e.kind[s], c);
            if (field.dist[c] != FlowField.Unreachable)
            {
                // On a road: only terrain on the next steps (a tree grown, a rock) counts as boxed in; a crowd or a wall it breaks is not a stall.
                to = c;
                bool terrain = false;
                for (int step = 0; step < 3; step++)
                {
                    int n = field.NextCell(to);
                    if (n < 0) break;
                    terrain |= Grid.Solid(n, lakesFrozen) && !SwimsIn(k, n);
                    to = n;
                }
                // 22 Nov, rules 97 (the stuck watch, abbey: a runner at the foot of a cliff stepped into it for good, its road south clear): a
                // clear road ahead it does not walk counts as boxed in too.
                if (!terrain && !(Rules >= RulesPassFighters && !WaitsOnPurpose(s) && RoadClear(s, pos, 3))) return;
            }
            else
            {
                int cx = c % Grid.Width, cy = c / Grid.Width;
                float best = float.MaxValue;
                for (int r = 1; r <= 40 && to < 0; r++)
                {
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                            int x = cx + dx, y = cy + dy;
                            if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) continue;
                            int n = y * Grid.Width + x;
                            if (field.dist[n] == FlowField.Unreachable || (Grid.Solid(n, lakesFrozen) && !SwimsIn(k, n))) continue;
                            float d = Vec2.DistSq(Grid.CellCentre(n), pos);
                            if (d < best) { best = d; to = n; }
                        }
                }
            }
            if (to < 0) return;                                 // no road anywhere near: a sealed pass, it stays sealed
            var at = Grid.CellCentre(to);
            e.unstickX[s] = at.x; e.unstickY[s] = at.y;
            e.unstickLeft[s] = Vec2.Dist(pos, at) / Math.Max(0.1f, k.Speed) + 1f;
        }

        /// <summary>14 Nov: the slot of the wall its road crosses within the next three tiles, or null.</summary>
        /// <summary>16 Nov (a night at its cap lists who is left): this enemy's road field cannot reach the goal from where it stands.</summary>
        public bool NoPath(int s)
        {
            int c = Grid.CellOf(new Vec2(Enemies.x[s], Enemies.y[s]));
            return c < 0 || FieldAt(Enemies.kind[s], c).dist[c] == FlowField.Unreachable;
        }

        int? WallAhead(int s, Vec2 pos)
        {
            int c = Grid.CellOf(pos);
            var field = FieldAt(Enemies.kind[s], c);
            if (field.dist[c] == FlowField.Unreachable) return null;
            for (int step = 0; step < 3; step++)
            {
                int n = field.NextCell(c);
                if (n < 0) return null;
                int wid = Grid.WallBetween(c, n);
                if (wid != 0) return Walls.TryResolve(wid, out int ws) ? ws : (int?)null;
                c = n;
            }
            return null;
        }

        /// <summary>The walk out of a pocket: straight at the road tile, through what boxes it in; done on arrival or when its time is up.</summary>
        void StepUnstick(int s, EnemyKind k, Vec2 pos, float dt)
        {
            var e = Enemies;
            var to = new Vec2(e.unstickX[s], e.unstickY[s]);
            float d = Vec2.Dist(pos, to), step = k.Speed * dt;
            e.unstickLeft[s] -= dt;
            if (d <= step || e.unstickLeft[s] <= 0) { if (d <= step) { e.x[s] = to.x; e.y[s] = to.y; } e.unstickLeft[s] = 0; e.stillX[s] = e.x[s]; e.stillY[s] = e.y[s]; e.stillFor[s] = 0; return; }
            var dir = (to - pos) * (1f / d);
            var next = new Vec2(pos.x + dir.x * step, pos.y + dir.y * step);
            int ca = Grid.CellOf(pos), cb = Grid.CellOf(next);
            // Through trees, thick woods and banks, never into mountain rock or water it cannot swim, a wall or a building: there it stops (and fights as usual).
            byte ground = Grid.TerrainAt(next);
            bool rockOrWater = ground == Grid.Mountain || (Grid.SolidTerrain(ground, lakesFrozen) && ground != Grid.Forest && !SwimsIn(k, cb));
            if (ca != cb && (rockOrWater || Grid.WallBetween(ca, cb) != 0 || (Grid.blocker[cb] != 0 && Grid.blocker[cb] != Grid.blocker[ca]))) { e.unstickLeft[s] = 0; return; }
            if (!k.Flies && !k.Ethereal && Rules >= RulesWallStandOff) next = KeepOffWalls(k, pos, next);   // level 11: this walk too stays off a wall's line
            e.x[s] = next.x; e.y[s] = next.y;
            FaceEnemy(s, dir);
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
        }

        /// <summary>Every standing tree under its body goes: TreeTrampled and NodeRemoved, no wood. Allocates nothing.</summary>
        void Trample(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            if (treeCount == 0) return;
            bool any = false;
            for (int i = 0; i < Nodes.High; i++)
            {
                if (!Nodes.IsAlive(i)) continue;
                ref readonly Node n = ref Nodes.items[i];
                if (!TreeStands(n) || Vec2.Dist(pos, n.Pos) > k.Radius + n.Radius) continue;
                events.Add(CoreEvents.TreeTrampled, n.Id, n.Item, Enemies.IdOf(s), 0, n.Pos);
                RemoveNode(i, events);
                any = true;
            }
            if (any) StructureChanged();
        }

        // ----- wide hits -----

        /// <summary>
        /// A boss's blow lands on everything under its width: every other wall piece within its half size of where the blow lands, and every
        /// other building there (never the goal unless it is what it hit). The struck thing itself is already paid for (exceptId).
        /// </summary>
        void WideHit(EnemyKind k, Vec2 at, float damage, int exceptId)
        {
            if (!k.Great || damage <= 0) return;
            float r = k.Radius;
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref Wall tw = ref Walls.items[w];
                if (tw.Id == exceptId || tw.Hp <= 0) continue;
                if (DistPointSegment(at, tw.From, tw.To) <= r && Reaches(at, WallSpot(at, tw.From, tw.To), ReachWay.Floor)) tw.Hp -= damage * Tables.Walls[tw.Kind].GreatTakes; // 11 Nov night: same floor only; 18 Nov: the wall kind's own share
            }
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Working(b) || b == goalSlot) continue;
                ref Building tb = ref Buildings.items[b];
                if (tb.Id == exceptId) continue;
                if (RectGap(at, tb) <= r && Reaches(at, tb.Pos, ReachWay.Floor)) HurtBuilding(ref tb, damage);
            }
        }

        /// <summary>Tools only (the difficulty bench): told each time the core is hurt, with the enemy kind that did it.</summary>
        public Action<int, float> OnCoreHurt;

        /// <summary>21 Nov (the end screen's cause): the enemy kind whose blow or shot last hurt the goal, -1 while none has. A burn ticking on keeps the kind that struck before it.</summary>
        [SaveAdded(20)] public int GoalLastHitKind = -1;

        void HurtBuilding(ref Building b, float damage, int byKind = -1)
        {
            if (byKind >= 0 && b.Id == Buildings.items[goalSlot].Id)
            {
                GoalLastHitKind = byKind;
                OnCoreHurt?.Invoke(byKind, damage);
            }
            b.Hp -= damage;
            b.PendingDamage += damage;
            b.LastHitTick = Tick;
            if (b.Protected && b.Hp < 0) b.Hp = 0;
        }

        static Vec2 ClosestOnRect(Vec2 p, in Building b) => new Vec2(Math.Max(b.Pos.x - b.Half, Math.Min(b.Pos.x + b.Half, p.x)), Math.Max(b.Pos.y - b.Half, Math.Min(b.Pos.y + b.Half, p.y)));

        // ----- the charge (the ox) -----

        /// <summary>Turns toward what it is hitting (a wall piece, a building, a unit), when it is hitting something.</summary>
        void FaceTarget(int s, Vec2 pos)
        {
            var e = Enemies;
            int id = e.targetId[s];
            if (e.state[s] != (byte)EnemyState.Attacking || id == 0) return;
            if (Walls.TryResolve(id, out int ws)) FaceEnemy(s, ClosestOnSegment(pos, Walls.items[ws].From, Walls.items[ws].To) - pos);
            else if (Buildings.TryResolve(id, out int bs)) FaceEnemy(s, ClosestOnRect(pos, Buildings.items[bs]) - pos);
            else if (Units.TryResolve(id, out int us)) FaceEnemy(s, new Vec2(Units.x[us], Units.y[us]) - pos);
        }

        /// <summary>The first wall piece on this enemy's road to the base within reach of pos (0: none, the way is open that far).</summary>
        /// <summary>The first wall piece this enemy's own road crosses within reach metres, 0: none (its road is open that far).</summary>
        public int RoadWall(int s, float reach) => WallOnOwnRoad(s, Tables.Enemies[Enemies.kind[s]], new Vec2(Enemies.x[s], Enemies.y[s]), reach);

        int WallOnOwnRoad(int s, EnemyKind k, Vec2 pos, float reach)
        {
            int a = Grid.CellOf(pos);
            var field = FieldAt(Enemies.kind[s], a);
            int b = field.NextCell(a);
            for (int guard = 0; guard < 128 && b >= 0 && b != a; guard++)
            {
                if (Vec2.Dist(pos, Grid.CellCentre(b)) > reach) return 0;
                int w = Grid.WallBetween(a, b);
                if (w != 0) return w;
                a = b; b = field.NextCell(a);
            }
            return 0;
        }

        /// <summary>The run it wants before a charge: ChargeBackOff, and never less than MinChargeRun.</summary>
        static float RunUp(EnemyKind k) => Math.Max(MinChargeRun, k.ChargeBackOff);

        /// <summary>
        /// A wall piece straight ahead within ChargeWithin: it charges at it, backing off first to a run of RunUp when it stands closer.
        /// False when none.
        /// </summary>
        bool StartCharge(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            if (Rules >= RulesOxFirst) return ChargeAnyWall(s, k, pos, events);
            var dir = Facing(s);
            int best = -1;
            float bestAlong = float.MaxValue;
            // 18 Nov, rules 34 (his abbey run 11:40: it stood hitting the piece its road crosses, charge ready, because a neighbour piece of the
            // same line was as near by its middle and came first): the road's piece is chosen first, measured at its point nearest the ox.
            bool byRoad = Rules >= RulesOxAim;
            int wanted = byRoad ? WallOnOwnRoad(s, k, pos, k.ChargeWithin + k.Radius + Grid.CellSize * 2f) : 0;
            if (byRoad && wanted == 0) return false;
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall tw = ref Walls.items[w];
                if (byRoad && tw.Id != wanted) continue;
                var m = byRoad ? ClosestOnSegment(pos, tw.From, tw.To) : (tw.From + tw.To) * 0.5f;
                float dx = m.x - pos.x, dy = m.y - pos.y;
                float along = dx * dir.x + dy * dir.y;
                float side = Math.Abs(dx * dir.y - dy * dir.x);
                if (along <= 0 || side > k.Radius) continue;
                float run = along - k.Radius;
                if (run < -0.5f || run > k.ChargeWithin) continue;
                if (along < bestAlong) { bestAlong = along; best = w; }
            }
            if (best < 0) return false;
            // 17 Nov, rules 29 (Yassine: "smash walls that actually lead to the main base, not residuals of walls"): only the first wall piece its
            // road to the base crosses (the road weighs walls, so it goes round a stub or through an open gap instead).
            if (!byRoad && Rules >= RulesOxRoute && WallOnOwnRoad(s, k, pos, k.ChargeWithin + k.Radius + Grid.CellSize * 2f) != Walls.items[best].Id) return false;
            ref readonly Wall target = ref Walls.items[best];
            var e = Enemies;
            var aim = (target.From + target.To) * 0.5f;
            e.chargeWall[s] = target.Id;
            e.leapToX[s] = aim.x; e.leapToY[s] = aim.y;
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
            e.windup[s] = 0;
            float run0 = bestAlong - k.Radius;
            if (run0 >= RunUp(k)) BeginRun(s, k, pos, events);
            else e.backLeft[s] = (RunUp(k) - run0) / Math.Max(0.1f, k.Speed) + 1f; // walking backwards, a second's slack
            return true;
        }

        /// <summary>
        /// 18 Nov, rules 38 (Yassine, his abbey run 20:21, three oxen and none charged: "It should be the first thing they do as soon as they see
        /// a wall at range"): with its charge ready, any wall or gate piece within ChargeWithin of its body, ahead of it or the one it is
        /// hitting, is charged at once. Its road only picks which when several are in reach (the road's piece, then the one it hits, then the
        /// nearest); it never cancels a charge. So it never lands a plain blow on a wall with its charge ready.
        /// </summary>
        bool ChargeAnyWall(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            var dir = Facing(s);
            int hitting = e.state[s] == (byte)EnemyState.Attacking ? e.targetId[s] : 0;
            int road = WallOnOwnRoad(s, k, pos, k.ChargeWithin + k.Radius + Grid.CellSize * 2f);
            int best = -1, bestRank = int.MaxValue;
            float bestDist = float.MaxValue;
            Vec2 bestAt = default;
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall tw = ref Walls.items[w];
                if (tw.Hp <= 0) continue;
                var at = ClosestOnSegment(pos, tw.From, tw.To);
                float dist = Vec2.Dist(pos, at);
                if (dist - k.Radius > k.ChargeWithin) continue;
                bool hits = tw.Id == hitting;
                if (!hits && (at.x - pos.x) * dir.x + (at.y - pos.y) * dir.y <= 0) continue;   // behind it
                // 18 Nov, rules 44 (Yassine: "the ox always charges to finish walls he already passed"): only what stands in its way: the piece
                // its road crosses, the one it is hitting, or one straight ahead along its road within its body's width.
                if (Rules >= RulesOxAhead && !hits && tw.Id != road && !OnItsWay(s, k, pos, at)) continue;
                if (!hits && !Reaches(pos, WallSpot(pos, tw.From, tw.To), ReachWay.Floor)) continue;             // another floor
                // 19 Nov, rules 50 (world's oxcharge scene: trees between it and a wall's end; it slid along them, the run ran out, 0 hits): only a
                // piece its body can run straight at.
                if (Rules >= RulesClearRun && !RunClear(k, pos, at)) continue;
                int rank = tw.Id == road ? 0 : hits ? 1 : 2;
                if (rank < bestRank || (rank == bestRank && dist < bestDist)) { best = w; bestRank = rank; bestDist = dist; bestAt = at; }
            }
            int bestId = best >= 0 ? Walls.items[best].Id : 0;
            // 19 Nov night, rules 76 (Yassine accepted design's pick: the ox charges buildings and towers in its way too, not only walls): a
            // standing building in its way, or the one it is hitting, under the same clear run rule; a wall on its road still comes first.
            if (Rules >= RulesOxBuildings && bestRank > 0)
                for (int b = 0; b < Buildings.High; b++)
                {
                    if (!Buildings.IsAlive(b) || b == goalSlot) continue;
                    ref readonly Building tb = ref Buildings.items[b];
                    if (tb.Wrecked) continue;
                    var at = ClosestOnRect(pos, tb);
                    float dist = Vec2.Dist(pos, at);
                    if (dist - k.Radius > k.ChargeWithin) continue;
                    bool hits = tb.Id == hitting;
                    if (!hits && (at.x - pos.x) * dir.x + (at.y - pos.y) * dir.y <= 0) continue;
                    if (!hits && !OnItsWay(s, k, pos, at)) continue;
                    if (HeightAround ? !Reaches(pos, tb.Pos, ReachWay.Floor) : !hits && !Reaches(pos, at, ReachWay.Floor)) continue;   // rules 124: by where it stands, even the one it hits
                    if (!RunClear(k, pos, at)) continue;
                    int rank = hits ? 1 : 2;
                    if (rank < bestRank || (rank == bestRank && dist < bestDist)) { bestId = tb.Id; bestRank = rank; bestDist = dist; bestAt = at; }
                }
            if (bestId == 0) return false;
            ChargeAtId(s, k, pos, bestId, bestAt, bestDist, events);
            return true;
        }

        /// <summary>Rules 76: the point of a charge target (a wall piece or a standing building) nearest pos; false when it is gone.</summary>
        bool ChargeTarget(int id, Vec2 pos, out Vec2 at)
        {
            at = default;
            if (Walls.TryResolve(id, out int ws)) { at = ClosestOnSegment(pos, Walls.items[ws].From, Walls.items[ws].To); return true; }
            if (Buildings.TryResolve(id, out int bs) && !Buildings.items[bs].Wrecked) { at = ClosestOnRect(pos, Buildings.items[bs]); return true; }
            return false;
        }

        void ChargeAt(int s, EnemyKind k, Vec2 pos, int wallSlot, Vec2 at, float dist, EventBuffer events) => ChargeAtId(s, k, pos, Walls.items[wallSlot].Id, at, dist, events);

        void ChargeAtId(int s, EnemyKind k, Vec2 pos, int targetId, Vec2 at, float dist, EventBuffer events)
        {
            var e = Enemies;
            e.chargeWall[s] = targetId;
            e.leapToX[s] = at.x; e.leapToY[s] = at.y;
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
            e.windup[s] = 0;
            float run0 = dist - k.Radius;
            if (run0 >= RunUp(k)) BeginRun(s, k, pos, events);
            else e.backLeft[s] = (RunUp(k) - Math.Max(0f, run0)) / Math.Max(0.1f, k.Speed) + 1f; // walking backwards, a second's slack
        }

        /// <summary>
        /// 18 Nov, rules 45 (world's ox scene on rules 44: three plain blows on a wooden wall): an enemy that charges, its charge ready, about to
        /// strike a wall or gate piece charges it instead. Rules 44 chooses what it goes for; whatever wall it does come to strike is charged.
        /// </summary>
        internal bool ChargeInsteadOfBlow(int s, EnemyKind k, int wallSlot, EventBuffer events)
        {
            var e = Enemies;
            if (Rules < RulesNoPlainBlow || k.ChargeWithin <= 0 || k.ChargeDamage <= 0) return false;
            if (e.abilityIn[s] > 0 || e.chargeLeft[s] > 0 || e.backLeft[s] > 0) return false;
            var pos = new Vec2(e.x[s], e.y[s]);
            ref readonly Wall w = ref Walls.items[wallSlot];
            var at = ClosestOnSegment(pos, w.From, w.To);
            ChargeAt(s, k, pos, wallSlot, at, Vec2.Dist(pos, at), events);
            return true;
        }

        /// <summary>Rules 76: as ChargeInsteadOfBlow, for a building (never the core) it is about to strike with its charge ready.</summary>
        bool ChargeInsteadOfBuildingBlow(int s, EnemyKind k, in Building b, EventBuffer events)
        {
            var e = Enemies;
            if (k.ChargeWithin <= 0 || k.ChargeDamage <= 0 || b.Id == GoalId) return false;
            if (e.abilityIn[s] > 0 || e.chargeLeft[s] > 0 || e.backLeft[s] > 0) return false;
            var pos = new Vec2(e.x[s], e.y[s]);
            var at = ClosestOnRect(pos, b);
            ChargeAtId(s, k, pos, b.Id, at, Vec2.Dist(pos, at), events);
            return true;
        }

        /// <summary>19 Nov, rules 50: the straight run from pos until the body touches at has no rock, woods, water or cliff in it (CanStep all the way).</summary>
        bool RunClear(EnemyKind k, Vec2 pos, Vec2 at)
        {
            float len = Vec2.Dist(pos, at) - k.Radius - WallTouchMargin;
            if (len <= 0) return true;
            var dir = (at - pos).Normalized;
            float stepLen = Grid.CellSize * 0.25f;
            int steps = Math.Max(1, (int)Math.Ceiling(len / stepLen));
            var prev = pos;
            for (int i = 1; i <= steps; i++)
            {
                var p = pos + dir * Math.Min(len, i * stepLen);
                if (!CanStep(k, prev, p)) return false;
                prev = p;
            }
            return true;
        }

        /// <summary>18 Nov, rules 44: this point lies ahead along the enemy's road (the way to its road's next cell) within its body's width.</summary>
        bool OnItsWay(int s, EnemyKind k, Vec2 pos, Vec2 at)
        {
            int c = Grid.CellOf(pos);
            int next = FieldAt(Enemies.kind[s], c).NextCell(c);
            if (next < 0) return false;
            var road = (Grid.CellCentre(next) - pos).Normalized;
            float dx = at.x - pos.x, dy = at.y - pos.y;
            return dx * road.x + dy * road.y > 0 && Math.Abs(dx * road.y - dy * road.x) <= k.Radius + 0.5f;
        }

        /// <summary>The run itself: ChargeStarted, then StepCharge carries it at ChargeSpeedScale to the wall piece.</summary>
        void BeginRun(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            e.backLeft[s] = 0;
            if (!ChargeTarget(e.chargeWall[s], pos, out var near)) { e.abilityIn[s] = Math.Min(1f, k.ChargeRecoverySeconds); return; }
            var aim = new Vec2(e.leapToX[s], e.leapToY[s]);
            FaceEnemy(s, aim - pos);
            float speed = Math.Max(0.1f, k.Speed * k.ChargeSpeedScale);
            float seconds = Math.Max(0f, Vec2.Dist(pos, near) - k.Radius) / speed;
            e.chargeLeft[s] = seconds + 0.5f; // a little slack: it hits when its body touches, or gives up
            e.state[s] = (byte)EnemyState.Walking;
            events.Add(CoreEvents.ChargeStarted, e.IdOf(s), e.kind[s], e.chargeWall[s], seconds, aim);
        }

        /// <summary>The back off before a run: it walks backwards, still facing the wall piece, until it has RunUp of room (or cannot go further).</summary>
        void StepBackOff(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            e.backLeft[s] -= SimTime.Dt;
            if (!ChargeTarget(e.chargeWall[s], pos, out var at)) { e.backLeft[s] = 0; e.abilityIn[s] = Math.Min(1f, k.ChargeRecoverySeconds); return; }
            float run = Vec2.Dist(pos, at) - k.Radius;
            if (run >= RunUp(k) || e.backLeft[s] <= 0) { BeginRun(s, k, pos, events); return; }
            var away = (pos - at).Normalized;
            MoveEnemy(s, k, pos, away, k.Speed * SimTime.Dt, events);
            bool stuck = e.x[s] == pos.x && e.y[s] == pos.y;
            FaceEnemy(s, at - new Vec2(e.x[s], e.y[s])); // backing up, eyes on the wall
            if (stuck) BeginRun(s, k, new Vec2(e.x[s], e.y[s]), events); // rock or water behind it: it runs from here
        }

        internal void StepCharge(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            e.chargeLeft[s] -= SimTime.Dt;
            if (!ChargeTarget(e.chargeWall[s], pos, out var at) || e.chargeLeft[s] <= 0)
            {
                e.chargeLeft[s] = 0;
                e.abilityIn[s] = Math.Min(1f, k.ChargeRecoverySeconds); // the piece fell or it never got there: it looks again soon
                return;
            }
            if (Vec2.Dist(pos, at) - k.Radius <= WallTouchMargin + 0.1f)
            {
                ThrowUnitsInLine(s, k, pos, pos, Facing(s), events);
                if (!Walls.TryResolve(e.chargeWall[s], out int ws))
                {
                    // rules 76: a building takes the charge's full blow; rules 124 (his ox that broke a tower up on a plateau): only one on its floor
                    int bid = e.chargeWall[s];
                    if (HeightAround && Buildings.TryResolve(bid, out int cb) && !Reaches(pos, Buildings.items[cb].Pos, ReachWay.Floor)) { e.chargeLeft[s] = 0; e.abilityIn[s] = Math.Min(1f, k.ChargeRecoverySeconds); return; }
                    float hit = EnemyDamage(s, k.ChargeDamage);
                    ForceHit(bid, hit, false, events);
                    bool down = !Buildings.TryResolve(bid, out int bs2) || Buildings.items[bs2].Wrecked || Buildings.items[bs2].Hp <= 0;
                    WideHit(k, at, hit, bid);
                    events.Add(CoreEvents.ChargeHit, e.IdOf(s), down ? 1 : 0, bid, hit, at);
                    e.chargeLeft[s] = 0;
                    e.abilityIn[s] = k.ChargeRecoverySeconds;
                    e.state[s] = (byte)EnemyState.Attacking;
                    e.targetId[s] = bid;
                    return;
                }
                ref Wall w = ref Walls.items[ws];
                float charge = EnemyDamage(s, k.ChargeDamage) * Tables.Walls[w.Kind].GreatTakes;   // 18 Nov: the wall kind's own share (1 by default)
                w.Hp -= charge;
                bool broke = w.Hp <= 0;
                WideHit(k, at, charge, w.Id);
                events.Add(CoreEvents.ChargeHit, e.IdOf(s), broke ? 1 : 0, w.Id, charge, at);
                e.chargeLeft[s] = 0;
                e.abilityIn[s] = k.ChargeRecoverySeconds;
                e.state[s] = (byte)EnemyState.Attacking;
                e.targetId[s] = w.Id;
                return;
            }
            var aim = new Vec2(e.leapToX[s], e.leapToY[s]);
            var dir = (aim - pos).Normalized;
            float step = k.Speed * k.ChargeSpeedScale * SimTime.Dt;
            var before = pos;
            if (Rules >= RulesOxTramples) TrampleEnemiesInLine(s, k, before, before + dir * (step + 0.5f), dir, events);   // out of its way first, half a metre ahead, or one of its own steers it aside
            MoveEnemy(s, k, pos, dir, step, events);
            ThrowUnitsInLine(s, k, before, new Vec2(e.x[s], e.y[s]), dir, events);
            if (e.x[s] == before.x && e.y[s] == before.y) e.chargeLeft[s] = Math.Min(e.chargeLeft[s], SimTime.Dt); // held short by rock or water: the charge ends
        }

        /// <summary>A unit's half width for the line hit: what the body of a running ox must come within to throw it.</summary>
        const float UnitHalf = 0.5f;
        const float ThrowStep = 0.25f;

        /// <summary>
        /// The charge's line hit (Yassine, 8 Nov): every unit the running body sweeps over this tick (from to to, as wide as the body) is thrown
        /// sideways, away from the line, until it stands ChargeThrow metres clear of the body's edge. Rock, water, a cliff or a wall stops the
        /// flight early; with no room on its own side it goes to the other.
        /// </summary>
        internal void ThrowUnitsInLine(int s, EnemyKind k, Vec2 from, Vec2 to, Vec2 dir, EventBuffer events)
        {
            if (k.ChargeThrow <= 0) return;
            var u = Units;
            float reach = k.Radius + UnitHalf;
            var side = new Vec2(-dir.y, dir.x);
            for (int i = 0; i < u.High; i++)
            {
                if (!u.IsAlive(i) || u.hp[i] <= 0) continue;
                var at = new Vec2(u.x[i], u.y[i]);
                if (DistPointSegment(at, from, to) > reach) continue;
                var near = ClosestOnSegment(at, from, to);
                if (HeightAround && !Reaches(near, at, ReachWay.Floor)) continue;   // rules 124: one above or below the floor it runs on, as its trample
                float off = (at.x - near.x) * side.x + (at.y - near.y) * side.y;
                float want = k.Radius + k.ChargeThrow - Math.Abs(off);
                if (want <= 0) continue;
                var away = off >= 0 ? side : side * -1f;
                var land = Fly(at, away, want);
                if (land.x == at.x && land.y == at.y) land = Fly(at, away * -1f, k.Radius + k.ChargeThrow + Math.Abs(off));
                float flew = Vec2.Dist(at, land);
                if (flew <= 0) continue;
                u.x[i] = land.x; u.y[i] = land.y;
                events.Add(CoreEvents.UnitThrown, u.IdOf(i), u.kind[i], Enemies.IdOf(s), flew, land);
            }
        }

        /// <summary>
        /// 17 Nov, rules 22 (Yassine: "Kill and push them away along the way while it charges to the wall"): every enemy on foot the running body
        /// sweeps over is thrown aside as our units are (the floor rule holds: no flight over a cliff) and takes ChargeTrampleDamage, once a charge.
        /// </summary>
        void TrampleEnemiesInLine(int s, EnemyKind k, Vec2 from, Vec2 to, Vec2 dir, EventBuffer events)
        {
            var e = Enemies;
            var side = new Vec2(-dir.y, dir.x);
            int oxId = e.IdOf(s);
            for (int j = 0; j < e.High; j++)
            {
                if (j == s || !e.IsAlive(j) || e.hp[j] <= 0) continue;
                var jk = Tables.Enemies[e.kind[j]];
                if (jk.Flies || jk.Ethereal || jk.Stationary) continue;
                var at = new Vec2(e.x[j], e.y[j]);
                float reach = k.Radius + jk.Radius;
                if (DistPointSegment(at, from, to) > reach) continue;
                var near = ClosestOnSegment(at, from, to);
                if (Grid.CellOf(near) != Grid.CellOf(at) && Grid.CliffBetween(Grid.CellOf(near), Grid.CellOf(at))) continue;   // below or above the floor it runs on
                if (k.ChargeTrampleDamage > 0 && e.trampledUntil[j] <= Tick)
                {
                    e.trampledUntil[j] = Tick + (int)(Math.Max(1f, k.ChargeRecoverySeconds) * SimTime.TicksPerSecond);
                    float dmg = EnemyDamage(s, k.ChargeTrampleDamage);
                    if (!EnemiesImmortal) e.hp[j] -= dmg;
                    events.Add(CoreEvents.Hit, e.IdOf(j), (int)DamageKind.Physical, oxId, dmg, at);
                }
                if (k.ChargeThrow <= 0 || e.hp[j] <= 0) continue;
                float off = (at.x - near.x) * side.x + (at.y - near.y) * side.y;
                float want = reach + k.ChargeThrow - Math.Abs(off);
                if (want <= 0) continue;
                var away = off >= 0 ? side : side * -1f;
                var land = Fly(at, away, want);
                if (land.x == at.x && land.y == at.y) land = Fly(at, away * -1f, reach + k.ChargeThrow + Math.Abs(off));
                e.x[j] = land.x; e.y[j] = land.y;
            }
        }

        /// <summary>Where a thrown unit lands: up to far metres along way, a quarter metre at a time, never into what stops our people.</summary>
        Vec2 Fly(Vec2 at, Vec2 way, float far)
        {
            var p = at;
            for (float gone = 0; gone < far; gone += ThrowStep)
            {
                float step = Math.Min(ThrowStep, far - gone);
                var next = new Vec2(p.x + way.x * step, p.y + way.y * step);
                int here = Grid.CellOf(p), there = Grid.CellOf(next);
                if (there != here && (StopsUnits(there) || Grid.CliffBetween(here, there) || Grid.WallStopsUnits(here, there))) break;
                p = next;
            }
            return p;
        }

        // ----- the fire breath (the dragon) -----

        bool InCone(Vec2 mouth, Vec2 dir, float length, float cosHalf, Vec2 p, float extra)
        {
            float dx = p.x - mouth.x, dy = p.y - mouth.y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len > length + extra) return false;
            if (len <= extra + 0.01f) return true;
            return (dx * dir.x + dy * dir.y) / len >= cosHalf;
        }

        /// <summary>One breath's numbers, worked out once and handed to each part of it.</summary>
        struct Flame
        {
            public int Id; public Vec2 Mouth, Dir; public float Len, CosHalf;
            /// <summary>Rules 124: where the breather stands (the height question asks from there), how far round it to look, and how many metres up its flame still reaches (its row's breathReachUpMetres, his tall dragon).</summary>
            public Vec2 Body; public float Round, Up;
            /// <summary>Rules 35: the flame ends on the first stone wall or gate on its line.</summary>
            public bool StoneStops;
            /// <summary>The kind's own burn (seconds, per second) and what stone takes at once.</summary>
            public float Secs, Dps, Stone;
            /// <summary>Rules 64: anything of wood burns down in WoodSecs, whatever its size.</summary>
            public bool WoodBurnsDown; public float WoodSecs;
            /// <summary>Rules 64: the kind sweeps its flame.</summary>
            public bool Sweeps;
        }

        bool InFlame(in Flame f, Vec2 p, float extra) => InCone(f.Mouth, f.Dir, f.Len, f.CosHalf, p, extra);
        /// <summary>Rules 64, a sweeping flame: it reaches what stands in front of it within its length, not only the cone.</summary>
        static bool Swept(in Flame f, Vec2 p) => Vec2.Dist(f.Mouth, p) <= f.Len + 0.5f && (p.x - f.Mouth.x) * f.Dir.x + (p.y - f.Mouth.y) * f.Dir.y >= -0.5f;
        bool StoneHides(in Flame f, Vec2 p, int but) => f.StoneStops && BehindStone(f.Mouth, p, but);

        /// <summary>
        /// The breath: a cone from its mouth along its facing. Wooden things in it catch fire (walls that burn, wood buildings, belt tiles);
        /// stone takes BreathStoneScale of the fire at once. False (and no breath) while nothing stands in the cone.
        /// </summary>
        internal bool Breathe(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var f = new Flame { Dir = Facing(s), Len = k.BreathLength, Body = pos, Round = k.BreathLength + k.Radius + 0.5f, Up = k.BreathReachUpMetres };
            f.Mouth = pos + f.Dir * k.Radius;
            float half = (k.BreathHalfAngle + (Rules >= RulesMaterials ? k.BreathSweepDegrees * 0.5f : 0f)) * 3.14159265f / 180f;   // rules 64: a sweep widens the flame
            f.CosHalf = DetMath.Cos(half);
            if (!FlameFindsSomething(f)) return false;

            f.Id = Enemies.IdOf(s);
            // 18 Nov, rules 35 (Yassine: a stone wall stops the flame): the flame ends on the first stone wall or gate on its line and
            // hurts nothing behind one; wooden walls do not stop it.
            f.StoneStops = Rules >= RulesStoneStopsFire;
            float drawn = f.StoneStops ? StoneAlong(f.Mouth, f.Dir, f.Len) : f.Len;
            events.Add(CoreEvents.FireBreath, f.Id, ((int)Math.Round(Enemies.facing[s]) % 360 + 360) % 360, (int)Math.Round(k.BreathHalfAngle), drawn, f.Mouth);
            f.Secs = k.BreathBurnSeconds; f.Dps = EnemyDamage(s, k.BreathBurnPerSecond); f.Stone = f.Secs * f.Dps * k.BreathStoneScale;
            // 19 Nov night, rules 64 (Yassine: "it should really easily burn all wooden walls in 10 sec and also the trap, anything made of
            // wood"): anything of wood the flame catches burns down in BurnSecondsWood, whatever its size; stone and iron do not burn.
            f.WoodBurnsDown = Rules >= RulesMaterials;
            f.WoodSecs = Math.Max(0.5f, Tables.BurnSecondsWood);
            f.Sweeps = k.BreathSweepDegrees > 0;
            var litNow = FlameOnWalls(f, events);
            if (litNow != null && litNow.Count > 0) FlameAlongWalls(f, litNow, events);
            FlameOnBuildings(f, events);
            FlameOnBelts(f, events);
            if (f.WoodBurnsDown) FlameOnTraps(f, events);
            if (k.BreathUnitBurnPerSecond > 0 && k.BreathUnitBurnSeconds > 0) FlameOnUnits(f, k.BreathUnitBurnSeconds, EnemyDamage(s, k.BreathUnitBurnPerSecond), events);
            return true;
        }

        /// <summary>Something stands in the cone: a wall, a building, a belt tile, the core or a unit (the core and units call the breath too; it shows).</summary>
        bool FlameFindsSomething(in Flame f)
        {
            foreach (var t in InFlameReach(f, Around.Walls | Around.Buildings | Around.Belts))
                if (t.Kind == Around.Walls ? InFlame(f, (Walls.items[t.Slot].From + Walls.items[t.Slot].To) * 0.5f, 0.5f)
                    : t.Kind == Around.Buildings ? InFlame(f, Buildings.items[t.Slot].Pos, Buildings.items[t.Slot].Half) : InFlame(f, BeltPieces.items[t.Slot].Pos, 0.5f)) return true;
            // Units burn when the kind says so; the core never does (it is among the buildings above).
            for (int u = 0; u < Units.High; u++)
                if (Units.IsAlive(u) && InFlame(f, new Vec2(Units.x[u], Units.y[u]), 0.5f) && FlameReaches(f, new Vec2(Units.x[u], Units.y[u]))) return true;
            return false;
        }

        /// <summary>Rules 124: what round the breather its flame could reach, on its floor or up to its reach up (ThingsAround; the cone is asked after).</summary>
        List<Thing> InFlameReach(in Flame f, Around what) => ThingsAround(f.Body, f.Round, ReachWay.Floor, what, f.Up);

        /// <summary>Rules 124: the flame climbs to this spot (its floor, or up to its reach up); always before.</summary>
        bool FlameReaches(in Flame f, Vec2 p) => !HeightAround || Reaches(f.Body, p, ReachWay.Floor, f.Up);

        /// <summary>A wooden wall piece catches (or keeps) fire for secs, set alight by by (CaughtFire, Kind 0). The dragon's flame and a burning splash (rules 103) both light through here.</summary>
        void LightWall(int by, ref Wall tw, Vec2 m, float secs, float dps, EventBuffer events)
        {
            if (tw.BurnLeft <= 0) events.Add(CoreEvents.CaughtFire, tw.Id, 0, by, secs, m);
            tw.BurnLeft = Math.Max(tw.BurnLeft, secs);
            tw.BurnDps = Math.Max(tw.BurnDps, dps);
        }

        /// <summary>A building catches (or keeps) fire (CaughtFire, Kind 1).</summary>
        static void LightBuilding(int by, ref Building tb, float secs, float dps, EventBuffer events)
        {
            if (tb.BurnLeft <= 0) events.Add(CoreEvents.CaughtFire, tb.Id, 1, by, secs, tb.Pos);
            tb.BurnLeft = Math.Max(tb.BurnLeft, secs);
            tb.BurnDps = Math.Max(tb.BurnDps, dps);
        }

        /// <summary>A belt tile catches (or keeps) fire (CaughtFire, Kind 2).</summary>
        static void LightBelt(int by, ref BeltPiece q, float secs, float dps, EventBuffer events)
        {
            if (q.BurnLeft <= 0) events.Add(CoreEvents.CaughtFire, q.Id, 2, by, secs, q.Pos);
            q.BurnLeft = Math.Max(q.BurnLeft, secs);
            q.BurnDps = Math.Max(q.BurnDps, dps);
        }

        /// <summary>A wooden trap starts burning: it is gone in secs (TrapBurning).</summary>
        static void LightTrap(int by, ref Trap tt, float secs, EventBuffer events)
        {
            if (tt.BurnLeft <= 0) events.Add(CoreEvents.TrapBurning, tt.Id, tt.Kind, by, secs, tt.Mid);
            tt.BurnLeft = tt.BurnLeft > 0 ? Math.Min(tt.BurnLeft, secs) : secs;
        }

        /// <summary>Rules 64: the burn per second that takes a wooden piece down in secs, at least atLeast (its burn rate is applied as it burns).</summary>
        float WoodWallDps(float atLeast, float secs, in Wall tw) => Math.Max(atLeast, tw.MaxHp / secs / Math.Max(0.01f, Tables.Walls[tw.Kind].BurnRate));

        /// <summary>Rules 64, the flame's: down in its wood seconds, at least its own burn.</summary>
        float WoodWallDps(in Flame f, in Wall tw) => WoodWallDps(f.Dps, f.WoodSecs, tw);

        /// <summary>The walls in the flame: wood catches fire, stone takes its share at once. Gives the pieces lit, for a sweeping flame of rules 67 (null otherwise).</summary>
        List<int> FlameOnWalls(in Flame f, EventBuffer events)
        {
            List<int> litNow = f.WoodBurnsDown && Rules >= RulesFlameAlong && f.Sweeps ? (flameLit ??= new List<int>(16)) : null; litNow?.Clear();   // 23 Nov: one list kept (World.Throw.cs)
            foreach (var t in InFlameReach(f, Around.Walls))
            {
                int w = t.Slot;
                ref Wall tw = ref Walls.items[w];
                var m = (tw.From + tw.To) * 0.5f;
                // Rules 64, a sweeping flame: along a wall it reaches every piece in front of it within its length, not only the cone.
                bool swept = f.WoodBurnsDown && f.Sweeps && Swept(f, m);
                if (!swept && !InFlame(f, m, 0.5f)) continue;
                if (StoneHides(f, m, tw.Id)) continue;
                bool wood = f.WoodBurnsDown ? Tables.Walls[tw.Kind].Material == Materials.Wood : Tables.Walls[tw.Kind].Burns;
                if (!wood) { tw.Hp -= f.Stone; continue; }
                LightWall(f.Id, ref tw, m, f.WoodBurnsDown ? f.WoodSecs : f.Secs, f.WoodBurnsDown ? WoodWallDps(f, tw) : f.Dps, events);
                litNow?.Add(w);
            }
            return litNow;
        }

        /// <summary>
        /// 19 Nov night, rules 67 (world's scene: a drake facing the middle of a 10 piece wooden wall lit 1 to 3 pieces): a sweeping flame runs
        /// along the wooden face it hits, so every wooden piece on the same straight line within its flame length of a piece it lit catches too.
        /// </summary>
        void FlameAlongWalls(in Flame f, List<int> litNow, EventBuffer events)
        {
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w) || litNow.Contains(w)) continue;
                ref Wall tw = ref Walls.items[w];
                if (Tables.Walls[tw.Kind].Material != Materials.Wood) continue;
                var m = (tw.From + tw.To) * 0.5f;
                if (!OnALitLine(f, litNow, tw, m)) continue;
                LightWall(f.Id, ref tw, m, f.WoodSecs, WoodWallDps(f, tw), events);
            }
        }

        /// <summary>The piece lies on the straight line of a piece the flame lit, within the flame's length of it.</summary>
        bool OnALitLine(in Flame f, List<int> litNow, in Wall tw, Vec2 m)
        {
            for (int i = 0; i < litNow.Count; i++)
            {
                ref readonly Wall lw = ref Walls.items[litNow[i]];
                var d = lw.To - lw.From;
                float l2 = d.LengthSq;
                if (l2 < 1e-6f) continue;
                var lm = (lw.From + lw.To) * 0.5f;
                float cross = Math.Abs(d.x * (m.y - lm.y) - d.y * (m.x - lm.x)) / (float)Math.Sqrt(l2);   // off its line
                var e2 = tw.To - tw.From;
                float par = Math.Abs(d.x * e2.y - d.y * e2.x);
                if (cross < 0.05f && par < 0.05f * l2 && Vec2.Dist(m, lm) <= f.Len + 0.5f) return true;
            }
            return false;
        }

        void FlameOnBuildings(in Flame f, EventBuffer events)
        {
            foreach (var t in InFlameReach(f, Around.Buildings))
            {
                if (t.Slot == goalSlot) continue;
                ref Building tb = ref Buildings.items[t.Slot];
                if (!InFlame(f, tb.Pos, tb.Half)) continue;
                if (StoneHides(f, tb.Pos, 0)) continue;
                if (tb.Material != 0) { HurtBuilding(ref tb, f.Stone); continue; }
                LightBuilding(f.Id, ref tb, f.WoodBurnsDown ? f.WoodSecs : f.Secs, f.WoodBurnsDown ? Math.Max(f.Dps, tb.MaxHp / f.WoodSecs) : f.Dps, events);
            }
        }

        void FlameOnBelts(in Flame f, EventBuffer events)
        {
            foreach (var t in InFlameReach(f, Around.Belts))
            {
                ref BeltPiece q = ref BeltPieces.items[t.Slot];
                if (!InFlame(f, q.Pos, 0.5f)) continue;
                if (StoneHides(f, q.Pos, 0)) continue;
                LightBelt(f.Id, ref q, f.WoodBurnsDown ? f.WoodSecs : f.Secs, f.WoodBurnsDown ? Math.Max(f.Dps, q.MaxHp / f.WoodSecs) : f.Dps, events);
            }
        }

        /// <summary>Rules 64: wooden traps in the flame catch fire too, and are gone when they have burnt.</summary>
        void FlameOnTraps(in Flame f, EventBuffer events)
        {
            foreach (var t in InFlameReach(f, Around.Traps))
            {
                ref Trap tt = ref Traps.items[t.Slot];
                if (Tables.Traps[tt.Kind].Material != Materials.Wood) continue;
                // rules 67: a sweeping flame reaches every wooden trap in front of it within its length, as it does walls
                bool sweptTrap = Rules >= RulesFlameAlong && f.Sweeps && Swept(f, tt.Mid);
                if (!sweptTrap && !InFlame(f, tt.Mid, 0.5f)) continue;
                if (StoneHides(f, tt.Mid, 0)) continue;
                LightTrap(f.Id, ref tt, f.WoodSecs, events);
            }
        }

        /// <summary>Units in the flame burn for the kind's unit burn (when the kind has one).</summary>
        void FlameOnUnits(in Flame f, float seconds, float perSecond, EventBuffer events)
        {
            var u = Units;
            foreach (var t in InFlameReach(f, Around.Units))
            {
                int i = t.Slot;
                if (u.invulnerable[i]) continue;
                var at = new Vec2(u.x[i], u.y[i]);
                if (!InFlame(f, at, 0.5f)) continue;
                if (StoneHides(f, at, 0)) continue;
                if (u.burnLeft[i] <= 0) events.Add(CoreEvents.CaughtFire, u.IdOf(i), 3, f.Id, seconds, at);
                u.burnLeft[i] = Math.Max(u.burnLeft[i], seconds);
                u.burnDps[i] = Math.Max(u.burnDps[i], perSecond);
            }
        }

        /// <summary>Rules 35: a stone wall or gate piece (one that does not burn), other than but, stands across the line from a to b.</summary>
        bool BehindStone(Vec2 a, Vec2 b, int but)
        {
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall tw = ref Walls.items[w];
                if (tw.Id == but || Tables.Walls[tw.Kind].Burns) continue;
                if (SegmentsCross(a, b, tw.From, tw.To)) return true;
            }
            return false;
        }

        /// <summary>How far the flame runs from the mouth along dir before the first stone piece across its middle line (len when none).</summary>
        float StoneAlong(Vec2 mouth, Vec2 dir, float len)
        {
            float best = len;
            var end = mouth + dir * len;
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall tw = ref Walls.items[w];
                if (Tables.Walls[tw.Kind].Burns || !SegmentsCross(mouth, end, tw.From, tw.To)) continue;
                // where the middle line meets the piece
                var r = end - mouth; var q = tw.To - tw.From;
                float den = r.x * q.y - r.y * q.x;
                if (Math.Abs(den) < 1e-6f) continue;
                float t = ((tw.From.x - mouth.x) * q.y - (tw.From.y - mouth.y) * q.x) / den;
                best = Math.Min(best, Math.Max(0f, t) * len);
            }
            return best;
        }

        static bool SegmentsCross(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            // a and b strictly on either side of the piece's line; the piece's ends may touch the a to b line (a joint between two pieces stops it too)
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 >= 0 && d4 <= 0) || (d3 <= 0 && d4 >= 0));
        }
        static float Cross(Vec2 o, Vec2 p, Vec2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);

        /// <summary>Units on fire lose hit points each tick until it is out (SweepDead takes the ones it kills).</summary>
        void StepUnitFires()
        {
            float dt = SimTime.Dt;
            var u = Units;
            for (int i = 0; i < u.High; i++)
            {
                if (!u.IsAlive(i) || u.burnLeft[i] <= 0) continue;
                u.burnLeft[i] -= dt;
                if (!u.invulnerable[i]) u.hp[i] -= u.burnDps[i] * dt;
                if (u.burnLeft[i] <= 0) { u.burnLeft[i] = 0; u.burnDps[i] = 0; }
            }
        }

        /// <summary>Wood buildings on fire lose hit points each tick until the fire is out (walls in StepWalls, belt tiles in the belt step).</summary>
        void StepBuildingFires()
        {
            float dt = SimTime.Dt;
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Working(b)) continue;
                ref Building tb = ref Buildings.items[b];
                if (tb.BurnLeft <= 0) continue;
                if (tb.Material != 0) { tb.BurnLeft = 0; tb.BurnDps = 0; continue; } // stone never burns
                tb.BurnLeft -= dt;
                HurtBuilding(ref tb, tb.BurnDps * dt);
                if (tb.BurnLeft <= 0) { tb.BurnLeft = 0; tb.BurnDps = 0; }
            }
        }

        // ----- the crush (the colossus) -----

        /// <summary>
        /// The crush: once anything stands within SmashRadius of its centre, every unit there dies (SmashKillsUnits), every wall piece and
        /// building there (the goal too) takes SmashDamage. False while nothing is in reach.
        /// </summary>
        internal bool Crush(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            float reach = k.SmashRadius;
            var near = ThingsAround(pos, reach, ReachWay.Floor, Around.Structures | Around.Units);   // rules 124: not up a cliff
            if (near.Count == 0) return false;
            int killed = 0;
            float crush = EnemyDamage(s, k.SmashDamage);
            foreach (var t in near)
                switch (t.Kind)
                {
                    case Around.Units: if (k.SmashKillsUnits && !Units.invulnerable[t.Slot]) { Units.hp[t.Slot] = 0; killed++; } break;
                    case Around.Walls: if (crush > 0) Walls.items[t.Slot].Hp -= crush; break;
                    case Around.Buildings: if (crush > 0) HurtBuilding(ref Buildings.items[t.Slot], crush, Enemies.kind[s]); break;
                    // Belts and forks under it too: a colossus with no bite would otherwise stand at a belt for ever (the sweep, 8 Nov).
                    case Around.Belts: if (crush > 0 && DistPointSegment(pos, BeltPieces.items[t.Slot].From, BeltPieces.items[t.Slot].To) <= reach) BeltPieces.items[t.Slot].Hp -= crush; break;
                    case Around.Forks: if (crush > 0) Splitters.items[t.Slot].Hp -= crush; break;
                }
            events.Add(CoreEvents.GroundCrushed, Enemies.IdOf(s), killed, 0, reach, pos);
            return true;
        }

        /// <summary>A shot from anything but a tower does nothing to a kind only towers hurt.</summary>
        bool ShrugsOff(EnemyKind k, int sourceId) => Takes(k, sourceId) <= 0f;

        /// <summary>
        /// The share of a hit from sourceId this kind takes (EnemyKind.TakesFromTowers and the rest): a tower, a unit by its kind, anything
        /// else. Before rules 98 only all or nothing (onlyTowersHurt).
        /// </summary>
        float Takes(EnemyKind k, int sourceId)
        {
            float share;
            if (Ids.Kind(sourceId) == Ids.KindBuilding && Buildings.TryResolve(sourceId, out int b) && Tables.Buildings[Buildings.items[b].Kind].Role == BuildingRole.Tower) share = k.TakesFromTowers;
            else if (Units.TryResolve(sourceId, out int u)) share = k.TakesFromUnitKind != null && Units.kind[u] < k.TakesFromUnitKind.Length && !float.IsNaN(k.TakesFromUnitKind[Units.kind[u]]) ? k.TakesFromUnitKind[Units.kind[u]] : k.TakesFromUnits;
            else share = k.TakesFromOther;
            return Rules >= RulesTakes ? Math.Max(0f, share) : share > 0f ? 1f : 0f;
        }

        /// <summary>A kind that leaves kin behind: on its death (not by daylight) they stand up on its spot.</summary>
        void LeaveKin(int s, EventBuffer events)
        {
            var e = Enemies;
            var k = Tables.Enemies[e.kind[s]];
            if (k.OnDeathKind < 0 || k.OnDeathCount <= 0) return;
            if (e.doomed[s] && e.tag[s] >= 0 && e.doomLeft[s] <= 0) return; // the light took it: nothing stands up
            var pos = new Vec2(e.x[s], e.y[s]);
            for (int c = 0; c < k.OnDeathCount; c++)
            {
                var at = SameFloorSpot(pos, new Vec2(pos.x + Rng.Range(-1f, 1f), pos.y + Rng.Range(-1f, 1f)));
                int child = SpawnEnemy(k.OnDeathKind, at);
                if (child == 0) Stats.SpawnsDelayed++;
                else events.Add(CoreEvents.EnemySpawned, child, k.OnDeathKind, e.IdOf(s), 0, at);
            }
        }
    }
}
