using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Belts from the snapshot, one full tile each: a frame, two rails and a striped top that scrolls at
    // the belt speed (so a belt reads as a belt even when empty). A tile that turns draws the turn
    // inside itself, along the very curve the sim moves its items on. All of it is drawn instanced from
    // four shapes (straight, turning left, turning right, a bridge), so a long belt costs few draw calls
    // and nothing is built per tile. A bridge is a straight tile that rides up over the belt below, on
    // two wooden posts and a plank deck; a crossed tile has two rows, the lower one drawn as usual.
    // Width, ForkSize and ItemScale are the half mesh try (Yassine, 7 Nov): 1.8, 2 and 1 bring back the full tile.
    public sealed class BeltRenderer : MonoBehaviour
    {
        public float Speed = 2f;            // world units per second, from content/buildings.json belt.speed
        public const float Width = 0.9f;
        public const float ForkSize = 1f;   // the square of a fork or merge, on the line; arms reach the tile's edges
        public const float ItemScale = 0.6f;
        public const float Top = 0.24f;

        // Per item kind: the mesh and material to draw it with, and its size. Filled by the game layer.
        public readonly List<ItemLook> Looks = new List<ItemLook>();

        // Scale goes in the matrix; Size is how big the item really is, in world units, for stacking.
        public struct ItemLook { public Mesh Mesh; public Material Material; public Vector3 Scale, Size; public float Lift; public Quaternion Turn; }

        const int Straight = 0, FromRight = 1, FromLeft = 2, Over = 3, Shapes = 4;
        const int TileSeg = 10, BridgeSeg = 20;
        const float StripesPerUnit = 0.5f;  // one moving seam a tile, so a tile never reads as two
        const float Rail = 0.09f, Inset = 0.11f;
        const float Deck = 0.55f, DeckFlat = 0.55f, Post = 0.62f;   // how high a bridge rides, how far from the centre it stays up, where its posts stand

        int version = -1;
        readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        readonly InstancedBatch[] frames = new InstancedBatch[Shapes], rails = new InstancedBatch[Shapes], running = new InstancedBatch[Shapes], still = new InstancedBatch[Shapes];
        readonly InstancedBatch[] greyFrames = new InstancedBatch[Shapes], greyRails = new InstancedBatch[Shapes], greyTops = new InstancedBatch[Shapes];
        InstancedBatch caps, wood, greyWood;
        Material stripeMat, stillMat;
        Texture2D stripes;
        float stripePhase;
        bool anyStill;
        // Worked out once per layout: where each tile stands and which of the three shapes it is.
        Matrix4x4[] placed = new Matrix4x4[0];
        byte[] shape = new byte[0];

        public void Show(RenderSnapshot cur, float alpha, Rect view)
        {
            if (caps == null) Make();
            if (cur.BeltVersion != version) Rebuild(cur);
            // The stripes move at the sim's belt speed for the season (slower in winter); the phase
            // adds up so a speed change does not make them jump.
            stripePhase = Mathf.Repeat(stripePhase - Time.deltaTime * Speed * cur.BeltSpeedScale * StripesPerUnit, 1f);
            stripeMat.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase));
            // A backed up tile stands still (Yassine: a stopped belt looks stopped): the still material
            // keeps the offset it had when the first tile stopped.
            if (!anyStill) stillMat.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase));

            for (int k = 0; k < Shapes; k++) { frames[k].Clear(); rails[k].Clear(); running[k].Clear(); still[k].Clear(); greyFrames[k].Clear(); greyRails[k].Clear(); greyTops[k].Clear(); }
            caps.Clear(); wood.Clear(); greyWood.Clear();
            anyStill = false;
            for (int i = 0; i < cur.BeltCount && i < placed.Length; i++)
            {
                if (!view.Contains(new Vector2(cur.BeltPosX[i], cur.BeltPosY[i]))) continue;
                int k = shape[i];
                if (k == Over) (cur.BeltGrey[i] ? greyWood : wood).Add(placed[i]);
                // A tile rising or coming down is plain grey; the sim moves nothing onto a frame.
                if (cur.BeltGrey[i]) { greyFrames[k].Add(placed[i]); greyRails[k].Add(placed[i]); greyTops[k].Add(placed[i]); continue; }
                frames[k].Add(placed[i]); rails[k].Add(placed[i]);
                if (cur.BeltStopped[i]) { still[k].Add(placed[i]); anyStill = true; } else running[k].Add(placed[i]);
                if (cur.BeltDeadEnd[i]) caps.Add(placed[i]);
            }
            for (int k = 0; k < Shapes; k++) { frames[k].Draw(); rails[k].Draw(); running[k].Draw(); still[k].Draw(); greyFrames[k].Draw(); greyRails[k].Draw(); greyTops[k].Draw(); }
            caps.Draw(); wood.Draw(); greyWood.Draw();

            while (batches.Count < Looks.Count) { var l = Looks[batches.Count]; batches.Add(new InstancedBatch(l.Mesh, l.Material, false)); }
            foreach (var b in batches) b.Clear();
            // Each item slides from where it was one tick ago to where it is, one tick late like the hero.
            // Never ahead of the sim: a guess slides a blocked item forward, then the next tick snaps it back.
            for (int i = 0; i < cur.BeltItemCount; i++)
            {
                int k = cur.ItemKind[i];
                if (k < 0 || k >= batches.Count) continue;
                float x = Mathf.Lerp(cur.ItemPrevX[i], cur.ItemX[i], alpha), y = Mathf.Lerp(cur.ItemPrevY[i], cur.ItemY[i], alpha);
                if (!view.Contains(new Vector2(x, y))) continue;
                if (!FogRenderer.Revealed(cur, x, y)) continue;   // seen before but not in sight: nothing moving
                var look = Looks[k];
                var dir = new Vector3(cur.ItemDirX[i], 0, cur.ItemDirY[i]);
                float height = Top + look.Lift * ItemScale;
                if (cur.ItemBridge[i])
                {
                    float tile = RenderSnapshot.TileSize;
                    height += Rise((x - (Mathf.Floor(x / tile) + 0.5f) * tile) * dir.x + (y - (Mathf.Floor(y / tile) + 0.5f) * tile) * dir.z);
                }
                var rot = (dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity) * look.Turn;
                batches[k].Add(Matrix4x4.TRS(WorldKit.ToWorld(x, y, height), rot, look.Scale * ItemScale));
            }
            foreach (var b in batches) b.Draw();
        }

        void Rebuild(RenderSnapshot s)
        {
            version = s.BeltVersion;
            if (placed.Length < s.BeltCount) { placed = new Matrix4x4[s.BeltCount + 256]; shape = new byte[s.BeltCount + 256]; }
            for (int i = 0; i < s.BeltCount; i++)
            {
                int side = s.BeltOut[i], from = s.BeltIn[i];
                shape[i] = (byte)(s.BeltBridge[i] ? Over : from == (side + 2) % 4 ? Straight : from == (side + 1) % 4 ? FromRight : FromLeft);
                placed[i] = Matrix4x4.TRS(WorldKit.ToWorld(s.BeltPosX[i], s.BeltPosY[i]), Quaternion.Euler(0, side * 90f, 0), Vector3.one);
            }
        }

        // The middle line of a tile, the sim's curve (World.BeltItemPosition): from the side items come
        // in by, past the centre, to the side they leave by. Local to a tile whose items leave by +z.
        static Vector3 Line(int kind, float u, out Vector3 along)
        {
            var from = kind == FromRight ? Vector3.right : kind == FromLeft ? Vector3.left : Vector3.back;
            float w = 1f - u;
            along = (w * -from + u * Vector3.forward).normalized;
            var at = w * w * from + u * u * Vector3.forward;
            if (kind == Over) at.y = Rise(at.z);
            return at;
        }

        // How high a bridge rides at this distance from its tile's centre, along the line: level with
        // the belts at the tile's edges, up on the deck over the belt below.
        static float Rise(float along)
        {
            float t = Mathf.InverseLerp(1f, DeckFlat, Mathf.Abs(along));
            return Deck * t * t * (3f - 2f * t);
        }

        void Make()
        {
            var frameMat = WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f), null, 0f);
            var railMat = WorldKit.Toon(new Color(0.42f, 0.37f, 0.3f), null, 0f);
            var capMat = WorldKit.Toon(new Color(0.22f, 0.2f, 0.18f), null, 0f);
            var woodMat = WorldKit.Toon(new Color(0.5f, 0.34f, 0.2f), null, 0f);
            var greyLow = WorldKit.Toon(new Color(0.42f, 0.42f, 0.44f), null, 0f);
            var greyHigh = WorldKit.Toon(new Color(0.58f, 0.58f, 0.6f), null, 0f);
            stripeMat = WorldKit.Toon(Color.white, Stripes(), 0f);
            stillMat = WorldKit.Toon(Color.white, Stripes(), 0f);
            float half = Width / 2f, surface = half - Inset;
            for (int k = 0; k < Shapes; k++)
            {
                int kind = k;
                Vector3 Path(float u, out Vector3 along) => Line(kind, u, out along);
                int Seg = kind == Over ? BridgeSeg : TileSeg;
                var frame = new Solid(); frame.Bar(Path, Seg, -half, half, 0f, Top - 0.02f);
                // A dark line across the in edge of every tile, on top of the stripes and not moving:
                // it shows where one tile ends and the next begins.
                frame.Strip((float u, out Vector3 along) => Path(u * 0.04f, out along), 1, -half, half, Top + 0.015f, 0f);
                var rail = new Solid();
                rail.Bar(Path, Seg, -half, -half + Rail, Top - 0.02f, Top + 0.08f);
                rail.Bar(Path, Seg, half - Rail, half, Top - 0.02f, Top + 0.08f);
                var top = new Solid(); top.Strip(Path, Seg, -surface, surface, Top + 0.005f, 2f * StripesPerUnit);
                var frameMesh = frame.Mesh("belt frame");
                var railMesh = rail.Mesh("belt rails");
                frames[k] = new InstancedBatch(frameMesh, frameMat, false);
                rails[k] = new InstancedBatch(railMesh, railMat, false);
                var surfaceMesh = top.Mesh("belt top");
                running[k] = new InstancedBatch(surfaceMesh, stripeMat, false);
                still[k] = new InstancedBatch(surfaceMesh, stillMat, false);
                greyFrames[k] = new InstancedBatch(frameMesh, greyLow, false);
                greyRails[k] = new InstancedBatch(railMesh, greyHigh, false);
                greyTops[k] = new InstancedBatch(surfaceMesh, greyHigh, false);
            }
            // An open end (a belt that leads nowhere, where its items stop): a low wall across its far side.
            var cap = new Solid();
            cap.Bar((float u, out Vector3 along) => { along = Vector3.forward; return Vector3.forward * (0.84f + u * 0.14f); }, 1, -half - 0.02f, half + 0.02f, 0f, Top + 0.1f);
            caps = new InstancedBatch(cap.Mesh("belt cap"), capMat, false);
            // The bridge's plank deck under its belt, and a post each side of the belt below.
            var timber = new Solid();
            timber.Bar((float u, out Vector3 along) => Line(Over, u, out along), BridgeSeg, -half - 0.07f, half + 0.07f, -0.07f, 0f);
            foreach (float z in new[] { -Post, Post })
                timber.Bar((float u, out Vector3 along) => { along = Vector3.forward; return Vector3.forward * (z - 0.07f + u * 0.14f); }, 1, -half, half, 0f, Rise(Post));
            var timberMesh = timber.Mesh("belt bridge timber");
            wood = new InstancedBatch(timberMesh, woodMat, false);
            greyWood = new InstancedBatch(timberMesh, greyLow, false);
        }

        delegate Vector3 PathAt(float u, out Vector3 along);

        // A small mesh builder: bars and flat strips laid along a path, with their normals set here.
        // Each face is written in both windings, because the toon shader culls back faces.
        sealed class Solid
        {
            readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, float va = 0f, float vb = 0f)
            {
                int n = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                normals.Add(na); normals.Add(na); normals.Add(nb); normals.Add(nb);
                uv.Add(new Vector2(0, va)); uv.Add(new Vector2(1, va)); uv.Add(new Vector2(1, vb)); uv.Add(new Vector2(0, vb));
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }) tris.Add(n + i);
            }

            // A bar across l to r of the line (right of the way of travel is positive), y0 to y1 high:
            // its top, its two walls and its two ends.
            public void Bar(PathAt path, int segments, float l, float r, float y0, float y1)
            {
                var a = path(0f, out var alongA);
                var sideA = Vector3.Cross(Vector3.up, alongA);
                Vector3 up0 = Vector3.up * y0, up1 = Vector3.up * y1;
                Quad(a + sideA * l + up0, a + sideA * r + up0, a + sideA * r + up1, a + sideA * l + up1, -alongA, -alongA);
                for (int i = 1; i <= segments; i++)
                {
                    var b = path((float)i / segments, out var alongB);
                    var sideB = Vector3.Cross(Vector3.up, alongB);
                    Quad(a + sideA * l + up1, a + sideA * r + up1, b + sideB * r + up1, b + sideB * l + up1, Vector3.up, Vector3.up);
                    Quad(a + sideA * r + up0, a + sideA * r + up1, b + sideB * r + up1, b + sideB * r + up0, sideA, sideB);
                    Quad(a + sideA * l + up1, a + sideA * l + up0, b + sideB * l + up0, b + sideB * l + up1, -sideA, -sideB);
                    a = b; alongA = alongB; sideA = sideB;
                }
                Quad(a + sideA * l + up0, a + sideA * r + up0, a + sideA * r + up1, a + sideA * l + up1, alongA, alongA);
            }

            // A flat strip l to r of the line at height y, its v running 0 to vEnd along the line, so
            // seams meet from tile to tile.
            public void Strip(PathAt path, int segments, float l, float r, float y, float vEnd)
            {
                var a = path(0f, out var alongA);
                var sideA = Vector3.Cross(Vector3.up, alongA);
                var up = Vector3.up * y;
                for (int i = 1; i <= segments; i++)
                {
                    var b = path((float)i / segments, out var alongB);
                    var sideB = Vector3.Cross(Vector3.up, alongB);
                    Quad(a + sideA * l + up, a + sideA * r + up, b + sideB * r + up, b + sideB * l + up, Vector3.up, Vector3.up, vEnd * (i - 1) / segments, vEnd * i / segments);
                    a = b; alongA = alongB; sideA = sideB;
                }
            }

            public Mesh Mesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(points);
                m.SetNormals(normals);
                m.SetUVs(0, uv);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        Texture2D Stripes()
        {
            if (stripes != null) return stripes;
            stripes = new Texture2D(2, 8) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 2; x++)
                    stripes.SetPixel(x, y, y < 1 ? new Color(0.2f, 0.19f, 0.18f) : new Color(0.36f, 0.34f, 0.31f));
            stripes.Apply();
            return stripes;
        }
    }
}
