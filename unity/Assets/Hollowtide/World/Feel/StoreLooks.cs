using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // What a building holds, seen on the building. An arrow tower keeps a tub of arrows on its roof rim,
    // one tub per kind of ammo, from 1 to 8 arrows by how full that store is: empty, no tub. A stone
    // arrow's tub is stone and its arrows grey, so the two read apart. A wood arrow is all wood, the
    // others carry their material's colour on the head (7 Nov rule). A storehouse has no stock of its
    // own (all goes to the one pile), so it shows the pile: one tub per kind of arrow in the pile along
    // its front edge, 1 to 8 arrows by count (one more per 5 arrows), and crates for everything else,
    // one per 50 items, up to 6. Everything is drawn instanced, read fresh from the sim every frame.
    public sealed class StoreLooks
    {
        const int MostArrows = 8, MostCrates = 6, ItemsPerCrate = 50;
        const float TubRadius = 0.17f, TubHeight = 0.2f, ArrowLength = 0.62f, ArrowWidth = 0.05f, TipWidth = 0.07f, TipLength = 0.17f, Spread = 0.09f, Lean = 9f;
        const float CrateSize = 0.5f;
        const int ArrowsPerShown = 5;

        // The arrows a storehouse can hold, in the order their tubs stand along its front edge.
        // The items with a "tub" in Looks.json items, in the table's order (21 Nov: the names were typed here).
        static string[] ArrowKinds => arrowKinds ??= System.Array.FindAll(LookTable.KindsOf("items"), k => LookTable.Item(k)?["tub"] != null);
        static string[] arrowKinds;
        // A tub's spot on the front edge, for a storehouse of half width 1 (a bigger one spreads them):
        // between the two front crates, a little inside the edge.
        static readonly Vector2[] FrontTubs = { new Vector2(-0.38f, -0.72f), new Vector2(-0.13f, -0.72f), new Vector2(0.13f, -0.72f), new Vector2(0.38f, -0.72f) };

        // The four spots on a roof rim, front ones first, so a first tub faces the usual camera.
        static readonly Vector2[] Rim = { new Vector2(-0.5f, -0.55f), new Vector2(0.5f, -0.55f), new Vector2(-0.5f, 0.55f), new Vector2(0.5f, 0.55f) };
        // Where crates stand on the tile: the four corners, then two on top of the front ones.
        static readonly Vector3[] CrateSpots =
        {
            new Vector3(-0.72f, 0f, -0.72f), new Vector3(0.72f, 0f, -0.72f), new Vector3(-0.72f, 0f, 0.72f), new Vector3(0.72f, 0f, 0.72f),
            new Vector3(-0.72f, CrateSize, -0.72f), new Vector3(0.72f, CrateSize, -0.72f),
        };

        sealed class Bundle { public InstancedBatch Tub, Shaft, Tip; }
        readonly Dictionary<string, Bundle> bundles = new Dictionary<string, Bundle>();
        readonly HashSet<int> stores = new HashSet<int>();
        ModelStamp crate;

        public static int ArrowsShown(int shots, int maxShots) =>
            shots <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(MostArrows * (float)shots / Mathf.Max(1, maxShots)), 1, MostArrows);

        public static int CratesShown(int pile) => Mathf.Clamp(Mathf.CeilToInt(pile / (float)ItemsPerCrate), 0, MostCrates);

        public static int PileArrowsShown(int count) => count <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(count / (float)ArrowsPerShown), 1, MostArrows);

        Bundle BundleOf(string item)
        {
            if (!bundles.TryGetValue(item, out var bundle)) { bundle = Make(item); bundles[item] = bundle; }
            return bundle;
        }

        public bool IsStorehouse(int building) => stores.Contains(building);

        static Bundle Make(string item)
        {
            var tubWood = new Color(0.45f, 0.3f, 0.18f);
            // A wood arrow is all wood, head included; the others carry their material on the head.
            Color tub = tubWood, shaft = new Color(0.82f, 0.66f, 0.42f), tip = new Color(0.6f, 0.43f, 0.24f);
            var colours = LookTable.Item(item)?["tub"];
            tub = LookTable.Colour(colours?["tub"], tub); shaft = LookTable.Colour(colours?["shaft"], shaft); tip = LookTable.Colour(colours?["tip"], tip);
            var cube = WorldKit.Primitive(PrimitiveType.Cube);
            return new Bundle
            {
                Tub = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cylinder), WorldKit.Toon(tub, null, 1.5f), false),
                Shaft = new InstancedBatch(cube, WorldKit.Toon(shaft, null, 0f), false),
                Tip = new InstancedBatch(cube, WorldKit.Toon(tip, null, 0f), false),
            };
        }

        void Tub(Bundle b, Vector3 at, int arrows)
        {
            b.Tub.Add(Matrix4x4.TRS(at + Vector3.up * TubHeight / 2f, Quaternion.identity, new Vector3(2f * TubRadius, TubHeight / 2f, 2f * TubRadius)));
            for (int i = 0; i < arrows; i++)
            {
                // Six round the edge, then two in the middle, each leaning out a little.
                float a = i < 6 ? i * Mathf.PI / 3f : (i - 6) * Mathf.PI;
                float r = i < 6 ? Spread : Spread * 0.3f;
                var out1 = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var lean = Quaternion.AngleAxis(Lean, Vector3.Cross(Vector3.up, out1));
                var foot = at + out1 * r + Vector3.up * 0.04f;
                b.Shaft.Add(Matrix4x4.TRS(foot + lean * Vector3.up * ArrowLength / 2f, lean, new Vector3(ArrowWidth, ArrowLength, ArrowWidth)));
                b.Tip.Add(Matrix4x4.TRS(foot + lean * Vector3.up * ArrowLength, lean, new Vector3(TipWidth, TipLength, TipWidth)));
            }
        }

        public void Show(Rect view)
        {
            foreach (var b in bundles.Values) { b.Tub.Clear(); b.Shaft.Clear(); b.Tip.Clear(); }
            crate?.Clear();
            stores.Clear();
            var lines = FeelHooks.Stores;
            int arrowsInPile = 0;
            foreach (var kind in ArrowKinds) arrowsInPile += FeelHooks.PileOf(kind);
            int crates = CratesShown(FeelHooks.PileTotal - arrowsInPile);
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Wrecked) continue;
                string store = FeelKinds.Word(line.Kind, "store");   // crates over a storehouse, pile on a tower that shows its ammo
                if (store == "crates") stores.Add(line.BuildingId);
                if (store == null) continue;
                var building = FeelHooks.Building(line.BuildingId);
                if (building == null || !building.gameObject.activeInHierarchy) continue;
                if (building.localScale.y < 1f) continue;   // on the clock: crates and tubs wait for the full height
                var at = building.position;
                if (!view.Contains(new Vector2(at.x, at.z))) continue;
                if (store == "crates")
                {
                    // The spots are laid out for a 2 m storehouse (half width 1); a bigger one spreads them.
                    float half = FeelHooks.BuildingHalf(line.BuildingId);
                    if (half <= 0f) half = 1f;
                    int tubs = 0;
                    foreach (var kind in ArrowKinds)
                    {
                        int shown = PileArrowsShown(FeelHooks.PileOf(kind));
                        if (shown == 0) continue;
                        var front = FrontTubs[tubs++];
                        Tub(BundleOf(kind), at + new Vector3(front.x * half, 0f, front.y * half), shown);
                    }
                    if (crates == 0) continue;
                    crate ??= new ModelStamp("World/Hex/crate_A_small", ArtTable.Texture("hexagons_medieval"), Color.white, CrateSize);
                    for (int k = 0; k < crates; k++)
                    {
                        var spot = CrateSpots[k];
                        crate.Add(Matrix4x4.TRS(at + new Vector3(spot.x * half, spot.y, spot.z * half), Quaternion.Euler(0f, 12f * k, 0f), Vector3.one));
                    }
                    continue;
                }
                float roof = FeelHooks.TowerRoof(line.BuildingId);
                if (roof <= 0f) continue;
                for (int k = 0; k < line.Ammo.Count && k < Rim.Length; k++)
                {
                    var ammo = line.Ammo[k];
                    if (string.IsNullOrEmpty(ammo.Item)) continue;
                    int arrows = ArrowsShown(ammo.Shots, ammo.MaxShots);
                    if (arrows == 0) continue;
                    Tub(BundleOf(ammo.Item), at + new Vector3(Rim[k].x, roof, Rim[k].y), arrows);
                }
            }
            foreach (var b in bundles.Values) { b.Tub.Draw(); b.Shaft.Draw(); b.Tip.Draw(); }
            crate?.Draw();
        }
    }
}
