using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "idle" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_idle = Scene("idle", "maps/test-flat-arena", "-", "-", "-", p => p.IdleWords());

        IEnumerator IdleWords()
        {
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = item, count = 300 }, "give");
            // A camp with no trees, a tower with no ammo, a sawmill with no wood, and units with nothing to do.
            Send(new PlaceBuilding { kind = "lumber_camp", pos = new Vector2(8f, 0f) }, "camp");
            Send(new PlaceBuilding { kind = "arrow_tower", pos = new Vector2(-8f, 0f) }, "tower");
            Send(new PlaceBuilding { kind = "sawmill", pos = new Vector2(0f, 8f) }, "sawmill");
            Send(new DebugSpawnUnit { kind = "archer", pos = new Vector2(4f, -6f), count = 1 }, "unit");
            yield return new WaitForSeconds(4f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("idle words", false, "no HollowtideUI in the scene"); yield break; }
            // The UI's state can lag the sim by a refresh (second run: the tower was idle in the sim and silent in the UI): asked
            // again each frame for up to 3 s before it counts as silent.
            float askUntil = Time.time + 3f;
            while (Time.time < askUntil && !AllSay(hud)) yield return null;
            var c = Cur; int idle = 0, said = 0; string silent = "";
            var names = runner.Sim.BuildingNames;
            for (int i = 0; i < c.BuildingCount; i++)
            {
                if (c.BuildingIdle[i] == 0) continue;
                idle++;
                var words = hud.WhyIdle(c.BuildingId[i]);
                string kind = c.BuildingKind[i] >= 0 && c.BuildingKind[i] < names.Count ? names[c.BuildingKind[i]] : "?";
                if (!string.IsNullOrEmpty(words)) { said++; Debug.Log($"parade {scene} idle {kind}: \"{words}\""); }
                else if (silent.Length == 0) silent = $", {kind} says nothing";
            }
            var u = c.Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.Alive[s] || u.Idle[s] == 0) continue;
                idle++;
                int id = SimIds.Unit(s, u.Generation[s]);
                var words = hud.WhyIdle(id);
                if (!string.IsNullOrEmpty(words)) { said++; Debug.Log($"parade {scene} idle unit {s}: \"{words}\""); }
                else if (silent.Length == 0) silent = $", unit {s} says nothing";
            }
            Check("idle words", idle > 0 && said == idle, $"{said} of {idle} idle things say why{silent}");
        }

        bool AllSay(HollowtideUI hud)
        {
            var c = Cur;
            for (int i = 0; i < c.BuildingCount; i++) if (c.BuildingIdle[i] != 0 && string.IsNullOrEmpty(hud.WhyIdle(c.BuildingId[i]))) return false;
            var u = c.Units;
            for (int s = 0; s < u.High; s++) if (u.Alive[s] && u.Idle[s] != 0 && string.IsNullOrEmpty(hud.WhyIdle(SimIds.Unit(s, u.Generation[s])))) return false;
            return true;
        }
    }
}
