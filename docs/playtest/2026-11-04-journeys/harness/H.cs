using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

// A thin wrapper over the real sim so a journey reads like a list of player steps with a verdict each.
public sealed class H
{
    public const string Content = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content";
    public Sim Sim;
    public State St => Sim.State;
    public readonly List<SimEvent> Events = new List<SimEvent>();
    public readonly List<string> Log = new List<string>();
    public int Ring;

    public static H Load(string map = "first", int ring = 0, ulong seed = 7, bool noFog = false, bool immortal = false)
    {
        var h = new H { Ring = ring };
        var md = MapData.FromFile(Content + "/maps/" + map + ".json");
        h.Sim = Sim.Create(md, ContentSet.FromDirectory(Content), seed, new SimOptions { MaxRing = ring, IgnoreFog = noFog, FireCannotGoOut = immortal });
        return h;
    }

    public float Secs => Sim.TickCount / (float)SimTime.TicksPerSecond;

    public void Run(float seconds, Action<SimEvent> onEvent = null)
    {
        int n = (int)Math.Round(seconds * SimTime.TicksPerSecond);
        for (int i = 0; i < n; i++)
        {
            var ev = Sim.Tick();
            for (int k = 0; k < ev.Length; k++) { Events.Add(ev[k]); onEvent?.Invoke(ev[k]); }
        }
    }

    public Result Do(Command c, string what = null)
    {
        var r = Sim.Apply(c);
        Say($"  {what ?? c.GetType().Name}: {r}" + (r.Id != 0 ? $" id {r.Id}" : "") + (r.Refund != null ? " refund " + string.Join(" ", r.Refund.Select(kv => kv.Value + " " + kv.Key)) : ""));
        return r;
    }

    public void Say(string s) { Console.WriteLine(s); Log.Add(s); }
    public void Verdict(string step, string verdict, string detail) { Say($"[{verdict}] {step}: {detail}"); }

    // ----- lookups -----
    public int Hearth => St.Hearthfire.Id;
    public Vec2 HearthPos => St.Hearthfire.Pos;
    public int Pile(string item) => St.Pile.TryGetValue(item, out int n) ? n : 0;
    public string PileText() => string.Join(" ", St.Pile.Where(kv => kv.Value != 0).OrderBy(kv => kv.Key).Select(kv => kv.Value + " " + kv.Key));

    public int Node(string kind, bool nearest = true, int skip = 0)
    {
        var nodes = St.Nodes;
        var list = new List<(float d, int id)>();
        for (int s = 0; s < nodes.High; s++)
        {
            if (!nodes.IsAlive(s)) continue;
            var n = nodes.Items[s];
            if (St.NodeKindName(n.Kind) != kind) continue;
            list.Add((Vec2.Dist(n.Pos, HearthPos), n.Id));
        }
        list.Sort((a, b) => a.d.CompareTo(b.d));
        return list.Count > skip ? list[skip].id : 0;
    }

    public Node NodeOf(int id) { St.Nodes.TryResolve(id, out int s); return St.Nodes.Items[s]; }
    public Building B(int id) { if (!St.Buildings.TryResolve(id, out int s)) throw new Exception("no building " + id); return St.Buildings.Items[s]; }
    public bool HasB(int id) => St.Buildings.TryResolve(id, out _);
    public BeltPiece Belt(int id) { St.Belts.TryResolve(id, out int s); return St.Belts.Items[s]; }
    public Wall W(int id) { St.Walls.TryResolve(id, out int s); return St.Walls.Items[s]; }
    public string KindName(in Building b) => St.BuildingKindName(b.Kind);
    public string Stock(in Building b)
    {
        var parts = new List<string>();
        if (b.Stock != null) for (int i = 0; i < b.Stock.Length; i++) if (b.Stock[i] > 0) parts.Add(b.Stock[i] + " " + St.ItemName(i));
        if (b.Out != null) for (int i = 0; i < b.Out.Length; i++) if (b.Out[i] > 0) parts.Add("out " + b.Out[i] + " " + St.ItemName(i));
        return parts.Count == 0 ? "empty" : string.Join(", ", parts);
    }

