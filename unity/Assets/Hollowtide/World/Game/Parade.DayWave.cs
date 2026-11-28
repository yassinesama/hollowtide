using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "daywave" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_daywave = Scene("daywave", "maps/abbey", "proof", "front", "600", p => p.DayWaveScene());

        // daywave -map maps/abbey -repomaps (16 Nov, sim f0ec112, rules 19; design's three shots): day 1's wave from the map's "day"
        // row walking in daylight, the night strip with "Enemies left", and the end of night panel after a night ended by clearing it.
        IEnumerator DayWaveScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/daywave" : "../../../../Logs/daywave");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "no camera rig"); yield break; }
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            // The opening night (0) ends when cleared, then day 1.
            yield return WaitFor(() => Cur.Day >= 1 && Cur.Phase == 0, 150f);
            Debug.Log($"parade {scene}: day {Cur.Day} at tick {Cur.Tick}");
            // Only an enemy that came out after day 1 began: the opening night's leftovers (still out since rules 17, attacking a
            // wall) are not the day wave (16 Nov, the 1e69c97 run pictured one of them).
            var before = new HashSet<long>();
            { var e0 = Cur.Enemies; for (int i = 0; i < e0.High; i++) if (e0.Alive[i]) before.Add(((long)i << 32) | (uint)e0.Generation[i]); }
            Debug.Log($"parade {scene}: {before.Count} enemies already out when day 1 began");
            int Marcher()
            {
                var e = Cur.Enemies;
                for (int i = 0; i < e.High; i++) if (e.Alive[i] && e.HomeRadius[i] <= 0f && !e.Gathering[i] && !before.Contains(((long)i << 32) | (uint)e.Generation[i])) return i;
                return -1;
            }
            yield return WaitFor(() => Cur.Phase == 0 && Marcher() >= 0, 120f);
            int m = Marcher();
            // 16 Nov, the 19c584d picture: taken as it came out, it was still inside the rift's rocks; it walks 12 m into the open first.
            if (m >= 0)
            {
                var start = new Vector2(Cur.Enemies.X[m], Cur.Enemies.Y[m]); int gen = Cur.Enemies.Generation[m], slot = m;
                yield return WaitFor(() => Cur.Phase != 0 || !Cur.Enemies.Alive[slot] || Cur.Enemies.Generation[slot] != gen || Vector2.Distance(start, new Vector2(Cur.Enemies.X[slot], Cur.Enemies.Y[slot])) > 12f, 60f);
                if (!(Cur.Enemies.Alive[slot] && Cur.Enemies.Generation[slot] == gen)) m = Marcher();
                Debug.Log($"parade {scene}: day walker from ({start.x:0.0}, {start.y:0.0}) now at ({Cur.Enemies.X[Mathf.Max(0, m)]:0.0}, {Cur.Enemies.Y[Mathf.Max(0, m)]:0.0})");
            }
            Check("a day wave walks by day", Cur.Phase == 0 && m >= 0, m < 0 ? $"none seen by day {Cur.Day}, phase {Cur.Phase}" : $"one at ({Cur.Enemies.X[m]:0.0}, {Cur.Enemies.Y[m]:0.0}), day {Cur.Day}, phase {Cur.Phase}");
            if (m >= 0)
            {
                ui.Send(new SetSpeed { speed = 0 }, _ => { }); runner.SetSpeed(0);
                CameraRig.NoInput = true; rig.Locked = false;
                rig.Jump(WorldKit.ToWorld(Cur.Enemies.X[m], Cur.Enemies.Y[m]), 22f);
                // 16 Nov, the 1e69c97 picture: the opening night's panel hid the walker; the menus off for this shot only.
                var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                foreach (var cv in canvases) cv.enabled = false;
                for (int f = 0; f < 40; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, "1-day-wave-in-daylight.png"));
                yield return new WaitForEndOfFrame();
                yield return new WaitForSeconds(0.5f);
                foreach (var cv in canvases) if (cv != null) cv.enabled = true;
                ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            }
            // Night 1 at once; a few seconds in, the strip with its live numbers.
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            yield return WaitFor(() => Cur.Phase == 2 && Cur.Day >= 1, 60f);
            yield return new WaitForSeconds(4f);
            var st = ui.State;
            string toCome = string.Join(", ", System.Linq.Enumerable.Select(st.toCome, c => c.count + " " + c.kind));
            Check("the night strip's live numbers", st.nightEnemiesLeft >= 0 && st.nightCapSecondsLeft > 0f, $"enemies left {st.nightEnemiesLeft}, to come [{toCome}], cap {st.nightCapSecondsLeft:0} s left");
            rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 30f);
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "2-night-strip-enemies-left.png"));
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(0.5f);
            // To its end: cleared (or the 300 s cap, 100 s here at 3x).
            yield return WaitFor(() => NightTrialsView.Now.ResultNight >= 1, 200f);
            var nt = NightTrialsView.Now;
            ui.Send(new SetSpeed { speed = 0 }, _ => { }); runner.SetSpeed(0);
            for (int f = 0; f < 40; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "3-end-panel-after-a-cleared-night.png"));
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(0.5f);
            var nr = ui.State.nightResult;
            Check("the night ended cleared", nt.ResultNight >= 1 && nt.EndedBy == "cleared" && nr != null && nr.endedBy == "cleared",
                $"night {nt.ResultNight}, ended by {nt.EndedBy}, {nt.Seconds:0} s, ui endedBy {(nr == null ? "none" : nr.endedBy)}, left at end {nt.LeftAtEnd.Count} kinds");
        }
    }
}
