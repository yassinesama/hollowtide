using System;
using System.Collections.Generic;
using Hollowtide.Game;

namespace Hollowtide.Bridge
{
    // FTT-426 (28 Nov, his blue screen at start): the 27 Nov build read the newer content from the repo folder and threw at boot. Each file
    // parsed, so the per file check let them all in; the rules could not build a game from the set. The ONE place that decides: the content
    // with his files laid over the baked set is started as a new game once, through the rules' own loader, before the game takes it; when
    // it cannot start, the whole baked set is kept and the reason is given. No Unity in it, so make ui-check runs it.
    public static partial class ContentSource
    {
        /// <summary>The set to run on: withRepo when the rules take it whole, else baked. reason is null when withRepo was taken,
        /// else what the rules said.</summary>
        public static Dictionary<string, string> Pick(Dictionary<string, string> baked, Dictionary<string, string> withRepo, out string reason)
        {
            var menu = new List<string>();   // every map the build's own menu offers must still start: a map his folder broke is refused, never dropped
            var built = Catalog.From(baked);
            foreach (var id in built.MapIds) if (Catalog.Offered(built.Map(id))) menu.Add(id);
            reason = Refused(withRepo, menu);
            return reason == null ? withRepo : baked;
        }

        /// <summary>Null when a new game starts on this content, else why not. The rules' one new game loader (Catalog.LoadsLikeANewGame, also
        /// the live rows file's): the catalog, then a game on every map the menu offers, web and desktop. trial-design-file (28 Nov): it starts
        /// only what a new game starts, so a design sheet beside the maps (maps/abbey-waves-design) is never read as a map.</summary>
        public static string Refused(IReadOnlyDictionary<string, string> all, IEnumerable<string> mustStart = null) => Catalog.LoadsLikeANewGame(new Dictionary<string, string>(all), mustStart);
    }
}
