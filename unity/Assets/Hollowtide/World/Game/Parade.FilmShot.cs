using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "filmshot" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_filmshot = Scene("filmshot", "maps/test-flat-arena", "proof", "-", "-", p => p.FilmShotScene());

        // ---------- a film's monster pictured from four sides at a chosen moment (22 Nov, card enemy-stuck) ----------
        // His shot of the strong bot's abbey film at 49:08: rams held below the gate behind a line of archers. The rules changed (rules 97),
        // so the same seed played again is a new film, and the two are compared by picture. -filmshot <film id>:<when>:<kind words>
        // (parade.sh passes PARADE_FILMSHOT): when is t<tick> for one moment, all for the whole film, or n<night> to look through that night every 20 s and take
        // the moment its monster of that kind stands nearest the fire. The films come from the run's data folder, so a film made for
        // the check is read from a folder of its own (PARADE_DATADIR), never his Replays.
        IEnumerator FilmShotScene()
        {
            // parade limit: 240
            var args = TestRun.Args;
            int ai = System.Array.IndexOf(args, "-filmshot");
            var spec = (ai >= 0 && ai + 1 < args.Length ? args[ai + 1] : "strong-best-abbey-1:t58960:ram").Split(':');
            string id = spec[0], when = spec.Length > 1 ? spec[1] : "t0", words = spec.Length > 2 ? spec[2] : "ram";
            var films = ReplayStore.Films();
            var pick = films.Find(f => f.id == id && ReplayStore.FilmNotPlayable(f) == null);
            Check("film found", pick != null, $"{films.Count} films in {ReplayStore.FilmsRoot}, {(pick != null ? "playing " + pick.id + " (" + pick.why + ")" : "no playable " + id)}");
            if (pick == null) yield break;
            bool started = false;
            ui.StartReplay("film:" + pick.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            if (!(runner.Sim is FilmSource)) { Check("film start", false, $"source {runner.Sim?.GetType().Name}"); yield break; }
            var rp = ui.Replay;
            int from, to;
            if (when.StartsWith("n") && int.TryParse(when.Substring(1), out int night))
            {
                int Dusk(int n) { foreach (var m in pick.marks) if (m.kind == "dusk" && m.label.EndsWith("night " + n)) return m.tick; return -1; }
                from = Dusk(night); to = Dusk(night + 1); if (to < 0) to = rp.ticks - 1;
                Check("night found", from >= 0, $"night {night}: ticks {from} to {to}");
                if (from < 0) yield break;
            }
            else if (when == "all") { from = 0; to = rp.ticks - 1; }
            else { int.TryParse(when.TrimStart('t'), out from); from = Mathf.Clamp(from, 0, rp.ticks - 1); to = from; }
            var names = runner.Sim.EnemyNames;
            int bestTick = -1, bestSlot = -1; float bestD = float.MaxValue; int seen = 0;
            for (int tick = from; ; tick = System.Math.Min(to, tick + 400))
            {
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = tick });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 10f);
                yield return null; yield return null;
                var e = Cur.Enemies;
                for (int i = 0; i < e.High; i++)
                {
                    if (!e.Alive[i] || e.Kind[i] < 0 || e.Kind[i] >= names.Count || !names[e.Kind[i]].Contains(words)) continue;
                    seen++;
                    float d = Mathf.Sqrt((e.X[i] - Cur.HearthX) * (e.X[i] - Cur.HearthX) + (e.Y[i] - Cur.HearthY) * (e.Y[i] - Cur.HearthY));
                    if (d < bestD) { bestD = d; bestTick = Cur.Tick; bestSlot = i; }
                }
                if (tick >= to) break;
            }
            Check($"{words} found", bestSlot >= 0, bestSlot < 0 ? $"no living {words} between ticks {from} and {to}" : $"{seen} sightings; nearest the fire at tick {bestTick} ({bestTick / 20 / 60}:{bestTick / 20 % 60:00} into the film), {bestD:0.0} tiles from it");
            if (bestSlot < 0) yield break;
            ui.ReplayControl(new UiReplayCommand { play = false, seekTick = bestTick });
            yield return null;
            yield return WaitFor(() => !ui.Replay.seeking, 10f);
            yield return WaitFor(() => !UiGameBridge.WorldLoading, 30f);
            yield return new WaitForSecondsRealtime(1f);
            var en = Cur.Enemies;
            if (!en.Alive[bestSlot]) { Check($"{words} still there", false, $"slot {bestSlot} not alive at tick {Cur.Tick}"); yield break; }
            Debug.Log($"parade filmshot {words}: {names[en.Kind[bestSlot]]} slot {bestSlot} at ({en.X[bestSlot]:0.0}, {en.Y[bestSlot]:0.0}), fire at ({Cur.HearthX:0.0}, {Cur.HearthY:0.0}), state {en.State[bestSlot]}, target {en.Target[bestSlot]}, life {en.Hp01[bestSlot] * 100f:0}%, tick {Cur.Tick}");
            string dir = System.IO.Path.Combine(ShotDir("filmshot"), pick.id);
            System.IO.Directory.CreateDirectory(dir);
            var where = WorldKit.ToWorld(en.X[bestSlot], en.Y[bestSlot], 1f);
            // First the film as he sees it in the Replays menu (top strip, film bar), the camera over the moment.
            var rig = WorldGame.Current.Rig;
            rig.Locked = false; rig.Jump(where, 22f);
            FrameCap.Stir();
            yield return new WaitForSecondsRealtime(0.5f);
            Photo(System.IO.Path.Combine(dir, "screen.png"));
            yield return new WaitForEndOfFrame();
            FrameCap.Stir();
            yield return PhotoAround(dir, words, where, 14f);
            // A picture is written at the end of its frame: wait for the last one to land before counting.
            yield return WaitFor(() => System.IO.Directory.GetFiles(dir, words + "-*.png").Length >= 4, 5f);
            Check("pictures", System.IO.Directory.GetFiles(dir, words + "-*.png").Length >= 4, $"four sides and the screen in {dir}");
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }
    }
}
