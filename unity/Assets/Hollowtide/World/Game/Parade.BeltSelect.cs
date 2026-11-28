using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "beltselect" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_beltselect = Scene("beltselect", "maps/test-flat-arena", "-", "-", "-", p => p.BeltSelectScene());  // 26 Nov (FTT-221): a belt run clicked, selected with its card open, four sides

        // ---------- the belt card (26 Nov, card FTT-221) ----------
        // One straight belt run with a corner on open ground. A real mouse click (scripted input, as his hand) on a middle tile selects
        // it; checks: the click picked a belt tile of that run and the card is open on it. Pictured with the card on screen, from four
        // sides, the selected run at the middle.
        IEnumerator BeltSelectScene()
        {
            // parade limit: 120
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var rig = WorldGame.Current.Rig;
            if (hud == null || rig == null) { Check("camera and HUD", false, $"rig {rig != null}, hud {hud != null}"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var a = RealSim.SnapTile(new Vector2(hx + 4f, hy - 10f));
            var b = RealSim.SnapTile(new Vector2(hx + 12f, hy - 10f));
            var c = RealSim.SnapTile(new Vector2(hx + 12f, hy - 8f));
            string why = null;
            ui.Send(new PlaceBelt { points = new List<Vector2> { a, b, c } }, r => why = r.ok ? "ok" : r.reason);
            yield return WaitFor(() => why != null, 5f);
            Check("the belt run is laid", why == "ok", why ?? "no answer");
            if (why != "ok") yield break;
            yield return new WaitForSeconds(3f);
            var mid = new Vector2(hx + 8f, hy - 10f);
            int TileAt(Vector2 p) { int best = -1; float d = 1.5f; for (int i = 0; i < Cur.BeltCount; i++) { float dd = (new Vector2(Cur.BeltPosX[i], Cur.BeltPosY[i]) - p).magnitude; if (dd < d) { d = dd; best = i; } } return best; }
            int tile = TileAt(mid);
            Check("a belt tile is found in the middle of the run", tile >= 0, "no tile near the middle");
            if (tile < 0) yield break;
            int tileId = Cur.BeltId[tile];
            hud.Select(0);
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(mid.x, mid.y, 0.3f), 9f);
            for (int f = 0; f < 20; f++) { FrameCap.Stir(); yield return null; }
            var sp = Camera.main.WorldToScreenPoint(WorldKit.ToWorld(mid.x, mid.y, 0.3f));
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftDown = true, leftHeld = true };
            yield return null;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftUp = true };
            yield return null;
            hud.ScriptedInput = null;
            for (int f = 0; f < 10; f++) { FrameCap.Stir(); yield return null; }
            var selField = typeof(HollowtideUI).GetField("selection", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int picked = selField?.GetValue(hud) is SelectionPanel sel ? sel.SelectedId : -1;   // test only: ui's own field, read not written
            bool onRun = false; foreach (var bl in hud.Game.State.belts) if (bl.id == picked) onRun = true;
            Check("a click on the belt selects a belt tile and opens its card", onRun, $"clicked ({mid.x:0.0}, {mid.y:0.0}), selected {picked}, tile under it {tileId}");
            // The run lights up (FTT-221, world a594a7ac): the belts' lit set holds the clicked tile and more than it, the whole run. Waits
            // for a drawn frame that has filled it (never a fixed count), then the pictures are taken.
            var beltsField = typeof(WorldGame).GetField("belts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);   // test only: read, not written
            HashSet<int> Lit() => (beltsField?.GetValue(WorldGame.Current) as BeltRenderer)?.HighlightIds;
            yield return WaitFor(() => { FrameCap.Stir(); var l = Lit(); return l != null && l.Count > 1; }, 5f);
            var lit = Lit();
            Check("the selected run is lit in the drawing: its whole run, the clicked tile among it", lit != null && lit.Count > 1 && lit.Contains(picked), $"lit tiles {(lit == null ? -1 : lit.Count)}, clicked tile {picked}");
            for (int f = 0; f < 3; f++) { FrameCap.Stir(); yield return null; }
            // FTT-251 (70401bed): the belt card shows ONE title, Upgrade with its price beside it, and Take down.
            // Read from the drawn texts (test only, never written): the active texts of the screen.
            {
                var texts = new List<UnityEngine.UI.Text>();
                foreach (var t in Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)) if (t.isActiveAndEnabled && t.gameObject.activeInHierarchy) texts.Add(t);
                var beltRow = hud.Catalog.PlainBelt; var beltTile = hud.Game.State.belts.Find(x => x.id == picked);
                int titles = BeltCardPlan.TitleCount(texts.ConvertAll(t => (t.text, t.GetComponentInParent<UnityEngine.UI.Button>() != null)),
                    BeltCardPlan.Title(beltRow != null ? beltRow.label : "Belt", BeltCardPlan.Current(beltRow?.steps, beltTile != null ? beltTile.tier : 0)));   // the bar's Belts tab is a button, not a title
                Check("the belt card shows one title", titles == 1, $"{titles} texts read BELT or BELTS");
                // A price is a bill under the step's head, not words on the button: look beside the head (the text that is not on a button).
                bool HasPrice(UnityEngine.UI.Text head)
                {
                    var beside = new List<string>();
                    foreach (var near in head.transform.parent.GetComponentsInChildren<UnityEngine.UI.Text>()) if (near != head) beside.Add(near.text);
                    return BeltCardPlan.HasPriceBeside(beside);
                }
                foreach (var word in new[] { "Upgrade", "Take down" })
                {
                    UnityEngine.UI.Text found = null;
                    foreach (var t in texts) if (t.text.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0 && (word == "Take down" || t.GetComponentInParent<UnityEngine.UI.Button>() == null)) { found = t; break; }   // a step's head, not its button
                    Check($"the belt card shows {word}", found != null, found != null ? found.text : "no such text on screen");
                    if (found != null && word != "Take down") Check($"{word} shows a price", HasPrice(found), found.text);
                }
                // FTT-290: one Upgrade for the whole selected run; the one-tile button and Whole run are gone.
                bool wholeRunLeft = false; foreach (var t in texts) if (t.text.IndexOf("Whole run", System.StringComparison.OrdinalIgnoreCase) >= 0) wholeRunLeft = true;
                Check("the belt card has no Whole run button", !wholeRunLeft, "a text still reads Whole run");
            }
            yield return PhotoAround(ShotDir("beltselect"), "selected-run-with-card",WorldKit.ToWorld(mid.x, mid.y, 0.3f), 9f);
        }
    }
}
