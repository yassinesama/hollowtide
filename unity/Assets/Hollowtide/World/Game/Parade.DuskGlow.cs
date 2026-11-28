using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "duskglow" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_duskglow = Scene("duskglow", "maps/valley", "proof", "front", "300", p => p.DuskGlowScene());

        // Tonight's portal at dusk (its warning light growing), then the first ranks walking out once night falls. Tonight's rift; on a
        // boss night the sim names none (-1): the first with a wave written for tonight.
        // duskglow -savefile <his save .txt> (15 Nov): one picture of tonight's portal at dusk, its warning light at half strength or more.
        IEnumerator DuskGlowScene()
        {
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { CameraRig.NoInput = true; rig.Locked = false; }
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/duskglow" : "../../../../Logs/duskglow");
            System.IO.Directory.CreateDirectory(dir);
            ui.Send(new DebugSetPhase { phase = "Dusk" }, r => Debug.Log("dusk: " + (r.ok ? "ok" : r.reason)));
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            yield return WaitFor(() => Cur.Phase >= 1, 15f);
            yield return DuskPortalShots(dir, rig, warningOnly: true);
            Check("dusk portal pictured", System.IO.File.Exists(System.IO.Path.Combine(dir, "1-dusk-portal-warning.png")), dir);
        }
    }
}
