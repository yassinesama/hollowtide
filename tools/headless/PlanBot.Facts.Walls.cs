#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 26 Nov (card wall-facts): the facts the reward draft's wall terms read (tools/concept-learner/reward_draft.py, FTT-117 R5): monsters let in by
    /// what they can do, seconds a way stood open, walls that close nothing, the wall life on the weakest road, how long it holds tonight's wave, and
    /// the price of the towers lost. Read only; no choice of the bot reads them.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>No road reached, or a wave that cannot break a wall: the hold reads this many seconds.</summary>
        const float HoldCap = 999;

        static void WallFactNames(List<(string, string)> names)
        {
            names.Add(("night:let-in:damage", "this night or the last: what the monsters on foot let in (over a fallen piece, or striking the fire) can do in a second, summed, each once"));
            names.Add(("wall:open", "this night or the last: seconds a live rift had a way on foot to the fire that breaks nothing, walled there or not"));
            names.Add(("walls:useless", "wall pieces now that a monster from a rift with an open way can walk up to: they close nothing"));
            names.Add(("walls:road:life", "the weakest live road: the least wall life a monster must break from its rift to the fire (a line with a gap adds 0)"));
            names.Add(("walls:hold:seconds", $"the weakest live road: seconds tonight's whole wave needs to break through it, piece by piece, by its blows on each kind of wall (0: open, {HoldCap:0}: it cannot)"));
            names.Add(("night:towers:lost:price", "this night or the last: what the towers the monsters wrecked cost with their steps, counted as each falls (a plank as the wood it stands in for)"));
        }

        void MeasureWallFacts(List<(string, string, float)> facts)
        {
            var nl = Nights.Count > 0 ? Nights[^1] : null;
            facts.Add(("night:let-in:damage", "", nl?.LetInDamage ?? 0));
            facts.Add(("wall:open", "", nl?.Open ?? 0));
            facts.Add(("walls:useless", "", UselessWalls()));
            var (life, hold) = RoadWalls();
            facts.Add(("walls:road:life", "", life));
            facts.Add(("walls:hold:seconds", "", hold));
            facts.Add(("night:towers:lost:price", "", nl?.TowersLostPrice ?? 0));
        }

        /// <summary>The wall pieces a monster from a live rift with an open way can walk up to.</summary>
        int UselessWalls()
        {
            var all = new HashSet<int>();
            foreach (var r in LiveRoads()) { var (open, walls) = WayInAndWalls(r); if (open) all.UnionWith(walls); }
            return all.Count;
        }

        (float life, float hold) roadWalls; long roadWallsAt = -1;
        /// <summary>The weakest live road by wall life and by seconds against tonight's wave, every 2 s (the pieces' life changes in a fight).</summary>
        (float life, float hold) RoadWalls()
        {
            if (roadWallsAt >= 0 && sim.TickCount - roadWallsAt < 2 * SimTime.TicksPerSecond) return roadWalls;
            roadWallsAt = sim.TickCount;
            var wave = WaveOnWalls(Math.Max(1, St.Clock.Day));
            float life = WeakestRoad(x => x.Hp), hold = WeakestRoad(x => wave[x.Kind] > 0 ? x.Hp / wave[x.Kind] : HoldCap);
            return roadWalls = (life == float.MaxValue ? 0 : life, hold == float.MaxValue ? 0 : Math.Min(HoldCap, hold));
        }

        /// <summary>
        /// The cheapest way from a live rift to the fire, a wall piece (a gate too) costing what `cost` says and every other step nothing; a building,
        /// rock, tree, cliff or water stops the way, as in WayInAndWalls. The least over the live roads: a line with a gap adds nothing, two whole lines
        /// one behind the other add both. float.MaxValue when no road is live or none reaches the fire.
        /// </summary>
        float WeakestRoad(Func<Wall, float> cost)
        {
            var w = sim.World; var g = w.Grid; int wide = g.Width, fire = St.Hearthfire.Id; float best = float.MaxValue;
            foreach (var r in LiveRoads())
            {
                var dist = new float[g.CellCount]; Array.Fill(dist, float.MaxValue);
                var queue = new PriorityQueue<int, float>(); int start = g.CellOf(r.Points[0]); dist[start] = 0; queue.Enqueue(start, 0);
                while (queue.TryDequeue(out int c, out float dc))
                {
                    if (dc > dist[c]) continue;
                    if (dc >= best) break;
                    int cx = c % wide, cy = c / wide;
                    for (int d = 0; d < 4; d++)
                    {
                        int x = cx + (d == 0 ? 1 : d == 1 ? -1 : 0), y = cy + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        if (x < 0 || y < 0 || x >= wide || y >= g.Height) continue;
                        int nc = y * wide + x, wall = g.EdgeWall(c, nc);
                        if (g.CliffBetween(c, nc)) continue;
                        float step = wall != 0 && w.Walls.TryResolve(wall, out int ws) ? cost(w.Walls.items[ws]) : 0;
                        if (g.BlockerAt(nc) == fire) { best = Math.Min(best, dc + step); continue; }
                        if (g.Solid(nc, w.LakesFrozen) || g.BlockerAt(nc) != 0 || dc + step >= dist[nc]) continue;
                        dist[nc] = dc + step; queue.Enqueue(nc, dist[nc]);
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// What a night's whole wave does to a wall piece of each kind in a second, every monster on foot that strikes at once: its blows, its
        /// smash, its charge over its recovery. One number per wall kind.
        /// </summary>
        float[] WaveOnWalls(int night)
        {
            var on = new float[T.Walls.Count];
            var rows = WaveRows(sim, night); sim.ComingWave(night, out int boss);
            if (boss >= 0) rows.Add(new WaveEntry { Enemy = boss, Count = 1 });
            foreach (var row in rows)
            {
                if (row.Enemy < 0) continue;
                var e = T.Enemies[row.Enemy]; if (e.Flies || e.AttacksNothing) continue;
                float n = row.Count * Math.Max(1, row.Groups);
                for (int wk = 0; wk < on.Length; wk++)
                {
                    float blow = WallBlow(e, wk), a = blow * e.AttacksPerSecond;
                    if (e.SmashEverySeconds > 0) a += e.SmashDamage / e.SmashEverySeconds;
                    if (e.ChargeDamage > 0 && e.ChargeRecoverySeconds > 0) a += e.ChargeDamage / e.ChargeRecoverySeconds;
                    on[wk] += n * a;
                }
            }
            return on;
        }

        /// <summary>
        /// One blow of this monster on a wall piece of this kind at strength 1. A copy of the rules' World.WallHit (private there; core was asked on
        /// 26 Nov for a public read to take its place): damage to buildings when the row has it, else damage, times the content's damage knob, the
        /// wall damage scale, the scale for this wall kind and the share for its material. Left out: an arrow's share (ArrowTakes).
        /// </summary>
        float WallBlow(EnemyKind k, int wallKind)
        {
            float hit = (k.DamageToBuildings >= 0 ? k.DamageToBuildings : k.Damage) * k.WallDamageScale;
            if (sim.World.EnemyDamageScale > 0) hit *= sim.World.EnemyDamageScale;
            if (k.WallKindScale != null && wallKind < k.WallKindScale.Length) hit *= k.WallKindScale[wallKind];
            if (k.VsMaterial != null) hit *= k.VsMaterial[T.Walls[wallKind].Material];
            return hit;
        }

        /// <summary>
        /// What a monster can do in a second once inside, the reward draft's line for its kind (reward_draft.py monsters() is the paper copy): its blow
        /// (damage to buildings when larger) times its blows a second, its smash, its breath, its fire arrows, the landing of what it throws.
        /// </summary>
        internal static float InsideDamageASecond(EnemyKind k)
        {
            float a = Math.Max(k.Damage, k.DamageToBuildings) * k.AttacksPerSecond;
            if (k.SmashEverySeconds > 0) a += k.SmashDamage / k.SmashEverySeconds;
            if (k.BreathEverySeconds > 0) a += k.BreathBurnPerSecond * Math.Max(1, k.BreathBurnSeconds) / k.BreathEverySeconds;
            if (k.FireArrowEverySeconds > 0) a += k.FireArrowDamage / k.FireArrowEverySeconds;
            if (k.ThrowsKind >= 0) a += k.ThrowLandDamage * k.AttacksPerSecond;
            return a;
        }

        /// <summary>A monster on foot strikes the fire with a blow (EnemyStruck): let in, once (walking in through an open way counts here).</summary>
        void LetInAtFire(NightLine n, int enemyId)
        {
            if (n.Inside.Contains(enemyId) || !sim.World.Enemies.TryResolve(enemyId, out int s)) return;
            var k = T.Enemies[sim.World.Enemies.kind[s]]; if (k.Flies) return;
            n.Inside.Add(enemyId); n.LetInDamage += InsideDamageASecond(k);
        }

        /// <summary>A tower the monsters wrecked: what it cost with its steps (the rules' Worth), item by item and as one number.</summary>
        void TowerLost(NightLine n, SimEvent e)
        {
            if (!sim.World.Buildings.TryResolve(e.Id, out int s) || !St.IsTower(sim.World.Buildings.items[s])) return;
            var cost = sim.World.Worth(sim.World.Buildings.items[s]);
            for (int i = 0; i < cost.Items.Length; i++)
            {
                string item = T.Items[cost.Items[i]]; int count = (int)Math.Ceiling(cost.Counts[i]);
                n.TowersLost[item] = n.TowersLost.GetValueOrDefault(item) + count;
                n.TowersLostPrice += item == "plank" ? count * sim.World.StandInRate : count;
            }
        }
    }
}
