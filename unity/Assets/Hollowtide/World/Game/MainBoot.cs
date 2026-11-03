using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The one object the Main scene starts from. It starts the sim through the runner, finds shift-ui's
    // HollowtideUI prefab in the scene and binds it to the game, and refreshes the UI state every frame.
    // The renderers (World/Core and World/Game) read SimRunner.Instance.Prev, Cur and Alpha themselves.
    [DefaultExecutionOrder(-100)]
    public sealed class MainBoot : MonoBehaviour
    {
        public bool Threaded = true;
        public ulong Seed = 1;

        SimRunner runner;
        UiGameBridge ui;

        void Start()
        {
            runner = gameObject.AddComponent<SimRunner>();
            runner.Threaded = Threaded;
            runner.Seed = Seed;
            runner.Begin();
            ui = new UiGameBridge(runner);
            var hud = FindAnyObjectByType<HollowtideUI>();
            if (hud != null) hud.Bind(ui, UiGameBridge.MakeCatalog(ContentSource.LoadAll()));
            else Debug.Log("MainBoot: no HollowtideUI prefab in the scene, running without the UI");
        }

        void LateUpdate()
        {
            if (runner != null && runner.Sim != null) ui.Refresh();
        }
    }
}
