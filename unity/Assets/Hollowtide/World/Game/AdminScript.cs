using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The admin playtest: ten runners at each rift by day, 100 wood, grow the fire, jump to night,
    // three seconds apart, each step logged so the screenshot after it can be matched.
    public sealed class AdminScript
    {
        readonly UiGameBridge ui;
        float t;
        int step;

        public AdminScript(UiGameBridge ui) { this.ui = ui; }

        public void Step()
        {
            t += Time.deltaTime;
            if (t < 3f + step * 3f) return;
            UiCommand c = step switch
            {
                0 => new DebugSpawnEnemy { kind = "runner", riftIndex = -1, count = 10 },
                1 => new DebugGive { item = "wood", count = 100 },
                2 => new GrowHearthfire(),
                3 => new DebugSetPhase { phase = "Night" },
                _ => null,
            };
            if (c == null) return;
            int n = step + 1;
            string name = c.GetType().Name;
            ui.Send(c, r => Debug.Log($"playtest: admin step {n} {name}: {(r.ok ? "ok" : r.reason)}"));
            step++;
        }
    }
}
