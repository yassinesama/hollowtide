using Newtonsoft.Json.Linq;

namespace Hollowtide.Bridge
{
    // F10: the current layout as a map-style file next to the run log (buildings, belts, forks with their places and turns). The bridge's
    // own file format, written here and nowhere else; nothing in the game reads it back (it is for a person or a tool).
    public static class LayoutDump
    {
        /// <summary>Writes &lt;run log&gt;-layout-&lt;tick&gt;.json and gives its path. On the sim thread.</summary>
        public static string Write(Hollowtide.Game.Sim sim, string runMap, string logPath)
        {
            var st = sim.State;
            var buildings = new JArray();
            var bs = st.Buildings;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                ref readonly var b = ref bs.Get(i);
                buildings.Add(new JObject { ["id"] = b.Id, ["kind"] = st.BuildingKindOf(b).Name, ["x"] = b.Pos.x, ["y"] = b.Pos.y, ["rotation"] = b.Rotation, ["material"] = b.Material });
            }
            var belts = new JArray();
            for (int i = 0; i < st.Belts.High; i++)
            {
                if (!st.Belts.IsAlive(i)) continue;
                ref readonly var p = ref st.Belts.Get(i);
                belts.Add(new JObject { ["id"] = p.Id, ["from"] = new JArray(p.From.x, p.From.y), ["to"] = new JArray(p.To.x, p.To.y) });
            }
            var forks = new JArray();
            var sp = st.Splitters;
            for (int i = 0; i < sp.High; i++)
            {
                if (!sp.IsAlive(i)) continue;
                ref readonly var f = ref sp.Get(i);
                forks.Add(new JObject { ["id"] = f.Id, ["x"] = f.Pos.x, ["y"] = f.Pos.y, ["rotation"] = f.Rotation });
            }
            var layout = new JObject { ["map"] = runMap, ["tick"] = sim.TickCount, ["buildings"] = buildings, ["belts"] = belts, ["splitters"] = forks };
            string path = logPath.Replace(".jsonl", $"-layout-{sim.TickCount}.json");
            System.IO.File.WriteAllText(path, layout.ToString());
            return path;
        }
    }
}
