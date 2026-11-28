using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "buildcap" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_buildcap = Scene("buildcap", "maps/first", "-", "-", "-", p => p.BuildCapScene());  // 23 Nov: needs woods for four lumber camps; the flat arena has none

        // twoarchers (cards two-archers and baby-runner, 23 Nov): runner, baby runner, red archer and blue archer in one row, 2.5 m apart,
        // pictured from four sides. The baby runner and the blue archer are "like" rows (their parent's look at the ratio of the content
        // sizes); the red archer is the bone archer with its blue hood repainted, the blue one keeps the blue.
        // buildcap (23 Nov, screens, rules 109: a kind's count at each fire level, lumber camps [4, 7, 10]): at fire level 1 four lumber
        // camps built on woods, then the Gather button reads "4/4" and is greyed, pressing it says "grow the fire for more", and at
        // level 2 it reads "4/7" and is no longer grey. Pictures of the bar at each step.
        IEnumerator BuildCapScene()
        {
            // parade limit: 90
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("HUD", false, "no HollowtideUI"); yield break; }
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugSetCoreLevel { level = 1 }, "fire level 1");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var it in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = it, count = 2000 }, it);
            yield return new WaitForSeconds(0.5f);
            string dir = ShotDir("buildcap"); const string group = "Gather";   // the bar names its groups by label (content/bar.json), not id (17:30 run)
            // Four camps on woods: around each tree nearest the fire, spots 3 m off it in eight ways, the first the rules take.
            var trees = new List<UiNode>();
            foreach (var n in ui.State.nodes) if (n.kind == "woods" && n.remaining > 0) trees.Add(n);
            var fire = new Vector2(Cur.HearthX, Cur.HearthY);
            trees.Sort((p, q) => (p.pos - fire).sqrMagnitude.CompareTo((q.pos - fire).sqrMagnitude));
            Check("the map has at least four woods to build on", trees.Count >= 4, $"{trees.Count} woods (17:15 run: the flat arena had none; parade.sh gives this scene maps/first)");
            if (trees.Count < 4) yield break;
            // 17:15 run: 0 built and no reason said; the refusals are now logged and each tree is tried at 2, 4, 6 and 9 m out.
            int built = 0; var used = new List<Vector2>(); var refused = new Dictionary<string, int>();
            foreach (var n in trees)
            {
                if (built >= 4) break;
                for (int k = 0; k < 32 && built < 4; k++)
                {
                    float a = (k % 8) * Mathf.PI / 4f, out_ = new[] { 2f, 4f, 6f, 9f }[k / 8];
                    var at = RealSim.SnapBuilding(n.pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (n.radius + out_), 2f);
                    bool near = false; foreach (var u in used) if ((u - at).magnitude < 5f) near = true;
                    if (near) continue;
                    var ask = new PlaceBuilding { kind = "lumber_camp", pos = at, byPlayer = true };
                    string ans = null;
                    for (int f = 0; f < 30 && ans == null; f++) { if (ui.TryCheck(ask, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) ans = r.ok ? "ok" : r.reason; yield return null; }
                    if (ans != "ok") { string why = ans ?? "no answer"; refused[why] = refused.TryGetValue(why, out var c) ? c + 1 : 1; continue; }
                    string sent = null; ui.Send(ask, r => sent = r.ok ? "ok" : r.reason);
                    yield return WaitFor(() => sent != null, 3f);
                    if (sent == "ok") { built++; used.Add(at); }
                    else { string why = "sent: " + (sent ?? "no answer"); refused[why] = refused.TryGetValue(why, out var c) ? c + 1 : 1; }
                    break;
                }
            }
            var whys = new List<string>(); foreach (var kv in refused) whys.Add($"{kv.Key} x{kv.Value}");
            Check("four lumber camps built at fire level 1", built == 4, $"{built} built from {trees.Count} trees; refused: {(whys.Count > 0 ? string.Join(", ", whys) : "none")}");
            if (built < 4) yield break;
            // Round 2 (screens, 23 Nov): the four camps stand finished (no scaffold) before the first picture.
            int Standing() { int n = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "lumber_camp" && !b.rising) n++; return n; }
            yield return WaitFor(() => Standing() >= 4, 60f);
            Check("the four camps stand finished", Standing() >= 4, $"{Standing()} finished");
            yield return WaitFor(() => hud.BarCountOn(group) == "4/4", 5f);
            Check("the Gather button reads 4/4", hud.BarCountOn(group) == "4/4", $"count \"{hud.BarCountOn(group)}\"");
            FrameCap.Stir(); yield return null; Photo(System.IO.Path.Combine(dir, "1-bar-4-of-4.png")); yield return new WaitForEndOfFrame();
            // The camp picked up at the cap: its ghost red by a fifth tree, "4/4" beside it.
            hud.PressBarGroup(group);
            yield return null;
            var fifth = trees.Count > 4 ? trees[4] : trees[trees.Count - 1];
            var ghostAt = RealSim.SnapBuilding(fifth.pos + new Vector2(fifth.radius + 3f, 0f), 2f);
            var rig = WorldGame.Current.Rig; rig.Locked = false; rig.Jump(WorldKit.ToWorld(ghostAt.x, ghostAt.y), 16f);
            for (int f = 0; f < 6; f++) { FrameCap.Stir(); yield return null; }
            var cam = Camera.main; var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(ghostAt.x, ghostAt.y));
            for (int f = 0; f < 10; f++) { hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; FrameCap.Stir(); yield return null; }
            string cursor = hud.Placement != null ? hud.Placement.CursorText ?? "" : "";
            Check("the camp's ghost at the cap says 4/4", cursor.Contains("4/4"), $"cursor \"{cursor}\"");
            Photo(System.IO.Path.Combine(dir, "2-ghost-at-cap.png")); yield return new WaitForEndOfFrame();
            // A click to place: nothing new, and the toast says why.
            int campsBefore = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "lumber_camp") campsBefore++;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftDown = true, leftHeld = true }; yield return null;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftUp = true }; yield return null;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
            for (int f = 0; f < 10; f++) { FrameCap.Stir(); yield return null; }
            int campsAfter = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "lumber_camp") campsAfter++;
            Check("a click at the cap builds nothing and says grow the fire for more", campsAfter == campsBefore && hud.ToastText.ToLowerInvariant().Contains("grow the fire for more"),
                $"camps {campsBefore} then {campsAfter}, toast \"{hud.ToastText}\"");
            Photo(System.IO.Path.Combine(dir, "3-clicked-at-cap.png")); yield return new WaitForEndOfFrame();
            hud.ScriptedInput = null; if (hud.Placement != null) hud.Placement.Cancel();
            // Fire level 2: room for three more, the message gone.
            Send(new DebugSetCoreLevel { level = 2 }, "fire level 2");
            yield return WaitFor(() => hud.BarCountOn(group) == "4/7" && hud.ToastText == "", 6f);
            Check("at fire level 2 it reads 4/7 and the message is gone", hud.BarCountOn(group) == "4/7" && hud.ToastText == "", $"count \"{hud.BarCountOn(group)}\", toast \"{hud.ToastText}\"");
            FrameCap.Stir(); yield return null; Photo(System.IO.Path.Combine(dir, "4-bar-4-of-7.png")); yield return new WaitForEndOfFrame();
        }
    }
}
