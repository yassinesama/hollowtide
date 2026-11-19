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

    }
}
