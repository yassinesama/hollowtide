using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // Reads the content files. In a build they come from Bridge/Resources/Content, a copy of the
    // repo's content/ folder made by the editor script ContentCopy before every build and on every
    // editor start. The copy is generated and not in git.
    public static partial class ContentSource
    {
        /// <summary>16 Nov: a content folder on disk (same layout as content/, maps included) read in place of the built-in content,
        /// for a test that replays a game played before a content change (his pre-merge games on sim-tests/fixtures/content-planks).
        /// Set it just before a run starts and clear it after; null is the built-in content.</summary>
        public static string Folder;

        /// <summary>
        /// 19 Nov (audit E6): the ONE typed catalog of the content (sim/Game/Catalog.cs). Everything outside the rules asks it; nothing in
        /// the bridge or the drawing code parses a content file. Built from LoadAll at the first ask, and again each time the game makes
        /// its screens' catalog from a fresh load (Read), so it holds what this start read.
        /// </summary>
        public static Hollowtide.Game.Catalog Catalog => catalog ??= Hollowtide.Game.Catalog.From(LoadAll());
        static Hollowtide.Game.Catalog catalog;
        public static Hollowtide.Game.Catalog Read(IReadOnlyDictionary<string, string> content) => catalog = Hollowtide.Game.Catalog.From(content);

        /// <summary>One map's typed row ("maps/abbey"), read fresh from the content, as his map files are read again at every start;
        /// null when the content has no such map. A map the rules refuse gives a row with no name and no ring.</summary>
        public static Hollowtide.Game.MapRow Map(string key)
        {
            if (key == null || !LoadAll().TryGetValue(key, out var text)) return null;
            try { return Hollowtide.Game.MapRow.Of(Hollowtide.Game.MapData.FromJson(text, key)); }
            catch (System.Exception) { return new Hollowtide.Game.MapRow(); }
        }

        /// <summary>The content the game in progress runs on: the live rows laid when a game took them (ContentSource.Live.cs), else the built-in content.</summary>
        public static Dictionary<string, string> LoadAll() => inUse != null && (Folder == null || !System.IO.Directory.Exists(Folder)) ? new Dictionary<string, string>(inUse) : BuiltIn();

        /// <summary>The built-in content (his folder laid over it on his Mac), never the live rows.</summary>
        static Dictionary<string, string> BuiltIn()
        {
            var all = new Dictionary<string, string>();
            if (Folder != null && System.IO.Directory.Exists(Folder))
            {
                foreach (var f in System.IO.Directory.GetFiles(Folder, "*.json", System.IO.SearchOption.AllDirectories))
                {
                    var key = f.Substring(Folder.Length).TrimStart('/', '\\').Replace('\\', '/');
                    all[key.Substring(0, key.Length - ".json".Length)] = System.IO.File.ReadAllText(f);
                }
                Debug.Log($"content: {all.Count} files from {Folder}");
                return all;
            }
            var index = Resources.Load<TextAsset>("Content/index");
            if (index == null)
            {
                Debug.LogError("content index missing: run Hollowtide > Copy content, or build through the Makefile");
                return all;
            }
            foreach (var line in index.text.Split('\n'))
            {
                var key = line.Trim();
                if (key.Length == 0) continue;
                var t = Resources.Load<TextAsset>("Content/" + key);
                if (t != null) all[key] = t.text;
                else Debug.LogWarning("content file missing: " + key);
            }
            MapsFromRepo(all);
            // -enemycap N (14 Nov, the stress run: his winter night with the wave doubled): the desktop enemy cap raised for this launch only,
            // sim and screen alike (both read limits.json's maxEnemies). Never in a normal game.
            int at = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-enemycap");
            var args = System.Environment.GetCommandLineArgs();
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int cap) && cap > 0 && all.TryGetValue("limits", out var lim))
            {
                var capped = Hollowtide.Game.ContentText.WithEnemyCap(lim, cap);
                if (capped != null) all["limits"] = capped;
                if (!capLogged) { capLogged = true; Debug.Log($"content: enemy cap {cap} for this launch (-enemycap)"); }
            }
            return all;
        }
        static bool capLogged;

        static int trialKey;
        static string trialVerdict;
        static string TrialRefused(Dictionary<string, string> baked, Dictionary<string, string> withRepo)
        {
            int key = 17;
            foreach (var kv in withRepo) key = unchecked(key * 31 + kv.Key.GetHashCode() * 7 + kv.Value.Length * 13 + kv.Value.GetHashCode());
            if (key == trialKey && trialKey != 0) return trialVerdict;
            Pick(baked, withRepo, out trialVerdict);
            trialKey = key;
            if (trialVerdict != null) Debug.LogWarning($"content: the rules of this build could not load the content in your folder, the whole built content is kept: {trialVerdict}");
            return trialVerdict;
        }

        /// <summary>The repo's content/maps folder when this start read his maps from it (16 Nov), else null.</summary>
        public static string RepoMaps { get; private set; }
        /// <summary>16 Nov: the other content files came from his folder too (prices, levels, enemies...).</summary>
        public static bool RepoContent { get; private set; }
        /// <summary>Files in his folder that did not parse at this start: the built copy was kept. Shown in the corner.</summary>
        public static readonly List<string> BadFiles = new List<string>();

        // 16 Nov (Yassine edits the abbey's waves in a page; Save rewrites content/maps/abbey.json): on his Mac, an app built inside the repo
        // (unity/build/<kind>/Hollowtide.app) reads content/maps/*.json from the repo at every start, over the copies baked in at build,
        // so "change the counts, restart the game" needs no build. Not in test runs (-mute, -parade, -batchmode: those stay on the
        // built content), never *-design.json, and a shipped app has no repo beside it so it keeps its baked maps.
        static void MapsFromRepo(Dictionary<string, string> all)
        {
            RepoMaps = null;
            if (Application.isEditor || Application.platform == RuntimePlatform.WebGLPlayer) return;
            var args = System.Environment.GetCommandLineArgs();
            // -repomaps: a test run that checks this very path (abbeyfirst) reads them as his start would.
            if (System.Array.IndexOf(args, "-repomaps") < 0)
                foreach (var a in new[] { "-mute", "-parade", "-batchmode", "-slotcheck", "-botrun" }) if (System.Array.IndexOf(args, a) >= 0) return;
            string dir = null;
            // -repomaps <folder>: a test's own copy of content/maps (the replay loop check writes a changed wave there, never into the repo's).
            int ra = System.Array.IndexOf(args, "-repomaps");
            if (ra >= 0 && ra + 1 < args.Length && !args[ra + 1].StartsWith("-") && System.IO.Directory.Exists(args[ra + 1])) dir = System.IO.Path.GetFullPath(args[ra + 1]);
            for (var d = new System.IO.DirectoryInfo(Application.dataPath); dir == null && d != null; d = d.Parent)
            {
                var maps = System.IO.Path.Combine(d.FullName, "content", "maps");
                if (System.IO.Directory.Exists(maps) && System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "content", "buildings.json"))) { dir = maps; break; }
            }
            if (dir == null) return;
            BadFiles.Clear();
            var baked = new Dictionary<string, string>(all);
            // Read whole and parsed before it replaces the baked copy: a half saved or broken file keeps the built one, said in the log and
            // in the corner (BadFiles), never a game that stops at start.
            bool Take(string key, string file)
            {
                string text;
                try { text = System.IO.File.ReadAllText(file); Hollowtide.Game.ContentText.MustParse(text); }
                catch (System.Exception e)
                {
                    BadFiles.Add(System.IO.Path.GetFileName(file));
                    Debug.LogWarning($"content: {file} could not be read from your folder, the built one is kept: {e.Message}");
                    return false;
                }
                all[key] = text; return true;
            }
            int n = 0;
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.json", System.IO.SearchOption.AllDirectories))
            {
                if (f.EndsWith("-design.json")) continue;
                var key = "maps/" + f.Substring(dir.Length).TrimStart('/', '\\').Replace('\\', '/');
                key = key.Substring(0, key.Length - ".json".Length);
                if (Take(key, f)) n++;
            }
            // 16 Nov (design, the resource chapters: prices and levels changed with no build): every other content file too, buildings,
            // items, enemies, units, waves, tech, words..., from the folder beside maps/ (content/*.json), *-design.json left out.
            int m = 0;
            var contentDir = System.IO.Path.GetDirectoryName(dir);
            foreach (var f in System.IO.Directory.GetFiles(contentDir, "*.json", System.IO.SearchOption.TopDirectoryOnly))
            {
                if (f.EndsWith("-design.json")) continue;
                var key = System.IO.Path.GetFileNameWithoutExtension(f);
                if (Take(key, f)) m++;
            }
            // FTT-426 (28 Nov, his blue screen at start): each file parsed, yet the rules of this build could not load the set. Pick
            // (ContentSource.Trial.cs) loads it through the rules once; when they refuse it the whole baked set is kept, said in the
            // corner and the log. The verdict is kept while his files stay the same, since the content is read many times a start.
            if (TrialRefused(baked, all) is string refused)
            {
                all.Clear();
                foreach (var kv in baked) all[kv.Key] = kv.Value;
                BadFiles.Add("your content folder, this build's rules refuse it: " + (refused.Length > 140 ? refused.Substring(0, 140) + "..." : refused));
                return;
            }
            RepoMaps = dir;
            RepoContent = m > 0;
            Debug.Log($"content: read from your folder: {n} maps from {dir} and {m} other files from {contentDir} (over the ones baked in at build)" + (BadFiles.Count > 0 ? $"; kept the built copy of {string.Join(", ", BadFiles)}" : ""));
        }
    }
}
