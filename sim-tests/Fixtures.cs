using System;
using System.IO;

// Test classes run side by side, one per core (11 Nov: one at a time took 34 min). The "allocates nothing" checks still hold: they count the
// bytes of their own thread only (GC.GetAllocatedBytesForCurrentThread), and a test runs start to end on one thread.
[assembly: Xunit.CollectionBehavior(Xunit.CollectionBehavior.CollectionPerClass, DisableTestParallelization = false)]

namespace Hollowtide.Sim.Tests
{
    /// <summary>
    /// The classes that check a tick allocates nothing run in this collection, alone, after the others (11 Nov: on all twelve cores a check
    /// counted 6768 bytes, code compiled for the first time on its thread while every core was busy; on four cores it never did). 16 Nov: the
    /// tests that time themselves too (hounds, valley road), red only while every core ran other tests.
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

        /// <summary>
        /// 19 Nov, shift-audit: the tests read a FROZEN copy of the content (sim-tests/fixtures/content-freeze, a commit's content, written by
        /// docs/tools/architecture/freeze_content.py), so a price edit or a removed map cannot turn a rules test red, and a code change is judged
        /// on fixed data. To judge the LIVE content with the same tests (the content gate, `make sim-on-live-content`), set HOLLOWTIDE_CONTENT
        /// to the content folder.
        /// </summary>
        public static string ContentDir => planks.Value ? PlankContentDir : System.Environment.GetEnvironmentVariable("HOLLOWTIDE_CONTENT") is string c && c.Length > 0 ? c : FrozenContentDir;

        public static string FrozenContentDir => Path.Combine(RepoRoot, "sim-tests", "fixtures", "content-freeze");

        /// <summary>
        /// 26 Nov (FTT-130): the shipped content folder, for the few tests that ask about the shipped numbers themselves. make sim-on-live-content
        /// runs the tests from a copy holding only sim and sim-tests and names the tree's content in HOLLOWTIDE_CONTENT; otherwise the repo's content/.
        /// </summary>
        public static string LiveContentDir => System.Environment.GetEnvironmentVariable("HOLLOWTIDE_CONTENT") is string c && c.Length > 0 ? c : Path.Combine(RepoRoot, "content");

        /// <summary>
        /// 15 Nov, wood and plank one item (content 7ad756c): the content as it was just before (7ad756c^), frozen. His games recorded before then
        /// replay on it as he played them, and the belt and maker tests written on the sawmill keep their two wood in, one plank out maker.
        /// </summary>
        public static string PlankContentDir => Path.Combine(RepoRoot, "sim-tests", "fixtures", "content-planks");

        /// <summary>19 Nov night (content drops it from tutorial.json): the "first-night" guided game as it stood, frozen for the tests written on it.</summary>
        public static Newtonsoft.Json.Linq.JObject FirstNightGame() => Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(RepoRoot, "sim-tests", "fixtures", "tutorial-first-night.json")));

        static readonly System.Threading.AsyncLocal<bool> planks = new System.Threading.AsyncLocal<bool>();

        /// <summary>From here on in this test, ContentDir (and so G.Content, G.RealContent, G.Map...) is the frozen plank content. Call it from the test class's constructor.</summary>
        public static void UsePlanks() => planks.Value = true;
        public static string FixtureContentDir => Path.Combine(RepoRoot, "sim-tests", "fixtures", "content");

        /// <summary>
        /// 27 Nov (FTT-318, causes on FTT-312): the first map the older tests were drawn on. A frozen content brings its own; on any other
        /// content (the live one, make sim-on-live-content) it is the first map as it stood before the grey floor change (bc2be991), pinned in
        /// sim-tests/fixtures, so a map maker's change to the ridges or rocks cannot turn a rules test red.
        /// </summary>
        public static string FirstMap => ContentDir == FrozenContentDir || ContentDir == PlankContentDir
            ? Path.Combine(ContentDir, "maps", "first.json")
            : Path.Combine(RepoRoot, "sim-tests", "fixtures", "first-map-before-grey-floor.json");
    }
}
