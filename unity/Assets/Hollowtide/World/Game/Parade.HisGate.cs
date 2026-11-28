using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "hisgate" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_hisgate = Scene("hisgate", "maps/abbey", "proof", "-", "300", p => p.HisGateScene());

        // 18 Nov (content 24d409ed brings the ember drake on night 6): the drake (the bone dragon's model at 0.6, tinted ember) at a stone
        // wall north of the base, pictured while it breathes; its FireBreath reach logged, shorter than its full cone when the wall stops it.
        // 18 Nov (Yassine: "the gate of the iron wall is bugged", his 23:11 shot): hisgate -savefile <a check copy of his slot>: his game
        // loaded at tick 23350, every wall and gate piece within 6 m of his gate (21,-37 to 18,-37) logged with its kind and level, the spot
        // pictured from two sides, and the gate's card.
        IEnumerator HisGateScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/hisgate" : "../../../../Logs/hisgate");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            runner.SetSpeed(0);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var mid = new Vector2(19.5f, -37f);
            int gateId = 0;
            foreach (var w in ui.State.walls)
            {
                var c = (w.from + w.to) / 2f;
                if (Vector2.Distance(c, mid) > 6f) continue;
                Debug.Log($"parade {scene}: piece {w.id} {w.kind} level {w.level}/{w.maxLevel} from ({w.from.x:F1},{w.from.y:F1}) to ({w.to.x:F1},{w.to.y:F1}) hp {w.hp:F0}/{w.maxHp:F0}");
                if (WallRenderer.IsGate(w.kind) && gateId == 0) gateId = w.id;
            }
            CameraRig.NoInput = true;
            if (rig != null)
            {
                rig.Locked = false;
                foreach (var (yaw, name) in new[] { (0f, "1-his-gate-from-the-south.png"), (180f, "2-his-gate-from-the-north.png") })
                {
                    rig.Yaw = yaw; rig.Jump(WorldKit.ToWorld(mid.x, mid.y), 14f);
                    for (int f = 0; f < 20; f++) yield return null;
                    Photo(System.IO.Path.Combine(dir, name));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
                rig.Yaw = 0f;
            }
            if (hud != null && gateId != 0)
            {
                hud.Select(gateId);
                yield return new WaitForSeconds(1.5f);
                Photo(System.IO.Path.Combine(dir, "3-his-gate-card.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                hud.Select(0);
            }
            Check("his gate found", gateId != 0, gateId != 0 ? $"gate piece {gateId}" : "no gate piece within 6 m of (19.5, -37)");
        }
    }
}
