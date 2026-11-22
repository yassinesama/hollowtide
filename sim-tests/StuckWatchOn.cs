using System.Runtime.CompilerServices;
using Hollowtide.Core;

namespace Hollowtide.Sim.Tests
{
    /// <summary>22 Nov (board hollowtide/enemy-stuck): in every rules test a monster stuck with its road open fails the test where it happens (World.StuckFails).</summary>
    static class StuckWatchOn
    {
        [ModuleInitializer]
        internal static void On() => World.StuckFails = true;
    }
}
