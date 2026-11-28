using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (design, for his night 6): a night replayed from a saved state with the hero idle (none of his commands), and per enemy kind:
    /// sent, how many dealt damage, damage to towers, buildings and walls, shots fired, how many stood still (under 1 m in 20 s while not attacking),
    /// alive at dawn.
    /// </summary>
    public static class NightReport
    {
        public sealed class Row
        {
            public string Kind;
            public int Sent, Dealt, Shots, Idle, AliveAtDawn;
            public float ToTowers, ToBuildings, ToWalls;
            public List<string> IdleAt = new List<string>();
        }

        public static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        /// <summary>todayContent: today's content and map over his state (the bench resume); else the content he had.</summary>
        public static Hollowtide.Game.Sim Resume(string run, string state, bool todayContent, int rules, string newer = null, System.Action<ContentSet> tweak = null)
        {
            string his = Path.Combine(Replays, run + "-content");
            var savedMap = MapData.FromFile(Path.Combine(his, "maps", "abbey.json"));
            var bytes = File.ReadAllBytes(Path.Combine(Replays, run + "." + state + ".state"));
            Hollowtide.Game.Sim sim;
            if (todayContent)
            {
                string today = newer != null ? Path.Combine(Replays, newer) : Path.Combine(Fixtures.RepoRoot, "content");
                var cs = ContentSet.FromDirectory(today);
                tweak?.Invoke(cs);
                sim = Hollowtide.Game.Sim.ResumeState(MapData.FromFile(Path.Combine(today, "maps", "abbey.json")), cs, bytes,
                    TestGame.Options(so => { so.CrowdSpacingScale = 1f; so.SavedContent = ContentSet.FromDirectory(his); so.SavedMap = savedMap; }));
            }
            else sim = Hollowtide.Game.Sim.ResumeState(savedMap, ContentSet.FromDirectory(his), bytes, TestGame.Options(so => so.CrowdSpacingScale = 1f));
            sim.World.Rules = rules; sim.World.MarkFlowDirty();
            return sim;
        }

        /// <summary>Runs to the end of the next night (the hero and the player idle) and returns one row per enemy kind seen.</summary>
        public static List<Row> Night(Hollowtide.Game.Sim sim, ITestOutputHelper output, string label)
        {
            var w = sim.World; var t = sim.Content.Tables;
            var rows = new Dictionary<int, Row>();
            Row R(int kind) => rows.TryGetValue(kind, out var r) ? r : rows[kind] = new Row { Kind = t.Enemies[kind].Name };
            var seen = new HashSet<int>();
            var dealt = new HashSet<int>();
            var idle = new HashSet<int>();
            var kindOf = new Dictionary<int, int>();
            var windowStart = new Dictionary<int, (Vec2 at, int tick)>();
            var actedIn = new HashSet<int>();
            var hp = new Dictionary<int, float>();
            bool night = false;
            int window = 20 * SimTime.TicksPerSecond;
            for (int g = 0; g < 20 * 60 * 40; g++)
            {
                if (sim.State.Clock.Phase == Phase.Night) night = true;
                else if (night) break;
                // building and wall health before the tick, for the blasts (an explosion names no target)
                hp.Clear();
                for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b)) hp[w.Buildings.items[b].Id] = w.Buildings.items[b].Hp;
                for (int q = 0; q < w.Walls.High; q++) if (w.Walls.IsAlive(q)) hp[w.Walls.items[q].Id] = w.Walls.items[q].Hp;
                int was = sim.TickCount;
                var evs = sim.Tick().ToArray();
                if (sim.TickCount == was) break;
                if (!night) continue;
                foreach (var ev in evs)
                {
                    if (ev.Type == CoreEvents.EnemyShot) { R(ev.Kind).Shots++; actedIn.Add(ev.Id); }
                    if (ev.Type == CoreEvents.EnemyStruck || ev.Type == CoreEvents.EnemyShot || ev.Type == CoreEvents.FuseLit) actedIn.Add(ev.Id);
                    // a blow raises EnemyStruck (walls and buildings); a shot at a wall raises both, a shot at a building only EnemyShot
                    bool blow = ev.Type == CoreEvents.EnemyStruck || (ev.Type == CoreEvents.EnemyShot && Ids.Kind(ev.Other) == Ids.KindBuilding);
                    if (blow && ev.Amount > 0 && Ids.Kind(ev.Other) != Ids.KindUnit)
                    {
                        var r = R(ev.Kind);
                        if (Ids.Kind(ev.Other) == Ids.KindWall) r.ToWalls += ev.Amount;
                        else if (w.Buildings.TryResolve(ev.Other, out int bs) || hp.ContainsKey(ev.Other))
                        {
                            bool tower = bs >= 0 && w.Buildings.IsAlive(bs) && t.Buildings[w.Buildings.items[bs].Kind].Role == BuildingRole.Tower;
                            if (tower) r.ToTowers += ev.Amount; else r.ToBuildings += ev.Amount;
                        }
                        dealt.Add(ev.Id);
                    }
                    if (ev.Type == CoreEvents.Exploded)
                    {
                        var r = R(ev.Kind);
                        float sum = 0;
                        foreach (var kv in hp)
                        {
                            float now = 0;
                            if (w.Buildings.TryResolve(kv.Key, out int b2)) now = w.Buildings.items[b2].Hp;
                            else if (w.Walls.TryResolve(kv.Key, out int q2)) now = w.Walls.items[q2].Hp;
                            float lost = kv.Value - now;
                            if (lost <= 0) continue;
                            if (Ids.Kind(kv.Key) == Ids.KindWall) r.ToWalls += lost;
                            else if (b2 >= 0 && w.Buildings.IsAlive(b2) && t.Buildings[w.Buildings.items[b2].Kind].Role == BuildingRole.Tower) r.ToTowers += lost;
                            else r.ToBuildings += lost;
                            sum += lost;
                        }
                        if (sum > 0) dealt.Add(ev.Id);
                    }
                }
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s)) continue;
                    int id = w.Enemies.IdOf(s), kind = w.Enemies.kind[s];
                    if (seen.Add(id)) { R(kind).Sent++; kindOf[id] = kind; }
                    var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                    if (!windowStart.TryGetValue(id, out var st)) { windowStart[id] = (p, sim.TickCount); continue; }
                    if (sim.TickCount - st.tick < window) continue;
                    if (Vec2.Dist(p, st.at) < 1f && !actedIn.Contains(id) && idle.Add(id))
                        R(kind).IdleAt.Add($"({p.x:0},{p.y:0})");
                    windowStart[id] = (p, sim.TickCount);
                    actedIn.Remove(id);
                }
            }
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s)) R(w.Enemies.kind[s]).AliveAtDawn++;
            foreach (int id in dealt) if (kindOf.TryGetValue(id, out int k2)) R(k2).Dealt++;
            foreach (int id in idle) if (kindOf.TryGetValue(id, out int k3)) R(k3).Idle++;
            var order = new[] { "skeleton_catapult", "ram_carrier", "shield_husk", "exploder", "bone_archer", "runner", "bat" };
            var list = rows.Values.OrderBy(r => System.Array.IndexOf(order, r.Kind) < 0 ? 99 : System.Array.IndexOf(order, r.Kind)).ThenBy(r => r.Kind).ToList();
            output?.WriteLine($"{label}: night ended at tick {sim.TickCount}, day {sim.State.Clock.Day}");
            output?.WriteLine("kind | sent | dealt damage | to towers | to buildings | to walls | shots | idle | alive at dawn");
            foreach (var r in list)
                output?.WriteLine($"{r.Kind} | {r.Sent} | {r.Dealt} | {r.ToTowers:0} | {r.ToBuildings:0} | {r.ToWalls:0} | {r.Shots} | {r.Idle} | {r.AliveAtDawn}" + (r.IdleAt.Count > 0 ? "   idle at " + string.Join(" ", r.IdleAt.Take(8)) : ""));
            return list;
        }
    }
}
