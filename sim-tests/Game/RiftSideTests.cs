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

        [Fact]
        public void The_south_rift_is_named_by_its_road_not_by_where_it_lies()
        {
            var sim = Abbey(null);
            int b = 1;                                                    // rift_b at (37, -11): east of the fire, its road comes up from the south
            Assert.Equal(2, sim.RiftSide(b));                             // before: 1 (east), from its position
            Assert.Equal(3, sim.RiftSide(0));                             // rift_a, west, its road from the west

            Assert.True(sim.Apply(new DebugSpawnEnemy("runner", b, 1)).Ok);
            G.Run(sim, 20 * 3);
            var e = sim.World.Enemies;
            int s = Enumerable.Range(0, e.High).First(e.IsAlive);
            e.tag[s] = b + 1;                                             // as a night's wave from rift_b tags it
            Assert.Equal(2, sim.EnemySide(s));

            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            Assert.Equal(2, snap.RiftSide[b]);
        }

        [Fact]
        public void The_maps_side_word_wins()
        {
            var sim = Abbey("west");
            Assert.Equal(3, sim.RiftSide(1));
        }
    }
}
