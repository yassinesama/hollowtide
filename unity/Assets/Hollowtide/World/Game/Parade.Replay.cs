using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "replay" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_replay = Scene("replay", "maps/test-flat-arena", "-", "-", "300", p => p.ReplayScene());

        IEnumerator ReplayScene()
        {
            Check("save off", !SaveSlot.Enabled, $"save slot {(SaveSlot.Enabled ? "ON" : "off for this run")}");
            var games = ReplayStore.All();
            // -replaypick <record id> (parade.sh passes PARADE_REPLAY; 24 Nov, shift-audit's IL2CPP check): that record, else the first playable.
            var args = TestRun.Args;
            int ai = System.Array.IndexOf(args, "-replaypick");
            string wanted = ai >= 0 && ai + 1 < args.Length && args[ai + 1].Length > 0 ? args[ai + 1] : null;
            var pick = wanted != null ? games.Find(g => g.meta != null && g.meta.id == wanted) : games.Find(g => ReplayStore.NotPlayable(g.meta) == null);
            string whyNot = pick.meta != null ? ReplayStore.NotPlayable(pick.meta) : null;
            if (whyNot != null) pick = default;
            Check("replay found", pick.meta != null, $"{games.Count} recorded games, {(pick.meta != null ? "playing " + pick.meta.id : wanted != null ? wanted + (whyNot != null ? " not playable: " + whyNot : " not among them") : "none playable on sim " + ReplayStore.SimCommit)}");
            if (pick.meta == null) yield break;
            var m = pick.meta;
            bool started = false;
            ui.StartReplay(m.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            Check("replay start", ui.ReplayOn && Cur.Tick <= 1 && runner.MapName == m.map, $"on {runner.MapName} at tick {Cur?.Tick}, replay {(ui.ReplayOn ? "on" : "off")}");
            // Plays at 10 for 2 s: the clock moves fast.
            int t0 = Cur.Tick;
            ui.ReplayControl(new UiReplayCommand { play = true, speed = 10 });
            yield return new WaitForSeconds(2f);
            Check("replay plays", Cur.Tick - t0 > 200, $"ticks {t0} to {Cur.Tick} in 2 s at speed 10");
            // Forward to the middle, back to a quarter, then to the end: each lands on its tick.
            foreach (int target in new[] { m.ticks / 2, m.ticks / 4, m.ticks })
            {
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = target });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 60f);
                yield return null; yield return null;
                Check($"replay seek {target}", Mathf.Abs(Cur.Tick - target) <= 1, $"asked tick {target}, at {Cur.Tick}");
            }
            // The same game: the state at the end is the recorded one.
            string hash = null; bool asked = false;
            runner.Ask(() => runner.Sim is RealSim real ? real.StateHash() : "no sim", r => { hash = r as string; asked = true; });
            yield return WaitFor(() => asked, 5f);
            Check("replay exact", hash == m.hash, $"end tick {Cur.Tick} (recorded {m.ticks}), end hash {hash}, recorded {m.hash}, after jumps forward and back");
            bool left = false;
            ui.LeaveReplay(() => left = true);
            yield return WaitFor(() => left, 5f);
            Check("replay leave", !ui.ReplayOn && UiGameBridge.MenuUp, $"replay {(ui.ReplayOn ? "still on" : "off")}, menu {(UiGameBridge.MenuUp ? "up" : "down")}");
        }
    }
}
