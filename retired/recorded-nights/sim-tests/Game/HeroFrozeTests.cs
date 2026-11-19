using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (his abbey run 2026-11-17-211245, "my hero can't move"): a belt drawn by hand from one building to another over a belt already
    /// lying between them laid nothing, neither end was a belt, and DoPlaceBelt read slot -1: the throw froze his game.
    /// </summary>
    public class HeroFrozeTests
    {
        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

    }
}
