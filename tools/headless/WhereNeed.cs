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
            else if (need == "need:towers")
            {
                // the script's own answers in a played day: the towers need (and the supply need, so a starved line gets its camp) asked every
                // round on the map at its start with a deep pile, until the towers need says no or the day ends; the towers it put up, in order
                var mj = JObject.Parse(File.ReadAllText(Path.Combine(contentDir, "maps", map + ".json")));
                mj["startPile"] = new JObject { ["wood"] = 3000 };
                var sim2 = Sim.Create(MapData.FromJson(mj.ToString(), map), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot2 = new PlanBot(sim2, new PlanBot.Plan { Name = "where", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:towers" ? 2 : c == "need:supply" ? 1 : 0 });
                bot2.Live = bot.Live;
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim2.State.Clock.Phase != Phase.Night; t++) { bot2.Step(); sim2.Tick(); }
                var w2 = sim2.World; var g2 = w2.Grid;
                foreach (var line in bot2.Log.Where(l => l.StartsWith("[need:towers]") && l.Contains(" tower at (")))
                {
                    int i0 = line.IndexOf(" tower at (") + 11; int i1 = line.IndexOf(')', i0);
                    var xy = line.Substring(i0, i1 - i0).Split(',');
                    var at = new Vec2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
                    int k = T.FindBuilding("arrow_tower");
                    var probe = new Building { Kind = k, Pos = at };
                    float reach = w2.TowerReach(probe);
                    spots.Add(new JObject { ["at"] = P(at), ["reach"] = Math.Round(reach, 1), ["high"] = w2.HighestReach(probe, reach) > reach });
                }
                var cells = PlanBot.LinesOf(sim2).SelectMany(l => l.Cells).Select(c => g2.CellCentre(c));
                o["belts"] = new JArray(cells.Select(P));
                var js = new JArray();
                for (int s = 0; s < w2.Buildings.High; s++)
                    if (w2.Buildings.IsAlive(s) && T.Buildings[w2.Buildings.items[s].Kind].Role == BuildingRole.Merge) js.Add(P(w2.Buildings.items[s].Pos));
                o["junctions"] = js;
                o["camps"] = new JArray(SenseRules.Camps(sim2).Select(P));
                o["towersStanding"] = new JArray(Enumerable.Range(0, w2.Buildings.High).Where(s => w2.Buildings.IsAlive(s) && St(w2, s)).Select(s => P(w2.Buildings.items[s].Pos)));
                o["saysNo"] = bot2.SpotsLeft("need:towers") == 0;
                o["why"] = string.Join(" / ", bot2.Skipped.Where(l => l.Contains("need:towers")).TakeLast(2));
                bool St(World ww, int s) => sim2.State.IsTower(ww.Buildings.items[s]);
            }
            else { Console.WriteLine($"where: {need} is not drawn yet (need:income and need:towers are)"); return 1; }
            o["spots"] = spots;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(json))!);
            File.WriteAllText(json, o.ToString(Newtonsoft.Json.Formatting.None));
            Console.WriteLine($"where: {need} on {map}: {spots.Count} spots, then it says no; {json}");
            return 0;
        }
    }
}
