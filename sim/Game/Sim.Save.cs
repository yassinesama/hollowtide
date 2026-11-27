using System.Collections.Generic;
using System.IO;
using System.Text;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // A saved run is its command log: the same seed and commands play out the same game, so nothing else is stored.
    public sealed partial class Sim
    {
        /// <summary>14 Nov: the commands applied so far, one log line each (CommandLog.Line), as the save writes them: a state holds text, never command objects.</summary>
        [SaveAdded] readonly List<string> playedLines = new List<string>();
        /// <summary>The commands as objects, as states made before 14 Nov hold them: read from such a state, turned into playedLines on loading, never saved.</summary>
        [SaveRemoved] readonly List<(int tick, Command cmd)> played = new List<(int, Command)>();
        readonly StringBuilder savedLines = new StringBuilder();
        int savedCount;
        /// <summary>12 Nov: this game was begun before the belt rule (its log replays with the old joins up to its BeltRuleTwo line).</summary>
        bool beganUnderOldBelts;
        ulong startSeed;

        /// <summary>The run so far as text: the log's header, one line per command, and a last line with this tick and its hash. Store it whole, replacing the last one. Hand it back to Resume.</summary>
        public string SaveText()
        {
            if (savedLines.Length == 0) savedLines.Append(CommandLog.Header(startSeed, Path.GetFileName(Map.Key) + ".json", Content.MaxRing, tutorial != null, beganUnderOldBelts, tutGame, BeganRules)).Append('\n');
            for (; savedCount < playedLines.Count; savedCount++) savedLines.Append(playedLines[savedCount]).Append('\n');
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
            var o = (options ?? new SimOptions()).Clone();
            o.MaxRing = log.Ring;
            o.Tutorial = log.Tutorial;
            o.GuidedGame = log.GuidedGame;
            o.GuidedId = log.GuidedId; if (log.Rules > 0) o.Rules = log.Rules;   // FTT-371: what stands at load stands under the rules it was begun under
            var sim = Create(map, content, log.Seed, o);
            sim.World.LegacyBeltJoins = log.LegacyBelts;                    // 12 Nov: an old game replays with the joins it was built with...
            sim.beganUnderOldBelts = log.LegacyBelts;
            sim.World.Rules = sim.BeganRules = log.Rules;                    // 14 Nov: likewise the rules it was begun under...
            foreach (var (tick, cmd) in log.Commands)
            {
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                sim.Apply(cmd);
            }
            while (sim.TickCount < log.EndTick && sim.Outcome == Outcome.Running) sim.Tick();
            if (sim.World.LegacyBeltJoins) sim.Apply(new BeltRuleTwo());     // ...up to here: from this tick on, belt rule 2 (written into its log)
            if (sim.World.Rules < World.RulesNow) sim.Apply(new RulesUp());  // ...and today's from here
            sim.ResumeDiffers = log.Hash != null && log.Hash != sim.Hash().ToString("x16");
            return sim;
        }

        // ----- the game state itself (11 Nov 2026): Continue in an instant -----

        IEnumerable<object> SnapshotExternals() { yield return Content; yield return Map; }

        /// <summary>
        /// The whole game as it stands, as bytes: load it with ResumeState in well under a second, however long the run. Save it at dawn and on quit,
        /// one slot, and keep SaveText beside it: a state from an older build is refused, and the command log plays the run back instead (slowly).
        /// </summary>
        public byte[] SaveState() => SaveState(false);

        /// <summary>Tests only (13 Nov evening): the state as a build from before the [SaveAdded] fields saved it.</summary>
        internal byte[] SaveState(bool asBefore) => SaveStateAt(asBefore ? 0 : -1);

        /// <summary>Tests only (15 Nov): the state as a build of that save generation saved it (Snapshot.TopGeneration is this build; -1 too).</summary>
        internal byte[] SaveStateAt(int generation)
        {
            // As before 14 Nov (generation 0): the commands as objects (played), not as text.
            if (generation == 0) { played.Clear(); played.AddRange(CommandLog.Read(playedLines.ToArray()).Commands); }
            try
            {
                return Snapshot.Write(this, new Snapshot.Header
                {
                    Map = Path.GetFileName(Map.Key), Seed = startSeed, Ring = Content.MaxRing, Tutorial = tutorial != null, GuidedGame = tutGame, Tick = TickCount, Hash = Hash(),
                }, SnapshotExternals(), generation);
            }
            finally { played.Clear(); }
        }

        /// <summary>
        /// 13 Nov evening (the planner bot looks ahead with the real game): an independent copy of this game at this tick, its own state and
        /// world, sharing only the content and the map (read only). What happens in the copy never reaches this game. Throws when the copy does
        /// not hash the same.
        /// </summary>
        public Sim Copy()
        {
            var state = SaveState();
            var sim = new Sim(Map, Content, startSeed, options.Clone());
            Snapshot.ReadInto(state, sim, sim.SnapshotExternals());
            sim.WireWorld();
            if (sim.TickCount != TickCount || sim.Hash() != Hash()) throw new SnapshotRefused("the copy did not come out the same");
            return sim;
        }

        /// <summary>
        /// The game from SaveState's bytes, exactly as it was (same tick, same hash). map and content must be what the game was started with; options
        /// as first started (the ring and tutorial come from the save). Throws SnapshotRefused when this build cannot load it (an older build, other
        /// content, another map, damaged bytes): fall back to Resume with the command log.
        /// </summary>
        /// <summary>
        /// 19 Nov night (world, the start menu froze building a whole second game to learn a save was old): would ResumeState refuse this save
        /// for its content or map? Null: it matches; else the refusal text ResumeState would give. Builds the content and the map only, no world.
        /// A null answer is not a promise the load succeeds (the game's own shape is read only on load).
        /// </summary>
        public static string StateRefusal(MapData map, ContentSet content, byte[] state, SimOptions options = null)
        {
            try
            {
                if (state == null || state.Length == 0) return "old_save: the save is empty";
                var h = Snapshot.ReadHeader(state);
                if (h.Map != Path.GetFileName(map.Key)) return $"old_save: the save is of {h.Map}, not {map.Key}";
                var o = (options ?? new SimOptions()).Clone();
                o.MaxRing = h.Ring; o.Tutorial = h.Tutorial; o.GuidedGame = h.GuidedGame;
                int guidedRing = -1;
                if (o.Tutorial) { o.GuidedGame = TutorialPlan.Resolve(content.Tutorial, o.GuidedGame, o.GuidedId); o.GuidedId = null; guidedRing = TutorialPlan.RingOf(content.Tutorial, o.GuidedGame); }
                int ring = guidedRing >= 0 ? guidedRing : map.MaxRing;
                if (ring >= 0) o.MaxRing = ring;
                var gc = GameContent.Build(content, o.MaxRing, o.Profile);
                var m = PrepareMap(map, gc, o, out _, out _);
                return Snapshot.ContentRefusal(state, new object[] { gc, m });
            }
            catch (SnapshotRefused e) { return e.Message; }
        }

        public static Sim ResumeState(MapData map, ContentSet content, byte[] state, SimOptions options = null)
        {
            if (state == null || state.Length == 0) throw new SnapshotRefused("the save is empty");
            var h = Snapshot.ReadHeader(state);
            if (h.Map != Path.GetFileName(map.Key)) throw new SnapshotRefused($"the save is of {h.Map}, not {map.Key}");
            var o = (options ?? new SimOptions()).Clone();
            o.MaxRing = h.Ring;
            o.Tutorial = h.Tutorial;
            o.GuidedGame = h.GuidedGame;
            var sim = Create(map, content, h.Seed, o);
            var freshWaves = sim.Waves;
            List<object> savedRoots = null;
            if (o.SavedContent != null)
            {
                var so = o.Clone(); so.SavedContent = null; so.SavedMap = null;
                savedRoots = new List<object>(Create(o.SavedMap ?? map, o.SavedContent, h.Seed, so).SnapshotExternals());
            }
            Snapshot.ReadInto(state, sim, sim.SnapshotExternals(), savedRoots); if (sim.World.SizedForOtherItems() is string otherItems) throw new SnapshotRefused(otherItems);   // FTT-352: a longer item list is not in the content check
            // A state from before 14 Nov holds its commands as objects: as text from here on.
            foreach (var (tick, cmd) in sim.played) sim.playedLines.Add(CommandLog.Line(tick, cmd));
            sim.played.Clear();
            sim.WireWorld();                                                  // delegates are not saved: wire them as Create does
            if (sim.TickCount != h.Tick || sim.Hash() != h.Hash) throw new SnapshotRefused("the state did not come back the same");
            if (savedRoots != null) sim.World.KindsGained();                  // 19 Nov: content's bench, new enemy kinds get their roads
            // 18 Nov (content tuning nights against his saved base): the nights to come are the map's as it is now, not the schedule saved in
            // the state. A night already begun keeps what it has queued; the wave page's overrides are kept.
            if (!o.KeepSavedWaves) sim.Waves = freshWaves;
            // 14 Nov: a game begun under older rules (its log header says a lower level, or none) and saved before World.Rules existed:
            // the rules from here, written into its log as a resumed text save does, so the log plays back the same.
            if (sim.savedLines.Length > 0)
            {
                string text = sim.savedLines.ToString();
                int nl = text.IndexOf('\n');
                var head = CommandLog.Read(new[] { nl < 0 ? text : text.Substring(0, nl) });
                if (head.Rules < sim.BeganRules) { sim.BeganRules = sim.World.Rules = head.Rules; sim.Apply(new RulesUp()); }
            }
            // 15 Nov (his day 5 save, rules 9, resumed after levels 10 and 11): a state resumes under today's rules from here, as a text save does.
            if (sim.World.Rules < World.RulesNow) sim.Apply(new RulesUp());
            return sim;
        }
    }
}
