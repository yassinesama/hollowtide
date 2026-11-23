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

        // How much a flyer at pos, facing that way, rises this frame: its anchor AboveRock over the drawn rock under it and LookAhead
        // ahead, and (21 Nov, the sinking scene: a bat's wing 1.34 m into a raised ground's cliff face, a kite 0.39 m into the ground)
        // its lowest drawn point GroundRoom over the ground and rock under its whole spread, here and ahead. below and across are the
        // body's reach around the anchor as drawn (Reach): how far its lowest part hangs under it and how far its parts spread.
        public const float GroundRoom = 0.1f;
        public static float FlightLift(int slot, Vector3 pos, Quaternion facing, float below = 0f, float across = 0f)
        {
            if (slot < 0 || slot >= lift.Length) return 0f;
            var ahead = facing * Vector3.forward * LookAhead;
            float top = RockTop != null ? Mathf.Max(RockTop(pos.x, pos.z), RockTop(pos.x + ahead.x, pos.z + ahead.z)) : 0f;
            float floor = Mathf.Max(Spread(pos.x, pos.z, across), Spread(pos.x + ahead.x, pos.z + ahead.z, across));
            float want = Mathf.Max(0f, Mathf.Max(top + AboveRock - pos.y, floor + GroundRoom - (pos.y - below)));
            bool fresh = liftFrame[slot] < Time.frameCount - 1;   // not drawn last frame: no easing from 0
            lift[slot] = fresh ? want : Mathf.Lerp(lift[slot], want, 1f - Mathf.Exp(-(want > lift[slot] ? 12f : 3f) * Time.deltaTime));
            // Eased, but never under: at least the bare clearance on every frame, the room above it eased in (22 Nov, the sinking scene:
            // a bat over a rise, still easing up on a long frame, 5 cm in the ground).
            lift[slot] = Mathf.Max(lift[slot], want - GroundRoom);
            liftFrame[slot] = Time.frameCount;
            if (lift[slot] > MostRockLift) MostRockLift = lift[slot];
            if (top > 0f && pos.y + lift[slot] < top) FramesInRock++;
            return lift[slot];
        }
        // A walker drawn at the foot of raised ground: moved back from it until no part of its reach is inside it (22 Nov, the sinking
        // scene: a runner by the gate stood on the low ground with a part 0.5 m out 2.8 m inside the raised cell beside it). Sixteen
        // ways round at its reach; where one meets ground more than StepUp above its feet and that ground is a step's side (it rises
        // more than StepUp within 5 cm; a ramp does not), the edge is found along that way and the body moves back by what lies past it. Two rounds, for a corner. pos: its feet.
        public const float StepUp = 0.3f;
        public static Vector3 OffSteps(Vector3 pos, float across)
        {
            if (across <= 0.01f) return pos;
            for (int round = 0; round < 2; round++)
            {
                Vector3 back = Vector3.zero; float most = 0f;
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    bool High(float r) => GroundUnder(pos.x + dir.x * r, pos.z + dir.z * r) > pos.y + StepUp;
                    if (!High(across)) continue;
                    float lo = 0f, hi = across;
                    for (int i = 0; i < 6; i++) { float mid = (lo + hi) * 0.5f; if (High(mid)) hi = mid; else lo = mid; }
                    // A step's side, not a ramp: the ground rises more than StepUp within 5 cm there.
                    float before = GroundUnder(pos.x + dir.x * Mathf.Max(0f, hi - 0.05f), pos.z + dir.z * Mathf.Max(0f, hi - 0.05f));
                    if (GroundUnder(pos.x + dir.x * hi, pos.z + dir.z * hi) - before < StepUp) continue;
                    float past = across - hi;
                    if (past > most) { most = past; back = -dir * past; }
                }
                if (most <= 0.005f) break;
                pos += back;
            }
            return pos;
        }

        // The highest ground or rock under a round spread: its middle, sixteen points on its rim and eight halfway out (22 Nov, the sinking
        // scene: with eight on the rim alone, a raised cell's corner fell between two of them, a bat's wing 15 cm into a 3 m step).
        static float Spread(float x, float z, float across)
        {
            float g = GroundUnder(x, z);
            if (across <= 0f) return g;
            for (int k = 0; k < 16; k++) { float a = k * Mathf.PI / 8f; g = Mathf.Max(g, GroundUnder(x + Mathf.Cos(a) * across, z + Mathf.Sin(a) * across)); }
            for (int k = 0; k < 8; k++) { float a = (k + 0.5f) * Mathf.PI / 4f; g = Mathf.Max(g, GroundUnder(x + Mathf.Cos(a) * across * 0.5f, z + Mathf.Sin(a) * across * 0.5f)); }
            return g;
        }

        // 21 Nov (the sinking scene: dead drakeling 0.98 m, bat 0.63 m, kite 0.35 m under the ground): a body laid with its anchor on
        // the ground still reaches under it where its parts hang below the anchor or tip over in the fall. Every drawer lifts a lying
        // body by this, measured on its drawn points (a mesh it cannot read: its box's corners): how far the lowest one is under the
        // ground beneath that point; 0 when none is.
        public static float UnderGround(Transform root)
        {
            return UnderGroundOf(root);
        }
        /// <summary>A flyer placed and posed for this frame, lifted by its lowest drawn point when that is under the ground. FlightLift reads
        /// the parts as drawn the frame before, so a wing beat since can reach a raised cell's edge (22 Nov, sinking: a posed bat's wing
        /// 0.14 m into a 3 m step); the crowd's flyers get the same from their frame's mesh. Returns the lift.</summary>
        public static float LiftOverGround(Transform root)
        {
            float up = UnderGroundOf(root);
            if (up > 0f) root.position += Vector3.up * up;
            return up;
        }
        static float UnderGroundOf(Transform root)
        {
            if (root == null) return 0f;
            ownParts.Clear(); ownBaked = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null)
                {
                    if (ownBaked == ownBakes.Count) ownBakes.Add(new Mesh { name = "lying body bake" });
                    var m = ownBakes[ownBaked++];
                    ownParts.Add((m, BakeDrawn(sk, m)));
                }
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) ownParts.Add((mf.sharedMesh, r.transform.localToWorldMatrix));
            }
            float worst = 0f;
            foreach (var (mesh, place) in ownParts) worst = Mathf.Max(worst, UnderGround(mesh, place));
            return worst;
        }
        public static float UnderGround(Mesh mesh, Matrix4x4 place)
        {
            if (mesh == null) return 0f;
            float worst = 0f;
            if (mesh.isReadable) { mesh.GetVertices(groundPoints); foreach (var v in groundPoints) worst = Mathf.Max(worst, Below(place.MultiplyPoint3x4(v))); }
            else foreach (var c in Corners(mesh.bounds)) worst = Mathf.Max(worst, Below(place.MultiplyPoint3x4(c)));
            return worst;
        }
        static float Below(Vector3 w) => Ground.At(w.x, w.z) - w.y;
        static readonly List<(Mesh mesh, Matrix4x4 place)> ownParts = new List<(Mesh, Matrix4x4)>();
        static readonly List<Mesh> ownBakes = new List<Mesh>();
        static int ownBaked;
        static readonly List<Vector3> groundPoints = new List<Vector3>();

        /// <summary>A drawn body's reach around its anchor, from its renderers as drawn last frame: how far its lowest part hangs
        /// under the anchor and how far its parts spread across from it.</summary>
        public static (float below, float across) Reach(Transform root)
        {
            if (root == null) return (0f, 0f);
            root.GetComponentsInChildren(false, reachParts);
            bool any = false; Bounds b = default;
            foreach (var r in reachParts)
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
            }
            if (!any) return (0f, 0f);
            var p = root.position;
            return (p.y - b.min.y, Mathf.Max(Mathf.Max(p.x - b.min.x, b.max.x - p.x), Mathf.Max(p.z - b.min.z, b.max.z - p.z)));
        }
        static readonly List<Renderer> reachParts = new List<Renderer>();
        /// <summary>The same from a mesh drawn at its anchor with that size (the crowd), turned any way about the vertical.</summary>
        public static (float below, float across) Reach(Bounds mesh, Vector3 size)
        {
            float x = Mathf.Max(Mathf.Abs(mesh.min.x), Mathf.Abs(mesh.max.x)) * size.x, z = Mathf.Max(Mathf.Abs(mesh.min.z), Mathf.Abs(mesh.max.z)) * size.z;
            return (-mesh.min.y * size.y, Mathf.Sqrt(x * x + z * z));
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

        sealed class Left { public GameObject Root; public float Born, Dawn = -1f, FromY, Raise; public bool Laid; public Vector3 Scale; public Quaternion Turn; }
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
                // Lifted by its lowest drawn point (UnderGround), measured while it tips and flattens, then kept as it lies.
                if (!l.Laid) { l.Root.transform.position = p + Vector3.up * sink; l.Raise = UnderGround(l.Root.transform); l.Laid = flat >= 1f; }
                p.y += l.Raise;
                l.Root.transform.position = p;
                if (since > FallSeconds + 0.1f && sink == 0f) Rested(p.y - l.Raise, p.x, p.z);   // its anchor's fall, before the lift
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
            into.Clear(); baked = 0; PartNames.Clear();
            if (shown.TryGetValue(slot, out var posed) && posed != null && posed.activeInHierarchy) { RendererParts(posed.transform, into); return; }
            foreach (var s in partSources) if (s(slot, into)) return;
        }

        /// <summary>One model's parts as drawn, on their own (the baked meshes reused from the start, like EnemyParts).</summary>
        public static void PartsOf(Transform root, List<(Mesh mesh, Matrix4x4 place)> into) { into.Clear(); baked = 0; RendererParts(root, into); }
        /// <summary>A living body's parts for the sinking check, from its model's root; false when it has none (dead, gone or not made).</summary>
        public static bool LiveParts(Transform root, List<(Mesh mesh, Matrix4x4 place)> into)
        {
            if (root == null) return false;
            RendererParts(root, into);
            return true;
        }
        /// <summary>Every renderer under a model as drawn: a plain mesh with its world placing, a skinned one baked as posed now.</summary>
        /// <summary>The renderer name of each part EnemyParts last gave, in its order (the sinking scene names the part that dips).</summary>
        public static readonly List<string> PartNames = new List<string>();
        public static void RendererParts(Transform root, List<(Mesh mesh, Matrix4x4 place)> into)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null)
                {
                    if (baked == bakes.Count) bakes.Add(new Mesh { name = "sinking check bake" });
                    var m = bakes[baked++];
                    into.Add((m, BakeDrawn(sk, m))); PartNames.Add(r.name);
                }
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) { into.Add((mf.sharedMesh, r.transform.localToWorldMatrix)); PartNames.Add(r.name); }
            }
        }
        static readonly List<Mesh> bakes = new List<Mesh>();
        /// <summary>A skinned body's drawn mesh as posed now, baked into into, and the placing that puts its points in the world, his
        /// scale included. The one way to read a drawn skinned body back (22 Nov, art: BakeMesh(m, true) gives points in the
        /// renderer's own units before its scale, and the readers placed them without it: the hero, at 0.742, read 1.348 too big).</summary>
        public static Matrix4x4 BakeDrawn(SkinnedMeshRenderer sk, Mesh into)
        {
            sk.BakeMesh(into, true);
            return sk.transform.localToWorldMatrix;
        }   // reused each call: a baked mesh stays good until the next call
        static int baked;
        static readonly List<(Mesh mesh, Matrix4x4 place)> parts = new List<(Mesh, Matrix4x4)>();

        public static void Dawn() { float t = Time.time; foreach (var l in left) if (l.Dawn < 0f) l.Dawn = t; }

        public static void Clear() { foreach (var l in left) if (l.Root != null) Object.Destroy(l.Root); left.Clear(); shown.Clear(); diedAt.Clear(); }
    }
}
