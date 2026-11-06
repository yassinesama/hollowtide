using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Hollowtide.Game;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The one saved game: the sim's command log as text, replaced whole each time. On the Mac a file in
    // the app's persistent data folder, written beside and moved in, so a crash mid write keeps the old
    // save. On the web the browser's local storage (SaveSlot.jslib). Check runs never read or write it,
    // so a shot or a smoke test cannot touch the player's game. A save format that cannot be used any
    // more gets a new name here and in the jslib; the old one is dropped at launch. Saves named
    // save.txt were made before 2026-11-05 evening and name the wrong map. The first line of a save
    // is a stamp of the map file it was played on: a save of a changed map, or with no stamp, is
    // dropped with no question, and a new game starts.
    public static class SaveSlot
    {
        // What a save holds that a launch needs before the sim exists.
        public sealed class Found { public string Text, MapName; public ulong Seed; public int Ring; }

        // Off for check runs, and for launches that name their own map or replay.
        public static bool Enabled { get; private set; }
        // The resumed game came from older content or an older sim: still playable, the menu says so.
        public static bool ResumeDiffers;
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
        public static string Stamped(string mapHash, string saveText) => MapLine + mapHash + "\n" + saveText;

        // On the main thread, before the sim starts.
        public static void Init(bool enabled)
        {
            Enabled = enabled && !TestRun.Muted;
            path = Path.Combine(Application.persistentDataPath, "save-2.txt");
            if (!Enabled) return;
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            try { File.Delete(Path.Combine(Application.persistentDataPath, "save.txt")); }
            catch (Exception e) { Debug.LogWarning("save: old one not dropped: " + e.Message); }
#endif
        }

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
                text = text.Substring(cut + 1);
                var log = CommandLog.Read(text.Split('\n'));
                string map = "maps/" + Path.GetFileNameWithoutExtension(log.Map ?? "");
                if (log.Tutorial || log.Problems.Count > 0 || !content.ContainsKey(map)) { Debug.Log("save: not usable, starting new"); Clear(); return null; }
                if (MapHash(content[map]) != stamp) { Debug.Log("save: the map changed, starting new"); Clear(); return null; }
                return new Found { Text = text, MapName = map, Seed = log.Seed, Ring = log.Ring };
            }
            catch (Exception e) { Debug.LogWarning("save: not read, starting new: " + e.Message); Clear(); return null; }
        }

        // From the sim's thread on the Mac: a failed write never stops the game.
        public static void Write(string text)
        {
            if (!Enabled) return;
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                HollowtideSaveWrite(text);
#else
                string aside = path + ".new";
                File.WriteAllText(aside, text);
                if (File.Exists(path)) File.Delete(path);
                File.Move(aside, path);
#endif
            }
            catch (Exception e) { Debug.LogWarning("save: not written: " + e.Message); }
        }

        public static void Clear()
        {
            if (!Enabled) return;
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                HollowtideSaveClear();
#else
                if (File.Exists(path)) File.Delete(path);
#endif
            }
            catch (Exception e) { Debug.LogWarning("save: not cleared: " + e.Message); }
        }

        static string Read()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return HollowtideSaveRead();
#else
            return File.Exists(path) ? File.ReadAllText(path) : null;
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void HollowtideSaveWrite(string text);
        [DllImport("__Internal")] static extern string HollowtideSaveRead();
        [DllImport("__Internal")] static extern void HollowtideSaveClear();
#endif
    }
}
