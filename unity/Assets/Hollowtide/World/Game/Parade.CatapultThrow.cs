using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "catapultthrow" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_catapultthrow = Scene("catapultthrow", "maps/test-flat-arena", "proof", "-", "200", p => p.CatapultThrowScene());

        // 19 Nov night (sim rules 68, Yassine: the catapult throws whole runners over the wall): a stone wall, a bone catapult and 6
        // runners south of it; runners are loaded, fly the high arc tumbling and land inside, then fight. Counted from the game's events.
        IEnumerator CatapultThrowScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/catapultthrow" : "../../../../Logs/catapultthrow");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugSetCoreLevel { level = 2 }, "level 2");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY), wy = hy - 8f;
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 20f, wy), to = new Vector2(hx + 20f, wy) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            int thrown0 = WorldGame.RunnersThrown, landed0 = WorldGame.RunnersLanded;
            SoundPlayer.RowsAsked.Clear();
            WorldGame.ShowThrowPath = true; WorldGame.ThrowStartGap = WorldGame.ThrowEndGap = WorldGame.ThrowPeakRatio = -1f;
            if (rig != null) { rig.Locked = false; rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(hx, wy - 9f), 20f); }   // from the side: catapult, flight and wall in one view
            // Inside the arena (batch 24: 34 m south was "blocked", off the map): 27 m south, 19 m from the wall.
            // A tower inside the wall for it to shoot at (it targets towers, not walls).
            Vector2? tower = null;
            yield return PlaceFirst("arrow_tower", Around(new Vector2(hx, hy - 4f)), v => tower = v);
            // No ammo for it (design, 04:16 run: it shot the landed runners before they got up): the catapult still targets it.
            int skulls0 = PosedPresenter.Strikes("skeleton_catapult");
            // 03:57 run: spawned 23 m from the tower behind a closed 40 m wall it never moved (no way round to its 22 m spot) and never
            // shot. Spawned 21 m from the tower it stands in reach from the start.
            Spawn("skeleton_catapult", hx, hy - 25f, 1, 1f);
            Spawn("runner", hx + 1f, hy - 26f, 6, 1f);
            // Sim rules 71: runners told to follow the catapult walk beside it and are thrown at its next shots.
            int told = -1;
            runner.Ask(() => runner.Sim is RealSim real ? real.DebugFollow("runner", "skeleton_catapult") : -1, r => told = r is int v ? v : -1);
            yield return WaitFor(() => told >= 0, 3f);
            Debug.Log($"parade catapultthrow: {told} runners follow the catapult");
            // 04:16 run: thrown and landed by the numbers but the pictures, from 20 m over the wall, missed the flight. Now the camera
            // waits beside the catapult, side on, 12 m away, framing the cup and the first part of the arc toward the wall.
            { int ck0 = IndexOfName(runner.Sim.EnemyNames, "skeleton_catapult"); var ce = Cur.Enemies;
              for (int i = 0; i < ce.High; i++) if (ce.Alive[i] && ce.Kind[i] == ck0 && rig != null) { float mx = ce.X[i], my = (ce.Y[i] + wy) * 0.5f; rig.Locked = false; rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(mx, my, 3f), 26f); Debug.Log($"parade catapultthrow: side camera to ({mx - hx:0.0}, {my - hy:0.0}), 26 m"); break; } }   // 26 m: the arc's top stays below the camera
            yield return WaitFor(() => WorldGame.RunnersThrown > thrown0, 90f);
            Debug.Log($"parade catapultthrow: first skull {PosedPresenter.Strikes("skeleton_catapult") > skulls0}, first runner thrown {WorldGame.RunnersThrown > thrown0}");
            // design: one runner's throw in frames: leaving the cup, mid tumble, landing in dust, getting up.
            float flight = 1.5f;
            Photo(System.IO.Path.Combine(dir, "1-runner-leaves-the-cup.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return new WaitForSeconds(flight * 0.3f);
            { var ce = Cur.Enemies; int ls = WorldGame.LastThrownSlot;
              Debug.Log($"parade catapultthrow: mid flight, slot {ls} alive {(ls >= 0 && ls < ce.High && ce.Alive[ls])} at ({(ls >= 0 && ls < ce.High ? ce.X[ls] - hx : 0):0.0}, {(ls >= 0 && ls < ce.High ? ce.Y[ls] - hy : 0):0.0}) from the fire; arc drawn on {WorldGame.ThrowShapeCalls} frames, own body drawn {WorldGame.ThrownDrawn} frames"); }
            Photo(System.IO.Path.Combine(dir, "2-runner-mid-tumble.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return WaitFor(() => WorldGame.RunnersLanded > landed0, 6f);
            Photo(System.IO.Path.Combine(dir, "3-runner-lands-in-dust.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return new WaitForSeconds(0.3f);
            Photo(System.IO.Path.Combine(dir, "4-runner-gets-up.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            // 19 Nov (Yassine: "a nice parabola"): the whole flight's path as dots, from the side.
            float startGap = WorldGame.ThrowStartGap, endGap = WorldGame.ThrowEndGap, peak = WorldGame.ThrowPeakRatio;
            yield return new WaitForSeconds(0.5f);
            Photo(System.IO.Path.Combine(dir, "6-path-as-dots-side.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            // 11:20 run: 0.59 m and 0.64 m, one frame of flight each (the first frame is drawn a frame after the throw): judged in frames.
            float step = WorldGame.ThrowFrameStep;
            Check("the thrown runner flies one smooth parabola from the cup to the ground", startGap >= 0f && endGap >= 0f && step > 0f && startGap <= step * 1.5f && endGap <= Mathf.Max(step, WorldGame.ThrowEndStep) * 1.5f && peak >= 0.2f && peak <= 0.25f,
                  $"first drawn point {startGap:0.00} m from the cup, last {endGap:0.00} m from the landing ground, one frame of flight {step:0.00} m (the last frame {WorldGame.ThrowEndStep:0.00} m), peak {peak:0.00} of the length; 6-path-as-dots-side.png");
            // design: his PLAY camera, not the test's: 40 m back (pitch about 45 degrees, the rig's default), straight on from the south,
            // focused between the catapult and the wall; the next runner pictured a third of the way through its flight.
            if (rig != null) { rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, wy - 9f), 40f); }
            WorldGame.ShowThrowPath = false; WorldGame.RingThrown = true;   // his camera: no path dots; a red ring round the body in the test pictures only
            // A sequence from his camera at a quarter, half and three quarters of a flight, timed from its Loaded moment; a frame counts
            // only when a flying body was drawn in it (11:24 run: none was), else the next throw is tried, up to three.
            int seenFrames = 0;
            for (int tryN = 0; tryN < 3 && seenFrames < 3; tryN++)
            {
                int before = WorldGame.RunnersThrown;
                yield return WaitFor(() => WorldGame.RunnersThrown > before, 25f);
                if (WorldGame.RunnersThrown <= before) { Debug.Log("parade catapultthrow: no further runner thrown within 25 s"); break; }
                float t0 = Time.time, secs = WorldGame.LastThrowSecs;
                seenFrames = 0;
                for (int q = 1; q <= 3; q++)
                {
                    yield return WaitFor(() => Time.time >= t0 + secs * q / 4f, secs);
                    int drawn0 = WorldGame.ThrownDrawn;
                    yield return null;   // one frame drawn at that moment
                    bool body = WorldGame.ThrownDrawn > drawn0;
                    if (body) seenFrames++;
                    Photo(System.IO.Path.Combine(dir, $"5-play-camera-flight-{q}of4.png"));
                    yield return new WaitForEndOfFrame();
                    Debug.Log($"parade catapultthrow: play camera try {tryN + 1}, {q}/4 of a {secs:0.00} s flight, body drawn {body}");
                }
            }
            Check("the flying runner is drawn in his camera's frames at 1/4, 1/2 and 3/4 of its flight", seenFrames == 3, $"{seenFrames} of 3 frames with the body drawn (red test ring round it); 5-play-camera-flight-*.png");
            WorldGame.RingThrown = false;
            yield return new WaitForSeconds(10f);
            int inside = 0; var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Y[i] > wy + 0.5f) inside++;
            int Asked(string k) => SoundPlayer.RowsAsked.TryGetValue(k, out var n) ? n : 0;
            int arrows = 0; foreach (var kv in SoundPlayer.RowsAsked) if (kv.Key.StartsWith("ShotFired.") && kv.Key.Contains("rrow")) arrows += kv.Value;
            var rows = new System.Text.StringBuilder(); foreach (var kv in SoundPlayer.RowsAsked) if (kv.Key.Contains("Shot") || kv.Key.Contains("Loaded") || kv.Key.Contains("Thrown")) rows.Append(kv.Key).Append(' ').Append(kv.Value).Append("; ");
            // The arrow tower inside shoots too (its arrows are its own): every throw asks the runner's row, none falls to the arrow's.
            Check("a thrown runner sounds as a throw, never an arrow twang", Asked("ShotFired.runner") > 0 && Asked("ShotFired.runner") == Asked("Loaded"), $"rows asked: {rows}(the tower's arrow rows {arrows} are its own shots)");
            Check("the catapult throws runners over the wall and they land inside", wallWhy == "ok" && WorldGame.RunnersThrown > thrown0 && WorldGame.RunnersLanded > landed0,
                  (wallWhy != "ok" ? "SETUP FAILED: the wall was refused; " : "") + $"{WorldGame.RunnersThrown - thrown0} thrown, {WorldGame.RunnersLanded - landed0} landed, {inside} alive inside the wall");
        }

        static int Spawned(NightTrialsView.Copy c) { int n = 0; if (c.Result?["spawned"] is Newtonsoft.Json.Linq.JObject sp) foreach (var rift in sp.Properties()) foreach (var k in ((Newtonsoft.Json.Linq.JObject)rift.Value).Properties()) n += (int)k.Value; return n; }
    }
}
