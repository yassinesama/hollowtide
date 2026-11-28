#nullable enable
using Hollowtide.Game;

namespace Hollowtide.Sim.Tests
{
    /// <summary>
    /// 28 Nov, FTT-425 (his rule: do not repeat yourself; 255 test files built their own game settings and 201 typed the fog line). The one
    /// test starter: every rules test takes its game settings from here and writes only what differs, for example
    /// TestGame.Options(so => so.StartLevel = 2). A setting every test needs is written here once and nowhere else (check B19 counts copies).
    /// </summary>
    static class TestGame
    {
        /// <summary>The settings every rules test starts from, then the test's own changes.</summary>
        public static SimOptions Options(System.Action<SimOptions>? edit = null)
        {
            var o = new SimOptions { IgnoreFog = true };   // FTT-365 retired the fog: no effect, kept here only until FTT-388 deletes the field
            edit?.Invoke(o);
            return o;
        }
    }
}
