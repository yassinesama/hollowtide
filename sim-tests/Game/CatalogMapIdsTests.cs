using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>26 Nov, FTT-266 (proof build 9742328e): a folder inside content/maps (designs/) holds design sheets and copies, not maps.
    /// The folder reader reads every json under maps/ and keys it "maps/designs/two-gates.map", so the map list took them as maps.</summary>
    public class CatalogMapIdsTests
    {
        [Fact]
        public void A_file_in_a_folder_inside_maps_is_not_a_map()
        {
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(Fixtures.ContentDir, "*.json")) files[Path.GetFileNameWithoutExtension(path)] = File.ReadAllText(path);
            files["maps/designs/abbey-copy.map"] = "{}";
            files["maps/designs/two-gates.sheet"] = "{}";
            var ids = Catalog.From(files).MapIds.ToList();
            Assert.DoesNotContain(ids, id => id.Contains('/'));
            Assert.DoesNotContain("designs/abbey-copy.map", ids);
        }
    }
}
