using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-470 (his play, 28 Nov: the tutorial never says how to move the camera): the first step names the camera keys and the screen edge.
    public class TutorialContentTests
    {
        [Fact]
        public void The_first_tutorial_step_says_how_to_move_the_camera()
        {
            var t = JObject.Parse(File.ReadAllText(Path.Combine(BarKeyTests.Repo, "content", "tutorial.json")));
            var first = t["games"][0]["steps"][0];
            string words = (string)first["text"] + " " + (string)first["helper"]["text"];
            Assert.Contains("W A S D", words);
            Assert.Contains("arrow keys", words);
            Assert.Contains("edge of the screen", words);
            Assert.DoesNotContain("W A S D", (string)first["helper"]["touchText"]);   // a phone has no keys: its line stays the tap
        }
    }
}
