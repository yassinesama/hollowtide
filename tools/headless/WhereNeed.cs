#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his "show me on the map where the lumber jack are going to be built and then once we reached the max, it should say no"):
    /// where a need's script would build, in order, on a map at its start: the script is asked for its next spot again and again until it
    /// says no. Writes the map's facts and the spots as json for where_picture.py. where --need need:income [--map abbey] --json file
    /// </summary>
    public static class WhereNeed
    {
        public static int Run(string contentDir, string[] args)
        {
            string need = "need:income", map = "abbey", json = "tmp/where.json";
            for (int i = 1; i < args.Length - 1; i++)
            {
                if (args[i] == "--need") need = args[++i];
                else if (args[i] == "--map") map = args[++i];
                else if (args[i] == "--json") json = args[++i];
            }
            var set = ContentSet.FromDirectory(contentDir);
            var sim = Sim.Create(MapData.FromFile(Path.Combine(contentDir, "maps", map + ".json")), set, 1);
            var bot = new PlanBot(sim, new PlanBot.Plan { Name = "where", Scorer = (_, _) => 0 });
            bot.Live = SenseRules.LiveRifts(sim, Path.Combine(contentDir, "maps", map + ".json"));
            for (int t = 0; t < 2 * SimTime.TicksPerSecond; t++) sim.Tick();   // the roads are worked out in the first moments
            var T = sim.Content.Tables; var st = sim.State;
            int ck = T.FindBuilding("lumber_camp"); float radius = ck >= 0 ? T.Buildings[ck].WorkRadius : 8;
            JArray P(Vec2 v) => new JArray(Math.Round(v.x, 1), Math.Round(v.y, 1));
            var trees = SenseRules.Trees(sim, true);
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), bot.Live);
            var o = new JObject
            {
                ["map"] = map, ["need"] = need, ["fire"] = P(st.Hearthfire.Pos), ["width"] = sim.World.Grid.Width, ["height"] = sim.World.Grid.Height,
                ["origin"] = P(sim.World.Grid.CellCentre(0)), ["archerReach"] = SenseRules.ArcherReach(sim), ["campRadius"] = radius, ["treesPerCamp"] = SenseRules.TreesPerCamp,
                ["trees"] = new JArray(trees.Select(P)), ["road"] = new JArray(road.Select(P)),
                ["camps"] = new JArray(SenseRules.Camps(sim).Select(P)),
            };
            var spots = new JArray();
            if (need == "need:income")
            {
                var taken = SenseRules.Camps(sim);
                foreach (var (p, share) in bot.IncomeOrder())
                {
                    taken.Add(p);
                    var own = trees.Where(t => Vec2.Dist(t, p) <= radius).OrderBy(t => Vec2.Dist(t, p)).ToList();
                    spots.Add(new JObject { ["at"] = P(p), ["own"] = Math.Round(share, 1), ["trees"] = new JArray(own.Select(P)) });
                }
            }
            else { Console.WriteLine($"where: {need} is not drawn yet (need:income is)"); return 1; }
            o["spots"] = spots;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(json))!);
            File.WriteAllText(json, o.ToString(Newtonsoft.Json.Formatting.None));
            Console.WriteLine($"where: {need} on {map}: {spots.Count} spots, then it says no; {json}");
            return 0;
        }
    }
}
