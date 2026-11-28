using System;
using System.Collections.Generic;
using Hollowtide.Game;

namespace Hollowtide.Bridge
{
    // FTT-426 (28 Nov, his blue screen at start): the 27 Nov build read the newer content from the repo folder and threw at boot. Each file
    // parsed, so the per file check let them all in; the rules could not build a game from the set. The ONE place that decides: the content
    // with his files laid over the baked set is loaded through the rules once (the tables, the catalog, every map) before the game takes
    // it; when anything throws, the whole baked set is kept and the reason is given. No Unity in it, so make ui-check runs it.
    public static partial class ContentSource
    {
        /// <summary>The set to run on: withRepo when the rules take it whole, else baked. reason is null when withRepo was taken,
        /// else what the rules said.</summary>
        public static Dictionary<string, string> Pick(Dictionary<string, string> baked, Dictionary<string, string> withRepo, out string reason)
        {
            reason = Refused(withRepo);
            return reason == null ? withRepo : baked;
        }

        /// <summary>Null when the rules build a game from this content (tables, catalog, maps), else the first error in plain words.</summary>
        public static string Refused(IReadOnlyDictionary<string, string> all)
        {
            string at = "the tables";
            try
            {
                var files = new Dictionary<string, string>();
                foreach (var name in ContentSet.FileNames) if (all.TryGetValue(name, out var t)) files[name] = t;
                GameContent.Build(ContentSet.FromJson(files), 3, "desktop");
                at = "the catalog";
                Catalog.From(all);
                foreach (var kv in all)
                {
                    if (!kv.Key.StartsWith("maps/", StringComparison.Ordinal)) continue;
                    at = kv.Key;
                    MapData.FromJson(kv.Value, kv.Key);
                }
                return null;
            }
            catch (Exception e)
            {
                return $"{at}: {e.GetType().Name}: {e.Message}";
            }
        }
    }
}
