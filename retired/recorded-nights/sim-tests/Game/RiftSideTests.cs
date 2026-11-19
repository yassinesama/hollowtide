using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov (his abbey run 2026-11-18-202145: "Day attack from the east" while they came up the south road): the side named for a rift is
    /// the side its monsters come in by, the map's rifts[].side, else where its road reaches the base; not where the rift lies.
    /// </summary>
    public class RiftSideTests
    {
        static string Content => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", "2026-11-18-202145-abbey-content");

        static Hollowtide.Game.Sim Abbey(string sideB)
        {
            var json = JObject.Parse(File.ReadAllText(Path.Combine(Content, "maps", "abbey.json")));
            foreach (JObject r in json["rifts"]) if ((string)r["id"] == "rift_b") { r.Remove("opensNight"); if (sideB != null) r["side"] = sideB; }
            var map = MapData.FromJson(json.ToString(), "abbey");
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(ContentSet.FromDirectory(Content)), 1, new SimOptions { IgnoreFog = true });
            G.Run(sim, 2);
            return sim;
        }

    }
}
