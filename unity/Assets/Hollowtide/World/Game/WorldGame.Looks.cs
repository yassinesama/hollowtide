using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The looks handed to the renderers: building and wall models from the look table, items, enemies, shots, the camp, and small effects tied to them. (Moved as they are out of WorldGame.cs, 20 Nov.)
    public sealed partial class WorldGame
    {
        // Every building kind's maker (called once by BuildSlices, after the belts).
        void BuildingMakers(Hollowtide.Game.Catalog cat)
        {
            var sim = runner.Sim;
            // Every building fills its tiles exactly (Yassine, 2026-11-04 second batch: ten towers in a
            // row read as a wall, touching, no gap): the model's widest part is the tiles plus 5 percent.
            float Size(string kind) => (cat?.Building(kind)?.Kind != null ? cat.Building(kind).Tiles : LookTable.F(LookTable.Building(kind), "tiles", 1f)) * RenderSnapshot.TileSize * 1.05f;
            // Which model each kind is made from is its row of the look table (Looks.json "buildings"), read in this one loop: the kit
            // model, or a look built by code (Made, by name), then content's oak model when its file exists (fitted by OakMade, by name).
            // No kind is named here: a new building is a row, or nothing at all when its model file carries its own name.
            var made = new Dictionary<string, System.Func<string, System.Func<Transform, GameObject>>>
            {
                // The outpost: the tent with a fence round it and a red flag (PICKS.md).
                ["fenced_tent"] = k => root =>
                {
                    var tent = WorldKit.Model(root, "World/Hex/tent", hexTex, Color.white, Size(k) * 0.6f, shared: true);
                    for (int i = 0; i < 4; i++)
                    {
                        var side = new GameObject("fence").transform;
                        side.SetParent(root, false);
                        float a = i * 90f;
                        side.position = root.position + Quaternion.Euler(0, a, 0) * Vector3.forward * Size(k) * 0.45f;
                        side.rotation = Quaternion.Euler(0, a + 90f, 0);
                        WorldKit.Model(side, "World/Hex/fence_wood_straight", hexTex, Color.white, Size(k) * 0.8f, shared: true);
                    }
                    var flag = new GameObject("flag").transform;
                    flag.SetParent(root, false);
                    flag.position = root.position + new Vector3(Size(k) * 0.35f, 0, Size(k) * 0.35f);
                    WorldKit.Model(flag, "World/Hex/flag_red", hexTex, Color.white, 1.8f, true, shared: true);
                    return tent;
                },
                ["stump"] = k => root => CampLook(root, hexTex, Size(k)),
                ["saw_bench"] = k => root => WorkBenches.Sawmill(root, Size(k)),
                ["wheel_bench"] = k => root => WorkBenches.Mason(root, Size(k)),
                ["unload_bench"] = k => root => WorkBenches.Unloader(root, Size(k)),
                ["fire"] = k => root => { hearth = new HearthLook(root, hexTex); return root.gameObject; },
                ["hub"] = k => root => MergeLook(root, hexTex, 1f, false),   // its arrows: ShowSplitters
            };
            var oakMade = new Dictionary<string, System.Func<string, System.Func<Transform, GameObject>>>
            {
                ["oak_unloader"] = k => root => OakUnloader(root, LookTable.BuildingWord(k, "oak")),
                ["oak_hub"] = k => root => FitAcross(OakHub(root, LookTable.BuildingWord(k, "oak")), RenderSnapshot.TileSize),   // its arms: ShowSplitters
                // The junction and the overflow junction: content's oak model, its arms shown side by side by ShowJunctions. A row's
                // "arrow" names the part that stays as made (the overflow's gold plate: its front is served first).
                ["side_arrows"] = k => root => SideArrows(FitAcross(Oak.Make(root, LookTable.BuildingWord(k, "oak"), belts.TreadMaterial), RenderSnapshot.TileSize), LookTable.BuildingWord(k, "arrow")),
            };
            foreach (var kind in LookTable.KindsOf("buildings"))
            {
                string k = kind; var row = LookTable.Building(k);
                string hex = LookTable.S(row, "hex"), how = LookTable.S(row, "made"), oak = LookTable.S(row, "oak"), fit = LookTable.S(row, "oakMade");
                // Level 1 is wooden (Yassine, 4 Nov afternoon): the stone models get a warm wood tint
                // until the building is upgraded to stone, then their own colours.
                bool wooden = LookTable.Is(row, "wooden");
                if (hex != null) buildings.Makers[k] = root => WorldKit.Model(root, "World/Hex/" + hex, hexTex, wooden && !buildings.MakingStone ? WoodTint : Color.white, Size(k), shared: true);
                if (how != null && made.TryGetValue(how, out var byCode)) buildings.Makers[k] = byCode(k);
                else if (how != null) Debug.LogError($"look table: building {k} asks for the made look \"{how}\", which WorldGame does not have");
                // The golden oak models win where content has made one (Art/Models/oak). The stone look is picked below, over every maker.
                if (oak != null && Oak.Has(oak))
                {
                    if (fit != null && oakMade.TryGetValue(fit, out var fitted)) buildings.Makers[k] = fitted(k);
                    else buildings.Makers[k] = root => Oak.Make(root, oak);
                }
            }
            // The upgrade to stone: a dust burst where it stands (the sound is the sim's BuildingUpgraded, SoundPlayer).
            buildings.Upgraded = at =>
            {
                marks.Spawn(GroundMarks.Kind.DustRing, at, 1f, 5f, 0.6f, 0.4f, 0.3f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    marks.Spawn(GroundMarks.Kind.Chip, at + Vector3.up * 1.5f, 0.25f, 0.25f, 0.6f, 0f, 0.3f, new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * 2.5f);
                }
            };
            // Stone (Yassine's stone picks, 8 Nov): a building placed or reinforced in stone takes content's
            // <kind>_stone model (or <oak file>_stone) when it exists, same node names as the oak one; else
            // the wooden look above (the tinted hex model or the oak one). Looked up at make time, so the
            // files work the moment content lands them. The renderer remakes a building when its stone flag
            // changes, so a reinforce swaps the model.
            // 17 Nov (Yassine: the volley tower drawn as a box; it was only missing from OakBuildings above): every content building with
            // a model file of its own name in the art table (Art/Models or Art/Feel) and no look yet is drawn from that file. A new row
            // and its file need no line here.
            foreach (var k in sim.BuildingNames)
                if (!string.IsNullOrEmpty(k) && !buildings.HasModel(k) && Oak.Has(k)) { string f = k; bool belt = k.StartsWith("belt_"); buildings.Makers[k] = root => belt ? Oak.Make(root, f, Oak.Tread()) : Oak.Make(root, f); }   // a belt block's _tread takes the belts' tread (feel, 18 Nov: with none it drew the palette)
            foreach (var kind in new List<string>(buildings.Makers.Keys))
            {
                if (LookTable.Is(LookTable.Building(kind), "plain") || kind.StartsWith("belt_")) continue;
                string k = kind; var wood = buildings.Makers[kind];
                // 18 Nov: level 3 draws <kind>_iron (feel cf2dc17c), falling back to the stone look, then wood.
                // 19 Nov (sim 0996268c): a tier's own model key from content's tiers list comes first, else the levels' files, else wood.
                buildings.Makers[kind] = root => !string.IsNullOrEmpty(buildings.MakingTierModel) && Oak.Has(buildings.MakingTierModel) ? Oak.Make(root, buildings.MakingTierModel)
                    : buildings.MakingLevel >= 3 && LevelFile(k, "_iron") is string iron ? Oak.Make(root, iron)
                    : (buildings.MakingStone || buildings.MakingLevel >= 2) && StoneFile(k) is string sf ? Oak.Make(root, sf) : wood(root);
            }
            // A destroyed building becomes the destroyed model (F14), rubble that stays where it fell.
            // Rubble a little wider than the footprint (2.4 m on the old 2 m tile), the plain block the footprint.
            buildings.Wreck = root => WorldKit.Model(root, "World/Hex/building_destroyed", hexTex, Color.white, buildings.MakingWidth * 1.2f, shared: true);
            buildings.Fallback = root => WorldKit.Box(root, root.position + Vector3.up * 0.75f, Quaternion.identity, new Vector3(buildings.MakingWidth, 1.5f, buildings.MakingWidth), WorldKit.Toon(new Color(0.6f, 0.55f, 0.5f)));
        }

        // Every wall kind's piece (called once by BuildSlices), and a warning for any building or wall kind left with no model.
        void WallLooks()
        {
            var sim = runner.Sim;
            // Each wall kind's piece is its row of the look table (Looks.json "walls"): the kit piece or one built by code, then content's
            // oak piece when its file exists. Oak: one piece per tile, its model (PalisadeMade long) stretched along the line to the
            // tile; a gate is one model per gate, made GateMade long, stretched to the sim's gate. Until a gate kind's own file exists
            // it takes the look its row names ("else").
            float tile = RenderSnapshot.TileSize;
            foreach (var kind in LookTable.KindsOf("walls"))
            {
                var row = LookTable.Wall(kind);
                string f = LookTable.S(row, "hex"), how = LookTable.S(row, "made"), oak = LookTable.S(row, "oak"), other = LookTable.S(row, "else");
                float len = LookTable.F(row, "length", tile); bool gate = LookTable.Is(row, "gate");
                if (f != null) walls.Looks[kind] = new WallRenderer.Look { Piece = r => WorldKit.Model(r, "World/Hex/" + f, hexTex, Color.white, len, shared: true), PieceLength = len };
                if (how == "plank_fence") walls.Looks[kind] = new WallRenderer.Look { Piece = WorkBenches.PlankPiece, PieceLength = WorkBenches.PlankLength };
                if (oak != null && Oak.Has(oak)) walls.Looks[kind] = OakWall(oak, gate ? GateMade : PalisadeMade, gate ? GateLength : tile, !LookTable.Is(row, "unnamed"));
                else if (other != null && walls.Looks.TryGetValue(other, out var taken)) walls.Looks[kind] = taken;
            }

            // Any building or wall kind with no model is a bug: say so at start, then show a plain block.
            foreach (var kind in sim.BuildingNames)
                if (!buildings.Makers.ContainsKey(kind)) Debug.LogWarning("WorldGame: no model for building kind " + kind);
            foreach (var kind in sim.WallNames)
                if (!walls.Looks.ContainsKey(kind)) Debug.LogWarning("WorldGame: no model for wall kind " + kind);
        }

        // Which model each building and wall kind uses: the look table (Looks.json "buildings" and "walls"), one table for the game and
        // the bar icons (Hollowtide > Render icons), so a model change shows in both. These two give the kit models to the icons.
        public static IEnumerable<(string kind, string file, Color tint)> BuildingModels()
        {
            foreach (var k in LookTable.KindsOf("buildings")) if (LookTable.S(LookTable.Building(k), "hex") is string f) yield return (k, f, Color.white);
        }
        public static IEnumerable<(string kind, string file, float length)> WallModels()
        {
            foreach (var k in LookTable.KindsOf("walls")) if (LookTable.S(LookTable.Wall(k), "hex") is string f) yield return (k, f, LookTable.F(LookTable.Wall(k), "length", 1f));
        }
        const float GateLength = 3f;   // the sim's gate, where a wall crosses a belt
        const float PalisadeMade = 1f, GateMade = 3f;   // how long content made the oak palisade piece and the gate (05536f2)

        // An oak item: made at belt size, standing on y 0, long along z. Arrows and pots take the item's
        // colour (their head and feathers, their glaze); the rest keep the palette's own. Null when missing.
        // 18 Nov (Yassine in winter: "cannot tell what they are"): items on belts, in piles and on the hero never take snow.
        static readonly Dictionary<Color, Material> itemMats = new Dictionary<Color, Material>();
        static Material ItemMaterial(Color tint)
        {
            if (itemMats.TryGetValue(tint, out var m) && m != null) return m;
            m = new Material(Oak.Palette(tint)) { name = "item " + tint, enableInstancing = true };
            m.SetFloat("_NoSnow", 1f);
            itemMats[tint] = m;
            return m;
        }
        static Material NoSnowItem(Material m) { if (m != null && m.HasProperty("_NoSnow")) m.SetFloat("_NoSnow", 1f); return m; }

        static BeltRenderer.ItemLook? OakItem(string name, Color c)
        {
            // 18 Nov (design): arrows ride as a tied packet lying flat, feel's item_<name>_bundle when it is in the art table.
            string file = "item_" + name;
            var bundle = Oak.Mesh(file + "_bundle", file + "_bundle");   // arrow_bundle finds feel's sheaf (item_arrow_bundle_bundle) first
            var mesh = bundle ?? Oak.Mesh(file, file);
            if (mesh == null) return null;
            // feel 6cd78955: a packet carries its own colours (the three arrow kinds told apart): drawn with the plain palette, no tint.
            bool tint = bundle == null && (name.Contains("arrow") || name.EndsWith("_pot"));
            var b = mesh.bounds;
            var look = new BeltRenderer.ItemLook { Mesh = mesh, Material = ItemMaterial(tint ? c : Color.white), Scale = Vector3.one, Size = b.size, Lift = -b.min.y, Turn = Quaternion.identity };
            // An arrow made standing up (taller than it is long) is laid flat along the belt (Yassine liked them lying down): turned a
            // quarter about x, its old z is its new height.
            if (name.Contains("arrow") && b.size.y > Mathf.Max(b.size.x, b.size.z))
            {
                look.Turn = Quaternion.Euler(90f, 0f, 0f);
                look.Size = new Vector3(b.size.x, b.size.z, b.size.y);
                look.Lift = b.max.z;
            }
            return look;
        }

        // A fork or merge's middle square without its arms: ShowSplitters lays an arm on each side that meets something.
        static GameObject OakHub(Transform root, string file)
        {
            var go = Oak.Make(root, file);
            if (go == null) return null;
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                if (tr.name.StartsWith(file + "_arm_")) tr.gameObject.SetActive(false);
            return go;
        }

        // The oak unloader, and a small board on a post behind its crate for UnloaderSign to show the
        // picked item on. The board keeps facing the camera however the building is turned.
        static GameObject OakUnloader(Transform root, string file)
        {
            var go = Oak.Make(root, file);
            if (go == null) return null;
            var wood = WorldKit.Toon(WorkBenches.Planed, null, 2f);
            var post = WorldKit.Box(go.transform, Vector3.zero, Quaternion.identity, Vector3.one, wood).transform;
            post.localPosition = new Vector3(0f, 1.0f, 0.72f); post.localScale = new Vector3(0.08f, 0.7f, 0.08f);
            var sign = new GameObject("sign").transform;
            sign.SetParent(go.transform, false);
            sign.SetPositionAndRotation(go.transform.TransformPoint(new Vector3(0f, 1.42f, 0.72f)), Quaternion.Euler(-35f, 0f, 0f));
            WorldKit.Box(sign, sign.position, sign.rotation, new Vector3(0.9f, 0.06f, 0.76f), wood);
            var board = sign.gameObject.AddComponent<UnloaderSign>();
            board.Reach = 0.66f;
            board.Top = 0.03f;
            return go;
        }

        // An oak gate's bar swings up while something is about to pass through: a belt item, the hero or
        // one of our units within 2 units of the gate's middle; it drops again after.
        readonly Dictionary<Transform, float> gateLift = new Dictionary<Transform, float>();
        public static bool GatesShutForPicture;   // the south gate scene's closed shot (a unit of ours stands in the abbey's gate)
        void LiftGates(RenderSnapshot s, float alpha)
        {
            if (walls == null) return;
            const float Near = 2f * 2f;
            float dt = Time.deltaTime;
            foreach (var (bar, at, rest) in walls.GateBars)
            {
                if (bar == null) continue;
                bool open = !GatesShutForPicture && Close(s.HeroX, s.HeroY);
                for (int i = 0; i < s.BeltItemCount && !open && !GatesShutForPicture; i++) open = Close(s.ItemX[i], s.ItemY[i]);
                for (int i = 0; i < s.Units.High && !open && !GatesShutForPicture; i++) open = s.Units.Alive[i] && Close(s.Units.X[i], s.Units.Y[i]);
                // 18 Nov (design: a gate never opens for monsters): a monster at the gate keeps it drawn shut, even with one of ours beside it.
                for (int i = 0; i < s.Enemies.High && open; i++) if (s.Enemies.Alive[i] && Close(s.Enemies.X[i], s.Enemies.Y[i])) open = false;
                gateLift.TryGetValue(bar, out float lift);
                lift = Mathf.MoveTowards(lift, open ? 1f : 0f, dt * 3f);
                gateLift[bar] = lift;
                float eased = lift * lift * (3f - 2f * lift);
                bar.localRotation = rest * Quaternion.AngleAxis(-80f * eased, Vector3.right);
                // feel d7aaf6fe: the two leaves swing with the bar, door_a +90 about y, door_b -90, both opening toward +x.
                if (walls.GateDoors.TryGetValue(bar, out var leaves))
                    foreach (var (door, restD, turn) in leaves) if (door != null) door.localRotation = restD * Quaternion.AngleAxis(turn * eased, Vector3.up);

                bool Close(float x, float y) { float dx = x - at.x, dy = y - at.z; return dx * dx + dy * dy < Near; }
            }
        }

        // Small models from the sets we have, the same ones as the item icons; one mesh each, so belts,
        // piles and the hero's back draw them instanced. tex is the hexagon set's texture.
        public static BeltRenderer.ItemLook ItemLook(string name, Color c, Texture tex = null, bool plain = false)
        {
            bool rock = name.EndsWith("_ore") || name == "coal" || name == "lapis" || name == "copper" || name == "silver";
            var model = plain ? null : name == "wood" ? ModelItem("World/Hex/resource_lumber", Color.white, tex, 0.66f)
                : name == "stone" ? ModelItem("World/Hex/resource_stone", Color.white, tex, 0.5f)
                : name.Contains("arrow") ? ModelItem("Props/arrow_bundle", c, null, 0.62f)
                : rock ? ModelItem("World/Hex/rock_single_E", Color.Lerp(c, Color.white, 0.2f) * 1.3f, tex, 0.46f)
                : name == "iron" ? ModelItem("World/Hex/crate_long_A", c, null, 0.56f)
                : name.EndsWith("_pot") ? ModelItem("World/Hex/barrel", c, null, 0.36f)
                : (BeltRenderer.ItemLook?)null;
            if (model.HasValue) return model.Value;
            var look = new BeltRenderer.ItemLook { Material = NoSnowItem(WorldKit.Toon(c, null, 2.5f)), Turn = Quaternion.identity };
            if (name == "plank") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.24f, 0.07f, 0.66f); look.Lift = 0.035f; }
            else if (name == "block") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.34f, 0.24f, 0.34f); look.Lift = 0.12f; }
            else if (name.Contains("arrow")) { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.28f, 0.16f, 0.62f); look.Lift = 0.08f; }
            else if (name == "iron" || name == "silver") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.3f, 0.16f, 0.55f); look.Lift = 0.08f; }
            else if (name == "wood") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cylinder); look.Scale = new Vector3(0.24f, 0.32f, 0.24f); look.Turn = Quaternion.Euler(0, 90, 90); look.Lift = 0.12f; }
            else if (name.Contains("crystal") || name == "lapis") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.24f, 0.4f, 0.24f); look.Turn = Quaternion.Euler(0, 45, 15); look.Lift = 0.2f; look.Material.SetColor("_EmissionColor", c * 0.25f); }
            else { look.Mesh = WorldKit.Primitive(PrimitiveType.Sphere); look.Scale = new Vector3(0.42f, 0.34f, 0.42f); look.Lift = 0.17f; }
            look.Size = look.Scale;
            return look;
        }

        // One model as an item: its widest side "size" long, its bottom on the belt. Null when the model
        // or its mesh is missing; the caller then falls back to a plain shape.
        static BeltRenderer.ItemLook? ModelItem(string path, Color tint, Texture tex, float size)
        {
            string file = path.Substring(path.LastIndexOf('/') + 1);
            var prefab = ArtTable.Model(file) ?? Resources.Load<GameObject>(path) ?? Resources.Load<GameObject>("HexFull/" + file);
            var mesh = prefab != null ? prefab.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
            if (mesh == null) { Debug.LogWarning("item look: no mesh in " + path); return null; }
            var b = mesh.bounds;
            float scale = size / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
            return new BeltRenderer.ItemLook { Mesh = mesh, Material = NoSnowItem(WorldKit.Toon(tint, tex, 2.5f)), Scale = Vector3.one * scale, Size = b.size * scale, Lift = -b.min.y * scale, Turn = Quaternion.identity };
        }

        // The crossbow in a baked archer's right hand (12 Nov, first bake pictures: the crowd had none). A live archer gets it from
        // feel at run time (SkinnedMotion, CrossbowShot.Attach), which the bake never runs: the same RogueHooded crossbow is copied
        // into handslot.r here, renderers on (the pack imports it hidden), on its own copies of the materials so the bake's draw
        // order change never touches the hero's crossbow.
        static void BakeCrossbow(GameObject go)
        {
            var model = Hollowtide.World.CrossbowShot.Model();
            Transform hand = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "handslot.r") { hand = t; break; }
            if (model == null || hand == null) { Debug.LogError("crowd bake: bone_archer has no crossbow (no hand slot or no RogueHooded crossbow)"); return; }
            var cb = Object.Instantiate(model, hand, false).transform;
            cb.name = "2H_Crossbow";
            cb.localPosition = Vector3.zero; cb.localRotation = Quaternion.identity;
            cb.gameObject.SetActive(true);
            foreach (var r in cb.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = new Material(mats[i]);
                r.sharedMaterials = mats;
            }
        }

        // 19 Nov (Yassine: "Red is In, blue is Out and yellow is priority"): every in and out marker the world draws, one rule whatever the
        // model's palette. The filter's arrow and the overflow's front plate are the yellow ones (served first).
        public static readonly Color SideIn = new Color(0.9f, 0.2f, 0.15f, 0.95f), SideOut = new Color(0.2f, 0.5f, 1f, 0.95f);
        static Material sideInMat, sideOutMat, sideFirstMat;
        static GameObject SideArrows(GameObject go, string firstArrow = null)
        {
            sideFirstMat ??= WorldKit.Toon(new Color(1f, 0.85f, 0.1f), null, 0f, new Color(0.5f, 0.4f, 0.0f));   // the filter arrow's yellow
            if (go == null) return go;
            sideInMat ??= WorldKit.Toon(new Color(SideIn.r, SideIn.g, SideIn.b), null, 0f, new Color(0.45f, 0.08f, 0.05f));
            sideOutMat ??= WorldKit.Toon(new Color(SideOut.r, SideOut.g, SideOut.b), null, 0f, new Color(0.08f, 0.2f, 0.5f));
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (!n.Contains("_arrow_")) continue;
                var m = n == firstArrow ? sideFirstMat : n.EndsWith("_in") ? sideInMat : n.EndsWith("_out") ? sideOutMat : null;
                if (m == null) continue;
                var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = m; r.sharedMaterials = mats;
            }
            return go;
        }

        // The crowd's body for an enemy kind, from the look table (World/Looks.json): no kind is named here (19 Nov; before, a switch
        // over names with a silent default that drew an unknown monster as a runner).
        CrowdRenderer.KindLook EnemyLook(string name, Texture skel)
        {
            const string atk = Clips.Chop1H, die = Clips.DeathA;
            float s = CrowdScale;
            var row = LookTable.Row(name);
            // The skinned skeletons (12 Nov): baked into the crowd with their live dress and feel's poses, so hundreds cost what
            // runners cost (150 skinned archers: 49 fps against 109). The nearest few stay live (CreatureLook's near set).
            var baked = LookTable.Baked(name);
            if (baked != null)
            {
                var src = CreatureLook.SkinnedSource(name);
                var prefab = Resources.Load<GameObject>(src.model);
                if (prefab != null)
                {
                    (int, string, string)[] poses = null;
                    if (baked.Poses != null)
                    {
                        poses = new (int, string, string)[baked.Poses.Length];
                        for (int i = 0; i < poses.Length; i++)
                            poses[i] = ((int)typeof(CrowdRenderer).GetField(baked.Poses[i].state).GetRawConstantValue(), baked.Poses[i].clip, baked.Poses[i].pose);
                    }
                    return CrowdRenderer.BakeModel(name, prefab, go => { CreatureLook.DressSkinned(go, name); if (baked.Prop != null && BakedProps.TryGetValue(baked.Prop, out var add)) add(go); },
                        Clips.WalkSkeleton, baked.Attack ?? atk, Clips.DeathSkeleton,
                        poses, (pose, t01, model) => FeelHooks.RaiseBakePose(name, pose, t01, model), src.size);
                }
            }
            if (row == null || (string)row["by"] != "crowd")
            {
                // Another part draws it (a creature, a boss, a posed kind) and the crowd skips it: a stand-in nobody sees. A kind NOTHING draws is said loudly.
                if (LookTable.By(name) == null) Debug.LogError($"look: nothing draws the enemy {name}: no row in World/Looks.json and no pose table with a present block. Drawn as the stand-in; make things refuses it.");
                row = LookTable.Standin;
            }
            string pose = (string)row["attackPose"];
            if (pose != null && AttackPoses.TryGetValue(pose, out var attackPose)) CrowdRenderer.NextAttackPose = attackPose;
            return CrowdRenderer.Bake((string)row["model"], skel, LookTable.Colour(row["tint"], Color.white), LookTable.Colour(row["glow"], Color.black),
                LookTable.Clip((string)row["walk"]) ?? Clips.WalkA, LookTable.Clip((string)row["attack"]) ?? atk, LookTable.Clip((string)row["die"]) ?? die,
                s * LookTable.F(row, "scale", 1f), LookTable.F(row, "lift", 0f));
        }

        // What a baked kind holds, named in its look row ("prop"): added to the model before it is baked.
        static readonly Dictionary<string, System.Action<GameObject>> BakedProps = new Dictionary<string, System.Action<GameObject>> { ["crossbow"] = BakeCrossbow };

        // Lightning: an arc shot starts a chain at its tower's top; the lightning hits that
        // follow in the same tick's events are its jumps, in order. Each enemy hit throws sparks.
        void Lightning(RenderSnapshot s)
        {
            if (bolts == null) return;
            var names = runner.Sim.ProjectileNames;
            chain.Clear();
            foreach (var e in runner.Events)
            {
                // Lightning has no travel time: the sim sends ShotFired (at the tower) then the Hits.
                if (e.Type == EventTypes.ShotFired && e.Kind >= 0 && e.Kind < names.Count && names[e.Kind] == "arc")
                {
                    if (chain.Count >= 2) bolts.Fire(chain);
                    chain.Clear();
                    var from = TowerTop(s, e.Id, e.X, e.Y);
                    chain.Add(from);
                    Flash(from, new Color(1f, 0.95f, 0.6f), 0.1f);
                }
                else if (e.Type == EventTypes.Hit && e.Kind == DamageKinds.Lightning && chain.Count > 0 && chain.Count < 8)
                {
                    var at = WorldKit.ToWorld(e.X, e.Y, 1.1f);
                    chain.Add(at);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = Random.Range(0f, Mathf.PI * 2f);
                        marks.Spawn(GroundMarks.Kind.Star, at, 0.15f, 0.08f, 0.3f, 0.3f, 0.2f, new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * 2.5f);
                    }
                }
            }
            if (chain.Count >= 2) bolts.Fire(chain);
        }

        static Vector3 TowerTop(RenderSnapshot s, int id, float fx, float fy)
        {
            for (int i = 0; i < s.BuildingCount; i++)
                if (s.BuildingId[i] == id) return WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i], 3.2f);
            return WorldKit.ToWorld(fx, fy, 1.5f);
        }

        // How an enemy dies, on top of its death frames (VFX brief 5b), named in the look table ("effects": kind: "death"): "bones" a
        // skeleton falls apart, "puff" a small one drops in smoke, "purple_burst" the rift mother goes in a big burst with a shake.
        void EnemyDeath(WorldEvent e)
        {
            var names = runner.Sim.EnemyNames;
            string name = e.Kind >= 0 && e.Kind < names.Count ? names[e.Kind] : "";
            var at = WorldKit.ToWorld(e.X, e.Y);
            switch (LookTable.Effect(name, "death"))
            {
                case "bones":
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + Random.Range(-0.4f, 0.4f);
                        marks.Spawn(GroundMarks.Kind.Bone, at + Vector3.up * 0.6f, 0.25f, 0.25f, 1f, 0f, 0.6f, new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * 2.2f);
                    }
                    break;
                case "puff": marks.Spawn(GroundMarks.Kind.Smoke, at, 0.4f, 1f, 0.8f, 0.8f, 0.5f, default, 0.5f); break;
                case "purple_burst":
                    marks.Spawn(GroundMarks.Kind.SpawnRing, at, 0.5f, 8f, 0.6f, 0.4f, 0.3f);
                    marks.Spawn(GroundMarks.Kind.PurpleGlow, at, 6f, 6f, 1.2f, 0f, 1f);
                    Flash(at + Vector3.up, new Color(0.7f, 0.3f, 1f), 0.3f);
                    rig.Shake(0.5f);
                    break;
            }
        }

        // A building's look under a parent, for the UI's ghost: wooden or, placed reinforced, stone
        // (the same makers the world uses). Null for a kind with no maker.
        public GameObject MakeLook(string kind, bool stone, Transform parent)
        {
            return buildings != null ? buildings.Make(kind, parent, stone) : null;
        }

        // A wall line's look from a to b (world points) under a parent, for the UI's wall ghost and the wall
        // upgrade preview: the same pieces the world lays for that kind (palisade, plank, stone, gate,
        // gate_plank, gate_stone). Null for a kind with no look.
        public GameObject MakeWallLook(string kind, Vector3 a, Vector3 b, Transform parent)
        {
            var t = walls != null ? walls.Lay(kind, a, b, parent) : null;
            return t != null ? t.gameObject : null;
        }

        // The same look fitted to new ends, for the UI's pooled wall ghost (WallRenderer.Refit). False: make it again with MakeWallLook.
        public bool RefitWallLook(GameObject look, string kind, Vector3 a, Vector3 b) => walls != null && look != null && walls.Refit(look.transform, kind, a, b);

        // Content's stone model for a building kind: <kind>_stone, else <its oak file>_stone. Null when neither exists.
        public static string LevelFile(string kind, string suffix)
        {
            if (Oak.Has(kind + suffix)) return kind + suffix;
            string file = LookTable.S(LookTable.Building(kind), "oak");
            return file != null && file != kind && Oak.Has(file + suffix) ? file + suffix : null;
        }
        static string StoneFile(string kind) => LevelFile(kind, "_stone");

        // An oak wall piece made `made` metres long, stretched along the line to `length`, laid as it is.
        static WallRenderer.Look OakWall(string file, float made, float length, bool named = true) => new WallRenderer.Look
        {
            Piece = r => { var g = Oak.Make(r, file); g.transform.localScale = new Vector3(1f, 1f, length / made); return g; },
            PieceLength = length, Exact = true, File = named ? file : null,
        };

        static readonly Color WoodTint = new Color(0.82f, 0.6f, 0.4f);

        // A lumber camp: the cut trunk and a small log pile. In the game the feel layer's woodcutter does the cutting.
        public static GameObject CampLook(Transform root, Texture hexTex, float size, bool withAxe = false)
        {
            // One thick stump with a pale cut top, and a small pile of logs beside it (the bar icon
            // shows an axe in the stump).
            var camp = new GameObject("lumber camp");
            camp.transform.SetParent(root, false);
            var bark = WorldKit.Toon(new Color(0.42f, 0.28f, 0.17f), null, 2f);
            var cut = WorldKit.Toon(new Color(0.86f, 0.7f, 0.48f), null, 2f);
            var iron = WorldKit.Toon(new Color(0.62f, 0.64f, 0.68f), null, 2f);
            var p = root.position;
            float r = size * 0.22f, h = size * 0.18f;
            WorldKit.Box(camp.transform, p + Vector3.up * (h / 2f), Quaternion.identity, new Vector3(r * 2f, h / 2f, r * 2f), bark, PrimitiveType.Cylinder);
            WorldKit.Box(camp.transform, p + Vector3.up * (h + 0.01f), Quaternion.identity, new Vector3(r * 1.8f, 0.01f, r * 1.8f), cut, PrimitiveType.Cylinder);
            for (int i = 0; i < 3; i++)
                WorldKit.Box(camp.transform, p + new Vector3(size * 0.32f, 0.12f + 0.2f * (i / 2), -0.25f + 0.25f * i - 0.25f * (i / 2)), Quaternion.Euler(0, 0, 90), new Vector3(0.18f, 0.4f, 0.18f), bark, PrimitiveType.Cylinder);
            if (withAxe)
            {
                var lean = Quaternion.Euler(0, 30f, 30f);
                var top = p + Vector3.up * (h + 0.02f);
                WorldKit.Box(camp.transform, top + lean * Vector3.up * 0.35f, lean, new Vector3(0.07f, 0.8f, 0.07f), bark);
                WorldKit.Box(camp.transform, top + lean * new Vector3(0.12f, 0.02f, 0f), lean, new Vector3(0.3f, 0.2f, 0.05f), iron);
            }
            return camp;
        }

        // The flame cone (VFX brief 2b): flame pictures thrown from the mouth toward the target, each
        // flying the reach in 0.4 s with a spread inside 60 degrees, growing from 0.3 to 1.2 m and fading.
        void FlameCone(RenderSnapshot s, WorldEvent e, float reach, int count)
        {
            int slot = SimIds.Slot(e.Other);
            Vector2 aim = slot < s.Enemies.High && s.Enemies.Alive[slot] ? new Vector2(s.Enemies.X[slot] - e.X, s.Enemies.Y[slot] - e.Y) : Vector2.right;
            if (aim.sqrMagnitude < 0.01f) aim = Vector2.right;
            float baseAngle = Mathf.Atan2(aim.y, aim.x);
            var mouth = WorldKit.ToWorld(e.X, e.Y, 1.6f) + new Vector3(aim.normalized.x, 0, aim.normalized.y) * 0.8f;
            for (int i = 0; i < count; i++)
            {
                float a = baseAngle + Random.Range(-0.5f, 0.5f), len = reach * Random.Range(0.75f, 1.1f);
                var fly = new Vector3(Mathf.Cos(a), -0.25f, Mathf.Sin(a)) * (len / 0.4f);
                marks.Spawn(GroundMarks.Kind.Flame, mouth, 0.3f, 1.2f, 0.4f, 0.4f, 0.25f, fly);
            }
            Flash(mouth, new Color(1f, 0.55f, 0.2f), 0.2f);
        }

        static ProjectileRenderer.Look ShotLook(string name, Mesh arrow)
        {
            Color c = name switch
            {
                "arrow" => new Color(0.85f, 0.7f, 0.45f), "ironArrow" => new Color(0.55f, 0.6f, 0.7f), "stoneArrow" => new Color(0.6f, 0.6f, 0.62f), "fireArrow" => new Color(1f, 0.45f, 0.1f),
                "flame" => new Color(1f, 0.5f, 0.1f), "frost" => new Color(0.6f, 0.9f, 1f), "arc" => new Color(1f, 0.95f, 0.4f),
                "holyPulse" => new Color(1f, 1f, 0.8f), "rock" => new Color(0.55f, 0.53f, 0.5f), "skullRock" => new Color(0.9f, 0.87f, 0.78f), "firePot" => new Color(0.8f, 0.2f, 0.1f),
                "icePot" => new Color(0.2f, 0.6f, 0.75f), _ => Color.white,
            };
            // Trails and lights for the hot, cold and heavy shots; plain arrows fly clean.
            bool hot = name == "flame" || name == "fireArrow" || name == "firePot";
            bool cold = name == "frost" || name == "icePot";
            var trail = hot || cold || (name == "rock" || name == "skullRock") ? WorldKit.Flat(new Color(c.r, c.g, c.b, 0.55f)) : null;
            var light = hot ? new Color(1f, 0.55f, 0.2f, 1f) : cold ? new Color(0.5f, 0.8f, 1f, 1f) : name == "arc" || name == "holyPulse" ? new Color(1f, 0.95f, 0.6f, 1f) : new Color(0, 0, 0, 0);
            // How high it arcs: arrows a little, pots and rocks a lot, bolts of flame and frost almost flat.
            float arc = (name == "rock" || name == "skullRock") ? 5f : name.Contains("Pot") ? 4f : name.Contains("rrow") ? 2.5f : 0.6f;
            // 18 Nov (feel 46e8e0b2): a projectile with a model file of its own name (Art/Feel/missiles: arrow, stoneArrow, ironArrow,
            // bolt, stoneBolt, ironBolt) is drawn from it, tip at its origin, flying point first. Volleys draw their own twelve arrows.
            // feel 2beeebdc: the catapult's rock from its own file, tumbling, keeping its high throw and its dust trail.
            // 19 Nov night (Yassine: a real skull in flight; feel 384aac6f skull_rock, the runner's own head): same flight as our rock.
            if ((name == "rock" || name == "skullRock") && ModelShot(name == "skullRock" && ArtTable.Model("skull_rock") != null ? "skull_rock" : "rock", 14f, arc) is ProjectileRenderer.Look rk) { rk.ArcOfThrow = 0.25f; rk.Trail = trail; rk.Spin = 1.3f; return rk; }
            if (!name.Contains("olley") && name != "fireArrow" && name != "rock" && ModelShot(name, name.Contains("olt") ? 30f : 18f, name.Contains("olt") ? 1f : arc) is ProjectileRenderer.Look own) return own;
            if (name.Contains("rrow") && arrow != null)
                return new ProjectileRenderer.Look { Mesh = arrow, Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * 1.4f, Turn = Quaternion.Euler(90, 0, 0), Speed = 18f, Arc = arc, Trail = name == "fireArrow" ? null : trail, Light = light, Fireball = name == "fireArrow" ? 0.35f : 0f };
            // 17 Nov (Yassine's new ballista, feel's ballista_bolt.glb): the bolt is its own wooden model, tip at its origin and the
            // shaft back along -z, so it flies point first along the arc; one mesh, its own palette material made instanced. A gentle
            // drop (1 m at the middle of a long shot). The sphere stays as the fallback while the model is not in the art table.
            if (name == "bolt")
            {
                var bp = ArtTable.Model("ballista_bolt");
                var mf = bp != null ? bp.GetComponentInChildren<MeshFilter>() : null;
                var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
                if (mf != null && mr != null && mr.sharedMaterial != null)
                    return new ProjectileRenderer.Look { Mesh = mf.sharedMesh, Material = new Material(mr.sharedMaterial) { name = "ballista bolt", enableInstancing = true }, Scale = mf.transform.lossyScale, Turn = mf.transform.rotation, Speed = 30f, Arc = 1f };
            }
            float size = (name == "rock" || name == "skullRock") ? 0.6f : name.Contains("Pot") ? 0.5f : 0.35f;   // the rock 0.6 m across (design, 9 Nov)
            // The fire pot is the fireball picture (0.7 m) in place of a ball; the flame shot is drawn as
            // a cone from the tower (FlameCone), so its own ball is hidden.
            if (name == "firePot") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Light = light, Fireball = 0.7f, Hidden = true };
            if (name.Contains("olley")) return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Hidden = true };   // twelve arrows of its own (WorldGame.Volley)
            if (name == "arc") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Hidden = true };   // drawn as a bolt on landing
            if (name == "flame") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Light = light, Hidden = true };
            if (!((name == "rock" || name == "skullRock") || name.Contains("Pot") || name == "frost" || name == "holyPulse")) StandIns.Add("projectile " + name + " (a plain ball)");
            return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f, c * 0.6f), Scale = Vector3.one * size, Speed = 14f, Arc = arc, Trail = trail, Light = light, ArcOfThrow = (name == "rock" || name == "skullRock") ? 0.25f : 0f };
        }

        static ProjectileRenderer.Look ModelShot(string file, float speed, float arc)
        {
            var mp = ArtTable.Model(file);
            var mf = mp != null ? mp.GetComponentInChildren<MeshFilter>() : null;
            var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || mr.sharedMaterial == null) return null;
            return new ProjectileRenderer.Look { Mesh = mf.sharedMesh, Material = new Material(mr.sharedMaterial) { name = file + " shot", enableInstancing = true }, Scale = mf.transform.lossyScale, Turn = mf.transform.rotation, Speed = speed, Arc = arc };
        }

        static Mesh MeshOf(string path)
        {
            var p = Resources.Load<GameObject>(path);
            if (p == null) return null;
            var mf = p.GetComponentInChildren<MeshFilter>();
            if (mf != null) return mf.sharedMesh;
            var sk = p.GetComponentInChildren<SkinnedMeshRenderer>();
            return sk != null ? sk.sharedMesh : null;
        }
    }
}
