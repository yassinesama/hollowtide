using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "abbeyground" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_abbeyground = Scene("abbeyground", "maps/abbey", "proof", "-", "150", p => p.AbbeyGroundScene());

        // abbeyground -map maps/abbey (19 Nov, content 9c524696: his drawing's raised ground west of the first south wall and east of the
        // clearing): the raised cells found from the ground's own heights, one picture of each side from his camera (40 m, yaw 0), revealed.
        IEnumerator AbbeyGroundScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/abbeyground" : "../../../../Logs/abbeyground");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            // Design: which wave brings a giant and a catapult on day 1, and the way they walk (their cells, once a second for 40 s).
            {
                var en0 = Cur.Enemies; var names0 = runner.Sim.EnemyNames; var counts = new Dictionary<string, int>();
                for (int i = 0; i < en0.High; i++) if (en0.Alive[i]) { string n = names0[en0.Kind[i]]; counts[n] = counts.TryGetValue(n, out var c0) ? c0 + 1 : 1; }
                Debug.Log($"parade {scene}: at start, day {Cur.Day} phase {Cur.Phase}, tick {Cur.Tick}: " + string.Join(", ", counts.Select(kv => kv.Key + " " + kv.Value)));
                foreach (var ev in runner.Events) if (ev.Type == EventTypes.WaveStarted) Debug.Log($"parade {scene}: WaveStarted kind {ev.Kind} other {ev.Other}");
            }
            var trail = new Dictionary<int, List<string>>();
            for (int sec = 0; sec < 40; sec++)
            {
                var en1 = Cur.Enemies; var names1 = runner.Sim.EnemyNames;
                for (int i = 0; i < en1.High; i++)
                {
                    if (!en1.Alive[i]) continue; string n = names1[en1.Kind[i]];
                    if (n != "shield_husk" && n != "skeleton_catapult" && n != "bone_hound") continue;
                    int id = (en1.Generation[i] << 20) | i;
                    if (!trail.TryGetValue(id, out var l)) trail[id] = l = new List<string> { n };
                    l.Add($"({en1.X[i]:0},{en1.Y[i]:0}) g{Ground.At(en1.X[i], en1.Y[i]):0.0}");
                }
                yield return new WaitForSeconds(1f);
            }
            foreach (var kv in trail) Debug.Log($"parade {scene}: path of {kv.Value[0]}: " + string.Join(" ", kv.Value.Skip(1)));
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("the new raised ground", false, "no camera"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            var map = runner.Map;
            float hx = Cur.HearthX, hy = Cur.HearthY;
            Vector2 west = default, east = default; int nw = 0, ne = 0;
            for (float x = -map.Width / 2f; x < map.Width / 2f; x += 2f)
                for (float y = -map.Height / 2f; y < map.Height / 2f; y += 2f)
                {
                    if (Ground.At(x, y) < 0.5f) continue;
                    int cx = Mathf.FloorToInt((x - map.GridOriginX) / map.GridCell), cy = Mathf.FloorToInt((y - map.GridOriginY) / map.GridCell);
                    bool walkable = cx >= 0 && cy >= 0 && cx < map.GridWidth && cy < map.GridHeight && map.GridLevel.Length == map.GridWidth * map.GridHeight && map.GridLevel[cy * map.GridWidth + cx] > 0;
                    if (!walkable) continue;
                    if (x < hx) { west += new Vector2(x, y); nw++; } else { east += new Vector2(x, y); ne++; }
                }
            if (nw > 0) west /= nw; if (ne > 0) east /= ne;
            Debug.Log($"parade {scene}: raised walkable ground west {nw} samples about ({west.x:0}, {west.y:0}), east {ne} about ({east.x:0}, {east.y:0}); hearth ({hx:0}, {hy:0})");
            yield return new WaitForSeconds(2f);
            foreach (var (name, at, n) in new[] { ("west", west, nw), ("east", east, ne) })
            {
                if (n == 0) continue;
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(at.x, at.y), 40f);
                for (int f = 0; f < 30; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, $"{(name == "west" ? 1 : 2)}-new-{name}-ground.png"));
                yield return new WaitForEndOfFrame();
            }
            Check("the new raised ground is found west and east", nw > 0 && ne > 0, $"west {nw} samples, east {ne}; 1-new-west-ground.png and 2-new-east-ground.png (judged by eye)");
        }
    }
}
