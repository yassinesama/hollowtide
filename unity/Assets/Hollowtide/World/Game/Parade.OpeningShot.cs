using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "openingshot" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_openingshot = Scene("openingshot", "maps/test-flat-arena", "proof", "-", "-", p => p.OpeningShotScene());

        // ---------- the opening glide (26 Nov, card FTT-270) ----------
        // A new game (the menu's Play) opens with the camera over a rift, sliding to the fire: stills at the start, the middle and near
        // the end, the glide ends by itself in about its content length, a skip ends it at once, and a test map's start never glides.
        IEnumerator OpeningShotScene()
        {
            // parade limit: 120
            Check("save off", !SaveSlot.Enabled, $"save slot {(SaveSlot.Enabled ? "ON: this run could clear his game" : "off for this run")}");
            if (SaveSlot.Enabled) yield break;
            float seconds = LookTable.Opening("seconds", 10f), hold = LookTable.Opening("holdSeconds", 1.5f);
            Check("the glide lengths come from the look table", seconds > 0f && hold >= 0f, $"{seconds} s glide, {hold} s hold");
            bool started = false;
            ui.StartGame("play", () => started = true);
            yield return WaitFor(() => started, 15f);
            yield return WaitFor(() => WorldGame.Current != null && WorldGame.Current.Rig != null && WorldGame.Current.Rig.Gliding, 30f);
            var rig = WorldGame.Current != null ? WorldGame.Current.Rig : null;
            Check("a new game opens with the glide", rig != null && rig.Gliding, "the camera is not gliding after Play");
            if (rig == null || !rig.Gliding) yield break;
            string dir = ShotDir("openingshot");
            float t0 = Time.unscaledTime;
            yield return new WaitForSeconds(0.3f);
            Photo(System.IO.Path.Combine(dir, "1-at-the-rift.png"));
            yield return new WaitForEndOfFrame();
            yield return WaitFor(() => Time.unscaledTime - t0 > hold + seconds * 0.5f, hold + seconds);
            Photo(System.IO.Path.Combine(dir, "2-half-way.png"));
            yield return new WaitForEndOfFrame();
            yield return WaitFor(() => Time.unscaledTime - t0 > hold + seconds * 0.92f, hold + seconds);
            Photo(System.IO.Path.Combine(dir, "3-nearly-at-the-fire.png"));
            yield return new WaitForEndOfFrame();
            yield return WaitFor(() => !rig.Gliding, 5f);
            float took = Time.unscaledTime - t0;
            Check("the glide ends by itself in about its content length", !rig.Gliding && Mathf.Abs(took - (hold + seconds)) < 2f, $"took {took:0.0} s, expected {hold + seconds:0.0}");
            // skipped: a second new game, any key or click ends the glide at once
            started = false;
            ui.StartGame("play", () => started = true);
            yield return WaitFor(() => started, 15f);
            yield return WaitFor(() => WorldGame.Current != null && WorldGame.Current.Rig != null && WorldGame.Current.Rig.Gliding, 30f);
            rig = WorldGame.Current.Rig;
            yield return new WaitForSeconds(0.5f);
            rig.SkipGlide();
            yield return null; yield return null;
            Check("a skip ends the glide at once", !rig.Gliding, "still gliding after the skip");
            // never on a test map's start (a loaded save is the same path: only the menu's Play asks for the glide)
            started = false;
            ui.StartGame("map:test-belt-lab", () => started = true);
            yield return WaitFor(() => started, 15f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.Tick > 0, 15f);
            yield return new WaitForSeconds(1f);
            Check("a start that is not a new game never glides", WorldGame.Current != null && WorldGame.Current.Rig != null && !WorldGame.Current.Rig.Gliding, "the camera glides on a test map");
        }
    }
}
