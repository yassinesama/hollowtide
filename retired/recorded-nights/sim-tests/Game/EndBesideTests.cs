using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov (his abbey run 22:30): stone stood still on two belt ends running along the side of his point makers, which feeds nothing (12 Nov:
    /// "to feed it, draw the end into it"), and nothing said so. RenderSnapshot.BuildingEndBeside now flags such a building for its card.
    /// </summary>
    public class EndBesideTests
    {
        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

    }
}
