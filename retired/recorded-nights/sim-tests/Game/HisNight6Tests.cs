using System.Linq;
using Hollowtide.Core;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 65 and 66 (Yassine, his night 6 of the 02:05 run: "catapults idle or wander"): replayed headless from his state
    /// 22300 (day 6) on the content he played that night (9c174d37), hero idle. A catapult's rock flies over rock, and a dome never pulls one
    /// back (ten stood all night in a rock corner pulled toward a dome beyond it).
    /// </summary>
    public class HisNight6Tests
    {
        readonly ITestOutputHelper output;
        public HisNight6Tests(ITestOutputHelper o) { output = o; }

        NightReport.Row Catapults(int rules)
        {
            var sim = NightReport.Resume("2026-11-19-020635-abbey", "22300", true, rules, "2026-11-19-020635-abbey-night6-content");
            return NightReport.Night(sim, output, $"his night 6, rules {rules}").First(r => r.Kind == "skeleton_catapult");
        }

    }
}
