using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class CompassPlanTests
    {
        [Fact]
        public void Sides_by_compass_from_the_base()
        {
            Assert.Equal("north", CompassPlan.Side(0, 0, 0, 30));
            Assert.Equal("south east", CompassPlan.Side(0, 0, 20, -20));
            Assert.Equal("west", CompassPlan.Side(5, 5, -30, 6));
            Assert.Equal("", CompassPlan.Side(0, 0, 0.5f, 0.5f));
            Assert.Equal(90f, CompassPlan.Degrees(0, 0, 0, 10), 3);
        }

        [Fact]
        public void An_edge_arrow_sits_inside_the_screen_toward_the_place()
        {
            var (x, y) = CompassPlan.EdgeSpot(1200, 300, false, 800, 600, 40);
            Assert.Equal(760, x, 2);
            Assert.True(y > 40 && y < 560);
            var (bx, by) = CompassPlan.EdgeSpot(400, 300, true, 800, 600, 40);   // behind the camera: the other way
            Assert.True(by <= 40.01f || by >= 559.99f || bx <= 40.01f || bx >= 759.99f);
            Assert.True(CompassPlan.OnScreen(400, 300, false, 800, 600));
            Assert.False(CompassPlan.OnScreen(400, 300, true, 800, 600));
        }

        [Fact]
        public void A_wall_low_on_health_is_a_breach()
        {
            Assert.True(CompassPlan.Breach(20, 100));
            Assert.False(CompassPlan.Breach(60, 100));
            Assert.Equal("Wall under attack, south west", CompassPlan.AttackWords("wall", "south west", false));
            Assert.Equal("Wall about to fall, north", CompassPlan.AttackWords("wall", "north", true));
            Assert.Equal("new: from the south east", CompassPlan.NewSideWords("south east"));
        }
    }
}
