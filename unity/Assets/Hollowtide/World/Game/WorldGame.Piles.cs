using System.Collections.Generic;
using UnityEngine;
using Hollowtide.Bridge;

namespace Hollowtide.World
{
    // 19 Nov (sim rules 51, Yassine: "they smash each other on the wall and then climb each other"): PileFormed (Id the wall piece, Pos
    // the spot on it) starts a pile there. The sim keeps the pressing runners in a file; drawn, they make a MOUND against the wall's
    // face: spread several wide along the wall, pushed against it, the low ones crushed (leaning or lying, tipped toward the wall),
    // the high ones on their backs leaning in, the nearest at the wall's top, all scrambling; dust kicks up at its foot. The ones that
    // climb over leap on their own (EnemyLeapt, as before). A pile fades when nobody has pressed on it for a few seconds.
    public sealed partial class WorldGame
    {
        sealed class Pile { public int Wall; public Vector2 At, Along = Vector2.right, Out = Vector2.up; public float Last, NextDust; }
        readonly List<Pile> piles = new List<Pile>();
        public int PilesShown => piles.Count;
        public static int PileBodiesLifted;   // bodies drawn lifted on a pile, for checks
        public static float PileHighest;      // the highest body drawn on a pile, metres above the ground (checks)
        const float PileReach = 5.5f, PileTop = 2.3f, PileForget = 4f, PileSpread = 2.6f;   // 00:57 run: the queue past 2.8 m still read as a file

        void PileEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type != 72) return;   // PileFormed
            Pile p = null;
            foreach (var q in piles) if (q.Wall == e.Id) p = q;
            if (p == null) { p = new Pile { Wall = e.Id }; piles.Add(p); }
            p.At = new Vector2(e.X, e.Y); p.Last = Time.time;
            // The wall's line, and the side the pile is on (where its first climber stands).
            for (int i = 0; i < cur.WallCount; i++)
                if (cur.WallId[i] == e.Id)
                {
                    var a = new Vector2(cur.WallFromX[i], cur.WallFromY[i]); var b = new Vector2(cur.WallToX[i], cur.WallToY[i]);
                    if ((b - a).sqrMagnitude > 1e-4f) p.Along = (b - a).normalized;
                    p.Out = new Vector2(-p.Along.y, p.Along.x);
                    int s = SimIds.IsEnemy(e.Other) ? SimIds.Slot(e.Other) : -1;
                    if (s >= 0 && s < cur.Enemies.High && Vector2.Dot(new Vector2(cur.Enemies.X[s], cur.Enemies.Y[s]) - p.At, p.Out) < 0f) p.Out = -p.Out;
                    break;
                }
            CrowdRenderer.PileShape = PileShapeAt;   // this run's piles (a new run makes a new world)
        }

        // Each frame: a pile stays while bodies press near it, and kicks up dust at its foot.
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
                if (Time.time - p.Last > PileForget) { piles.RemoveAt(i); continue; }
                if (pressed && Time.time >= p.NextDust && FogRenderer.Revealed(cur, p.At.x, p.At.y))
                {
                    p.NextDust = Time.time + 0.35f;
                    var foot = p.At + p.Out * 0.9f + p.Along * Random.Range(-PileSpread, PileSpread);
                    marks.Spawn(GroundMarks.Kind.DustRing, WorldKit.ToWorld(foot.x, foot.y, 0.05f), 0.5f, 1.6f, 0.7f, 0.5f, 0.4f);
                }
            }
        }

        static float Hash01(int n) { unchecked { uint h = (uint)n * 2654435761u; h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; } }

        // Where a body pressing on a pile is drawn instead of its sim spot (offset in metres) and how it is tipped. False: not on a pile.
        bool PileShapeAt(int slot, float x, float y, out Vector3 offset, out Quaternion tilt)
        {
            offset = Vector3.zero; tilt = Quaternion.identity;
            foreach (var p in piles)
            {
                var rel = new Vector2(x, y) - p.At;
                float outward = Vector2.Dot(rel, p.Out), along = Vector2.Dot(rel, p.Along);
                if (outward < -0.3f || outward > PileReach || Mathf.Abs(along) > PileReach) continue;
                float k = 1f - Mathf.Clamp01(outward / PileReach);   // 1 at the wall face, 0 at the mound's foot
                float h1 = Hash01(slot), h2 = Hash01(slot * 7 + 3);
                // Several wide along the wall, wider low down; pressed against the face up high.
                float side = (h1 * 2f - 1f) * PileSpread * (0.55f + 0.45f * (1f - k)) - along * 0.5f;
                float press = -outward * 0.45f * k;   // the queue drawn squeezed toward the wall
                float scramble = Mathf.Sin(Time.time * 10f + slot * 1.9f);
                float height = PileTop * Mathf.Pow(k, 1.8f) + 0.1f * k * Mathf.Max(0f, scramble);
                var dir2 = p.Along * side + p.Out * press;
                offset = new Vector3(dir2.x, height, dir2.y);
                // Tipped toward the wall: the crushed ones low in the mound lean hard or lie, the climbers on top lean in.
                var axis = new Vector3(p.Along.x, 0f, p.Along.y);
                var toward = new Vector3(-p.Out.x, 0f, -p.Out.y);
                float lean = k < 0.6f && h2 < 0.55f ? Mathf.Lerp(40f, 80f, h2 / 0.55f) * (0.4f + k) : 20f + 15f * k;
                lean += 8f * scramble;
                tilt = Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, toward).sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, toward) : axis)
                     * Quaternion.AngleAxis((h1 - 0.5f) * 30f, toward);
                if (height > 0.05f) PileBodiesLifted++;
                if (height > PileHighest) PileHighest = height;
                return true;
            }
            return false;
        }
    }
}
