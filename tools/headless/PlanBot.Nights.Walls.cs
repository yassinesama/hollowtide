#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>The walls' part of the night's record (NightLine), read once a second; it changes nothing and no choice reads it.</summary>
    public sealed partial class PlanBot
    {
        readonly HashSet<int> walledRifts = new HashSet<int>();
        readonly Dictionary<int, Vec2> wereAt = new Dictionary<int, Vec2>();

        /// <summary>Does this road meet a wall or a gate, by the rules' own edges?</summary>
        bool RoadMeetsWall(EnemyRoadView road)
        {
            var g = sim.World.Grid;
            for (int i = 1; i < road.Points.Count; i++) if (g.WallBetween(g.CellOf(road.Points[i - 1]), g.CellOf(road.Points[i])) != 0) return true;
            return false;
        }

        /// <summary>By day too: which rifts' roads a wall has stood on, and which of the last night's lost pieces stand again before dusk.</summary>
        void WallSecond(bool night)
        {
            foreach (var r in St.EnemyRoad) if (!walledRifts.Contains(r.RiftId) && RoadMeetsWall(r)) walledRifts.Add(r.RiftId);
            if (Nights.Count == 0 || St.Clock.Phase == Phase.Dusk) return;
            var last = Nights[Nights.Count - 1];
            if (last.Lost.All(x => x.back) || night && last != tonight) return;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            for (int i = 0; i < last.Lost.Count; i++)
                if (!last.Lost[i].back && mids.Any(m => Vec2.DistSq(m, last.Lost[i].mid) < 0.04f)) { last.Lost[i] = (last.Lost[i].mid, true); last.PutBack++; }
        }

        readonly Dictionary<int, (int layout, long at, bool open, HashSet<int> walls)> wayIn = new Dictionary<int, (int, long, bool, HashSet<int>)>();
        /// <summary>The roads of the live rifts that are awake (two points or more).</summary>
        IEnumerable<EnemyRoadView> LiveRoads()
        {
            for (int ri = 0; ri < St.EnemyRoad.Count; ri++)
            {
                var r = St.EnemyRoad[ri];
                if (r.Points.Count < 2 || Live != null && !Live.Contains(r.RiftId) || sim.Dormant(ri)) continue;
                yield return r;
            }
        }

        /// <summary>
        /// Is there a way on foot from this rift to the fire that breaks nothing: no wall, gate, building, rock, tree or cliff in it? And the wall
        /// pieces (gates too) a monster from this rift can walk up to without breaking anything. Looked at again when the layout changes, and every 10 s.
        /// </summary>
        (bool open, HashSet<int> walls) WayInAndWalls(EnemyRoadView road)
        {
            var w = sim.World; var g = w.Grid;
            if (wayIn.TryGetValue(road.RiftId, out var had) && had.layout == w.LayoutVersion && sim.TickCount - had.at < 10 * SimTime.TicksPerSecond) return (had.open, had.walls);
            int wide = g.Width, start = g.CellOf(road.Points[0]), fire = St.Hearthfire.Id; var seen = new bool[g.CellCount]; var queue = new Queue<int>();
            seen[start] = true; queue.Enqueue(start); bool open = false; var walls = new HashSet<int>();
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(), cx = c % wide, cy = c / wide;
                for (int d = 0; d < 4; d++)
                {
                    int x = cx + (d == 0 ? 1 : d == 1 ? -1 : 0), y = cy + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (x < 0 || y < 0 || x >= wide || y >= g.Height) continue;
                    int nc = y * wide + x, wall = g.EdgeWall(c, nc);
                    if (wall != 0) { walls.Add(wall); continue; }
                    if (seen[nc] || g.CliffBetween(c, nc)) continue;
                    if (g.BlockerAt(nc) == fire) { open = true; continue; }
                    if (g.Solid(nc, w.LakesFrozen) || g.BlockerAt(nc) != 0) continue;
                    seen[nc] = true; queue.Enqueue(nc);
                }
            }
            wayIn[road.RiftId] = (w.LayoutVersion, sim.TickCount, open, walls);
            return (open, walls);
        }
        bool WayIn(EnemyRoadView road) => WayInAndWalls(road).open;

        void NightWalls(NightLine n)
        {
            bool open = false, clear = false, any = false;
            foreach (var r in LiveRoads())
            {
                bool way = WayIn(r); any |= way;
                if (!walledRifts.Contains(r.RiftId)) continue;
                open |= way; clear |= !RoadMeetsWall(r);
            }
            if (open) n.RoadOpen++;
            if (clear) n.RoadClear++;
            if (any) n.Open++;
            var ruins = sim.World.Ruins; var en = sim.World.Enemies; var fire = St.Hearthfire.Pos;
            for (int i = 0; i < en.High; i++)
            {
                if (!en.IsAlive(i) || T.Enemies[en.Kind[i]].Flies) continue;
                int id = en.IdOf(i); var at = new Vec2(en.x[i], en.y[i]); bool had = wereAt.TryGetValue(id, out var from); wereAt[id] = at;
                if (!had || n.Inside.Contains(id) || Vec2.DistSq(at, fire) >= Vec2.DistSq(from, fire)) continue;
                foreach (var ru in ruins) if (WalkedOver(from, at, ru.From, ru.To)) { n.Inside.Add(id); n.LetIn++; n.LetInDamage += InsideDamageASecond(T.Enemies[en.Kind[i]]); break; }
            }
        }

        static bool WalkedOver(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            float Side(Vec2 p, Vec2 q, Vec2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
            return Side(a, b, c) * Side(a, b, d) <= 0 && Side(c, d, a) * Side(c, d, b) < 0;
        }

        void WallLost(NightLine n, SimEvent e)
        {
            n.Lost.Add((e.Pos, false));
            var cost = sim.World.RuinCost(e.Kind);
            for (int i = 0; i < cost.Items.Length; i++)
            {
                string item = T.Items[cost.Items[i]]; int count = (int)Math.Ceiling(cost.Counts[i]);
                n.LostPrice[item] = n.LostPrice.GetValueOrDefault(item) + count;
                if (item == "wood") n.LostWood += count; else if (item == "plank") n.LostWood += count * sim.World.StandInRate;
            }
        }
    }
}
