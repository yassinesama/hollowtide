using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "play" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_play = Scene("play", "maps/test-flat-arena", "-", "-", "-", p => p.PlayFromMenu());

        IEnumerator PlayFromMenu()
        {
            // A check run never touches his saved game (SaveSlot is off for -mute and -map launches); said, not assumed.
            Check("save off", !SaveSlot.Enabled, $"save slot {(SaveSlot.Enabled ? "ON: this run could clear his game" : "off for this run")}");
            if (SaveSlot.Enabled) yield break;
            bool started = false;
            ui.StartGame("play", () => started = true);
            yield return WaitFor(() => started, 15f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.Tick > 0, 15f);
            string want = GameMaps.Play;   // "maps/mountain-hold", as RestartOnMap writes it
            Check("play start", started && runner.MapName == want && !UiGameBridge.MenuUp && Cur != null && !Cur.TutActive,
                $"menu \"play\" gave map {runner.MapName} (wants {want}), menu {(UiGameBridge.MenuUp ? "still up" : "down")}, guided {(Cur != null && Cur.TutActive ? "on" : "off")}");
            // A few seconds of the real game on the real map: the hero drawn, the clock running, nothing thrown.
            int t0 = Cur.Tick;
            yield return new WaitForSeconds(4f);
            Check("play runs", Cur.Tick > t0 && WorldGame.Current.Hero != null && WorldGame.Current.Hero.Model != null, $"ticks {t0} to {Cur.Tick}, hero {(WorldGame.Current.Hero?.Model != null ? "drawn" : "missing")}");
        }
    }
}
