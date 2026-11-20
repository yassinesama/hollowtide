using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The Hearthfire: its base by level, its flame and light, its doors, and how it is shown. (Moved as they are out of WorldGame.cs, 20 Nov.)
    public sealed partial class WorldGame
    {
        // The core, a dummy 2 by 2 until the real one arrives (DESIGN.md, 5 Nov 13:40). It grows with its
        // level, placeholder art from the sets we have. Always a stone plinth with a tall standing stone
        // and a glowing crystal set in its top (Yassine, 5 Nov: no fire); then 2 a stone ring round it,
        // 3 iron braziers, 4 crystal lights, 5 banners. Each stage adds to the ones before.
        sealed class HearthLook
        {
            readonly Transform root;
            const float GemHeight = 3.5f;
            Transform gem;
            Light light;
            readonly Texture hexTex;

            // The oak core (Art/Models/oak/hearthfire.glb): its fence and its crystal on top, which turns.
            readonly bool oak;
            readonly Vector3 gemHome;

            Light MakeLight(Vector3 at)
            {
                var lg = new GameObject("light").transform;
                lg.SetParent(root, false);
                lg.position = at;
                var l = lg.gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.55f, 0.82f, 1f);
                return l;
            }

            public HearthLook(Transform root, Texture hexTex)
            {
                this.root = root;
                this.hexTex = hexTex;
                if (BuildFeelBase()) return;
                if (BuildBase()) return;
                var oakModel = Oak.Make(root, LookTable.BuildingWord(LookTable.BuildingWith("fire"), "model"));
                var oakGem = oakModel != null ? Oak.Find(oakModel.transform, "hearthfire_crystal") : null;
                if (oakGem != null)
                {
                    oak = true;
                    gem = oakGem;
                    gemHome = gem.localPosition;
                    light = MakeLight(gem.position);
                    return;
                }
                if (oakModel != null) UnityEngine.Object.Destroy(oakModel);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI * 2 / 9;
                    var r = new GameObject("rock").transform;
                    r.SetParent(root, false);
                    r.position = root.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.6f;
                    r.rotation = Quaternion.Euler(0, i * 40, 0);
                    WorldKit.Model(r, "World/Hex/rock_single_A", hexTex, Color.white, 0.8f);
                    stages[2].Add(r.gameObject);
                }
                var iron = new Color(0.27f, 0.28f, 0.32f);
                var glow = WorldKit.Flat(new Color(1f, 0.55f, 0.12f, 1f));
                var crystal = WorldKit.Flat(new Color(0.45f, 0.85f, 1f, 0.95f));
                foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    var corner = new Vector3(sx, 0, sz);
                    var brazier = new GameObject("brazier").transform;
                    brazier.SetParent(root, false);
                    brazier.position = root.position + corner * 1.3f;
                    WorldKit.Model(brazier, "World/Hex/barrel", hexTex, iron, 0.5f);
                    stages[3].Add(brazier.gameObject);
                    stages[3].Add(WorldKit.Box(root, brazier.position + Vector3.up * 0.62f, Quaternion.identity, new Vector3(0.3f, 0.18f, 0.3f), glow).gameObject);
                    var side = (sx * sz < 0 ? new Vector3(sx, 0, 0) : new Vector3(0, 0, sz)) * 1.75f;
                    stages[4].Add(WorldKit.Box(root, root.position + side + Vector3.up * 0.45f, Quaternion.Euler(0, 45, 0), new Vector3(0.24f, 0.9f, 0.24f), crystal).gameObject);
                    var banner = new GameObject("banner").transform;
                    banner.SetParent(root, false);
                    banner.position = root.position + corner * 1.8f;
                    WorldKit.Model(banner, "World/Hex/flag_red", hexTex, Color.white, 2.4f, true);
                    stages[5].Add(banner.gameObject);
                }
                var stone = WorldKit.Toon(new Color(0.56f, 0.56f, 0.6f));
                var dark = WorldKit.Toon(new Color(0.42f, 0.42f, 0.47f));
                var c0 = root.position;
                WorldKit.Box(root, c0 + Vector3.up * 0.15f, Quaternion.identity, new Vector3(2.5f, 0.3f, 2.5f), dark);
                WorldKit.Box(root, c0 + Vector3.up * 0.4f, Quaternion.identity, new Vector3(1.8f, 0.2f, 1.8f), stone);
                WorldKit.Box(root, c0 + Vector3.up * 1.2f, Quaternion.identity, new Vector3(0.95f, 1.4f, 0.95f), stone);
                WorldKit.Box(root, c0 + Vector3.up * 2.4f, Quaternion.identity, new Vector3(0.72f, 1.0f, 0.72f), dark);
                gem = WorldKit.Box(root, c0 + Vector3.up * GemHeight, Quaternion.identity, new Vector3(0.5f, 0.8f, 0.5f), WorldKit.Flat(new Color(0.45f, 0.9f, 1f, 1f))).transform;
                light = MakeLight(c0 + Vector3.up * GemHeight);
            }

            // ---- 16 Nov (Yassine): the main base, a tall wooden building that visibly takes in the belts, one look per level ----
            // KayKit Medieval Hexagon pieces (CC0, vendor/): 1 a hut, 2 a hall, 3 the hall on a stone base, 4 a tower over the hall,
            // 5 a keep. Every level has an open gate in the middle of each side with a plank lip in front, where belts plug in, so a
            // newcomer reads "bring everything here". Footprint 4 by 4 tiles. All five are made once and static batched (one draw per
            // material and level); Grow only switches which one shows. The crystal, small, floats over the roof of the level shown.
            GameObject[] levels;
            readonly float[] levelTop = new float[6];
            int levelShown = -1;
            const float Foot = 4f;   // tiles across, content's hearthfire "tiles"

            bool BuildBase()
            {
                if (ArtTable.Model("building_home_A_blue") == null && Resources.Load<GameObject>("Hex/building_home_A_blue") == null) return false;
                float tile = Hollowtide.Game.GameContent.TileSize, w = Foot * tile;
                var c0 = root.position;
                var wood = WorldKit.Toon(new Color(0.55f, 0.38f, 0.22f));
                var stone = WorldKit.Toon(new Color(0.56f, 0.56f, 0.6f));
                levels = new GameObject[6];
                var plank = WorldKit.Toon(new Color(0.72f, 0.52f, 0.3f));
                for (int lv = 1; lv <= 5; lv++)
                {
                    var lr = new GameObject("base level " + lv).transform;
                    lr.SetParent(root, false);
                    // 16 Nov, design after the first pictures: every level fills the 4 by 4 footprint and reads as THE main building from
                    // play height; wood dominant on 1 to 3 ("a tall wooden main base"), stone on 4 and 5.
                    // The floor: a timber deck on 1 and 2, a raised timber platform on posts on 3, the stone plinth on 4 and 5.
                    float floor;
                    if (lv <= 2) { WorldKit.Box(lr, c0 + Vector3.up * 0.15f, Quaternion.identity, new Vector3(w * 0.96f, 0.3f, w * 0.96f), wood); floor = 0.3f; }
                    else if (lv == 3)
                    {
                        WorldKit.Box(lr, c0 + Vector3.up * 0.95f, Quaternion.identity, new Vector3(w * 0.96f, 0.3f, w * 0.96f), wood);
                        foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                            WorldKit.Box(lr, c0 + new Vector3(sx * w * 0.42f, 0.4f, sz * w * 0.42f), Quaternion.identity, new Vector3(0.35f, 0.8f, 0.35f), wood);
                        floor = 1.1f;
                    }
                    else { WorldKit.Box(lr, c0 + Vector3.up * 0.3f, Quaternion.identity, new Vector3(w * 0.96f, 0.6f, w * 0.96f), stone); floor = 0.6f; }
                    GameObject Piece(string file, float size, float y, float turn = 0f)
                    {
                        var t = new GameObject(file).transform;
                        t.SetParent(lr, false);
                        t.position = c0 + Vector3.up * y;
                        t.rotation = Quaternion.Euler(0f, turn, 0f);
                        return WorldKit.Model(t, "Hex/" + file, hexTex, Color.white, size, false, 3f, true);
                    }
                    float Top() { var bb = WorldKit.Bounds(lr); return bb.max.y - c0.y; }
                    switch (lv)
                    {
                        case 1: Piece("building_home_A_blue", w * 0.9f, floor); break;
                        case 2: Piece("building_tavern_blue", w * 0.92f, floor); break;
                        case 3: Piece("building_tavern_blue", w * 0.92f, floor); Piece("building_home_A_blue", w * 0.5f, Top() - 0.3f, 90f); break;
                        case 4: Piece("building_tower_base_blue", w * 0.92f, floor); Piece("building_tower_A_blue", w * 0.6f, Top() - 0.05f); break;
                        default: Piece("building_castle_blue", w * 0.96f, floor); break;
                    }
                    float top = Top();
                    // The four belt doorways (design: "a clear doorway, the lip a full tile out, seen from play height on all four sides"):
                    // two posts and a lintel at the middle of each side, and a plank lip a whole tile long sticking out on the ground.
                    var frame = lv <= 3 ? wood : stone;
                    for (int side = 0; side < 4; side++)
                    {
                        var outv = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                        var across = new Vector3(outv.z, 0f, -outv.x);
                        var edge = c0 + outv * (w * 0.5f);
                        float doorW = tile * 1.1f, doorH = 1.9f;
                        foreach (float sgn in new[] { -1f, 1f })
                            WorldKit.Box(lr, edge + across * (sgn * (doorW * 0.5f + 0.12f)) + Vector3.up * (doorH * 0.5f), Quaternion.LookRotation(outv), new Vector3(0.24f, doorH, 0.3f), frame);
                        WorldKit.Box(lr, edge + Vector3.up * (doorH + 0.12f), Quaternion.LookRotation(outv), new Vector3(doorW + 0.5f, 0.24f, 0.3f), frame);
                        WorldKit.Box(lr, edge + outv * (tile * 0.5f) + Vector3.up * 0.05f, Quaternion.LookRotation(outv), new Vector3(doorW, 0.1f, tile), plank);
                    }
                    // 16 Nov, the abbey sketch's "tattered prayer banners beside the bonfire": two red banners on poles flanking the
                    // south doorway, on every level (the KayKit dungeon banner, plain red over our toon).
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        var bn = new GameObject("banner").transform;
                        bn.SetParent(lr, false);
                        bn.position = c0 + new Vector3(sgn * (tile * 1.1f + 0.6f), 0f, -(w * 0.5f + 0.5f));
                        bn.rotation = Quaternion.Euler(0f, 180f, 0f);
                        WorldKit.Model(bn, "Decor/banner_patternA_red", null, new Color(0.75f, 0.12f, 0.1f), 2.4f, true, 3f, true);
                    }
                    levelTop[lv] = top;
                    levels[lv] = lr.gameObject;
                    // 16 Nov, first pictures: the buildings did not show while the gates did. Static batching is left out until that is
                    // understood (a handful of renderers per level costs nothing); each level says what it holds, for the check log.
                    var parts = new List<string>();
                    foreach (var rd in lr.GetComponentsInChildren<Renderer>(true))
                        parts.Add($"{rd.name} {(rd.enabled ? "on" : "off")} {rd.bounds.size.x:0.0}x{rd.bounds.size.y:0.0}x{rd.bounds.size.z:0.0} at {rd.bounds.center - c0} {(rd.sharedMaterial != null ? rd.sharedMaterial.shader.name : "no material")}{(rd is MeshRenderer && rd.GetComponent<MeshFilter>()?.sharedMesh == null ? " NO MESH" : "")}");
                    Debug.Log($"base look: level {lv}: {parts.Count} renderers: " + string.Join("; ", parts));
                    lr.gameObject.SetActive(false);
                }
                gem = WorldKit.Box(root, c0 + Vector3.up * (levelTop[1] + 0.6f), Quaternion.identity, new Vector3(0.35f, 0.55f, 0.35f), WorldKit.Flat(new Color(0.45f, 0.9f, 1f, 1f))).transform;
                light = MakeLight(gem.position);
                Debug.Log($"base look: 5 levels, tops {levelTop[1]:0.0} {levelTop[2]:0.0} {levelTop[3]:0.0} {levelTop[4]:0.0} {levelTop[5]:0.0} m");
                return true;
            }

            // 18 Nov (feel f26c0bf4, design: wire it now): feel's main base, hearthfire_base_1/2/3, one per base level (3 and up: the
            // third). 24 bays round its 6 m sides, each a wall or a roll-up door: a bay is a door exactly where a belt tile ends at it
            // or leaves from it; its door rolls up over 0.5 s when the belt joins and down when it goes. The crystal and the light sit at
            // hearthfire_fire; the flame cones flicker. Bay order (feel): north k west to east, east north to south, south east to west,
            // west south to north, k 0 to 5 at -2.5 to 2.5 m.
            sealed class Bay { public Transform Wall, Frame, Tread, Door; public float Open; public Vector3 DoorRest; }
            // The door slides along its local y, open at DoorLift.
            // Round 4 (feel 7db47887, 18 Nov): the foot is 2.5 m with no room above a doorway, so the door slides DOWN into a slot under
            // the sill: closed 0, open -2.1.
            public const float DoorLift = -2.1f;
            GameObject[] feelLevels;
            readonly SeeThrough[] feelSee = new SeeThrough[4];
            // Round 4: the parts that fade, by name: hearthfire_upper (above the foot) and the foot's four sides, n e s w (doors kept solid).
            readonly SeeThrough[] feelUpper = new SeeThrough[4];
            readonly SeeThrough[,] feelSide = new SeeThrough[4, 4];
            readonly float[] feelTop = new float[4];
            readonly Dictionary<string, Bay>[] feelBays = new Dictionary<string, Bay>[4];
            readonly Transform[] feelFire = new Transform[4], feelFlame = new Transform[4];
            readonly HashSet<string> doorsWanted = new HashSet<string>();
            readonly HashSet<string> doorsAllowed = new HashSet<string>();
            public int DoorsOpen { get; private set; }
            static readonly string[] Sides = { "n", "e", "s", "w" };

            bool BuildFeelBase()
            {
                if (ArtTable.Model("hearthfire_base_1") == null) return false;
                feelLevels = new GameObject[4];
                for (int lv = 1; lv <= 3; lv++)
                {
                    string file = "hearthfire_base_" + lv;
                    if (ArtTable.Model(file) == null) file = "hearthfire_base_1";
                    var go = Oak.Make(root, file, Oak.Tread());
                    if (go == null) continue;
                    var bays = feelBays[lv] = new Dictionary<string, Bay>();
                    foreach (var side in Sides)
                        for (int k = 0; k < 6; k++)
                        {
                            string key = side + k;
                            var bay = new Bay { Wall = Oak.Find(go.transform, "hearthfire_wall_" + key), Frame = Oak.Find(go.transform, "hearthfire_bay_" + key), Tread = Oak.Find(go.transform, "hearthfire_bay_" + key + "_tread"), Door = Oak.Find(go.transform, "hearthfire_door_" + key) };
                            if (bay.Wall == null && bay.Door == null) continue;
                            if (bay.Door != null) bay.DoorRest = bay.Door.localPosition;
                            bays[key] = bay; SetBay(bay, false);
                        }
                    feelFire[lv] = Oak.Find(go.transform, "hearthfire_fire");
                    feelFlame[lv] = Oak.Find(go.transform, "hearthfire_flame");
                    feelSee[lv] = new SeeThrough(go);
                    var upper = Oak.Find(go.transform, "hearthfire_upper");
                    if (upper != null)
                    {
                        // The upper part and the frame (corner posts, the timber belt) fade together.
                        var up = new List<Renderer>(upper.GetComponentsInChildren<Renderer>(true));
                        var frame = Oak.Find(go.transform, "hearthfire_frame");
                        if (frame != null) up.AddRange(frame.GetComponentsInChildren<Renderer>(true));
                        feelUpper[lv] = new SeeThrough(up.ToArray());
                        // 18 Nov pass (design: too weak at level 1): a side is its foot part and its bays' walls and frames
                        // (hearthfire_wall_<side><k>, hearthfire_bay_<side><k>); never a door or a belt tread.
                        for (int sd = 0; sd < 4; sd++)
                        {
                            var keep = new List<Renderer>();
                            var part = Oak.Find(go.transform, "hearthfire_foot_" + Sides[sd]);
                            if (part != null) foreach (var r in part.GetComponentsInChildren<Renderer>(true)) keep.Add(r);
                            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                            {
                                string n = r.name;
                                for (var t = r.transform; t != null && t != go.transform; t = t.parent) if (t.name.StartsWith("hearthfire_wall_" + Sides[sd]) || (t.name.StartsWith("hearthfire_bay_" + Sides[sd]) && !t.name.EndsWith("_tread"))) { if (!n.StartsWith("hearthfire_door_") && !n.EndsWith("_tread") && !keep.Contains(r)) keep.Add(r); break; }
                            }
                            if (keep.Count > 0) feelSide[lv, sd] = new SeeThrough(keep.ToArray());
                        }
                    }
                    float top = 0f; foreach (var r in go.GetComponentsInChildren<Renderer>(true)) top = Mathf.Max(top, r.bounds.max.y - root.position.y);
                    feelTop[lv] = top;
                    feelLevels[lv] = go; go.SetActive(false);
                }
                var at = feelFire[1] != null ? feelFire[1].position : root.position + Vector3.up * 2.7f;
                gem = WorldKit.Box(root, at + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0.35f, 0.55f, 0.35f), WorldKit.Flat(new Color(0.45f, 0.9f, 1f, 1f) * 2.2f)).transform;   // brighter than 1: it blooms (the look pass)
                light = MakeLight(at);
                Debug.Log($"base look: feel's main base, bays {feelBays[1]?.Count ?? 0} on level 1");
                return true;
            }

            static void SetBay(Bay b, bool door)
            {
                if (b.Wall != null && b.Wall.gameObject.activeSelf == door) b.Wall.gameObject.SetActive(!door);
                foreach (var t in new[] { b.Frame, b.Tread, b.Door }) if (t != null && t.gameObject.activeSelf != door) t.gameObject.SetActive(door);
            }

            // The bays a belt ends at or leaves from: a belt tile just outside a side, its in or out side facing the base.
            void WantedDoors(RenderSnapshot s)
            {
                doorsWanted.Clear();
                float hx = s.HearthX, hy = s.HearthY;
                for (int i = 0; i < s.BeltCount; i++)
                {
                    float dx = s.BeltPosX[i] - hx, dy = s.BeltPosY[i] - hy;
                    int toward = -1; string side = null; float along = 0f;
                    if (dy > 3f && dy < 4f && Mathf.Abs(dx) < 3f) { side = "n"; toward = 2; along = dx + 2.5f; }
                    else if (dx > 3f && dx < 4f && Mathf.Abs(dy) < 3f) { side = "e"; toward = 3; along = 2.5f - dy; }
                    else if (dy < -3f && dy > -4f && Mathf.Abs(dx) < 3f) { side = "s"; toward = 0; along = 2.5f - dx; }
                    else if (dx < -3f && dx > -4f && Mathf.Abs(dy) < 3f) { side = "w"; toward = 1; along = dy + 2.5f; }
                    if (side == null || (s.BeltOut[i] != toward && s.BeltIn[i] != toward)) continue;
                    int k = Mathf.Clamp(Mathf.RoundToInt(along), 0, 5);
                    doorsWanted.Add(side + k);
                }
                // sim 842ef9e6: the base's own door tiles (a belt links only on those). When the sim lists them, only those bays open.
                if (s.DoorCount > 0)
                {
                    doorsAllowed.Clear();
                    for (int d = 0; d < s.DoorCount; d++)
                    {
                        float ex = s.DoorX[d] - hx, ey = s.DoorY[d] - hy; int sd = s.DoorSide[d];
                        string side = sd == 0 ? "n" : sd == 1 ? "e" : sd == 2 ? "s" : "w";
                        float along = sd == 0 ? ex + 2.5f : sd == 1 ? 2.5f - ey : sd == 2 ? 2.5f - ex : ey + 2.5f;
                        doorsAllowed.Add(side + Mathf.Clamp(Mathf.RoundToInt(along), 0, 5));
                    }
                    doorsWanted.IntersectWith(doorsAllowed);
                }
            }

            // 18 Nov (design): the upper part, above the doors, turns see through while the hero, the pointer (and the placing ghost
            // under it) or the selected thing is behind the base from the camera; the foot and doors stay solid.
            public const float SeeThroughFoot = 2.5f;   // round 4: the foot is 2.5 m
            public bool SeenThrough { get; private set; }
            void SeeThroughBase(RenderSnapshot s, int lv)
            {
                var see = feelSee[lv];
                if (see == null) return;
                var cam = Camera.main;
                var c = root.position; float foot = c.y + SeeThroughFoot, top = c.y + Mathf.Max(feelTop[lv], SeeThroughFoot + 1f);
                const float half = 3.2f;
                bool Behind(Vector3 p) => SeeThrough.Hides(cam, c, half, foot, top, p);
                bool want = false;
                if (s.HeroState != RenderSnapshot.HeroDead) want = Behind(WorldKit.ToWorld(s.HeroX, s.HeroY, 1f));
                var sel = SelectedAt?.Invoke();
                if (!want && sel.HasValue) want = Behind(WorldKit.ToWorld(sel.Value.x, sel.Value.y, 1f));
                if (!want && cam != null && Application.isFocused)
                {
                    var ray = cam.ScreenPointToRay(Input.mousePosition);
                    if (Mathf.Abs(ray.direction.y) > 0.01f)
                    {
                        var g = ray.origin + ray.direction * ((c.y - ray.origin.y) / ray.direction.y);
                        if (Mathf.Abs(g.x - c.x) > half || Mathf.Abs(g.z - c.z) > half) want = Behind(g + Vector3.up * 0.5f);
                    }
                }
                for (int k = 1; k <= 3; k++) if (k != lv)
                {
                    feelSee[k]?.Step(false, foot); feelUpper[k]?.Step(false, SeeThrough.Whole);
                    for (int sd = 0; sd < 4; sd++) feelSide[k, sd]?.Step(false, SeeThrough.Whole);
                }
                if (feelUpper[lv] == null) { see.Step(want, foot); SeenThrough = see.Amount > 0.5f; return; }
                // Round 4 parts (feel): the upper part whole, and the three foot sides not facing the camera (looking north: n, e, w).
                feelUpper[lv].Step(want, SeeThrough.Whole);
                int front = -1; float best = float.MinValue;
                if (cam != null)
                {
                    var to = cam.transform.position - c;
                    var outward = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };   // n e s w (map y is world z)
                    for (int sd = 0; sd < 4; sd++) { float d = Vector3.Dot(outward[sd], to); if (d > best) { best = d; front = sd; } }
                }
                for (int sd = 0; sd < 4; sd++) feelSide[lv, sd]?.Step(want && sd != front, SeeThrough.Whole);
                SeenThrough = feelUpper[lv].Amount > 0.5f;
            }

            void FeelShow(RenderSnapshot s, float t)
            {
                int lv = Mathf.Clamp(CoreStage > 0 ? CoreStage : s.HearthLevel, 1, 3);
                if (feelLevels[lv] == null) lv = 1;
                if (lv != levelShown)
                {
                    levelShown = lv;
                    for (int k = 1; k <= 3; k++) if (feelLevels[k] != null) feelLevels[k].SetActive(k == lv);
                }
                WantedDoors(s);
                SeeThroughBase(s, lv);
                DoorsOpen = 0;
                var bays = feelBays[lv];
                if (bays != null)
                    foreach (var kv in bays)
                    {
                        var b = kv.Value; bool want = doorsWanted.Contains(kv.Key);
                        b.Open = Mathf.MoveTowards(b.Open, want ? 1f : 0f, Time.deltaTime * 2f);   // 0.5 s up or down, also while paused
                        SetBay(b, want || b.Open > 0.001f);
                        if (b.Door != null) b.Door.localPosition = b.DoorRest + Vector3.up * (DoorLift * b.Open);   // round 4: slides down into the sill
                        if (b.Open > 0.99f) DoorsOpen++;
                    }
                var fire = feelFire[lv] != null ? feelFire[lv].position : root.position + Vector3.up * 2.7f;
                gem.gameObject.SetActive(s.HearthLit);
                gem.position = fire + Vector3.up * (0.6f + Mathf.Sin(t * 1.4f) * 0.06f);
                gem.rotation = Quaternion.Euler(0, t * 25f, 0) * Quaternion.Euler(35f, 0, 35f);
                if (feelFlame[lv] != null)
                {
                    feelFlame[lv].gameObject.SetActive(s.HearthLit);
                    float f = 1f + 0.08f * Mathf.Sin(t * 11f) + 0.05f * Mathf.Sin(t * 17.3f);
                    feelFlame[lv].localScale = new Vector3(1f, f, 1f);
                    feelFlame[lv].localRotation = Quaternion.Euler(0f, t * 30f, 0f);
                }
                light.transform.position = fire + Vector3.up * 0.4f;
                light.color = new Color(1f, 0.62f, 0.3f);
                light.intensity = s.HearthLit ? 0.8f + s.HearthLevel * 0.12f + Mathf.Sin(t * 9f) * 0.08f : 0f;
                light.range = 4f + s.HearthLevel * 1f;
            }

            void ShowLevel(int level)
            {
                level = Mathf.Clamp(level, 1, 5);
                if (level == levelShown) return;
                levelShown = level;
                for (int k = 1; k <= 5; k++) if (levels[k] != null) levels[k].SetActive(k == level);
            }

            // What each level adds; index is the level.
            readonly List<GameObject>[] stages = { null, null, new List<GameObject>(), new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
            int stageShown = -1;

            void ShowStage(int level)
            {
                if (level == stageShown) return;
                stageShown = level;
                for (int k = 2; k < stages.Length; k++) foreach (var g in stages[k]) g.SetActive(level >= k);
            }

            public void Show(RenderSnapshot s)
            {
                float t = Time.time;
                if (feelLevels != null) { FeelShow(s, t); return; }
                if (levels != null)
                {
                    int lv = CoreStage > 0 ? CoreStage : s.HearthLevel;
                    ShowLevel(lv);
                    gem.gameObject.SetActive(s.HearthLit);
                    float y = levelTop[Mathf.Clamp(lv, 1, 5)] + 0.6f + Mathf.Sin(t * 1.4f) * 0.06f;
                    gem.position = root.position + Vector3.up * y;
                    gem.rotation = Quaternion.Euler(0, t * 25f, 0) * Quaternion.Euler(35f, 0, 35f);
                    light.transform.position = gem.position;
                    light.intensity = s.HearthLit ? 0.7f + s.HearthLevel * 0.12f + Mathf.Sin(t * 1.4f) * 0.08f : 0f;
                    light.range = 3.5f + s.HearthLevel * 1f;
                    return;
                }
                ShowStage(CoreStage > 0 ? CoreStage : s.HearthLevel);
                // The crystal turns and breathes while the core lives; out, it is gone.
                gem.gameObject.SetActive(s.HearthLit);
                if (oak)
                {
                    gem.localPosition = gemHome + Vector3.up * (Mathf.Sin(t * 1.4f) * 0.06f);
                    gem.localRotation = Quaternion.Euler(0, t * 25f, 0);
                }
                else
                {
                    gem.position = root.position + Vector3.up * (GemHeight + Mathf.Sin(t * 1.4f) * 0.06f);
                    gem.rotation = Quaternion.Euler(0, t * 25f, 0) * Quaternion.Euler(35f, 0, 35f);
                }
                // 11 Nov (design, after the night base picture): the toon shader turns this light into two hard bands, so at
                // 15 m and full strength it laid a flat yellow disc over the base; about half the reach and low strength now.
                light.intensity = s.HearthLit ? 0.7f + s.HearthLevel * 0.12f + Mathf.Sin(t * 1.4f) * 0.08f : 0f;
                light.range = 3.5f + s.HearthLevel * 1f;
            }
        }
    }
}
