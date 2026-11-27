using UnityEngine;

namespace Hollowtide.World
{
    // Building looks owned by the feel layer (FeelHooks.BuildingLooks). The lumber camp reads as a
    // camp inside its one tile: a tent, a pile of logs, a chopping block with an axe in it.
    public static class CampLooks
    {
        public static void Fill() { foreach (var kind in FeelKinds.With("gather", "wood")) if (LookTable.BuildingWord(kind, "oak") == null) FeelHooks.BuildingLooks[kind] = LumberCamp; }   // FTT-339: a camp whose row names an oak model (the crane machine) is drawn from it, not from this code camp, which would win over the model   // the kind that gathers wood, from the look table

        static GameObject LumberCamp(Transform root)
        {
            var tex = ArtTable.Texture("hexagons_medieval");
            var camp = new GameObject("lumber camp").transform;
            camp.SetParent(root, false);
            Tent(camp, new Vector3(-0.3f, 0f, 0.3f), 200f);
            Part(camp, "World/Hex/resource_lumber", new Vector3(0.5f, 0f, 0.45f), 80f, 0.7f, tex);
            Block(camp, new Vector3(0.1f, 0f, -0.5f));
            return camp.gameObject;
        }

        // A solid A shape of canvas with a dark door in its front and a pole along the ridge. The pack's
        // tent reads as a table from the game's camera, and flat sheets read as a plank.
        static void Tent(Transform camp, Vector3 local, float turn)
        {
            var canvas = WorldKit.Toon(new Color(0.72f, 0.6f, 0.42f), null, 2f);
            var door = WorldKit.Toon(new Color(0.2f, 0.15f, 0.1f), null, 0f);
            var pole = WorldKit.Toon(new Color(0.42f, 0.28f, 0.17f), null, 2f);
            const float Wide = 1.05f, High = 0.95f, Long = 1f;
            var at = camp.TransformPoint(local);
            var facing = camp.rotation * Quaternion.Euler(0f, turn, 0f);
            Prism(camp, at, facing, new Vector3(Wide, High, Long), canvas);
            Prism(camp, at + facing * new Vector3(0f, 0f, Long / 2f), facing, new Vector3(Wide * 0.5f, High * 0.62f, 0.02f), door);
            WorldKit.Box(camp, at + facing * new Vector3(0f, High, 0f), facing, new Vector3(0.07f, 0.07f, Long + 0.2f), pole);
        }

        static void Prism(Transform parent, Vector3 at, Quaternion turn, Vector3 size, Material look)
        {
            prism ??= MakePrism();
            WorldKit.Box(parent, at, turn, size, look).GetComponent<MeshFilter>().sharedMesh = prism;
        }

        static Mesh prism;

        // A tent shape one unit each way, standing on the ground, ridge along z, door end facing +z.
        static Mesh MakePrism()
        {
            Vector3 a = new Vector3(-0.5f, 0f, 0.5f), b = new Vector3(0.5f, 0f, 0.5f), c = new Vector3(0f, 1f, 0.5f);
            Vector3 d = new Vector3(-0.5f, 0f, -0.5f), e = new Vector3(0.5f, 0f, -0.5f), f = new Vector3(0f, 1f, -0.5f);
            var mesh = new Mesh { name = "tent" };
            // Each face has its own corners, so the edges stay sharp.
            mesh.vertices = new[] { a, b, c, e, d, f, b, e, f, c, d, a, c, f };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 6, 8, 9, 10, 11, 12, 10, 12, 13 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // A model sitting on the ground at a spot of the tile (the spot turns with the building).
        static void Part(Transform camp, string path, Vector3 local, float turn, float size, Texture tex)
        {
            var spot = new GameObject("spot").transform;
            spot.SetParent(camp, false);
            spot.localPosition = local;
            spot.localRotation = Quaternion.Euler(0f, turn, 0f);
            WorldKit.Model(spot, path, tex, Color.white, size);
        }

        // The chopping block: a thick round of wood with a pale top and a hand axe stuck in it.
        static void Block(Transform camp, Vector3 local)
        {
            var bark = WorldKit.Toon(new Color(0.42f, 0.28f, 0.17f), null, 2f);
            var cut = WorldKit.Toon(new Color(0.86f, 0.7f, 0.48f), null, 2f);
            var iron = WorldKit.Toon(new Color(0.62f, 0.64f, 0.68f), null, 2f);
            const float Radius = 0.26f, Height = 0.36f;
            var at = camp.TransformPoint(local);
            var turn = camp.rotation;
            WorldKit.Box(camp, at + Vector3.up * Height / 2f, turn, new Vector3(Radius * 2f, Height / 2f, Radius * 2f), bark, PrimitiveType.Cylinder);
            WorldKit.Box(camp, at + Vector3.up * (Height + 0.01f), turn, new Vector3(Radius * 1.8f, 0.01f, Radius * 1.8f), cut, PrimitiveType.Cylinder);
            var lean = turn * Quaternion.Euler(0f, 30f, 28f);
            var bite = at + Vector3.up * (Height + 0.02f);
            WorldKit.Box(camp, bite + lean * Vector3.up * 0.28f, lean, new Vector3(0.06f, 0.62f, 0.06f), bark);
            WorldKit.Box(camp, bite + lean * new Vector3(0.1f, 0.02f, 0f), lean, new Vector3(0.26f, 0.18f, 0.05f), iron);
        }
    }
}
