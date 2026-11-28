using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "groupshake" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_groupshake = Scene("groupshake", "maps/valley", "proof", "front", "300", p => p.GroupShakeScene());

        // groupshake -savefile <his save .txt> (15 Nov, Yassine: his group panel shakes while the hero walks toward a box of whole buildings;
        // design wants the proof on his real game): his save, 5 whole buildings far from the hero picked as a box picks them (ui.GroupOf),
        // the hero sent toward them, then for 3 s every frame: the hero's place, the panel's box, its layout and the game's answers to
        // it. Only the reach may change (how many are refused as too far); any other change of the answers, or a layout change in a
        // frame where the answers did not change, fails.
        IEnumerator GroupShakeScene()
        {
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null || hud.Group == null) { Check("the group panel", false, "no HollowtideUI or no Group"); yield break; }
            if (Cur.Phase != 0)
            {
                ui.Send(new DebugSetPhase { phase = "Day" }, _ => { });
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                yield return WaitFor(() => Cur.Phase == 0, 10f);
            }
            var c = Cur;
            var hero = new Vector2(c.HeroX, c.HeroY);
            // Whole buildings: standing, not wrecked, not the Hearthfire (BuildingProgress is a work cycle, not the build: not used here).
            var whole = new List<int>();
            for (int i = 0; i < c.BuildingCount; i++)
                if (c.BuildingId[i] != c.HearthId && !c.BuildingWrecked[i] && c.BuildingHp01[i] > 0f) whole.Add(i);
            int far = -1; float farD = 0f;
            foreach (int i in whole)
            {
                float d = Vector2.Distance(hero, new Vector2(c.BuildingX[i], c.BuildingY[i]));
                if (d > 25f && d < 60f && (far < 0 || d < farD)) { far = i; farD = d; }
            }
            if (far < 0) { Check("5 whole buildings far from the hero", false, $"none 25 to 60 m from the hero among {whole.Count}"); yield break; }
            var at = new Vector2(c.BuildingX[far], c.BuildingY[far]);
            whole.Sort((a, b) => Vector2.Distance(at, new Vector2(c.BuildingX[a], c.BuildingY[a])).CompareTo(Vector2.Distance(at, new Vector2(c.BuildingX[b], c.BuildingY[b]))));
            var ids = new List<int>();
            var centre = Vector2.zero;
            for (int k = 0; k < whole.Count && ids.Count < 5; k++) { ids.Add(c.BuildingId[whole[k]]); centre += new Vector2(c.BuildingX[whole[k]], c.BuildingY[whole[k]]); }
            centre /= Mathf.Max(1, ids.Count);
            Check("5 whole buildings far from the hero", ids.Count == 5, $"{ids.Count} picked around {farD:0} m from him: ids {string.Join(", ", ids)}");
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { CameraRig.NoInput = true; rig.Locked = false; rig.Jump(WorldKit.ToWorld((hero.x + centre.x) / 2f, (hero.y + centre.y) / 2f), 46f); }
            hud.GroupOf(ids);
            for (int f = 0; f < 30; f++) yield return null;   // the panel up and its first answers in
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            ui.Send(new HeroMove { pos = centre }, r => Debug.Log("hero move: " + (r.ok ? "ok" : r.reason)));
            string Plain(string answers) => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(answers ?? "", @"refused \d+ \(far \d+", "refused # (far #"), @", first no too_far[a-z_]*", "");   // the reach and its first refusal
            string lastKey = hud.Group.LayoutKey(), lastAnswers = hud.Group.Answers();
            int frames = 0, layoutChanges = 0, reachChanges = 0, otherChanges = 0, layoutAlone = 0, pendingFrames = 0, markChanges = 0;
            // The world's marks on the buildings the UI looks at (socket notches, drawn 0.4 s after the UI last asked for them): if they
            // come and go while the hero walks, the buildings seem to tremble even with the panel still.
            int lastMarks = WorldGame.SocketNotchesShown;
            // design's bar (15 Nov): no answer pending after the first second, and the price text the same every frame.
            string Prices(string a) { var m = System.Text.RegularExpressions.Regex.Matches(a ?? "", @"price [^,]*"); var sbp = new System.Text.StringBuilder(); foreach (System.Text.RegularExpressions.Match x in m) sbp.Append(x.Value).Append(';'); return sbp.ToString(); }
            string firstPrices = null; int pendingLate = 0, priceChanges = 0; float t0 = Time.realtimeSinceStartup;
            var firstHero = new Vector2(Cur.HeroX, Cur.HeroY);
            float until = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                frames++;
                string key = hud.Group.LayoutKey(), answers = hud.Group.Answers();
                bool keyChanged = key != lastKey, answersChanged = answers != lastAnswers;
                if (keyChanged) layoutChanges++;
                if (answersChanged) { if (Plain(answers) == Plain(lastAnswers)) reachChanges++; else otherChanges++; }
                if (keyChanged && !answersChanged) layoutAlone++;
                bool pendingNow = System.Text.RegularExpressions.Regex.IsMatch(answers ?? "", @"pending [1-9]");
                if (pendingNow) pendingFrames++;
                if (pendingNow && Time.realtimeSinceStartup - t0 > 1f) pendingLate++;
                string prices = Prices(answers);
                if (firstPrices == null) firstPrices = prices; else if (prices != firstPrices) priceChanges++;
                var box = hud.Group.ScreenBox;
                int marks = WorldGame.SocketNotchesShown;
                bool marksChanged = marks != lastMarks;
                if (marksChanged) markChanges++;
                lastMarks = marks;
                Debug.Log($"parade {scene}: frame {frames}, hero {Cur.HeroX:0.0},{Cur.HeroY:0.0}, panel {box.x:0},{box.y:0} {box.width:0}x{box.height:0}, socket marks {WorldGame.SocketBuildingsShown} buildings {marks} notches{(marksChanged ? " CHANGED" : "")}, check cache {(UiGameBridge.Current != null ? UiGameBridge.Current.CheckCacheStats : "-")}{(keyChanged ? ", LAYOUT CHANGED" : "")}{(answersChanged ? ", answers: " + answers.Replace("\n", " / ") : "")}");
                lastKey = key; lastAnswers = answers;
            }
            float walked = Vector2.Distance(firstHero, new Vector2(Cur.HeroX, Cur.HeroY));
            Debug.Log($"parade {scene}: answers at the end: {hud.Group.Answers().Replace("\n", " / ")}");
            Debug.Log($"parade {scene}: the bridge's check cache: {(UiGameBridge.Current != null ? UiGameBridge.Current.CheckCacheStats : "no bridge")}");
            Check("the hero walked toward the group", walked > 1f, $"{walked:0.0} m in 3 s");
            Check("only the reach changed in the answers", otherChanges == 0, $"{frames} frames: {reachChanges} reach changes, {otherChanges} other changes");
            Check("the panel never laid itself out again without a new answer", layoutAlone == 0, $"{layoutChanges} layout changes, {layoutAlone} of them with the same answers");
            Check("no answer pending after the first second", pendingLate == 0, $"{pendingLate} frames after 1 s with an answer pending ({pendingFrames} in all)");
            Check("the price text is the same every frame", priceChanges == 0, $"{priceChanges} frames with other prices than the first ({firstPrices})");
            if (UiGameBridge.Current != null) Debug.Log($"parade {scene}: the last new questions: " + string.Join(" | ", UiGameBridge.Current.NewKeys));
            Check("the world's marks on the group hold still", markChanges <= 2, $"socket marks changed {markChanges} times in {frames} frames (now {WorldGame.SocketBuildingsShown} buildings, {WorldGame.SocketNotchesShown} notches)");
            Pause();
        }
    }
}
