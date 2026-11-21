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
    /// 20 Nov (his ask: "how can I see that tower sight works"; feed-the-towers-map draws it in docs/map/map_shot.py):
    ///   sight --map NAME [--content DIR] [--base LAYOUT.json] [--points POINTS.json]
    /// The map with its start set, or with a saved base laid on it (his-bases format, as style-night lays it), and for each point (a JSON
    /// list of [x, y]; with none, the points of the monsters' roads) which towers see it and which have it in reach but hidden behind a wall:
    /// the rules' own World.InSightAt and World.ReachAt. One JSON object on stdout; notes on what was refused go to stderr.
    /// </summary>
    static class Sight
    {
        public static int Run(string content, string mapPath, string[] args)
        {
            string? basePath = null, pointsPath = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--base") basePath = args[i + 1];
                if (args[i] == "--points") pointsPath = args[i + 1];
            }
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), 1, new SimOptions { IgnoreFog = true });
            var w = sim.World; var t = sim.Content.Tables;
            sim.Apply(new DebugWaveMultiplier(0f));
            var notes = new List<string>();
            if (basePath != null) StyleBase.BuildLayout(sim, JObject.Parse(File.ReadAllText(basePath)), notes);
            for (int i = 0; i < 20 * 2; i++) sim.Tick();   // the roads are traced on the first ticks
            foreach (var n in notes.GroupBy(x => x)) Console.Error.WriteLine($"refused: {n.Key} x{n.Count()}");

            var points = new List<Vec2>();
            if (pointsPath != null)
                foreach (var p in JArray.Parse(File.ReadAllText(pointsPath))) points.Add(new Vec2(p[0]?.Value<float>() ?? 0f, p[1]?.Value<float>() ?? 0f));
            else
                foreach (var road in sim.State.EnemyRoad) points.AddRange(road.Points);

            var towers = new JArray();
            var standing = new List<int>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s) || w.Buildings.items[s].Wrecked) continue;
                ref readonly var b = ref w.Buildings.items[s];
                var k = t.Buildings[b.Kind];
                if (k.Role != BuildingRole.Tower) continue;
                standing.Add(s);
                float reach = w.TowerReach(b);
                towers.Add(new JObject
                {
                    ["id"] = b.Id, ["kind"] = k.Name, ["pos"] = new JArray(b.Pos.x, b.Pos.y),
                    ["tier"] = w.Grid.level[w.Grid.CellOf(b.Pos)] > 0 ? 1 : 0, ["reach"] = reach, ["reachHigh"] = w.HighestReach(b, reach),
                    ["hitsGround"] = k.HitsGround, ["overWalls"] = k.OverWalls,
                });
            }
            var walls = new JArray();
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s)) continue;
                ref readonly var wl = ref w.Walls.items[s];
                walls.Add(new JObject { ["from"] = new JArray(wl.From.x, wl.From.y), ["to"] = new JArray(wl.To.x, wl.To.y), ["kind"] = t.Walls[wl.Kind].Name });
            }
            var judged = new JArray();
            foreach (var p in points)
            {
                var seenBy = new JArray(); var hiddenFrom = new JArray();
                foreach (int s in standing)
                {
                    ref readonly var b = ref w.Buildings.items[s];
                    if (!t.Buildings[b.Kind].HitsGround) continue;   // a tower that shoots only flyers never looks at the ground
                    if (Vec2.Dist(b.Pos, p) > w.ReachAt(b, w.TowerReach(b), p)) continue;
                    if (w.InSightAt(b, p)) seenBy.Add(b.Id); else hiddenFrom.Add(b.Id);
                }
                judged.Add(new JObject { ["at"] = new JArray(p.x, p.y), ["seenBy"] = seenBy, ["hiddenFrom"] = hiddenFrom });
            }
            Console.WriteLine(new JObject { ["rules"] = w.Rules, ["towers"] = towers, ["walls"] = walls, ["points"] = judged }.ToString(Newtonsoft.Json.Formatting.None));
            return 0;
        }
    }
}
