#nullable enable
using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 27 Nov, FTT-343 (his words: "I play a full abbey game, the calculator does a prediction and sees how bad or good it did"; read by fight's
    /// content/economy_grade.py read_nights). make replay FILE=&lt;log&gt; NIGHTS=&lt;file&gt; (REPLAY_NIGHTS): the game's own night count (night
    /// trials) is turned on from tick 0, and again after every resync from his saved states (his game played with it off), and each night that
    /// ends (at dawn, or when the fire falls) writes one JSON line: the rules' NightResult as it is, field names the sim's own, with "map" and
    /// "tick" added and the two big lists (Survivors, NearFireAtFall) left out.
    /// The count changes no part of the game's hash. One rule differs while it is on: a fire that falls at night waits for a retry instead of
    /// ending the game, so on such a night the count is turned off again at once, which ends the game as his ended.
    /// </summary>
    static partial class Replay
    {
        sealed class NightsFile
        {
            readonly string path, map;
            public int Written;
            public NightsFile(string path, string map) { this.path = path; this.map = map; File.WriteAllText(path, ""); }

            /// <summary>The count on, from now (a new game, a game started from a state, a resync onto his).</summary>
            public void On(Sim sim) { var r = sim.Apply(new NightTrials(true)); if (!r.Ok) Console.WriteLine("NIGHTS: the night count refused: " + r.Reason); }

            /// <summary>After each tick: a night that ended writes its line; a lost one turns the count off, which ends the game.</summary>
            public void After(Sim sim, ReadOnlySpan<SimEvent> events)
            {
                foreach (var e in events)
                {
                    if (e.Type != (int)EventType.NightEnded || sim.State.NightResult == null) continue;
                    var line = JObject.FromObject(sim.State.NightResult);
                    line.Remove("Survivors"); line.Remove("NearFireAtFall");
                    line["map"] = map; line["tick"] = sim.TickCount;
                    File.AppendAllText(path, line.ToString(Newtonsoft.Json.Formatting.None) + "\n");
                    Written++;
                    if (e.Other == 1) sim.Apply(new NightTrials(false));
                }
            }
        }

        /// <summary>REPLAY_NIGHTS=file: the night lines go there; null when not asked.</summary>
        static NightsFile? NightsAsked(string map)
        {
            var path = Environment.GetEnvironmentVariable("REPLAY_NIGHTS");
            return string.IsNullOrEmpty(path) ? null : new NightsFile(path, Path.GetFileNameWithoutExtension(map));
        }
    }
}
