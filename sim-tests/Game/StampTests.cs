using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov night, DESIGN.md "audit": every save and run log names the sim and content it was made on; an older log without them still reads.
    public class StampTests
    {
        [Fact]
        public void The_save_header_carries_the_build_stamp_and_an_unstamped_log_still_reads()
        {
            var sim = G.New();
            G.Run(sim, 2);
            var text = sim.SaveText();
            var log = CommandLog.Read(text.Split('\n'));
            Assert.Equal(SimBuild.Commit, log.SimCommit);
            Assert.Equal(SimBuild.ContentCommit, log.ContentCommit);
            var old = CommandLog.Read(new[] { "{\"seed\": 1, \"map\": \"first.json\", \"ring\": 0}" });
            Assert.Null(old.SimCommit);
            Assert.Equal("first.json", old.Map);
        }
    }
}
