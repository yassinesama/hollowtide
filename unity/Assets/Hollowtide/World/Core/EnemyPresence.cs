using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (Yassine: "why did the new bat not follow the previous bat path and avoid entering mountains? why are we rebuilding the same
    // things over and over?"): what every enemy body gets, whatever draws it. The crowd (instanced bodies) and the posed models (bat,
    // drakeling, bone giant, ram carrier, catapult, clogger) only supply the mesh and the pose; these come from here:
    // - FlightLift: a flyer rises over the drawn rock under it and 6 m ahead (eased up fast, down slowly), the same for every flyer.
    // - Show: a posed body's root for this frame, so the click pick, the bar and the selection circle find it (one BodyPicks provider).
    // - Release: a posed body that died is left lying (flattened) until dawn, like the crowd's bodies, under the same cap; one that left
    //   the map without dying goes at once.
    // - Dawn: the left bodies sink out over the same 1.5 s as the crowd's.
    public static class EnemyPresence
    {
        public static System.Func<float, float, float> RockTop;   // WorldGame.RockTopAt

        // 19 Nov (Yassine: "When the bats die, they don't die on the floor but in the air, correct that"): every dead flyer falls to the
        // drawn ground under it (the rock top over a ridge) in FallSeconds, tumbling, then lies there. One rule for every drawer.
        public const float FallSeconds = 0.5f;
        public static float GroundUnder(float x, float z) => Mathf.Max(Ground.At(x, z), RockTop != null ? RockTop(x, z) : 0f);
        public static float FallK(float since) { float k = Mathf.Clamp01(since / FallSeconds); return k * k; }   // falling faster as it goes
        public static float WorstRestGap;   // checks: the furthest a fallen body lay from the ground under it (after its fall)
        public static void Rested(float bodyY, float x, float z) { float g = bodyY - GroundUnder(x, z); if (Mathf.Abs(g) > Mathf.Abs(WorstRestGap)) WorstRestGap = g; }
        public const float AboveRock = 1.2f, LookAhead = 6f;
        static readonly float[] lift = new float[8192];
        static readonly int[] liftFrame = new int[8192];
        public static float MostRockLift; public static int FramesInRock;   // checks

        // How much a flyer at pos, facing that way, rises over the drawn rock this frame.
        public static float FlightLift(int slot, Vector3 pos, Quaternion facing)
        {
            if (RockTop == null || slot < 0 || slot >= lift.Length) return 0f;
            var ahead = facing * Vector3.forward * LookAhead;
            float top = Mathf.Max(RockTop(pos.x, pos.z), RockTop(pos.x + ahead.x, pos.z + ahead.z));
            float want = Mathf.Max(0f, top + AboveRock - pos.y);
            bool fresh = liftFrame[slot] < Time.frameCount - 1;   // not drawn last frame: no easing from 0
            lift[slot] = fresh ? want : Mathf.Lerp(lift[slot], want, 1f - Mathf.Exp(-(want > lift[slot] ? 12f : 3f) * Time.deltaTime));
            liftFrame[slot] = Time.frameCount;
            if (lift[slot] > MostRockLift) MostRockLift = lift[slot];
            if (top > 0f && pos.y + lift[slot] < top) FramesInRock++;
            return lift[slot];
        }

        // The posed bodies shown this frame, by enemy slot, for the one click pick.
        static readonly Dictionary<int, GameObject> shown = new Dictionary<int, GameObject>();
        static System.Func<int, Bounds?> picks;
        public static void Show(int slot, GameObject root)
        {
            if (picks == null) { picks = s => shown.TryGetValue(s, out var r) && r != null && r.activeInHierarchy ? Hollowtide.Bridge.BodyPicks.Of(r.transform) : (Bounds?)null; Hollowtide.Bridge.BodyPicks.Enemy.Add(picks); }
            shown[slot] = root;
        }

        // Deaths seen this frame (WorldGame's Died events), so a body that goes from the snapshot is left lying, not removed.
        static readonly Dictionary<int, float> diedAt = new Dictionary<int, float>();
        public static void Died(int slot) => diedAt[slot] = Time.time;

        sealed class Left { public GameObject Root; public float Born, Dawn = -1f, FromY; public Vector3 Scale; public Quaternion Turn; }
        static readonly List<Left> left = new List<Left>();
        public static int LeftCount => left.Count;

        // A body gone from the snapshot waits up to half a second for its Died event (13:40 enemykinds: the giant, the ram and the
        // catapult left no body, their drawer saw them gone a frame before the death was read); then it lies, or it goes.
        static readonly List<(int slot, GameObject root, float at)> pending = new List<(int, GameObject, float)>();
        public static void Release(int slot, GameObject root)
        {
            shown.Remove(slot);
            if (root == null) return;
            pending.Add((slot, root, Time.time));
        }
        static void Settle()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var (slot, root, at) = pending[i];
                bool died = diedAt.TryGetValue(slot, out var dAt) && dAt >= at - 3f;
                if (!died && Time.time - at < 0.5f) continue;
                pending.RemoveAt(i);
                if (root == null) continue;
                diedAt.Remove(slot);
                if (!died || !CrowdRenderer.Battlefield) { Object.Destroy(root); continue; }
                if (left.Count >= CrowdRenderer.MaxBodies) { Object.Destroy(left[0].Root); left.RemoveAt(0); }
                left.Add(new Left { Root = root, Born = Time.time, Scale = root.transform.localScale, FromY = root.transform.position.y, Turn = root.transform.rotation });
            }
        }

        // Each frame: a left body settles flat over 0.4 s and, after dawn, sinks out over 1.5 s.
        public static void Keep()
        {
            Settle();
            float t = Time.time;
            for (int i = left.Count - 1; i >= 0; i--)
            {
                var l = left[i];
                if (l.Root == null) { left.RemoveAt(i); continue; }
                float since = t - l.Born, fall = FallK(since);
                float flat = Mathf.Clamp01((since - FallSeconds) / 0.4f);
                float sink = 0f;
                if (l.Dawn > 0f) { float f = (t - l.Dawn) / 1.5f; if (f >= 1f) { Object.Destroy(l.Root); left.RemoveAt(i); continue; } sink = 0.8f * f; }
                var p = l.Root.transform.position;
                float ground = GroundUnder(p.x, p.z);
                // Down to the ground under it, tumbling (a walker starts there and only settles); then flattened where it lies.
                p.y = Mathf.Lerp(Mathf.Max(l.FromY, ground), ground, fall) - sink;
                l.Root.transform.SetPositionAndRotation(p, l.Turn * Quaternion.Euler(70f * fall, 0f, 25f * fall));
                l.Root.transform.localScale = new Vector3(l.Scale.x, l.Scale.y * (1f - 0.75f * flat), l.Scale.z);
                if (since > FallSeconds + 0.1f && sink == 0f) Rested(p.y, p.x, p.z);
                DeadBody(l.Root.name, l.Root.transform, sink > 0f);   // the posed body's root is named after its kind
            }
        }

        // The dead bodies drawn this frame, falling or lying, from every drawer (the crowd, the posed bodies left here, the creatures,
        // the bosses), and every live enemy's drawn parts: read only, for the parade's sinking scene (21 Nov, shift-audit), which
        // measures the real mesh points against the ground. sinking: the body is in its going away, sunk into the ground on purpose
        // (the toon look cannot fade it out), each drawer's own timing; a measure against the ground leaves those out.
        static readonly List<(string kind, Transform root, Mesh mesh, Matrix4x4 place, bool sinking)> deadNow = new List<(string, Transform, Mesh, Matrix4x4, bool)>();
        static int deadFrame = -1;
        static void Dead((string, Transform, Mesh, Matrix4x4, bool) d)
        {
            if (deadFrame != Time.frameCount) { deadNow.Clear(); deadFrame = Time.frameCount; }
            deadNow.Add(d);
        }
        /// <summary>A dead body drawn by its own renderers (a posed, creature or boss model).</summary>
        public static void DeadBody(string kind, Transform root, bool sinking) => Dead((kind, root, null, Matrix4x4.identity, sinking));
        /// <summary>A dead body drawn instanced: its frame mesh and its placing (the crowd).</summary>
        public static void DeadBody(string kind, Matrix4x4 place, Mesh mesh, bool sinking) => Dead((kind, null, mesh, place, sinking));

        /// <summary>The dead bodies drawn this frame (or the last one, when asked before the drawers ran), each mesh as drawn with its
        /// placing: one entry per renderer of a model (a skinned one baked as posed now). Empty when none.</summary>
        public static void DeadBodies(List<(string kind, Mesh mesh, Matrix4x4 place)> into, bool leaveOutSinking = false)
        {
            into.Clear(); baked = 0;
            if (Time.frameCount - deadFrame > 1) return;
            foreach (var d in deadNow)
            {
                if (leaveOutSinking && d.sinking) continue;
                if (d.mesh != null) { into.Add((d.kind, d.mesh, d.place)); continue; }
                if (d.root == null) continue;
                parts.Clear(); RendererParts(d.root, parts);
                foreach (var p in parts) into.Add((d.kind, p.mesh, p.place));
            }
        }
        /// <summary>The same bodies as world boxes (the first form of the hook).</summary>
        public static void DeadBodies(List<(string kind, Bounds box)> into, bool leaveOutSinking = false)
        {
            into.Clear();
            if (Time.frameCount - deadFrame > 1) return;
            foreach (var d in deadNow)
            {
                if (leaveOutSinking && d.sinking) continue;
                if (d.mesh != null) into.Add((d.kind, GeometryUtility.CalculateBounds(Corners(d.mesh.bounds), d.place)));
                else if (d.root != null) into.Add((d.kind, WorldKit.Bounds(d.root)));
            }
        }
        static readonly Vector3[] corners = new Vector3[8];   // reused: up to 300 bodies a frame
        static Vector3[] Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++) corners[i] = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            return corners;
        }

        // Each drawer of live enemies says how to find one enemy's drawn parts (the crowd's frame mesh, a model's renderers).
        static readonly List<System.Func<int, List<(Mesh mesh, Matrix4x4 place)>, bool>> partSources = new List<System.Func<int, List<(Mesh, Matrix4x4)>, bool>>();
        public static void PartsFrom(System.Func<int, List<(Mesh mesh, Matrix4x4 place)>, bool> source) { if (!partSources.Contains(source)) partSources.Add(source); }
        public static void NoPartsFrom(System.Func<int, List<(Mesh mesh, Matrix4x4 place)>, bool> source) => partSources.Remove(source);
        /// <summary>A live enemy's mesh parts as drawn this frame, by its slot, from whichever drawer draws it; empty when none does.</summary>
        public static void EnemyParts(int slot, List<(Mesh mesh, Matrix4x4 place)> into)
        {
            into.Clear(); baked = 0;
            if (shown.TryGetValue(slot, out var posed) && posed != null && posed.activeInHierarchy) { RendererParts(posed.transform, into); return; }
            foreach (var s in partSources) if (s(slot, into)) return;
        }

        /// <summary>Every renderer under a model as drawn: a plain mesh with its world placing, a skinned one baked as posed now.</summary>
        public static void RendererParts(Transform root, List<(Mesh mesh, Matrix4x4 place)> into)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null)
                {
                    if (baked == bakes.Count) bakes.Add(new Mesh { name = "sinking check bake" });
                    var m = bakes[baked++];
                    sk.BakeMesh(m, true);
                    into.Add((m, Matrix4x4.TRS(sk.transform.position, sk.transform.rotation, Vector3.one)));
                }
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) into.Add((mf.sharedMesh, r.transform.localToWorldMatrix));
            }
        }
        static readonly List<Mesh> bakes = new List<Mesh>();   // reused each call: a baked mesh stays good until the next call
        static int baked;
        static readonly List<(Mesh mesh, Matrix4x4 place)> parts = new List<(Mesh, Matrix4x4)>();

        public static void Dawn() { float t = Time.time; foreach (var l in left) if (l.Dawn < 0f) l.Dawn = t; }

        public static void Clear() { foreach (var l in left) if (l.Root != null) Object.Destroy(l.Root); left.Clear(); shown.Clear(); diedAt.Clear(); }
    }
}
