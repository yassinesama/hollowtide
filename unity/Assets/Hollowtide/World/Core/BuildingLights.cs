using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The small oil lantern on the roof of every standing building: its glass says how the building is
    // doing, as the sim judged it. Green dim and steady, amber brighter and steady, red bright and
    // blinking. Dark glass during the sim's grace. When far, only the glass is left, kept big enough to
    // read as a dot. Drawn in batches, nothing is made per building. The sim says which buildings have
    // one: None with the reason NotLit (belts, walls, gates, merges, outposts, frames, ruins) is none.
    public sealed class BuildingLights : MonoBehaviour
    {
        // The sizes, in metres (one world unit is a metre): pole .3 plus head .4, the same on any tile size.
        const float Pole = 0.3f, PoleThick = 0.05f, Sink = 0.08f;
        const float GlassWide = 0.26f, GlassTall = 0.24f, GlassFoot = 0.05f;
        const float DotPixels = 6f;     // the glass never gets smaller on screen than this
        const int BlinkTicks = 20;      // red: on 10 ticks, off 10 ticks, a second at 20 ticks a second

        // Where it stands on a model whose middle is taken: x and z in world units in the model's own
        // turn, and how far down the pole runs to reach something solid. Tuned from the pictures.
        struct Spot { public float X, Z, Reach; }
        static readonly Dictionary<string, Spot> Spots = new Dictionary<string, Spot>
        {
            { "unloader", new Spot { X = 0.6f, Z = -0.5f, Reach = 0.6f } },   // the board and the crate fill the middle
        };

        public IReadOnlyList<string> KindNames;

        InstancedBatch heads, poles, green, amber, red, dark;

        public void Show(RenderSnapshot s, BuildingRenderer buildings, Camera cam)
        {
            if (cam == null || buildings == null) return;
            if (heads == null) Make();
            heads.Clear(); poles.Clear(); green.Clear(); amber.Clear(); red.Clear(); dark.Clear();

            var seen = WorldKit.GroundRect(cam);
            bool redOn = s.Tick % BlinkTicks < BlinkTicks / 2;
            float perMetre = cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));   // pixels of a metre at distance 1

            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (!seen.Contains(new Vector2(s.BuildingX[i], s.BuildingY[i]))) continue;
                string kind = KindNames != null && s.BuildingKind[i] >= 0 && s.BuildingKind[i] < KindNames.Count ? KindNames[s.BuildingKind[i]] : null;
                if (kind == null) continue;
                byte light = s.BuildingLight[i];
                if (light == RenderSnapshot.LightNone && s.BuildingLightReason[i] != RenderSnapshot.LightGrace) continue;   // NotLit: no lantern at all
                if (!buildings.Roof(s.BuildingId[i], out var mid, out float top, out var turn)) continue;

                Spots.TryGetValue(kind, out var spot);
                var foot = new Vector3(mid.x, top - Sink, mid.z) + turn * new Vector3(spot.X, 0f, spot.Z);
                var head = foot + Vector3.up * (Pole + Sink);

                float pixels = perMetre / Mathf.Max(0.1f, Vector3.Distance(cam.transform.position, head));
                float glassPixels = GlassTall * pixels;
                bool dot = glassPixels < DotPixels;
                var glassAt = head + Vector3.up * (GlassFoot + GlassTall / 2f);
                var glassSize = dot ? Vector3.one * (DotPixels / pixels) : new Vector3(GlassWide, GlassTall, GlassWide);

                var glass = light == RenderSnapshot.LightGreen ? green : light == RenderSnapshot.LightAmber ? amber : light == RenderSnapshot.LightRed && redOn ? red : dark;
                glass.Add(Matrix4x4.TRS(glassAt, Quaternion.identity, glassSize));

                if (dot) continue;
                heads.Add(Matrix4x4.Translate(head));
                float runs = Pole + Sink + spot.Reach;
                poles.Add(Matrix4x4.TRS(head + Vector3.down * (runs / 2f), Quaternion.identity, new Vector3(PoleThick, runs, PoleThick)));
            }

            heads.Draw(); poles.Draw(); green.Draw(); amber.Draw(); red.Draw(); dark.Draw();
        }

        void Make()
        {
            var brass = WorldKit.Toon(new Color(0.54f, 0.42f, 0.23f), null, 2f);
            var cube = WorldKit.Primitive(PrimitiveType.Cube);
            heads = new InstancedBatch(HeadMesh(), brass, false);
            poles = new InstancedBatch(cube, brass, false);
            // One material a colour, not one a building: every lantern of a colour is one batch.
            green = new InstancedBatch(cube, Glass(new Color(0.18f, 0.64f, 0.35f), 0.25f), false);
            amber = new InstancedBatch(cube, Glass(new Color(0.88f, 0.59f, 0.17f), 0.7f), false);
            red = new InstancedBatch(cube, Glass(new Color(0.85f, 0.27f, 0.18f), 1.3f), false);
            dark = new InstancedBatch(cube, WorldKit.Toon(new Color(0.16f, 0.18f, 0.21f), null, 0f), false);
        }

        static Material Glass(Color c, float glow) => WorldKit.Toon(c, null, 0f, c * glow);

        // The lantern without its glass, standing on y = 0: a base, four corner posts, a cap, a knob.
        static Mesh HeadMesh()
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            Box(points, normals, tris, new Vector3(0f, 0.025f, 0f), new Vector3(0.36f, 0.05f, 0.36f));
            foreach (float x in new[] { -0.15f, 0.15f })
                foreach (float z in new[] { -0.15f, 0.15f })
                    Box(points, normals, tris, new Vector3(x, 0.17f, z), new Vector3(0.04f, 0.24f, 0.04f));
            Box(points, normals, tris, new Vector3(0f, 0.315f, 0f), new Vector3(0.4f, 0.05f, 0.4f));
            Box(points, normals, tris, new Vector3(0f, 0.37f, 0f), new Vector3(0.16f, 0.06f, 0.16f));
            var m = new Mesh { name = "lantern" };
            m.SetVertices(points);
            m.SetNormals(normals);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static void Box(List<Vector3> points, List<Vector3> normals, List<int> tris, Vector3 mid, Vector3 size)
        {
            var half = size / 2f;
            void Face(Vector3 n, Vector3 a, Vector3 b)
            {
                int at = points.Count;
                var c = Vector3.Scale(n, half);
                points.Add(mid + c - a - b); points.Add(mid + c - a + b); points.Add(mid + c + a + b); points.Add(mid + c + a - b);
                for (int i = 0; i < 4; i++) normals.Add(n);
                tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3);
            }
            Vector3 x = new Vector3(half.x, 0, 0), y = new Vector3(0, half.y, 0), z = new Vector3(0, 0, half.z);
            Face(Vector3.up, x, z); Face(Vector3.down, z, x);
            Face(Vector3.right, z, y); Face(Vector3.left, y, z);
            Face(Vector3.forward, y, x); Face(Vector3.back, x, y);
        }
    }
}
