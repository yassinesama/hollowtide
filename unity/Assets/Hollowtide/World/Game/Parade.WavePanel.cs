using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "wavepanel" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_wavepanel = Scene("wavepanel", "maps/abbey", "proof", "-", "-", p => p.WavePanelScene());

        // 18 Nov (ui bdbf8b72, design): ui's one wave panel at the top centre, at 1600 x 900: by day with tonight known, at dusk with its
        // banner, in a night fight with enemies left, and with an advice line, to judge by eye that nothing overlaps.
        IEnumerator WavePanelScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/wavepanel" : "../../../../Logs/wavepanel");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            IEnumerator Shot(string name) { Photo(System.IO.Path.Combine(dir, name)); yield return new WaitForEndOfFrame(); yield return null; }
            Send(new DebugSetPhase { phase = "Day" }, "day");
            yield return new WaitForSeconds(3f);
            yield return Shot("1-day-tonight-known.png");
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            yield return new WaitForSeconds(1.5f);
            yield return Shot("2-dusk-banner.png");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Spawn("runner", Cur.HearthX, Cur.HearthY + 22f, 15, 1f);
            yield return new WaitForSeconds(5f);
            yield return Shot("3-night-fight.png");
            // ui f61201d8: the panel folded to one slim line by its own "-" button (pressed twice in all, so his kept choice is as before).
            {
                var hudW = Object.FindFirstObjectByType<HollowtideUI>();
                var any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
                var wroot = hudW != null && hudW.Wave != null ? typeof(WavePanel).GetField("root", any)?.GetValue(hudW.Wave) as RectTransform : null;
                UnityEngine.UI.Button fold = null;
                if (wroot != null) foreach (var b in wroot.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "fold") fold = b;
                if (fold != null)
                {
                    fold.onClick.Invoke();
                    for (int f = 0; f < 3; f++) yield return null;
                    yield return Shot("3b-night-folded.png");
                    fold.onClick.Invoke();
                    for (int f = 0; f < 3; f++) yield return null;
                }
                Debug.Log($"parade {scene}: fold button {(fold != null ? "pressed and pressed back" : "not found")}");
            }
            ui.ShowAdvice("first_ox", "south", Cur.Tick, new Vector2(Cur.HearthX, Cur.HearthY - 20f));
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot("4-advice-line.png");
            yield return new WaitForSeconds(1f);   // the last picture is written before the files are counted (22:51 run)
            Check("the wave panel pictured by day, at dusk, at night and with advice", System.IO.Directory.GetFiles(dir, "*.png").Length >= 4, dir);
        }
    }
}
