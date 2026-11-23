using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using G = Hollowtide.Game;

namespace Hollowtide.View
{
    // The map's static parts for drawing (the terrain grid, nodes, water and fords, mountains, forest, plateaus, rifts, ruins,
    // ground zones, tracks, props): filled once per run. Moved out of RealSim.Create on 13 Nov so the headless film recorder
    // writes the same MapView in a film's header. No state of its own.
    public static class MapFill
    {
        public static void Fill(MapView map, G.Sim sim, G.MapData mapData, string mapText)
        {
            var st = sim.State;
            var grid = st.Grid;
            map.GridOriginX = grid.Origin.x; map.GridOriginY = grid.Origin.y; map.GridCell = grid.CellSize;
            map.GridWidth = grid.Width; map.GridHeight = grid.Height;
            map.GridTerrain = grid.Terrain.ToArray();
            map.GridLevel = (byte[])grid.level.Clone();
            map.GridRamp = (bool[])grid.ramp.Clone();
            map.GridRampRise = (float[])grid.RampRise.Clone(); map.GridRampUpX = (float[])grid.RampUpX.Clone(); map.GridRampUpY = (float[])grid.RampUpY.Clone();
            map.GridRampRun = Hollowtide.Core.Grid.RampRunMetres;
            map.Name = mapData.Name; map.Width = mapData.Width; map.Height = mapData.Height;
            var nodes = st.Nodes;
            var trees = new Dictionary<(float, float), string>();   // 23 Nov: a node's map entry is found by its spot (the rules keep no map id per node)
            foreach (var mn in mapData.Nodes) if (mn.Tree != null) trees[(mn.Pos.x, mn.Pos.y)] = mn.Tree;
            for (int slot = 0; slot < nodes.High; slot++)
            {
                if (!nodes.IsAlive(slot)) continue;
                ref readonly var n = ref nodes.Get(slot);
                if (n.Kind < 0) continue;
                map.Nodes.Add(new NodeView { SimId = n.Id, Id = "node" + n.Id, Kind = st.NodeKindName(n.Kind), X = n.Pos.x, Y = n.Pos.y, Radius = n.Radius, Purity = n.Purity, Amount = (int)n.Remaining, Tree = trees.TryGetValue((n.Pos.x, n.Pos.y), out var tree) ? tree : null });
            }
            // The fords are read from the map file itself: the sim does not keep them (only the look needs them).
            var rawMap = Newtonsoft.Json.Linq.JObject.Parse(mapText);
            var rawWater = rawMap["water"] as Newtonsoft.Json.Linq.JArray;
            float fordScale = (string)rawMap["lengthsIn"] == "tiles" ? (float?)rawMap["tileMetres"] ?? 1f : 1f;   // tiles to metres, as the polygons
            foreach (var w in mapData.Water)
            {
                var wv = new WaterView { Id = w.Name, Freezes = w.Freezes };
                foreach (var p in w.Polygon) wv.Polygon.Add((p.x, p.y));
                if (rawWater != null)
                    foreach (var rw in rawWater)
                        if ((string)rw["id"] == w.Name && rw["fords"] is Newtonsoft.Json.Linq.JArray fords)
                            foreach (var f in fords) if (f is Newtonsoft.Json.Linq.JArray xy && xy.Count == 2) wv.Fords.Add(((float)xy[0] * fordScale, (float)xy[1] * fordScale));
                map.Water.Add(wv);
            }
            foreach (var m in mapData.Mountains)
            {
                var poly = new List<(float, float)>();
                foreach (var p in m.Polygon) poly.Add((p.x, p.y));
                map.Mountains.Add(poly);
            }
            foreach (var f in mapData.Forest)
            {
                var poly = new List<(float, float)>();
                foreach (var p in f.Polygon) poly.Add((p.x, p.y));
                map.Forest.Add(poly);
            }
            foreach (var pl in mapData.Plateaus)
            {
                var poly = new List<(float, float)>();
                foreach (var p in pl.Polygon) poly.Add((p.x, p.y));
                var ramps = new List<(float, float, float, float)>();
                foreach (var (a, b) in pl.Ramps) ramps.Add((a.x, a.y, b.x, b.y));
                map.Plateaus.Add((poly, ramps));
            }
            var heights = new float[mapData.Plateaus.Count]; var runs = new float[mapData.Plateaus.Count];
            for (int i = 0; i < heights.Length; i++) { heights[i] = mapData.Plateaus[i].Height; runs[i] = mapData.Plateaus[i].SlopeRun > 0 ? mapData.Plateaus[i].SlopeRun : Hollowtide.Core.Grid.RampRunMetres; }
            map.SetPlateauHeights(heights, runs);
            foreach (var r in st.Rifts) map.Rifts.Add((r.Name, r.Pos.x, r.Pos.y));
            foreach (var r in st.Ruins) map.Ruins.Add((r.Name, r.Pos.x, r.Pos.y));
            map.Bare = mapData.Bare; map.DayOnly = mapData.DayOnly; map.NoFireLoss = mapData.FireCannotGoOut; map.TowerCounters = mapData.TowerCounters; map.EndlessAmmo = mapData.EndlessAmmo;
            for (int i = 0; i < sim.World.Lanes.Count; i++) { var ln = sim.World.Lanes[i]; map.Lanes.Add((mapData.Lanes != null && i < mapData.Lanes.Count ? mapData.Lanes[i].Id : "lane_" + i, ln.Kind, ln.From.x, ln.From.y, ln.To.x, ln.To.y, ln.Width)); }
            ReadDetail(map, rawMap, fordScale);
            foreach (var (points, width) in mapData.Tracks) map.Tracks.Add((points.Select(p => (p.x, p.y)).ToList(), width));   // the rules' one reader of the tracks
        }

