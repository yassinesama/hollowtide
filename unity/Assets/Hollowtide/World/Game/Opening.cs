using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // A screenshot helper written for the 4 Nov prices, not part of the game: today some of its orders are
    // refused. A short real opening on the first map, sent one command per second through the runner like a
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
            plan.Add(new PlaceBuilding { kind = "lumber_camp", pos = V(-8, 11) });
            plan.Add(new PlaceBelt { points = { V(-8, 10), V(-8, 6) } });
            plan.Add(new PlaceBuilding { kind = "storehouse", pos = V(-8, 4.5f) });
            plan.Add(new PlaceBuilding { kind = "lumber_camp", pos = V(9, 13) });
            plan.Add(new PlaceBelt { points = { V(9, 12), V(9, 8) } });
            plan.Add(new PlaceBuilding { kind = "combiner", pos = V(9, 7) });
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
