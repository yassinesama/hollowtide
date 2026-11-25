using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Every standing building's status mast: a banner and an oil lantern on a tall pole at its top right
    // corner, saying how the building is doing, as the sim judged it. Green steady, amber steady, red
    // blinking. A small plain oak cloth during the sim's grace. When far, the lantern's glass is kept big enough to read as
    // a dot. Drawn in batches, nothing is made per building. The sim says which buildings have one: None
    // with the reason NotLit (belts, walls, gates, merges, outposts, frames, ruins) is none.
    public sealed class BuildingLights : MonoBehaviour
    {
        // The lantern's sizes, in metres (one world unit is a metre).
        const float GlassWide = 0.26f, GlassTall = 0.24f, GlassFoot = 0.05f;
        const float DotPixels = 6f;     // the glass never gets smaller on screen than this
        const int BlinkTicks = 20;      // red: on 10 ticks, off 10 ticks, a second at 20 ticks a second

        public IReadOnlyList<string> KindNames;
        // Picture-only (the lightshow=1 look-check switch): lit buildings take green, amber, red in turn by
        // their order in the snapshot, to show the three banners side by side. Never set in play.
        public static bool Cycle;
        // Feel's banner sway: a building id to the cloth's swing about its crossbar, in degrees, asked every
        // frame. The cloth is drawn by instancing (no object to move), so this is the only way in.
        public static System.Func<int, float> Sway;

        InstancedBatch heads, poles, green, amber, red, dark;
        InstancedBatch clothGreen, clothAmber, clothRed, clothRedDim, clothIdle;

        // The banner (Yassine, 8 Nov: "on the top right of it, higher, and showing a banner, not just a small
        // flag"): a tall pole standing at the building's top right corner as the camera sees it, rising Rise
        // metres over the roof, the lantern on its top, and a long cloth in the status colour hanging from a
        // crossbar toward the roof, turned to face the camera. Static for now; feel can add the sway.
        const float Rise = 2.4f, MastThick = 0.09f, CornerIn = 0.85f;
        // Sized to read at the normal camera distance (40 m): about 20 by 60 pixels on a 1600 by 900 window.
        // The cloth's width and length are in the look table (bannerWide, bannerLong in Looks.json).
        static float BannerWide => LookTable.Number("bannerWide", 0.43f);
        static float BannerLong => LookTable.Number("bannerLong", 1.4f);
        // Half as wide as first made (Yassine playing, 8 Nov: 1.3 to 0.65 m), the same height.
        const float Cloth = 0.04f, BarThick = 0.08f, BannerDrop = 0.12f;
        // Close up the cloth would hide what is behind it (feel's maker pictures at 9 m, 8 Nov): full size from
        // FullFrom metres, never taller than MostOfScreen of the screen; the grace cloth IdleSize of that.
        const float FullFrom = 30f, MostOfScreen = 0.1f, IdleSize = 0.5f;

        public void Show(RenderSnapshot s, BuildingRenderer buildings, Camera cam)
        {
            if (cam == null || buildings == null) return;
            if (heads == null) Make();
            heads.Clear(); poles.Clear(); green.Clear(); amber.Clear(); red.Clear(); dark.Clear();
            clothGreen.Clear(); clothAmber.Clear(); clothRed.Clear(); clothRedDim.Clear(); clothIdle.Clear();

            var seen = WorldKit.GroundRect(cam);
            bool redOn = s.Tick % BlinkTicks < BlinkTicks / 2;
            float perMetre = cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));   // pixels of a metre at distance 1
            // The camera's right and away, flat on the ground: "top right" is right plus away.
            var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            var away = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (away.sqrMagnitude < 0.0001f) away = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            away.Normalize();
            var facing = Quaternion.LookRotation(away, Vector3.up);   // the cloth's flat side to the camera
            int cycled = 0;

            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (!seen.Contains(new Vector2(s.BuildingX[i], s.BuildingY[i]))) continue;
                string kind = KindNames != null && s.BuildingKind[i] >= 0 && s.BuildingKind[i] < KindNames.Count ? KindNames[s.BuildingKind[i]] : null;
                if (kind == null) continue;
                byte light = s.BuildingLight[i];
                if (light == RenderSnapshot.LightNone && s.BuildingLightReason[i] != RenderSnapshot.LightGrace) continue;   // NotLit: no lantern at all
                if (!buildings.Roof(s.BuildingId[i], out var mid, out float top, out var turn)) continue;
                if (Cycle) light = (byte)(RenderSnapshot.LightGreen + (cycled++ % 3));

                float half = (s.BuildingHalf[i] > 0f ? s.BuildingHalf[i] : RenderSnapshot.TileSize / 2f) * CornerIn;
                var ground = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                var corner = new Vector3(ground.x, 0f, ground.z) + (right + away) * half;
                var head = corner + Vector3.up * (top + Rise);
                // The mast, ground to lantern.
                poles.Add(Matrix4x4.TRS(corner + Vector3.up * (head.y / 2f), Quaternion.identity, new Vector3(MastThick, head.y, MastThick)));
                // The cloth's size: full from FullFrom metres away; nearer, smaller in step with the distance and
                // never more than MostOfScreen of the screen's height. In grace, half size in the pole's oak.
                var cloth = light == RenderSnapshot.LightGreen ? clothGreen : light == RenderSnapshot.LightAmber ? clothAmber
                    : light == RenderSnapshot.LightRed ? (redOn ? clothRed : clothRedDim) : clothIdle;
                float far = Mathf.Max(0.1f, Vector3.Distance(cam.transform.position, head));
                float shrink = Mathf.Min(Mathf.Min(1f, far / FullFrom), MostOfScreen * cam.pixelHeight * far / (BannerLong * perMetre));
                if (cloth == clothIdle) shrink *= IdleSize;
                float wide = BannerWide * shrink, tall = BannerLong * shrink;
                // The crossbar toward the roof, and the cloth hanging from it.
                var barAt = head + Vector3.down * BannerDrop - right * (wide / 2f + MastThick / 2f);
                poles.Add(Matrix4x4.TRS(barAt, facing, new Vector3(wide + 0.15f, BarThick, BarThick)));
                // The swing about the crossbar, degrees, from feel's Sway (0 when unset): toward and away from the camera.
                var swung = facing * Quaternion.Euler(Sway != null ? Sway(s.BuildingId[i]) : 0f, 0f, 0f);
                var clothAt = barAt + swung * (Vector3.down * (BarThick / 2f + tall / 2f));
                cloth.Add(Matrix4x4.TRS(clothAt, swung, new Vector3(wide, tall, Cloth)));

                float pixels = perMetre / Mathf.Max(0.1f, Vector3.Distance(cam.transform.position, head));
                float glassPixels = GlassTall * pixels;
                bool dot = glassPixels < DotPixels;
                var glassAt = head + Vector3.up * (GlassFoot + GlassTall / 2f);
                var glassSize = dot ? Vector3.one * (DotPixels / pixels) : new Vector3(GlassWide, GlassTall, GlassWide);

                var glass = light == RenderSnapshot.LightGreen ? green : light == RenderSnapshot.LightAmber ? amber : light == RenderSnapshot.LightRed && redOn ? red : dark;
                glass.Add(Matrix4x4.TRS(glassAt, Quaternion.identity, glassSize));

                if (dot) continue;
                heads.Add(Matrix4x4.Translate(head));
            }

            heads.Draw(); poles.Draw(); green.Draw(); amber.Draw(); red.Draw(); dark.Draw();
            clothGreen.Draw(); clothAmber.Draw(); clothRed.Draw(); clothRedDim.Draw(); clothIdle.Draw();
        }

        void Make()
        {
            var brass = WorldKit.Toon(new Color(0.54f, 0.42f, 0.23f), null, 2f);
            var cube = WorldKit.Primitive(PrimitiveType.Cube);
            heads = new InstancedBatch(HeadMesh(), brass, false);
            poles = new InstancedBatch(cube, WorldKit.Toon(new Color(0.36f, 0.24f, 0.14f), null, 2f), false);   // the mast and crossbar, dark wood
            // The cloth: the status colour, a little glow so it reads at night; red's off half is a darker red.
            clothGreen = new InstancedBatch(cube, Glass(new Color(0.2f, 0.7f, 0.36f), 0.15f), false);
            clothAmber = new InstancedBatch(cube, Glass(new Color(0.93f, 0.62f, 0.16f), 0.3f), false);
            clothRed = new InstancedBatch(cube, Glass(new Color(0.88f, 0.22f, 0.16f), 0.6f), false);
            clothRedDim = new InstancedBatch(cube, Glass(new Color(0.45f, 0.1f, 0.08f), 0f), false);
            // Grace: the pole's own oak, half size, so a blank board never reads as a status (design, 8 Nov).
            clothIdle = new InstancedBatch(cube, WorldKit.Toon(new Color(0.36f, 0.24f, 0.14f), null, 2f), false);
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
