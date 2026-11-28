using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "filmshape" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_filmshape = Scene("filmshape", "maps/test-flat-arena", "-", "-", "-", p => p.FilmShapeScene());

        // ---------- the film's new shape (23 Nov, f179fa3f: every card's numbers in the picture) ----------
        // Round 72's two films (the full game, the towers alone) open and play past night 1; an older film (round 60) is refused
        // with its plain line at once, never a hang.
        IEnumerator FilmShapeScene()
        {
            // parade limit: 180
            var films = ReplayStore.Films();
            foreach (var file in new[] { "brain-round-72-full-game-all-nights-normal-waves-abbey-1.film", "brain-round-72-towers-alone-all-nights-normal-waves-abbey-1.film" })
            {
                var f = films.Find(x => System.IO.Path.GetFileName(x.path) == file);
                string why = f != null ? ReplayStore.FilmNotPlayable(f) : "not in the films folder";
                Check($"{file} playable", f != null && why == null, f != null ? $"{f.id}: {why ?? "playable"}, {f.ticks} ticks, last night {f.lastNight}" : why);
                if (f == null || why != null) continue;
                bool started = false;
                ui.StartReplay("film:" + f.id, () => started = true);
                yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 30f);
                var rp = ui.Replay;
                Check($"{file} opens", ui.ReplayOn && runner.Sim is FilmSource && rp != null && rp.ticks > 0, $"on {runner.MapName}, {rp?.ticks} ticks, source {runner.Sim?.GetType().Name}");
                if (!(runner.Sim is FilmSource) || rp == null) continue;
                // Past night 1: the first tick of day 2 or later, found by jumps (a jump lands on the film's frame at or before it).
                int day2 = -1;
                for (int step = 1; step <= 20 && day2 < 0; step++)
                {
                    ui.ReplayControl(new UiReplayCommand { play = false, seekTick = rp.ticks * step / 20 });
                    yield return null;
                    yield return WaitFor(() => !ui.Replay.seeking, 10f);
                    yield return null; yield return null;
                    if (Cur.Day >= 2) day2 = Cur.Tick;
                }
                int t0 = Cur.Tick;
                ui.ReplayControl(new UiReplayCommand { play = true, speed = 10 });
                yield return new WaitForSecondsRealtime(2f);
                ui.ReplayControl(new UiReplayCommand { play = false });
                Check($"{file} plays past night 1", day2 >= 0 && Cur.Tick - t0 > 200 && Cur.Day >= 2, $"day {Cur.Day} from tick {day2}, played {t0} to {Cur.Tick} in 2 s at 10x, {Cur.BuildingCount} buildings");
                Photo(System.IO.Path.Combine(ShotDir("filmshape"), file.Replace(".film", ".png")));
                yield return new WaitForEndOfFrame();
                bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
            }
            // An older film: refused in the list with its plain line, and asked to play it answers at once with nothing played.
            var old = films.Find(x => System.IO.Path.GetFileName(x.path).StartsWith("brain-round-60")) ?? films.Find(x => ReplayStore.FilmNotPlayable(x) == Hollowtide.UI.ReplayPlan.OlderFilm);
            if (old == null) { Check("an older film to refuse", false, $"no round 60 film among {films.Count}"); yield break; }
            string oldWhy = ReplayStore.FilmNotPlayable(old);
            bool answered = false; float asked = Time.realtimeSinceStartup;
            ui.StartReplay("film:" + old.id, () => answered = true);
            yield return WaitFor(() => answered, 10f);
            float took = Time.realtimeSinceStartup - asked;
            yield return null;
            Check("an older film is refused with its plain line, no hang", oldWhy == Hollowtide.UI.ReplayPlan.OlderFilm && answered && !ui.ReplayOn && took < 3f,
                $"{old.id}: \"{oldWhy ?? "playable"}\", answered {(answered ? $"in {took:0.00} s" : "never")}, film {(ui.ReplayOn ? "PLAYING" : "not played")}");
        }
    }
}
