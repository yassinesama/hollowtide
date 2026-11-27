using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // The enemies' step, one by one: their tricks, their fight or their walk. The rest of the fighting is in the World part files named for it (Targets, Towers, Units, EnemyRoads, EnemyTargets, EnemyAttacks, Projectiles, Roamers, Dead).
    public sealed partial class World
    {
        /// <summary>When true, enemies cannot lose hit points (the benchmark keeps 2000 alive this way).</summary>
        internal bool EnemiesImmortal;
        /// <summary>When true, tower hoppers never run out (benchmark only).</summary>
        internal bool InfiniteAmmo;

        // ----- enemies -----

        /// <summary>
        /// An enemy's own tricks, before it looks for something to fight: in or out of the water, its abilities (a leap, a breath, a smash),
        /// the trees it treads down, the fallen it raises, those it calls, the game layer's tricks, the young it drops. pos is where it stands
        /// after them. True: an ability took its whole turn.
        /// </summary>
        bool DoesItsTricks(int s, EnemyKind k, ref Vec2 pos, EventBuffer events)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            // A swimmer in the water or not (feel, 8 Nov): coming up onto land is Surfaced.
            if (k.Swims != 0)
            {
                int wc = Grid.CellOf(pos);
                bool wet = Grid.Swimmable(wc) && Grid.terrain[wc] != Grid.Ground;
                if (e.inWater[s] && !wet) events.Add(CoreEvents.Surfaced, e.IdOf(s), e.kind[s], 0, 0, pos);
                e.inWater[s] = wet;
            }

            // A leap in the air, a breath, a smash (World.Bosses.cs).
            if (StepAbilities(s, k, pos, events)) return true;
            pos = new Vec2(e.x[s], e.y[s]);
            if (Tramples(k)) Trample(s, k, pos, events); // a trampler treads down the trees under it

            if (k.RaiseEverySeconds > 0) Raise(s, k, pos, events);
            if (k.SummonEverySeconds > 0 && e.summonNext[s] < k.Summons.Length) Summon(s, k, pos, events); if (Rules >= RulesSummonAtLife) SummonsByLife(s, k, pos, events); if (k.DrumRadius > 0 && Rules >= RulesNewMonsters) DrumBeat(s, k, pos, events);   // rules 133: the war drummer's beat
            Hooks.EnemyActs(this, s, k, pos, events);   // the game layer's own tricks of this kind

            // A broodmother drops more enemies as she walks.
            if (k.SpawnsKind >= 0 && k.SpawnEverySeconds > 0)
            {
                e.spawnCooldown[s] -= dt;
                if (e.spawnCooldown[s] <= 0)
                {
                    e.spawnCooldown[s] += k.SpawnEverySeconds;
                    for (int c = 0; c < k.SpawnsCount; c++)
                    {
                        var at = SameFloorSpot(pos, new Vec2(pos.x + Rng.Range(-1f, 1f), pos.y + Rng.Range(-1f, 1f)));
                        int child = SpawnEnemy(k.SpawnsKind, at);
                        if (child == 0) Stats.SpawnsDelayed++;
                        else events.Add(CoreEvents.EnemySpawned, child, k.SpawnsKind, e.IdOf(s), 0, at);
                    }
                }
            }
            return false;
        }

        /// <summary>No enemy is ever stuck (8 Nov night): a trampler has its stall guard; one on foot, 3 s still while walking, walks straight to a road tile through whatever boxes it in. True: it did that this tick.</summary>
        bool GetsUnstuck(int s, EnemyKind k, Vec2 pos)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            if (Tramples(k) && !k.Stationary) GuardStall(s, pos);
            else if (!k.Flies && !k.Stationary && !k.Ethereal)
            {
                if (e.unstickLeft[s] > 0) { StepUnstick(s, k, pos, dt); return true; }
                WatchStall(s, k, pos);
                if (e.unstickLeft[s] > 0) { StepUnstick(s, k, pos, dt); return true; }
            }
            return false;
        }

        void StepEnemies(EventBuffer events)
        {
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!StandingEnemy(s, out var k)) continue;
                if (!EnemyPrepares(s, k, events, out byte fx, out Vec2 pos, out float reach)) EnemyFightsOrWalks(s, k, fx, pos, reach, events);
                if (e.IsAlive(s) && e.hp[s] > 0) WatchStuck(s, k);
            }
        }

        /// <summary>
        /// The first half of an enemy's turn, before it fights or walks: its flight when thrown, its effects, its clocks, its own tricks, its
        /// way out when stuck, its escort duty. fx: the effects on it; pos: where it stands; reach: how far its blow lands. True: its turn is done.
        /// </summary>
        bool EnemyPrepares(int s, EnemyKind k, EventBuffer events, out byte fx, out Vec2 pos, out float reach)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            fx = 0; pos = default; reach = 0f;
            if (flights != null && flights.Count > 0 && StepFlight(s, k, events)) return true;   // rules 68: in the air, thrown

            if (WearEffects(s, k, events, out fx)) return true;

            // 19 Nov night (him, in the Range: "the enemy shouldn't attack the turret, just run past"): on a lanePassive map one of a lane
            // only walks its lane: no shot, blow, breath, throw, fuse or charge. It still takes hits, slows, burns and dies.
            if (LanePassive && laneOf != null && laneOf.TryGetValue(e.IdOf(s), out int passiveLane))
            {
                e.targetId[s] = 0;
                float pspeed = WalkSpeed(s);
                LaneWalk(s, k, new Vec2(e.x[s], e.y[s]), passiveLane, F32.Mul(pspeed, dt), events);
                return true;
            }

            if (e.attackCooldown[s] > 0) e.attackCooldown[s] -= dt;
            if (e.fireArrowIn[s] > 0) e.fireArrowIn[s] -= dt;
            if (e.drawLeft[s] > 0) { StepDraw(s, k, events); return true; }
            if (e.gatherer[s] && Releasing)
            {
                e.releaseIn[s] -= dt;
                if (e.releaseIn[s] <= 0) { e.gatherer[s] = false; e.homeR[s] = 0; } // its turn: off the leash, on the road
            }
            pos = new Vec2(e.x[s], e.y[s]);
            if (DoesItsTricks(s, k, ref pos, events)) return true;

            reach = k.AttackRange + k.Radius + Club(k);   // rules 70: a club reaches further
            // No bite, only a crush (the colossus): it walks on until what it goes for is inside the crush, or it would stand there forever.
            if (k.Damage <= 0 && k.SmashRadius > 0) reach = Math.Min(reach, k.SmashRadius * 0.9f);
            if (GetsUnstuck(s, k, pos)) return true;
            if (k.AttacksNothing && k.Stationary) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return true; }

            // An icy walker freezes every tower it brushes past, without stopping.
            if (k.FreezesTowerSeconds > 0) FreezeTowersNear(s, k, pos, k.FreezeAuraRadius, k.FreezesTowerSeconds, e.IdOf(s), events);

            if (Rules >= RulesEscort && followOf != null && followOf.Count > 0 && EscortStep(s, k, pos, events)) return true;   // rules 71: ammo walking with its thrower
            return false;
        }

        /// <summary>The second half of an enemy's turn: it fights a unit in reach, or what its kind goes for, or what stands in its way; else it walks on.</summary>
        void EnemyFightsOrWalks(int s, EnemyKind k, byte fx, Vec2 pos, float reach, EventBuffer events)
        {
            float dt = SimTime.Dt;
            var e = Enemies;
            // 1. A unit within reach: fight it.
            // 17 Nov, rules 31 (his abbey day attack): one on foot on its own dead soil attacks nothing; it walks off it first.
            bool onSoil = Rules >= RulesSoilHold && !k.Flies && OnDeadSoil(pos) && !(Rules >= RulesLobs && k.Lobs(Rules));   // rules 65 (his night 6): one that lobs shoots from wherever it stands
            // 19 Nov night, rules 74 (world's scene: one that lobs shot at the player's unit by the fire all night and never threw its escorts): it takes
            // towers, then buildings, then walls in reach first (ShooterPick below); a unit only when none of those is.
            // 19 Nov night, rules 79: the game layer may send it on along its road this tick (it fights nothing on the way), or act for it.
            bool rolling = Hooks.PressesOn(this, s, k, pos, reach, events, out bool acted);
            if (acted) return;
            bool lobFirst = !rolling && Rules >= RulesStuckLob && k.Lobs(Rules) && LobHasMark(s, k, pos, reach);
            bool wallsOnly = Rules >= RulesWallsOnly && k.Targets == EnemyTarget.Walls;   // rules 107: walls and gates, then the goal; never a unit
            int victim = k.AttacksNothing || onSoil || lobFirst || rolling || wallsOnly ? -1 : NearestUnit(pos, reach + 0.5f, k);
            if (KeepsToItsBlow(s, k, pos, victim)) victim = -1;   // rules 118: the blow it is in first, then the closest
            if (FightUnit(s, k, pos, victim, events)) return;
            if (k.Stationary) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return; }

            float speed = WalkSpeed(s);
            if (Rules >= RulesPace && paceBreak != null && paceBreak.Count > 0 && PaceHolds(s, pos, ref speed)) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return; }   // rules 96: with its group
            if (Rules >= RulesKeepApart && k.KeepApart > 0f && KeepsApart(s, k, pos)) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return; }   // rules 144: apart from its kind
            float step = F32.Mul(speed, dt);
            if (e.homeR[s] > 0) { StepRoamer(s, k, pos, reach, step, events); return; }
            if (!rolling && Rules >= RulesShooterOrder && Shooter(k) && !k.Breaker && !onSoil && (wallsOnly ? WallsOnlyPick(s, k, pos, reach, events) : ShooterPick(s, k, pos, reach, step, events))) return;

            // 2a. A breaker smashes the nearest wall or building it sees on its way (looked up again once a second).
            if (k.Breaker && !k.Flies && !k.Ethereal && !onSoil && BreakerStep(s, k, pos, reach, step, events)) return;

            // 19 Nov night (the Range): one of a lane walks its lane to the end, where it leaves; what it does to towers in reach is its kind's own (above).
            if (laneOf != null && laneOf.Count > 0 && laneOf.TryGetValue(e.IdOf(s), out int lane) && LaneWalk(s, k, pos, lane, step, events)) return;

            // Sent to a point: it walks straight there and waits for the game to say what happens.
            if (MarchTag != 0 && e.tag[s] == MarchTag)
            {
                if (Vec2.Dist(pos, MarchPoint) > 1.5f) MoveEnemy(s, k, pos, (MarchPoint - pos).Normalized, step, events);
                return;
            }

            // 2. Where to? The goal, or the nearest thing of the kind it hunts (looked up again once a second).
            PickDestination(s, k, pos, out Vec2 dest, out int destBuilding, out float destHalf, out bool chasing, events);

            // 3. Close enough to the destination building: hit it.
            if (StrikesDestination(s, k, pos, reach, destBuilding, destHalf, rolling, onSoil, events)) return;

            // 4. Walk.
            if (PicksWay(s, k, pos, dest, destBuilding, destHalf, chasing, onSoil, events, out Vec2 dir)) return;
            // Level 11: held off a wall's line, often a tile back where the look above does not see it: it strikes the wall that holds it.
            int holder = k.AttacksNothing || (Rules >= RulesShooterPath && Shooter(k)) ? 0 : WallHolding(k, pos, dir, step);   // rules 33: a shooter rounding a line's end walks on (its road says which wall to shoot)
            if (holder != 0 && WalksPast(s, k, pos, holder)) holder = 0;   // rules 63: a runner rounding a wall's end walks on; rules 117: any kind, past a piece off its road
            if (holder != 0 && holder != e.ignoreUnit[s]) { AttackBlocker(s, k, holder, events); return; }
            if (Hooks.HoldsStep(this, s, k, pos, ref dir, step, events)) { e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; return; }   // rules 49: the game layer holds it
            MoveEnemy(s, k, pos, dir, step, events);
        }

        /// <summary>The start of an enemy's turn: the light and its burns hurt it, its status effects wear off (fx: the ones on it now). True: it does nothing more this tick (dead, frozen or stunned).</summary>
        bool WearEffects(int s, EnemyKind k, EventBuffer events, out byte fx)
        {
            float dt = SimTime.Dt; var e = Enemies;
            // Status effects wear off; burning hurts every tick (fire damage, no hit event to keep events few).
            fx = 0;
            if (Daylight && (Rules < RulesMoons || DawnBurns) && !e.doomed[s] && !k.Stationary && !OnDeadSoil(new Vec2(e.x[s], e.y[s])) && !(e.gatherer[s] && Rules >= RulesGroups)) // 10 Nov: the dead soil shelters it by day (level 12: and one sheltering until the dark, pushed off its edge)
            {
                e.doomed[s] = true;
                e.doomLeft[s] = LightKillSeconds;
                events.Add(CoreEvents.LightBurnStarted, e.IdOf(s), e.kind[s], 0, LightKillSeconds, new Vec2(e.x[s], e.y[s]));
            }
            if (e.doomLeft[s] > 0)
            {
                e.doomLeft[s] -= dt;
                e.hp[s] -= e.maxHp[s] / LightKillSeconds * dt; // ignores resistances and the benchmark's immortality: the light always wins
                if (e.doomLeft[s] <= 0) e.hp[s] = 0;
                fx |= (byte)Effects.Burning;
                if (e.hp[s] <= 0) { e.effects[s] = fx; return true; }
            }
            if (e.burnLeft[s] > 0)
            {
                e.burnLeft[s] -= dt;
                if (!EnemiesImmortal) e.hp[s] -= e.burnDps[s] * (Rules >= RulesVsAll ? 1f : k.DamageMultiplier[(int)DamageKind.Fire]) * dt;   // rules 60: the burn took its class share when it was lit
                fx |= (byte)Effects.Burning;
                if (e.burnLeft[s] <= 0) e.burnDps[s] = 0;
            }
            if (e.slowLeft[s] > 0) { e.slowLeft[s] -= dt; fx |= (byte)Effects.Slowed; }
            if (e.freezeLeft[s] > 0) { e.freezeLeft[s] -= dt; fx |= (byte)Effects.Frozen; }
            if (e.stunLeft[s] > 0) { e.stunLeft[s] -= dt; fx |= (byte)Effects.Stunned; } fx |= ShockBit(s);   // rules 136
            e.effects[s] = fx;
            return (fx & (byte)(Effects.Frozen | Effects.Stunned)) != 0;
        }

        /// <summary>The fire arrow's draw (11 Nov evening): it stands still with the bow drawn, then the arrow flies at what it aimed at.</summary>
        void StepDraw(int s, EnemyKind k, EventBuffer events)
        {
            float dt = SimTime.Dt; var e = Enemies;
            // The fire arrow's draw (11 Nov evening): it stands still with the bow drawn, then the arrow flies at what it aimed at.
            e.state[s] = (byte)EnemyState.Attacking;
            e.drawLeft[s] -= dt;
            if (e.drawLeft[s] <= 0)
            {
                e.drawLeft[s] = 0;
                if (Buildings.TryResolve(e.drawTarget[s], out int dbs) && !Buildings.items[dbs].Wrecked && !(Rules >= RulesSoilHold && !k.Flies && OnDeadSoil(new Vec2(e.x[s], e.y[s]))) && Reaches(k, new Vec2(e.x[s], e.y[s]), Buildings.items[dbs].Pos, ReachWay.Flight)) {   // rules 31: not from its dead soil, not through the ridge
                    loosing = true; AttackBuilding(s, k, ref Buildings.items[dbs], events); loosing = false; }
            }
        }

        /// <summary>Part 1 of an enemy's turn: a unit within reach (the one found, -1 none), it fights it, or the wall that shields it. True: it did.</summary>
        bool FightUnit(int s, EnemyKind k, Vec2 pos, int victim, EventBuffer events)
        {
            float dt = SimTime.Dt; var e = Enemies;
            if (victim >= 0 && !Reaches(k, pos, new Vec2(Units.x[victim], Units.y[victim]), ReachWay.Flight)) victim = -1;
            if (victim >= 0 && Units.IdOf(victim) == e.ignoreUnit[s]) victim = -1; // gave up on that one: walk on
            if (victim >= 0 && !k.Great && !k.Flies && k.AttackRange <= MeleeRange)
            {
                // A wall shields whoever stands behind it (8 Nov night): a plain melee blow at someone on the far side of a standing wall piece lands on the wall.
                int shield = WallOnLine(pos, new Vec2(Units.x[victim], Units.y[victim]));
                if (shield != 0) { AttackBlocker(s, k, shield, events); return true; }
            }
            if (victim >= 0)
            {
                // Three seconds of hitting something it cannot hurt (an invulnerable unit, or no damage at all): give up on it.
                if (Units.invulnerable[victim] || k.Damage <= 0)
                {
                    e.futile[s] += dt;
                    if (e.futile[s] >= 3f) { e.ignoreUnit[s] = Units.IdOf(victim); e.futile[s] = 0; }
                }
                else e.futile[s] = 0;
                e.state[s] = (byte)EnemyState.Attacking;
                e.targetId[s] = Units.IdOf(victim);
                FaceEnemy(s, new Vec2(Units.x[victim] - pos.x, Units.y[victim] - pos.y));
                if (ReadyToStrike(s, k, new Vec2(Units.x[victim], Units.y[victim]), events))
                {
                    HurtUnitBy(s, k, victim, events);
                    e.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
                }
                return true;
            }
            return false;
        }

        /// <summary>Part 2a of an enemy's turn: a breaker smashes the nearest wall or building it sees on its way (looked up again once a second). True: it struck or walked to it.</summary>
        bool BreakerStep(int s, EnemyKind k, Vec2 pos, float reach, float step, EventBuffer events)
        {
            var e = Enemies; float cell = Grid.CellSize;
            if ((Tick + s) % SimTime.TicksPerSecond == 0 || !SmashAlive(e.smashId[s])) e.smashId[s] = BreakerPick(s, k, pos);   // rules 117: a wall only on its road
            int sid = e.smashId[s];
            if (sid != 0)
            {
                Vec2 at;
                float gap;
                if (Buildings.TryResolve(sid, out int sb))
                {
                    ref Building tb = ref Buildings.items[sb];
                    gap = RectGap(pos, tb);
                    at = tb.Pos;
                    if (gap <= reach) { AttackBuilding(s, k, ref tb, events); return true; }
                }
                else if (Walls.TryResolve(sid, out int ws))
                {
                    ref readonly Wall tw = ref Walls.items[ws];
                    at = ClosestOnSegment(pos, tw.From, tw.To);
                    gap = Vec2.Dist(pos, at);
                    if (gap <= reach + 0.3f) { AttackBlocker(s, k, sid, events); return true; }
                }
                else if (BeltPieces.TryResolve(sid, out int bp))
                {
                    ref BeltPiece tp = ref BeltPieces.items[bp];
                    at = ClosestOnSegment(pos, tp.From, tp.To);
                    gap = Vec2.Dist(pos, at);
                    if (gap <= reach + 0.3f) { HitBeltThing(s, k, ref tp.Hp, sid, at, events); return true; }
                }
                else
                {
                    Splitters.TryResolve(sid, out int sp);
                    ref Splitter ts = ref Splitters.items[sp];
                    at = ts.Pos;
                    gap = Vec2.Dist(pos, at);
                    if (gap <= reach + 0.3f) { HitBeltThing(s, k, ref ts.Hp, sid, at, events); return true; }
                }
                var sdir = (at - pos).Normalized;
                int ahead = Grid.CellOf(pos + sdir * (cell * 0.5f + k.Radius + AheadExtra));
                int abl = ThingAhead(k, Grid.CellOf(pos), ahead);
                if (abl != 0 && abl != GoalId && abl != sid) { AttackBlocker(s, k, abl, events); return true; }
                MoveEnemy(s, k, pos, sdir, step, events);
                return true;
            }
            return false;
        }

        /// <summary>Part 2 of an enemy's turn: where to. The goal, or the nearest thing of the kind it hunts (looked up again once a second).</summary>
        void PickDestination(int s, EnemyKind k, Vec2 pos, out Vec2 dest, out int destBuilding, out float destHalf, out bool chasing, EventBuffer events)
        {
            float dt = SimTime.Dt; var e = Enemies; float cell = Grid.CellSize;
            dest = GoalPos;
            destBuilding = goalSlot;
            destHalf = goalHalf;
            chasing = false;
            var targets = k.Targets;
            if (k.DiveEverySeconds > 0 && targets == EnemyTarget.Goal) targets = EnemyTarget.Refiners;
            if (k.Swims == 2)
            {
                // The eel swims to its landing tile, comes ashore there and goes for the nearest building from then on.
                if (!e.landed[s] && LandingCell >= 0 && Vec2.Dist(pos, Grid.CellCentre(LandingCell)) <= cell * 1.5f + k.Radius) e.landed[s] = true;
                targets = e.landed[s] ? EnemyTarget.AnyBuilding : EnemyTarget.Goal; // in the water it follows its own road to the landing tile
            }
            if (k.DiveEverySeconds > 0 && e.abilityIn[s] <= 0 && DiveSpot(k, pos, k.DiveSight, out var loot))
            {
                // The carrion kite (8 Nov): belts and makers holding items first when its dive is ready; between dives (10 Nov: it hovered
                // over the belts the whole night and hurt nothing) it goes for buildings like any hunter.
                dest = loot; destBuilding = -1; destHalf = 0; chasing = true;
            }
            else if (Tramples(k))
            {
                // A big boss walks the road to the core; it only turns aside for what its stall guard picked.
                int cid = e.chaseId[s];
                if (cid != 0 && Buildings.TryResolve(cid, out int cb) && Working(cb)) { destBuilding = cb; dest = Buildings.items[cb].Pos; destHalf = FootRadius(Buildings.items[cb]); chasing = true; }
                else e.chaseId[s] = 0; // what it went for is down: back on the road
            }
            else if (targets != EnemyTarget.Goal && targets != EnemyTarget.Nothing && targets != EnemyTarget.Walls)   // rules 107: walls only walks the goal's road
            {
                e.retargetIn[s] -= dt;
                if (e.retargetIn[s] <= 0 || !ChaseAlive(e.chaseId[s]))
                {
                    // The archer (tower_or_refiner) only turns to one within its range; till then it walks the road to the core like a runner.
                    int was = e.chaseId[s]; e.chaseId[s] = FindChase(targets, pos, targets == EnemyTarget.TowerOrRefiner ? k.AttackRange + k.Radius : float.MaxValue, k);
                    e.retargetIn[s] = 1f; if (targets == EnemyTarget.Stocks) RaidHeading(s, was, events);   // rules 133: the hoard rat's "it comes" for each new quarry
                }
                int cid = e.chaseId[s];
                if (cid != 0 && Buildings.TryResolve(cid, out int cb))
                {
                    destBuilding = cb; dest = Buildings.items[cb].Pos; destHalf = FootRadius(Buildings.items[cb]); chasing = cb != goalSlot;
                }
                else if (cid != 0 && Units.TryResolve(cid, out int cu))
                {
                    destBuilding = -1; dest = new Vec2(Units.x[cu], Units.y[cu]); destHalf = 0; chasing = true;
                }
            }
        }

        /// <summary>Part 3 of an enemy's turn: close enough to the building it goes for, it hits it. True: it did.</summary>
        bool StrikesDestination(int s, EnemyKind k, Vec2 pos, float reach, int destBuilding, float destHalf, bool rolling, bool onSoil, EventBuffer events)
        {
            if (destBuilding >= 0 && Working(destBuilding))
            {
                ref Building db = ref Buildings.items[destBuilding];
                bool near = k.Damage <= 0 && k.SmashRadius > 0
                    ? RectGap(pos, db) <= reach // a crusher measures as its crush does, round, or it stops at a corner just out of it
                    : InFoot(db, pos, reach);   // 26 Nov: its own two halves, a 2 by 1 too (destHalf is the one for the chase)
                if (near && rolling) near = false;   // rules 79: sent on, it comes on till the game layer stops it close
                if (near && !onSoil && Reaches(k, pos, db.Pos, ReachWay.Floor) && Reaches(k, pos, db.Pos, ReachWay.Flight)) // below a cliff it walks on (the road goes by the ramp) instead of swinging at it
                {
                    AttackBuilding(s, k, ref db, events);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Part 4 of an enemy's turn, the walk: which way it goes (straight for a flyer or a hunter, else its road). True: something stood in the way and it struck that instead (its turn is done).</summary>
        bool PicksWay(int s, EnemyKind k, Vec2 pos, Vec2 dest, int destBuilding, float destHalf, bool chasing, bool onSoil, EventBuffer events, out Vec2 dir)
        {
            var e = Enemies; float cell = Grid.CellSize;
            dir = default;
            if (k.Flies || goalSlot < 0 || chasing)
            {
                dir = (dest - pos).Normalized; bool wayRound = false;   // rules 117: a way round found, through no wall
                // A hunter on foot whose straight line crosses water, rock or woods (a hound after a unit over the river, his 23:05 game):
                // the shortest walk round within ChaseSearch tiles, till the line is clear again. None found: the straight line as before.
                if (chasing && !k.Flies && (!LineWalkable(k, pos, dest) || (Rules >= RulesOwnWay && WallOnLine(pos, dest) != 0)))   // rules 117: a wall on the line: a way round first
                {
                    int round = ChaseNextCell(k, Grid.CellOf(pos), dest, destHalf);
                    if (round >= 0) { dir = (Grid.CellCentre(round) - pos).Normalized; wayRound = Rules >= RulesOwnWay && Grid.WallBetween(Grid.CellOf(pos), round) == 0; }
                }
                e.goalDistance[s] = Vec2.Dist(pos, GoalPos) * (FlowField.StraightCost / cell);
                if (chasing && !k.Flies && !k.Ethereal)
                {
                    // A walker off the main road still cannot pass through walls: break what is right ahead.
                    int ahead = Grid.CellOf(pos + dir * (cell * 0.5f + k.Radius + AheadExtra));
                    int bl = ThingAhead(k, Grid.CellOf(pos), ahead);
                    if (bl != 0 && bl != GoalId && bl != e.ignoreUnit[s] && (destBuilding < 0 || bl != Buildings.items[destBuilding].Id) && !(Ids.Kind(bl) == Ids.KindWall && (wayRound || (Rules >= RulesOwnWay && WallOnLine(pos, dest) == 0)))) { AttackBlocker(s, k, bl, events); return true; }
                }
            }
            else
            {
                // The quickest road in time for this kind: going round costs walking, a wall or building in the way costs the time to break it.
                int c = Grid.CellOf(pos);
                var field = FieldAt(e.kind[s], c);
                int distHere = field.dist[c];
                int next = field.NextCell(c);
                e.goalDistance[s] = distHere == FlowField.Unreachable ? float.MaxValue : distHere;
                Vec2 laneDir = default;
                bool inLane = next >= 0 && (Rules >= RulesGroups ? CorridorStep(s, k, field, pos, ref next, out laneDir) : LaneStep(s, k, field, pos, ref next, out laneDir));
                if (next < 0)
                {
                    dir = (dest - pos).Normalized; // no path known: head straight for it
                }
                else
                {
                    // 17 Nov, rules 21 (Yassine: archers should shoot the walls too): one that shoots, with a wall on its road within its range and
                    // nothing nearer to shoot (a unit or a building it hunts in range came first above), shoots the wall from where it stands.
                    if (Rules >= RulesArcherWalls && k.AttackRange > MeleeRange && !k.Ethereal && !k.AttacksNothing && !onSoil)
                    {
                        int far = WallOnRoad(k, field, c, next, pos, k.AttackRange + k.Radius);
                        // 18 Nov, rules 46 (his abbey run 23:06: archers shot a stone gate all night from ten metres): a wall it cannot burn
                        // is not shot from afar. It walks up to it, so the towers and buildings behind come into reach (ShooterPick above);
                        // only standing at it with nothing else to shoot does it fall back to the wall (the blocker below).
                        if (far != 0 && Rules >= RulesArcherBurnOnly && Shooter(k) && !WallBurns(far) && !k.Lobs(Rules)) far = 0;
                        if (far != 0 && far != e.ignoreUnit[s] && CanHurt(s, k, far)) { AttackBlocker(s, k, far, events); return true; }
                    }
                    int bl = ThingAhead(k, c, next);
                    if (bl != 0 && bl != GoalId && !k.Ethereal && bl != e.ignoreUnit[s])
                    {
                        // Something stands in the way. Walk up to it, then break it (a ghost just passes through).
                        var nc = Grid.CellCentre(next);
                        float reachIn = 0.3f + AheadExtra + Club(k);   // level 11: the body stops 0.4 m off the line, so it strikes from there
                        if (Math.Abs(nc.x - pos.x) <= cell * 0.5f + k.Radius + reachIn && Math.Abs(nc.y - pos.y) <= cell * 0.5f + k.Radius + reachIn)
                        {
                            AttackBlocker(s, k, bl, events);
                            return true;
                        }
                        dir = (nc - pos).Normalized;
                    }
                    else
                    {
                        dir = inLane ? laneDir : BlendedDirection(field, pos, c);
                        // The blend of the four cells around can point into a tree or rock beside the road: then the road's own next cell.
                        if (!k.Flies && !CanStep(k, pos, pos + dir * (cell * 0.5f))) dir = (Grid.CellCentre(next) - pos).Normalized;
                    }
                }
            }
            return false;
        }
    }
}
