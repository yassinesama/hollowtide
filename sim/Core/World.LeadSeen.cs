using System;

namespace Hollowtide.Core
{
    // 19 Nov night, rules 91 (him, on the Range: "it seems to aim at where the monster wants to go but if he is blocked by a wall, it seems to be
    // wrong"): a shot that leads aims from what its target is really doing, its velocity over the last moments (none when it stands at a wall,
    // strikes, waits or is held), and the aim never passes a wall, a gate or a cliff it cannot cross on foot, nor its lane's end.
    public sealed partial class World
    {
        /// <summary>Per enemy slot: its smoothed velocity, where it stood last tick, and the id it was measured for (a slot is reused).</summary>
        [SaveAdded(26)] float[] velX, velY, lastX, lastY;
        [SaveAdded(26)] int[] velOf, velTicks;

        const float VelKeep = 0.7f;   // the share of the old velocity kept each tick: about the last third of a second counts

        void TrackVelocities()
        {
            var e = Enemies;
            int n = e.Capacity;
            if (velX == null || velX.Length < n) { velX = new float[n]; velY = new float[n]; lastX = new float[n]; lastY = new float[n]; velOf = new int[n]; velTicks = new int[n]; }
            float inv = 1f / SimTime.Dt;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) { velOf[s] = 0; continue; }
                int id = e.IdOf(s);
                if (velOf[s] != id) { velOf[s] = id; velX[s] = 0; velY[s] = 0; lastX[s] = e.x[s]; lastY[s] = e.y[s]; velTicks[s] = 0; continue; }
                if (velTicks[s] < SeenTicks) velTicks[s]++;
                float vx = (e.x[s] - lastX[s]) * inv, vy = (e.y[s] - lastY[s]) * inv;
                velX[s] = velX[s] * VelKeep + vx * (1f - VelKeep);
                velY[s] = velY[s] * VelKeep + vy * (1f - VelKeep);
                lastX[s] = e.x[s]; lastY[s] = e.y[s];
            }
        }

        /// <summary>Ticks of watching before its seen velocity is trusted; before that the old guess along its road.</summary>
        const int SeenTicks = 6;

        Vec2 LeadSeen(int s, Vec2 from, float speed)
        {
            var e = Enemies;
            var now = new Vec2(e.x[s], e.y[s]);
            if (speed <= 0) return now;
            if (velX == null || s >= velX.Length || velOf[s] != e.IdOf(s) || velTicks[s] < SeenTicks) return LeadByRoad(s, from, speed);   // just come: not yet seen moving
            var v = new Vec2(velX[s], velY[s]);
            if (v.LengthSq < 0.2f * 0.2f) return now;   // it stands (at a wall, striking, waiting): aim where it is
            var at = now;
            for (int pass = 0; pass < 8; pass++)
                at = now + v * (Vec2.Dist(from, at) / speed);
            var k = Tables.Enemies[e.kind[s]];
            int lane = LaneOf(e.IdOf(s));
            if (lane >= 0)
            {
                var ln = lanes[lane];
                var dir = (ln.To - ln.From).Normalized;
                float left = (ln.To.x - now.x) * dir.x + (ln.To.y - now.y) * dir.y, ahead = (at.x - now.x) * dir.x + (at.y - now.y) * dir.y;
                if (ahead > left && ahead > 0) at = now + (at - now) * Math.Max(0f, left / ahead);
            }
            return k.Flies || Aloft(s) ? at : StopAtBars(now, at);
        }

        /// <summary>The point on the way from a to b just before the first wall, gate or cliff edge a walker cannot cross; b when none.</summary>
        Vec2 StopAtBars(Vec2 a, Vec2 b)
        {
            float d = Vec2.Dist(a, b);
            if (d < 1e-3f) return b;
            int steps = Math.Max(1, (int)Math.Ceiling(d / (Grid.CellSize * 0.25f)));
            int cell = Grid.CellOf(a);
            var last = a;
            for (int i = 1; i <= steps; i++)
            {
                var p = a + (b - a) * ((float)i / steps);
                int c = Grid.CellOf(p);
                if (c < 0) return last;
                if (c != cell)
                {
                    if (cell >= 0 && (Grid.EdgeWall(cell, c) != 0 || Grid.CliffBetween(cell, c))) return last;
                    cell = c;
                }
                last = p;
            }
            return b;
        }
    }
}
