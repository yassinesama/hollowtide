using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "film" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_film = Scene("film", "maps/test-flat-arena", "-", "-", "-", p => p.FilmScene());

        IEnumerator FilmScene()
        {
            Check("save off", !SaveSlot.Enabled, $"save slot {(SaveSlot.Enabled ? "ON" : "off for this run")}");
            var films = ReplayStore.Films();
            var pick = films.Find(f => ReplayStore.FilmNotPlayable(f) == null);
            Check("film found", pick != null, $"{films.Count} films, {(pick != null ? "playing " + pick.id : films.Count > 0 ? "none playable: " + ReplayStore.FilmNotPlayable(films[0]) : "none installed")}");
            if (pick == null) yield break;
            bool started = false;
            ui.StartReplay("film:" + pick.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            var rp = ui.Replay;
            Check("film start", ui.ReplayOn && runner.Sim is FilmSource && rp != null && rp.ticks > 0, $"on {runner.MapName}, {rp?.ticks} ticks, source {runner.Sim?.GetType().Name}");
            int t0 = Cur.Tick;
            ui.ReplayControl(new UiReplayCommand { play = true, speed = 10 });
            yield return new WaitForSeconds(2f);
            Check("film plays", Cur.Tick - t0 > 200, $"ticks {t0} to {Cur.Tick} in 2 s at speed 10");
            foreach (int target in new[] { rp.ticks / 2, rp.ticks / 4, rp.ticks - 1 })
            {
                float asked = Time.realtimeSinceStartup;
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = target });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 10f);
                yield return null; yield return null;
                // A film frame every few ticks: the shown tick is the frame at or before the one asked.
                Check($"film seek {target}", Cur.Tick <= target && target - Cur.Tick <= 8, $"asked tick {target}, at {Cur.Tick}, in {(Time.realtimeSinceStartup - asked) * 1000f:F0} ms");
            }
            int alive = 0; var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i]) alive++;
            Check("film drawn", Cur.BuildingCount > 0, $"{Cur.BuildingCount} buildings, {alive} enemies, hero at ({Cur.HeroX:F0}, {Cur.HeroY:F0}) at tick {Cur.Tick}");
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
            Check("film leave", !ui.ReplayOn && UiGameBridge.MenuUp, $"replay {(ui.ReplayOn ? "still on" : "off")}, menu {(UiGameBridge.MenuUp ? "up" : "down")}");
        }
    }
}
