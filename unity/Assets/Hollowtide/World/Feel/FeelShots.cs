using UnityEngine;

namespace Hollowtide.World
{
    // Proof pictures for the feel layer, taken on the sim's own moments so a shot lands on the hit, not
    // near it. Started with -feelshots <folder> on the Mac app (with -opening, so a camp exists). It
    // puts the camera on the first camp's tree, saves five pictures, then quits:
    // 1 the wind up before the first hit, 2 the first hit, 3 a hit with under half the tree left,
    // 4 the dry tree, 5 the woodcutter at his next tree.
    public sealed class FeelShots : MonoBehaviour
    {
        const float CameraDistance = 11f, GiveUpAfter = 240f, WaitAfterDry = 2f, WaitAfterNext = 6f, WaitToQuit = 1.5f;

        string folder;
        int camp, tree, step;
        float dryAt = -1f, quitAt = -1f, started;

        public static void StartIfAsked()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] != "-feelshots") continue;
                var go = new GameObject("feel: shots");
                DontDestroyOnLoad(go);
                var shots = go.AddComponent<FeelShots>();
                shots.folder = args[i + 1];
                shots.started = Time.realtimeSinceStartup;
                System.IO.Directory.CreateDirectory(shots.folder);
                FeelHooks.BuildingProduced += shots.Produced;
                FeelHooks.NodeDry += shots.Dried;
                return;
            }
        }

        void Save(string name)
        {
            Debug.Log("feelshots: " + name);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, name + ".png"));
        }

        void Produced(int building, string item, Vector3 at)
        {
            if (building != camp || tree == 0) return;
            if (step == 1) { Save("2-first-hit"); step = 2; }
            else if (step == 2 && FeelHooks.NodeLeft(tree) < 0.5f) { Save("3-half-gone"); step = 3; }
        }

        void Dried(int node, string item, Vector3 at, int emptiedBy)
        {
            if (node == tree && step == 3) { dryAt = Time.realtimeSinceStartup; step = 4; }
        }

        void LateUpdate()
        {
            float now = Time.realtimeSinceStartup;
            if (now - started > GiveUpAfter && quitAt < 0f) { Debug.Log("feelshots: gave up at step " + step); Application.Quit(); }
            if (quitAt >= 0f) { if (now > quitAt) Application.Quit(); return; }
            if (step == 0) FindTree();
            if (step == 4 && now - dryAt > WaitAfterDry) { Save("4-dry"); step = 5; }
            if (step == 5 && now - dryAt > WaitAfterDry + WaitAfterNext) { Save("5-next-tree"); quitAt = now + WaitToQuit; }
        }

        // The first camp with a tree: camera on it, and the wind up shot when its first wood is nearly done.
        void FindTree()
        {
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var s = sites[i];
                if (s.Kind != "lumber_camp" || s.Node == 0) continue;
                var root = FeelHooks.Node(s.Node);
                if (root == null) continue;
                if (tree == 0)
                {
                    camp = s.BuildingId;
                    tree = s.Node;
                    WorldGame.LookAt = new Vector2(root.position.x, root.position.z);
                    WorldGame.LookDistance = CameraDistance;
                }
                if (s.BuildingId == camp && s.Progress > 0.8f && FeelHooks.NodeLeft(tree) >= 0.999f) { Save("1-wind-up"); step = 1; }
                return;
            }
        }
    }
}
