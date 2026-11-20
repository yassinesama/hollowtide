using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The looks of economy stage 1: the packs hold no saw bench, stone bench or planed boards, so these
    // are built from plain shapes with the toon look. The sawmill and the mason fill one tile at size;
    // the world and the icons (IconRender) both draw them from here.
    public static class WorkBenches
    {
        public const float PlankLength = 1.2f;
        public static readonly Color Planed = new Color(0.8f, 0.62f, 0.4f);
        static readonly Color Timber = new Color(0.55f, 0.38f, 0.23f), Bark = new Color(0.42f, 0.28f, 0.17f), CutWood = new Color(0.86f, 0.7f, 0.48f);
        static readonly Color Iron = new Color(0.62f, 0.64f, 0.68f), Rock = new Color(0.56f, 0.55f, 0.53f), CutStone = new Color(0.68f, 0.71f, 0.74f);

        // One part: where it stands, its turn and size, in units of half the building's width.
        static void Part(Transform parent, float unit, Vector3 at, Quaternion turn, Vector3 size, Material look, PrimitiveType shape = PrimitiveType.Cube)
        {
            WorldKit.Box(parent, parent.TransformPoint(at * unit), parent.rotation * turn, size * unit, look, shape);
        }

        // An unloader: a small open shed in the storehouse's wood, a chute running down its south side
        // (the output at rotation 0, so it turns with the building), and a board on a post above the
        // roof. The board keeps facing the camera however the building is turned; UnloaderSign puts the
        // picked item on it.
        public static GameObject Unloader(Transform root, float size)
        {
            var go = new GameObject("unload bench").transform;
            go.SetParent(root, false);
            float u = size / 2f;
            Material timber = WorldKit.SharedToon(Timber, null, 2f), planed = WorldKit.SharedToon(Planed, null, 2f), bark = WorldKit.SharedToon(Bark, null, 2f), cut = WorldKit.SharedToon(CutWood, null, 2f);
            Part(go, u, new Vector3(0f, 0.04f, 0.1f), Quaternion.identity, new Vector3(1.5f, 0.08f, 1.4f), planed);
            foreach (float x in new[] { -0.62f, 0.62f })
                foreach (float z in new[] { -0.45f, 0.7f })
                    Part(go, u, new Vector3(x, 0.45f, z), Quaternion.identity, new Vector3(0.12f, 0.9f, 0.12f), timber);
            Part(go, u, new Vector3(0f, 0.42f, 0.72f), Quaternion.identity, new Vector3(1.36f, 0.72f, 0.08f), planed);
            Part(go, u, new Vector3(0f, 1.02f, 0.12f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(1.6f, 0.08f, 1.6f), timber);
            var slope = Quaternion.Euler(-20f, 0f, 0f);
            Part(go, u, new Vector3(0f, 0.34f, -0.62f), slope, new Vector3(0.6f, 0.06f, 0.9f), bark);
            foreach (float x in new[] { -0.3f, 0.3f })
                Part(go, u, new Vector3(x, 0.4f, -0.62f), slope, new Vector3(0.06f, 0.14f, 0.9f), timber);
            Part(go, u, new Vector3(0f, 1.4f, 0.1f), Quaternion.identity, new Vector3(0.1f, 0.8f, 0.1f), timber);

            var sign = new GameObject("sign").transform;
            sign.SetParent(go, false);
            sign.SetPositionAndRotation(go.TransformPoint(new Vector3(0f, 1.85f, 0.1f) * u), Quaternion.Euler(-35f, 0f, 0f));
            WorldKit.Box(sign, sign.position, sign.rotation, new Vector3(1.6f, 0.1f, 1.35f) * u, timber);
            WorldKit.Box(sign, sign.TransformPoint(Vector3.up * 0.04f * u), sign.rotation, new Vector3(1.4f, 0.06f, 1.15f) * u, cut);
            var board = sign.gameObject.AddComponent<UnloaderSign>();
            board.Reach = 1.1f * u;
            board.Top = 0.07f * u;
            return go.gameObject;
        }

        // A saw bench: a log lying on a trestle, a round blade in its frame, sawn boards stacked beside.
        public static GameObject Sawmill(Transform root, float size)
        {
            var go = new GameObject("saw bench").transform;
            go.SetParent(root, false);
            float u = size / 2f;
            Material timber = WorldKit.SharedToon(Timber, null, 2f), bark = WorldKit.SharedToon(Bark, null, 2f), cut = WorldKit.SharedToon(CutWood, null, 2f), planed = WorldKit.SharedToon(Planed, null, 2f), iron = WorldKit.SharedToon(Iron, null, 2f);
            var along = Quaternion.Euler(90f, 0f, 0f);
            Part(go, u, new Vector3(-0.15f, 0.6f, 0f), Quaternion.identity, new Vector3(0.75f, 0.1f, 1.7f), timber);
            foreach (float z in new[] { -0.7f, 0.7f })
                foreach (float x in new[] { -0.45f, 0.15f })
                    Part(go, u, new Vector3(x, 0.28f, z), Quaternion.identity, new Vector3(0.11f, 0.56f, 0.11f), timber);
            Part(go, u, new Vector3(-0.15f, 0.83f, 0f), along, new Vector3(0.38f, 0.68f, 0.38f), bark, PrimitiveType.Cylinder);
            foreach (float z in new[] { -0.685f, 0.685f })
                Part(go, u, new Vector3(-0.15f, 0.83f, z), along, new Vector3(0.32f, 0.01f, 0.32f), cut, PrimitiveType.Cylinder);
            Part(go, u, new Vector3(-0.15f, 1.02f, 0.25f), along, new Vector3(0.75f, 0.015f, 0.75f), iron, PrimitiveType.Cylinder);
            foreach (float x in new[] { -0.6f, 0.3f })
                Part(go, u, new Vector3(x, 0.75f, 0.25f), Quaternion.identity, new Vector3(0.09f, 1.5f, 0.09f), timber);
            Part(go, u, new Vector3(-0.15f, 1.5f, 0.25f), Quaternion.identity, new Vector3(1.05f, 0.09f, 0.09f), timber);
            for (int i = 0; i < 3; i++)
                Part(go, u, new Vector3(0.68f, 0.04f + i * 0.08f, 0f), Quaternion.identity, new Vector3(0.36f, 0.07f, 1.5f), planed);
            return go.gameObject;
        }

        // A stone bench: a slab on two squat stones, cut blocks on it and stacked beside, a mallet.
        public static GameObject Mason(Transform root, float size)
        {
            var go = new GameObject("wheel bench").transform;
            go.SetParent(root, false);
            float u = size / 2f;
            Material rock = WorldKit.SharedToon(Rock, null, 2f), cut = WorldKit.SharedToon(CutStone, null, 2f), timber = WorldKit.SharedToon(Timber, null, 2f);
            Part(go, u, new Vector3(0f, 0.56f, -0.25f), Quaternion.identity, new Vector3(1.6f, 0.18f, 0.95f), rock);
            foreach (float x in new[] { -0.55f, 0.55f })
                Part(go, u, new Vector3(x, 0.24f, -0.25f), Quaternion.identity, new Vector3(0.36f, 0.48f, 0.75f), rock);
            Part(go, u, new Vector3(-0.42f, 0.8f, -0.3f), Quaternion.Euler(0f, 12f, 0f), new Vector3(0.42f, 0.3f, 0.42f), cut);
            Part(go, u, new Vector3(0.12f, 0.8f, -0.1f), Quaternion.Euler(0f, -8f, 0f), new Vector3(0.42f, 0.3f, 0.42f), cut);
            Part(go, u, new Vector3(0.58f, 0.69f, -0.45f), Quaternion.Euler(0f, 30f, 0f), new Vector3(0.1f, 0.08f, 0.6f), timber);
            Part(go, u, new Vector3(0.58f, 0.74f, -0.72f), Quaternion.Euler(0f, 30f, 0f), new Vector3(0.3f, 0.18f, 0.18f), rock);
            for (int i = 0; i < 3; i++)
                Part(go, u, new Vector3(-0.55f + i * 0.5f, 0.15f, 0.65f), Quaternion.identity, new Vector3(0.44f, 0.3f, 0.44f), cut);
            Part(go, u, new Vector3(-0.3f, 0.45f, 0.65f), Quaternion.Euler(0f, 10f, 0f), new Vector3(0.44f, 0.3f, 0.44f), cut);
            return go.gameObject;
        }

        // One stretch of plank wall, lying along the parent's forward: three planed boards, flat and
        // close, on one post. One mesh, so a long wall stays light.
        static Mesh plankMesh;
        static Material plankLook;
        public static GameObject PlankPiece(Transform parent)
        {
            if (plankMesh == null)
            {
                var cube = WorldKit.Primitive(PrimitiveType.Cube);
                var parts = new List<CombineInstance>();
                void Board(Vector3 at, Vector3 size) => parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(at, Quaternion.identity, size) });
                for (int i = 0; i < 3; i++) Board(new Vector3(0f, 0.27f + i * 0.47f, 0f), new Vector3(0.36f, 0.44f, PlankLength));
                Board(new Vector3(0f, 0.75f, 0f), new Vector3(0.5f, 1.5f, 0.14f));
                plankMesh = new Mesh { name = "plank wall" };
                plankMesh.CombineMeshes(parts.ToArray(), true, true);
                plankMesh.RecalculateBounds();
            }
            if (plankLook == null) plankLook = WorldKit.Toon(Planed, null, 2f);
            var go = new GameObject("planks");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = plankMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = plankLook;
            return go;
        }
    }
}
