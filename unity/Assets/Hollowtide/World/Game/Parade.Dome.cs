using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "dome" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_dome = Scene("dome", "maps/test-flat-arena", "proof", "-", "-", p => p.DomeScene());

        IEnumerator DomeScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/dome" : "../../../../Logs/dome");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            Send(new DebugGive { item = "wood", count = 900 }, "wood");
            Send(new DebugGive { item = "arrow_bundle", count = 200 }, "arrows");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            int piercesBefore = WorldGame.DomePierces;
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            Vector2? tower = null, mast = null;
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "plank", "block", "iron", "stone_arrow" }) Send(new DebugGive { item = it, count = 300 }, it);
            yield return PlaceFirst("arrow_tower", Around(new Vector2(hx - 3f, hy - 8f)), v => tower = v);
            // design: a ballista bolt going through the dome too (the mast pierces domes).
            yield return PlaceFirst("ballista_mast", Around(new Vector2(hx + 4f, hy - 8f)), v => mast = v);
            yield return new WaitForSeconds(4f);
            Send(new DebugFillHoppers(), "towers loaded");   // 00:21 run: the tower stood idle with no ammo
            int flashesBefore = WorldGame.DomeFlashes;
            Spawn("shield_husk", hx, hy - 24f, 1, 1f);
            Spawn("runner", hx + 1.5f, hy - 25f, 5, 1f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 18f), 20f); }
            yield return WaitFor(() => WorldGame.Current.DomesShown > 0, 20f);
            bool up = WorldGame.Current.DomesShown > 0;
            yield return new WaitForSeconds(0.2f);
            Photo(System.IO.Path.Combine(dir, "1-dome-rising.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return new WaitForSeconds(1f);
            Photo(System.IO.Path.Combine(dir, "2-dome-up.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            // design (Yassine: "I should also see the circle around the enemy I selected"): the husk's card opened, its rings pictured.
            {
                var hudD = Object.FindFirstObjectByType<HollowtideUI>();
                var en = Cur.Enemies; int huskId = 0;
                int huskKind = -1; var names = runner.Sim.EnemyNames; for (int i = 0; i < names.Count; i++) if (names[i] == "shield_husk") huskKind = i;
                for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == huskKind) { huskId = SimIds.Enemy(i, en.Generation[i]); break; }
                int feetBefore = WorldGame.EnemyFeetDrawn;
                if (hudD != null && huskId != 0)
                {
                    runner.SetSpeed(0); yield return ClickEnemy(hudD, huskId); yield return new WaitForSeconds(0.6f); runner.SetSpeed(1);
                    Photo(System.IO.Path.Combine(dir, "2b-selected-husk-feet-circle.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
                Check("a selected enemy shows the circle at its feet", huskId != 0 && WorldGame.EnemyFeetDrawn > feetBefore,
                      huskId == 0 ? "SETUP FAILED: no shield husk alive to select" : $"card open on {hudD?.EnemyCardId}, {WorldGame.EnemyFeetDrawn - feetBefore} feet circle frames drawn");
                hudD?.Select(0);
            }
            for (float t1 = Time.time; WorldGame.DomeFlashes <= flashesBefore && Time.time - t1 < 25f; ) { Send(new DebugFillHoppers(), "towers loaded"); yield return new WaitForSeconds(1f); }
            yield return new WaitForSeconds(0.05f);
            Photo(System.IO.Path.Combine(dir, "3-arrow-stops-on-the-dome.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return new WaitForSeconds(2f);
            Photo(System.IO.Path.Combine(dir, "4-towers-on-the-dome.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            for (float t2 = Time.time; WorldGame.DomePierces <= piercesBefore && Time.time - t2 < 15f; ) { Send(new DebugFillHoppers(), "towers loaded"); yield return new WaitForSeconds(0.5f); }
            if (WorldGame.DomePierces > piercesBefore)
            {
                Photo(System.IO.Path.Combine(dir, "5-ballista-bolt-through-the-dome.png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }
            Check("a ballista bolt goes through the dome", mast != null && WorldGame.DomePierces > piercesBefore, $"{WorldGame.DomePierces - piercesBefore} mast hits on monsters sheltering in the dome");
            Check("the shield husk's dome rises and arrows stop on it", tower != null && up && WorldGame.DomeFlashes > flashesBefore,
                  $"tower {(tower != null ? "placed" : "refused")}, mast {(mast != null ? "placed" : "refused")}; dome {(up ? "up" : "never up (no DomeUp: content's domeRadiusTiles?)")}; {WorldGame.DomeFlashes - flashesBefore} arrows stopped on it");
        }
    }
}
