using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // Reads the content files. In a build they come from Bridge/Resources/Content, a copy of the
    // repo's content/ folder made by the editor script ContentCopy before every build and on every
    // editor start. The copy is generated and not in git.
    public static class ContentSource
    {
        /// <summary>16 Nov: a content folder on disk (same layout as content/, maps included) read in place of the built-in content,
        /// for a test that replays a game played before a content change (his pre-merge games on sim-tests/fixtures/content-planks).
        /// Set it just before a run starts and clear it after; null is the built-in content.</summary>
        public static string Folder;

        public static Dictionary<string, string> LoadAll()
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
            // -enemycap N (14 Nov, the stress run: his winter night with the wave doubled): the desktop enemy cap raised for this launch only,
            // sim and screen alike (both read limits.json's maxEnemies). Never in a normal game.
            int at = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-enemycap");
            var args = System.Environment.GetCommandLineArgs();
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int cap) && cap > 0 && all.TryGetValue("limits", out var lim))
            {
                var j = Newtonsoft.Json.Linq.JObject.Parse(lim);
                if (j["desktop"] is Newtonsoft.Json.Linq.JObject d) { d["maxEnemies"] = cap; all["limits"] = j.ToString(Newtonsoft.Json.Formatting.None); }
                if (!capLogged) { capLogged = true; Debug.Log($"content: enemy cap {cap} for this launch (-enemycap)"); }
            }
            return all;
        }
        static bool capLogged;
    }
}
