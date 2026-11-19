using System.Collections.Generic;
using UnityEngine;
using Hollowtide.Bridge;

namespace Hollowtide.World
{
    // 19 Nov (sim rules 51, Yassine: runners heaped against a wall, climbing each other and dropping over the top): PileFormed (Id the
    // wall piece, Pos the spot on it) starts a pile there. Every monster pressing within PileReach of the spot is drawn lifted, the
    // nearest to the wall highest (a heap up to PileTop), with a small scramble; the ones that climb over leap on their own
    // (EnemyLeapt, drawn as before). A pile fades when its wall piece is gone or nobody has pressed on it for a few seconds.
    public sealed partial class WorldGame
    {
        sealed class Pile { public int Wall; public Vector2 At; public float Last; }
        readonly List<Pile> piles = new List<Pile>();
        public int PilesShown => piles.Count;
        public static int PileBodiesLifted;   // bodies drawn lifted on a pile, for checks
        const float PileReach = 2.2f, PileTop = 1.7f, PileForget = 4f;

        void PileEvent(WorldEvent e)
        {
            if (e.Type != 72) return;   // PileFormed
            foreach (var p in piles) if (p.Wall == e.Id) { p.At = new Vector2(e.X, e.Y); p.Last = Time.time; return; }
            piles.Add(new Pile { Wall = e.Id, At = new Vector2(e.X, e.Y), Last = Time.time });
            CrowdRenderer.PileLift = PileLiftAt;   // this run's piles (a new run makes a new world)
        }

        // Each frame: a pile stays while bodies press near it.
        void KeepPiles(RenderSnapshot cur)
        {
            if (piles.Count == 0) return;
            for (int i = piles.Count - 1; i >= 0; i--)
            {
                var p = piles[i];
                bool pressed = false;
                for (int s = 0; s < cur.Enemies.High && !pressed; s++)
                    if (cur.Enemies.Alive[s] && (new Vector2(cur.Enemies.X[s], cur.Enemies.Y[s]) - p.At).sqrMagnitude < PileReach * PileReach) pressed = true;
                if (pressed) p.Last = Time.time;
                if (Time.time - p.Last > PileForget) piles.RemoveAt(i);
            }
        }

        float PileLiftAt(int slot, float x, float y)
        {
            float best = 0f;
            foreach (var p in piles)
            {
                float d = Vector2.Distance(new Vector2(x, y), p.At);
                if (d >= PileReach) continue;
                float k = 1f - d / PileReach;                          // 1 at the wall, 0 at the heap's edge
                float scramble = 0.12f * Mathf.Sin(Time.time * 9f + slot * 1.7f);   // climbing over each other
                best = Mathf.Max(best, PileTop * k * k + Mathf.Max(0f, scramble * k));
            }
            if (best > 0.05f) PileBodiesLifted++;
            return best;
        }
    }
}
