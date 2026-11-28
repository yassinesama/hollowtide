using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "beltdrag" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_beltdrag = Scene("beltdrag", "maps/test-belt-lab", "small", "front", "300", p => p.BeltDragScene());

        // His drag on the REAL bridge (13 Nov night: ui's bend test passed on the fake game, but in his game every drag reached the
        // sim as a straight two point line). The UI's own scripted mouse, one tile a frame: press, 4 tiles east, 3 north, release.
        // Twice: pressed on a mine (on the lab's quarry), and pressed on open ground. Each must reach the sim as 3 points (ui logs
        // "ui: belt sent with N points, <way>") and be built with its corner tile. The smoke runs it (mac_smoke.py).
        IEnumerator BeltDragScene()
        {
            if (runner.MapName != "maps/test-belt-lab") { Check("belt lab map", false, "run on maps/test-belt-lab, not " + runner.MapName); yield break; }
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var cam = Camera.main; var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (hud == null || rig == null) { Check("belt drag", false, "no UI or camera"); yield break; }
            var sent = new List<string>();
            Application.logMessageReceived += (text, stack, type) => { if (text.StartsWith("ui: belt sent with")) sent.Add(text); };
            Send(new PlaceBuilding { kind = "mine", pos = new Vector2(-20f, 6f), byPlayer = true }, "mine");
            // 14 Nov: a press on a building, one tile out of it, then the turn (a mine on the iron, an unloader beside the lab's storehouse).
            Send(new PlaceBuilding { kind = "mine", pos = new Vector2(-20f, -6f), byPlayer = true }, "mine on the iron");
            Send(new PlaceBuilding { kind = "unloader", pos = new Vector2(11f, -5f), byPlayer = true }, "unloader");
            yield return new WaitForSeconds(2f);
            rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(-10f, 8f), 34f);
            yield return null; yield return null;
            float tile = RenderSnapshot.TileSize;
            var drags = new[]
            {
                ("from the mine", new Vector2(-20f, 6f), new Vector2(1f, 0f), 4, new Vector2(0f, 1f)),
                ("from open ground", new Vector2(-6f, 14f), new Vector2(1f, 0f), 4, new Vector2(0f, 1f)),
                ("from a mine, one tile out, then the turn", new Vector2(-20f, -6f), new Vector2(1f, 0f), 2, new Vector2(0f, 1f)),
                ("from an unloader, one tile out, then the turn", new Vector2(11f, -5f), new Vector2(-1f, 0f), 2, new Vector2(0f, -1f)),
            };
            foreach (var (name, start, out1, outTiles, turn) in drags)
            {
                rig.Jump(WorldKit.ToWorld(start.x + out1.x * outTiles, start.y + out1.y * outTiles), 22f);
                yield return null; yield return null;
                hud.PickTool("belt");
                yield return null;
                int before = sent.Count;
                var path = new List<Vector2> { start };
                for (int i = 1; i <= outTiles; i++) path.Add(start + out1 * (i * tile));
                for (int i = 1; i <= 3; i++) path.Add(start + out1 * (outTiles * tile) + turn * (i * tile));
                for (int i = 0; i < path.Count; i++)
                {
                    var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(path[i].x, path[i].y));
                    hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftDown = i == 0, leftHeld = true };
                    yield return null;
                }
                var end = cam.WorldToScreenPoint(WorldKit.ToWorld(path[path.Count - 1].x, path[path.Count - 1].y));
                hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y), leftUp = true };
                yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y) };
                yield return new WaitForSeconds(2f);
                string line = sent.Count > before ? sent[sent.Count - 1] : "no belt sent";
                var m = System.Text.RegularExpressions.Regex.Match(line, @"with (\d+) points");
                int points = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                var corner = start + out1 * (outTiles * tile);
                bool built = false; var c = Cur;
                for (int i = 0; i < c.BeltCount; i++) if (Mathf.Abs(c.BeltPosX[i] - corner.x) < tile * 0.6f && Mathf.Abs(c.BeltPosY[i] - corner.y) < tile * 0.6f) built = true;
                // Pressed on a building the UI sends the press point and the exit tile too (4 or 5 points): what matters is the corner built
                // and, from a building, the building feeding the line (14 Nov build: "exactly 3" failed two good drags).
                bool fromBuilding = line.Contains("pressed on ") && !line.Contains("pressed on 0");
                Check($"drag {name}", (fromBuilding ? points >= 3 : points == 3) && built, $"{line}; corner tile ({corner.x}, {corner.y}) built {built}");
                hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y), cancel = true };
                yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y) };   // Escape for one frame only: a held one cancelled the next pick
                yield return null;
            }
            hud.ScriptedInput = null;
            yield return host.StartCoroutine(RouterColumn(rig));
            yield return host.StartCoroutine(HisDrags(hud, cam, rig));
            yield return host.StartCoroutine(HisValley2(hud, cam, rig));
        }

        // The router review (14 Nov, sim's router model, rules level 9): a column of five routers fed from the middle, an arrow tower beside
        // each, on the belt lab. Planks from an unloader by the storehouse go by the sim's own route into the middle router. After a game minute
        // at 3x every tower must hold arrows, and no item near the column may move more than a tile between two ticks (a drawn jump).
        IEnumerator RouterColumn(CameraRig rig)
        {
            Send(new PlaceBuilding { kind = "unloader", pos = new Vector2(14f, -2f), byPlayer = true }, "column unloader");
            // Middle first, then outward (shift-sim, level 9: the first placed router feeds the next; its test places them 8, 9, 7, 10, 6).
            foreach (float y in new[] { 8.5f, 9.5f, 7.5f, 10.5f, 6.5f }) Send(new PlaceBuilding { kind = Hollowtide.Game.CommandLog.Junction, pos = new Vector2(22.5f, y), byPlayer = true }, "column router");
            var towers = new[] { new Vector2(21f, 7f), new Vector2(21f, 9f), new Vector2(21f, 11f), new Vector2(24f, 7f), new Vector2(24f, 10f) };
            foreach (var t in towers) Send(new PlaceBuilding { kind = "arrow_tower", pos = t, byPlayer = true }, "column tower");
            runner.SetSpeed(1);
            yield return new WaitForSeconds(6f);   // up (build times 3 to 4 s)
            int unloader = 0, middle = 0; string route = null;
            yield return host.StartCoroutine(AskSim(sim =>
            {
                unloader = BuildingAt(sim, 14f, -2f); middle = BuildingAt(sim, 22.5f, 8.5f);
                if (unloader == 0 || middle == 0) return $"no unloader ({unloader}) or middle router ({middle})";
                var r = sim.RouteBelt(unloader, middle);
                if (!r.Ok) return "no route: " + r.Reason;
                var apply = sim.Apply(new Hollowtide.Game.PlaceBelt(new List<Hollowtide.Core.Vec2>(r.Points)) { PressedOn = unloader, ReleasedOn = middle });
                var pts = string.Join(" ", new List<Hollowtide.Core.Vec2>(r.Points).ConvertAll(q => $"({q.x},{q.y})"));   // 16 Nov, sim asked for the exact points
                return apply.Ok ? $"belt laid, {r.Points.Count} points {pts}" : "belt refused " + apply.Reason + " " + pts;
            }, a => route = a));
            Send(new SetUnloaderItem { id = unloader, item = "wood" }, "unloader wood");   // 16 Nov, rules 14: wood does what planks did
            Check("router column: built and fed", route != null && route.StartsWith("belt laid"), route ?? "no answer");
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(22.5f, 8.5f), 16f); }
            runner.SetSpeed(3);
            int jumps = 0, seen = 0; float worst = 0f;
            float until = Time.realtimeSinceStartup + 25f;
            int lastTick = -1;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                var c = Cur;
                if (c == null || c.Tick == lastTick) continue;
                lastTick = c.Tick;
                for (int i = 0; i < c.BeltItemCount; i++)
                {
                    if (c.ItemX[i] < 19f || c.ItemX[i] > 26f || c.ItemY[i] < 4f || c.ItemY[i] > 13f) continue;
                    seen++;
                    float d = Vector2.Distance(new Vector2(c.ItemPrevX[i], c.ItemPrevY[i]), new Vector2(c.ItemX[i], c.ItemY[i]));
                    if (d > worst) worst = d;
                    if (d > RenderSnapshot.TileSize) jumps++;
                }
            }
            runner.SetSpeed(1);
            string fed = null;
            yield return host.StartCoroutine(AskSim(sim =>
            {
                var parts = new List<string>(); bool all = true;
                foreach (var t in towers)
                {
                    int id = BuildingAt(sim, t.x, t.y);
                    int arrows = id != 0 && sim.World.Buildings.TryResolve(id, out int s) ? sim.State.Arrows(sim.World.Buildings.Items[s]) : -1;
                    if (arrows <= 0) all = false;
                    parts.Add($"({t.x},{t.y}) {arrows}");
                }
                return $"{(all ? "yes" : "no")}: arrows {string.Join(", ", parts)}";
            }, a => fed = a));
            Check("router column: every tower fed", fed != null && fed.StartsWith("yes"), fed ?? "no answer");
            Check("router column: no item jumps", seen > 0 && jumps == 0, $"{seen} item ticks near the column, {jumps} moved more than a tile in one tick, the most {worst:0.00} tiles");
        }
    }
}
