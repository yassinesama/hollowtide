using UnityEngine;

namespace Hollowtide.World
{
    // Building looks owned by the feel layer (FeelHooks.BuildingLooks). The lumber camp reads as a
    // camp inside its one tile: a tent, a pile of logs, a chopping block with an axe in it.
    public static class CampLooks
    {
        public static void Fill() => FeelHooks.BuildingLooks["lumber_camp"] = LumberCamp;

        static GameObject LumberCamp(Transform root)
        {
            var tex = ArtTable.Texture("hexagons_medieval");
            var camp = new GameObject("lumber camp").transform;
            camp.SetParent(root, false);
            Part(camp, "World/Hex/tent", new Vector3(-0.25f, 0f, 0.3f), 200f, 1.25f, tex);
            Part(camp, "World/Hex/resource_lumber", new Vector3(0.5f, 0f, 0.45f), 80f, 0.7f, tex);
            Block(camp, new Vector3(0.1f, 0f, -0.5f));
            return camp.gameObject;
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
