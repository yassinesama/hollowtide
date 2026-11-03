using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Factory
{
    // The factory proof of concept, hand placed east of the field. A drill on an iron seam drops
    // iron ore on a belt, a forge turns ore into iron bars, a splitter sends bars alternately to an
    // arrow tower (its hopper fills, the tower shoots a target) and to a storehouse (its pile grows).
    // A sample belt carries one of every item so they can be judged side by side. The hero carries
    // stacks from the storehouse to the tower and the Hearthfire. Nothing here is the real game sim.
    public class FactoryArea : MonoBehaviour
    {
        public static FactoryArea Instance;
        public static readonly Vector3 Centre = new Vector3(60, 0, 0);

        public Vector3 HeroPos => hero != null ? hero.transform.position : Centre;
        public Vector3 StoreTop, TowerTop, HearthTop;
        public Vector3 StoreStand, TowerStand, HearthStand;
        public int Hopper, HopperIncoming;
        public readonly Dictionary<Kind, int> Pile = new Dictionary<Kind, int>();
        public float Fuel = 4f;

        Lane l1, l2, toTower, toStore, sample;
        bool forgeBusy, splitToTower = true;
        float forgeT, drillT, sampleT, towerT, smokeT, time;
        int sampleIdx;
        Vector3 forgeAt, targetAt, drillAt, splitterAt;
        CarryHero hero;
        readonly List<Transform> flames = new List<Transform>();
        Light hearthLight;
        AudioSource audioSource;
        AudioClip tick;
        GUIStyle tag, counter;
        Texture2D white;
        float towerPop, storePop, hearthPop;

        Vector3 P(float x, float z) => Centre + new Vector3(x, 0, z);

        public void Build(Shader toon, Material ground, Func<CastDef, int, CastMember> spawn, CastDef heroDef)
        {
            Instance = this;
            Items.Init(toon);
            Pile[Kind.IronBar] = FactoryConfig.StartBars;
            Pile[Kind.Wood] = FactoryConfig.StartWood;

            // Its own patch of grass, sharing the field's ground colour so day and night still work.
            var g = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            g.transform.position = Centre + new Vector3(-1, -0.002f, 2);
            g.transform.localScale = new Vector3(5.0f, 1, 4.6f);
            g.GetComponent<Renderer>().sharedMaterial = ground;

            // The iron seam (a node) and the drill on it.
            drillAt = P(-20.5f, -10);
            var seam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(seam.GetComponent<Collider>());
            seam.transform.SetParent(transform, false);
            seam.transform.position = drillAt + Vector3.up * 0.03f;
            seam.transform.localScale = new Vector3(4.6f, 0.03f, 4.6f);
            seam.GetComponent<Renderer>().sharedMaterial = Items.Toon(new Color(0.42f, 0.29f, 0.17f), null, 0f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.3f;
                var rock = new GameObject("seam rock");
                rock.transform.SetParent(transform, false);
                rock.transform.position = drillAt + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.0f;
                Items.Piece(rock, "HexFull/rock_single_E", Resources.Load<Texture2D>("HexFull/hexagons_medieval"), new Color(0.75f, 0.42f, 0.3f), 0.7f);
            }
            Building("HexFull/building_mine_blue", drillAt, 3.4f, 90f);

            // Belts. l1: drill to forge. l2: forge to splitter, with two corners. Then the two branches.
            l1 = new Lane(new List<Vector3> { P(-18.6f, -10), P(-6.6f, -10) }) { GrowAtStart = true, ShrinkAtEnd = true };
            l2 = new Lane(new List<Vector3> { P(-3.4f, -10), P(8, -10), P(8, 4), P(13.5f, 4) }) { GrowAtStart = true };
            toTower = new Lane(new List<Vector3> { P(14, 4.5f), P(14, 10.4f) }) { ShrinkAtEnd = true };
            toStore = new Lane(new List<Vector3> { P(14, 3.5f), P(14, -3.6f) }) { ShrinkAtEnd = true };
            sample = new Lane(new List<Vector3> { P(-18, 16), P(6, 16) }) { GrowAtStart = true, ShrinkAtEnd = true };
            foreach (var lane in new[] { l1, l2, toTower, toStore, sample }) Belt.Build(lane, transform);

            forgeAt = P(-5, -10);
            Building("HexFull/building_blacksmith_blue", forgeAt, 3.2f, 0f);
            splitterAt = P(14, 4);
            Belt.Box(transform, splitterAt + Vector3.up * 0.3f, Quaternion.identity, new Vector3(1.2f, 0.6f, 1.2f), new Color(0.23f, 0.23f, 0.25f), 3f);
            Belt.Box(transform, splitterAt + Vector3.up * 0.62f, Quaternion.Euler(0, 45, 0), new Vector3(0.5f, 0.06f, 0.5f), new Color(0.95f, 0.75f, 0.3f), 0f);

            var tower = Building("HexFull/building_tower_A_blue", P(14, 12.2f), 3f, 180f);
            TowerTop = new Vector3(tower.x, Items.Bounds(transform.GetChild(transform.childCount - 1)).max.y + 0.3f, tower.z);
            TowerStand = P(11.3f, 12.2f);
            var store = Building("HexFull/building_market_blue", P(14, -5.8f), 3.6f, 0f);
            StoreTop = new Vector3(store.x, Items.Bounds(transform.GetChild(transform.childCount - 1)).max.y + 0.2f, store.z);
            StoreStand = P(11f, -5.8f);
            for (int i = 0; i < 3; i++) Building("HexFull/crate_A_big", P(16.4f, -7.2f + i * 0.9f), 0.8f, i * 20f);

            targetAt = P(14, 20);
            Building("HexFull/target", targetAt, 1.4f, 0f);

            // The sample belt: a crate it starts from and a barrel it ends in.
            Building("HexFull/crate_A_small", P(-19.2f, 16), 1.1f, 0f);
            Building("HexFull/barrel", P(7, 16), 1.0f, 0f);

            BuildHearth(P(-2, 4));

            var h = spawn(heroDef, 950);
            h.transform.position = StoreStand + new Vector3(-2, 0, 0);
            hero = h.gameObject.AddComponent<CarryHero>();
            hero.Setup(h, this);

            audioSource = gameObject.AddComponent<AudioSource>();
            tick = MakeTick();
            if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null) Camera.main.gameObject.AddComponent<AudioListener>();
            white = Texture2D.whiteTexture;
        }

        Vector3 Building(string path, Vector3 at, float footprint, float yaw)
        {
            var root = new GameObject(path);
            root.transform.SetParent(transform, false);
            root.transform.position = at;
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var go = Items.Piece(root, path, Resources.Load<Texture2D>("HexFull/hexagons_medieval"), Color.white, 1f);
            // Scale by the ground footprint, not by the height.
            var b = Items.Bounds(go.transform);
            float wide = Mathf.Max(b.size.x, b.size.z);
            if (wide > 0.0001f) go.transform.localScale *= footprint / wide;
            Items.Fit(go.transform, Mathf.Max(Items.Bounds(go.transform).size.x, Mathf.Max(Items.Bounds(go.transform).size.y, Items.Bounds(go.transform).size.z)));
            return at;
        }

        void BuildHearth(Vector3 at)
        {
            HearthStand = at + new Vector3(0, 0, -2.4f);
            HearthTop = at + Vector3.up * 1.0f;
            var hexTex = Resources.Load<Texture2D>("HexFull/hexagons_medieval");
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                var r = new GameObject("hearth stone");
                r.transform.SetParent(transform, false);
                r.transform.position = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.25f;
                Items.Piece(r, "HexFull/rock_single_C", hexTex, Color.white, 0.6f);
            }
            var logs = new GameObject("hearth logs");
            logs.transform.SetParent(transform, false);
            logs.transform.position = at;
            Items.Piece(logs, "HexFull/resource_lumber", hexTex, new Color(0.7f, 0.55f, 0.45f), 1.3f);
            Color[] cols = { new Color(1f, 0.35f, 0.05f, 0.85f), new Color(1f, 0.6f, 0.1f, 0.85f), new Color(1f, 0.9f, 0.4f, 0.9f) };
            for (int i = 0; i < 3; i++)
            {
                var f = Effects.Ball(transform, 1f, Effects.GlowMaterial(cols[i]));
                f.transform.position = at + Vector3.up * (0.5f + i * 0.25f);
                flames.Add(f.transform);
            }
            var lg = new GameObject("hearth light");
            lg.transform.SetParent(transform, false);
            lg.transform.position = at + Vector3.up * 1.5f;
            hearthLight = lg.AddComponent<Light>();
            hearthLight.type = LightType.Point;
            hearthLight.color = new Color(1f, 0.6f, 0.25f);
        }

        public bool NearStore(Vector3 p) => Vector3.Distance(Flat(p), Flat(StoreStand)) < 3.5f;
        public bool NearTower(Vector3 p) => Vector3.Distance(Flat(p), Flat(TowerStand)) < 3.5f;
        public bool NearHearth(Vector3 p) => Vector3.Distance(Flat(p), Flat(HearthStand)) < 3.5f;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        public void Tick() { if (audioSource != null) audioSource.PlayOneShot(tick, 0.35f); }
        public void PopTower() { towerPop = 1f; }
        public void PopStore() { storePop = 1f; }
        public void Feed() { Fuel = Mathf.Min(Fuel + 1f, 14f); hearthPop = 1f; Effects.Burst(HearthTop, 6, new Color(1f, 0.6f, 0.1f), 2f, 0.18f, 0.4f, 1.2f); }

        void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            Belt.Scroll(time);

            // Drill: one ore every few seconds when there is room at the start of the belt.
            drillT += dt;
            if (drillT >= FactoryConfig.DrillEvery && l1.HasRoom) { drillT = 0f; l1.Add(new BeltItem { Kind = Kind.IronOre, Go = Items.Make(Kind.IronOre, drillAt) }); }

            // Forge: takes one ore, works, puts one bar out.
            l1.TryTake = it => { if (forgeBusy) return false; forgeBusy = true; forgeT = 0f; Destroy(it.Go); return true; };
            if (forgeBusy)
            {
                forgeT += dt;
                smokeT -= dt;
                if (smokeT <= 0f) { smokeT = 0.35f; Effects.Burst(forgeAt + Vector3.up * 3.2f, 1, new Color(0.35f, 0.33f, 0.32f, 0.7f), 0.4f, 0.4f, 1.2f, 1.0f); }
                if (forgeT >= FactoryConfig.ForgeTime && l2.HasRoom) { forgeBusy = false; l2.Add(new BeltItem { Kind = Kind.IronBar, Go = Items.Make(Kind.IronBar, forgeAt) }); }
            }

            // Splitter: one to the tower, the next to the storehouse; if one side is full, the other.
            l2.TryTake = it =>
            {
                var first = splitToTower ? toTower : toStore;
                var second = splitToTower ? toStore : toTower;
                if (first.HasRoom) { first.Add(it); splitToTower = !splitToTower; return true; }
                if (second.HasRoom) { second.Add(it); return true; }
                return false;
            };
            toTower.TryTake = it => { if (Hopper + HopperIncoming >= FactoryConfig.HopperMax) return false; Hopper++; PopTower(); Destroy(it.Go); return true; };
            toStore.TryTake = it => { Pile[it.Kind] = Pile.TryGetValue(it.Kind, out var n) ? n + 1 : 1; PopStore(); Destroy(it.Go); return true; };
            sample.TryTake = it => { Destroy(it.Go); return true; };

            sampleT += dt;
            if (sampleT >= FactoryConfig.SampleEvery && sample.HasRoom)
            {
                sampleT = 0f;
                var k = Items.All[sampleIdx++ % Items.All.Length];
                sample.Add(new BeltItem { Kind = k, Go = Items.Make(k, P(-18, 16)) });
            }

            foreach (var lane in new[] { l1, l2, toTower, toStore, sample }) lane.Tick(dt);

            // Tower: one shot at the target while the hopper has ammo.
            towerT += dt;
            if (Hopper > 0 && towerT >= FactoryConfig.TowerShotEvery)
            {
                towerT = 0f;
                Hopper--;
                new GameObject("bolt").AddComponent<Bolt>().Setup(TowerTop, targetAt + Vector3.up * 0.8f, Resources.Load<GameObject>("Props/arrow"),
                    p => Effects.Burst(p, 8, new Color(1f, 0.75f, 0.2f), 3f, 0.12f, 0.3f));
            }

            // Hearthfire: burns its fuel down slowly; more fuel, bigger flame.
            Fuel = Mathf.Max(1f, Fuel - dt / 10f);
            float size = 0.45f + Fuel * 0.09f;
            for (int i = 0; i < flames.Count; i++)
            {
                float flick = 1f + Mathf.Sin(time * (9f + i * 3f) + i) * 0.08f;
                float s = size * (1f - i * 0.25f) * flick * (1f + hearthPop * 0.3f);
                flames[i].localScale = Vector3.one * s;
                flames[i].position = HearthTop - Vector3.up * 0.5f + Vector3.up * (s * 0.4f + i * size * 0.35f);
            }
            hearthLight.intensity = 1.5f + Fuel * 0.25f + Mathf.Sin(time * 11f) * 0.2f;
            hearthLight.range = 4f + Fuel * 0.5f;
            towerPop = Mathf.Max(0f, towerPop - dt * 4f);
            storePop = Mathf.Max(0f, storePop - dt * 4f);
            hearthPop = Mathf.Max(0f, hearthPop - dt * 3f);
        }

        // Floating counters and small tags, drawn as screen text like the cast names.
        void OnGUI()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (tag == null)
            {
                tag = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
                tag.normal.textColor = new Color(0.92f, 0.9f, 0.85f);
                counter = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            if (Vector3.Distance(cam.transform.position, Centre) > 90f) return;
            Counter(cam, TowerTop + Vector3.up * 0.8f, $"hopper {Hopper} / {FactoryConfig.HopperMax}", Hopper / (float)FactoryConfig.HopperMax, new Color(1f, 0.86f, 0.45f), towerPop);
            Pile.TryGetValue(Kind.IronBar, out var bars);
            Pile.TryGetValue(Kind.Wood, out var wood);
            Counter(cam, StoreTop + Vector3.up * 0.8f, $"pile: {bars} iron bars, {wood} wood", -1f, new Color(0.9f, 0.85f, 0.7f), storePop);
            Counter(cam, HearthTop + Vector3.up * 2.2f, $"Hearthfire, fuel {Mathf.FloorToInt(Fuel)}", Fuel / 14f, new Color(1f, 0.6f, 0.25f), hearthPop);
            Tag(cam, drillAt + Vector3.up * 3.6f, "drill on an iron seam");
            Tag(cam, forgeAt + Vector3.up * 4.0f, "forge: ore in, bar out");
            Tag(cam, splitterAt + Vector3.up * 1.4f, "splitter");
            Tag(cam, P(-6, 17.6f), "sample belt: one of every item");
            // Item names on the sample belt only when the camera is close enough to read them.
            if (Vector3.Distance(cam.transform.position, P(-6, 16)) < 26f)
                foreach (var it in sample.ItemsOnIt) Tag(cam, it.Go.transform.position + Vector3.up * 0.9f, Pretty(it.Kind));
        }

        static string Pretty(Kind k) => k switch
        {
            Kind.IronOre => "iron ore", Kind.IronBar => "iron bar", Kind.IronArrows => "iron arrows",
            _ => k.ToString().ToLowerInvariant(),
        };

        void Tag(Camera cam, Vector3 world, string text)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) return;
            GUI.Label(new Rect(sp.x - 90, Screen.height - sp.y - 10, 180, 20), text, tag);
        }

        void Counter(Camera cam, Vector3 world, string text, float fill, Color c, float pop)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) return;
            float w = Mathf.Max(220, text.Length * 10 + 30), h = fill >= 0 ? 44 : 28;
            var r = new Rect(sp.x - w / 2, Screen.height - sp.y - h / 2 - pop * 6f, w, h);
            GUI.color = new Color(0.05f, 0.04f, 0.06f, 0.75f);
            GUI.DrawTexture(r, white);
            GUI.color = Color.white;
            counter.normal.textColor = Color.Lerp(c, Color.white, pop);
            counter.fontSize = 17 + Mathf.RoundToInt(pop * 3);
            GUI.Label(new Rect(r.x, r.y + 2, w, 24), text, counter);
            if (fill >= 0)
            {
                var bar = new Rect(r.x + 12, r.y + 30, w - 24, 8);
                GUI.color = new Color(0.25f, 0.25f, 0.28f);
                GUI.DrawTexture(bar, white);
                GUI.color = c;
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(fill), bar.height), white);
                GUI.color = Color.white;
            }
        }

        // A short click, made from a sine wave that fades out fast.
        static AudioClip MakeTick()
        {
            int rate = 44100, n = 2400;
            var clip = AudioClip.Create("tick", n, 1, rate, false);
            var data = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)rate; data[i] = Mathf.Sin(2f * Mathf.PI * 1600f * t) * Mathf.Exp(-t * 70f); }
            clip.SetData(data, 0);
            return clip;
        }
    }
}
