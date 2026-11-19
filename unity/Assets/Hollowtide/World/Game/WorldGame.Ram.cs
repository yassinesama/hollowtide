using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (feel 3373f910, Yassine's verdict: ONE enemy drawn as TWO brutes carrying a ram): the ram carrier from feel's pose table.
    // Walking: the 8 walk poses over 1.5 s, paced by the ground it really covers. A blow: AttackWindup (Other its length in ticks)
    // plays step back, ram back and run in over the wind up (0.35, 0.35, 0.30 of it, squeezed evenly when shorter); EnemyStruck lands
    // the head (with a spark on the ram's iron face) and the recoil follows (0.3 s), then back to rest (0.4 s). While it hits a wall
    // the pair is drawn pulled back along its facing so the head just meets the wall face (the sim stops it with its middle about
    // 1.3 m from the wall, and the head is 2.6 m ahead at contact).
    public sealed partial class WorldGame
    {
        const string RamKind = "ram_carrier";
        const float RamWalkPeriod = 1.5f, RamHeadAhead = 2.6f, RamWallHalf = 0.25f;
        PosedLook ramLook; int ramKind = -2;
        Material ramBody, ramGlow;
        sealed class Ram
        {
            public PosedLook.Body Body; public float WalkPhase; public Vector2 Last; public bool Seen;
            public float WindAt = -1f, WindLen, StruckAt = -1f; public Vector2 Target; public bool AtWall;
            public float Pull;   // metres drawn back along its facing, eased
            public Vector2 WallA, WallB;   // the wall piece it hits
        }
        readonly Dictionary<int, Ram> rams = new Dictionary<int, Ram>();
        public int RamsDrawn => rams.Count;
        public static int RamBlowsLanded;   // head_lands played on EnemyStruck (checks)
        public static float RamFaceGap = 99f;   // metres between the iron face and the wall face at the last contact (checks)
        static readonly string[] RamWalk = { "walk_0.000", "walk_0.188", "walk_0.375", "walk_0.562", "walk_0.750", "walk_0.938", "walk_1.125", "walk_1.312" };

        // The kind index, the look and the crowd told to leave it alone; once a run, when the kind exists.
        bool RamReady()
        {
            if (ramKind == -2)
            {
                ramKind = -1;
                var names = runner.Sim.EnemyNames;
                for (int i = 0; i < names.Count; i++) if (names[i] == RamKind) ramKind = i;
                if (ramKind >= 0)
                {
                    ramLook = PosedLook.Load(RamKind);
                    if (ramLook == null) ramKind = -1;
                    else
                    {
                        ramBody = CreatureLook.FlippedPalette();   // feel's new kit: v as glTF stores it (CreatureLook.FlipVFiles)
                        ramGlow = WorldKit.Toon(new Color(1f, 0.5f, 0.3f), null, 0f, new Color(1.4f, 0.5f, 0.2f));
                        if (crowd != null) { crowd.SkipKinds ??= new HashSet<int>(); crowd.SkipKinds.Add(ramKind); }
                    }
                }
            }
            return ramKind >= 0;
        }

        void RamEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (!RamReady() || !SimIds.IsEnemy(e.Id)) return;
            int s = SimIds.Slot(e.Id);
            if (s < 0 || s >= cur.Enemies.High || cur.Enemies.Kind[s] != ramKind || !rams.TryGetValue(s, out var r)) return;
            if (e.Type == EventTypes.AttackWindup)
            {
                r.WindAt = Time.time; r.WindLen = Mathf.Max(0.2f, e.Other / 20f); r.StruckAt = -1f;
                r.Target = new Vector2(e.X, e.Y);
                // At a wall when its target lies on a wall or gate piece; the face is measured to that piece's line (00:57 run: the
                // head stopped short, its target was matched to piece middles only).
                r.AtWall = false; r.WallA = r.WallB = Vector2.zero;
                for (int i = 0; i < cur.WallCount; i++)
                {
                    var wa = new Vector2(cur.WallFromX[i], cur.WallFromY[i]); var wb = new Vector2(cur.WallToX[i], cur.WallToY[i]);
                    if (DistToSegment(r.Target, wa, wb) < 0.9f) { r.AtWall = true; r.WallA = wa; r.WallB = wb; break; }
                }
            }
            else if (e.Type == Hollowtide.Core.CoreEvents.EnemyStruck)
            {
                r.StruckAt = Time.time; RamBlowsLanded++;
                var ramPart = ramLook.Part(r.Body, "ram_carrier_ram");
                // For checks: how far the iron face is from the wall's line at contact (0 is touching).
                if (ramPart != null && r.AtWall)
                {
                    var faceW = ramPart.TransformPoint(new Vector3(0f, 0f, 2.11f));
                    var faceSim = new Vector2(faceW.x, faceW.z);
                    RamFaceGap = DistToSegment(faceSim, r.WallA, r.WallB) - RamWallHalf;
                    Debug.Log($"ram: head lands {RamFaceGap:F2} m from the wall face (pulled back {r.Pull:F2} m, at wall {r.AtWall})");
                }
                if (ramPart != null && FogRenderer.Revealed(cur, e.X, e.Y))
                {
                    var face = ramPart.TransformPoint(new Vector3(0f, 0f, 2.11f));
                    marks.Spawn(GroundMarks.Kind.Spark, face, 0.8f, 1f, 0.85f, 0.5f, 0.25f);
                    rig?.Shake(0.12f, 0.25f);
                }
            }
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float l = ab.sqrMagnitude;
            float t = l < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
            return Vector2.Distance(p, a + ab * t);
        }

        IEnumerable<Vector2> WallPositions(RenderSnapshot cur)
        {
            for (int i = 0; i < cur.WallCount; i++) yield return new Vector2((cur.WallFromX[i] + cur.WallToX[i]) * 0.5f, (cur.WallFromY[i] + cur.WallToY[i]) * 0.5f);
        }

        void ShowRams(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            if (!RamReady()) return;
            foreach (var r in rams.Values) r.Seen = false;
            var en = cur.Enemies;
            for (int s = 0; s < en.High; s++)
            {
                if (!en.Alive[s] || en.Kind[s] != ramKind) continue;
                if (!rams.TryGetValue(s, out var r))
                {
                    r = new Ram { Body = ramLook.Make(transform, ramBody, ramGlow), Last = new Vector2(en.X[s], en.Y[s]) };
                    rams[s] = r;
                }
                r.Seen = true;
                float x = en.X[s], y = en.Y[s];
                if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                var facing = WorldKit.Facing(en.Facing[s]);
                var fwd = facing * Vector3.forward;
                // Walking: the cycle paced by the ground covered (1.5 s a cycle at its walking speed of about 1 m/s).
                var now2 = new Vector2(x, y);
                float moved = Vector2.Distance(now2, r.Last); r.Last = now2;
                string a, b; float k;
                float t = Time.time;
                if (r.WindAt >= 0f && (r.StruckAt < 0f || t - r.StruckAt < 0.3f + 0.4f))
                {
                    // The blow, its three wind up steps over the wind up, then the head, the recoil and back to rest.
                    float u = (t - r.WindAt) / r.WindLen;
                    if (r.StruckAt < 0f)
                    {
                        if (u < 0.35f) { a = "blow_rest"; b = "blow_step_back"; k = u / 0.35f; }
                        else if (u < 0.70f) { a = "blow_step_back"; b = "blow_ram_back"; k = (u - 0.35f) / 0.35f; }
                        else { a = "blow_ram_back"; b = "blow_run_in"; k = Mathf.Clamp01((u - 0.70f) / 0.30f); }
                    }
                    else
                    {
                        float v = t - r.StruckAt;
                        if (v < 0.08f) { a = "blow_run_in"; b = "blow_head_lands"; k = v / 0.08f; }
                        else if (v < 0.3f) { a = "blow_head_lands"; b = "blow_recoil"; k = (v - 0.08f) / 0.22f; }
                        else { a = "blow_recoil"; b = "blow_rest"; k = Mathf.Clamp01((v - 0.3f) / 0.4f); }
                    }
                    k = k * k * (3f - 2f * k);
                    // At a wall: drawn back so the head meets the wall face at contact, eased in during the step back.
                    float want = 0f;
                    if (r.AtWall)
                    {
                        float d = Mathf.Max(0f, DistToSegment(now2, r.WallA, r.WallB) - RamWallHalf);
                        want = Mathf.Max(0f, RamHeadAhead - d);
                    }
                    r.Pull = Mathf.MoveTowards(r.Pull, want, Time.deltaTime * (want / Mathf.Max(0.1f, r.WindLen * 0.35f) + 1f));
                }
                else
                {
                    r.WindAt = -1f;
                    r.WalkPhase = (r.WalkPhase + moved / 1.0f / RamWalkPeriod) % 1f;
                    float f = r.WalkPhase * RamWalk.Length;
                    int i0 = Mathf.FloorToInt(f) % RamWalk.Length;
                    a = RamWalk[i0]; b = RamWalk[(i0 + 1) % RamWalk.Length]; k = f - Mathf.Floor(f);
                    r.Pull = Mathf.MoveTowards(r.Pull, 0f, Time.deltaTime * 2f);
                }
                var at = WorldKit.ToWorld(x, y) - fwd * r.Pull;
                r.Body.Root.transform.SetPositionAndRotation(at, facing);
                r.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
                EnemyPresence.Show(s, r.Body.Root);
                ramLook.Pose(r.Body, a, b, k);
            }
            List<int> gone = null;
            foreach (var kv in rams) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { EnemyPresence.Release(s, rams[s].Body.Root); rams.Remove(s); }
        }
    }
}
