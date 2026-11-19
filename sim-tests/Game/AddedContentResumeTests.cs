using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov (content's bench: every new enemy row refused his saves, 1051 content objects saved, 1055 now): given the content the state was
    /// saved on (SimOptions.SavedContent), a state resumes into content that only gained rows at the end of its tables. The game still refuses.
    /// </summary>
    public class AddedContentResumeTests
    {
        readonly ITestOutputHelper output;
        public AddedContentResumeTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");
        static string Dir => Path.Combine(Replays, "2026-11-18-230639-abbey-content");
        static byte[] State => File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-230639-abbey.23350.state"));
        static MapData Map => MapData.FromFile(Path.Combine(Dir, "maps", "abbey.json"));

        static ContentSet WithNewEnemy(bool atTheEnd)
        {
            var c = ContentSet.FromDirectory(Dir);
            var row = (JObject)c.Enemies["shield_husk"].DeepClone();
            row["displayName"] = "Test brute";
            if (atTheEnd) c.Enemies["test_brute"] = row;
            else ((JProperty)c.Enemies.First).AddAfterSelf(new JProperty("test_brute", row));
            return c;
        }

        [Fact]
        public void A_state_resumes_into_content_that_gained_a_row_when_given_its_own_content()
        {
            var plain = Hollowtide.Game.Sim.ResumeState(Map, ContentSet.FromDirectory(Dir), State, new SimOptions { CrowdSpacingScale = 1f });
            Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(Map, WithNewEnemy(true), State, new SimOptions { CrowdSpacingScale = 1f }));
            var sim = Hollowtide.Game.Sim.ResumeState(Map, WithNewEnemy(true), State, new SimOptions { CrowdSpacingScale = 1f, SavedContent = ContentSet.FromDirectory(Dir) });
            Assert.Equal(plain.TickCount, sim.TickCount);
            Assert.Equal(plain.Hash(), sim.Hash());
            Assert.True(sim.Content.Tables.FindEnemy("test_brute") >= 0);
            for (int t = 0; t < 20 * 60; t++) { plain.Tick(); sim.Tick(); }
            Assert.Equal(plain.Hash(), sim.Hash());   // the new row is in no wave: the night plays the same
            output.WriteLine($"resumed at tick {plain.TickCount - 20 * 60}, a minute on, same hash");
            // Content's crash (19 Nov): the first of a new kind to come out had no road.
            var en = sim.World.Enemies;
            int far = -1; float farD = 0;
            for (int s = 0; s < en.High; s++)
                if (en.IsAlive(s) && en.hp[s] > 0 && !sim.Content.Tables.Enemies[en.kind[s]].Flies && Vec2.Dist(new Vec2(en.x[s], en.y[s]), sim.State.Hearthfire.Pos) > farD) { farD = Vec2.Dist(new Vec2(en.x[s], en.y[s]), sim.State.Hearthfire.Pos); far = s; }
            Assert.True(far >= 0, "a monster on the map to start beside");
            var at = new Vec2(en.x[far], en.y[far]);
            int brute = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_brute"), at, -1);
            int husk = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("shield_husk"), at, -1);
            float Moved(int id, Vec2 from) => sim.World.Enemies.TryResolve(id, out int s) ? Vec2.Dist(new Vec2(sim.World.Enemies.x[s], sim.World.Enemies.y[s]), from) : -1f;
            Assert.True(sim.World.Enemies.TryResolve(brute, out int b0));
            Assert.True(sim.World.Enemies.TryResolve(husk, out int k0));
            var bStart = new Vec2(sim.World.Enemies.x[b0], sim.World.Enemies.y[b0]); var kStart = new Vec2(sim.World.Enemies.x[k0], sim.World.Enemies.y[k0]);
            for (int t = 0; t < 20 * 5; t++) sim.Tick();
            output.WriteLine($"{sim.State.Clock.Phase}: the new kind moved {Moved(brute, bStart):0.0} m, a shield husk beside it {Moved(husk, kStart):0.0} m");
            Assert.True(Moved(brute, bStart) < 0 || Moved(brute, bStart) >= Moved(husk, kStart) - 1f, "the new kind (a copy of the shield husk) acts as the husk does");
        }

        [Fact]
        public void A_row_inserted_before_old_ones_is_refused()
        {
            var e = Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(Map, WithNewEnemy(false), State, new SimOptions { CrowdSpacingScale = 1f, SavedContent = ContentSet.FromDirectory(Dir) }));
            output.WriteLine(e.Message);
            Assert.Contains("moved", e.Message);
        }
    }
}
