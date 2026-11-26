using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // What an enemy goes for: what it smashes, what it chases, the least guarded building, keeping its distance from the others.
    public sealed partial class World
    {
        /// <summary>How far a breaker looks for something to smash, in metres: as it walks, that sweeps a corridor this wide on each side of its path.</summary>
        // how far a breaker looks is Tables.BreakerSight (limits "breakerSightTiles")


        void FreezeTowersNear(int s, EnemyKind k, Vec2 pos, float reach, float seconds, int enemyId, EventBuffer events)
        {
            int memory = s * EnemyStore.FrozenMemory;
            // 14 Nov evening (the audit after FindSmash): only the buildings on the tiles within reach, taken in slot order as the whole scan took them.
            var near = SlotsNear(pos, reach + 4f, buildings: true);
            foreach (int b in near)
            {
                if (!Working(b)) continue;
                ref Building t = ref Buildings.items[b];
                if (Tables.Buildings[t.Kind].Role != BuildingRole.Tower || RectGap(pos, t) > reach || !Reaches(pos, t.Pos, ReachWay.Floor)) continue; // 11 Nov night: an aura, its own floor only
                if (k.FreezeOncePerTower)
                {
                    bool done = false;
                    for (int f = 0; f < EnemyStore.FrozenMemory; f++) if (Enemies.frozenTowers[memory + f] == t.Id) done = true;
                    if (done) continue;
                    // Remember it: shift the memory along, newest first.
                    for (int f = EnemyStore.FrozenMemory - 1; f > 0; f--) Enemies.frozenTowers[memory + f] = Enemies.frozenTowers[memory + f - 1];
                    Enemies.frozenTowers[memory] = t.Id;
                }
                if (t.FrozenLeft <= 0) events.Add(CoreEvents.TowerFrozen, t.Id, t.Kind, enemyId, seconds, t.Pos);
                t.FrozenLeft = Math.Max(t.FrozenLeft, seconds); // a freeze refreshes, it never adds up
            }
        }

        bool SmashAlive(int id)
        {
            if (id == 0) return false;
            if (Buildings.TryResolve(id, out int b)) return !Buildings.items[b].Wrecked;
            return Walls.TryResolve(id, out _) || BeltPieces.TryResolve(id, out _) || Splitters.TryResolve(id, out _);
        }

        /// <summary>
        /// What a breaker goes for, of everything of ours within sight: walls first, then buildings, then belt pieces and splitters last,
        /// so a wall in front of a belt protects it. The nearest within that class; ties go to the lower id. 0 when nothing is in sight.
        /// </summary>
        /// <summary>
        /// 14 Nov evening (his cold-months game, 1383 roamers on the dead soil, 70 ms a tick in FindSmash): per block of BlockTiles by BlockTiles
        /// tiles, whether any wall, building, belt tile, bridge or fork stands on it, remade when the layout changes. A query asks a handful of
        /// blocks instead of every tile, or every structure, round an enemy.
        /// </summary>
        [SaveAdded] bool[] structureBlocks;
        [SaveAdded] int structureBlocksVersion = -1;
        const int BlockTiles = 8;

        bool BlocksHoldStructures(int x0, int y0, int x1, int y1)
        {
            int bw = (Grid.Width + BlockTiles - 1) / BlockTiles, bh = (Grid.Height + BlockTiles - 1) / BlockTiles;
            if (structureBlocks == null || structureBlocks.Length != bw * bh || structureBlocksVersion != LayoutVersion)
            {
                if (structureBlocks == null || structureBlocks.Length != bw * bh) structureBlocks = new bool[bw * bh];
                Array.Clear(structureBlocks, 0, structureBlocks.Length);
                for (int c = 0; c < Grid.CellCount; c++)
                    if (buildingAt[c] != 0 || beltAt[c] != 0 || bridgeAt[c] != 0 || forkAt[c] != 0 || Grid.edgeNorth[c] != 0 || Grid.edgeEast[c] != 0)
                        structureBlocks[(c / Grid.Width) / BlockTiles * bw + (c % Grid.Width) / BlockTiles] = true;
                structureBlocksVersion = LayoutVersion;
            }
            int bx0 = Math.Max(0, x0 - 1) / BlockTiles, by0 = Math.Max(0, y0 - 1) / BlockTiles;   // a wall on an edge belongs to the tile below or left of it
            int bx1 = Math.Min(Grid.Width - 1, x1) / BlockTiles, by1 = Math.Min(Grid.Height - 1, y1) / BlockTiles;
            for (int by = by0; by <= by1; by++)
                for (int bx = bx0; bx <= bx1; bx++)
                    if (structureBlocks[by * bw + bx]) return true;
            return false;
        }

        [ThreadStatic] static List<int> wallsNear;

        /// <summary>The wall piece slots on the tile edges within this many metres of a point, each once, smallest slot first. Reused.</summary>
        List<int> WallSlotsNear(Vec2 pos, float metres) => TileSlotsNear(wallsNear ??= new List<int>(32), pos, metres, NearWalls);

        const int NearWalls = 0, NearBuildings = 1, NearBelts = 2;

        /// <summary>
        /// WallSlotsNear and SlotsNear: into list (cleared first), the slots of what stands on the tiles within this many metres of a point
        /// (what: NearWalls, NearBuildings or NearBelts, bridges included), each once, smallest slot first.
        /// </summary>
        List<int> TileSlotsNear(List<int> list, Vec2 pos, float metres, int what)
        {
            list.Clear();
            int r = (int)Math.Ceiling(metres / Grid.CellSize) + 1;
            int cx = Grid.CellX(pos.x), cy = Grid.CellY(pos.y);
            if (!BlocksHoldStructures(cx - r, cy - r, cx + r, cy + r)) return list;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(Grid.Height - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(Grid.Width - 1, cx + r); x++)
                {
                    int c = y * Grid.Width + x;
                    if (what == NearWalls)
                    {
                        if (Grid.edgeNorth[c] != 0 && Walls.TryResolve(Grid.edgeNorth[c], out int a)) list.Add(a);
                        if (Grid.edgeEast[c] != 0 && Walls.TryResolve(Grid.edgeEast[c], out int b)) list.Add(b);
                    }
                    else if (what == NearBuildings) { if (buildingAt[c] != 0) list.Add(buildingAt[c] - 1); }
                    else { if (beltAt[c] != 0) list.Add(beltAt[c] - 1); if (bridgeAt[c] != 0) list.Add(bridgeAt[c] - 1); }
                }
            list.Sort();
            int n = 0;
            for (int i = 0; i < list.Count; i++) if (n == 0 || list[n - 1] != list[i]) list[n++] = list[i];
            list.RemoveRange(n, list.Count - n);
            return list;
        }

        [ThreadStatic] static List<int> slotsNear;

        /// <summary>
        /// The building slots (or belt piece slots, bridges included) standing on the tiles within this many metres of a point, each once, smallest
        /// slot first: what a loop over the whole list would meet, in its order, among the near ones. Reused: read it before the next call.
        /// </summary>
        List<int> SlotsNear(Vec2 pos, float metres, bool buildings) => TileSlotsNear(slotsNear ??= new List<int>(64), pos, metres, buildings ? NearBuildings : NearBelts);

        /// <summary>Tests only: FindSmash as it was, every structure of the map scanned; the tile scan must give the same answer.</summary>
        internal int FindSmashEverywhere(Vec2 pos, float sight, EnemyKind by = null)
        {
            var pick = new SmashPick(this, pos, sight, by);
            for (int w = 0; w < Walls.High; w++)
                if (Walls.IsAlive(w)) pick.Consider(Walls.items[w].Id, 0, DistPointSegment(pos, Walls.items[w].From, Walls.items[w].To), WallSpot(pos, Walls.items[w].From, Walls.items[w].To));
            for (int b = 0; b < Buildings.High; b++)
                if (Working(b)) pick.Consider(Buildings.items[b].Id, 1, RectGap(pos, Buildings.items[b]), Buildings.items[b].Pos);
            for (int p = 0; p < BeltPieces.High; p++)
                if (BeltPieces.IsAlive(p)) pick.Consider(BeltPieces.items[p].Id, 2, DistPointSegment(pos, BeltPieces.items[p].From, BeltPieces.items[p].To), BeltPieces.items[p].Pos);
            for (int p = 0; p < Splitters.High; p++)
                if (Splitters.IsAlive(p)) pick.Consider(Splitters.items[p].Id, 2, Vec2.Dist(pos, Splitters.items[p].Pos), Splitters.items[p].Pos);
            return pick.Best;
        }

        internal int FindSmashNear(Vec2 pos, float sight, EnemyKind by = null) => FindSmash(pos, sight, by);

        /// <summary>
        /// The smash searches' running choice: within sight, reachable by its blow (11 Nov night: on another floor, it cannot hit it from
        /// here), the lowest class first (walls, buildings, belts), then the nearest, then the smaller id. Best is 0 until one is found.
        /// </summary>
        struct SmashPick
        {
            readonly World world; readonly Vec2 pos; readonly float sight; readonly EnemyKind by;
            int bestClass; float bestD;
            public int Best;

            public SmashPick(World world, Vec2 pos, float sight, EnemyKind by)
            {
                this.world = world; this.pos = pos; this.sight = sight; this.by = by;
                Best = 0; bestClass = int.MaxValue; bestD = float.MaxValue;
            }

            public void Consider(int id, int cls, float d, Vec2 at)
            {
                if (d > sight) return;
                if (by != null && !world.Reaches(by, pos, at, ReachWay.Floor)) return;
                if (cls < bestClass || (cls == bestClass && (d < bestD || (d == bestD && id < Best)))) { Best = id; bestClass = cls; bestD = d; }
            }
        }

        int FindSmash(Vec2 pos, float sight, EnemyKind by = null, bool walls = true)
        {
            var pick = new SmashPick(this, pos, sight, by);
            // 14 Nov evening (Yassine: "don't we have that map built ... Can't we reuse something like that?"): only the tiles within sight are
            // asked, through the tile maps the world keeps (buildings, belt tiles, bridges, forks, wall edges), not every structure of the map.
            // Anything within sight touches a tile whose centre is within sight plus half a tile's diagonal, so the answer is the same as the
            // whole scan (ties still go to the smaller id): no rules level.
            int r = (int)Math.Ceiling(sight / Grid.CellSize) + 1;
            int cx = Grid.CellX(pos.x), cy = Grid.CellY(pos.y);
            // First the coarse map (an 8 by 8 tile block holds a structure or not): nothing in the blocks round it, nothing to find.
            if (!BlocksHoldStructures(cx - r, cy - r, cx + r, cy + r)) return 0;
            int bw = (Grid.Width + BlockTiles - 1) / BlockTiles;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(Grid.Height - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(Grid.Width - 1, cx + r); x++)
                {
                    if (!structureBlocks[y / BlockTiles * bw + x / BlockTiles]) { x = (x / BlockTiles + 1) * BlockTiles - 1; continue; }   // an empty block: on to the next one
                    int c = y * Grid.Width + x;
                    int en = Grid.edgeNorth[c], ee = Grid.edgeEast[c];
                    if (walls && en != 0 && Walls.TryResolve(en, out int wn)) pick.Consider(en, 0, DistPointSegment(pos, Walls.items[wn].From, Walls.items[wn].To), WallSpot(pos, Walls.items[wn].From, Walls.items[wn].To));
                    if (walls && ee != 0 && Walls.TryResolve(ee, out int we)) pick.Consider(ee, 0, DistPointSegment(pos, Walls.items[we].From, Walls.items[we].To), WallSpot(pos, Walls.items[we].From, Walls.items[we].To));
                    int b = buildingAt[c] - 1;
                    if (b >= 0 && Working(b)) pick.Consider(Buildings.items[b].Id, 1, RectGap(pos, Buildings.items[b]), Buildings.items[b].Pos);
                    int bp = beltAt[c] - 1;
                    if (bp >= 0 && BeltPieces.IsAlive(bp)) pick.Consider(BeltPieces.items[bp].Id, 2, DistPointSegment(pos, BeltPieces.items[bp].From, BeltPieces.items[bp].To), BeltPieces.items[bp].Pos);
                    int up = bridgeAt[c] - 1;
                    if (up >= 0 && BeltPieces.IsAlive(up)) pick.Consider(BeltPieces.items[up].Id, 2, DistPointSegment(pos, BeltPieces.items[up].From, BeltPieces.items[up].To), BeltPieces.items[up].Pos);
                    int fk = forkAt[c] - 1;
                    if (fk >= 0 && Splitters.IsAlive(fk)) pick.Consider(Splitters.items[fk].Id, 2, Vec2.Dist(pos, Splitters.items[fk].Pos), Splitters.items[fk].Pos);
                }
            return pick.Best;
        }

        /// <summary>
        /// May this enemy's melee hit land now? Its cooldown must be over; a kind with a wind-up then starts the swing (AttackWindup
        /// event) and lands it only when the wind-up has run out. Walking away cancels a swing (MoveEnemy).
        /// </summary>
        bool ReadyToStrike(int s, EnemyKind k, Vec2 target, EventBuffer events)
        {
            if (Enemies.attackCooldown[s] > 0) return false;
            if (LightFuse(s, k, events)) return false;   // rules 54: a kind with a blast lights its fuse instead of striking
            if (k.WindupSeconds <= 0) return true;
            if (Enemies.windup[s] <= 0)
            {
                Enemies.windup[s] = k.WindupSeconds;
                events.Add(CoreEvents.AttackWindup, Enemies.IdOf(s), Enemies.kind[s], (int)Math.Round(k.WindupSeconds * SimTime.TicksPerSecond), k.WindupSeconds, target);
                return false;
            }
            Enemies.windup[s] -= SimTime.Dt;
            if (Enemies.windup[s] > 0) return false;
            Enemies.windup[s] = 0;
            return true;
        }

        /// <summary>
        /// 22 Nov, rules 98 (board hollowtide/necro-meteor, his "a fireball that takes time to build up"): how far this enemy's wind-up has
        /// got, 0 (none) to 1 (it lands now), for the drawing to grow what it holds.
        /// </summary>
        public float Charge01(int s)
        {
            var k = Tables.Enemies[Enemies.kind[s]];
            return k.WindupSeconds > 0f && Enemies.windup[s] > 0f ? Math.Max(0f, Math.Min(1f, 1f - Enemies.windup[s] / k.WindupSeconds)) : 0f;
        }

        void HitBeltThing(int s, EnemyKind k, ref float hp, int id, Vec2 at, EventBuffer events)
        {
            Enemies.state[s] = (byte)EnemyState.Attacking;
            Enemies.targetId[s] = id;
            if (!Reaches(k, new Vec2(Enemies.x[s], Enemies.y[s]), at, ReachWay.Floor)) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
            if (!ReadyToStrike(s, k, at, events)) return;
            float hit = StructureHit(s, k);
            hp -= hit;
            Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
            events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, Enemies.IdOf(s), hit, at);
        }

        /// <summary>Distance from a point to the edge of a building's footprint (0 inside).</summary>
        internal static float RectGap(Vec2 p, in Building b)
        {
            float dx = Math.Max(0f, Math.Abs(p.x - b.Pos.x) - b.Half), dy = Math.Max(0f, Math.Abs(p.y - b.Pos.y) - b.Half);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        internal static Vec2 ClosestOnSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSq;
            if (l2 < 1e-8f) return a;
            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2;
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return new Vec2(a.x + ab.x * t, a.y + ab.y * t);
        }

        /// <summary>Enemies push apart so a crowd spreads out instead of piling on one spot, each against every neighbour close enough to touch.</summary>
        public bool CrowdSpacing = true;
        /// <summary>Multiplies how far apart two enemies stand: 1 is body against body, more leaves a gap. Goes with the save: change it and a replay plays differently.</summary>
        public float CrowdSpacingScale = 1f;

        const int SpacingNeighbours = 24;
        /// <summary>Rules 97: how many road cells ahead must be clear for a walker to pass one standing to fight.</summary>
        const int PassCells = 2;
        const float MaxPushPerTick = 0.4f;
        const float SpacingSlop = 0.01f; // aims just past touching, so two bodies finish apart instead of closing on it for ever

        /// <summary>Does not give way in a shove: it cannot move, or it is hitting something. Whoever is walking steps round it.</summary>
        bool HoldsGround(int s, EnemyKind k) => k.Stationary || (Enemies.effects[s] & (byte)(Effects.Frozen | Effects.Stunned)) != 0 || Enemies.state[s] == (byte)EnemyState.Attacking;

        /// <summary>17 Nov, right of way: content's "rank" when given, else 2 a boss, 1 the front line (a shield), 0 the rest.</summary>
        static int RankOf(EnemyKind k) => k.Rank >= 0 ? k.Rank : k.Great ? 2 : k.ShieldArcDegrees > 0 ? 1 : 0;

        void SpaceOutEnemies()
        {
            var e = Enemies;
            float widest = 0;
            for (int i = 0; i < Tables.Enemies.Count; i++) widest = Math.Max(widest, Tables.Enemies[i].Radius);
            for (int s = 0; s < e.High; s++)
            {
                if (!StandingEnemy(s, out var k)) continue;
                if (k.Stationary || (e.effects[s] & (byte)(Effects.Frozen | Effects.Stunned)) != 0) continue;
                if (k.PileClimbs && Climbing(e.IdOf(s))) continue;   // rules 61: a climber is not jostled off its line
                var pos = new Vec2(e.x[s], e.y[s]);
                bool holds = HoldsGround(s, k);
                // 22 Nov, rules 97 (board hollowtide/enemy-stuck, his abbey night 9: archers stood in a line at the gate shooting over it and held
                // the ram and its group back all night): the back line gives way to the front line. One that fights from range (Shooter) is
                // never in the way of one that fights at the wall: the shooter takes the whole shove and the other walks on.
                bool backLine = Rules >= RulesPassFighters && Shooter(k);
                // The same day (valley, a crowd of runners held for good behind the one striking the wall beside a one metre gap): one whose road's
                // next PassCells cells are clear is not held back by one standing to fight either; it passes it.
                bool passes = Rules >= RulesPassFighters && !holds && RoadClear(s, pos, PassCells);
                int n = enemyBuckets.QueryNear(pos, (k.Radius + widest) * CrowdSpacingScale, e.x, e.y, queryBuffer, SpacingNeighbours);
                float px = 0, py = 0;
                for (int i = 0; i < n; i++)
                {
                    int o = queryBuffer[i];
                    if (o == s || !e.IsAlive(o)) continue;
                    var ko = Tables.Enemies[e.kind[o]];
                    if (ko.Flies != k.Flies) continue; // flyers pass over walkers
                    float dx = pos.x - e.x[o], dy = pos.y - e.y[o];
                    float min = (k.Radius + ko.Radius) * CrowdSpacingScale;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= min * min) continue;
                    if (d2 < 1e-6f) { px += o < s ? 0.05f : -0.05f; continue; } // same spot: split by slot order
                    bool otherHolds = HoldsGround(o, ko);
                    bool otherBackLine = Rules >= RulesPassFighters && Shooter(ko);
                    if (otherBackLine && !backLine) continue;                    // rules 97: a shooter never holds back the front line
                    if (passes && otherHolds) continue;                          // rules 97: nor one fighting beside a clear road
                    if (backLine && !otherBackLine) { float dd = (float)Math.Sqrt(d2); float give = (min + SpacingSlop - dd) / dd; px += dx * give; py += dy * give; continue; }   // it steps aside, all of the shove its own
                    // 17 Nov, rules 28 (his night 5: a big one held behind the small ones at his wall, another held by the pack where they come out): right of
                    // way. A higher rank never gives way to a lower one, holding ground or not; the lower one steps aside, all of the push its own.
                    int rankDiff = Rules >= RulesRightOfWay ? RankOf(k) - RankOf(ko) : 0;
                    if (rankDiff > 0) continue;
                    if (rankDiff == 0 && holds && !otherHolds) continue;        // the other one steps aside
                    bool big = Tramples(k), otherBig = Tramples(ko);
                    if (big && !otherBig) continue;                             // a trampler never gives way to the small ones (it always has a way)
                    float d = (float)Math.Sqrt(d2);
                    float push = (min + SpacingSlop - d) / d * (rankDiff < 0 || (otherHolds && !holds) || (otherBig && !big) ? 1f : 0.5f);
                    px += dx * push; py += dy * push;
                }
                float len2 = px * px + py * py;
                if (len2 < 1e-8f) continue;
                if (len2 > MaxPushPerTick * MaxPushPerTick) { float f = MaxPushPerTick / (float)Math.Sqrt(len2); px *= f; py *= f; }
                float nx = pos.x + px, ny = pos.y + py;
                if (!k.Flies)
                {
                    int c = Grid.CellOf(nx, ny);
                    if (Grid.SolidGround(c, lakesFrozen) && !SwimsIn(k, c)) continue;
                    if (!k.Climbs && Grid.CliffBetween(Grid.CellOf(pos), c)) continue;
                    if (!k.Ethereal && Grid.WallBetween(Grid.CellOf(pos), c) != 0) continue;
                    int bl = Grid.blocker[c];
                    if (bl != 0 && bl != GoalId && !k.Ethereal && bl != Grid.blocker[Grid.CellOf(pos)]) continue; // never pushed into a wall
                }
                if (!k.Flies && !k.Ethereal && Rules >= RulesWallStandOff) { var kept = KeepOffWalls(k, pos, new Vec2(nx, ny)); nx = kept.x; ny = kept.y; }
                e.x[s] = nx; e.y[s] = ny;
            }
        }

                /// <summary>How long a belt piece burns after a fire walker touches it.</summary>
        // how long it burns is Tables.BeltBurnSeconds (limits "beltBurnSeconds")

        void IgniteBelts(Vec2 pos, float reach, int enemyId, EventBuffer events)
        {
            // 14 Nov evening (the audit after FindSmash): only the belt tiles within reach, in slot order as the whole scan took them.
            foreach (int p in SlotsNear(pos, reach, buildings: false))
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                if (DistPointSegment(pos, piece.From, piece.To) > reach) continue;
                if (piece.BurnLeft <= 0) events.Add(CoreEvents.BeltIgnited, piece.Id, -1, enemyId, 0, pos);
                piece.BurnLeft = Tables.BeltBurnSeconds;
            }
        }

        /// <summary>The flow directions of the four cells around a spot, mixed by distance, so walkers curve instead of zigzag.</summary>
        Vec2 BlendedDirection(FlowField field, Vec2 pos, int ownCell)
        {
            float fx = (pos.x - Grid.Origin.x) / Grid.CellSize - 0.5f, fy = (pos.y - Grid.Origin.y) / Grid.CellSize - 0.5f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            float sx = 0, sy = 0;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    int cx = x0 + i, cy = y0 + j;
                    if (cx < 0 || cy < 0 || cx >= Grid.Width || cy >= Grid.Height) continue;
                    int c = cy * Grid.Width + cx;
                    byte d = field.dir[c];
                    if (d == FlowField.NoDirection) continue;
                    if (Grid.blocker[c] != 0 && Grid.blocker[c] != GoalId) continue;
                    float w = (i == 0 ? 1 - tx : tx) * (j == 0 ? 1 - ty : ty);
                    sx += FlowField.DirX[d] * w; sy += FlowField.DirY[d] * w;
                }
            var v = new Vec2(sx, sy);
            if (v.LengthSq < 1e-6f)
            {
                byte d = field.dir[ownCell];
                if (d == FlowField.NoDirection) return Vec2.Zero;
                return new Vec2(FlowField.DirX[d], FlowField.DirY[d]);
            }
            return v.Normalized;
        }

        int NearestUnit(Vec2 pos, float radius, EnemyKind by = null)
        {
            if (Units.Count == 0) return -1;
            int n = unitBuckets.Query(pos, radius, queryBuffer);
            int best = -1;
            float bestD = radius * radius;
            for (int i = 0; i < n; i++)
            {
                int s = queryBuffer[i];
                if (!Units.IsAlive(s) || Units.hp[s] <= 0) continue;
                if (by != null && !Reaches(by, pos, new Vec2(Units.x[s], Units.y[s]), ReachWay.Floor)) continue; // above or below a cliff: not in reach
                float d2 = Vec2.DistSq(pos, new Vec2(Units.x[s], Units.y[s]));
                if (d2 < bestD || (d2 == bestD && s < best)) { bestD = d2; best = s; }
            }
            return best;
        }

        bool ChaseAlive(int id) => id != 0 && ((Buildings.TryResolve(id, out int b) && !Buildings.items[b].Wrecked) || Units.TryResolve(id, out _));

        /// <summary>The id of the nearest thing of the hunted sort, or 0 (then it goes for the goal).</summary>
        /// <summary>
        /// 19 Nov, rules 53 (Yassine via design, "Spice" 3: bats as saboteurs): the working building, not a tower, that the fewest working towers
        /// able to shoot the sky have in reach; among the equally bare, the nearest. 0 when there is none.
        /// </summary>
        int LeastGuarded(Vec2 pos, float within)
        {
            int best = 0, bestCover = int.MaxValue;
            float bestD = float.MaxValue;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                var bk = Tables.Buildings[b.Kind];
                if (bk.Role == BuildingRole.Tower || b.Id == GoalId) continue;
                if (within < float.MaxValue && RectGap(pos, b) > within) continue;
                int cover = 0;
                for (int g = 0; g < Buildings.High && cover <= bestCover; g++)
                {
                    if (!Working(g)) continue;
                    ref readonly Building tb = ref Buildings.items[g];
                    var tk = Tables.Buildings[tb.Kind];
                    if (tk.Role != BuildingRole.Tower || !tk.HitsAir) continue;
                    if (RectGap(tb.Pos, b) <= TowerReach(tb)) cover++;
                }
                float d2 = Vec2.DistSq(pos, b.Pos);
                if (cover < bestCover || (cover == bestCover && d2 < bestD)) { best = b.Id; bestCover = cover; bestD = d2; }
            }
            return best;
        }

        int FindChase(EnemyTarget t, Vec2 pos, float within = float.MaxValue, EnemyKind by = null)
        {
            int best = 0;
            float bestD = float.MaxValue;
            // 11 Nov night, walking distance: one on foot that hits in melee picks the quarry nearest by its walk (WalkFill, ChaseSearch cells round),
            // so it never stands under a cliff swinging at the air. Past the search, only what is on its own floor, nearest in a straight line;
            // with none it takes the road (which knows the ramps). Shooters and flyers keep the straight line.
            bool byWalk = by != null && !by.Flies && !by.Ethereal && by.AttackRange <= MeleeRange;
            int here = Grid.CellOf(pos);
            byte floor = Grid.level[here];
            int stamp = byWalk ? WalkFill(by, here) : 0;
            float Score(Vec2 at)
            {
                float d2 = Vec2.DistSq(pos, at);
                if (!byWalk) return d2;
                int c = Grid.CellOf(at);
                int walk = WalkCells(stamp, c);
                if (walk >= 0) return walk;                                  // in cells: always below the fallback
                return Grid.level[c] == floor ? 1e7f + d2 : float.MaxValue;   // beyond the search: own floor only
            }
            if (t == EnemyTarget.Units)
            {
                for (int s = 0; s < Units.High; s++)
                {
                    if (!Units.IsAlive(s) || Units.hp[s] <= 0) continue;
                    float d2 = Score(new Vec2(Units.x[s], Units.y[s]));
                    if (d2 < bestD) { bestD = d2; best = Units.IdOf(s); }
                }
                return best;
            }
            if (t == EnemyTarget.LeastGuarded && Rules < RulesSaboteur) t = EnemyTarget.Extractors;   // before rules 53: the bat's old way
            if (t == EnemyTarget.LeastGuarded) return LeastGuarded(pos, within);
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (t == EnemyTarget.Extractors && Tables.Buildings[b.Kind].Role != BuildingRole.Extractor) continue;
                if (t == EnemyTarget.TowerOrRefiner && Tables.Buildings[b.Kind].Role != BuildingRole.Tower && Tables.Buildings[b.Kind].Role != BuildingRole.Refiner) continue;
                if (t == EnemyTarget.Refiners && Tables.Buildings[b.Kind].Role != BuildingRole.Refiner) continue;
                if (within < float.MaxValue && RectGap(pos, b) > within) continue;
                float d2 = Score(b.Pos);
                if (d2 < bestD) { bestD = d2; best = b.Id; }
            }
            return best;
        }

        const float MeleeRange = 1f;        // the kind's default reach; more is a ranged kind
        /// <summary>A unit whose reach is this or less fights hand to hand (a 1.5 m reach); more is a shooter.</summary>
        internal const float UnitMeleeRange = 3f;
        /// <summary>13 Nov: what a melee unit's reach adds for the two bodies touching (sizes near 0.9 m and 0.8 m, half each, and a little).</summary>
        internal const float MeleeBodies = 1f;
        /// <summary>How far an enemy's edge stays from a wall's line when it walks up to strike it: 0.15 m, 0.4 m from rules level 11 (14 Nov, HisBuilds 16: bodies drawn in the planks).</summary>
        float WallTouchMargin => Rules >= RulesWallStandOff ? WallStandOff : 0.15f;
        const float WallStandOff = 0.4f;
        /// <summary>How far a body nearer than the stand-off is eased out per step (1 m a second at 20 ticks).</summary>
        const float StandOffEase = 0.05f;
        /// <summary>Level 11, per wall slot: how many struck it last tick, and how many of those have struck again this tick (their places are kept for them).</summary>
        [SaveAdded(2)] int[] wallHeldLast, wallHeldSeen;
        /// <summary>What the look one tile ahead for a blocker adds from level 11: a body held 0.4 m off the line still sees the wall it faces, even walking at a slant.</summary>
        float AheadExtra => Rules >= RulesWallStandOff ? WallStandOff + 0.1f : 0f;

        /// <summary>
        /// Level 11: the wall that would hold this body back if it stepped this way now (it stands off the line, often a tile back from it, where
        /// the look at the next tile does not see the wall), else 0. Such a body strikes that wall: it is as near as it gets.
        /// </summary>
        int WallHolding(EnemyKind k, Vec2 pos, Vec2 dir, float step)
        {
            if (Rules < RulesWallStandOff || k.Flies || k.Ethereal) return 0;
            float len = Math.Max(step, 0.05f);
            var to = pos + dir * len;
            var kept = KeepOffWalls(k, pos, to, out int held);
            return held != 0 && Vec2.Dist(kept, to) >= len * 0.5f ? held : 0;   // walking into it, not along it
        }

        /// <summary>
        /// 14 Nov (Yassine, HisBuilds 16: "the wall should have a hit box"): from level 11 a move from a to b that would bring the body's edge nearer than
        /// WallStandOff to the line of a wall on an edge of b's tile keeps that distance from the line instead (it slides along the wall). A body already
        /// nearer is never pushed further in.
        /// </summary>
        Vec2 KeepOffWalls(EnemyKind k, Vec2 a, Vec2 b) => KeepOffWalls(k, a, b, out _);

        /// <param name="held">The wall that held the move back (its id), else 0.</param>
        Vec2 KeepOffWalls(EnemyKind k, Vec2 a, Vec2 b, out int held)
        {
            held = 0;
            int c0 = Grid.CellOf(b);
            float half = Grid.CellSize * 0.5f, need = k.Radius + WallStandOff;
            int reachCells = (int)Math.Ceiling(need / Grid.CellSize);   // a big body reaches a wall a tile or two beyond its own
            for (int side = 0; side < 4; side++)
            {
                int c = c0;
                for (int step = 0; step < reachCells && c >= 0; step++)
                {
                    int n = Neighbour(c, side);
                    if (n < 0) break;
                    int wall = Grid.WallBetween(c, n);
                    if (wall == 0) { c = n; continue; }
                    var centre = Grid.CellCentre(c);
                    bool alongY = side == 0 || side == 2;                                     // the wall runs east-west: keep off it in y
                    float line = alongY ? centre.y + (side == 0 ? half : -half) : centre.x + (side == 1 ? half : -half);
                    float sign = (side == 0 || side == 1) ? -1f : 1f;                          // the way away from the wall, back toward the body
                    float db = ((alongY ? b.y : b.x) - line) * sign, da = ((alongY ? a.y : a.x) - line) * sign;
                    if (db < need)
                    {
                        // Too near: coming nearer it stops where it was (held by the wall); already too near (it came round the wall's end and
                        // slides along it) it is eased out, 0.05 m a step, never pushed further in.
                        float keepD = Math.Max(db, Math.Min(need, Math.Max(da, 0f) + StandOffEase));
                        if (db < da) held = wall;
                        float keep = line + sign * keepD;
                        if (alongY) b = new Vec2(b.x, keep); else b = new Vec2(keep, b.y);
                    }
                    break;   // the nearest wall that way is the one that counts
                }
            }
            return b;
        }
    }
}
