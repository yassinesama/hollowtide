using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide
{
    // The Unity twin of the Godot cast showcase: same field, same cast, same sparring ring, same
    // camera and keys, so the two engines can be compared side by side.
    // Keys: D day or night, O slow orbit, Q and E turn, wheel or + and - or the buttons zoom,
    // F close look at the ring. Start the build with "-shots" to take the screenshots and quit.
    public class CastShowcase : MonoBehaviour
    {
        static readonly Color OurSide = new Color(1f, 0.86f, 0.45f);
        static readonly Color Hollow = new Color(0.85f, 0.6f, 1f);
        static readonly string[] KnightProps = { "Rectangle_Shield", "Spike_Shield", "Badge_Shield", "1H_Sword_Offhand", "2H_Sword" };
        static readonly string[] BarbProps = { "Barbarian_Round_Shield", "1H_Axe_Offhand", "2H_Axe", "Mug" };

        static List<CastDef> Cast() => new List<CastDef>
        {
            new CastDef { Name = "Hero", Model = "Knight", Texture = "knight_texture", LabelColor = OurSide, Hide = KnightProps },
            new CastDef { Name = "Archer", Model = "RogueHooded", Texture = "rogue_texture", LabelColor = OurSide,
                Hide = new[] { "Knife_Offhand", "Throwable", "Knife", "2H_Crossbow" },
                Attach = new[] { ("chest", "quiver", new Vector3(0f, 0.25f, -0.45f), new Vector3(0, 0, 25)) } },
            new CastDef { Name = "Mage", Model = "Mage", Texture = "mage_texture", LabelColor = OurSide,
                Hide = new[] { "Spellbook", "Spellbook_open", "1H_Wand" } },
            new CastDef { Name = "Builder", Model = "Barbarian", Texture = "barbarian_texture", LabelColor = OurSide, Hide = BarbProps,
                Tint = new Color(1f, 0.62f, 0.3f), TintParts = new[] { "Body", "Cape", "Leg", "Hat" } },
            new CastDef { Name = "Farmer", Model = "Barbarian", Texture = "barbarian_texture", LabelColor = OurSide,
                Hide = new[] { "Barbarian_Round_Shield", "1H_Axe_Offhand", "2H_Axe", "Mug", "1H_Axe", "Barbarian_Hat" },
                Tint = new Color(0.55f, 1f, 0.45f), TintParts = new[] { "Body", "Cape", "Leg" } },
            new CastDef { Name = "Runner", Model = "Skeleton_Minion", Texture = "skeleton_texture", LabelColor = Hollow, Walk = "Running_C", Speed = 3.2f },
            new CastDef { Name = "Armoured husk", Model = "Skeleton_Warrior", Texture = "skeleton_texture", LabelColor = Hollow,
                Idle = "Idle_Combat", Walk = "Walking_D_Skeletons", Speed = 1.1f,
                Attach = new[] { ("handslot.r", "Skeleton_Blade", Vector3.zero, Vector3.zero), ("handslot.l", "Skeleton_Shield_Large_A", Vector3.zero, Vector3.zero) } },
            new CastDef { Name = "Ice elemental", Model = "Skeleton_Mage", Texture = "skeleton_texture", LabelColor = Hollow,
                Tint = new Color(0.45f, 0.75f, 1f), Glow = new Color(0.1f, 0.25f, 0.5f),
                Attach = new[] { ("handslot.r", "Skeleton_Staff", Vector3.zero, Vector3.zero) } },
            new CastDef { Name = "Fire elemental", Model = "Skeleton_Mage", Texture = "skeleton_texture", LabelColor = Hollow,
                Tint = new Color(1f, 0.4f, 0.25f), Glow = new Color(0.7f, 0.2f, 0.03f),
                Attach = new[] { ("handslot.r", "Skeleton_Staff", Vector3.zero, Vector3.zero) } },
            new CastDef { Name = "Ghost", Model = "Skeleton_Rogue", Texture = "skeleton_texture", LabelColor = Hollow, Alpha = 0.5f,
                Tint = new Color(0.8f, 0.95f, 1f), Float = 0.45f, Walk = "Idle_B", Idle = "Idle_B", Speed = 1f },
        };

        static readonly SparringRing.Moves HeroMoves = new SparringRing.Moves {
            Attacks = new[] { "1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Chop", "1H_Melee_Attack_Stab" },
            Hits = new[] { "Hit_A", "Block_Hit", "Hit_B" }, Guard = "Blocking" };
        static readonly SparringRing.Moves HuskMoves = new SparringRing.Moves {
            Attacks = new[] { "1H_Melee_Attack_Chop", "1H_Melee_Attack_Slice_Horizontal" },
            Hits = new[] { "Block_Hit", "Hit_A", "Hit_B" }, Guard = "Idle_Combat" };

        // Day and night, same numbers as the Godot scene.
        static readonly Color DaySun = new Color(1f, 0.95f, 0.85f), NightSun = new Color(0.45f, 0.55f, 1f);
        const float DaySunEnergy = 1.35f, NightSunEnergy = 0.9f;
        static readonly Color DayAmbient = new Color(0.62f, 0.68f, 0.8f) * 0.55f, NightAmbient = new Color(0.22f, 0.27f, 0.5f) * 0.8f;
        static readonly Color DaySky = new Color(0.45f, 0.65f, 0.9f), NightSky = new Color(0.04f, 0.05f, 0.13f);
        static readonly Color DayGround = new Color(0.3f, 0.5f, 0.2f), NightGround = new Color(0.2f, 0.32f, 0.2f);

        const float ZoomMin = 5f, ZoomMax = 60f, ZoomStep = 4f, Pitch = 55f;
        float distance = 34f, targetDistance = 34f, yaw, night, nightTarget;
        bool orbit, closeLook, wasClose;

        // Where the camera looks: the whole field, the ring, the mage lane, the archer lane.
        static readonly (Vector3 at, float dist)[] Focus = {
            (Vector3.zero, 34f), (Vector3.zero, 11f), (new Vector3(-6.75f, 0, 8), 11f), (new Vector3(-6.5f, 0, -8), 11f),
            (Factory.FactoryArea.Centre, 44f),   // 5: the factory, whole
            (Factory.FactoryArea.Centre, 10f) }; // 6: follow the hero in the factory
        int focus;
        Vector3? lookAt;   // set from the page address, "at=x_z", for screenshots of one spot
        Vector3 pivot;
        float shake;
        CombatYard yard;

        void LookAtSpot(int i) { focus = i; targetDistance = Focus[i].dist; }

        // In the browser, the page address can set the start view, for hidden screenshots:
        // index.html?view=3&night=1 starts close on the mage lane at night.
        void ReadWebAddress()
        {
            var url = Application.absoluteURL;
            int q = url.IndexOf('?');
            if (q < 0) return;
            foreach (var pair in url.Substring(q + 1).Split('&'))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] == "view" && int.TryParse(kv[1], out var v))
                {
                    LookAtSpot(Mathf.Clamp(v - 1, 0, Focus.Length - 1));
                    distance = targetDistance;
                    pivot = Focus[focus].at;
                }
                else if (kv[0] == "at")
                {
                    var xz = kv[1].Split('_');
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    if (xz.Length == 2 && float.TryParse(xz[0], System.Globalization.NumberStyles.Float, inv, out var x) && float.TryParse(xz[1], System.Globalization.NumberStyles.Float, inv, out var z))
                    { lookAt = new Vector3(x, 0, z); pivot = lookAt.Value; }
                }
                else if (kv[0] == "night" && kv[1] == "1") { night = nightTarget = 1f; ApplyLight(); }
                else if (kv[0] == "zoom" && float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var z))
                    distance = targetDistance = Mathf.Clamp(z, ZoomMin, ZoomMax);
            }
        }

        Shader toon;
        Light sun;
        Camera cam;
        Material groundMat;
        readonly List<CastMember> members = new List<CastMember>();
        GUIStyle labelStyle, shadowStyle, helpStyle, buttonStyle;

        void Start()
        {
            toon = Resources.Load<Shader>("HollowtideToon");
            BuildWorld();
            BuildCamera();
            var cast = Cast();
            var byName = new Dictionary<string, CastDef>();
            for (int i = 0; i < cast.Count; i++)
            {
                var m = Spawn(cast[i], 100 + i);
                // Start everyone on the right half of the field, away from the yard lanes on the left.
                float ang = Mathf.Deg2Rad * Mathf.Lerp(-75f, 75f, (float)i / (cast.Count - 1));
                m.transform.position = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 9f;
                m.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                byName[cast[i].Name] = cast[i];
            }
            var hero = Spawn(byName["Hero"], 900);
            var husk = Spawn(byName["Armoured husk"], 901);
            var ring = new GameObject("SparringRing").AddComponent<SparringRing>();
            ring.Begin(hero, HeroMoves, husk, HuskMoves);
            ring.Shake += s => shake = Mathf.Max(shake, s);
            // The yard: one more Mage, Runner, Archer and Armoured husk, each standing in its lane.
            yard = new GameObject("CombatYard").AddComponent<CombatYard>();
            yard.Begin(Spawn(byName["Mage"], 910), Spawn(byName["Runner"], 911), Spawn(byName["Archer"], 912), Spawn(byName["Armoured husk"], 913));
            // The factory proof, east of the field: belts, drill, forge, splitter, tower, storehouse, Hearthfire.
            new GameObject("FactoryArea").AddComponent<Factory.FactoryArea>().Build(toon, groundMat, Spawn, byName["Hero"]);
            ApplyLight();
            ReadWebAddress();
            foreach (var arg in System.Environment.GetCommandLineArgs())
                if (arg == "-shots") StartCoroutine(TakeShots());
        }

        CastMember Spawn(CastDef def, int seed)
        {
            var go = new GameObject(def.Name);
            var m = go.AddComponent<CastMember>();
            m.Setup(def, toon, seed);
            members.Add(m);
            return m;
        }

        Material ToonMaterial(Color c, Texture tex = null)
        {
            var m = new Material(toon);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_OutlineWidth", 0f);
            return m;
        }

        void BuildWorld()
        {
            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Hard;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(3.4f, 1, 3.4f);
            groundMat = ToonMaterial(DayGround);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            var dirt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dirt.transform.localScale = new Vector3(6.4f, 0.02f, 6.4f);
            dirt.transform.position = new Vector3(0, 0.02f, 0);
            dirt.GetComponent<Renderer>().sharedMaterial = ToonMaterial(new Color(0.45f, 0.33f, 0.2f));
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.transform.localScale = new Vector3(6.9f, 0.015f, 6.9f);
            rim.transform.position = new Vector3(0, 0.012f, 0);
            rim.GetComponent<Renderer>().sharedMaterial = ToonMaterial(new Color(0.45f, 0.43f, 0.42f));

            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            string[] props = { "tree_single_A", "tree_single_B", "trees_A_medium", "rock_single_A", "rock_single_B" };
            for (int n = 0; n < 46; n++)
            {
                int side = rng.Next(0, 4);
                float along = R(-16f, 16f), depth = R(13.8f, 16.5f);
                var p = side switch
                {
                    1 => new Vector3(along, 0, -depth),
                    2 => new Vector3(depth, 0, along),
                    3 => new Vector3(-depth, 0, along),
                    _ => new Vector3(along, 0, depth),
                };
                var name = rng.NextDouble() < 0.8 ? props[rng.Next(0, 3)] : props[rng.Next(3, 5)];
                PlaceProp(name, p, R(0f, 360f), R(1.6f, 2.4f));
            }
            foreach (var p in new[] { new Vector3(10, 0, -2), new Vector3(9, 0, 7), new Vector3(7, 0, -9), new Vector3(3, 0, 11) })
                PlaceProp(props[0], p, 0f, 2f);
        }

        void PlaceProp(string name, Vector3 pos, float yawDeg, float scale)
        {
            var prefab = Resources.Load<GameObject>("Hex/" + name);
            if (prefab == null) { Debug.LogWarning("missing prop " + name); return; }
            var go = Instantiate(prefab, pos, Quaternion.Euler(0, yawDeg, 0));
            go.transform.localScale = Vector3.one * scale;
            var tex = Resources.Load<Texture2D>("Hex/hexagons_medieval");
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) { mats[i] = ToonMaterial(Color.white, tex); mats[i].SetFloat("_OutlineWidth", 3f); }
                r.sharedMaterials = mats;
            }
        }

        void BuildCamera()
        {
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.farClipPlane = 200f;
            cam.gameObject.tag = "MainCamera";
            PlaceCamera();
        }

        void ZoomBy(float amount) => targetDistance = Mathf.Clamp(targetDistance + amount * targetDistance / 20f, ZoomMin, ZoomMax);

        void PlaceCamera()
        {
            float closeness = Mathf.InverseLerp(ZoomMax, ZoomMin, distance);
            float p = Mathf.Deg2Rad * Mathf.Lerp(Pitch, 28f, closeness * closeness);
            var offset = new Vector3(0, Mathf.Sin(p) * distance, -Mathf.Cos(p) * distance);
            offset = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0) * offset;
            var aim = focus == 5 && Factory.FactoryArea.Instance != null ? Factory.FactoryArea.Instance.HeroPos : Focus[focus].at;
            if (lookAt.HasValue) aim = lookAt.Value;
            pivot = Vector3.Lerp(pivot, aim, focus == 5 ? 0.15f : 0.08f);
            var jolt = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0) * shake * closeness;
            cam.transform.position = pivot + offset;
            cam.transform.LookAt(pivot + new Vector3(0, Mathf.Lerp(0f, 1f, closeness), 0));
            cam.transform.position += cam.transform.rotation * jolt;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.D)) nightTarget = nightTarget > 0.5f ? 0f : 1f;
            if (Input.GetKeyDown(KeyCode.O)) orbit = !orbit;
            if (Input.GetKeyDown(KeyCode.F)) LookAtSpot((focus + 1) % Focus.Length);
            if (Input.GetKeyDown(KeyCode.Alpha1)) LookAtSpot(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) LookAtSpot(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) LookAtSpot(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) LookAtSpot(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) LookAtSpot(4);
            if (Input.GetKeyDown(KeyCode.Alpha6)) LookAtSpot(5);
            shake = Mathf.Max(0f, shake - dt * 1.5f);
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus)) ZoomBy(-ZoomStep);
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) ZoomBy(ZoomStep);
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f) ZoomBy(-wheel * ZoomStep * 0.5f);
            if (orbit) yaw += 0.12f * dt;
            if (Input.GetKey(KeyCode.Q)) yaw -= dt;
            if (Input.GetKey(KeyCode.E)) yaw += dt;
            if (closeLook != wasClose) { wasClose = closeLook; LookAtSpot(closeLook ? 1 : 0); }
            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-8f * dt));
            // Day and night take two seconds to swap, like the Godot tween.
            night = Mathf.MoveTowards(night, nightTarget, dt / 2f);
            ApplyLight();
            PlaceCamera();
        }

        void ApplyLight()
        {
            float t = Mathf.SmoothStep(0f, 1f, night);
            sun.color = Color.Lerp(DaySun, NightSun, t);
            sun.intensity = Mathf.Lerp(DaySunEnergy, NightSunEnergy, t);
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(55f, 35f, t), 35f + 60f * t, 0);
            Shader.SetGlobalColor("_HollowtideAmbient", Color.Lerp(DayAmbient, NightAmbient, t));
            if (cam != null) cam.backgroundColor = Color.Lerp(DaySky, NightSky, t);
            groundMat.SetColor("_BaseColor", Color.Lerp(DayGround, NightGround, t));
        }

        void OnGUI()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                shadowStyle = new GUIStyle(labelStyle);
                shadowStyle.normal.textColor = new Color(0.05f, 0.04f, 0.06f);
                helpStyle = new GUIStyle(GUI.skin.label) { fontSize = 18 };
                helpStyle.normal.textColor = Color.white;
                buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 34 };
            }
            foreach (var m in members)
            {
                var sp = cam.WorldToScreenPoint(m.transform.position + Vector3.up * m.LabelHeight);
                if (sp.z < 0) continue;
                var rect = new Rect(sp.x - 120, Screen.height - sp.y - 14, 240, 28);
                labelStyle.normal.textColor = m.Def.LabelColor;
                foreach (var o in new[] { new Vector2(-2, 0), new Vector2(2, 0), new Vector2(0, -2), new Vector2(0, 2) })
                    GUI.Label(new Rect(rect.x + o.x, rect.y + o.y, rect.width, rect.height), m.Def.Name, shadowStyle);
                GUI.Label(rect, m.Def.Name, labelStyle);
            }
            GUI.Label(new Rect(16, 10, 1400, 30), "Unity   D: day or night     O: slow orbit     Q E: turn     zoom: wheel, + -, or the buttons     look at: 1 field  2 ring  3 mage  4 archer  5 factory  6 hero  (F: next)", helpStyle);
            if (focus >= 4) GUI.Label(new Rect(16, 34, 1400, 30), "factory: click the ground to walk   Space at the storehouse: load iron bars   L: load wood   Space at the tower or the Hearthfire: unload   (left alone, the hero runs a demo loop)", helpStyle);
            if (GUI.Button(new Rect(Screen.width - 84, Screen.height - 164, 64, 64), "+", buttonStyle)) ZoomBy(-ZoomStep);
            if (GUI.Button(new Rect(Screen.width - 84, Screen.height - 88, 64, 64), "-", buttonStyle)) ZoomBy(ZoomStep);
        }

        IEnumerator TakeShots()
        {
            var dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "docs", "screenshots"));
            var env = System.Environment.GetEnvironmentVariable("SHOTS_DIR");
            if (!string.IsNullOrEmpty(env)) dir = env;
            System.IO.Directory.CreateDirectory(dir);
            yield return new WaitForSeconds(4f);
            Shot(dir, "unity-01-day.png");
            closeLook = true;
            yield return new WaitForSeconds(3.3f);
            Shot(dir, "unity-02-fight.png");
            closeLook = false; wasClose = false;
            targetDistance = ZoomMin;
            yield return new WaitForSeconds(2.5f);
            Shot(dir, "unity-04-zoomed-in.png");
            targetDistance = 34f;
            nightTarget = 1f;
            yield return new WaitForSeconds(3.5f);
            Shot(dir, "unity-03-night.png");
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        static void Shot(string dir, string name)
        {
            var path = System.IO.Path.Combine(dir, name);
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("screenshot saved: " + path);
        }
    }
}
