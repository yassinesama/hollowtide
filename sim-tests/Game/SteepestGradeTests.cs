#nullable enable
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT steepest-one-home: the steepest a slope may lean (Grid.SteepestGrade, metres up per metre along) lives once, in the
    /// rules. The map loader refuses a slope steeper than it, so the drawing's two readers (the ground pick's cliff face, the ghost's
    /// step) can trust it, and MapView hands the same number on to them.
    /// </summary>
    public class SteepestGradeTests
    {
        /// <summary>The cliff and ramp test map with its plateau this high; its slope runs Grid.RampRunMetres (no "slope" written).</summary>
        static MapData Cliff(float height)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json")));
            j["plateaus"]![0]!["height"] = height;
            return MapData.FromJson(j.ToString(), "maps/test-steep");
        }

        [Fact]
        public void A_slope_steeper_than_the_steepest_grade_is_refused_at_load()
        {
            float steepest = Grid.SteepestGrade * Grid.RampRunMetres;
            Assert.Single(Cliff(steepest).Plateaus);
            var e = Assert.Throws<ContentException>(() => Cliff(steepest + 1f));
            Assert.Contains("test_cliff", e.Message);
        }

        [Fact]
        public void The_picture_hands_on_the_rules_grade() => Assert.Equal(Grid.SteepestGrade, Hollowtide.Bridge.MapView.SteepestGrade);
    }
}
