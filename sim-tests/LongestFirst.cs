using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

// FTT-434 (his order 28 Nov, the tests much faster): the test classes start longest first, so the short ones fill the cores at the end
// instead of one long class running alone on one core for the last minute (docs/design/test-speed.md, way A).
[assembly: TestCollectionOrderer("Hollowtide.Sim.Tests.LongestFirst", "Hollowtide.Sim.Tests")]

namespace Hollowtide.Sim.Tests
{
    /// <summary>
    /// Orders the test classes (one collection per class) by their time in sim-tests/fixtures/class-times.txt, longest first; a class not in
    /// the list goes after them, by name. The list is written by make test-times TRX=<a results file> CLASS_TIMES=1 from a whole run, so
    /// the order follows the suite as it grows. Only the order changes: every class still runs, the alone collection still runs last.
    /// </summary>
    public sealed class LongestFirst : ITestCollectionOrderer
    {
        const string Prefix = "Test collection for ";

        public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> collections)
        {
            var seconds = Times();
            double Of(ITestCollection c) => seconds.TryGetValue(ClassOf(c), out var s) ? s : -1;
            return collections.OrderByDescending(Of).ThenBy(c => c.DisplayName, System.StringComparer.Ordinal).ToList();
        }

        static string ClassOf(ITestCollection c)
        {
            var name = c.DisplayName ?? "";
            if (name.StartsWith(Prefix)) name = name.Substring(Prefix.Length);
            int space = name.IndexOf(' ');
            if (space >= 0) name = name.Substring(0, space);
            return name.Substring(name.LastIndexOf('.') + 1);                                      // the list names a class without its namespace
        }

        /// <summary>The class times, "seconds TAB class name" per line (no namespace); empty when the file is missing.</summary>
        static Dictionary<string, double> Times()
        {
            var times = new Dictionary<string, double>();
            string path = Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "class-times.txt");
            if (!File.Exists(path)) return times;
            foreach (var line in File.ReadAllLines(path))
            {
                var parts = line.Split('\t');
                if (parts.Length == 2 && double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s))
                    times[parts[1].Trim()] = s;
            }
            return times;
        }
    }
}
