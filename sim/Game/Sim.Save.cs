using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Hollowtide.Game
{
    // A saved run is its command log: the same seed and commands play out the same game, so nothing else is stored.
    public sealed partial class Sim
    {
        readonly List<(int tick, Command cmd)> played = new List<(int, Command)>();
        readonly StringBuilder savedLines = new StringBuilder();
        int savedCount;
        ulong startSeed;

        /// <summary>The run so far as text: the log's header, one line per command, and a last line with this tick and its hash. Store it whole, replacing the last one. Hand it back to Resume.</summary>
        public string SaveText()
        {
            if (savedLines.Length == 0) savedLines.Append(CommandLog.Header(startSeed, Path.GetFileName(Map.Key) + ".json", Content.MaxRing, tutorial != null)).Append('\n');
            for (; savedCount < played.Count; savedCount++) savedLines.Append(CommandLog.Line(played[savedCount].tick, played[savedCount].cmd)).Append('\n');
            return savedLines + CommandLog.End(TickCount, new string[0], Hash()) + "\n";
        }

        /// <summary>After Resume: the replay did not reach the saved hash, so the content or the sim changed since the save. The game still plays on from where it got.</summary>
        public bool ResumeDiffers { get; private set; }

        /// <summary>
        /// A new sim played from a save up to the tick it was made, or to its last command when the text is a plain run log. The seed, ring and tutorial come
        /// from the save; map must be the map it names (CommandLog.Read gives the name) and options the rest as first started. A cut last line is dropped.
        /// Throws ContentException when the text is no save of this map: start a new game then.
        /// </summary>
        public static Sim Resume(MapData map, ContentSet content, string saveText, SimOptions options = null)
        {
            int end = saveText == null ? -1 : saveText.LastIndexOf('\n');
            if (end < 0) throw new ContentException("the save is empty");
            var log = CommandLog.Read(saveText.Substring(0, end).Split('\n'));
            if (log.Problems.Count > 0) throw new ContentException("the save cannot be read: " + log.Problems[0]);
            if (Path.GetFileNameWithoutExtension(log.Map) != Path.GetFileName(map.Key)) throw new ContentException($"the save is of {log.Map}, not {map.Key}");
            var o = options ?? new SimOptions();
            var sim = Create(map, content, log.Seed, new SimOptions { MaxRing = log.Ring, Tutorial = log.Tutorial, Profile = o.Profile, IgnoreFog = o.IgnoreFog, FireCannotGoOut = o.FireCannotGoOut, StartLevel = o.StartLevel, CrowdSpacingScale = o.CrowdSpacingScale });
            foreach (var (tick, cmd) in log.Commands)
            {
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                sim.Apply(cmd);
            }
            while (sim.TickCount < log.EndTick && sim.Outcome == Outcome.Running) sim.Tick();
            sim.ResumeDiffers = log.Hash != null && log.Hash != sim.Hash().ToString("x16");
            return sim;
        }
    }
}
