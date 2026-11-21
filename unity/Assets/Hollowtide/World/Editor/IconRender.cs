using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Bridge;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hollowtide.World.Editor
{
    // Pictures of the real models for the UI: every building, wall, belt piece, splitter and item,
    // drawn once with the game's camera angle and toon material into 128 px PNGs with a transparent
    // background. shift-ui loads them by name from UI/Resources/Icons/Buildings/<kind>.png and
    // UI/Resources/Icons/Items/<item>.png. Run it again (make icons) whenever a model changes.
    public static class IconRender
    {
        const int Size = 128, Supersample = 2;
        const string Root = "Assets/Hollowtide/UI/Resources/Icons";

        [MenuItem("Hollowtide/Render icons")]
        public static void All()
        {
            var content = ContentSource.LoadAll();
            // 16 Nov (ui: the run wrote plank, gate_plank and sawmill again): kinds the wood merge removed, or content marks "retired", get no icon; the game keeps
            // their models only so an old save still draws.
            Retired.Clear(); ShotThisRun.Clear();
            // 18 Nov: planks, the sawmill and the plank wall are back (content 77b3db4); only content's own "retired" rows are skipped now.
            foreach (var file in new[] { "buildings", "items" })
                if (content.TryGetValue(file, out var text))
                {
                    var j = JObject.Parse(text);
                    foreach (var p in j.Properties()) if (p.Value is JObject o && (bool?)o["retired"] == true) Retired.Add(p.Name);
                    if (j["walls"] is JObject walls) foreach (var p in walls.Properties()) if (p.Value is JObject o && (bool?)o["retired"] == true) Retired.Add(p.Name);
                }
            var hexTex = ArtTable.Texture("hexagons_medieval");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var stage = new GameObject("icon stage").transform;
            var cam = MakeCamera();
            var sun = new GameObject("sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            sun.intensity = 1.2f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            // The game's toon shader reads its own globals, not Unity's ambient: set them as at noon in summer, or a creature
            // icon is lit by the sun alone (hard bright tops, black sides) and whatever winter or night was left set (11 Nov).
            Shader.SetGlobalColor("_HollowtideAmbient", new Color(0.36f, 0.4f, 0.47f));
            Shader.SetGlobalFloat("_HollowtideSnow", 0f);
            Shader.SetGlobalFloat("_HollowtideNight", 0f);

            int made = 0;
            var buildings = Path.Combine(Root, "Buildings");
            var items = Path.Combine(Root, "Items");
            Directory.CreateDirectory(buildings);
            Directory.CreateDirectory(items);

            foreach (var (kind, file, tint) in WorldGame.BuildingModels())
                made += Shoot(cam, stage, Path.Combine(buildings, kind + ".png"), r => WorldKit.Model(r, "World/Hex/" + file, hexTex, tint, 2.4f));
            foreach (var (kind, file, _) in WorldGame.WallModels())
                made += Shoot(cam, stage, Path.Combine(buildings, kind + ".png"), r => WallRow(r, file, hexTex));
            made += Shoot(cam, stage, Path.Combine(buildings, "belt.png"), Belt);
            made += Shoot(cam, stage, Path.Combine(buildings, "splitter.png"), Splitter);
            made += Shoot(cam, stage, Path.Combine(buildings, "lumber_camp.png"), r => WorldGame.CampLook(r, hexTex, 2.4f, true));
            made += Shoot(cam, stage, Path.Combine(buildings, "mine.png"), r => WorldKit.Model(r, "World/Hex/building_mine_blue", hexTex, Color.white, 2.4f));
            made += Shoot(cam, stage, Path.Combine(buildings, "belt_merge.png"), r => WorldGame.MergeLook(r, hexTex, 1.1f));
            made += Shoot(cam, stage, Path.Combine(buildings, "sawmill.png"), r => WorkBenches.Sawmill(r, 2.4f));
            made += Shoot(cam, stage, Path.Combine(buildings, "mason.png"), r => WorkBenches.Mason(r, 2.4f));
            made += Shoot(cam, stage, Path.Combine(buildings, "unloader.png"), r => WorkBenches.Unloader(r, 2.4f));
            made += Shoot(cam, stage, Path.Combine(buildings, "plank.png"), PlankRow);
            // Content's oak pieces with no hex look (design, 9 Nov): the overflow junction and a water belt piece, as built.
            if (Oak.Has("belt_overflow")) made += Shoot(cam, stage, Path.Combine(buildings, "belt_overflow.png"), r => Oak.Make(r, "belt_overflow", Oak.Tread()));   // the treads take the slats, not the palette (content, 9 Nov)
            // The owed building icons (content's audit, 13 Nov): content's oak models as the game builds them, each only when its
            // file is in. The gates as one piece of their wall (made GateMade long), the bridge with the belt treads.
            foreach (var kind in new[] { "ballista_mast", "harpoon_pier", "hearthfire", "gate_plank", "gate_stone" })
                if (Oak.Has(kind)) { string k = kind; made += Shoot(cam, stage, Path.Combine(buildings, k + ".png"), r => Oak.Make(r, k)); }
                else Debug.LogWarning("icons: no oak model for " + kind + ", icon still owed");
            // 17 Nov (the volley tower's "?" on the bar): every content building with a model file of its own name and no icon yet gets
            // one from that file, as the game draws it. A new row and its file need no line here.
            if (content.TryGetValue("buildings", out var btext))
                foreach (var p in JObject.Parse(btext).Properties())
                {
                    string k = p.Name;
                    // 19 Nov (Yassine: the new buildings show no picture): a "?" tile left by an earlier run counts as no icon.
                    // 19 Nov (Yassine: the new buildings show no picture; the "?" files ui left were not byte for byte ours): every content
                    // building with its own model file is shot, unless this run already drew it another way above.
                    if (Retired.Contains(k) || !(p.Value is JObject) || !Oak.Has(k) || ShotThisRun.Contains(Path.Combine(buildings, k + ".png"))) continue;
                    // 19 Nov (design: the belt gate and filter icons showed the palette as rainbow squares): a belt block's tread takes the
                    // belts' tread as in the game, and only its shut or lit state shows (its _open and _off parts hidden).
                    bool belt = k.StartsWith("belt_");
                    made += Shoot(cam, stage, Path.Combine(buildings, k + ".png"), r => ShutState(belt ? Oak.Make(r, k, Oak.Tread()) : Oak.Make(r, k)));
                }
                // 20 Nov (design: the Upgrade button shows the next step's picture): one icon per ladder step, named as the screens read
                // it: the step's own model name, or <kind>_<material> for a stone or iron step; drawn from the model the world draws
                // that step with (its "model", else the kind's _stone or _iron file). A step drawn by no model of its own is listed.
                foreach (var p in JObject.Parse(btext).Properties())
                {
                    if (Retired.Contains(p.Name) || !(p.Value is JObject row) || !(row["tiers"] is JArray tiers)) continue;
                    foreach (var tier in tiers)
                    {
                        string model = (string)tier["model"], material = (string)tier["material"];
                        string name = model ?? (material != null ? p.Name + "_" + material : null);
                        string file = model ?? (material != null ? WorldGame.LevelFile(p.Name, "_" + material) : null);
                        if (name == null) continue;
                        if (file == null || !Oak.Has(file))
                        {
                            // 20 Nov (design): a step with no model of its own shows what the game draws for it: the level before (an
                            // iron step: the stone model when there is one; else the building's own look), so the button matches the game.
                            string before = material == "iron" && WorldGame.LevelFile(p.Name, "_stone") is string sf ? p.Name + "_stone" : p.Name;
                            string from = Path.Combine(buildings, before + ".png"), to = Path.Combine(buildings, name + ".png");
                            if (File.Exists(from)) { File.Copy(from, to, true); made++; Debug.Log("icons: ladder step " + name + " has no model of its own: the icon of " + before + ", as the game draws it"); }
                            else Debug.LogWarning("icons: ladder step " + name + ": no model and no icon of " + before + " to show");
                            continue;
                        }
                        string f = file;
                        made += Shoot(cam, stage, Path.Combine(buildings, name + ".png"), r => ShutState(Oak.Make(r, f)));
                    }
                }
                // 19 Nov (design: the stick and point makers looked the same at button size): their product in the corner.
                // The product's own model (feel's item_<name>), shot alone into a scratch picture: the item icons are plain discs (00:21 run).
                foreach (var (maker, product) in new[] { ("stick_maker", "item_stick"), ("point_maker", "item_stone_point") })
                {
                    string tmp = Path.Combine(Path.GetTempPath(), "hollowtide-badge-" + product + ".png"), f = product;
                    if (Oak.Has(f) && Shoot(cam, stage, tmp, r => Oak.Make(r, f)) > 0) Badge(Path.Combine(buildings, maker + ".png"), tmp);
                    else Debug.LogWarning("icons: no model " + f + " for the " + maker + " badge");
                }
            // 18 Nov (feel d7aaf6fe, ca479056; design): feel's walls by the sim's wall kinds, each file showing only its whole look (a
            // segment's _fresh part; a gate's frame, closed doors and bar, no _hurt or _ruin). Last, so they win over the older shots above.
            foreach (var (kind, file, gate) in new[] { ("palisade", "palisade", false), ("plank", "wall_plank", false), ("stone", "wall_stone", false), ("reinforced", "wall_reinforced", false),
                                                       ("gate", "gate", true), ("gate_plank", "gate_plank", true), ("gate_stone", "gate_stone", true), ("gate_reinforced", "gate_reinforced", true) })
            {
                if (Retired.Contains(kind) || !Oak.Has(file)) continue;
                string f = file; bool g = gate;
                made += Shoot(cam, stage, Path.Combine(buildings, kind + ".png"), r => FeelWall(r, f, g));
            }
            // 19 Nov (ui): the stake trap's picture was a flat drawing; its model as the game lays it.
            if (Oak.Has("stake_trap")) made += Shoot(cam, stage, Path.Combine(buildings, "stake_trap.png"), r => Oak.Make(r, "stake_trap"));
            if (Oak.Has("belt_bridge")) made += Shoot(cam, stage, Path.Combine(buildings, "belt_bridge.png"), r => Oak.Make(r, "belt_bridge", Oak.Tread()));
            else Debug.LogWarning("icons: no oak model for belt_bridge, icon still owed");
            if (Oak.Has("belt_water_straight")) made += Shoot(cam, stage, Path.Combine(buildings, "belt_water.png"), r => Oak.Make(r, "belt_water_straight", Oak.Tread()));

            var colors = content.TryGetValue("items", out var it) ? JObject.Parse(it) : new JObject();
            foreach (var p in colors.Properties())
            {
                var c = WorldGame.Hex((string)p.Value["color"], Color.grey);
                string item = p.Name;
                made += Shoot(cam, stage, Path.Combine(items, item + ".png"), r => Item(r, item, c, hexTex), true);
            }

            // Every enemy of the content, ONE loop (19 Nov, shift-audit: three hand written name lists before, and a new monster got no
            // picture until someone added its name). Its body is made the way the game draws it (EnemyPicture) and photographed as a
            // PORTRAIT: from the front, a bit to the side, like the hero and the units (Yassine: "the icon by default should be a photo
            // from the front a bit on the side"). A kind nothing can draw is the "?" tile, which `make things` refuses.
            var enemiesDir = Path.Combine(Root, "Enemies");
            Directory.CreateDirectory(enemiesDir);
            var skel = Resources.Load<Texture2D>("Characters/skeleton_texture");
            if (content.TryGetValue("enemies", out var et))
                foreach (var p in JObject.Parse(et).Properties())
                {
                    string kind = p.Name, path = Path.Combine(enemiesDir, kind + ".png");
                    if (kind.StartsWith("_") || !(p.Value is JObject)) continue;
                    var make = EnemyPicture(stage, kind, skel);
                    if (make == null) { made += Unknown(path); Debug.Log("icons: no look for enemy " + kind + ", drawn as ?"); continue; }
                    made += ShootPortrait(cam, stage, path, make, (string)p.Value["portrait"] == "face");
                }

            // The skull junk item (feel's item_skull), its own model: ui's belt and card picture of it.
            if (Oak.Has("item_skull")) made += Shoot(cam, stage, Path.Combine(items, "skull.png"), r => Oak.Make(r, "item_skull"));
            else Debug.LogWarning("icons: no model item_skull");

            // Our units for ui's cooking ring (content and design, 9 Nov): the same bodies and tints as WorldGame's unit look.
            var unitsDir = Path.Combine(Root, "Units");
            Directory.CreateDirectory(unitsDir);
            foreach (var (name, model, texName, tint) in new[]
            {
                ("archer", "Characters/RogueHooded", "Characters/rogue_texture", Color.white),
                ("knight", "Characters/Knight", "Characters/knight_texture", Color.white),
                ("pyromancer", "Characters/Mage", "Characters/mage_texture", new Color(1.4f, 0.5f, 0.25f)),
            })
            {
                var unitTex = Resources.Load<Texture2D>(texName);
                made += ShootFace(cam, stage, Path.Combine(unitsDir, name + ".png"), r => WorldKit.Model(r, model, unitTex, tint, 2f, true));
            }
            // The hero for the multi selection panel (content, 13 Nov): as HeroLook draws him, same camera and size as the units.
            made += ShootFace(cam, stage, Path.Combine(unitsDir, "hero.png"), HeroBody);
            // 16 Nov (ui, "the image of the axe or crossbow"): the hero's close weapon alone, the 1H axe he really holds.
            made += Shoot(cam, stage, Path.Combine(unitsDir, "hero_sword.png"), HeroAxe, true);

            // The ruin sign: the destroyed building model.
            made += Shoot(cam, stage, Path.Combine(buildings, "ruin.png"), r => WorldKit.Model(r, "World/Hex/building_destroyed", hexTex, Color.white, 2.4f));

            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            AssetDatabase.Refresh();
            Debug.Log($"icons: {made} pictures written under {Root}");
        }

        // How the game draws an enemy kind, for its picture; null when nothing draws it. In the game's own order: a posed kind (its
        // pose table has a present block) in the first pose of its move cycle; a creature model; a boss; the crowd's body.
        static Func<Transform, GameObject> EnemyPicture(Transform stage, string kind, Texture2D skel)
        {
            if (PosedLook.HasPresent(kind))
            {
                var look = PosedLook.Load(kind);
                string prefix = look?.Present?["cycle"]?["poses"] != null ? (string)look.Present["cycle"]["poses"] : null;
                if (look != null && prefix != null)
                {
                    string first = null;
                    foreach (var pose in look.Poses) if (pose.StartsWith(prefix) && (first == null || string.CompareOrdinal(pose, first) < 0)) first = pose;
                    if (first != null)
                    {
                        var bodyMat = new Material(CreatureLook.FlippedPalette());
                        var glowMat = WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f));
                        return r => { var b = look.Make(r, bodyMat, glowMat); look.Pose(b, first, first, 0f); return b.Root; };
                    }
                }
            }
            if (System.Array.IndexOf(CreatureLook.Names, kind) >= 0 && ArtTable.Model(kind) != null) return r => CreatureLook.Picture(r, kind);
            if (BossLook.Picture(stage, kind) is GameObject probe) { UnityEngine.Object.DestroyImmediate(probe); return r => BossLook.Picture(r, kind); }
            if (kind == "exploder") return r => ExploderPicture(r, skel);   // a crowd body with a prop on it: its own code until props are data
            var (model, tint) = EnemyBody(kind);
            if (model != null) return r => Idle(WorldKit.Model(r, model, skel, tint, 2f, true));
            if (ArtTable.Model(kind) != null) return r => CreatureLook.Picture(r, kind);
            return null;
        }

        // 19 Nov (content dd674423): the exploder, the bat's body on the ground with feel's TNT belt on it.
        static GameObject ExploderPicture(Transform r, Texture2D skel)
        {
            var body = WorldKit.Model(r, "Characters/Skeleton_Rogue", skel, new Color(0.45f, 0.35f, 0.6f), 2f, true);
            var tnt = ArtTable.Model("exploder_tnt");
            if (body != null && tnt != null)
            {
                var b = WorldKit.Bounds(body.transform);
                var t = UnityEngine.Object.Instantiate(tnt, r, false);
                // The prop is made in the rig's unscaled root space, hood top at 2.31: scaled to the drawn body's height.
                t.transform.localScale = Vector3.one * (b.size.y / 2.31f);
                t.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                t.transform.rotation = body.transform.rotation;
                foreach (var rr in t.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new Material[rr.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = rr.name.EndsWith("_glow") ? WorldKit.Toon(new Color(1f, 0.8f, 0.3f), null, 0f, new Color(2f, 1.3f, 0.4f)) : CreatureLook.FlippedPalette();
                    rr.sharedMaterials = mats;
                }
            }
            return Idle(body);
        }

        // A portrait: the camera at the model's front, a slight three-quarter turn, about eye height. The row says how it is framed:
        // "portrait": "face" is the head and shoulders, like the units (a humanoid); anything else is the whole body (a catapult, a
        // dragon, two carriers and a ram). Guessing it from the body's shape was tried and cut bats down to their wing tips.
        static int ShootPortrait(Camera cam, Transform stage, string path, Func<Transform, GameObject> make, bool face)
        {
            var was = cam.transform.rotation;
            cam.transform.rotation = Quaternion.Euler(8f, FaceYaw, 0f);
            portraitShot = true; portraitFace = face;
            try { return Shoot(cam, stage, path, make, true); }
            finally { portraitShot = false; portraitFace = false; cam.transform.rotation = was; }
        }
        static bool portraitShot, portraitFace;

        static Camera MakeCamera()
        {
            var cam = new GameObject("icon camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            // The game camera looks down at about 47 degrees; a small turn shows two sides of a building.
            cam.transform.rotation = Quaternion.Euler(47f, -30f, 0f);
            cam.enabled = false;
            return cam;
        }

        static readonly HashSet<string> Retired = new HashSet<string>();
        static readonly HashSet<string> ShotThisRun = new HashSet<string>();

        // 19 Nov (Yassine: the hero's picture is from the back, units are far shots): a face close up. The camera turns to the
        // model's front at a low angle and frames the top part of it (head and shoulders), then is put back.
        public static float FaceYaw = 155f;   // the front, a slight three-quarter turn (ui, 19 Nov)
        static int ShootFace(Camera cam, Transform stage, string path, Func<Transform, GameObject> make)
        {
            var was = cam.transform.rotation;
            cam.transform.rotation = Quaternion.Euler(5f, FaceYaw, 0f);   // about eye height
            faceShot = true;
            try { return Shoot(cam, stage, path, r => Idle(make(r)), false); }
            finally { faceShot = false; cam.transform.rotation = was; }
        }
        static bool faceShot;

        static int Shoot(Camera cam, Transform stage, string path, Func<Transform, GameObject> make, bool rimIfDark = false)
        {
            if (Retired.Contains(Path.GetFileNameWithoutExtension(path))) { Debug.Log("icons: " + Path.GetFileName(path) + " skipped, retired in content"); return 0; }
            ShotThisRun.Add(path);
            var root = new GameObject("subject").transform;
            root.SetParent(stage, false);
            make(root);
            var b = WorldKit.Bounds(root);
            if (b.size == Vector3.zero) { UnityEngine.Object.DestroyImmediate(root.gameObject); Debug.LogWarning("icons: nothing drawn for " + path); return 0; }
            // A portrait: a "face" one frames the head and shoulders; a whole one that is flat and wide (wings spread: a dragon, a kite)
            // is taken from higher up, or it is a thin line seen from the front.
            float wide = Mathf.Max(b.size.x, b.size.z);
            if (portraitShot && !portraitFace && b.size.y < 0.4f * wide) cam.transform.rotation = Quaternion.Euler(35f, FaceYaw, 0f);
            if (faceShot || (portraitShot && portraitFace))
            {
                // The head and shoulders: the top 55 percent of its height (these heads are big), as wide as tall. 38 percent cut the
                // chins off (00:11 run).
                float h = b.size.y * 0.55f;
                b = new Bounds(new Vector3(b.center.x, b.max.y - h * 0.5f, b.center.z), new Vector3(h, h, h));
            }
            // Frame the subject: its bounding box as the camera sees it fills about 90 percent of the
            // picture, so even a 16 px counter shows the shape.
            float radius = b.extents.magnitude;
            var camRot = cam.transform.rotation;
            float halfW = 0f, halfH = 0f;
            for (int c = 0; c < 8; c++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                var local = Quaternion.Inverse(camRot) * (corner - b.center);
                halfW = Mathf.Max(halfW, Mathf.Abs(local.x)); halfH = Mathf.Max(halfH, Mathf.Abs(local.y));
            }
            cam.orthographicSize = Mathf.Max(halfW, halfH) / 0.9f;
            if (Tighter.TryGetValue(Path.GetFileNameWithoutExtension(path), out var tight)) cam.orthographicSize *= tight;
            cam.transform.position = b.center - cam.transform.forward * (radius * 4f + 5f);

            int px = Size * Supersample;
            Texture2D Render()
            {
                var rt = RenderTexture.GetTemporary(px, px, 24, RenderTextureFormat.ARGB32);
                rt.antiAliasing = 4;
                cam.targetTexture = rt;
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else cam.Render();
                var tex = new Texture2D(px, px, TextureFormat.RGBA32, false);
                var prior = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, px, px), 0, 0);
                tex.Apply();
                RenderTexture.active = prior;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                return tex;
            }
            // 20 Nov (his review of the sheet: the face portraits sat to the left and were cut; the box was centred on the body's
            // middle, not on what is drawn): framed on the drawn pixels themselves. Rendered once, the camera moved so the drawn
            // shape's middle is the picture's middle, and widened a little while the shape still touches a side; at most four tries.
            var big = Render();
            for (int pass = 0; pass < 4; pass++)
            {
                var (cx, cy, touches) = DrawnMiddle(big);
                if (cx < 0f) break;
                // A head and shoulders picture is cut at the bottom on purpose: only centred across; a whole body both ways.
                bool headShot = faceShot || (portraitShot && portraitFace);
                float offX = cx - 0.5f, offY = headShot ? 0f : cy - 0.5f;
                if (Mathf.Abs(offX) < 0.02f && Mathf.Abs(offY) < 0.02f && !touches) break;
                float span = cam.orthographicSize * 2f;
                cam.transform.position += cam.transform.right * (offX * span) + cam.transform.up * (offY * span);
                if (touches) cam.orthographicSize *= 1.08f;
                UnityEngine.Object.DestroyImmediate(big);
                big = Render();
            }

            var small = Downsample(big, Supersample);
            if (rimIfDark && Darkness(small) < 0.45f) Rim(small);
            File.WriteAllBytes(path, small.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(big);
            UnityEngine.Object.DestroyImmediate(small);
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return 1;
        }

        // The middle of the drawn (non transparent) pixels, 0 to 1 across and up, and whether they touch the left or right edge.
        // (-1, -1) when nothing is drawn. The middle of their box, not their mean: a long staff must not pull the head off centre.
        public static (float x, float y, bool touches) DrawnMiddle(Texture2D t)
        {
            int w = t.width, h = t.height, minX = w, maxX = -1, minY = h, maxY = -1;
            var px = t.GetPixels32();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > 40) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
            if (maxX < 0) return (-1f, -1f, false);
            bool touches = minX <= 1 || maxX >= w - 2;
            return ((minX + maxX + 1) * 0.5f / w, (minY + maxY + 1) * 0.5f / h, touches);
        }

        // How light the visible pixels are on average, 0 black to 1 white.
        static float Darkness(Texture2D t)
        {
            float sum = 0f, n = 0f;
            foreach (var c in t.GetPixels()) if (c.a > 0.5f) { sum += c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; n++; }
            return n > 0 ? sum / n : 1f;
        }

        // A pale rim 2 px wide around a dark item, so coal and iron read on the dark panels.
        static void Rim(Texture2D t)
        {
            int w = t.width, h = t.height;
            var src = t.GetPixels();
            var dst = (Color[])src.Clone();
            var pale = new Color(0.93f, 0.9f, 0.82f, 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (src[y * w + x].a > 0.5f) continue;
                    float near = 0f;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= w || yy >= h || dx * dx + dy * dy > 5) continue;
                            near = Mathf.Max(near, src[yy * w + xx].a);
                        }
                    if (near > 0.5f) { var c = Color.Lerp(pale, src[y * w + x], src[y * w + x].a); c.a = Mathf.Max(src[y * w + x].a, near * 0.95f); dst[y * w + x] = c; }
                }
            t.SetPixels(dst);
            t.Apply();
        }

        // Box filter, so the edges stay smooth at 128 px.
        static Texture2D Downsample(Texture2D src, int k)
        {
            int w = src.width / k, h = src.height / k;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var s = src.GetPixels();
            var d = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color sum = Color.clear;
                    for (int j = 0; j < k; j++)
                        for (int i = 0; i < k; i++) sum += s[(y * k + j) * src.width + x * k + i];
                    sum /= k * k;
                    // Colour weighted by coverage, so the transparent edge does not go dark.
                    if (sum.a > 0.001f) { sum.r /= sum.a; sum.g /= sum.a; sum.b /= sum.a; }
                    d[y * w + x] = new Color(Mathf.Clamp01(sum.r), Mathf.Clamp01(sum.g), Mathf.Clamp01(sum.b), sum.a);
                }
            dst.SetPixels(d);
            dst.Apply();
            return dst;
        }

        // Three wall pieces in a row, like a short stretch on the map.
        // feel's wall as the game draws it whole: a gate as one piece, a segment as three in a row (each 1 m along z, laid along x).
        static GameObject FeelWall(Transform r, string file, bool gate)
        {
            for (int i = gate ? 0 : -1; i <= (gate ? 0 : 1); i++)
            {
                var spot = new GameObject("piece").transform;
                spot.SetParent(r, false);
                spot.localPosition = new Vector3(i * 1f, 0, 0);
                spot.localRotation = Quaternion.Euler(0f, 90f, 0f);
                Oak.Make(spot, file);
                WallRenderer.SetState(spot, WallRenderer.Fresh);
            }
            return r.gameObject;
        }

        static GameObject WallRow(Transform r, string file, Texture tex)
        {
            for (int i = -1; i <= 1; i++)
            {
                var spot = new GameObject("piece").transform;
                spot.SetParent(r, false);
                spot.localPosition = new Vector3(i * 1.2f, 0, 0);
                WorldKit.Model(spot, "World/Hex/" + file, tex, Color.white, 1.2f);
            }
            return r.gameObject;
        }

        // Three plank wall pieces in a row.
        static GameObject PlankRow(Transform r)
        {
            for (int i = -1; i <= 1; i++)
            {
                var spot = new GameObject("piece").transform;
                spot.SetParent(r, false);
                spot.localPosition = new Vector3(i * WorkBenches.PlankLength, 0, 0);
                spot.localRotation = Quaternion.Euler(0, 90, 0);
                WorkBenches.PlankPiece(spot);
            }
            return r.gameObject;
        }

        // A little stack of an item's belt look: boards crossing, cut blocks in a pyramid.
        static GameObject Stack(Transform r, BeltRenderer.ItemLook look, (Vector3 at, float turn)[] pieces)
        {
            foreach (var (at, turn) in pieces)
            {
                var go = new GameObject("piece");
                go.transform.SetParent(r, false);
                go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(0, turn, 0);
                go.transform.localScale = look.Scale * 2f;
                go.AddComponent<MeshFilter>().sharedMesh = look.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = look.Material;
            }
            return r.gameObject;
        }

        // A short belt piece with three logs on it, built the way the belt renderer builds one.
        static GameObject Belt(Transform r)
        {
            var frame = WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f), null, 0f);
            var rail = WorldKit.Toon(new Color(0.42f, 0.37f, 0.3f), null, 0f);
            var top = WorldKit.Toon(new Color(0.36f, 0.34f, 0.31f), null, 0f);
            float w = 0.9f, len = 3f, h = 0.25f;
            WorldKit.Box(r, r.position + Vector3.up * h / 2, Quaternion.identity, new Vector3(w, h, len), frame);
            foreach (var side in new[] { -1f, 1f })
                WorldKit.Box(r, r.position + new Vector3(side * (w / 2 - 0.04f), h + 0.02f, 0), Quaternion.identity, new Vector3(0.08f, 0.1f, len), rail);
            WorldKit.Box(r, r.position + Vector3.up * (h + 0.005f), Quaternion.identity, new Vector3(w - 0.16f, 0.01f, len), top);
            var wood = WorldGame.ItemLook("wood", new Color(0.6f, 0.42f, 0.25f), ArtTable.Texture("hexagons_medieval"));
            for (int i = -1; i <= 1; i++)
            {
                var go = new GameObject("log");
                go.transform.SetParent(r, false);
                go.transform.localPosition = new Vector3(0, h + wood.Lift, i * 0.9f);
                go.transform.localRotation = wood.Turn;
                go.transform.localScale = wood.Scale;
                go.AddComponent<MeshFilter>().sharedMesh = wood.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = wood.Material;
            }
            return r.gameObject;
        }

        // A splitter: the small crate (P4) with one belt stub in and three out, as in the world.
        static GameObject Splitter(Transform r)
        {
            var frame = WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f), null, 0f);
            WorldKit.Model(r, "World/Hex/crate_A_small", ArtTable.Texture("hexagons_medieval"), Color.white, 1.1f);
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                WorldKit.Box(r, r.position + dir * 1.0f + Vector3.up * 0.12f, Quaternion.LookRotation(dir), new Vector3(0.9f, 0.25f, 0.8f), frame);
            return r.gameObject;
        }

        // Body and tint per enemy kind, as WorldGame.EnemyLook draws them in the crowd.
        // The hero as the game draws him (HeroLook): the look table's "hero" row (his own model since 21 Nov), its hide list
        // hidden, the big axe away (the game shows it only while he chops), the 1H axe in hand.
        static GameObject HeroBody(Transform r)
        {
            var row = LookTable.Hero;
            if (row == null) return null;   // no row: LookTable logged it, Shoot says nothing was drawn
            var tex = row.Texture != null ? Resources.Load<Texture2D>(row.Texture) : null;
            var go = WorldKit.Model(r, row.Model, tex, row.Tint, 2f, true);
            if (go == null) return null;   // no model: Shoot says nothing was drawn
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (Array.IndexOf(row.Hide, t.name) >= 0 || t.name == "2H_Axe") t.gameObject.SetActive(false);
            return go;
        }

        // The hero with every renderer off but the one-handed axe's, so the icon frames the axe alone.
        static GameObject HeroAxe(Transform r)
        {
            var go = HeroBody(r);
            if (go == null) return null;
            Transform axe = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "1H_Axe") { axe = t; break; }
            if (axe == null) { Debug.LogWarning("icons: no 1H_Axe on the hero model"); return go; }
            // Off as objects, not just hidden (WorldKit.Bounds frames every renderer found, hidden or not); never an ancestor of the axe.
            foreach (var rend in go.GetComponentsInChildren<Renderer>(true)) if (!rend.transform.IsChildOf(axe) && !axe.IsChildOf(rend.transform)) rend.gameObject.SetActive(false);
            return go;
        }

        static (string model, Color tint) EnemyBody(string kind) => kind switch
        {
            "husk" => ("Characters/Skeleton_Warrior", Color.white),
            "fire_elemental" => ("Characters/Skeleton_Mage", new Color(1f, 0.45f, 0.3f)),
            "ice_elemental" => ("Characters/Skeleton_Mage", new Color(0.5f, 0.75f, 1f)),
            "ghost" => ("Characters/Skeleton_Rogue", new Color(0.8f, 0.95f, 1f)),
            "bat" => ("Characters/Skeleton_Rogue", new Color(0.45f, 0.35f, 0.6f)),
            "golem" => ("Characters/Skeleton_Warrior", new Color(0.6f, 0.58f, 0.55f)),
            "rift_mother" => ("Characters/Skeleton_Warrior", new Color(0.75f, 0.35f, 0.75f)),
            "runner" => ("Characters/Skeleton_Minion", Color.white),
            _ => (null, Color.white),   // no look: Unknown draws a "?"
        };

        // 19 Nov (design: the watcher small on its base): kinds framed tighter than the whole bounding box.
        static readonly Dictionary<string, float> Tighter = new Dictionary<string, float> { ["watcher"] = 0.72f };

        // Only the shut or lit state of a part switched in the game: every part ending _open or _off hidden.
        static GameObject ShutState(GameObject go)
        {
            if (go == null) return null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("_open") || t.name.EndsWith("_off")) t.gameObject.SetActive(false);
            return go;
        }

        // A character in its idle pose (the first clip with idle in its name, a little way in), not the bind pose with its arms out.
        static GameObject Idle(GameObject go)
        {
            if (go == null) return null;
            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim != null)
            {
                AnimationClip pick = null;
                foreach (AnimationState st in anim) if (st.clip != null && st.name.ToLower().Contains("idle") && (pick == null || st.name.Length < pick.name.Length)) pick = st.clip;
                if (pick != null) pick.SampleAnimation(anim.gameObject, Mathf.Min(0.4f, pick.length * 0.3f));
                else Debug.LogWarning("icons: no idle clip on " + go.name + ", drawn in its rest pose");
            }
            else Debug.LogWarning("icons: no Animation on " + go.name + ", drawn in its rest pose");
            return go;
        }

        // The product's icon in the bottom right corner of a building's icon, about half its size.
        static void Badge(string iconPath, string productPath)
        {
            if (!File.Exists(iconPath) || !File.Exists(productPath)) { Debug.LogWarning("icons: no badge for " + iconPath); return; }
            var icon = new Texture2D(2, 2, TextureFormat.RGBA32, false); icon.LoadImage(File.ReadAllBytes(iconPath));
            var badge = new Texture2D(2, 2, TextureFormat.RGBA32, false); badge.LoadImage(File.ReadAllBytes(productPath));
            int size = icon.width * 11 / 20, ox = icon.width - size, oy = 0;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = badge.GetPixelBilinear((x + 0.5f) / size, (y + 0.5f) / size);
                    if (c.a <= 0.01f) continue;
                    var under = icon.GetPixel(ox + x, oy + y);
                    icon.SetPixel(ox + x, oy + y, Color.Lerp(under, new Color(c.r, c.g, c.b, 1f), c.a));
                }
            icon.Apply();
            File.WriteAllBytes(iconPath, icon.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(icon); UnityEngine.Object.DestroyImmediate(badge);
        }

        // Is this picture the "?" tile (the same bytes Unknown writes)?
        static bool IsQuestion(string path)
        {
            string probe = Path.Combine(Path.GetTempPath(), "hollowtide-question-probe.png");
            Unknown(probe);
            try { return File.ReadAllBytes(probe).AsSpan().SequenceEqual(File.ReadAllBytes(path)); } catch { return false; }
        }

        // The "?" tile, drawn straight into the picture (no model, no font): a dark rounded plate with a big light question
        // mark from a 5 by 7 pixel pattern, scaled up. Same size as every other icon.
        static int Unknown(string path)
        {
            string[] mark = { ".###.", "#...#", "....#", "...#.", "..#..", ".....", "..#.." };
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var clear = new Color(0, 0, 0, 0); var plate = new Color(0.16f, 0.13f, 0.11f, 1f); var ink = new Color(1f, 0.85f, 0.45f, 1f);
            float r = Size * 0.18f, inset = Size * 0.06f;
            int cell = Mathf.Max(1, Mathf.FloorToInt(Size * 0.6f / 7f));
            int ox = (Size - cell * 5) / 2, oy = (Size - cell * 7) / 2;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    // Rounded square: inside the inset box, corners cut by a circle of radius r.
                    float cx = Mathf.Clamp(x, inset + r, Size - 1 - inset - r), cy = Mathf.Clamp(y, inset + r, Size - 1 - inset - r);
                    bool inPlate = x >= inset && x <= Size - 1 - inset && y >= inset && y <= Size - 1 - inset && (new Vector2(x - cx, y - cy)).sqrMagnitude <= r * r;
                    var c = inPlate ? plate : clear;
                    int mx = (x - ox) / cell, my = 6 - (y - oy) / cell;   // the pattern's top row at the top of the picture
                    if (x >= ox && y >= oy && mx < 5 && my >= 0 && (y - oy) / cell < 7 && mark[my][mx] == '#') c = ink;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            return 1;
        }

        // An item: the art model where there is one, otherwise the belt look in the item's colour.
        static GameObject Item(Transform r, string item, Color c, Texture tex)
        {
            switch (item)
            {
                case "wood": return WorldKit.Model(r, "World/Hex/resource_lumber", tex, Color.white, 1.2f);
                case "stone": return WorldKit.Model(r, "World/Hex/resource_stone", tex, Color.white, 1.2f);
                case "arrow": return WorldKit.Model(r, "Props/arrow_bundle", null, c, 1.2f);
                case "iron_arrow": return WorldKit.Model(r, "Props/arrow_bundle", null, c, 1.2f);
                case "fire_arrow": return WorldKit.Model(r, "Props/arrow_bundle", null, c, 1.2f);
                case "stone_arrow": return WorldKit.Model(r, "Props/arrow_bundle", null, c, 1.2f);
            }
            if (item.EndsWith("_ore") || item == "coal" || item == "lapis" || item == "copper" || item == "silver")
                return WorldKit.Model(r, "World/Hex/rock_single_E", tex, Color.Lerp(c, Color.white, 0.2f) * 1.3f, 1.0f);
            var look = WorldGame.ItemLook(item, c, null, item == "iron");   // the iron bar keeps its plain icon
            if (item == "plank") return Stack(r, look, new[] { (new Vector3(-0.27f, 0.07f, 0f), 0f), (new Vector3(0.27f, 0.07f, 0f), 0f), (new Vector3(0f, 0.21f, 0f), 12f) });
            if (item == "block") return Stack(r, look, new[] { (new Vector3(-0.37f, 0.24f, 0f), 0f), (new Vector3(0.37f, 0.24f, 0f), 0f), (new Vector3(0f, 0.72f, 0f), 8f) });
            var go = new GameObject("item");
            go.transform.SetParent(r, false);
            go.transform.localRotation = look.Turn;
            go.transform.localScale = look.Scale * 2f;
            go.AddComponent<MeshFilter>().sharedMesh = look.Mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look.Material;
            return go;
        }
    }
}
