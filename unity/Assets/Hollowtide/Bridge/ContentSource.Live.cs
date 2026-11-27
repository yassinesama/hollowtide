using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 27 Nov, FTT-355 (his yes on FTT-344: change the numbers with no new build, never blocking the start). The game's numbers can come from
    /// one small file online, laid over the built-in content by the rules (Catalog.LayLive, all or nothing). This is the same door as his
    /// folder (MapsFromRepo): a fetched text instead of a folder.
    ///
    /// FETCH: at boot (FetchAtBoot, after the first scene loads), on the web build from the built-in content's live address (content/live.json), or on any build
    /// started with -liverows &lt;file path or address&gt;. Never waited for. On his Mac without the flag it stays off: his folder wins.
    /// TAKE: a NEW game (StartGame) takes the text if it has arrived and the rules accept it; that content is then what LoadAll gives for the
    /// whole game, so a file arriving mid game changes nothing. The accepted text is kept beside the save (SaveSlot.LivePath).
    /// CONTINUE: the save's own kept text, laid again (SaveContent); none or refused there: the built-in content, as for any older save.
    /// REPLAYS: the built-in content always (ForReplay).
    /// STAMP: InUseCommit and InUseTree are the one answer to "which numbers this game runs on"; BuildStamp, the run log, saves, records and
    /// the error inbox read them.
    /// Log lines: "content: live rows in use: &lt;commit&gt;, made &lt;when&gt;", "content: live rows refused: &lt;why&gt;", "content: live rows
    /// not arrived, built-in numbers".
    /// </summary>
    public static partial class ContentSource
    {
        /// <summary>The fetched live text, null until it arrives (or when off). Written by the fetch's callback on the main thread.</summary>
        static string liveText;
        /// <summary>Whether this start asked for a live file at all (web with an address, or -liverows).</summary>
        public static bool LiveAsked { get; private set; }
        /// <summary>The content the game in progress runs on when it is not the built-in one (live rows laid), else null.</summary>
        static Dictionary<string, string> inUse;
        /// <summary>The stamps of the live file in use, null when the game runs on the built-in numbers.</summary>
        public static (string Commit, string Tree, string Made)? LiveStamp { get; private set; }

        /// <summary>The content commit the game in progress runs on: the live file's when live rows are in use, else this build's.</summary>
        public static string InUseCommit => LiveStamp?.Commit ?? Hollowtide.Game.SimBuild.ContentCommit;
        /// <summary>The content tree the game in progress runs on (the same choice).</summary>
        public static string InUseTree => LiveStamp?.Tree ?? Hollowtide.Game.SimBuild.ContentTree;

        /// <summary>The live text kept beside the save: the save's own numbers for Continue.</summary>
        static string SavedLivePath => SaveSlot.LivePath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FetchAtBoot() { if (!Application.isEditor || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-liverows") >= 0) Fetch(); }

        /// <summary>At boot: asks for the live file, never waits. Off on his Mac (his folder wins) unless -liverows is given.</summary>
        public static void Fetch()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-liverows");
            string from = at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : null;
            if (from == null && Application.platform == RuntimePlatform.WebGLPlayer) from = Catalog.LiveAddress;
            if (string.IsNullOrEmpty(from)) return;
            LiveAsked = true;
            if (!from.Contains("://"))
            {
                try { liveText = File.ReadAllText(Path.GetFullPath(from)); Debug.Log($"content: live rows read from {from}"); }
                catch (System.Exception e) { Debug.LogWarning($"content: live rows not read from {from}: {e.Message}"); }
                return;
            }
            // never a cached copy: a fresh address each time. No request header of our own: in a browser any custom header makes it ask the
            // site first (a CORS pre-check, OPTIONS), and Cloudflare Pages answers that with 405, so the browser refuses the fetch (shift-audit,
            // web check of 0cdc1964). The file is served no-cache already. Guarded by the bots test "live rows fetch sends no header".
            string url = from + (from.Contains("?") ? "&" : "?") + "t=" + System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var req = UnityEngine.Networking.UnityWebRequest.Get(url);
            req.SendWebRequest().completed += _ =>
            {
                if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success) { liveText = req.downloadHandler.text; Debug.Log($"content: live rows fetched from {from}"); }
                else Debug.LogWarning($"content: live rows not fetched from {from}: {req.error}");
                req.Dispose();
            };
        }

        /// <summary>Whether the live text has arrived (read or fetched).</summary>
        public static bool LiveArrived => liveText != null;
        /// <summary>Proof scene liverows only: another live text arrives (as a second fetch would), for the next new game.</summary>
        public static void GiveLiveText(string text) { liveText = text; LiveAsked = true; }

        /// <summary>A new game starts: the live rows if they arrived and the rules accept them, else the built-in numbers; kept beside the save.</summary>
        public static void ForNewGame(bool saved)
        {
            Use(null, null);
            if (!LiveAsked) { if (saved) DropSaved(); return; }
            if (liveText == null) { Debug.Log("content: live rows not arrived, built-in numbers"); if (saved) DropSaved(); return; }
            if (Lay(liveText) && saved && SaveSlot.Enabled)
            {
                try { Directory.CreateDirectory(DataDir.Data); File.WriteAllText(SavedLivePath, liveText); }
                catch (System.Exception e) { Debug.LogWarning("content: the live rows were not kept beside the save: " + e.Message); }
            }
            else if (saved) DropSaved();
        }

        /// <summary>Continue: the numbers the save was made with (its kept live text, laid again), else the built-in numbers.</summary>
        public static void ForContinue()
        {
            var files = SavedLaid(out var stamp, out var refused);
            Use(files, files == null ? null : stamp);
            if (files != null) Debug.Log($"content: live rows in use: {stamp.Commit}, made {stamp.Made} (the save's own)");
            else if (refused != null) Debug.Log("content: live rows refused: " + refused + " (the save's own)");
        }

        /// <summary>A replay: the built-in numbers always.</summary>
        public static void ForReplay() => Use(null, null);

        /// <summary>The content a save is read and resumed with (the menu's check and Continue): the save's own numbers. Changes nothing.</summary>
        public static Dictionary<string, string> SaveContent() => SavedLaid(out _, out _) ?? BuiltIn();

        /// <summary>The content commit a save's numbers are: its kept live file's when that lays, else this build's.</summary>
        public static string SaveContentCommit() => SavedLaid(out var stamp, out _) != null ? stamp.Commit : Hollowtide.Game.SimBuild.ContentCommit;

        /// <summary>The save's kept live text laid over the built-in content, or null (none kept, unreadable, or refused: refused says why).</summary>
        static Dictionary<string, string> SavedLaid(out (string Commit, string Tree, string Made) stamp, out string refused)
        {
            stamp = ("", "", ""); refused = null;
            string kept;
            try { if (!File.Exists(SavedLivePath)) return null; kept = File.ReadAllText(SavedLivePath); }
            catch (System.Exception e) { refused = "the save's live rows could not be read: " + e.Message; return null; }
            refused = Hollowtide.Game.Catalog.LayLive(BuiltIn(), kept, Hollowtide.Game.SimBuild.RulesTree, out var files, out stamp);
            return refused == null ? files : null;
        }

        static bool Lay(string text)
        {
            var refused = Hollowtide.Game.Catalog.LayLive(BuiltIn(), text, Hollowtide.Game.SimBuild.RulesTree, out var files, out var stamp);
            if (refused != null) { Debug.Log("content: live rows refused: " + refused); return false; }
            Use(files, stamp);
            Debug.Log($"content: live rows in use: {stamp.Commit}, made {stamp.Made}");
            return true;
        }
        static void Use(Dictionary<string, string> files, (string, string, string)? stamp)
        {
            inUse = files; LiveStamp = stamp; catalog = null;   // the catalog is read again from what is in use
        }
        internal static void DropSaved()
        {
            try { if (File.Exists(SavedLivePath)) File.Delete(SavedLivePath); }
            catch (System.Exception e) { Debug.LogWarning("content: the old save's live rows were not dropped: " + e.Message); }
        }
    }
}
