using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hollowtide.World
{
    // The crowd's poses baked into textures and drawn one call per kind (14 Nov, batching step 4, Yassine: "since they do the same
    // attacks and all, we can bake them or smtg right? For all of them"). Before, a kind drew one batch per state, picture and tint
    // (up to 224 a kind, each three times with its outline and shadow): his day 5 night went from 950 to 5400 draw calls. Now every
    // pose of a kind lives in one texture (CrowdVat.hlsl reads it), each body says which pose and which colour, and the kind draws
    // in one call per part (body, eyes), twice with the outline.
    public static class CrowdVat
    {
        // Off with -switch crowdvat=0 (the old batches, to compare); enemies without shadows with -switch enemyshadows=0, or live from
        // RenderSwitches.Set (the perfswitches parade; the creatures follow it every frame, the old crowd batches when they are made).
        public static readonly bool On = !Arg("crowdvat=0");
        public static bool EnemyShadows = !Arg("enemyshadows=0");

        static bool Arg(string s)
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == s) return true;
            return false;
        }

        static Shader shader;
        static bool said;
        public static Shader Shader
        {
            get
            {
                if (shader == null) shader = Resources.Load<Shader>("World/CrowdToon");
                if ((shader == null || !shader.isSupported) && !said) { said = true; Debug.LogWarning("crowd: no CrowdToon shader, the crowd draws in the old batches"); }
                return shader != null && shader.isSupported ? shader : null;
            }
        }

        // The pose textures of a baked kind: one row of corners per pose (state * Frames + picture), wrapped at 4096 texels. Every
        // pose must have the same corners in the same order (one model baked the same way each time); a kind whose poses differ is
        // left to the old batches, said once in the log.
        public static void Bake(CrowdRenderer.KindLook look, string name)
        {
            var meshes = look.Meshes;
            var first = meshes[0];
            if (first == null) return;
            int verts = first.vertexCount;
            for (int i = 1; i < meshes.Length; i++)
                if (meshes[i] == null || meshes[i].vertexCount != verts) { Debug.LogWarning($"crowd: {name} poses differ in corners ({verts} against {(meshes[i] == null ? 0 : meshes[i].vertexCount)}), old batches for it"); return; }
            int rows = meshes.Length, total = verts * rows;
            int w = Mathf.Min(4096, total), h = (total + w - 1) / w;
            if (h > 4096) { Debug.LogWarning($"crowd: {name} too big for a pose texture ({verts} corners), old batches for it"); return; }
            var pos = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true) { name = name + " poses", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var nrm = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { name = name + " pose normals", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var p = new Color[w * h];
            var n = new Color32[w * h];
            var vs = new List<Vector3>(verts);
            var ns = new List<Vector3>(verts);
            var bounds = first.bounds;
            for (int r = 0; r < rows; r++)
            {
                var m = meshes[r];
                bounds.Encapsulate(m.bounds);
                m.GetVertices(vs);
                m.GetNormals(ns);
                bool hasNormals = ns.Count == verts;
                for (int v = 0; v < verts; v++)
                {
                    int at = r * verts + v;
                    var a = vs[v];
                    p[at] = new Color(a.x, a.y, a.z, 1f);
                    var d = hasNormals ? ns[v] : Vector3.up;
                    n[at] = new Color32((byte)Mathf.RoundToInt((d.x * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((d.y * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((d.z * 0.5f + 0.5f) * 255f), 255);
                }
            }
            pos.SetPixels(p); pos.Apply(false, true);
            nrm.SetPixels32(n); nrm.Apply(false, true);
            var mesh = Object.Instantiate(first);
            mesh.name = name + " crowd";
            mesh.bounds = bounds;   // every pose inside it, so a swing is never cut at the screen's edge
            look.VatMesh = mesh; look.VatPos = pos; look.VatNrm = nrm; look.VatVerts = verts; look.VatW = w;
        }

        // A crowd material from a kind's own (WorldToon or EmergeToon): the same picture, colours and outline, in CrowdToon.
        public static Material From(Material src, bool tintMe)
        {
            var sh = Shader;
            if (src == null || sh == null) return null;
            var m = new Material(sh) { name = src.name + " (crowd)", enableInstancing = true, renderQueue = src.renderQueue };
            if (src.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", src.GetTexture("_BaseMap")); m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap")); m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap")); }
            foreach (var c in new[] { "_BaseColor", "_EmissionColor", "_OutlineColor" }) if (src.HasProperty(c)) m.SetColor(c, src.GetColor(c));
            if (src.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", src.GetFloat("_OutlineWidth"));
            m.SetFloat("_TintMe", tintMe ? 1f : 0f);
            return m;
        }
    }

    // One kind's bodies this frame: where each stands, its pose row and its colour, in blocks of 1023 (one call each per part).
    // Everything is made once and kept; nothing is created per frame.
    public sealed class CrowdVatBatch
    {
        const int Block = 1023;
        readonly List<Matrix4x4[]> at = new List<Matrix4x4[]>();
        readonly List<float[]> rows = new List<float[]>();
        readonly List<Vector4[]> tints = new List<Vector4[]>();
        MaterialPropertyBlock propsMade;
        MaterialPropertyBlock props => propsMade ??= new MaterialPropertyBlock();   // made on first use: Unity refuses one made while a MonoBehaviour is being constructed (health B1k)
        static readonly int VatPos = Shader.PropertyToID("_VatPos"), VatNrm = Shader.PropertyToID("_VatNrm"), VatOn = Shader.PropertyToID("_VatOn"),
            VatVerts = Shader.PropertyToID("_VatVerts"), VatW = Shader.PropertyToID("_VatW"), VatRow = Shader.PropertyToID("_VatRow"), VatTint = Shader.PropertyToID("_VatTint");
        int count;
        public int Count => count;

        public void Clear() => count = 0;

        public void Add(in Matrix4x4 m, int row, Color tint)
        {
            int c = count / Block, i = count % Block;
            if (c == at.Count) { at.Add(new Matrix4x4[Block]); rows.Add(new float[Block]); tints.Add(new Vector4[Block]); }
            at[c][i] = m; rows[c][i] = row; tints[c][i] = tint;
            count++;
        }

        // Draws the bodies with these materials, one per part of the kind's mesh (null parts are skipped).
        public void Draw(CrowdRenderer.KindLook look, Material[] mats, bool shadows)
        {
            if (count == 0 || look.VatMesh == null || mats == null) return;
            props.SetTexture(VatPos, look.VatPos);
            props.SetTexture(VatNrm, look.VatNrm);
            props.SetFloat(VatOn, 1f);
            props.SetFloat(VatVerts, look.VatVerts);
            props.SetFloat(VatW, look.VatW);
            var mesh = look.VatMesh;
            for (int c = 0; c * Block < count; c++)
            {
                int n = Mathf.Min(Block, count - c * Block);
                props.SetFloatArray(VatRow, rows[c]);
                props.SetVectorArray(VatTint, tints[c]);
                for (int sub = 0; sub < mesh.subMeshCount && sub < mats.Length; sub++)
                {
                    if (mats[sub] == null) continue;
                    Graphics.DrawMeshInstanced(mesh, sub, mats[sub], at[c], n, props, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, true, 0, null, LightProbeUsage.Off);
                }
            }
            InstancedBatch.DrawnLastFrame += count;
        }
    }
}
