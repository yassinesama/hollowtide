using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Game;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The one saved game: the sim's command log as text, replaced whole each time, and the game state beside it. A file in
    // DataDir.Data on every platform, written beside and moved in, so a crash mid write keeps the old save. On the web that
    // folder is the browser's own database (IndexedDB): MainScene.Web turns on Unity's autoSyncPersistentDataPath, so each
    // file written there is copied into the database by itself (21 Nov; it was local storage before, text only, no state,
    // and Continue replayed the whole game). Check runs never read or write it,
    // so a shot or a smoke test cannot touch the player's game. A save format that cannot be used any
    // more gets a new name here and in the jslib; the old one is dropped at launch. Saves named
    // save.txt were made before 2026-11-05 evening and name the wrong map. The first line of a save
    // is a stamp of the map file it was played on: a save of a changed map, or with no stamp, is
    // dropped with no question, and a new game starts.
    public static class SaveSlot
    {
        // What a save holds that a launch needs before the sim exists.
        public sealed class Found { public string Text, MapName; public ulong Seed; public int Ring, Night, EndTick; public string Other; }   // Other: why it is from another version (null when it is this one's)

        // Off for check runs, and for launches that name their own map or replay.
        public static bool Enabled { get; private set; }
        // The resumed game came from older content or an older sim: still playable, the menu says so.
        public static bool ResumeDiffers;
        // The game running now was resumed from a save of another version (15 Nov): it writes its own save over the old one as any game does.
        public static bool ResumedOther;
        // While the start menu is up the run behind it is a paused stand-in: it never writes or clears the save.
        public static bool Held;
        static string path;
        const string MapLine = "#map ";

        // The same text gives the same stamp on every launch and every platform.
        public static string MapHash(string mapText)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in mapText) { hash ^= c; hash *= 1099511628211UL; }
            return hash.ToString("x16");
        }

        // A save as it goes on disk: the map's stamp, then the sim's text.
        // The night it was saved on rides on the stamp line ("#map <hash> night 3"), so the menu can name it
        // without replaying the run.
        public static string Stamped(string mapHash, string saveText, int night = 0) => MapLine + mapHash + (night > 0 ? " night " + night : "") + "\n" + saveText;

        // On the main thread, before the sim starts.
        public static void Init(bool enabled)
        {
            Enabled = enabled && !TestRun.Muted;
            path = Path.Combine(DataDir.Data, "save-2.txt");
            if (!Enabled) return;
            try { Directory.CreateDirectory(DataDir.Data); File.Delete(Path.Combine(DataDir.Data, "save.txt")); }
            catch (Exception e) { Debug.LogWarning("save: old one not dropped: " + e.Message); }
        }

        // -resumecheck only (14 Nov): the slot on a file of the check's own, never the player's save, written and read as a game's.
        public static void InitForCheck(string file) { path = file; Enabled = true; Held = false; }

        // The save, if there is one for a map in this content. An unreadable one is dropped: a new game.
        public static Found Load(IReadOnlyDictionary<string, string> content)
        {
            if (!Enabled) return null;
            try
            {
                string text = Read();
                if (string.IsNullOrEmpty(text)) return null;
                int cut = text.IndexOf('\n');
                if (cut < 0 || !text.StartsWith(MapLine, StringComparison.Ordinal)) { Debug.Log("save: no map stamp, starting new"); Clear(); return null; }
                string stamp = text.Substring(MapLine.Length, cut - MapLine.Length);
                int night = 0;
                int sp = stamp.IndexOf(' ');
                if (sp > 0) { var parts = stamp.Substring(sp + 1).Split(' '); if (parts.Length == 2 && parts[0] == "night") int.TryParse(parts[1], out night); stamp = stamp.Substring(0, sp); }
                text = text.Substring(cut + 1);
                var log = CommandLog.Read(text.Split('\n'));
                string map = "maps/" + Path.GetFileNameWithoutExtension(log.Map ?? "");
                // FTT-355: a save is read against its own numbers (the live rows kept beside it when it was made on them)
                var own = ContentSource.SaveContent(); string ownCommit = ContentSource.SaveContentCommit();
                if (log.Tutorial || log.Problems.Count > 0 || !own.ContainsKey(map)) { Debug.Log("save: not usable, starting new"); Clear(); return null; }
                // A save of another version (15 Nov, design: his live day 5 game would have been deleted by the build that moved to sim
                // bbbebb3): a changed map, or another sim or content commit. It is kept and offered when it has a saved state, which the
                // sim resumes under today's rules; Continue then loads that state only (never a replay on another sim), and when it does
                // not load the save is deleted at that moment with a line saying why. Without a state it is deleted now, as before
                // (14 Nov, Yassine: "just remove the old games once they don't match the version"). An editor run ("dev") keeps any.
                string other = null;
                if (MapHash(own[map]) != stamp) other = "the map changed";
                else if (SimBuild.Commit != "dev" && (log.SimCommit != SimBuild.Commit || log.ContentCommit != ownCommit))
                    other = $"made on sim {log.SimCommit ?? "none"} content {log.ContentCommit ?? "none"}, this app is sim {SimBuild.Commit} content {ownCommit}";
                if (other != null && !File.Exists(StatePath))
                {
                    Debug.Log($"save: {other}, and no saved state to resume it: deleted, no Continue");
                    Clear(); return null;
                }
                if (other != null) Debug.Log($"save: {other}: kept, Continue loads its saved state");
                return new Found { Text = text, MapName = map, Seed = log.Seed, Ring = log.Ring, Night = night, EndTick = log.EndTick, Other = other };
            }
            catch (Exception e) { Debug.LogWarning("save: not read, starting new: " + e.Message); Clear(); return null; }
        }

        // From the sim's thread on the Mac: a failed write never stops the game.
        public static void Write(string text)
        {
            if (!Enabled || Held) return;
            try
            {
                string aside = path + ".new";
                File.WriteAllText(aside, text);
                if (File.Exists(path)) File.Delete(path);
                File.Move(aside, path);
                DataDir.Flush();
                if (!firstWrite) { firstWrite = true; Debug.Log($"save: first write this launch, {text.Length} characters in {path}"); }
            }
            catch (Exception e) { Debug.LogWarning("save: not written: " + e.Message); }
        }
        static bool firstWrite;

        // The game state beside the text (sim f7ec370, SaveState): Continue loads it at once, then plays only the commands
        // after it. A few MB: fine in the browser's database (local storage held only 5 MB). The file starts with the run's seed, how many
        // commands of the log it already holds, and its tick, so a state of another run is never paired with this log.
        public sealed class State { public byte[] Bytes; public ulong Seed; public int Commands, Tick; }

        public static void WriteState(byte[] state, ulong seed, int commands, int tick)
        {
            if (!Enabled || Held || state == null) return;
            try
            {
                string aside = StatePath + ".new";
                using (var f = new BinaryWriter(File.Create(aside))) { f.Write(seed); f.Write(commands); f.Write(tick); f.Write(state.Length); f.Write(state); }
                if (File.Exists(StatePath)) File.Delete(StatePath);
                File.Move(aside, StatePath);
                DataDir.Flush();
            }
            catch (Exception e) { Debug.LogWarning("save: state not written: " + e.Message); }
        }

        public static State ReadState()
        {
            try
            {
                if (path == null || !File.Exists(StatePath)) return null;
                using (var f = new BinaryReader(File.OpenRead(StatePath)))
                {
                    var st = new State { Seed = f.ReadUInt64(), Commands = f.ReadInt32(), Tick = f.ReadInt32() };
                    int n = f.ReadInt32();
                    st.Bytes = f.ReadBytes(n);
                    return st.Bytes.Length == n ? st : null;
                }
            }
            catch (Exception e) { Debug.LogWarning("save: state not read: " + e.Message); return null; }
        }

        // A new run starts: the old run's state must not be paired with the new run's log.
        public static void ClearState()
        {
            if (!Enabled || Held) return;
            try { if (File.Exists(StatePath)) { File.Delete(StatePath); DataDir.Flush(); } }
            catch (Exception e) { Debug.LogWarning("save: state not cleared: " + e.Message); }
        }

        static string StatePath => path + ".state";
        /// <summary>FTT-355: the live rows a save was made on, kept beside it (ContentSource.Live.cs).</summary>
        public static string LivePath => (path ?? Path.Combine(DataDir.Data, "save-2.txt")) + ".live.json";

        public static void Clear()
        {
            if (!Enabled || Held) return;
            ClearState();
            ContentSource.DropSaved();   // FTT-355: its live rows go with it
            try
            {
                if (File.Exists(path)) { File.Delete(path); DataDir.Flush(); }
            }
            catch (Exception e) { Debug.LogWarning("save: not cleared: " + e.Message); }
        }

        static string Read() => File.Exists(path) ? File.ReadAllText(path) : null;
    }
}
