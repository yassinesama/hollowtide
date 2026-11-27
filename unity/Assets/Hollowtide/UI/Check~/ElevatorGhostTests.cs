using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-384 (elevator-ghost): a tile the rules mark "elevator" lays fine, like "bridge": it is not red and never cuts the drag.
    public class ElevatorGhostTests
    {
        [Theory]
        [InlineData("new")]
        [InlineData("replace")]
        [InlineData("bridge")]
        [InlineData("join")]
        [InlineData("elevator")]
        public void These_tiles_lay_fine(string status) => Assert.False(BeltCheck.Refused(status));

        [Theory]
        [InlineData("cliff")]
        [InlineData("no_cross")]
        [InlineData("blocked")]
        [InlineData("too_steep")]
        [InlineData("elevator_too_tall")]
        public void These_tiles_still_block(string status) => Assert.True(BeltCheck.Refused(status));
    }
}
