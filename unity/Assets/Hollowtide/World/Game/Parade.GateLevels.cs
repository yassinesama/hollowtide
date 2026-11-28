using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "gatelevels" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_gatelevels = Scene("gatelevels", "maps/test-flat-arena", "proof", "-", "-", p => p.GateLevelsScene());

        // 18 Nov (design: a gate drawn as one gate across all its tiles, in the material of its level): each wall kind in its own row,
        // a gate laid into it 1, 2 and 4 tiles wide, then upgraded to the row's gate level; every piece's kind logged and each row pictured.
        IEnumerator GateLevelsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/gatelevels" : "../../../../Logs/gatelevels");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block", "iron" }) Send(new DebugGive { item = it, count = 3000 }, it);
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var rows = new[] { ("palisade", "gate"), ("plank", "gate_plank"), ("stone", "gate_stone"), ("reinforced", "gate_reinforced") };
            var widths = new[] { 1, 2, 4 };
            float RowY(int r) => hy + new[] { 8f, -8f, 18f, -18f }[r];   // the flat arena's south edge refused a row at -38 (23:24 run)
            for (int r = 0; r < rows.Length; r++)
            {
                float y = RowY(r);
                string why = null;
                ui.Send(new PlaceWall { kind = rows[r].Item1, from = new Vector2(hx - 22f, y), to = new Vector2(hx + 22f, y) }, a => why = a.ok ? "ok" : a.reason);
                yield return WaitFor(() => why != null, 5f);
                Debug.Log($"parade {scene}: {rows[r].Item1} wall row at y {y}: {why}");
            }
            yield return new WaitForSeconds(3f);
            for (int r = 0; r < rows.Length; r++)
                for (int k = 0; k < widths.Length; k++)
                {
                    float y = RowY(r), cx = hx - 14f + 14f * k;
                    string why = null;
                    // sim rules 62 (d0cffcd9): a gate is no longer placed, it is made from a wall piece (MakeGate); the piece at cx.
                    int pieceId = 0;
                    foreach (var w in ui.State.walls)
                        if (Mathf.Abs(w.from.y - y) < 0.1f && Mathf.Abs(w.to.y - y) < 0.1f && Mathf.Abs((w.from.x + w.to.x) * 0.5f - (cx + 0.5f)) < 0.6f) pieceId = w.id;
                    if (pieceId == 0) why = "no wall piece at " + cx;
                    else ui.Send(new MakeGate { wallId = pieceId }, a => why = a.ok ? "ok" : a.reason);
                    yield return WaitFor(() => why != null, 5f);
                    Debug.Log($"parade {scene}: gate made at {cx} in the {rows[r].Item1} row: {why}");
                }
            yield return new WaitForSeconds(4f);
            for (int round = 0; round < 3; round++)
            {
                int sent = 0;
                for (int r = 0; r < rows.Length; r++)
                    foreach (var w in ui.State.walls)
                        if (WallRenderer.IsGate(w.kind) && w.kind != rows[r].Item2 && Mathf.Abs(w.from.y - RowY(r)) < 0.1f && Mathf.Abs(w.to.y - RowY(r)) < 0.1f)
                        { ui.Send(new UpgradeBuilding { id = w.id }, _ => { }); sent++; }
                Debug.Log($"parade {scene}: upgrade round {round + 1}: {sent} gate pieces upgraded");
                if (sent == 0) break;
                yield return new WaitForSeconds(4f);
            }
            int wrong = 0;
            for (int r = 0; r < rows.Length; r++)
            {
                float y = RowY(r);
                var kinds = new SortedDictionary<string, int>();
                foreach (var w in ui.State.walls)
                    if (Mathf.Abs(w.from.y - y) < 0.1f && Mathf.Abs(w.to.y - y) < 0.1f)
                    { kinds.TryGetValue(w.kind, out var n); kinds[w.kind] = n + 1; if (WallRenderer.IsGate(w.kind) && w.kind != rows[r].Item2) wrong++; }
                var line = new System.Text.StringBuilder();
                foreach (var kv in kinds) line.Append($"{kv.Key} x{kv.Value} ");
                Debug.Log($"parade {scene}: {rows[r].Item1} row pieces: {line}");
                if (rig != null)
                {
                    CameraRig.NoInput = true; rig.Locked = false; rig.Yaw = 0f;
                    for (int k = 0; k < widths.Length; k++)
                    {
                        float cx = hx - 14f + 14f * k + widths[k] * 0.5f;
                        rig.Jump(WorldKit.ToWorld(cx, y), 12f);
                        for (int f = 0; f < 20; f++) yield return null;
                        Photo(System.IO.Path.Combine(dir, $"{r + 1}-{rows[r].Item2}-{widths[k]}-wide.png"));
                        yield return new WaitForEndOfFrame(); yield return null;
                    }
                }
            }
            // design: each gate level at night too (the iron doors must read as a gate in the dark).
            // With no waves a night ends at once (23:24 and 00:00 runs: back to day before the pictures): one runner far off keeps it
            // going, and the game is held still the moment the phase turns.
            Spawn("runner", hx + 30f, hy + 30f, 1, 1f);
            var dayPhase = System.Convert.ToInt32(Cur.Phase);
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return WaitFor(() => Cur != null && System.Convert.ToInt32(Cur.Phase) != dayPhase, 5f);
            runner.SetSpeed(0);
            yield return new WaitForSeconds(2f);
            Debug.Log($"parade {scene}: night pictures in phase {Cur.Phase}");
            if (rig != null)
                for (int r = 0; r < rows.Length; r++)
                {
                    float y = RowY(r), cx = hx + 14f + 2f;   // the 4 wide gate
                    rig.Jump(WorldKit.ToWorld(cx, y), 12f);
                    for (int f = 0; f < 20; f++) yield return null;
                    Photo(System.IO.Path.Combine(dir, $"{r + 1}-{rows[r].Item2}-4-wide-night.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
            Check("each row's gates reach the row's gate level", wrong == 0, $"{wrong} gate pieces not at their row's level");
        }
    }
}
