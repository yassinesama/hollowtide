using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // Writes one plain line per thing worth knowing in a playtest: phase changes, placements, deaths
    // per phase, the Hearthfire's level and health, the bot's own lines, the run's end, and any error.
    public sealed class PlaytestLog
    {
        readonly SimRunner runner;
        readonly List<string> bot = new List<string>();
        int killedAtPhase;
        int killsThisPhase, lastPhase = -1, phaseDay, lastOutcome, framesThisPhase, peakEnemies;
        float frameSum, frameWorst, worstAtEnemies;

        public PlaytestLog(SimRunner runner)
        {
            this.runner = runner;
            Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) Debug.Log("playtest: ERROR " + msg); };
        }

        public void Step()
        {
            var s = runner.Cur;
            // Frame time and the enemy count, so a phase line says how heavy it was.
            float ms = Time.unscaledDeltaTime * 1000f;
            int alive = 0;
            for (int i = 0; i < s.Enemies.High; i++) if (s.Enemies.Alive[i]) alive++;
            framesThisPhase++; frameSum += ms;
            if (ms > frameWorst && framesThisPhase > 10) { frameWorst = ms; worstAtEnemies = alive; }
            peakEnemies = Mathf.Max(peakEnemies, alive);
            var names = runner.Sim.BuildingNames;
            foreach (var e in runner.Events)
            {
                if (e.Type == EventTypes.Died && e.Other == 1) killsThisPhase++;
                if (e.Type == EventTypes.BuildingPlaced) Debug.Log($"playtest: day {s.Day} placed {(e.Kind >= 0 && e.Kind < names.Count ? names[e.Kind] : "?")} at ({e.X:F0}, {e.Y:F0})");
                if (e.Type == EventTypes.BuildingDestroyed) Debug.Log($"playtest: day {s.Day} lost {(e.Kind >= 0 && e.Kind < names.Count ? names[e.Kind] : "?")} at ({e.X:F0}, {e.Y:F0})");
            }
            if (s.Phase != lastPhase)
            {
                int killedTotal = s.Stats.TryGetValue("enemiesKilled", out var kt) ? kt : 0;
                int producedTotal = s.Stats.TryGetValue("itemsProduced", out var pt) ? pt : 0;
                int lostTotal = s.Stats.TryGetValue("towersLost", out var lt) ? lt : 0;
                if (lastPhase >= 0) Debug.Log($"playtest: day {phaseDay} {PhaseName(lastPhase)} ended, {killedTotal - killedAtPhase} enemies killed ({killedTotal} in the run), {producedTotal} items produced, {lostTotal} buildings lost, peak {peakEnemies} enemies alive, frame {frameSum / Mathf.Max(1, framesThisPhase):F1} ms average, {frameWorst:F1} ms worst (with {worstAtEnemies} enemies), sim tick {runner.AvgTickMs:F2} ms");
                framesThisPhase = 0; frameSum = 0; frameWorst = 0; peakEnemies = 0;
                Debug.Log($"playtest: day {s.Day} {PhaseName(s.Phase)} starts, Hearthfire level {s.HearthLevel}, lit {s.HearthLit}, pile wood {Pile(s, "wood")}, arrows {Pile(s, "arrow")}, buildings {s.BuildingCount}, belts {s.BeltCount}");
                lastPhase = s.Phase;
                phaseDay = s.Day;
                killsThisPhase = 0;
                killedAtPhase = killedTotal;
            }
            if (runner.Sim is RealSim real) { bot.Clear(); real.DrainBotLog(bot); foreach (var line in bot) Debug.Log("playtest: bot " + line); }
            if (s.Outcome != lastOutcome) { lastOutcome = s.Outcome; Debug.Log($"playtest: RUN {(s.Outcome == 1 ? "WON" : "LOST")} on day {s.Day}"); }
        }

        int Pile(RenderSnapshot s, string item)
        {
            var n = runner.Sim.ItemNames;
            for (int i = 0; i < n.Count; i++) if (n[i] == item) return s.Pile[i];
            return 0;
        }

        static string PhaseName(int p) => p == 0 ? "day" : p == 1 ? "dusk" : "night";
    }
}
