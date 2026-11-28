using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "leaks" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_leaks = Scene("leaks", "maps/test-belt-lab", "small", "-", "480", p => p.LeakScene());

        // The belt lab (content's test-belt-lab, 13 Nov night): Yassine's belt gestures, each judged by items arriving at the
        // storehouse (14, -5) and by what is drawn.
        // 1. a mine on the coal, a belt routed from it to the storehouse (start to end): coal reaches the pile;
        // 2. a mine on the iron, a belt out of it onto the FLANK of the first belt (RouteOut): iron arrives too, and the joined tile
        //    wears an inlet (BeltRenderer.InletsShown above 0: the same belt without the join had none);
        // 3. a junction dropped on a corner of the first belt by the player (byPlayer): coal still arrives;
        // 4. a belt drawn again along part of the first one (overwrite): accepted, coal still arrives.
        // Nothing that is drawn may pile up (14 Nov evening, his day 5: renderers 362 to 3417 over 23 minutes, "saw pass/maker iron" 63 to 520,
        // "SocketArrows/piece" to 672, "PlacementGhost/piece" 130 to 193 with no ghost up, Hollowtide/Glow materials 230 to 1094; frames 34 to 38 ms
        // with 4300 to 6600 draw calls). The belt lab's factory (the beltlab scene: mines, belts, makers running), then 3 minutes at 3x with the
        // pointer hovering over the buildings with the belt tool picked (sockets, ghosts); every 30 s the enabled renderers and the materials
        // alive are counted. After the first minute they may not keep growing: the last count at most 10 % over the count at one minute.
        IEnumerator LeakScene()
        {
            yield return host.StartCoroutine(BeltLabScene());
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var cam = Camera.main;
            Send(new SetSpeed { speed = 3 }, "speed");
            int Renderers() { int n = 0; foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.gameObject.activeInHierarchy) n++; return n; }
            var counts = new List<(float t, int renderers, int materials)>();
            float t0 = Time.realtimeSinceStartup, next = 0f;
            var spots = new[] { new Vector2(-20f, 0f), new Vector2(-20f, 6f), new Vector2(-20f, -6f), new Vector2(14f, -5f), new Vector2(0f, 0f), new Vector2(-10f, 3f) };
            int k = 0;
            // 16 Nov (Yassine: "Don't load test for now"): a quick sanity check, 60 s with a count every 10 s (was 180 s, every 30).
            while (Time.realtimeSinceStartup - t0 < 60f)
            {
                // The pointer wanders over the buildings with the belt tool picked, as his hand does, a spot every half second.
                if (hud != null && cam != null && Time.frameCount % 30 == 0)
                {
                    if (k % 12 == 0) hud.PickTool("belt");
                    var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(spots[k % spots.Length].x, spots[k % spots.Length].y));
                    hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
                    k++;
                }
                float t = Time.realtimeSinceStartup - t0;
                if (t >= next)
                {
                    next += 10f;
                    int r = Renderers(), m = Resources.FindObjectsOfTypeAll<Material>().Length;
                    counts.Add((t, r, m));
                    Debug.Log($"parade {scene} count at {t:0} s: {r} renderers, {m} materials, {Cur.BeltItemCount} belt items");
                }
                yield return null;
            }
            if (hud != null) hud.ScriptedInput = null;
            int last = counts.Count - 1, minute = Mathf.Min(2, last);
            string series = string.Join(", ", counts.Select(c => $"{c.t:0}s {c.renderers}r/{c.materials}m"));
            Check("no renderers pile up", counts.Count >= 6 && counts[last].renderers <= counts[minute].renderers * 1.1f + 5, series);
            Check("no materials pile up", counts.Count >= 6 && counts[last].materials <= counts[minute].materials * 1.1f + 5, series);
        }
    }
}
