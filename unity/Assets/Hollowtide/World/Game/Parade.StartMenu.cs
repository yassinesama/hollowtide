using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "startmenu" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_startmenu = Scene("startmenu", "maps/test-flat-arena", "proof", "-", "-", p => p.StartMenuScene());

        // ---------- the start menu's Tests row (26 Nov, card FTT-266) ----------
        // The menu is opened over the running stand-in; the Tests row must list every map the content offers, in the maps' menuOrder
        // (the bridge's TestMaps order), two-gates among them and first, each with its one line in the list the menu is given.
        IEnumerator StartMenuScene()
        {
            // parade limit: 90
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("the HUD", false, "no HUD"); yield break; }
            var maps = ui.TestMaps;
            Check("the bridge lists test maps", maps != null && maps.Count > 0, $"{(maps == null ? -1 : maps.Count)} maps");
            if (maps == null || maps.Count == 0) yield break;
            Check("two-gates is listed", maps.Exists(m => m.id == "two-gates"), string.Join(", ", maps.ConvertAll(m => m.id)));
            Check("two-gates comes first", maps[0].id == "two-gates", $"first is {maps[0].id}");
            Check("every listed map has its line", maps.TrueForAll(m => !string.IsNullOrEmpty(m.line)), string.Join(" | ", maps.ConvertAll(m => m.id + ": " + (string.IsNullOrEmpty(m.line) ? "NO LINE" : "ok"))));
            hud.MenuShowStart();
            for (int f = 0; f < 30; f++) { FrameCap.Stir(); yield return null; }
            // the buttons drawn, in reading order (test only: read from the screen's objects, never written)
            var drawn = new List<(float x, float y, string id)>();
            foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
                if (rt.gameObject.activeInHierarchy && rt.name.StartsWith("test ") && rt.name != "test his builds") drawn.Add((rt.anchoredPosition.x, rt.anchoredPosition.y, rt.name.Substring(5)));
            var order = TestsGridPlan.ReadingOrder(drawn);   // row by row, not by x alone (FTT-266, build 61efc70c)
            var want = maps.ConvertAll(m => m.id);
            Check("the Tests row draws the maps in the bridge's order", order.Count == want.Count && order.SequenceEqual(want), $"drawn {string.Join(", ", order)}; asked {string.Join(", ", want)}");
            // FTT-266 (build bc2be991): no test button or its line sits over Credits, Leaderboard, Replays or Exit (test only: read from the screen).
            {
                var foot = new List<Rect>(); var tests = new List<Rect>();
                Rect Box(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
                foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
                {
                    if (!rt.gameObject.activeInHierarchy) continue;
                    if (rt.name == "credits" || rt.name == "leaderboard" || rt.name == "replays" || rt.name == "exit") foot.Add(Box(rt));
                    else if (rt.name.StartsWith("test ") || (rt.name == "line" && rt.parent != null && rt.parent.name.StartsWith("test "))) tests.Add(Box(rt));
                }
                int over = 0; foreach (var f in foot) foreach (var t in tests) if (f.Overlaps(t)) over++;
                Check("the footer buttons overlap no test button or line", foot.Count == 4 && over == 0, $"{foot.Count} footer buttons, {tests.Count} test boxes, {over} overlaps");
            }
            Photo(System.IO.Path.Combine(ShotDir("startmenu"), "1-start-menu-tests-row.png"));
            yield return new WaitForEndOfFrame();
        }
    }
}
