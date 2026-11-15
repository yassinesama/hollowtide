using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Where monsters walk into the world: the plane of a rift's portal. Out points the way they walk.
    public struct PortalPlane
    {
        public Vector3 Centre, Out;
        public float Width, Height;
    }

    // The rift as a wide portal, five tiles across (Yassine, 2026-11-06): a stone arch standing on the
    // rift's spot with a dark tear filling it. Its local +Z is the way out, and the width lies along local
    // X. Everything is one mesh for the stone and one for the tear, two draws however big it looks.
    public static class PortalLook
    {
        public const float Width = 10f, Height = 6.5f;   // the size before rifts had their own width (and still the default)
        const float Inset = 0.6f;
        const int Blocks = 11, TearPoints = 24;
        // 15 Nov (sim bbbebb3): the waves walk out in ranks as wide as the rift's portal (21 tiles on the valley), so the arch is that
        // wide; a little taller as it widens, so a wide one does not look squashed.
        public static float HeightFor(float width) => Height * Mathf.Lerp(1f, width / Width, 0.35f);
        static readonly Color Stone = new Color(0.36f, 0.33f, 0.38f);

        // Returns the tear, so the caller can put it out when the rift closes.
        public static GameObject Make(Transform root, float width = Width)
        {
            float height = HeightFor(width);
            var arch = new GameObject("portal arch");
            arch.transform.SetParent(root, false);
            arch.AddComponent<MeshFilter>().sharedMesh = ArchMesh(width, height);
            arch.AddComponent<MeshRenderer>().sharedMaterial = WorldKit.Toon(Stone, null, 3f);

            var tear = new GameObject("portal tear");
            tear.transform.SetParent(root, false);
            tear.AddComponent<MeshFilter>().sharedMesh = TearMesh(width, height);
            var look = tear.AddComponent<MeshRenderer>();
            look.sharedMaterial = new Material(Resources.Load<Shader>("World/WorldPortal"));
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.receiveShadows = false;
            return tear;
        }

        // Rough stone blocks along a half ellipse, on two heavy feet.
        static Mesh ArchMesh(float Width, float Height)
        {
            int Blocks = Mathf.Max(PortalLook.Blocks, Mathf.RoundToInt(PortalLook.Blocks * Width / PortalLook.Width));   // the same block size, more of them
            var cube = WorldKit.Primitive(PrimitiveType.Cube);
            var parts = new List<CombineInstance>();
            void Block(Vector3 at, float turn, Vector3 size) => parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(at, Quaternion.Euler(0f, 0f, turn), size) });
            for (int i = 0; i < Blocks; i++)
            {
                float a = Mathf.PI * i / (Blocks - 1);
                var at = new Vector3(Width / 2f * Mathf.Cos(a), Height * Mathf.Sin(a), 0f);
                float along = Mathf.Atan2(Height * Mathf.Cos(a), -Width / 2f * Mathf.Sin(a)) * Mathf.Rad2Deg;
                float rough = Mathf.Sin(i * 2.3f);   // the same small unevenness every time
                Block(at, along + rough * 5f, new Vector3(2f + rough * 0.25f, 1.25f - rough * 0.1f, 1.5f + rough * 0.2f));
            }
            Block(new Vector3(-Width / 2f, 0.6f, 0f), 3f, new Vector3(2.2f, 1.2f, 2.2f));
            Block(new Vector3(Width / 2f, 0.6f, 0f), -2f, new Vector3(2.2f, 1.2f, 2.2f));
            var mesh = new Mesh { name = "portal arch" };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A fan from the middle of the ground line. The picture's x runs across and its y up.
        static Mesh TearMesh(float Width, float Height)
        {
            float halfWide = Width / 2f - Inset, high = Height - Inset;
            var corners = new List<Vector3> { Vector3.zero };
            var picture = new List<Vector2> { new Vector2(0.5f, 0f) };
            var triangles = new List<int>();
            for (int i = 0; i <= TearPoints; i++)
            {
                float a = Mathf.PI * i / TearPoints;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                corners.Add(new Vector3(x * halfWide, y * high, 0f));
                picture.Add(new Vector2(x * 0.5f + 0.5f, y));
                if (i > 0) { triangles.Add(0); triangles.Add(i); triangles.Add(i + 1); }
            }
            var mesh = new Mesh { name = "portal tear" };
            mesh.SetVertices(corners);
            mesh.SetUVs(0, picture);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
