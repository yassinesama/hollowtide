using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "closeshots" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_closeshots = Scene("closeshots", "maps/valley", "proof", "front", "300", p => p.CloseShotsScene());

        // closeshots -savefile <his save .txt> (14 Nov, batching steps 2 and 4: nobody had seen the batched buildings and walls up close):
        // his save loaded as perfresume does, then pictures in unity/Logs/closeshots (or -shotdir): the Hearthfire and the buildings round
        // it close in from two sides, a wall close in, and at night the thickest crowd on screen. Speed 0 for the day pictures.
        IEnumerator CloseShotsScene()
        {
            var args = TestRun.Args;
            int sd = System.Array.IndexOf(args, "-shotdir");
            string dir = sd >= 0 && sd + 1 < args.Length ? args[sd + 1] : System.IO.Path.Combine(Application.dataPath, "../../Logs/closeshots");
            System.IO.Directory.CreateDirectory(dir);
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "no camera rig"); yield break; }
            CameraRig.NoInput = true;
            rig.Locked = false;
            runner.SetSpeed(0);
            int taken = 0;
            IEnumerator Shot(string name, Vector3 at, float distance, float yaw)
            {
                rig.Yaw = yaw;
                rig.Jump(at, distance);
                for (int f = 0; f < 20; f++) yield return null;   // the camera there, every batch drawn from it
                string path = System.IO.Path.Combine(dir, name + ".png");
                Photo(path);
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                taken++;
                Debug.Log($"parade {scene}: picture {path}, instances {PerfLog.Latest.Instances}");
            }
            var hearth = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            yield return Shot("1-hearth-buildings", hearth, 22f, 45f);
            yield return Shot("2-hearth-buildings-other-side", hearth, 22f, 225f);
            yield return Shot("3-buildings-wide", hearth, 46f, 0f);
            // 15 Nov wood merge (content 7ad756c): no retired kind on the build bar and no retired item in the pile, by data and in a picture.
            var retiredKinds = new[] { "sawmill", "plank", "gate_plank" };
            var onBar = ui.Catalog == null ? new List<string>() : ui.Catalog.rows.ConvertAll(r => r.kind);
            Check("no retired building on the bar", ui.Catalog != null && !onBar.Exists(k => System.Array.IndexOf(retiredKinds, k) >= 0), string.Join(", ", onBar));
            Check("no plank in the pile", !ui.State.pile.ContainsKey("plank"), string.Join(", ", ui.State.pile.Keys));
            yield return Shot("3b-bar-and-pile", hearth, 30f, 45f);
            var c = Cur;
            if (c.WallCount > 0)
            {
                int w = c.WallCount / 2;
                var a = WorldKit.ToWorld(c.WallFromX[w], c.WallFromY[w]);
                var b = WorldKit.ToWorld(c.WallToX[w], c.WallToY[w]);
                yield return Shot("4-wall", (a + b) / 2f, 16f, 30f);
                yield return Shot("5-wall-other-side", (a + b) / 2f, 16f, 210f);
            }
            else Debug.Log($"parade {scene}: no walls in his save");
            // Dusk at the portal (15 Nov, sim bbbebb3: no crowd by day any more; the chosen portal's light grows from dusk), then the first
            // ranks walking out as wide as the portal once night falls.
            ui.Send(new DebugSetPhase { phase = "Dusk" }, r => Debug.Log("dusk: " + (r.ok ? "ok" : r.reason)));
            ui.Send(new SetSpeed { speed = 2 }, _ => { }); runner.SetSpeed(2);
            yield return WaitFor(() => Cur.Phase >= 1, 30f);
            // Tonight's rift; on a boss night every rift sends and the sim names none (-1): the first with a wave written for tonight.
            int rift = Cur.RiftChosen;
            for (int i = 0; rift < 0 && i < Cur.RiftCount; i++) if (Cur.RiftOpen[i] && Cur.RiftWave[i].Count > 0) rift = i;
            for (int i = 0; rift < 0 && i < Cur.RiftCount; i++) if (Cur.RiftOpen[i]) rift = i;
            Check("dusk chose tonight's rift", rift >= 0 && runner.Map != null && rift < runner.Map.Rifts.Count, $"rift {rift}, phase {Cur.Phase}");
            if (rift >= 0 && runner.Map != null && rift < runner.Map.Rifts.Count)
            {
                var (_, rx, ry) = runner.Map.Rifts[rift];
                var portal = WorldKit.ToWorld(rx, ry);
                var toCore = new Vector2(Cur.HearthX - rx, Cur.HearthY - ry).normalized;
                float faceYaw = Mathf.Atan2(-toCore.x, -toCore.y) * Mathf.Rad2Deg;   // the camera in front of the portal, looking into it
                yield return WaitFor(() => NightMood.Amount > 0.5f, 30f);
                Pause();
                yield return Shot("6a-dusk-portal-warning", portal, 26f, faceYaw);
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                yield return WaitFor(() => Cur.Phase == 2, 60f);
                float t0 = Time.realtimeSinceStartup;
                yield return WaitFor(() => { var cc = Cur; int a = 0; for (int i = 0; i < cc.Enemies.High; i++) if (cc.Enemies.Alive[i]) a++; return a >= 40 || Time.realtimeSinceStartup - t0 > 20f; }, 25f);
                Pause();
                yield return Shot("6b-ranks-leaving-portal", portal + new Vector3(toCore.x, 0f, toCore.y) * 8f, 34f, faceYaw + 35f);
            }
            // Night: the game runs on until a crowd is on the map, then the camera on its thickest part.
            yield return NightCrowd(60, 120f);
            var best = ThickestCrowd(hearth, out int alive, out int most);
            Check("a night crowd to picture", alive > 0, $"{alive} enemies alive, {most + 1} in the thickest spot");
            // 15 Nov: the bigger shield husk (size 1.5) seen in a crowd; his save may have none tonight, so three walk in at the crowd.
            int shieldKind = runner.Sim?.EnemyNames == null ? -1 : IndexOfName(runner.Sim.EnemyNames, "shield_husk");
            bool anyShield = false;
            { var cc = Cur; for (int i = 0; shieldKind >= 0 && i < cc.Enemies.High; i++) if (cc.Enemies.Alive[i] && cc.Enemies.Kind[i] == shieldKind) { anyShield = true; break; } }
            if (!anyShield)
            {
                Spawn("shield_husk", best.x + 1.5f, best.z + 1.5f, 3, 1f);   // world x, z are the sim's x, y (WorldKit.ToWorld)
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                for (int f = 0; f < 30; f++) yield return null;
                Pause();
                Debug.Log($"parade {scene}: no shield husk in the crowd, three spawned beside it");
            }
            yield return Shot("6-night-crowd", best, 20f, 45f);
            yield return Shot("7-night-crowd-wide", best, 40f, 45f);
            // One of each kind nobody had looked at up close (design, 15 Nov): kites, eels, drowned; said when none is alive.
            var names = runner.Sim?.EnemyNames;
            foreach (var want in new[] { "carrion_kite", "mire_eel", "drowned", "shield_husk", "bone_archer" })
            {
                int k = names == null ? -1 : IndexOfName(names, want);
                var cc = Cur; int at = -1;
                for (int i = 0; k >= 0 && i < cc.Enemies.High; i++) if (cc.Enemies.Alive[i] && cc.Enemies.Kind[i] == k) { at = i; break; }
                if (at < 0) { Debug.Log($"parade {scene}: no {want} alive to picture"); continue; }
                // What the body is doing when pictured (15 Nov, feel: a kite low in its attack dive or stuck on the ground?): the sim's state
                // for it and the height of its nearest "<kind>_body" part above the ground under it.
                var where = WorldKit.ToWorld(cc.Enemies.X[at], cc.Enemies.Y[at]);
                Transform body = null; float bestD = 4f;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (t.name != want + "_body") continue;
                    float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(where.x, where.z));
                    if (d < bestD) { bestD = d; body = t; }
                }
                string state = ((Hollowtide.Core.EnemyState)cc.Enemies.State[at]).ToString();
                Debug.Log($"parade {scene}: {want} in slot {at} state {state}, " + (body != null ? $"body part {body.position.y - where.y:0.00} m above the ground (anchor {(body.parent != null ? body.parent.position.y - where.y : 0f):0.00} m)" : "no body part named " + want + "_body within 4 m"));
                yield return Shot("8-" + want, where, 12f, 45f);
            }
            Check("pictures taken", taken >= 5, $"{taken} in {dir}");
        }
    }
}
