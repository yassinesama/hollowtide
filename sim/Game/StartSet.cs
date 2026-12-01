using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// 19 Nov night (design, his words: "you'll make it the new start, just how I set the buildings"): a game's base written as a map's
    /// "prebuilt" block, the start set PlacePrebuilt lays: every standing building (kind, place, turn, level, focus, target rule, filter,
    /// paused, unloader item, rally), every belt line (tile centres from the giver's tile to the taker's), splitters, walls and gates.
    /// With keepStock, each tower's fill and ammo too, and the pile and core level beside the block ("startPile", "startLevel").
    /// </summary>
    public static class StartSet
    {
        public static JObject From(Sim sim, bool keepStock)
        {
            var w = sim.World; var t = sim.Content.Tables;
            JArray P(Vec2 v) => new JArray(Math.Round(v.x, 2), Math.Round(v.y, 2));
            var buildings = new JArray();
            int hearth = t.FindBuilding("hearthfire");
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (b.Wrecked || b.Kind == hearth) continue;
                var k = t.Buildings[b.Kind];
                var o = new JObject { ["kind"] = k.Name, ["pos"] = P(b.Pos), ["rotation"] = b.Rotation };
                if (w.TierCount(b.Id) > 0) o["steps"] = w.TierCount(b.Id);   // FTT-123: how many steps of its ladder, plank included
                string focus = sim.FocusOf(b.Id);
                if (!string.IsNullOrEmpty(focus) && k.Role == BuildingRole.Tower) o["focus"] = focus;
                if (k.Role == BuildingRole.Tower && b.Rule != default) o["rule"] = b.Rule.ToString();
                if (k.BeltFilter && w.FilterOf(b.Id) >= 0) o["filter"] = t.Items[w.FilterOf(b.Id)];
                if (b.Paused) o["paused"] = true;
                if (k.Role == BuildingRole.Unloader && b.UnloaderItem >= 0) o["item"] = t.Items[b.UnloaderItem];
                if (k.Role == BuildingRole.Barracks && (b.Rally.x != 0 || b.Rally.y != 0)) o["rally"] = P(b.Rally);
                if (keepStock && k.Role == BuildingRole.Tower)
                {
                    float fill = sim.State.AmmoFraction(b);
                    if (fill > 0)
                    {
                        o["fill"] = Math.Round(fill, 2);
                        int best = -1, most = 0;
                        for (int i = 0; b.Stock != null && i < b.Stock.Length; i++)
                        {
                            int n = b.Stock[i] + (b.Shots != null && i < b.Shots.Length ? b.Shots[i] : 0);
                            if (n > most) { most = n; best = i; }
                        }
                        if (best >= 0) o["ammo"] = t.Items[best];
                    }
                }
                buildings.Add(o);
            }
            var splitters = new JArray();
            for (int s = 0; s < w.Splitters.High; s++)
                if (w.Splitters.IsAlive(s)) splitters.Add(new JObject { ["pos"] = P(w.Splitters.items[s].Pos), ["rotation"] = w.Splitters.items[s].Rotation });
            // walls: the edges of one kind that run on in a straight line, joined into one stretch (a gate is laid whole, never edge by edge)
            var edges = new List<(Vec2 a, Vec2 b, int kind)>();
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) edges.Add((w.Walls.items[s].From, w.Walls.items[s].To, w.Walls.items[s].Kind));
            bool Same(Vec2 p, Vec2 q) => Vec2.Dist(p, q) < 0.01f;
            bool Collinear(Vec2 a, Vec2 b, Vec2 c) => System.Math.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) < 0.001f;
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < edges.Count && !merged; i++)
                    for (int j = 0; j < edges.Count && !merged; j++)
                    {
                        if (i == j || edges[i].kind != edges[j].kind) continue;
                        var (a1, b1, k1) = edges[i]; var (a2, b2, _) = edges[j];
                        Vec2? from = null, to = null;
                        if (Same(b1, a2) && Collinear(a1, b1, b2)) { from = a1; to = b2; }
                        else if (Same(b1, b2) && Collinear(a1, b1, a2)) { from = a1; to = a2; }
                        else if (Same(a1, a2) && Collinear(b1, a1, b2)) { from = b1; to = b2; }
                        else if (Same(a1, b2) && Collinear(b1, a1, a2)) { from = b1; to = a2; }
                        if (from == null) continue;
                        edges[i] = (from.Value, to.Value, k1);
                        edges.RemoveAt(j);
                        merged = true;
                    }
            }
            var walls = new JArray();
            foreach (var (a, b, kind) in edges) walls.Add(new JObject { ["from"] = P(a), ["to"] = P(b), ["kind"] = t.Walls[kind].Name });
            var block = new JObject { ["buildings"] = buildings, ["splitters"] = splitters, ["belts"] = Belts(sim), ["walls"] = walls };
            // 1 Dec ("I've also removed some trees"): the map's nodes no longer standing, so a new game takes them away too.
            var cleared = new JArray();
            foreach (var mn in sim.Map.Nodes)
            {
                bool standing = false;
                for (int s = 0; s < w.Nodes.High && !standing; s++) standing = w.Nodes.IsAlive(s) && Vec2.Dist(w.Nodes.items[s].Pos, mn.Pos) < w.Grid.CellSize * 0.5f;
                if (!standing) cleared.Add(P(mn.Pos));
            }
            if (cleared.Count > 0) block["cleared"] = cleared;
            var outer = new JObject { ["prebuilt"] = block };
            if (keepStock)
            {
                var pile = new JObject();
                for (int i = 0; i < t.Items.Count; i++) { int n = w.PileOf(i); if (n > 0) pile[t.Items[i]] = n; }
                outer["startPile"] = pile;
                outer["startLevel"] = sim.State.Hearthfire.Level;
            }
            return outer;
        }

        /// <summary>The belts as lines: from each piece no belt feeds, tile by tile along its way, corners kept; a line starts on its giver's tile and ends on its taker's (a building, or the belt it joins).</summary>
        static JArray Belts(Sim sim)
        {
            var w = sim.World; var g = w.Grid;
            var byCell = new Dictionary<int, List<int>>();
            for (int s = 0; s < w.BeltPieces.High; s++)
            {
                if (!w.BeltPieces.IsAlive(s)) continue;
                int c = w.BeltPieces.items[s].Cell;
                if (!byCell.TryGetValue(c, out var l)) byCell[c] = l = new List<int>(2);
                l.Add(s);
            }
            // the piece in cell that takes from the side `from` (its In), or -1
            int TakerAt(int cell, int from)
            {
                if (cell < 0 || !byCell.TryGetValue(cell, out var l)) return -1;
                foreach (int s in l) if (w.BeltPieces.items[s].In == from) return s;
                return -1;
            }
            var fed = new HashSet<int>();
            for (int s = 0; s < w.BeltPieces.High; s++)
            {
                if (!w.BeltPieces.IsAlive(s)) continue;
                var p = w.BeltPieces.items[s];
                int next = TakerAt(w.Neighbour(p.Cell, p.Out), World.Opposite(p.Out));
                if (next >= 0) fed.Add(next);
            }
            var lines = new JArray();
            var done = new HashSet<int>();
            void Walk(int start)
            {
                var pts = new List<Vec2>();
                var p0 = w.BeltPieces.items[start];
                int behind = w.Neighbour(p0.Cell, p0.In);
                if (behind >= 0 && w.BuildingOn(behind) >= 0) pts.Add(g.CellCentre(behind));   // its giver's tile
                int s = start;
                while (s >= 0 && done.Add(s))
                {
                    var p = w.BeltPieces.items[s];
                    pts.Add(p.Pos);
                    int nc = w.Neighbour(p.Cell, p.Out);
                    int next = TakerAt(nc, World.Opposite(p.Out));
                    if (next >= 0 && !done.Contains(next) && fed.Contains(next) && Line(next, p)) { s = next; continue; }
                    if (nc >= 0 && (w.BuildingOn(nc) >= 0 || next >= 0 || w.BeltOn(nc) >= 0)) pts.Add(g.CellCentre(nc));   // the building or belt it gives into
                    break;
                }
                lines.Add(Corners(pts));
            }
            // a piece carries the line on only when it is fed from behind (a side join starts a new line at the join)
            bool Line(int next, BeltPiece from) => true;
            for (int s = 0; s < w.BeltPieces.High; s++) if (w.BeltPieces.IsAlive(s) && !fed.Contains(s) && !done.Contains(s)) Walk(s);
            for (int s = 0; s < w.BeltPieces.High; s++) if (w.BeltPieces.IsAlive(s) && !done.Contains(s)) Walk(s);   // loops
            return lines;
        }

        static JArray Corners(List<Vec2> pts)
        {
            var keep = new JArray();
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0 && i < pts.Count - 1)
                {
                    var a = pts[i - 1]; var b = pts[i]; var c = pts[i + 1];
                    bool straight = (Math.Abs(a.x - b.x) < 0.01f && Math.Abs(b.x - c.x) < 0.01f) || (Math.Abs(a.y - b.y) < 0.01f && Math.Abs(b.y - c.y) < 0.01f);
                    if (straight) continue;
                }
                keep.Add(new JArray(Math.Round(pts[i].x, 2), Math.Round(pts[i].y, 2)));
            }
            return keep;
        }
    }
}
