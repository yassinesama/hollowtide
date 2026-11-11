using System;
using System.IO;

// Test classes run side by side, one per core (11 Nov: one at a time took 34 min). The "allocates nothing" checks still hold: they count the
// bytes of their own thread only (GC.GetAllocatedBytesForCurrentThread), and a test runs start to end on one thread.
[assembly: Xunit.CollectionBehavior(Xunit.CollectionBehavior.CollectionPerClass, DisableTestParallelization = false)]

namespace Hollowtide.Sim.Tests
{
    /// <summary>
    /// The classes that check a tick allocates nothing run in this collection, alone, after the others (11 Nov: on all twelve cores a check
    /// counted 6768 bytes, code compiled for the first time on its thread while every core was busy; on four cores it never did).
    /// </summary>
    [Xunit.CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class Alone { public const string Name = "alone"; }

    public static class Fixtures
    {
        /// <summary>The repo root, found by walking up from the test binary until the sim folder appears.</summary>
        public static string RepoRoot
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
                if (d == null) throw new InvalidOperationException("repo root not found");
                return d.FullName;
            }
        }

        /// <summary>The live content folder, or HOLLOWTIDE_CONTENT when set (to test the sim against committed content while content is mid-edit).</summary>
        public static string ContentDir => System.Environment.GetEnvironmentVariable("HOLLOWTIDE_CONTENT") is string c && c.Length > 0 ? c : Path.Combine(RepoRoot, "content");
        public static string FixtureContentDir => Path.Combine(RepoRoot, "sim-tests", "fixtures", "content");
    }
}
