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
    }
}
