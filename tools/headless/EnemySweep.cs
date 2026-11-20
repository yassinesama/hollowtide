using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// enemy-sweep: "no enemy is ever stuck" (Yassine, 8 Nov night). On each map the generic bot plays day 1; at dusk the waves stop, the night is
    /// held, and one of every enemy kind that walks comes out of each rift in turn (a fresh game per rift, all kinds together). Each must reach the
    /// core (come within 8 m of it, or hurt it) or die within six minutes, and never stand still over 3 s while not hitting anything. Per map and
    /// rift: the kinds that failed, with the longest still and where the first stall was. Deterministic; the last line hashes it all.
    /// </summary>
    public static class EnemySweep
    {
        static readonly string[] Maps = { "first", "mountain-hold" }   /* 19 Nov: the equilibrium and generated maps were set aside (retired/maps) */;
        const int CapSeconds = 360;
        const float StallSeconds = 3f, ReachedMetres = 8f;

        public static int Run(string contentDir)
        {
            var set = ContentSet.FromDirectory(contentDir);
            ulong hash = 1469598103934665603UL;
            int bad = 0;
            Console.WriteLine($"enemy sweep: every walking enemy kind from each rift at night 1 after the generic bot's day 1; stall = still over {StallSeconds} s not hitting");
            foreach (var name in Maps)
            {
                var map = MapData.FromFile(Path.Combine(contentDir, "maps", name + ".json"));
                int rifts = Hollowtide.Game.Sim.Create(map, set, 1).State.Rifts.Count;
                for (int r = 0; r < rifts; r++)
                {
                    var lines = One(map, set, r, out int failed);
                    bad += failed;
                    Console.WriteLine($"{name,-15} rift {r}: {(failed == 0 ? "every kind reached the core or died, none stalled" : failed + " failed")}");
                    foreach (var l in lines) { Console.WriteLine("    " + l); hash = (hash ^ (ulong)l.GetHashCode()) * 1099511628211UL; }
                }
                // Every ford (his 23:05 game, 8 Nov: hounds stood still at Mountain hold's): every walking kind on both banks, as is, then with a
                // soldier standing in the ford and with a junction on it.
                foreach (var water in map.Water)
                    foreach (var ford in water.Fords)
                        foreach (var block in new[] { "open", "soldier", "junction" })
                        {
                            var lines = AtFord(map, set, ford, block, out int failed);
                            bad += failed;
                            Console.WriteLine($"{name,-15} ford ({ford.x}, {ford.y}) {block}: {(failed == 0 ? "every kind walked on or died, none stalled" : failed + " failed")}");
                            foreach (var l in lines) { Console.WriteLine("    " + l); hash = (hash ^ (ulong)l.GetHashCode()) * 1099511628211UL; }
                        }
            }
            Console.WriteLine(bad == 0 ? "no enemy stuck anywhere" : $"{bad} enemies stalled or never got there");
            Console.WriteLine($"enemy hash {hash:x16}");
            return 0;
        }

        sealed class Track { public int Id, Kind; public Vec2 Anchor; public int AnchorTick, LongestStill; public string FirstStall, End; }

        static List<string> One(MapData map, ContentSet set, int rift, out int failed)
        {
            var sim = Hollowtide.Game.Sim.Create(map, set, 1, new SimOptions { FireCannotGoOut = true });
            var bot = new Bot(sim, generic: true);
            while (sim.State.Clock.Phase == Phase.Day && sim.TickCount < 20 * 60 * 30) { bot.Step(); sim.Tick(); }
            sim.Apply(new DebugWaveMultiplier(0));
            var w = sim.World;
            var t = sim.Content.Tables;
            // Clear the night's own enemies so only the sweep's walk.
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && !t.Enemies[w.Enemies.Kind[s]].Stationary) w.Enemies.hp[s] = 0;
            sim.Tick();
            for (int k = 0; k < t.Enemies.Count; k++) if (!t.Enemies[k].Stationary) sim.Apply(new DebugSpawnEnemy(t.Enemies[k].Name, rift, 1));
            return Watch(sim, bot, CapSeconds, out failed);
        }

        /// <summary>
        /// A fresh night by one ford: every walking kind four tiles off it on each side (both banks and along the river), with the ford left open,
        /// a soldier standing in it, or a junction built on it. Two minutes: each must reach the core, die or walk on, never stand still over 3 s.
        /// </summary>
        static List<string> AtFord(MapData map, ContentSet set, Vec2 ford, string block, out int failed)
        {
            var sim = Hollowtide.Game.Sim.Create(map, set, 1, new SimOptions { FireCannotGoOut = true, IgnoreFog = true });
            var bot = new Bot(sim, generic: true);
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("Night"));
            sim.Tick();
            var w = sim.World;
            var t = sim.Content.Tables;
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && !t.Enemies[w.Enemies.Kind[s]].Stationary) w.Enemies.hp[s] = 0;
            if (block == "soldier") sim.Apply(new DebugSpawnUnit("knight", ford, 1));
            if (block == "junction") { sim.Apply(new DebugGive("wood", 50)); sim.Apply(new PlaceBuilding("belt_junction", ford, 0)); }
            sim.Tick();
            float off = 4 * GameContent.TileSize;
            foreach (var side in new[] { new Vec2(off, 0), new Vec2(-off, 0), new Vec2(0, off), new Vec2(0, -off) })
            {
                var at = ford + side;
                if (!w.Grid.InMap(at) || w.Grid.Solid(w.Grid.CellOf(at), false)) continue;
                for (int k = 0; k < t.Enemies.Count; k++) if (!t.Enemies[k].Stationary && !t.Enemies[k].Flies) w.SpawnEnemy(k, at, -1);
            }
            return Watch(sim, bot, 120, out failed);
        }

        /// <summary>Plays on, the night held, watching every walking enemy alive in the first 10 s: the ones that stalled or never got there.</summary>
        static List<string> Watch(Hollowtide.Game.Sim sim, Bot bot, int capSeconds, out int failed)
        {
            var w = sim.World;
            var t = sim.Content.Tables;
            var tracks = new Dictionary<int, Track>();
            var lines = new List<string>();
            failed = 0;
            for (int tick = 1; tick <= capSeconds * 20; tick++)
            {
                bot.Step();
                sim.Tick();
                if (sim.State.Clock.Phase != Phase.Night) sim.Apply(new DebugSetPhase("Night"));
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s)) continue;
                    int id = w.Enemies.IdOf(s);
                    if (!tracks.TryGetValue(id, out var tr))
                    {
                        if (tick > 20 * 10 || t.Enemies[w.Enemies.Kind[s]].Stationary) continue; // only the sweep's own, spawned in the first seconds
                        tr = tracks[id] = new Track { Id = id, Kind = w.Enemies.Kind[s], Anchor = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]), AnchorTick = tick };
                    }
                    if (tr.End != null) continue;
                    var pos = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                    if (Vec2.Dist(pos, w.GoalPos) <= ReachedMetres) { tr.End = "reached"; continue; }
                    if (Vec2.Dist(pos, tr.Anchor) > 0.3f || w.Enemies.State[s] == (byte)EnemyState.Attacking) { tr.Anchor = pos; tr.AnchorTick = tick; continue; }
                    int still = tick - tr.AnchorTick;
                    if (still > tr.LongestStill) tr.LongestStill = still;
                    if (still == (int)(StallSeconds * 20) + 1 && tr.FirstStall == null)
                        tr.FirstStall = $"t={tick / 20}s at ({pos.x:0.0}, {pos.y:0.0}) terrain {w.Grid.Terrain[w.Grid.CellOf(pos)]} road {(w.FieldAt(tr.Kind, w.Grid.CellOf(pos)).Distance[w.Grid.CellOf(pos)] == FlowField.Unreachable ? "none" : "yes")}";
                }
                foreach (var tr in tracks.Values) if (tr.End == null && !w.Enemies.TryResolve(tr.Id, out _)) tr.End = "died";
            }
            foreach (var tr in tracks.Values)
            {
                bool stalled = tr.LongestStill > StallSeconds * 20;
                if (capSeconds < CapSeconds && tr.End == null && !stalled) continue; // by a ford: walking on is enough
                if (tr.End != null && !stalled) continue;
                failed++;
                lines.Add($"{t.Enemies[tr.Kind].Name}: {tr.End ?? "never got there"}, longest still {tr.LongestStill / 20f:0.0} s{(tr.FirstStall != null ? ", first stall " + tr.FirstStall : "")}");
            }
            return lines;
        }
    }
}
