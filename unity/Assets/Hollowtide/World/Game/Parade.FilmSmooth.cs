using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "filmsmooth" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_filmsmooth = Scene("filmsmooth", "maps/test-flat-arena", "proof", "-", "-", p => p.FilmSmoothScene());

        // ---------- a film plays smoothly (22 Nov, replay-belts) ----------
        // He saw belt items going back and forth in the strong bot's film and monsters stuttering: a film keeps one frame in four
        // ticks and each was shown for four ticks. Plays a busy stretch of a film at 1 and 4 times speed and measures what is drawn,
        // frame by frame: a belt item never goes back along its belt (items paired with themselves in the frame before, one to
        // one, nearest first), no walking monster stands then jumps again and again (a stop in the crowd is real, a stutter
        // repeats), the frames come evenly and the film's own cost a tick stays small. Then four pictures across a second.
        IEnumerator FilmSmoothScene()
        {
            // parade limit: 150
            var films = ReplayStore.Films();
            var pick = films.Find(f => f.id == "strong-best-abbey-1" && ReplayStore.FilmNotPlayable(f) == null) ?? films.Find(f => ReplayStore.FilmNotPlayable(f) == null);
            Check("film found", pick != null, $"{films.Count} films, {(pick != null ? "playing " + pick.id : "none playable")}");
            if (pick == null) yield break;
            bool started = false;
            ui.StartReplay("film:" + pick.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            var rp = ui.Replay;
            Check("film start", ui.ReplayOn && runner.Sim is FilmSource && rp != null && rp.ticks > 0, $"{rp?.ticks} ticks");
            if (!(runner.Sim is FilmSource)) yield break;
            // Late in the game: full belts and a night's crowd walking in.
            ui.ReplayControl(new UiReplayCommand { play = false, seekTick = rp.ticks * 88 / 100 });
            yield return null;
            yield return WaitFor(() => !ui.Replay.seeking, 10f);
            yield return WaitFor(() => !UiGameBridge.WorldLoading, 30f);
            yield return new WaitForSecondsRealtime(1f);
            Check("belts busy", Cur.BeltItemCount >= 20, $"{Cur.BeltItemCount} belt items at tick {Cur.Tick}");
            // The camera over the thickest stretch of belt items.
            var at = WorldGame.Current.Rig.Focus;
            int most = -1;
            for (int i = 0; i < Cur.BeltItemCount; i += 3)
            {
                int near = 0;
                for (int j = 0; j < Cur.BeltItemCount; j++) if ((Cur.ItemX[j] - Cur.ItemX[i]) * (Cur.ItemX[j] - Cur.ItemX[i]) + (Cur.ItemY[j] - Cur.ItemY[i]) * (Cur.ItemY[j] - Cur.ItemY[i]) < 36f) near++;
                if (near > most) { most = near; at = WorldKit.ToWorld(Cur.ItemX[i], Cur.ItemY[i]); }
            }
            var rig = WorldGame.Current.Rig;
            rig.Locked = false; rig.Jump(at, 16f);
            foreach (int speed in new[] { 1, 4 })
            {
                ui.ReplayControl(new UiReplayCommand { play = true, speed = speed });
                yield return new WaitForSecondsRealtime(0.5f);
                var frames = new List<float>();
                var last = new List<(int kind, Vector2 at)>(); var now = new List<(int kind, Vector2 at, Vector2 dir)>();
                var pairs = new List<(float d, int i, int j)>();
                int moves = 0, back = 0; float worstBack = 0f;
                var walk = new Dictionary<long, (Vector2 at, List<float> steps)>();
                // The film's cost a tick over this window only: the runner's sums since the last frame (PerfLog empties them now and then).
                float fill = 0f; int fills = 0; float sumWas = runner.SumFillMs; int countWas = runner.FillsTimed;
                for (float t = 0f; t < 5f; t += Time.unscaledDeltaTime)
                {
                    FrameCap.Stir();
                    yield return null;
                    frames.Add(Time.unscaledDeltaTime * 1000f);
                    float sumNow = runner.SumFillMs; int countNow = runner.FillsTimed;
                    if (countNow >= countWas) { fill += sumNow - sumWas; fills += countNow - countWas; } else { fill += sumNow; fills += countNow; }
                    sumWas = sumNow; countWas = countNow;
                    var c = runner.Cur; var p = runner.Prev; float a = runner.Alpha;
                    // The belt items where the belt drawer puts them.
                    now.Clear();
                    for (int i = 0; i < c.BeltItemCount; i++)
                        now.Add((c.ItemKind[i], new Vector2(Mathf.Lerp(c.ItemPrevX[i], c.ItemX[i], a), Mathf.Lerp(c.ItemPrevY[i], c.ItemY[i], a)), new Vector2(c.ItemDirX[i], c.ItemDirY[i])));
                    // Paired with the last frame's, one to one, nearest first (last sorted by x, so a full base stays quick).
                    last.Sort((u, v) => u.at.x.CompareTo(v.at.x));
                    pairs.Clear();
                    for (int i = 0; i < now.Count; i++)
                    {
                        float x = now[i].at.x;
                        int lo = 0, hi = last.Count;
                        while (lo < hi) { int mid = (lo + hi) >> 1; if (last[mid].at.x < x - 0.35f) lo = mid + 1; else hi = mid; }
                        for (int j = lo; j < last.Count && last[j].at.x <= x + 0.35f; j++)
                        {
                            if (last[j].kind != now[i].kind) continue;
                            float d = (last[j].at - now[i].at).sqrMagnitude;
                            if (d < 0.35f * 0.35f) pairs.Add((d, i, j));
                        }
                    }
                    pairs.Sort((u, v) => u.d.CompareTo(v.d));
                    var usedNow = new bool[now.Count]; var usedLast = new bool[last.Count];
                    foreach (var (_, i, j) in pairs)
                    {
                        if (usedNow[i] || usedLast[j]) continue;
                        usedNow[i] = usedLast[j] = true;
                        moves++;
                        float along = Vector2.Dot(now[i].at - last[j].at, now[i].dir);
                        if (along < -0.03f) { back++; worstBack = Mathf.Max(worstBack, -along); }
                    }
                    last.Clear(); foreach (var it in now) last.Add((it.kind, it.at));
                    // Monsters where every drawer puts them (WorldKit.Between): the step each frame.
                    for (int s = 0; s < c.Enemies.High; s++)
                    {
                        if (!c.Enemies.Alive[s]) continue;
                        WorldKit.Between(p.Enemies, c.Enemies, s, a, out float x, out float y, out _);
                        long key = ((long)s << 32) | (uint)c.Enemies.Generation[s];
                        var here = new Vector2(x, y);
                        if (walk.TryGetValue(key, out var w)) { w.steps.Add((here - w.at).magnitude); walk[key] = (here, w.steps); }
                        else walk[key] = (here, new List<float>());
                    }
                }
                // A walker moved on average over the window. A stutter: it stands (under a quarter of its average step) then jumps
                // (over 1.8 times it); a walker that does that three times or more in the window stutters.
                int walkers = 0, stutterers = 0;
                foreach (var w in walk.Values)
                {
                    if (w.steps.Count < 30) continue;
                    float usual = 0f; foreach (var st in w.steps) usual += st; usual /= w.steps.Count;
                    if (usual < 0.004f) continue;
                    walkers++;
                    int events = 0;
                    for (int k = 0; k < w.steps.Count; k++)
                    {
                        if (w.steps[k] >= usual * 0.25f) continue;
                        int m = k + 1; while (m < w.steps.Count && w.steps[m] < usual * 0.25f) m++;
                        if (m < w.steps.Count && w.steps[m] > usual * 1.8f) events++;
                        k = m;
                    }
                    if (events >= 3) stutterers++;
                }
                var fs = new List<float>(frames); fs.Sort();
                float median = fs[fs.Count / 2], worst = fs[fs.Count - 1];
                int hitches = 0; foreach (var f in frames) if (f > median * 2f && f > 25f) hitches++;
                float fillMs = fills > 0 ? fill / fills : 0f;
                Check($"belt items never go back at {speed}x", moves > 200 && back == 0, $"{moves} item moves over {frames.Count} frames, {back} backward (worst {worstBack:0.000} m)");
                Check($"monsters walk without stutter at {speed}x", walkers >= 3 && stutterers == 0, $"{walkers} walking monsters, {stutterers} standing then jumping three times or more");
                Check($"frames even at {speed}x", hitches <= Mathf.Max(2, frames.Count / 30) && worst < 150f, $"{frames.Count} frames, median {median:0.0} ms, worst {worst:0} ms, {hitches} over twice the median");
                Check($"film cost a tick at {speed}x", fillMs < 8f, $"film fill {fillMs:0.00} ms a tick (16.6 before this pass)");
            }
            // Four pictures across a second at normal speed (taken after the timing, so a picture's own cost is not in it).
            ui.ReplayControl(new UiReplayCommand { play = true, speed = 1 });
            string dir = ShotDir("filmsmooth");
            for (int k = 0; k < 4; k++)
            {
                FrameCap.Stir();
                yield return new WaitForSecondsRealtime(0.25f);
                Photo(System.IO.Path.Combine(dir, $"belts-{k}.png"));
                yield return new WaitForEndOfFrame();
            }
            ui.ReplayControl(new UiReplayCommand { play = false });
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }
    }
}
