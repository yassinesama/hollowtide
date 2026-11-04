using System;
using System.IO;

// Tests run one at a time: the "allocates nothing" checks count bytes per thread and must not see another test's work.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace Hollowtide.Sim.Tests
{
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
