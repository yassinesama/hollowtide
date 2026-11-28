using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "siegepush" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_siegepush = Scene("siegepush", "maps/test-flat-arena", "proof", "-", "130", p => p.SiegePushScene());

        // refinersides (19 Nov, sim rules 78, 0bcad941): a maker takes on three sides and gives out at the front only. A belt led into
        // each side of a refiner: three taken, the front refused; the placing ghost pictured for its in and out arrows.
        // siegepush (19 Nov, sim 7ec37942 rules 79): a catapult lobbing from out of reach holds, then rolls forward in steps and ends inside
        // a loaded arrow tower's reach, where it dies. Its distance to the tower sampled each second.
        IEnumerator SiegePushScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/siegepush" : "../../../../Logs/siegepush");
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
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            Vector2? tower = null;
            yield return PlaceFirst("arrow_tower", Around(new Vector2(hx, hy - 4f)), v => tower = v);
            if (tower == null) { Check("a catapult rolls forward after its hold and dies inside the tower's reach", false, "SETUP FAILED: no tower"); yield break; }
            yield return new WaitForSeconds(4f);
            Send(new DebugFillHoppers(), "tower loaded");
            const float reach = 18f;   // content: arrow_tower range 18
            Spawn("skeleton_catapult", tower.Value.x, tower.Value.y - 21f, 1, 1f);   // 11:33 run: 27 m south was off the arena; 21 m is still past the tower's 18
            if (rig != null) { rig.Locked = false; rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(tower.Value.x, tower.Value.y - 14f), 34f); }
            int ck = IndexOfName(runner.Sim.EnemyNames, "skeleton_catapult");
            float Dist() { var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == ck) return Vector2.Distance(new Vector2(en.X[i], en.Y[i]), tower.Value); return -1f; }
            yield return WaitFor(() => Dist() >= 0f, 5f);   // 11:28 run: sampled before the spawn landed, an empty series
            var series = new List<float>(); float last = -1f; bool shot1 = false;
            for (int s = 0; s < 90; s++)
            {
                float d = Dist();
                if (d < 0f) break;
                last = d; series.Add(d);
                if (!shot1 && series.Count > 2 && d < series[0] - 1.5f) { shot1 = true; Photo(System.IO.Path.Combine(dir, "1-catapult-rolling-forward.png")); yield return new WaitForEndOfFrame(); }
                yield return new WaitForSeconds(1f);
            }
            Photo(System.IO.Path.Combine(dir, "2-after.png"));
            yield return new WaitForEndOfFrame();
            bool died = Dist() < 0f;
            string seq = string.Join(" ", series.Select(v => v.ToString("0")));
            Check("a catapult rolls forward after its hold and dies inside the tower's reach", series.Count > 2 && last < series[0] - 2f && last <= reach + 1f && died,
                  $"distance to the tower each second: {seq}; tower reach {reach:0.#}; died {died}; 1-catapult-rolling-forward.png");
        }
    }
}
