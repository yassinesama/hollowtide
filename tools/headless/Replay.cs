using System.Linq;
using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// headless -- replay file.jsonl: a player's game from its command log (CommandLog), on the same map, ring and seed. Prints every
    /// refused command with its reason, then the layout (belt pieces with their links, forks, buildings) and the world hash.
    /// </summary>
    static class Replay
    {
        public static int Run(string content, string file)
        {
            var log = CommandLog.Read(File.ReadAllLines(file));
            foreach (var p in log.Problems) Console.WriteLine("UNREAD " + p);
            string mapPath = Path.IsPathRooted(log.Map) || File.Exists(log.Map) ? log.Map : Path.Combine(content, "maps", Path.GetFileName(log.Map));
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), log.Seed, new SimOptions { MaxRing = log.Ring, Tutorial = log.Tutorial, GuidedGame = log.GuidedGame, GuidedId = log.GuidedId, CrowdSpacingScale = 1f } /* the game's crowd spacing, as the bridge plays it */);
            sim.World.LegacyBeltJoins = log.LegacyBelts && Environment.GetEnvironmentVariable("REPLAY_NEWBELTS") != "1"; // a game begun before 12 Nov keeps the old belt joins (REPLAY_NEWBELTS=1: the new rule from the start)
            Console.WriteLine($"replay {file}: map {log.Map}, ring {log.Ring}, seed {log.Seed}, {log.Commands.Count} commands, written by sim {log.SimCommit ?? "unstamped"} content {log.ContentCommit ?? "unstamped"}, replayed by sim {SimBuild.Commit}");
            if (log.SimCommit != null && log.SimCommit != "dev" && SimBuild.Commit != "dev" && log.SimCommit != SimBuild.Commit) Console.WriteLine("WARNING: another sim wrote this log; check out that commit to replay it exactly");
            int refused = 0;
            // REPLAY_PROFILE=1 (12 Nov): time each part of the tick and print where it goes; REPLAY_UPTO=tick stops the replay there.
            bool profile = Environment.GetEnvironmentVariable("REPLAY_PROFILE") == "1";
            int.TryParse(Environment.GetEnvironmentVariable("REPLAY_UPTO"), out int upTo);
            sim.World.Profile = profile;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int after = 0;
            // REPLAY_CHECKS=1: before each tick, Check the next command of the log (as the game's preview ghosts do every frame), to see whether
            // a Check leaves anything behind in the sim: a replay with them should end on the same hash as one without.
            bool checks = Environment.GetEnvironmentVariable("REPLAY_CHECKS") == "1";
            bool saves = Environment.GetEnvironmentVariable("REPLAY_SAVES") == "1";
            int lastPhase = -1;
            // REPLAY_TRACE=x,y,r,t0,t1 (12 Nov): for each command between ticks t0 and t1, its result and every belt piece, junction and building
            // within r metres of x,y right after it (what the player's drawing did to the layout there).
            (Vec2 at, float r, int t0, int t1)? trace = null;
            var traceArg = Environment.GetEnvironmentVariable("REPLAY_TRACE");
            if (!string.IsNullOrEmpty(traceArg))
            {
                var a = traceArg.Split(',');
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                trace = (new Vec2(float.Parse(a[0], ci), float.Parse(a[1], ci)), float.Parse(a[2], ci), int.Parse(a[3]), int.Parse(a[4]));
            }
            foreach (var (tick, cmd) in log.Commands)
            {
                if (upTo > 0 && tick > upTo) break;
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running)
                {
                    if (checks) sim.Check(cmd);
                    if (saves)
                    {
                        // REPLAY_SAVES=1: what the game does while it runs: the text save every 10 s, the whole state at each dawn.
                        if (sim.TickCount % 200 == 0) sim.SaveText();
                        int phase = (int)sim.State.Clock.Phase;
                        if (phase == 0 && lastPhase > 0) sim.SaveState();
                        lastPhase = phase;
                    }
                    foreach (var e in sim.Tick())
                        if (e.Type == CoreEvents.ItemProduced) Made[e.Id] = (Made.TryGetValue(e.Id, out int n) ? n : 0) + (int)e.Amount;
                        else if (e.Type == CoreEvents.UnitMade) { Made[e.Other] = (Made.TryGetValue(e.Other, out int n) ? n : 0) + 1; UnitsMade.Add((e.Id, e.Kind, e.Other, sim.TickCount)); }
                    if (Lines && sim.TickCount % Every(sim.TickCount) == 0) Line(sim);
                }
                if (sim.Outcome != Outcome.Running) { after++; continue; } // the game ended here: what the log holds after it is not played (as the bridge does)
                var r = sim.Apply(cmd);
                if (!r.Ok) { refused++; Console.WriteLine($"t={tick / 20,5}s REFUSED {r.Reason}: {cmd}"); }
                if (trace != null && tick >= trace.Value.t0 && tick <= trace.Value.t1) Trace(sim, tick, cmd, r, trace.Value);
            }
            if (sim.Outcome == Outcome.Running) sim.Tick();
            if (Lines) Line(sim);
            if (profile)
            {
                double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                Console.WriteLine($"rebuilt: belt links {sim.World.Relinks} times, enemy roads {sim.World.FlowRefreshes} times, class roads built {sim.World.ClassBuilds}");
                for (int i = 0; i < sim.World.ClassTime.Length; i++) Console.WriteLine($"  road class {i}: wide radius {sim.World.ClassClearRadius(i):0.0}, {sim.World.ClassTime[i] * 1000.0 / System.Diagnostics.Stopwatch.Frequency / System.Math.Max(1, sim.World.FlowRefreshes):0.0} ms a rebuild");
                Console.WriteLine($"grid {sim.World.Grid.Width} x {sim.World.Grid.Height} cells of {sim.World.Grid.CellSize} m");
                Console.WriteLine($"profile: {sim.TickCount} ticks in {clock.Elapsed.TotalSeconds:0.0} s, {clock.Elapsed.TotalMilliseconds / System.Math.Max(1, sim.TickCount):0.000} ms a tick on average");
                for (int i = 0; i < sim.World.PhaseTime.Length; i++)
                    Console.WriteLine($"  {World.PhaseNames[i],-36} {sim.World.PhaseTime[i] * f / System.Math.Max(1, sim.TickCount):0.000} ms a tick");
            }
            if (after > 0) Console.WriteLine($"the run ended ({sim.Outcome}) at tick {sim.TickCount}; {after} later commands not played");
            Console.WriteLine($"{refused} refused of {log.Commands.Count}");
            Layout(sim);
            Where(sim, Environment.GetEnvironmentVariable("REPLAY_KIND"));
            if (Environment.GetEnvironmentVariable("REPLAY_MAKERS") == "1") Makers(sim);
            Around(sim, Environment.GetEnvironmentVariable("REPLAY_AROUND"));
            if (Environment.GetEnvironmentVariable("REPLAY_UNITS") == "1")
            {
                // REPLAY_UNITS=1: the living units by kind at the end (the hero not counted).
                var u = sim.World.Units;
                var count = new System.Collections.Generic.SortedDictionary<string, int>();
                for (int s = 0; s < u.High; s++)
                    if (u.IsAlive(s) && !u.Special[s]) { string n = sim.Content.Tables.Units[u.Kind[s]].Name; count[n] = (count.TryGetValue(n, out int c) ? c : 0) + 1; }
                Console.WriteLine("units:" + (count.Count == 0 ? " none" : string.Concat(count.Select(kv => $" {kv.Key} {kv.Value}"))));
                foreach (var m in UnitsMade)
                {
                    string where = u.TryResolve(m.id, out int us) ? $"now at ({u.X[us]:0.0}, {u.Y[us]:0.0}) hp {u.Hp[us]:0}" : "gone (died)";
                    string rally = sim.World.Buildings.TryResolve(m.by, out int bs) ? $", rally ({sim.World.Buildings.Items[bs].Rally.x:0.0}, {sim.World.Buildings.Items[bs].Rally.y:0.0})" : "";
                    Console.WriteLine($"  made {sim.Content.Tables.Units[m.kind].Name} {m.id} by {m.by} at t={m.tick / 20f:0.0}s, {where}{rally}");
                }
            }
            Console.WriteLine($"hash {sim.Hash():x16} after {sim.TickCount} ticks");
            return 0;
        }

        /// <summary>Per building id, how many items (or units) it made over the replay.</summary>
        static readonly System.Collections.Generic.Dictionary<int, int> Made = new System.Collections.Generic.Dictionary<int, int>();
        /// <summary>Every unit made over the replay: its id, kind, the building and the tick.</summary>
        static readonly System.Collections.Generic.List<(int id, int kind, int by, int tick)> UnitsMade = new System.Collections.Generic.List<(int, int, int, int)>();

        /// <summary>REPLAY_MAKERS=1: every maker and barracks at the end: its hopper, what it is making and how far, and when idle what it lacks.</summary>
        static void Makers(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            var t = sim.Content.Tables;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.Items[s];
                var k = t.Buildings[b.Kind];
                if (k.Role == BuildingRole.Extractor)
                {
                    // An extractor: its node, rate and what waits in its output.
                    string node = b.NodeSlot >= 0 && w.Nodes.IsAlive(b.NodeSlot) ? $"{t.Items[w.Nodes.Items[b.NodeSlot].Item]} purity {w.Nodes.Items[b.NodeSlot].Purity} {w.Nodes.Items[b.NodeSlot].SecondsPerItem} s an item" : "no node";
                    string waiting = "";
                    for (int i = 0; i < b.Out.Length; i++) if (b.Out[i] > 0) waiting += $" {t.Items[i]} {b.Out[i]}";
                    Console.WriteLine($"{k.Name} {b.Id} at ({b.Pos.x:0}, {b.Pos.y:0}) on {node}; made {(Made.TryGetValue(b.Id, out int mx) ? mx : 0)}; stall {b.Stall}; output{(waiting == "" ? " empty" : waiting)}");
                    continue;
                }
                if (k.Recipes == null || k.Recipes.Length == 0) continue;
                string hopper = "";
                for (int i = 0; i < b.Stock.Length; i++) if (b.Stock[i] > 0) hopper += $" {t.Items[i]} {b.Stock[i]}";
                // Worked out here from the building's own fields, so this report builds on older sims too (no State.BuildingJob there).
                string doing, lacks = "";
                if (b.Recipe >= 0)
                {
                    var rec = k.Recipes[b.Recipe];
                    doing = rec.UnitKind >= 0 ? $"making a {t.Units[rec.UnitKind].Name} {b.Progress * 100:0}%" : $"recipe {b.Recipe} {b.Progress * 100:0}%";
                }
                else
                {
                    doing = "idle (" + b.Stall + ")";
                    int best = -1, bestShort = int.MaxValue;
                    for (int r = 0; r < k.Recipes.Length; r++)
                    {
                        int sh = 0;
                        for (int i = 0; i < k.Recipes[r].In.Length; i++) sh += Math.Max(0, k.Recipes[r].InCount[i] - b.Stock[k.Recipes[r].In[i]]);
                        if (sh < bestShort) { bestShort = sh; best = r; }
                    }
                    if (best >= 0)
                        for (int i = 0; i < k.Recipes[best].In.Length; i++)
                        {
                            int sh = k.Recipes[best].InCount[i] - b.Stock[k.Recipes[best].In[i]];
                            if (sh > 0) lacks += $" {t.Items[k.Recipes[best].In[i]]} {sh}";
                        }
                    if (lacks != "") lacks = " lacks" + lacks;
                }
                string output = "";
                for (int i = 0; i < b.Out.Length; i++) if (b.Out[i] > 0) output += $" {t.Items[i]} {b.Out[i]}";
                Console.WriteLine($"{k.Name} {b.Id} at ({b.Pos.x:0}, {b.Pos.y:0}){(b.Wrecked ? " WRECKED" : b.Rising ? " RISING" : "")} hopper{(hopper == "" ? " empty" : hopper)}; output{(output == "" ? " empty" : output)}; made {(Made.TryGetValue(b.Id, out int mk) ? mk : 0)}; {doing}{lacks}");
            }
        }

        /// <summary>
        /// REPLAY_AROUND=-6,27,6: a text map of the cells within r of (x, y) at the end, north up. Per cell: # rock, ~ water, = ford (river ground),
        /// T tree or woods, B building, . ground with a road for walkers, , ground with no road; a digit over it is how many enemies stand there.
        /// After it, the walls round each cell that has one.
        /// </summary>
        static void Around(Hollowtide.Game.Sim sim, string at)
        {
            if (string.IsNullOrEmpty(at)) return;
            var p = at.Split(',');
            float cx = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), cy = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
            int r = p.Length > 2 ? int.Parse(p[2]) : 6;
            var w = sim.World;
            var g = w.Grid;
            int walker = sim.Content.Tables.FindEnemy("runner");
            int centre = g.CellOf(new Vec2(cx, cy)), ccx = centre % g.Width, ccy = centre / g.Width;
            var crowd = new int[g.Width * g.Height];
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s)) crowd[g.CellOf(new Vec2(w.Enemies.X[s], w.Enemies.Y[s]))]++;
            var walls = new System.Text.StringBuilder();
            Console.WriteLine($"around ({cx}, {cy}), cell {g.CellSize} m, x from {g.CellCentre(centre).x - r * g.CellSize} east, top row y {g.CellCentre(centre).y + r * g.CellSize}");
            for (int y = ccy + r; y >= ccy - r; y--)
            {
                var line = new System.Text.StringBuilder();
                for (int x = ccx - r; x <= ccx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= g.Width || y >= g.Height) { line.Append(' '); continue; }
                    int c = y * g.Width + x;
                    byte t = g.Terrain[c];
                    char ch = g.blocker[c] != 0 ? 'B' : t == Grid.Mountain ? '#' : t == Grid.Forest || g.tree[c] ? 'T' : g.Solid(c, false) ? '~'
                        : g.river[c] ? '=' : w.FieldAt(walker, c).Distance[c] == FlowField.Unreachable ? ',' : '.';
                    if (crowd[c] > 0) ch = crowd[c] > 9 ? '+' : (char)('0' + crowd[c]);
                    line.Append(ch);
                    for (int d = 0; d < 4; d++) { int n = w.Neighbour(c, d); if (n >= 0 && g.WallBetween(c, n) != 0) walls.Append($" ({x - ccx},{y - ccy}){"NESW"[d]}"); }
                }
                Console.WriteLine(line.ToString());
            }
            if (walls.Length > 0) Console.WriteLine("walls (cell offset, side):" + walls);
        }

        /// <summary>REPLAY_KIND=shield_husk: every living enemy of that kind at the end, where it stands, its ground and its road, and what closes each side of it.</summary>
        static void Where(Hollowtide.Game.Sim sim, string kind)
        {
            if (string.IsNullOrEmpty(kind)) return;
            var w = sim.World;
            var g = w.Grid;
            int only = kind == "*" ? -1 : sim.Content.Tables.FindEnemy(kind);   // * : every kind
            for (int s = 0; s < w.Enemies.High; s++)
            {
                if (!w.Enemies.IsAlive(s) || (only >= 0 && w.Enemies.Kind[s] != only)) continue;
                int k = w.Enemies.Kind[s];
                var p = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                int c = g.CellOf(p);
                var f = w.FieldAt(k, c);
                string sides = "";
                for (int d = 0; d < 4; d++)
                {
                    int n = w.Neighbour(c, d);
                    sides += n < 0 ? " edge" : $" {"NESW"[d]}:t{g.Terrain[n]}{(g.tree[n] ? "+tree" : "")}{(g.river[n] ? "+river" : "")}{(g.WallBetween(c, n) != 0 ? "+WALL" : "")}{(g.blocker[n] != 0 && g.blocker[n] != g.blocker[c] ? "+BUILDING" : "")}{(f.Distance[n] == FlowField.Unreachable ? "" : "+road")}";
                }
                Console.WriteLine($"{sim.Content.Tables.Enemies[k].Name} {w.Enemies.IdOf(s)} at ({p.x:0.0}, {p.y:0.0}) state {w.Enemies.State[s]} hp {w.Enemies.Hp[s]:0} terrain {g.Terrain[c]}{(g.river[c] ? " river" : "")} tree {(g.tree[c] ? 1 : 0)} road {(f.Distance[c] == FlowField.Unreachable ? "none" : f.Distance[c].ToString())} sides{sides}");
            }
        }

        /// <summary>REPLAY_LINES=1: a line every 1,000 ticks in the shape of the bridge proof's (unity/Logs/proof), to find where two runs part.</summary>
        static readonly bool Lines = Environment.GetEnvironmentVariable("REPLAY_LINES") == "1";
        /// <summary>REPLAY_EVERY=50 and REPLAY_FROM=4000: from that tick on, a line every 50 ticks instead of every 1,000 (to find where two runs part).</summary>
        static int Every(int tick)
        {
            int.TryParse(Environment.GetEnvironmentVariable("REPLAY_EVERY"), out int every);
            int.TryParse(Environment.GetEnvironmentVariable("REPLAY_FROM"), out int from);
            return every > 0 && tick >= from ? every : 1000;
        }

        static void Line(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            int enemies = 0, pile = 0;
            float enemySum = 0;
            for (int i = 0; i < w.Enemies.High; i++) if (w.Enemies.IsAlive(i)) { enemies++; enemySum += w.Enemies.X[i] + w.Enemies.Y[i] + w.Enemies.Hp[i] / w.Enemies.MaxHp[i]; }
            foreach (int count in sim.State.PileByItem) pile += count;
            var h = sim.State.Hero;
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "tick {0} {10} phase {1} hero {2:F3} {3:F3} hearth {4:F2} pile {5} enemies {6} {7:F3} walls {8} units {9}",
                sim.TickCount, (int)sim.State.Clock.Phase, h.Pos.x, h.Pos.y, sim.State.Hearthfire.Hp, pile, enemies, enemySum, w.Walls.Count, w.Units.Count, sim.Hash().ToString("x16")));
            if (Parts) Console.WriteLine("  parts " + sim.HashReport());
            // REPLAY_PILE=stone_arrow,arrow: those items' pile counts under each line.
            var pileItems = Environment.GetEnvironmentVariable("REPLAY_PILE");
            if (!string.IsNullOrEmpty(pileItems))
            {
                string s = "  pile";
                foreach (var name in pileItems.Split(',')) s += $" {name} {(sim.State.Pile.TryGetValue(name, out int n) ? n : 0)}";
                Console.WriteLine(s);
            }
        }

        /// <summary>REPLAY_PARTS=1: under each line, the hash of each part (Sim.HashReport), to see which part two runs differ in.</summary>
        static readonly bool Parts = Environment.GetEnvironmentVariable("REPLAY_PARTS") == "1";

        static void Trace(Hollowtide.Game.Sim sim, int tick, Command cmd, Result r, (Vec2 at, float r, int t0, int t1) tr)
        {
            var st = sim.State;
            var w = sim.World;
            Console.WriteLine($"--- t{tick} {cmd} => {(r.Ok ? "ok" : "REFUSED " + r.Reason)}{(r.Id != 0 ? " id " + r.Id : "")}");
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                if (Vec2.Dist(q.Pos, tr.at) > tr.r) continue;
                string next = q.NextType == BeltNext.None ? "open end" : q.NextType == BeltNext.Piece ? $"piece {w.BeltPieces.IdOf(q.NextSlot)} at {w.BeltPieces.Items[q.NextSlot].Pos}"
                    : q.NextType == BeltNext.Building ? $"{st.BuildingKindName(w.Buildings.Items[q.NextSlot].Kind)} {w.Buildings.Items[q.NextSlot].Id}" : q.NextType.ToString();
                Console.WriteLine($"    belt {w.BeltPieces.IdOf(p)} at {q.Pos} {q.From} > {q.To}, {q.ItemCount} items, into {next}");
            }
            for (int b = 0; b < w.Buildings.High; b++)
            {
                if (!w.Buildings.IsAlive(b)) continue;
                var x = w.Buildings.Items[b];
                if (Vec2.Dist(x.Pos, tr.at) > tr.r) continue;
                Console.WriteLine($"    {st.BuildingKindName(x.Kind)} {x.Id} at {x.Pos} rot {x.Rotation}, stall {x.Stall}, stock {x.StockTotal}");
            }
        }

        static void Layout(Hollowtide.Game.Sim sim)
        {
            var st = sim.State;
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                string next = q.NextType == BeltNext.None ? "open end" : q.NextType == BeltNext.Piece ? $"piece {w.BeltPieces.IdOf(q.NextSlot)}"
                    : q.NextType == BeltNext.Splitter ? $"fork {w.Splitters.IdOf(q.NextSlot)}" : q.NextType == BeltNext.Building ? $"{st.BuildingKindName(w.Buildings.Items[q.NextSlot].Kind)} {w.Buildings.Items[q.NextSlot].Id}" : q.NextType.ToString();
                Console.WriteLine($"belt {w.BeltPieces.IdOf(p)} {q.From} > {q.To}: {q.ItemCount} items, into {next}");
            }
            for (int s = 0; s < w.Splitters.High; s++)
            {
                if (!w.Splitters.IsAlive(s)) continue;
                var f = w.Splitters.Items[s];
                Console.WriteLine($"fork {w.Splitters.IdOf(s)} at {f.Pos}: {f.OutCount} belts out, into {f.IntoCount} buildings, {f.NextCount} forks after, fed {(f.Up >= 0 ? "yes" : "no")}, holds {(f.Held >= 0 ? st.ItemName(f.Held) : "nothing")}");
            }
            for (int b = 0; b < w.Buildings.High; b++)
            {
                if (!w.Buildings.IsAlive(b)) continue;
                var x = w.Buildings.Items[b];
                Console.WriteLine($"building {x.Id} {st.BuildingKindName(x.Kind)} at {x.Pos} rot {x.Rotation}{(x.Material > 0 ? " stone" : "")}{(x.Wrecked ? " WRECK" : "")} hp {x.Hp:0}/{x.MaxHp:0}, stall {x.Stall}{(sim.Content.Tables.Buildings[x.Kind].Role == BuildingRole.Tower ? $", arrows {st.Arrows(x)}" : "")}");
            }
        }
    }
}
