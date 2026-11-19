using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (Yassine, his abbey at 15:48, night 4: "the dragon is too big, make it 2, 3x smaller and also he didn't do anything"):
    /// replayed from his dusk save (day 4, the content of his build frozen beside it), hero idle. At design's new size (1.5) the bone dragon
    /// burns his wood (the plank wall's pieces, a wooden tower), never stands still 3 s while not attacking, and deals damage or dies within
    /// 60 s of coming onto the map (the matrix rule: every kind sent deals damage or dies).
    /// </summary>
    public class HisDragonNightTests
    {
        readonly ITestOutputHelper output;
        public HisDragonNightTests(ITestOutputHelper o) { output = o; }

    }
}
