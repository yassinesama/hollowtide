using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Draws thousands of movers (enemies, or units) with no Animator: at start each kind's walk,
    // attack and death animations are baked into a few still meshes (a flipbook), then every frame
    // each mover is one instance of the frame that matches its state and the time. Positions are
    // blended between the previous and the current tick, so 20 ticks a second look smooth.
    public sealed class CrowdRenderer : MonoBehaviour
    {
        public const int Frames = 8;
        public const int States = 3;     // 0 walking, 1 attacking, 2 dying (the snapshot's state byte)

        public sealed class KindLook
        {
            public Mesh[] Meshes = new Mesh[States * Frames];
            public float[] FramesPerSecond = new float[States];
            public Material Material;
            public float Scale = 1f, Lift;
        }

        public readonly List<KindLook> Looks = new List<KindLook>();
        public bool HideInFog = true;
        public bool UseUnits;            // false: draw the snapshot's enemies, true: its units

        readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        public int Drawn { get; private set; }

        // Bakes one kind from a model with clips played by name. Clip names per state; a missing clip
        // falls back to the walk.
        public static KindLook Bake(string modelPath, Texture tex, Color tint, Color glow, string walk, string attack, string die, float scale = 1f, float lift = 0f)
        {
            var look = new KindLook { Material = WorldKit.Toon(tint, tex, 3f, glow), Scale = scale, Lift = lift };
            var prefab = Resources.Load<GameObject>(modelPath);
            if (prefab == null) { Debug.LogWarning("missing model " + modelPath); return look; }
            var go = Object.Instantiate(prefab, new Vector3(0, -1000, 0), Quaternion.identity);
            var anim = go.GetComponentInChildren<Animation>();
            var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            var statics = go.GetComponentsInChildren<MeshFilter>();
            string[] clips = { walk, attack, die };
            for (int st = 0; st < States; st++)
            {
                string clip = anim != null && anim[clips[st]] != null ? clips[st] : walk;
                float len = anim != null && anim[clip] != null ? anim[clip].length : 1f;
                look.FramesPerSecond[st] = Frames / Mathf.Max(0.1f, len);
                for (int f = 0; f < Frames; f++)
                {
                    if (anim != null && anim[clip] != null)
                    {
                        var state = anim[clip];
                        state.enabled = true;
                        state.weight = 1f;
                        state.time = len * f / Frames;
                        anim.Sample();
                        state.enabled = false;
                    }
                    look.Meshes[st * Frames + f] = Combine(go.transform, skinned, statics);
                }
            }
            Object.Destroy(go);
            return look;
        }

        static Mesh Combine(Transform root, SkinnedMeshRenderer[] skinned, MeshFilter[] statics)
        {
            var parts = new List<CombineInstance>();
            var toRoot = root.worldToLocalMatrix;
            foreach (var s in skinned)
            {
                if (!s.gameObject.activeInHierarchy) continue;
                var m = new Mesh();
                s.BakeMesh(m, true);
                parts.Add(new CombineInstance { mesh = m, transform = toRoot * Matrix4x4.TRS(s.transform.position, s.transform.rotation, Vector3.one) });
            }
            foreach (var f in statics)
            {
                if (!f.gameObject.activeInHierarchy || f.sharedMesh == null) continue;
                parts.Add(new CombineInstance { mesh = f.sharedMesh, transform = toRoot * f.transform.localToWorldMatrix });
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha, Rect view)
        {
            int need = Looks.Count * States * Frames;
            while (batches.Count < need)
            {
                int i = batches.Count;
                var look = Looks[i / (States * Frames)];
                batches.Add(new InstancedBatch(look.Meshes[i % (States * Frames)], look.Material, true));
            }
            foreach (var b in batches) b.Clear();
            var p = UseUnits ? prev.Units : prev.Enemies;
            var c = UseUnits ? cur.Units : cur.Enemies;
            float t = Time.time;
            int drawn = 0;
            for (int slot = 0; slot < c.High; slot++)
            {
                if (!c.Alive[slot]) continue;
                int kind = c.Kind[slot];
                if (kind < 0 || kind >= Looks.Count) continue;
                float x = c.X[slot], y = c.Y[slot], face = c.Facing[slot];
                if (slot < p.High && p.Alive[slot] && p.Generation[slot] == c.Generation[slot])
                {
                    x = Mathf.Lerp(p.X[slot], x, alpha);
                    y = Mathf.Lerp(p.Y[slot], y, alpha);
                    face = Mathf.LerpAngle(p.Facing[slot], face, alpha);
                }
                if (!view.Contains(new Vector2(x, y))) continue;
                if (HideInFog && !FogRenderer.Revealed(cur, x, y)) continue;
                var look = Looks[kind];
                int st = Mathf.Min(c.State[slot], States - 1);
                // The slot number shifts each mover's frame, so the crowd does not step in time.
                int frame = ((int)(t * look.FramesPerSecond[st]) + slot * 3) % Frames;
                var m = Matrix4x4.TRS(WorldKit.ToWorld(x, y, look.Lift), WorldKit.Facing(face), Vector3.one * look.Scale);
                batches[(kind * States + st) * Frames + frame].Add(m);
                drawn++;
            }
            Drawn = drawn;
            foreach (var b in batches) b.Draw();
        }
    }

    // Projectiles from the snapshot, instanced per kind, nudged forward between ticks.
    public sealed class ProjectileRenderer : MonoBehaviour
    {
        public sealed class Look { public Mesh Mesh; public Material Material; public Vector3 Scale = Vector3.one; public Quaternion Turn = Quaternion.identity; public float Speed = 18f; }
        public readonly List<Look> Looks = new List<Look>();
        public float Height = 1.6f;
        readonly List<InstancedBatch> batches = new List<InstancedBatch>();

        public void Show(RenderSnapshot cur, float alpha, Rect view)
        {
            while (batches.Count < Looks.Count) { var l = Looks[batches.Count]; batches.Add(new InstancedBatch(l.Mesh, l.Material, false)); }
            foreach (var b in batches) b.Clear();
            for (int i = 0; i < cur.ProjectileCount; i++)
            {
                int k = cur.ProjKind[i];
                if (k < 0 || k >= Looks.Count) continue;
                var look = Looks[k];
                float ahead = look.Speed * alpha * 0.05f;
                float x = cur.ProjX[i] + cur.ProjDirX[i] * ahead, y = cur.ProjY[i] + cur.ProjDirY[i] * ahead;
                if (!view.Contains(new Vector2(x, y))) continue;
                var dir = new Vector3(cur.ProjDirX[i], 0, cur.ProjDirY[i]);
                var rot = (dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity) * look.Turn;
                batches[k].Add(Matrix4x4.TRS(WorldKit.ToWorld(x, y, Height), rot, look.Scale));
            }
            foreach (var b in batches) b.Draw();
        }
    }
}
