#nullable enable
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// 27 Nov, FTT-353 (his yes on FTT-344: the web game takes its tuning numbers from one small file online, with no new build). The game
    /// starts on its built-in rows; a live rows file is laid over them only when it is whole and valid, all or nothing (LayLive). Where that
    /// file lives is content/live.json, read from the built-in content only (LiveAddress), so a live file never points the game elsewhere.
    ///
    /// The file, version 1: {"version": 1, "rules_tree": "&lt;SimBuild.RulesTree of its build&gt;", "content_commit", "content_tree", "made",
    /// "files": {"enemies": "&lt;whole text of enemies.json&gt;", ...}, "map_waves": {"maps/abbey": &lt;that map's own "waves" value&gt;, ...}, "map_nodes": {"maps/two-gates": &lt;its "nodeKinds"&gt;}}.
    /// </summary>
    public sealed partial class Catalog
    {
        /// <summary>The content file that holds the live file's address (content/live.json); never laid over by a live file.</summary>
        public const string LiveFile = "live";

        /// <summary>The version of the live file these rules read.</summary>
        public const int LiveVersion = 1;

        /// <summary>content/live.json "address": where the live rows file is; null when the file is missing, does not parse, or the address is empty (off).</summary>
        public string? LiveAddress { get; private set; }

        void ReadLive(IReadOnlyDictionary<string, string> files)
        {
            LiveAddress = null;
            if (!files.TryGetValue(LiveFile, out var text)) return;
            try { LiveAddress = JObject.Parse(text)["address"] is JValue v && v.Type == JTokenType.String && ((string)v!).Length > 0 ? (string)v! : null; }
            catch (Exception) { LiveAddress = null; }
        }

        /// <summary>
        /// Whether a live rows file may be laid over the built-in content, and the content to use. Null: accepted, files is the built-in
        /// content with the live file laid over it (a name under "files" replaces that file's whole text, a map under "map_waves" only that
        /// map's "waves"), stamp its stamps. Otherwise the refusal in plain words, files a copy of the built-in content, stamp empty. The merged
        /// content must load the way a new game does (every map it names and every map the menu offers, web and desktop), else it is refused
        /// with the loader's message. Never throws.
        /// </summary>
        public static string? LayLive(IReadOnlyDictionary<string, string> builtIn, string? liveText, string rulesTree, out Dictionary<string, string> files, out (string Commit, string Tree, string Made) stamp)
        {
            files = new Dictionary<string, string>(builtIn.Count);
            foreach (var kv in builtIn) files[kv.Key] = kv.Value;
            stamp = ("", "", "");
            string? refused;
            Dictionary<string, string>? merged = null;
            var named = new HashSet<string>();
            try { refused = Merge(builtIn, liveText, rulesTree, named, out merged) ?? LoadsLikeANewGame(merged!, named); }
            catch (Exception e) { refused = "the live file could not be read: " + e.Message; }
            if (refused != null) return refused;
            files = merged!;
            var j = AsWritten(liveText!);
            stamp = ((string?)j["content_commit"] ?? "", (string?)j["content_tree"] ?? "", (string?)j["made"] ?? "");
            return null;
        }

        /// <summary>The built-in content with the live file laid over it, or the reason it may not be; named gets the maps whose waves it lays.</summary>
        static string? Merge(IReadOnlyDictionary<string, string> builtIn, string? liveText, string rulesTree, HashSet<string> named, out Dictionary<string, string>? merged)
        {
            merged = null;
            if (string.IsNullOrEmpty(liveText)) return "no live file";
            JObject live;
            try { live = AsWritten(liveText); } catch (Exception e) { return "the live file does not parse: " + e.Message; }
            if (!(live["version"] is JValue ver) || ver.Type != JTokenType.Integer || (long)ver != LiveVersion) return $"the live file is not version {LiveVersion}";
            if ((string?)live["rules_tree"] != rulesTree) return $"the live file is for other rules ({(string?)live["rules_tree"] ?? "none"}, these are {rulesTree})";
            var m = new Dictionary<string, string>(builtIn.Count);
            foreach (var kv in builtIn) m[kv.Key] = kv.Value;
            if (live["files"] is JObject fs)
                foreach (var f in fs.Properties())
                {
                    if (f.Name == LiveFile) return $"the live file may not carry \"{LiveFile}\"";
                    if (!builtIn.ContainsKey(f.Name)) return $"the live file carries \"{f.Name}\", a file the game does not have";
                    if (!(f.Value is JValue fv) || fv.Type != JTokenType.String) return $"the live \"{f.Name}\" is not a file's text";
                    try { JToken.Parse((string)fv!); } catch (Exception e) { return $"the live \"{f.Name}\" does not parse: {e.Message}"; }
                    m[f.Name] = (string)fv!;
                }
            else if (live["files"] != null) return "the live file's \"files\" is not a list of files";
            foreach (var (key, field) in MapFields)
                if (LayMapField(live, key, field, builtIn, m, named) is string why) return why;
            merged = m;
            return null;
        }

        /// <summary>The parts of a map the live file may replace, each under its own key: a map's waves, and (1 Dec) its own node numbers
        /// ("nodeKinds": per kind, how fast it is cut and grows back on that map; his words: "tweak some numbers without triggering a rebuild").</summary>
        static readonly (string key, string field)[] MapFields = { ("map_waves", "waves"), ("map_nodes", "nodeKinds") };

        /// <summary>Under key, {"maps/&lt;name&gt;": value}: that map's field becomes value. Null, or why the file may not be laid.</summary>
        static string? LayMapField(JObject live, string key, string field, IReadOnlyDictionary<string, string> builtIn, Dictionary<string, string> m, HashSet<string> named)
        {
            if (live[key] == null) return null;
            if (!(live[key] is JObject all)) return $"the live file's \"{key}\" is not a list of maps";
            foreach (var w in all.Properties())
            {
                if (!w.Name.StartsWith(MapPrefix, StringComparison.Ordinal) || !builtIn.ContainsKey(w.Name)) return $"the live file carries {field} for \"{w.Name}\", a map the game does not have";
                var map = AsWritten(m[w.Name]);
                map[field] = w.Value.DeepClone();
                m[w.Name] = map.ToString(Newtonsoft.Json.Formatting.None);
                named.Add(w.Name.Substring(MapPrefix.Length));
            }
            return null;
        }

        /// <summary>A JSON object read with every string kept as written (a "made" stamp stays text, never a date written back another way).</summary>
        static JObject AsWritten(string text)
        {
            using var reader = new Newtonsoft.Json.JsonTextReader(new System.IO.StringReader(text)) { DateParseHandling = Newtonsoft.Json.DateParseHandling.None };
            var j = JObject.Load(reader);
            if (reader.Read()) throw new Newtonsoft.Json.JsonReaderException("more text after the end of the object");
            return j;
        }

        /// <summary>28 Nov (trial-design-file): the start menu offers this map, the one rule for it: the rules read the file (a waves design sheet
        /// beside the maps has no data) and the map does not hide itself ("menu": false). The new game loader and the content trial ask this.</summary>
        public static bool Offered(MapRow? row) => row?.Data != null && row.InMenu;

        /// <summary>FTT-426 (28 Nov, his blue screen at start: a build read newer content from his folder and could not start on it): any content
        /// loaded the way a new game loads it, the same loader as a live file's (its catalog, then a game on every map the menu offers, web and
        /// desktop). mustStart: map ids that must start even when the menu no longer offers them (a build's own menu maps, so a map his
        /// folder broke is refused, not dropped from the menu). Null when it loads, else the refusal in plain words. Never throws.</summary>
        public static string? LoadsLikeANewGame(Dictionary<string, string> content, IEnumerable<string>? mustStart = null)
        {
            try { return LoadsLikeANewGame(content, new HashSet<string>(mustStart ?? Array.Empty<string>())); }
            catch (Exception e) { return "the game cannot start on this content: " + e.GetType().Name + ": " + e.Message; }
        }

        /// <summary>The merged content loaded as a new game loads it: its catalog, then a game on every map the live file names or the menu offers, web and desktop. Null when all load, else the loader's refusal.</summary>
        static string? LoadsLikeANewGame(Dictionary<string, string> merged, HashSet<string> named)
        {
            try
            {
                var c = From(merged);
                var own = new Dictionary<string, string>();
                foreach (var name in ContentSet.FileNames) if (merged.TryGetValue(name, out var text)) own[name] = text;
                foreach (var id in c.MapIds)
                {
                    var row = c.Map(id);
                    if (!named.Contains(id) && !Offered(row)) continue;   // the menu offers only maps the rules accept
                    var key = MapPrefix + id;
                    foreach (var profile in new[] { "web", "desktop" })
                        Sim.Create(MapData.FromJson(merged[key], key), ContentSet.FromJson(own), 1, new SimOptions { Profile = profile });
                }
                return null;
            }
            catch (ContentException e) { return "the game refuses the live rows: " + e.Message; }
        }
    }
}