        // Map detail for the look only (content a98ba55): ground zones, props, dead looks (the tracks come from MapData). Missing keys leave
        // the lists empty and the world draws the old flat ground.
        static void ReadDetail(MapView map, Newtonsoft.Json.Linq.JObject raw, float scale)
        {
            map.GroundZones.Clear(); map.Tracks.Clear(); map.PropKinds.Clear(); map.Props.Clear(); map.DeadNodes.Clear();
            List<(float, float)> Points(Newtonsoft.Json.Linq.JToken t)
            {
                var l = new List<(float, float)>();
                if (t is Newtonsoft.Json.Linq.JArray a) foreach (var p in a) if (p is Newtonsoft.Json.Linq.JArray xy && xy.Count >= 2) l.Add(((float)xy[0] * scale, (float)xy[1] * scale));
                return l;
            }
            if (raw["groundZones"] is Newtonsoft.Json.Linq.JArray zones)
                foreach (var z in zones) { var poly = Points(z["polygon"]); if (poly.Count >= 3) map.GroundZones.Add(((string)z["zone"] ?? "", poly)); }
            if (raw["props"] is Newtonsoft.Json.Linq.JObject props)
            {
                if (props["kinds"] is Newtonsoft.Json.Linq.JArray kinds) foreach (var k in kinds) map.PropKinds.Add((string)k);
                if (props["items"] is Newtonsoft.Json.Linq.JArray items)
                    foreach (var it in items)
                        if (it is Newtonsoft.Json.Linq.JArray a && a.Count >= 5)
                            map.Props.Add(((int)a[0], (float)a[1] * scale, (float)a[2] * scale, (float)a[3], (float)a[4]));
            }
            if (raw["nodes"] is Newtonsoft.Json.Linq.JArray nodes)
                foreach (var n in nodes)
                    if ((string)n["look"] == "dead" && n["pos"] is Newtonsoft.Json.Linq.JArray p && p.Count >= 2)
                        map.DeadNodes.Add(((float)p[0] * scale, (float)p[1] * scale));
        }
    }
}
