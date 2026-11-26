#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // How an enemy strikes: height (one rule set), its damage, walls and buildings it hits, shooters' picks.
    public sealed partial class World
    {
        // ----- height (11 Nov night, DESIGN.md "height, one rule set") -----

        /// <summary>Do these two spots touch: the same floor, or both on a ramp (Grid.Joined)?</summary>
        internal bool Joined(Vec2 a, Vec2 b) => Grid.Joined(Grid.CellOf(a), Grid.CellOf(b));

        /// <summary>Rules 70: how much further this kind's blow lands than its body reaches (its club), 0 for most.</summary>
        float Club(EnemyKind k) => Rules >= RulesClub ? k.ClubReach : 0f;

        /// <summary>
        /// May this enemy's blow from "from" land on something at "to"? Flyers and ghosts change floor freely and reach anything; a ranged kind
        /// shoots across a cliff; everything else on foot only reaches what is on its own floor or with it on a ramp.
        /// </summary>
        internal bool MeleeReaches(EnemyKind k, Vec2 from, Vec2 to) => k.Flies || k.Ethereal || k.AttackRange > MeleeRange || Joined(from, to);

        /// <summary>A plain blow with no armour, kind or effect: what ForceHit lands on an enemy.</summary>
        static readonly ShotKind ForcedBlow = new ShotKind { Projectile = -1, DamageKind = DamageKind.Physical, ArmorPierce = true };

        /// <summary>
        /// 11 Nov night, for the parade check (a scene that walks every kind through get hit and die): a hit of this many points on anything with
        /// an id (an enemy, a unit, a building, a wall, a belt piece, a junction), through the normal path, so the same Hit event follows and a
        /// death is the normal death on the next step. kill: as many points as it has left (a sure death). by: who dealt it, for the Hit event
        /// (0 none). False when the id is gone or has no health.
        /// </summary>
        public bool ForceHit(int id, float amount, bool kill, EventBuffer events, int by = 0)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindEnemy:
                    {
                        if (!Enemies.TryResolve(id, out int s) || Enemies.hp[s] <= 0) return false;
                        if (kill) { float left = Enemies.hp[s]; Enemies.hp[s] = 0; events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, left, new Vec2(Enemies.x[s], Enemies.y[s])); return true; }
                        hitSource = 0;
                        DamageEnemy(s, amount, ForcedBlow, events);
                        return true;
                    }
                case Ids.KindUnit:
                    {
                        if (!Units.TryResolve(id, out int s) || Units.hp[s] <= 0) return false;
                        float d = kill ? Units.hp[s] : amount;
                        Units.hp[s] -= d;
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, by, d, new Vec2(Units.x[s], Units.y[s]));
                        return true;
                    }
                case Ids.KindBuilding:
                    {
                        if (!Buildings.TryResolve(id, out int s) || Buildings.items[s].Wrecked) return false;
                        ref Building b = ref Buildings.items[s];
                        float d = kill ? b.Hp : amount;
                        HurtBuilding(ref b, d);
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, by, d, b.Pos);
                        return true;
                    }
                case Ids.KindWall:
                    {
                        if (!Walls.TryResolve(id, out int s)) return false;
                        ref Wall w = ref Walls.items[s];
                        float d = kill ? w.Hp : amount;
                        w.Hp -= d;
                        events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, by, d, (w.From + w.To) * 0.5f);
                        return true;
                    }
                case Ids.KindBelt:
                    {
                        if (!BeltPieces.TryResolve(id, out int s)) return false;
                        ForceTake(ref BeltPieces.items[s].Hp, amount, kill, id, BeltPieces.items[s].Pos, events);
                        return true;
                    }
                case Ids.KindSplitter:
                    {
                        if (!Splitters.TryResolve(id, out int s)) return false;
                        ForceTake(ref Splitters.items[s].Hp, amount, kill, id, Splitters.items[s].Pos, events);
                        return true;
                    }
            }
            return false;
        }

        /// <summary>The floor rule for our side, in one place (11 Nov night): does a blow, a burst or a swing at "from" reach this enemy? One that flies or is a ghost always; one on foot on the same floor or a shared ramp. Every hit then lands through DamageEnemy, the one place for armour, resist, weakness, the rock rule and shields.</summary>
        /// <summary>ForceHit on a belt tile or a fork: it loses amount (all it has when kill), and the hit is told.</summary>
        static void ForceTake(ref float hp, float amount, bool kill, int id, Vec2 at, EventBuffer events)
        {
            float d = kill ? hp : amount;
            hp -= d;
            events.Add(CoreEvents.Hit, id, (int)DamageKind.Physical, 0, d, at);
        }

        bool OurBlowReaches(Vec2 from, int enemySlot)
        {
            var k = Tables.Enemies[Enemies.kind[enemySlot]];
            return k.Flies || k.Ethereal || Joined(from, new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]));
        }

        /// <summary>Where a wall piece stands for a blow from "from": just past its line on the far side (a wall on a cliff edge belongs to the floor beyond it).</summary>
        Vec2 WallSpot(Vec2 from, Vec2 a, Vec2 b)
        {
            var at = ClosestOnSegment(from, a, b);
            var d = at - from;
            return d.LengthSq < 1e-6f ? at : at + d.Normalized * 0.3f;
        }

        /// <summary>A spot near "want" on the same floor as "home": want itself when it is, else home (a child spawned beside its parent, a landing).</summary>
        Vec2 SameFloorSpot(Vec2 home, Vec2 want) => Joined(home, want) ? want : home;

        /// <summary>
        /// What an enemy's blow does to a building, a wall or a belt: damageToBuildings when the kind has it, else its damage, times tonight's strength.
        /// The one place every blow on a structure reads its number (11 Nov night).
        /// </summary>
        float StructureHit(int s, EnemyKind k) => EnemyDamage(s, k.DamageToBuildings >= 0 ? k.DamageToBuildings : k.Damage);

        /// <summary>
        /// The one damage function (11 Nov night, DESIGN.md "audit": one damage function every attack goes through). What an enemy's hit of this
        /// size does: times tonight's strength, then, on a unit, times what that unit takes of the damage kind. Every blow, arrow, charge, crush and
        /// breath an enemy deals reads its number here; which floor it may reach is MeleeReaches, the one floor rule.
        /// </summary>
        /// <summary>18 Nov: content's tuning knobs (limits.json enemyHpScale, enemyDamageScale), set by the game at start and resume, never saved; 0 means 1.</summary>
        [NotSaved] public float EnemyHpScale, EnemyDamageScale;

        internal float EnemyDamage(int s, float amount, int unitSlot = -1, DamageKind kind = DamageKind.Physical)
        {
            float d = amount * Enemies.strength[s] * FormMul(s, 1);   // 17: the day form hits a bit softer, a moon harder
            if (EnemyDamageScale > 0) d *= EnemyDamageScale;   // 18 Nov: a tuning knob from content (0, unset: 1)
            if (unitSlot >= 0) d *= Tables.Units[Units.kind[unitSlot]].DamageMultiplier[(int)kind];
            return d;
        }

        /// <summary>
        /// 14 Nov (Yassine: enemies queued behind the ones breaking a wall piece stood waiting): the spot in front of the nearest piece of the same
        /// wall within SidestepReach, on this enemy's side and floor, reachable in a straight line, with no other enemy's body on it and, by this
        /// tick's count, room for one more attacker. False when there is none.
        /// </summary>
        bool WallSpotWithRoom(int s, EnemyKind k, int wallSlot, out Vec2 spot)
        {
            spot = default;
            ref readonly Wall w = ref Walls.items[wallSlot];
            var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
            var mid = (w.From + w.To) * 0.5f;
            bool across = Math.Abs(w.To.x - w.From.x) > Math.Abs(w.To.y - w.From.y);   // the wall runs east west
            float side = across ? Math.Sign(pos.y - mid.y) : Math.Sign(pos.x - mid.x);
            if (side == 0) return false;
            var normal = across ? new Vec2(0, side) : new Vec2(side, 0);
            if (Vec2.Dist(pos, ClosestOnSegment(pos, w.From, w.To)) <= k.Radius + WallTouchMargin + 0.1f) return false;   // touching it: it hits it
            float bestD = float.MaxValue;
            bool found = false;
            // 14 Nov evening (the audit): only the wall pieces on the tile edges round this one, in slot order as the whole scan met them.
            foreach (int o in WallSlotsNear(mid, SidestepReach + 1f))
            {
                if (o == wallSlot || !Walls.IsAlive(o)) continue;
                ref readonly Wall a = ref Walls.items[o];
                if (a.Hp <= 0) continue;
                bool aAcross = Math.Abs(a.To.x - a.From.x) > Math.Abs(a.To.y - a.From.y);
                if (aAcross != across) continue;
                var am = (a.From + a.To) * 0.5f;
                if ((across ? Math.Abs(am.y - mid.y) : Math.Abs(am.x - mid.x)) > 0.01f) continue;   // the same line
                if ((across ? Math.Abs(am.x - mid.x) : Math.Abs(am.y - mid.y)) > SidestepReach) continue;
                int cap = Tables.Walls[a.Kind].MaxAttackersPerEdge;
                if (cap > 0 && a.AttackersTick == Tick && a.Attackers >= cap) continue;
                var at = am + normal * (k.Radius + WallTouchMargin + 0.3f);   // just short of it: its own walk takes it the last step and it strikes
                float d = Vec2.DistSq(pos, at);
                if (d >= bestD || !Joined(pos, at) || !LineWalkable(k, pos, at) || BodyOn(s, at, k.Radius)) continue;
                bestD = d; spot = at; found = true;
            }
            return found;
        }

        /// <summary>Another living enemy's body overlaps a circle of this radius here (from the tick's bucket grid, read at today's places).</summary>
        bool BodyOn(int self, Vec2 at, float radius)
        {
            var e = Enemies;
            int n = enemyBuckets.QueryNear(at, radius + 2f, e.x, e.y, bodyNear, bodyNear.Length);
            for (int i = 0; i < n; i++)
            {
                int o = bodyNear[i];
                if (o == self || !e.IsAlive(o)) continue;
                float r = radius + Tables.Enemies[e.kind[o]].Radius;
                if (Vec2.DistSq(new Vec2(e.x[o], e.y[o]), at) < r * r * 0.81f) return true;
            }
            return false;
        }

        [SaveAdded] readonly int[] bodyNear = new int[64];   // BodyOn's scratch: never read across ticks

        /// <summary>How far along a wall an enemy held up at one piece looks for another (world units); and how long it stands first.</summary>
        const float SidestepReach = 8f, WallQueueSeconds = 1.5f;

        /// <summary>One blow or arrow of this enemy on a wall of this kind; from rules 30 a shooter's arrow is scaled by the kind's ArrowTakes.</summary>
        float WallHit(int s, EnemyKind k, int wallKind)
        {
            float hit = StructureHit(s, k) * k.WallDamageScale;
            if (Rules >= RulesWallKindScale && k.WallKindScale != null && wallKind < k.WallKindScale.Length) hit *= k.WallKindScale[wallKind];   // 18 Nov: the ram carrier on stone
            if (Rules >= RulesMaterials && k.VsMaterial != null) hit *= k.VsMaterial[Tables.Walls[wallKind].Material];   // 19 Nov night: by what the wall is made of
            return Rules >= RulesShooterOrder && Shooter(k) && !k.Lobs(Rules) ? hit * Tables.Walls[wallKind].ArrowTakes : hit;   // rules 55: a lobbed rock is no arrow
        }

        /// <summary>
        /// 17 Nov, rules 31 (his abbey day attack, shooters hitting his mines over the ridge): a ground shooter's shot is stopped by rock and by a
        /// change of floor on its line (the ridge is a wall, as rules 20 made it for walkers). Melee, flyers and older rules: always clear.
        /// </summary>
        /// <summary>Rules 69: how many rock cells deep a cliff face may be for an arrow to go up over it.</summary>
        const int CliffFaceCells = 3;

        bool ShotClear(EnemyKind k, Vec2 a, Vec2 b)
        {
            if (Rules < RulesSoilHold || !Shooter(k)) return true;
            if (Rules >= RulesLobs && k.Lobs(Rules)) return true;   // 19 Nov night, rules 65 (his night 6: the lobbers stood mute behind a ridge): a lobbed rock flies over rock and cliffs
            if (Rules >= RulesShotFlight)
            {
                int ca = Grid.CellOf(a), cb = Grid.CellOf(b);
                return ca < 0 || cb < 0 || FlightClear(a, Grid.GroundHeight(ca) + Tables.ShotFromMetres, b, Grid.GroundHeight(cb) + Tables.ShotAimMetres, Tables.ShotArcPerMetre, Tables.ShotArcMaxMetres);
            }
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            int prev = Grid.CellOf(a);
            bool wentDown = false;
            int rockRun = 0, last = prev;
            for (int i = 1; i <= steps; i++)
            {
                var p = a + (b - a) * (i / (float)steps);
                if (!Grid.InMap(p)) continue;
                int c = Grid.CellOf(p);
                if (c == prev || c == last) continue;
                last = c;
                // 19 Nov night, rules 69 (his night 6: archers stood under his tower plateau 3 m from the towers and never shot, while the towers
                // shot down at them): an arrow climbs onto higher ground toward its target, over the rock face of the cliff (up to CliffFaceCells of
                // rock that end on higher ground); rock on level ground, or a step down after a step up (a ridge), still stops it.
                // 23 Nov, rules 111 (board blue-archer-shots: archers at the foot of the abbey's plateau shot its wall over the cliff; his "no archer
                // shoots through a cliff", the melee-height rule for shots): a step between floors that no slope joins stops an arrow, up or down.
                if (Rules >= RulesShotNoCliff && Grid.level[c] != Grid.level[prev] && !Grid.Joined(prev, c)) return false;
                if (Grid.terrain[c] == Grid.Mountain)
                {
                    if (Rules < RulesShootUp || Rules >= RulesShotNoCliff || ++rockRun > CliffFaceCells) return false;
                    continue;   // prev stays the last open cell before the rock
                }
                if (rockRun > 0 && Grid.level[c] <= Grid.level[prev]) return false;   // rock that leads nowhere higher: an outcrop
                rockRun = 0;
                if (Grid.level[c] != Grid.level[prev] && !(Rules >= RulesShootUp && Grid.level[c] > Grid.level[prev] && !wentDown)) return false;
                if (Grid.level[c] < Grid.level[prev]) wentDown = true;
                prev = c;
            }
            return true;
        }

        /// <summary>
        /// 23 Nov, rules 112 (his correction of 111: "the arrows can't cross the material ... you can shoot an arrow towards a tower you can see or a
        /// curved shoot can reach ... Just not through it"): one enemy arrow's height above the ground's zero at t (0 at the bow, 1 at the mark), from
        /// fromHeight to toHeight with a lift of arcPerMetre per metre of the distance, at most arcMax, at the middle. The rules' check and the drawing
        /// fly the same arc (MapView.ShotHeight passes it on).
        /// </summary>
        public static float ShotHeight(float fromHeight, float toHeight, float distance, float arcPerMetre, float arcMax, float t)
        {
            float lift = Math.Min(arcMax, distance * arcPerMetre);
            return fromHeight + (toHeight - fromHeight) * t + 4f * lift * t * (1f - t);
        }

        /// <summary>
        /// Rules 112: an arrow's flight from a (from metres high) to b (to metres high), World.ShotHeight's arc, stays above the ground all the way.
        /// Rock is the floor it leads onto when it is a cliff's face (CliffFaceCells deep at most, ending on higher ground); rock that leads nowhere
        /// higher stops it. Rules 113: every arrow, enemy's, tower's and unit's, is checked by it.
        /// </summary>
        bool FlightClear(Vec2 a, float from, Vec2 b, float to, float arcPerMetre, float arcMax)
        {
            int ca = Grid.CellOf(a), cb = Grid.CellOf(b);
            if (ca < 0 || cb < 0) return true;
            float len = Vec2.Dist(a, b), own = Grid.GroundHeight(ca);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            int prev = ca, last = ca, rockRun = 0;
            float overRock = float.MaxValue;   // the flight's lowest point over the rock run so far
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                var p = a + (b - a) * t;
                if (!Grid.InMap(p)) continue;
                int c = Grid.CellOf(p);
                float y = ShotHeight(from, to, len, arcPerMetre, arcMax, t);
                if (Grid.terrain[c] == Grid.Mountain)
                {
                    // 25 Nov, rules 122 (his "We have to know the height of a rock. And depending on if it makes sense that it passes, it
                    // passes"): a flight above this rock tile's own top (RockTop) goes over it; lower, the rock is a cliff face leading up, or it stops.
                    if (Rules >= RulesRockTop && y >= Grid.GroundHeight(c) + RockTop(c)) continue;
                    if (c != last && ++rockRun > CliffFaceCells) return false;
                    last = c; overRock = Math.Min(overRock, y);
                    continue;
                }
                if (rockRun > 0)
                {
                    if (Grid.level[c] <= Grid.level[prev] || overRock < Grid.GroundHeight(c)) return false;   // an outcrop, or a face it flies into
                    rockRun = 0; overRock = float.MaxValue;
                }
                // 23 Nov (design, the abbey's tower: the arc grazed its own plateau's rim 0.1 m deep at the cliff foot below): ground no higher than
                // the shooter's own never stops its arrow; only higher ground does.
                float ground = Grid.GroundHeight(c);
                if (c != cb && ground > own && y < ground) return false;
                prev = c; last = c;
            }
            return true;
        }

        /// <summary>23 Nov, rules 113: one of our arrows (projectile with a flight in Tables) from a, leaving fromMetres above its ground, reaches the enemy in this slot over the ground; one aloft always.</summary>
        bool OurFlightClear(Vec2 a, float fromMetres, int projectile, int enemySlot)
        {
            if (Tables.Enemies[Enemies.kind[enemySlot]].Flies || Aloft(enemySlot)) return true;
            var b = new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]);
            int ca = Grid.CellOf(a), cb = Grid.CellOf(b);
            return ca < 0 || cb < 0 || FlightClear(a, Grid.GroundHeight(ca) + fromMetres, b, Grid.GroundHeight(cb) + Tables.AimAtEnemyMetres, Tables.FlightArcPerMetre[projectile], Tables.FlightArcMax[projectile]);
        }

        /// <summary>17 Nov, rules 30: a walker that shoots from range (not a ghost, not one that hits nothing).</summary>
        internal static bool Shooter(EnemyKind k) => k.AttackRange > MeleeRange && !k.Flies && !k.Ethereal && !k.AttacksNothing;

        /// <summary>17 Nov, rules 30: its hit on this thing is a hurt (above 0 and at least its kind's HurtFloor). Buildings and units: always.</summary>
        bool CanHurt(int s, EnemyKind k, int id)
        {
            if (Rules < RulesShooterOrder || Ids.Kind(id) != Ids.KindWall || !Walls.TryResolve(id, out int ws)) return true;
            // 19 Nov, rules 59 (world's scene: content's exploder has "damage": 0 and stood off a wooden wall, never lighting): its blast hurts.
            if (Rules >= RulesBlastHurts && k.BlastRadius > 0 && k.BlastWallDamage > 0) return true;
            float hit = WallHit(s, k, Walls.items[ws].Kind);
            return hit > 0 && hit >= k.HurtFloor;
        }

        /// <summary>
        /// 17 Nov, rules 30 (Yassine via design): a shooter's order. Traps took its fire arrow already (CatchFireArrow), units came first above;
        /// then a tower in range, then any other building in range, then a wooden wall or gate in range. Stone is shot only when it is the
        /// only thing in its way: with something better within twice its range it walks for a line on that instead. True: it acted.
        /// </summary>
        const float StuckLobSeconds = 2f, StuckLobMetres = 3f;

        /// <summary>Rules 74: a building or wall one that lobs may hit is within its reach (its stuck stretch included).</summary>
        bool LobHasMark(int s, EnemyKind k, Vec2 pos, float reach)
        {
            if (Enemies.stillFor[s] >= StuckLobSeconds || Enemies.state[s] == (byte)EnemyState.Attacking) reach += StuckLobMetres;
            for (int b = 0; b < Buildings.High; b++) if (Working(b) && RectGap(pos, Buildings.items[b]) <= reach) return true;
            for (int w = 0; w < Walls.High; w++) if (Walls.IsAlive(w) && Vec2.Dist(pos, ClosestOnSegment(pos, Walls.items[w].From, Walls.items[w].To)) <= reach && CanHurt(s, k, Walls.items[w].Id)) return true;
            return false;
        }

        /// <summary>
        /// 23 Nov, rules 107 (the blue cape archer, "don't attack the towers, only the wall"): one whose row says "targets": "walls" shoots the
        /// nearest wall or gate piece in reach that burns (or any, for one that lobs), never a building or a unit; else a piece of any stuff that
        /// stands across its road within its reach (stone too: it never shoots the goal over a wall, nor stands idle). With no wall on its way it
        /// walks the road and shoots the goal.
        /// </summary>
        bool WallsOnlyPick(int s, EnemyKind k, Vec2 pos, float reach, EventBuffer events)
        {
            if (Rules >= RulesStuckLob && k.Lobs(Rules) && (Enemies.stillFor[s] >= StuckLobSeconds || Enemies.state[s] == (byte)EnemyState.Attacking)) reach += StuckLobMetres;
            int best = 0; float bestD = float.MaxValue;
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall ww = ref Walls.items[w];
                if (ww.Id == Enemies.ignoreUnit[s] || (!k.Lobs(Rules) && !Tables.Walls[ww.Kind].Burns)) continue;
                var at = ClosestOnSegment(pos, ww.From, ww.To);
                float d = Vec2.Dist(pos, at);
                if (d <= reach && d < bestD && ShotClear(k, pos, at) && CanHurt(s, k, ww.Id)) { bestD = d; best = ww.Id; }
            }
            if (best == 0 && !k.Flies)
            {
                int c = Grid.CellOf(pos);
                var field = FieldAt(Enemies.kind[s], c);
                int next = field.NextCell(c);
                int onRoad = next >= 0 ? WallOnRoad(k, field, c, next, pos, reach + k.Radius) : 0;
                if (onRoad != 0 && onRoad != Enemies.ignoreUnit[s] && CanHurt(s, k, onRoad)) best = onRoad;
            }
            if (best == 0) return false;
            AttackBlocker(s, k, best, events);
            return true;
        }

        /// <summary>
        /// 23 Nov, rules 111 (board blue-archer-shots): a wall piece a shooter finds on its road (the road's points within its reach) is shot only
        /// when the piece itself is within that reach and the line to it is clear; a road that winds up a slope no longer lets it shoot over the cliff.
        /// </summary>
        bool PieceInShot(EnemyKind k, Vec2 pos, float range, int wallId)
        {
            if (Rules < RulesShotNoCliff || !Shooter(k) || !Walls.TryResolve(wallId, out int ws)) return true;
            var at = ClosestOnSegment(pos, Walls.items[ws].From, Walls.items[ws].To);
            return Vec2.Dist(pos, at) <= range && ShotClear(k, pos, at);
        }

        bool ShooterPick(int s, EnemyKind k, Vec2 pos, float reach, float step, EventBuffer events)
        {
            // 19 Nov night, rules 74 (content's night 6: siege engines stood all night 0.7 m short of their reach, the ones behind blocked by the one in
            // front): a siege engine held still StuckLobSeconds, or already lobbing, reaches StuckLobMetres further.
            if (Rules >= RulesStuckLob && k.Lobs(Rules) && (Enemies.stillFor[s] >= StuckLobSeconds || Enemies.state[s] == (byte)EnemyState.Attacking)) reach += StuckLobMetres;
            int best = -1, bestRank = int.MaxValue; float bestGap = float.MaxValue;
            int near = -1; float nearD = float.MaxValue;
            bool prefers = Rules >= RulesWaveRows && k.Prefers != null && k.Prefers.Length > 0;
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Working(b)) continue;
                ref readonly Building bb = ref Buildings.items[b];
                float gap = RectGap(pos, bb);
                if (gap <= reach * 2f && gap < nearD) { nearD = gap; near = b; }
                if (gap > reach || !MeleeReaches(k, pos, bb.Pos) || !ShotClear(k, pos, bb.Pos)) continue;
                // A kind it prefers first (rules 52: the archers and the ballista, the only dome piercer), then a tower, then the rest.
                int rank = prefers && Array.IndexOf(k.Prefers, bb.Kind) >= 0 ? 0 : Tables.Buildings[bb.Kind].Role == BuildingRole.Tower ? 1 : 2;
                if (rank < bestRank || (rank == bestRank && gap < bestGap)) { best = b; bestRank = rank; bestGap = gap; }
            }
            if (best >= 0) { AttackBuilding(s, k, ref Buildings.items[best], events); return true; }
            // 19 Nov, rules 55 (the skeleton siege engine): a siege shooter, with nothing better in reach, lobs at the nearest wall or gate piece in
            // reach, stone and Ironbound too.
            if (k.Lobs(Rules))
            {
                int any = 0; float anyD = float.MaxValue;
                for (int w = 0; w < Walls.High; w++)
                {
                    if (!Walls.IsAlive(w) || Walls.items[w].Id == Enemies.ignoreUnit[s]) continue;
                    ref readonly Wall ww = ref Walls.items[w];
                    float d = Vec2.Dist(pos, ClosestOnSegment(pos, ww.From, ww.To));
                    if (d <= reach && d < anyD && ShotClear(k, pos, ClosestOnSegment(pos, ww.From, ww.To)) && CanHurt(s, k, ww.Id)) { anyD = d; any = ww.Id; }
                }
                if (any != 0) { AttackBlocker(s, k, any, events); return true; }
            }
            int wood = 0; float woodD = float.MaxValue;
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall ww = ref Walls.items[w];
                if (!Tables.Walls[ww.Kind].Burns || Walls.items[w].Id == Enemies.ignoreUnit[s]) continue;
                float d = Vec2.Dist(pos, ClosestOnSegment(pos, ww.From, ww.To));
                if (d <= reach && d < woodD && CanHurt(s, k, ww.Id)) { woodD = d; wood = ww.Id; }
            }
            if (wood != 0 && Rules < RulesShooterPath) { AttackBlocker(s, k, wood, events); return true; }   // rules 33: a wall only when it is on its road
            if (near < 0 || (Rules >= RulesSoilHold && !LineWalkable(k, pos, Buildings.items[near].Pos))) return false;   // rules 31: no straight walk to it: the road finds the line
            // Something better a little further: walk for a line on it (a stone wall right ahead is shot only if it holds it there).
            var to = Buildings.items[near].Pos;
            var dir = (to - pos).Normalized;
            int ahead = Grid.CellOf(pos + dir * (Grid.CellSize * 0.5f + k.Radius + AheadExtra));
            int bl = ThingAhead(k, Grid.CellOf(pos), ahead);
            if (bl != 0 && bl != GoalId) return false;   // walled off that way: its road decides
            MoveEnemy(s, k, pos, dir, step, events);
            // 19 Nov night, rules 65 (his night 6: ten siege engines and an archer stood all night in a rock corner, pushing at the rock toward a
            // building beyond it): a straight step that goes nowhere is no line; its road decides.
            if (Rules >= RulesLobs && Enemies.x[s] == pos.x && Enemies.y[s] == pos.y) return false;
            return true;
        }

        void AttackBlocker(int s, EnemyKind k, int blockerId, EventBuffer events)
        {
            if (k.AttacksNothing) return;
            if (Ids.Kind(blockerId) == Ids.KindWall)
            {
                if (!Walls.TryResolve(blockerId, out int ws)) return;
                if (!CanHurt(s, k, blockerId)) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; }   // rules 30: no hurt, no blow (the night cap lists it)
                {
                    var from = new Vec2(Enemies.x[s], Enemies.y[s]);
                    if (!MeleeReaches(k, from, WallSpot(from, Walls.items[ws].From, Walls.items[ws].To))) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
                }
                if (StartLeap(s, k, blockerId, events)) return; // a low wall: over it, not through it
                if (StartClimb(s, k, blockerId, events)) return; // rules 51: over the pile of its own kind
                if (PileJoin(s, k, blockerId, events)) return;   // rules 61: a spot in the rows at the wall
                ref Wall w = ref Walls.items[ws];
                // Melee only reaches what its body touches: it walks on up to the wall, and those behind the first line wait behind it.
                if (k.AttackRange <= MeleeRange)
                {
                    var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
                    var at = ClosestOnSegment(pos, w.From, w.To);
                    float gap = Vec2.Dist(pos, at) - k.Radius - WallTouchMargin - Club(k);   // rules 70: a club strikes from further off
                    if (gap > (Rules >= RulesWallStandOff ? 0.01f : 0f))   // level 11: held off the line by KeepOffWalls, a float hair short must not keep it walking
                    {
                        float pace = k.Speed * FormMul(s, 0) * ((Enemies.effects[s] & (byte)Effects.Slowed) != 0 ? Enemies.slowFactor[s] : 1f) * SimTime.Dt;
                        MoveEnemy(s, k, pos, (at - pos).Normalized, Math.Min(pace, gap), events);
                        if (Enemies.x[s] != pos.x || Enemies.y[s] != pos.y) return;
                        // Something solid holds it short of the wall: this is as near as it gets.
                    }
                }
                int cap = Tables.Walls[w.Kind].MaxAttackersPerEdge;
                if (cap > 0 && !(Rules >= RulesArcherWalls && k.AttackRange > MeleeRange))   // rules 21: one shooting from range needs no room on the edge
                {
                    bool keeps = Rules >= RulesWallStandOff;   // level 11: who holds a place keeps it; a newcomer takes only a free one
                    bool holder = keeps && Enemies.state[s] == (byte)EnemyState.Attacking && Enemies.targetId[s] == blockerId;
                    if (keeps && (wallHeldLast == null || wallHeldLast.Length < Walls.High)) { Array.Resize(ref wallHeldLast, Math.Max(64, Walls.High * 2)); Array.Resize(ref wallHeldSeen, wallHeldLast.Length); }
                    if (w.AttackersTick != Tick)
                    {
                        if (keeps) { wallHeldLast[ws] = w.AttackersTick == Tick - 1 ? w.Attackers : 0; wallHeldSeen[ws] = 0; }
                        w.AttackersTick = Tick; w.Attackers = 0;
                    }
                    int reserved = 0;
                    if (keeps) { if (holder) wallHeldSeen[ws]++; else reserved = Math.Max(0, wallHeldLast[ws] - wallHeldSeen[ws]); }
                    // 15 Nov: under 11 the first ones by slot took the places afresh each tick, so a late arrival with a lower slot displaced a holder
                    // and struck at once (four opening blows for two places; a capped piece fell 2 s sooner than under 10).
                    if (w.Attackers + reserved >= cap) // the first ones by slot hold the edge (from level 11: the ones already on it); the rest wait
                    {
                        if (Rules >= RulesWallQueue && WallSpotWithRoom(s, k, ws, out var room)) { Enemies.unstickX[s] = room.x; Enemies.unstickY[s] = room.y; Enemies.unstickLeft[s] = Vec2.Dist(new Vec2(Enemies.x[s], Enemies.y[s]), room) / Math.Max(0.1f, k.Speed) + 1f; }   // 14 Nov: next tick it walks to a piece with room
                        Enemies.state[s] = (byte)EnemyState.Idle;
                        Enemies.targetId[s] = 0;
                        Enemies.windup[s] = 0;
                        return;
                    }
                    w.Attackers++;
                }
                Enemies.state[s] = (byte)EnemyState.Attacking;
                Enemies.targetId[s] = blockerId;
                FaceEnemy(s, ClosestOnSegment(new Vec2(Enemies.x[s], Enemies.y[s]), w.From, w.To) - new Vec2(Enemies.x[s], Enemies.y[s]));
                if (Rules >= RulesShooterPath && k.FireArrowEverySeconds > 0 && Shooter(k) && Tables.Walls[w.Kind].Burns)
                {
                    // 18 Nov, rules 33 (his abbey run 00:59: 636 plain arrows on wood, no fire arrow): a wooden wall or gate takes the fire arrow,
                    // whole, and burns for one arrow's cycle at the same damage again; between arrows it waits, as at a building.
                    if (Enemies.fireArrowIn[s] > 0) return;
                    float fd = EnemyDamage(s, k.FireArrowDamage) * Tables.Walls[w.Kind].ArrowTakes;
                    var fm = (w.From + w.To) * 0.5f;
                    w.Hp -= fd;
                    w.BurnLeft = Math.Max(w.BurnLeft, k.FireArrowEverySeconds);
                    w.BurnDps = Math.Max(w.BurnDps, fd / k.FireArrowEverySeconds);
                    Enemies.fireArrowIn[s] = k.FireArrowEverySeconds;
                    events.Add(CoreEvents.FireArrow, Enemies.IdOf(s), Enemies.kind[s], blockerId, fd, fm);
                    events.Add(CoreEvents.EnemyStruck, Enemies.IdOf(s), Enemies.kind[s], blockerId, fd, fm);
                    events.Add(CoreEvents.Hit, blockerId, (int)DamageKind.Fire, Enemies.IdOf(s), fd, fm);
                    return;
                }
                if (ChargeInsteadOfBlow(s, k, ws, events)) return;   // rules 45: never a plain blow with the charge ready
                if (!ReadyToStrike(s, k, (w.From + w.To) * 0.5f, events)) return;
                // rules 68: a live one in the sling, aimed two tiles past the wall so it comes down beyond it
                { var me = new Vec2(Enemies.x[s], Enemies.y[s]); var on = ClosestOnSegment(me, w.From, w.To); if (TryThrow(s, k, on + (on - me).Normalized * (2f * Grid.CellSize), events)) return; }
                float wallHit = WallHit(s, k, w.Kind);
                w.Hp -= k.Great ? wallHit * Tables.Walls[w.Kind].GreatTakes : wallHit;   // 18 Nov: the wall kind's own share
                WideHit(k, ClosestOnSegment(new Vec2(Enemies.x[s], Enemies.y[s]), w.From, w.To), wallHit, blockerId);
                if (k.IgnitesOnTouch && Tables.Walls[w.Kind].Burns) { w.BurnLeft = Math.Max(w.BurnLeft, k.TouchBurnSeconds); w.BurnDps = Math.Max(w.BurnDps, k.BurnPerSecondOnBuildings); }
                Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
                var mid = new Vec2((w.From.x + w.To.x) * 0.5f, (w.From.y + w.To.y) * 0.5f);
                if (Rules >= RulesArcherWalls && k.AttackRange > MeleeRange) events.Add(CoreEvents.EnemyShot, Enemies.IdOf(s), Enemies.kind[s], blockerId, wallHit, new Vec2(Enemies.x[s], Enemies.y[s]));   // its arrow, to be drawn
                events.Add(CoreEvents.Hit, blockerId, (int)DamageKind.Physical, Enemies.IdOf(s), wallHit, mid);
                events.Add(CoreEvents.EnemyStruck, Enemies.IdOf(s), Enemies.kind[s], blockerId, wallHit, mid);
                EnemySplash(Enemies.IdOf(s), k, WallFace(new Vec2(Enemies.x[s], Enemies.y[s]), w.From, w.To), wallHit, blockerId, events);   // rules 99; 124 its face toward the shooter
            }
            else if (Ids.Kind(blockerId) == Ids.KindUnit)
            {
                if (!Units.TryResolve(blockerId, out int us)) return;
                if (!MeleeReaches(k, new Vec2(Enemies.x[s], Enemies.y[s]), new Vec2(Units.x[us], Units.y[us]))) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
                Enemies.state[s] = (byte)EnemyState.Attacking;
                Enemies.targetId[s] = blockerId;
                // Same rule as a unit in reach: three seconds on one it cannot hurt, and it walks through past it.
                if (Units.invulnerable[us] || k.Damage <= 0)
                {
                    Enemies.futile[s] += SimTime.Dt;
                    if (Enemies.futile[s] >= 3f) { Enemies.ignoreUnit[s] = blockerId; Enemies.futile[s] = 0; return; }
                }
                else Enemies.futile[s] = 0;
                FaceEnemy(s, new Vec2(Units.x[us] - Enemies.x[s], Units.y[us] - Enemies.y[s]));
                if (!ReadyToStrike(s, k, new Vec2(Units.x[us], Units.y[us]), events)) return;
                HurtUnitBy(s, k, us, events);
                Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
            }
            else if (Ids.Kind(blockerId) == Ids.KindBuilding)
            {
                if (!Buildings.TryResolve(blockerId, out int bs)) return;
                AttackBuilding(s, k, ref Buildings.items[bs], events);
            }
            else if (Ids.Kind(blockerId) == Ids.KindBelt)
            {
                if (!BeltPieces.TryResolve(blockerId, out int bp)) return;
                if (k.IgnitesOnTouch) IgniteBelts(BeltPieces.items[bp].Pos, 0f, Enemies.IdOf(s), events);
                HitBeltThing(s, k, ref BeltPieces.items[bp].Hp, blockerId, BeltPieces.items[bp].Pos, events);
            }
            else if (Ids.Kind(blockerId) == Ids.KindSplitter)
            {
                if (Splitters.TryResolve(blockerId, out int sp)) HitBeltThing(s, k, ref Splitters.items[sp].Hp, blockerId, Splitters.items[sp].Pos, events);
            }
        }

        /// <summary>
        /// An enemy's blow or arrow lands on a unit: its kind's damage times the night's strength, times what the unit takes of that damage kind
        /// (a ranged enemy shoots pierce, which heavy armour shrugs off; a blow is physical). A shot raises EnemyShot (Other the unit).
        /// </summary>
        void HurtUnitBy(int s, EnemyKind k, int us, EventBuffer events)
        {
            bool shot = k.AttackRange > MeleeRange;
            var kind = shot ? DamageKind.Pierce : DamageKind.Physical;
            float dmg = EnemyDamage(s, k.Damage, us, kind);
            var at = new Vec2(Units.x[us], Units.y[us]);
            if (shot) events.Add(CoreEvents.EnemyShot, Enemies.IdOf(s), Enemies.kind[s], Units.IdOf(us), dmg, new Vec2(Enemies.x[s], Enemies.y[s]));
            if (!Units.invulnerable[us]) Units.hp[us] -= dmg;
            events.Add(CoreEvents.Hit, Units.IdOf(us), (int)kind, Enemies.IdOf(s), dmg, at);
            if (shot) EnemySplash(Enemies.IdOf(s), k, at, dmg, Units.IdOf(us), events);   // rules 99
        }

        /// <summary>True while a drawn fire arrow is let go: AttackBuilding then fires at once, with no new draw or wind-up.</summary>
        bool loosing;

        internal void AttackBuilding(int s, EnemyKind k, ref Building b, EventBuffer events)
        {
            if (k.AttacksNothing || b.Wrecked) { Enemies.state[s] = (byte)EnemyState.Idle; return; }
            if (!loosing && !MeleeReaches(k, new Vec2(Enemies.x[s], Enemies.y[s]), b.Pos)) { Enemies.state[s] = (byte)EnemyState.Idle; Enemies.targetId[s] = 0; Enemies.windup[s] = 0; return; } // across a cliff
            if (Rules >= RulesOxBuildings && ChargeInsteadOfBuildingBlow(s, k, b, events)) return;   // rules 76: the ox charges a building it comes to strike
            Enemies.state[s] = (byte)EnemyState.Attacking;
            Enemies.targetId[s] = b.Id;
            FaceEnemy(s, new Vec2(b.Pos.x - Enemies.x[s], b.Pos.y - Enemies.y[s]));
            // The fire arrow (10 Nov): a building only ever takes its hard hit, once every FireArrowEverySeconds; it waits in between.
            if (k.FireArrowEverySeconds > 0 && Enemies.fireArrowIn[s] > 0) return;
            if (k.FireArrowEverySeconds > 0 && k.FireArrowDrawSeconds > 0 && !loosing)
            {
                // The draw first (11 Nov evening): the arrow flies when it ends, from the enemy step.
                if (Enemies.attackCooldown[s] > 0) return;
                Enemies.drawLeft[s] = k.FireArrowDrawSeconds;
                Enemies.drawTarget[s] = b.Id;
                Enemies.windup[s] = 0;
                events.Add(CoreEvents.FireArrowDraw, Enemies.IdOf(s), Enemies.kind[s], b.Id, k.FireArrowDrawSeconds, b.Pos);
                return;
            }
            if (!loosing && !ReadyToStrike(s, k, b.Pos, events)) return;
            if (TryThrow(s, k, b.Pos, events)) return;   // rules 68: a live one in the sling instead of its shot
            float dmg = k.FireArrowEverySeconds > 0 ? EnemyDamage(s, k.FireArrowDamage) : StructureHit(s, k);
            if (Rules >= RulesMaterials && k.VsMaterial != null) dmg *= k.VsMaterial[Math.Min(b.Material, (byte)2)];   // 19 Nov night: by what the building is made of
            if (k.FireArrowEverySeconds > 0)
            {
                Enemies.fireArrowIn[s] = loosing ? Math.Max(0f, k.FireArrowEverySeconds - k.FireArrowDrawSeconds) : k.FireArrowEverySeconds; // the draw is part of the cycle: one arrow every FireArrowEverySeconds still
                events.Add(CoreEvents.FireArrow, Enemies.IdOf(s), Enemies.kind[s], b.Id, dmg, b.Pos);
            }
            else if (k.AttackRange > MeleeRange) events.Add(CoreEvents.EnemyShot, Enemies.IdOf(s), Enemies.kind[s], b.Id, dmg, new Vec2(Enemies.x[s], Enemies.y[s])); // an archer's arrow, over any wall
            if (k.Shot != null && FireAtBuilding(k.Shot, dmg, Enemies.IdOf(s), new Vec2(Enemies.x[s], Enemies.y[s]), b.Id, b.Pos, events))
            {
                Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
                return; // the damage lands when the arrow does (StepProjectiles)
            }
            HurtBuilding(ref b, dmg, Enemies.kind[s]);
            var struck = ClosestOnRect(new Vec2(Enemies.x[s], Enemies.y[s]), b);
            events.Add(CoreEvents.EnemyStruck, Enemies.IdOf(s), Enemies.kind[s], b.Id, dmg, struck);   // 17 Nov (world): every blow, to be drawn
            WideHit(k, struck, dmg, b.Id);
            if (k.FreezesTowerSeconds > 0 && Tables.Buildings[b.Kind].Role == BuildingRole.Tower)
            {
                if (b.FrozenLeft <= 0) events.Add(CoreEvents.TowerFrozen, b.Id, b.Kind, Enemies.IdOf(s), k.FreezesTowerSeconds, b.Pos);
                b.FrozenLeft = Math.Max(b.FrozenLeft, k.FreezesTowerSeconds);
            }
            Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
        }
    }
}
