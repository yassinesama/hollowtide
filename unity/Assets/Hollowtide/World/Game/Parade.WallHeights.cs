using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "wallheights" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_wallheights = Scene("wallheights", "maps/test-flat-arena", "proof", "-", "-", p => p.WallHeightsScene());

        // wallheights (20 Nov, his words on the ram pictures: "this wall looks very small compared to enemies ... increase it ... by 30% at
        // least, same for other walls; the iron one must follow, it is the highest"): every wall kind the player builds laid side by side,
        // a runner beside each, pictured from four sides; each kind drawn "wallTall" times its model's height (2 percent), the ironbound
        // still the tallest.
        IEnumerator WallHeightsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/wallheights" : "../../../../Logs/wallheights");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block", "stone", "iron" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var kinds = new[] { "palisade", "plank", "stone", "reinforced" };
            var placed = new List<string>(); string said = "";
            for (int i = 0; i < kinds.Length; i++)
            {
                string why = null;
                float x = hx - 9f + i * 5f;
                ui.Send(new PlaceWall { kind = kinds[i], from = new Vector2(x, hy - 8f), to = new Vector2(x + 3f, hy - 8f) }, r => why = r.ok ? "ok" : r.reason);
                for (float t0 = Time.realtimeSinceStartup; why == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                said += $"{kinds[i]} {why ?? "no answer"}; ";
                if (why == "ok") placed.Add(kinds[i]);
            }
            yield return new WaitForSeconds(4f);
            for (int i = 0; i < kinds.Length; i++) Spawn("runner", hx - 7.5f + i * 5f, hy - 10.5f, 1, 1f);
            yield return new WaitForSeconds(2.5f);
            yield return PhotoAround(dir, "walls-side-by-side", WorldKit.ToWorld(hx - 0.5f, hy - 8f, 1f), 16f);
            float tall = LookTable.Number("wallTall", 1f), worst = 0f, highest = 0f; string highestKind = null, line = "";
            foreach (var k in placed)
            {
                var (model, drawn) = WallRenderer.TopOf(k);
                float ratio = model > 0f ? drawn / model : 0f;
                worst = Mathf.Max(worst, Mathf.Abs(ratio - tall) / tall);
                if (drawn > highest) { highest = drawn; highestKind = k; }
                line += $"{k} {model:0.00} m model, {drawn:0.00} m drawn ({ratio:0.00}); ";
            }
            Check("every wall is drawn wallTall times its model's height (2 percent)", placed.Count == kinds.Length && worst <= 0.02f, $"wallTall {tall}; {line}placed: {said}");
            Check("the ironbound wall is still the tallest", highestKind == "reinforced", $"tallest {highestKind} at {highest:0.00} m; {line}");
        }
    }
}
