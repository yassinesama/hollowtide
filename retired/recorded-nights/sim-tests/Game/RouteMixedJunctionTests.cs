using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (ui's guided-stone seed 8 bench, tick 1080): the combiner's east side gives arrows into the start of the wood row at y 7.5, which
    /// runs into the junction at (5.5,7.5) where the wood trunk comes down. Asked for a belt from the combiner to its first tower, the route
    /// offered that junction: wood and arrows mixed, a newcomer following it fed the tower wood. Now it offers only what the combiner alone feeds.
    /// </summary>
    public class RouteMixedJunctionTests
    {
    }
}
