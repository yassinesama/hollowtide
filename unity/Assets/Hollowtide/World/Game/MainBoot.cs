using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The one object the Main scene starts from. It starts the real sim through the runner (ring 0
    // for now), finds shift-ui's HollowtideUI prefab and binds it, and refreshes the UI every frame.
    //
    // Page address settings, for hidden screenshots: speed=3 runs the game three times faster;
    // opening=1 sends a short real opening (lumber camps, belts, a fletcher, a storehouse, two arrow
    // towers, the hero carrying wood to the fire) through the same door the UI uses.
    [DefaultExecutionOrder(-100)]
    public sealed class MainBoot : MonoBehaviour
    {
        public bool Threaded = true;
        public ulong Seed = 1;
        public int MaxRing = 0;

        SimRunner runner;
        UiGameBridge ui;
        Opening opening;

        void Start()
        {
            runner = gameObject.AddComponent<SimRunner>();
            runner.Threaded = Threaded;
            runner.Seed = Seed;
            runner.Begin(() => new RealSim { MaxRing = MaxRing });
            ui = new UiGameBridge(runner);
            var hud = FindAnyObjectByType<HollowtideUI>();
            if (hud != null)
            {
                // One test for "is this spot seen", shared by the world renderers and every UI sign.
                hud.IsSeen = p => UiGameBridge.Visible(runner.Cur, p.x, p.y);
                hud.Bind(ui, UiGameBridge.MakeCatalog(ContentSource.LoadAll(), MaxRing));
            }
            else Debug.Log("MainBoot: no HollowtideUI prefab in the scene, running without the UI");
            foreach (var (k, v) in Address())
            {
                if (k == "speed" && int.TryParse(v, out var sp)) ui.Send(new SetSpeed { speed = sp }, null);
                if (k == "opening" && v == "1") opening = new Opening(runner);
            }
        }

        void LateUpdate()
        {
            if (runner == null || runner.Sim == null) return;
            ui.Refresh();
            opening?.Step();
        }

        static IEnumerable<(string, string)> Address()
        {
            var url = Application.absoluteURL;
            int q = url.IndexOf('?');
            if (q < 0) yield break;
            foreach (var pair in url.Substring(q + 1).Split('&'))
            {
                var kv = pair.Split('=');
                if (kv.Length == 2) yield return (kv[0], kv[1]);
            }
        }
    }

    // A short real opening on the first map, sent one command per second through the runner like a
    // player would (positions from shift-sim's headless bot, which proves them). Used for screenshots.
    public sealed class Opening
    {
        readonly SimRunner runner;
        readonly List<object> plan = new List<object>();
        int next;
        float wait = 1f;
        int heroStep;
        float heroWait = 4f;

        static Vector2 V(float x, float y) => new Vector2(x, y);

        public Opening(SimRunner runner)
        {
            this.runner = runner;
            plan.Add(new PlaceBuilding { kind = "drill", pos = V(-8, 11) });
            plan.Add(new PlaceBelt { points = { V(-8, 10), V(-8, 6) } });
            plan.Add(new PlaceBuilding { kind = "storehouse", pos = V(-8, 4.5f) });
            plan.Add(new PlaceBuilding { kind = "drill", pos = V(9, 13) });
            plan.Add(new PlaceBelt { points = { V(9, 12), V(9, 8) } });
            plan.Add(new PlaceBuilding { kind = "fletcher", pos = V(9, 7) });
            plan.Add(new PlaceBelt { points = { V(8, 7), V(-4, 7), V(-4, 0) } });
            plan.Add(new PlaceBelt { points = { V(10, 7), V(11, 7), V(11, 0) } });
            plan.Add(new PlaceBuilding { kind = "arrow_tower", pos = V(-4, -1) });
            plan.Add(new PlaceBuilding { kind = "arrow_tower", pos = V(11, -1) });
        }

        public void Step()
        {
            float dt = Time.deltaTime;
            wait -= dt;
            if (next < plan.Count && wait <= 0f)
            {
                var c = plan[next++];
                runner.Send(c, (ok, reason) => Debug.Log($"opening: {c.GetType().Name} {(ok ? "ok" : reason)}"));
                wait = 1f;
            }
            if (next < plan.Count) return;
            // Then the hero shuttles wood from the storehouse to the Hearthfire.
            heroWait -= dt;
            if (heroWait > 0f) return;
            var s = runner.Cur;
            int store = -1;
            for (int i = 0; i < s.BuildingCount; i++)
                if (s.BuildingKind[i] >= 0 && s.BuildingKind[i] < runner.Sim.BuildingNames.Count && runner.Sim.BuildingNames[s.BuildingKind[i]] == "storehouse") store = s.BuildingId[i];
            if (store < 0) { heroWait = 2f; return; }
            if (heroStep % 2 == 0) runner.Send(new HeroLoad { storehouseId = store, item = "wood" }, (ok, r) => Debug.Log("opening: hero load " + (ok ? "ok" : r)));
            else runner.Send(new HeroUnload { targetId = s.HearthId }, (ok, r) => Debug.Log("opening: hero unload " + (ok ? "ok" : r)));
            heroStep++;
            heroWait = 12f;
        }
    }
}