    public int BeltCount() => St.Belts.Count;
    public int BeltItems() => St.BeltItems.Count;
    public int BeltItemsOn(int pieceId) => Belt(pieceId).ItemCount;
    public int BeltItemsOnRun(IEnumerable<int> ids) { int n = 0; foreach (var id in ids) if (St.Belts.TryResolve(id, out int s)) n += St.Belts.Items[s].ItemCount; return n; }
    public List<int> AllBeltIds() { var l = new List<int>(); for (int s = 0; s < St.Belts.High; s++) if (St.Belts.IsAlive(s)) l.Add(St.Belts.Items[s].Id); return l; }
    public List<int> AllWallIds() { var l = new List<int>(); for (int s = 0; s < St.Walls.High; s++) if (St.Walls.IsAlive(s)) l.Add(St.Walls.Items[s].Id); return l; }
    public List<int> AllBuildingIds(string kind = null) { var l = new List<int>(); for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && (kind == null || KindName(St.Buildings.Items[s]) == kind)) l.Add(St.Buildings.Items[s].Id); return l; }

    public int Enemies(string kind = null)
    {
        var e = St.Enemies; int n = 0;
        for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && (kind == null || St.EnemyKindName(e.Kind[s]) == kind)) n++;
        return n;
    }
    public int EnemiesWithEffect(Effects fx) { var e = St.Enemies; int n = 0; for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && (e.EffectBits[s] & (byte)fx) != 0) n++; return n; }
    public int Units(string kind = null)
    {
        var u = St.Units; int n = 0;
        for (int s = 0; s < u.High; s++) if (u.IsAlive(s) && !u.Special[s] && (kind == null || St.UnitKindName(u.Kind[s]) == kind)) n++;
        return n;
    }
    public int Stat(string k) => St.Stats.TryGetValue(k, out int v) ? v : 0;
    public int CountEvents(EventType t) => Events.Count(e => e.Type == (int)t);
    public int CountEventsSince(int from, EventType t) { int n = 0; for (int i = from; i < Events.Count; i++) if (Events[i].Type == (int)t) n++; return n; }

    // ----- placing helpers -----
    public static Vec2 V(float x, float y) => new Vec2(x, y);
    public int Place(string kind, Vec2 pos, int rot = 0, string what = null)
    {
        var r = Do(new PlaceBuilding(kind, pos, rot), what ?? $"place {kind} at {pos}");
        return r.Ok ? r.Id : 0;
    }
    public int PlaceOnNode(string kind, int nodeId, string what = null)
    {
        var n = NodeOf(nodeId);
        return Place(kind, Hollowtide.Game.Sim.SnapBuilding(n.Pos, 2f), 0, what ?? $"place {kind} on {St.NodeKindName(n.Kind)} at {n.Pos}");
    }
    public int BeltBetween(int fromId, int toId, string what = null)
    {
        var route = Sim.RouteBelt(fromId, toId);
        if (!route.Ok) { Say($"  route {fromId}->{toId}: {route.Reason}"); return 0; }
        var pts = new List<Vec2>(route.Points);
        var r = Do(new PlaceBelt(pts), what ?? $"auto belt {fromId}->{toId} ({pts.Count} points, {pts[0]} .. {pts[pts.Count - 1]})");
        return r.Ok ? r.Id : 0;
    }
    public int BeltLine(params float[] xy)
    {
        var pts = new List<Vec2>();
        for (int i = 0; i + 1 < xy.Length; i += 2) pts.Add(V(xy[i], xy[i + 1]));
        var r = Do(new PlaceBelt(pts), "belt " + string.Join(" ", pts));
        return r.Ok ? r.Id : 0;
    }
    public Result Wall(string kind, Vec2 a, Vec2 b)
    {
        var r = Do(new PlaceWall(a, b, kind), $"wall {kind} {a} -> {b}");
        if (r.Plan != null) Say("    plan: " + string.Join(", ", r.Plan.Select(p => (p.Status == WallPieceStatus.Ok ? (p.Gate ? "gate" : "piece") : p.Status + (p.Reason != null ? "(" + p.Reason + ")" : "")) + $" {p.From}->{p.To}")) + (r.Cost != null ? " cost " + string.Join(" ", r.Cost.Select(kv => kv.Value + " " + kv.Key)) : ""));
        return r;
    }
    public void Give(string item, int n) => Do(new DebugGive(item, n), $"give {n} {item}");
    public void GiveAll(int n = 200) { foreach (var it in new[] { "wood", "stone", "iron", "coal", "lapis", "copper", "silver", "arrow", "iron_arrow", "fire_arrow", "frost_crystal", "fire_pot", "ice_pot", "iron_ore" }) Sim.Apply(new DebugGive(it, n)); Say($"  gave {n} of everything"); }
    public void Phase(string p) => Do(new DebugSetPhase(p), "jump to " + p);
    public void Spawn(string kind, int count, int rift = -1) => Do(new DebugSpawnEnemy(kind, rift, count), $"spawn {count} {kind} at rift {rift}");
    public string HeroText() { var h = St.Hero; return $"hero {h.State} at {h.Pos} hp {h.Hp:0} carrying {h.StackCounts[0]} {(h.StackItems[0] >= 0 ? St.ItemName(h.StackItems[0]) : "-")} + {h.StackCounts[1]} {(h.StackItems[1] >= 0 ? St.ItemName(h.StackItems[1]) : "-")}"; }
    public int HeroCarried => St.Hero.StackCounts[0] + St.Hero.StackCounts[1];
    public string EnemyText() { var e = St.Enemies; var d = new SortedDictionary<string, int>(); for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) { var k = St.EnemyKindName(e.Kind[s]); d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1; } return d.Count == 0 ? "no enemies" : string.Join(", ", d.Select(kv => kv.Value + " " + kv.Key)); }
    public string Clock() => $"day {St.Clock.Day} {St.Clock.Phase} {St.Clock.SecondsLeftInPhase:0}s left, {St.Clock.Season}";
}
