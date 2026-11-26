#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>How a hit gets from where it starts to what it lands on (docs/why/Reaches.md).</summary>
    public enum ReachWay : byte
    {
        /// <summary>A blow, a crush, a blast, a flame: the same floor (Grid.Joined), or up to a kind's "reach up" metres higher.</summary>
        Floor,
        /// <summary>Something coming down from the sky (a meteor's splash, a thrown body's landing): its own floor or any lower ground.</summary>
        Fall,
        /// <summary>A shot along its arc over the ground and rock (World.FlightClear).</summary>
        Flight,
        /// <summary>A tower's look (rules 95 and 122).</summary>
        Sight,
        /// <summary>Flyers and ghosts: any floor.</summary>
        Free,
    }

    /// <summary>What ThingsAround looks for: any mix of these.</summary>
    [Flags]
    public enum Around : byte
    {
        Walls = 1, Buildings = 2, Belts = 4, Forks = 8, Traps = 16, Units = 32,
        Structures = Walls | Buildings | Belts | Forks,
    }

    /// <summary>One thing ThingsAround found: what it is and its slot in its store.</summary>
    public readonly struct Thing
    {
        public readonly Around Kind;
        public readonly int Slot;
        public Thing(Around kind, int slot) { Kind = kind; Slot = slot; }
    }

    // 26 Nov, rules 124, card FTT-106 (his "let it fix it with one shared ... Make sure that it's cheap compute wise and automatic for all. I
    // know the ox charged a tower that was high and destroyed it"): one question, Reaches, for whether a hit from one spot lands on another
    // given the ground's height, and one search, ThingsAround, for everything a round hit touches. The height is a lookup in the tile table
    // (Grid.level, Grid.GroundHeight), never a ray: a round hit costs what its old copied loop cost plus one lookup per thing in reach.
    public sealed partial class World
    {
        /// <summary>Rules 124: may a hit that starts at from, travelling this way, land on what stands at to? up: metres higher a Floor hit still reaches (a kind's row, 0 for most).</summary>
        public bool Reaches(Vec2 from, Vec2 to, ReachWay way, float up = 0f)
        {
            switch (way)
            {
                case ReachWay.Free: return true;
                case ReachWay.Floor: return Joined(from, to) || (up > 0f && Rises(from, to, up));
                case ReachWay.Fall: return Joined(from, to) || GroundAt(to) < GroundAt(from) - 1e-3f;
                case ReachWay.Flight:
                    {
                        int ca = Grid.CellOf(from), cb = Grid.CellOf(to);
                        return ca < 0 || cb < 0 || FlightClear(from, Grid.GroundHeight(ca) + Tables.ShotFromMetres, to, Grid.GroundHeight(cb) + Tables.ShotAimMetres, Tables.ShotArcPerMetre, Tables.ShotArcMaxMetres);
                    }
                default: throw new ArgumentException("Sight is asked with the tower: Reaches(building, enemy slot)");
            }
        }

        /// <summary>
        /// The Sight way: this tower, with this reach, reaches this enemy (its reach with the high ground's share, its shot's flight over rock,
        /// or below rules 113 its look past cliffs). The same question every tower pick asks (InTowerReach), for a pick made elsewhere.
        /// </summary>
        public bool Reaches(in Building b, int enemySlot, float reach)
        {
            float dx = Enemies.x[enemySlot] - b.Pos.x, dy = Enemies.y[enemySlot] - b.Pos.y;
            return InTowerReach(b, reach, enemySlot, dx * dx + dy * dy);
        }

        /// <summary>The ground's height in metres under a point (0 off the map).</summary>
        float GroundAt(Vec2 p) { int c = Grid.CellOf(p); return c < 0 ? 0f : Grid.GroundHeight(c); }

        /// <summary>to stands higher than from, by at most up metres.</summary>
        bool Rises(Vec2 from, Vec2 to, float up) { float d = GroundAt(to) - GroundAt(from); return d > 0f && d <= up + 1e-3f; }

        /// <summary>
        /// Rules 124: where a shot that strikes a wall piece comes down: on its face toward the shooter, so a wall at a cliff's foot shelled
        /// from below splashes below. Before rules 124, the point of its line nearest the shooter.
        /// </summary>
        internal Vec2 WallFace(Vec2 from, Vec2 a, Vec2 b)
        {
            var at = ClosestOnSegment(from, a, b);
            var d = from - at;
            return HeightAround && d.LengthSq > 1e-6f ? at + d.Normalized * 0.3f : at;
        }

        /// <summary>Rules 124: ThingsAround asks the height question only from this level; below it, every thing in reach as before.</summary>
        bool HeightAround => Rules >= RulesHeightReach;

        [NotSaved] readonly List<Thing> around = new List<Thing>(32);

        /// <summary>
        /// Rules 124: everything of the kinds asked within radius of at that a hit from at reaches this way (ReachWay; up as in Reaches). One fixed
        /// order, walls, buildings, belt tiles, forks, traps, units, each in slot order, so a round hit lands the same on every machine. Distance as
        /// each round hit always measured it: a wall piece to its line, a belt tile to its line or its middle (a turning tile's line, side middle to side middle, misses its middle), a building to its rectangle, a fork, a trap's middle and a
        /// unit to its point; a caller with a stricter rule (a belt by its line or by its middle, wood only) filters what it gets. Where it stands for the height
        /// question: a wall piece just past its line on the far side (WallSpot), the rest where they stand. Walls, buildings and belt tiles alive and
        /// standing, units alive with hit points left. The list is kept and filled again by the next call: read it before calling again.
        /// </summary>
        public List<Thing> ThingsAround(Vec2 at, float radius, ReachWay way, Around what, float up = 0f)
        {
            var hit = around;
            hit.Clear();
            bool height = HeightAround && way != ReachWay.Free;
            if ((what & Around.Walls) != 0)
                for (int w = 0; w < Walls.High; w++)
                {
                    if (!Walls.IsAlive(w)) continue;
                    ref readonly Wall tw = ref Walls.items[w];
                    if (DistPointSegment(at, tw.From, tw.To) <= radius && (!height || Reaches(at, WallSpot(at, tw.From, tw.To), way, up))) hit.Add(new Thing(Around.Walls, w));
                }
            if ((what & Around.Buildings) != 0)
                for (int b = 0; b < Buildings.High; b++)
                    if (Working(b) && RectGap(at, Buildings.items[b]) <= radius && (!height || Reaches(at, Buildings.items[b].Pos, way, up))) hit.Add(new Thing(Around.Buildings, b));
            if ((what & Around.Belts) != 0)
                for (int p = 0; p < BeltPieces.High; p++)
                {
                    if (!BeltPieces.IsAlive(p)) continue;
                    ref readonly BeltPiece q = ref BeltPieces.items[p];
                    if ((DistPointSegment(at, q.From, q.To) <= radius || Vec2.Dist(at, q.Pos) <= radius) && (!height || Reaches(at, q.Pos, way, up))) hit.Add(new Thing(Around.Belts, p));
                }
            if ((what & Around.Forks) != 0)
                for (int p = 0; p < Splitters.High; p++)
                    if (Splitters.IsAlive(p) && Vec2.Dist(at, Splitters.items[p].Pos) <= radius && (!height || Reaches(at, Splitters.items[p].Pos, way, up))) hit.Add(new Thing(Around.Forks, p));
            if ((what & Around.Traps) != 0)
                for (int r = 0; r < Traps.High; r++)
                    if (Traps.IsAlive(r) && Vec2.Dist(at, Traps.items[r].Mid) <= radius && (!height || Reaches(at, Traps.items[r].Mid, way, up))) hit.Add(new Thing(Around.Traps, r));
            if ((what & Around.Units) != 0)
            {
                var u = Units;
                for (int i = 0; i < u.High; i++)
                {
                    if (!u.IsAlive(i) || u.hp[i] <= 0) continue;
                    var p = new Vec2(u.x[i], u.y[i]);
                    if (Vec2.Dist(at, p) <= radius && (!height || Reaches(at, p, way, up))) hit.Add(new Thing(Around.Units, i));
                }
            }
            return hit;
        }

        // ----- the cases behind Reaches (moved here from World.EnemyAttacks.cs and World.Sight.cs on 26 Nov, no behaviour change): only this
        // file calls them; every other file asks Reaches (shift-audit's check counts a call from elsewhere). -----

        /// <summary>An enemy's hit: Floor its blow (MeleeReaches: flyers, ghosts and ranged kinds reach across), Flight its arrow (ShotClear).</summary>
        internal bool Reaches(EnemyKind k, Vec2 from, Vec2 to, ReachWay way) => way == ReachWay.Flight ? ShotClear(k, from, to) : MeleeReaches(k, from, to);

        /// <summary>
        /// Our hit on the enemy in this slot: Floor a blow, a burst or a swing (OurBlowReaches), Flight one of our arrows of this projectile
        /// leaving fromMetres above its ground (OurFlightClear).
        /// </summary>
        internal bool Reaches(Vec2 from, int enemySlot, ReachWay way, float fromMetres = 0f, int projectile = -1)
            => way == ReachWay.Flight ? OurFlightClear(from, fromMetres, projectile, enemySlot) : OurBlowReaches(from, enemySlot);

        /// <summary>The Sight way without a reach: the tower sees this enemy (InSight).</summary>
        public bool Reaches(in Building b, int enemySlot) => InSight(b, enemySlot);

        /// <summary>Do these two spots touch: the same floor, or both on a ramp (Grid.Joined)?</summary>
        internal bool Joined(Vec2 a, Vec2 b) => Grid.Joined(Grid.CellOf(a), Grid.CellOf(b));

        /// <summary>
        /// May this enemy's blow from "from" land on something at "to"? Flyers and ghosts change floor freely and reach anything; a ranged kind
        /// shoots across a cliff; everything else on foot only reaches what is on its own floor or with it on a ramp.
        /// </summary>
        internal bool MeleeReaches(EnemyKind k, Vec2 from, Vec2 to) => k.Flies || k.Ethereal || k.AttackRange > MeleeRange || Joined(from, to);

        /// <summary>The floor rule for our side, in one place (11 Nov night): does a blow, a burst or a swing at "from" reach this enemy? One that flies or is a ghost always; one on foot on the same floor or a shared ramp. Every hit then lands through DamageEnemy, the one place for armour, resist, weakness, the rock rule and shields.</summary>

        bool OurBlowReaches(Vec2 from, int enemySlot)
        {
            var k = Tables.Enemies[Enemies.kind[enemySlot]];
            return k.Flies || k.Ethereal || Joined(from, new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]));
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

        /// <summary>The tower sees this enemy: one in the air always, one on the ground unless a cliff stands in the way (InSightAt).</summary>
        public bool InSight(in Building b, int enemySlot)
        {
            var ek = Tables.Enemies[Enemies.kind[enemySlot]];
            return ek.Flies || Aloft(enemySlot) || InSightAt(b, new Vec2(Enemies.x[enemySlot], Enemies.y[enemySlot]));
        }

        /// <summary>
        /// 25 Nov, rules 122 (card towers-rock: "tower range and target choice must agree"): a tower whose shots fly sees a spot on the ground
        /// exactly when its shot's flight reaches it (World.FlightClear, rock tiles at their own heights), so the bots' and tools' InSightAt
        /// says what its pick does.
        /// </summary>
        bool TowerFlightClear(in Building b, int flight, Vec2 at)
        {
            int ca = Grid.CellOf(b.Pos), cb = Grid.CellOf(at);
            return ca < 0 || cb < 0 || FlightClear(b.Pos, Grid.GroundHeight(ca) + Tables.TowerShotFromMetres, at, Grid.GroundHeight(cb) + Tables.AimAtEnemyMetres, Tables.FlightArcPerMetre[flight], Tables.FlightArcMax[flight]);
        }
    }
}
