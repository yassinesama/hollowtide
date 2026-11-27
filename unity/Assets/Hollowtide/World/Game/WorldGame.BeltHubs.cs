using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The belt pieces that join or split belts (merge, junction, overflow, unloader): their looks, arms, arrows and signs. (Moved as they are out of WorldGame.cs, 20 Nov.)
    public sealed partial class WorldGame
    {
        // Splitters: the small crate (P4) on the belt with a belt stub at each opening, like the bar icon.
        Transform splitterRoot;
        int splitterVersion = int.MinValue;
        // The belt merge (the fork mirrored): a full tile at belt height, the crate on top,
        // arrows pointing in on north, east and west and out on south (at rotation 0; the root is
        // turned with the building). One builder for the world and the bar icon.
        public static GameObject MergeLook(Transform root, Texture hexTex, float scale = 1f, bool arrows = true)
        {
            var go = new GameObject("belt merge");
            go.transform.SetParent(root, false);
            go.transform.localScale = Vector3.one * scale;
            var t = go.transform;
            var frame = WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f));
            var plate = WorldKit.Toon(new Color(0.45f, 0.4f, 0.33f));
            var inArrow = WorldKit.Flat(SideIn);
            var outArrow = WorldKit.Flat(SideOut);
            float top = BeltRenderer.Top;
            void Box(Vector3 local, Quaternion rot, Vector3 size, Material m)
            {
                var b = WorldKit.Box(t, Vector3.zero, Quaternion.identity, size, m).transform;
                b.localPosition = local; b.localRotation = rot; b.localScale = size;
            }
            // Low, so the items sliding across it stay in sight; the crate stands in a corner, out of their way.
            float across = BeltRenderer.ForkSize;
            Box(Vector3.up * (top / 2f - 0.02f), Quaternion.identity, new Vector3(across + 0.02f, top - 0.04f, across + 0.02f), frame);
            Box(Vector3.up * (top - 0.04f), Quaternion.identity, new Vector3(across - 0.16f, 0.02f, across - 0.16f), plate);
            var crate = new GameObject("crate").transform;
            crate.SetParent(t, false);
            crate.localPosition = new Vector3(0.62f, across < RenderSnapshot.TileSize ? 0f : top - 0.03f, 0.62f);
            WorldKit.Model(crate, "World/Hex/crate_A_small", hexTex, Color.white, 0.46f * scale);
            // Chevrons: on a taking side pointing in (red, like a building's input), on the giving side out (blue).
            if (arrows) foreach (var (dir, inward) in new[] { (Vector3.forward, true), (Vector3.right, true), (Vector3.left, true), (Vector3.back, false) })
            {
                var point = inward ? -dir : dir;
                var rot = Quaternion.LookRotation(point);
                var tip = dir * (across / 2f - 0.2f) + point * 0.12f + Vector3.up * (top + 0.05f);
                foreach (float sgn in new[] { -1f, 1f })
                    Box(tip - point * 0.16f + rot * Vector3.right * (sgn * 0.16f), rot * Quaternion.Euler(0, sgn * -45f, 0), new Vector3(0.12f, 0.02f, 0.48f), inward ? inArrow : outArrow);
            }
            return go;
        }

        // Forks: a low plate on the line (items slide across it), an arm to the tile's edge on each side
        // with a neighbour, so the belts meet it; a small crate in one corner.
        // A small faint arrow on each free side of a fork, pointing out (it could split that way), and on
        // each free taking side of a merge, pointing in. A side with a belt, fork or building beside it
        // has no arrow: the belt itself shows the link (Yassine, 5 Nov).
        int splitterBelts = int.MinValue;
        Material forkFrame, forkPlate, forkFree;
        int splitterBuildings = int.MinValue;
        // Each unloader's board shows what it is set to take. Runs every frame: a pick changes no model.
        void ShowUnloaderSigns(RenderSnapshot s)
        {
            int kind = -1;
            if (buildings.KindNames != null) for (int k = 0; k < buildings.KindNames.Count; k++) if (LookTable.BuildingIs(buildings.KindNames[k], "unloads")) kind = k;
            if (kind < 0) return;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (s.BuildingKind[i] != kind) continue;
                var root = buildings.Find(s.BuildingId[i]);
                var sign = root != null ? root.GetComponentInChildren<UnloaderSign>() : null;   // a ruin has none
                if (sign == null) continue;
                int item = s.BuildingUnloaderItem[i];
                sign.Show(item, item >= 0 && item < belts.Looks.Count ? belts.Looks[item] : default);
            }
        }

        void ShowSplitters(RenderSnapshot s)
        {
            if (s.SplitterVersion == splitterVersion && s.BeltVersion == splitterBelts && s.BuildingVersion == splitterBuildings && splitterRoot != null) return;
            splitterVersion = s.SplitterVersion; splitterBelts = s.BeltVersion; splitterBuildings = s.BuildingVersion;
            if (splitterRoot != null) Destroy(splitterRoot.gameObject);
            splitterRoot = new GameObject("splitters").transform;
            splitterRoot.SetParent(transform, false);
            forkFrame ??= WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f));
            forkPlate ??= WorldKit.Toon(new Color(0.45f, 0.4f, 0.33f));
            forkFree ??= WorldKit.Flat(new Color(1f, 1f, 1f, 0.45f));
            // Every tile with something on it: a building covers its whole footprint (its centre plus and minus its half width).
            float tile = RenderSnapshot.TileSize;
            var taken = new HashSet<Vector2Int>();
            Vector2Int CellAt(float x, float y) => new Vector2Int(Mathf.FloorToInt(x / tile), Mathf.FloorToInt(y / tile));
            void Take(float x, float y, float half) => TakeRect(x, y, half <= 0f ? tile / 2f : half, half <= 0f ? tile / 2f : half);
            void TakeRect(float x, float y, float halfX, float halfY)
            {
                var lo = CellAt(x - halfX + 0.05f, y - halfY + 0.05f);
                var hi = CellAt(x + halfX - 0.05f, y + halfY - 0.05f);
                for (int cx = lo.x; cx <= hi.x; cx++)
                    for (int cy = lo.y; cy <= hi.y; cy++)
                        taken.Add(new Vector2Int(cx, cy));
            }
            for (int b = 0; b < s.BeltCount; b++) Take(s.BeltPosX[b], s.BeltPosY[b], 0f);
            for (int b = 0; b < s.BuildingCount; b++) { var foot = WorldKit.FootHalf(s, b); TakeRect(s.BuildingX[b], s.BuildingY[b], foot.x, foot.y); }
            for (int b = 0; b < s.SplitterCount; b++) Take(s.SplitterX[b], s.SplitterY[b], 0f);
            Take(s.HearthX, s.HearthY, 0f);
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };   // 0 north, 1 east, 2 south, 3 west
            bool Free(float x, float y, int side) => !taken.Contains(CellAt(x + sides[side].x * tile, y + sides[side].z * tile));
            void Arms(float x, float y, Vector3 at, float h)
            {
                float size = BeltRenderer.ForkSize, arm = (tile - size) / 2f;
                if (arm <= 0f) return;
                for (int k = 0; k < 4; k++)
                {
                    if (Free(x, y, k)) continue;
                    var mid = at + sides[k] * (size + arm) / 2f;
                    var turn = Quaternion.LookRotation(sides[k]);
                    WorldKit.Box(splitterRoot, mid + Vector3.up * (h / 2f), turn, new Vector3(BeltRenderer.Width, h, arm), forkFrame);
                    WorldKit.Box(splitterRoot, mid + Vector3.up * (h + 0.01f), turn, new Vector3(BeltRenderer.Width - 0.2f, 0.02f, arm), forkPlate);
                }
            }
            // Oak: an arm on each side of a merge or junction where a belt meets it, the one that runs
            // items in where a belt brings them, the one that runs them out where a belt takes them.
            // Their treads scroll with the belts. Forks are gone (7 Nov): the junction does both.
            // The merge's model: the oak file of the building whose look row says hub merge (its arms are parts of that file).
            string mergeOak = LookTable.BuildingWord(LookTable.BuildingWith("hub", "merge"), "oak");
            bool oakMerge = mergeOak != null && Oak.Has(mergeOak);
            void OakArm(Vector3 at, int side, string file, string arm, Vector3 armDir)
            {
                var frame = Oak.Mesh(file, arm);
                if (frame == null) return;
                var go = new GameObject(arm).transform;
                go.SetParent(splitterRoot, false);
                go.SetPositionAndRotation(at, Quaternion.LookRotation(sides[side]) * Quaternion.Inverse(Quaternion.LookRotation(armDir)));
                go.gameObject.AddComponent<MeshFilter>().sharedMesh = frame;
                go.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Oak.Palette();
                var tread = Oak.Mesh(file, arm + "_tread");
                if (tread == null) return;
                var top = new GameObject(arm + "_tread").transform;
                top.SetParent(go, false);
                top.gameObject.AddComponent<MeshFilter>().sharedMesh = tread;
                top.gameObject.AddComponent<MeshRenderer>().sharedMaterial = belts.TreadMaterial;
            }
            // A merge at rotation 0 takes on north, east and west; rotation turns it clockwise. A junction
            // takes and gives on any side, as the sim's links say. A junction with its own model
            // (belt_junction.glb) shows its arms itself: ShowJunctions.
            string junctionKind = LookTable.BuildingWith("hub", "junction");
            int merge = KindIndex(LookTable.BuildingWith("hub", "merge")), junction = KindIndex(junctionKind);
            bool junctionModel = Oak.Has(LookTable.BuildingWord(junctionKind, "oak"));
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int kind = s.BuildingKind[i];
                bool isJunction = kind == junction && junction >= 0;
                if (!isJunction && (kind != merge || merge < 0)) continue;
                if (isJunction && junctionModel) continue;
                int turn = Mathf.RoundToInt(s.BuildingRotation[i] / 90f);
                var at = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                int ins = s.BuildingInSides[i], outs = s.BuildingOutSides[i];
                if (oakMerge)
                    for (int k = 0; k < 4; k++)
                    {
                        if (Free(s.BuildingX[i], s.BuildingY[i], k)) continue;
                        bool giving = ins != 0 || outs != 0 ? (outs & (1 << k)) != 0 : (k - turn + 8) % 4 == 2;   // no links yet: a merge gives on its south side at rotation 0
                        bool taking = ins != 0 || outs != 0 ? (ins & (1 << k)) != 0 : !giving;
                        if (giving) OakArm(at, k, mergeOak, mergeOak + "_arm_back", Vector3.back);
                        else if (taking) OakArm(at, k, mergeOak, mergeOak + "_arm_ahead", Vector3.forward);
                    }
                else Arms(s.BuildingX[i], s.BuildingY[i], at, BeltRenderer.Top - 0.04f);
                if (isJunction) continue;
                foreach (int local in new[] { 0, 1, 3 })
                {
                    int side = (local + turn + 4) % 4;
                    if (Free(s.BuildingX[i], s.BuildingY[i], side)) Chevron(splitterRoot, at + Vector3.up * (BeltRenderer.Top + 0.01f), sides[side], true, forkFree);
                }
            }
        }

        // A model made for a bigger tile (the oak junction was made on the 2 m tile) shrunk across the ground
        // to the width it must fill; its height stays. A model already that wide or smaller is left as it is.
        static GameObject FitAcross(GameObject g, float width)
        {
            if (g == null) return g;
            var bb = WorldKit.Bounds(g.transform);
            float wide = Mathf.Max(bb.size.x, bb.size.z);
            if (wide > width * 1.1f)
            {
                float f = width / wide;
                var sc = g.transform.localScale;
                g.transform.localScale = new Vector3(sc.x * f, sc.y, sc.z * f);
            }
            return g;
        }

        int KindIndex(string name)
        {
            if (buildings.KindNames != null) for (int k = 0; k < buildings.KindNames.Count; k++) if (buildings.KindNames[k] == name) return k;
            return -1;
        }

        // The oak junction's own arms and arrow marks, per side n, e, s, w (n is +z): the rails
        // (belt_junction_arm_<side>) where any belt meets it, the in tread and arrow (_arm_<side>_in,
        // _arrow_<side>_in) where a belt brings items, the out ones where a belt takes them away, nothing
        // on a side with no belt. The paddle (lying along +z) swings to the side the junction last gave on. Set again only when a
        // junction's sides change or its model is made again.
        readonly Dictionary<int, (Transform root, int ins, int outs)> junctionShown = new Dictionary<int, (Transform, int, int)>();
        static readonly string[] SideLetters = { "n", "e", "s", "w" };
        void ShowJunctions(RenderSnapshot s)
        {
            foreach (var k in LookTable.BuildingsWith("hub", "junction")) ShowJunctions(s, k);   // the overflow: same parts under its own name; its plate stays as made
        }

        void ShowJunctions(RenderSnapshot s, string file)
        {
            int junction = KindIndex(file);
            if (junction < 0 || !Oak.Has(file)) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (s.BuildingKind[i] != junction || s.BuildingWrecked[i]) continue;
                var root = buildings.Find(s.BuildingId[i]);
                if (root == null) continue;
                int last = s.BuildingLastOut[i];
                if (last < 4)
                {
                    var paddle = Oak.Find(root, file + "_paddle");
                    if (paddle != null)
                    {
                        var want = Quaternion.Euler(0f, ((last - Mathf.RoundToInt(s.BuildingRotation[i] / 90f)) % 4 + 4) % 4 * 90f, 0f);
                        paddle.localRotation = Quaternion.RotateTowards(paddle.localRotation, want, 720f * dt);
                    }
                }
                int ins = s.BuildingInSides[i], outs = s.BuildingOutSides[i];
                if (junctionShown.TryGetValue(s.BuildingId[i], out var was) && was.root == root && was.ins == ins && was.outs == outs) continue;
                junctionShown[s.BuildingId[i]] = (root, ins, outs);
                int turn = Mathf.RoundToInt(s.BuildingRotation[i] / 90f);
                for (int local = 0; local < 4; local++)
                {
                    int side = (local + turn + 4) % 4;
                    bool isIn = (ins & (1 << side)) != 0, isOut = (outs & (1 << side)) != 0;
                    string l = SideLetters[local];
                    // The arm's frame on every side, so the junction fills its whole tile and a belt beside it meets
                    // wood, not grass (his 09:35 game: a hole between two junctions); tread and arrow only where a belt links.
                    Show(file + "_arm_" + l, true);
                    Show(file + "_arm_" + l + "_in", isIn); Show(file + "_arrow_" + l + "_in", isIn);
                    Show(file + "_arm_" + l + "_out", isOut); Show(file + "_arrow_" + l + "_out", isOut);
                }

                void Show(string node, bool on) { var n = Oak.Find(root, node); if (n != null && n.gameObject.activeSelf != on) n.gameObject.SetActive(on); }
            }
        }

        // A small chevron lying on top of a fork or merge near one side: pointing out of that side, or in.
        static void Chevron(Transform parent, Vector3 centre, Vector3 side, bool inward, Material m)
        {
            var point = inward ? -side : side;
            var rot = Quaternion.LookRotation(point);
            var tip = centre + side * (BeltRenderer.ForkSize / 2f - 0.26f) + point * 0.1f;
            foreach (float sgn in new[] { -1f, 1f })
                WorldKit.Box(parent, tip - point * 0.12f + rot * Vector3.right * (sgn * 0.12f), rot * Quaternion.Euler(0, sgn * -45f, 0), new Vector3(0.09f, 0.02f, 0.36f), m);
        }

        // Socket notches on the building the UI is looking at (selected or hovered in build mode):
        // a green notch with an arrow pointing in for each input, an orange one pointing out for each
        // output, dimmer when a belt already uses it. Drawn for 0.4 s after the UI last asked.
        InstancedBatch notchIn, notchOut, notchUsed, arrowIn, arrowOut;
        // Set by MainBoot: true while the belt tool is in hand (every building shows its sockets).
        public static System.Func<bool> AllSockets;
        readonly List<UiSocket> socketScratch = new List<UiSocket>();
        readonly List<int> socketGone = new List<int>();
        // What ShowSockets drew last frame (the groupshake proof logs it per frame): buildings with notches, notches.
        public static int SocketBuildingsShown, SocketNotchesShown;
        void ShowSockets()
        {
            var ui = UiGameBridge.Current;
            if (ui == null) return;
            if (notchIn == null)
            {
                var cube = WorldKit.Primitive(PrimitiveType.Cube);
                // 19 Nov (Yassine: "Red is In, blue is Out and yellow is priority"): were green in and orange out.
                notchIn = new InstancedBatch(cube, WorldKit.Flat(SideIn), false);
                notchOut = new InstancedBatch(cube, WorldKit.Flat(SideOut), false);
                notchUsed = new InstancedBatch(cube, WorldKit.Flat(new Color(0.5f, 0.5f, 0.5f, 0.7f)), false);
                arrowIn = new InstancedBatch(cube, WorldKit.Flat(new Color(1f, 0.6f, 0.55f, 1f)), false);
                arrowOut = new InstancedBatch(cube, WorldKit.Flat(new Color(0.6f, 0.8f, 1f, 1f)), false);
            }
            notchIn.Clear(); notchOut.Clear(); notchUsed.Clear(); arrowIn.Clear(); arrowOut.Clear();
            socketGone.Clear();
            float now = Time.unscaledTime;
            int shownBuildings = 0, shownNotches = 0;
            foreach (var kv in UiGameBridge.Asked)
            {
                if (now - kv.Value > 0.4f) { socketGone.Add(kv.Key); continue; }
                if (!ui.SocketsOf(kv.Key, socketScratch)) continue;
                shownBuildings++; shownNotches += socketScratch.Count;
                foreach (var k in socketScratch)
                {
                    // side in degrees, 0 east and 90 north: the outward direction on the ground.
                    float a = k.angle * Mathf.Deg2Rad;
                    var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var at = WorldKit.ToWorld(k.pos.x, k.pos.y, 0.35f);
                    var turn = Quaternion.LookRotation(outward);
                    (k.free ? (k.input ? notchIn : notchOut) : notchUsed).Add(Matrix4x4.TRS(at, turn, new Vector3(0.7f, 0.25f, 0.35f)));
                    if (!k.free) continue;
                    // The arrow: two thin bars making a chevron, pointing in or out.
                    var dir = k.input ? -outward : outward;
                    var tip = at + outward * (k.input ? 0.1f : 0.55f) + Vector3.up * 0.15f;
                    var batch = k.input ? arrowIn : arrowOut;
                    foreach (var sgn in new[] { -1f, 1f })
                    {
                        var arm = Quaternion.LookRotation(dir) * Quaternion.Euler(0, sgn * 40f, 0);
                        batch.Add(Matrix4x4.TRS(tip - arm * Vector3.forward * 0.18f, arm, new Vector3(0.07f, 0.07f, 0.36f)));
                    }
                }
            }
            foreach (var id in socketGone) UiGameBridge.Asked.Remove(id);
            // With the belt tool in hand, every building on screen shows its ins and outs; the
            // answers are cached, so asking every frame costs one sim question per building per 0.5 s.
            if (AllSockets != null && AllSockets())
            {
                var s = runner.Cur;
                var view = WorldKit.GroundRect(rig.Cam);
                for (int i = 0; i < s.BuildingCount; i++)
                    if (view.Contains(new Vector2(s.BuildingX[i], s.BuildingY[i])) && !s.BuildingWrecked[i]) ui.TrySockets(s.BuildingId[i], socketScratch);
            }
            notchIn.Draw(); notchOut.Draw(); notchUsed.Draw(); arrowIn.Draw(); arrowOut.Draw();
            SocketBuildingsShown = shownBuildings; SocketNotchesShown = shownNotches;
        }
    }
}
