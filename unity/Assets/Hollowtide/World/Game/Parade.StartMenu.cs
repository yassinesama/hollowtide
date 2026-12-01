using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.World
{
    // The "startmenu" proof scene (27 Nov, FTT-392: one file per scene).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_startmenu = Scene("startmenu", "maps/test-flat-arena", "proof", "-", "-", p => p.StartMenuScene());

        // ---------- the start menu as it is since 1 Dec (FTT-526) ----------
        // Stale since 29 Nov (FTT-515, his ask: only the maps on the menu, the Tests row hidden, its files kept): the scene asked for the
        // Tests row's map buttons and went red on build e68142e3. It now checks what he sees: the three games of MenuPlan.Games, top to
        // bottom, each button named by its entry with its entry's words; the logo, Continue, the games and the footer never overlap; the
        // Tests row stays hidden.
        IEnumerator StartMenuScene()
        {
            // parade limit: 90
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("the HUD", false, "no HUD"); yield break; }
            hud.MenuShowStart();
            for (int f = 0; f < 30; f++) { FrameCap.Stir(); yield return null; }
            // what is drawn (test only: read from the screen's objects, never written)
            var shown = new Dictionary<string, RectTransform>();
            foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
                if (rt.gameObject.activeInHierarchy) shown[rt.name] = rt;
            Rect Box(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }

            var games = MenuPlan.Games(false);
            var missing = games.FindAll(g => !shown.ContainsKey(g.mode)).ConvertAll(g => g.label);
            Check("the menu shows the three games", games.Count == 3 && missing.Count == 0, $"{games.Count} games, missing: {string.Join(", ", missing)}");
            if (missing.Count > 0) yield break;
            var ys = games.ConvertAll(g => Box(shown[g.mode]).center.y);
            bool down = true; for (int i = 1; i < ys.Count; i++) down &= ys[i] < ys[i - 1];
            Check("the games stand top to bottom in MenuPlan's order", down, string.Join(", ", games.ConvertAll(g => g.label)));
            var words = games.ConvertAll(g => (g, shown[g.mode].GetComponentInChildren<Text>()?.text ?? ""));
            Check("each game button says its own entry", words.TrueForAll(w => w.Item2.Contains(w.g.label)), string.Join(" | ", words.ConvertAll(w => w.Item2)));

            var boxes = new List<(string name, Rect box)>();
            foreach (var n in new[] { "title logo", "continue", "about", "replays", "exit" }) if (shown.TryGetValue(n, out var rt)) boxes.Add((n, Box(rt)));
            foreach (var g in games) boxes.Add((g.mode, Box(shown[g.mode])));
            var over = new List<string>();
            for (int i = 0; i < boxes.Count; i++) for (int j = i + 1; j < boxes.Count; j++) if (boxes[i].box.Overlaps(boxes[j].box)) over.Add(boxes[i].name + " on " + boxes[j].name);
            Check("the logo, Continue, the games and the footer do not overlap", over.Count == 0, over.Count == 0 ? $"{boxes.Count} boxes" : string.Join(", ", over));
            Check("the Tests row stays hidden (FTT-515)", !shown.ContainsKey("tests"), shown.ContainsKey("tests") ? "shown" : "hidden");
            Photo(System.IO.Path.Combine(ShotDir("startmenu"), "1-start-menu.png"));
            yield return new WaitForEndOfFrame();
        }
    }
}
