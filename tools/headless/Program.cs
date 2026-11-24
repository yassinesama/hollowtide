using System;
using System.Diagnostics;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// Usage (from the repo root):
    ///   dotnet run -c Release --project tools/headless              play a full run twice with the bot, print phases, compare hashes
    ///   dotnet run -c Release --project tools/headless -- run --seed 7 --ring 1
    ///   dotnet run -c Release --project tools/headless -- bench    2000 runners, 40 towers, belts, 1200 timed ticks
    ///   dotnet run -c Release --project tools/headless -- bosses   each boss alone against a basic and a late base: time to the core broken or the boss dead
    ///   dotnet run -c Release --project tools/headless -- difficulty   the generic bot on every map to night 9: the night the core fell, its lowest life per night, what hurt it most
    ///   dotnet run -c Release --project tools/headless -- check-maps   loads every map under content/maps at its own ring: ok or the error
    ///   dotnet run -c Release --project tools/headless -- necro-night  a necromancer night with a set defence (--towers holy_tower:2 --units knight:4,archer:4 --night 8): his health every 10 s
    /// Exit code 0 when everything held, 1 when determinism or the benchmark budget failed.
    /// </summary>
    public static class Program
    {
        static bool bossLane, stoneBox;
        static string mapFile;
        static int minutes = 10;

        public static int Main(string[] args)
        {
            string mode = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "run";
            ulong seed = 1;
            int ring = 3;
            string content = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--boss-lane") bossLane = true;
                if (args[i] == "--stone-box") stoneBox = true;
                if (args[i] == "--map" && i + 1 < args.Length) mapFile = args[++i];
                if (args[i] == "--minutes" && i + 1 < args.Length) minutes = int.Parse(args[++i]);
                if (args[i] == "--seed" && i + 1 < args.Length) seed = ulong.Parse(args[++i]);
                else if (args[i] == "--ring" && i + 1 < args.Length) ring = int.Parse(args[++i]);
                else if (args[i] == "--content" && i + 1 < args.Length) content = args[++i];
            }
            content = content ?? FindContent();
            try
            {
                if (mode == "bench") return Bench.Run(content, seed);
                if (mode == "night-bench") return NightBench.Run(content);
                if (mode == "bosses") return BossBench.Run(content);
                if (mode == "belt-bench" && args.Length > 2) return BeltBench.Run(args[1], args[2], args.Length > 3 && !args[3].StartsWith("--") ? int.Parse(args[3]) : 60);
                if (mode == "counters") return CounterBench.Run(content, args.Length > 1 && !args[1].StartsWith("--") ? args[1] : null);
                if (mode == "difficulty") return Difficulty.Run(content, args);
                if (mode == "tournament") return Tournament.Run(content, args);
                if (mode == "plan-play") return PlanSearch.Play(content, args);
                if (mode == "where") return WhereNeed.Run(content, args);   // 23 Nov: where a need would build, in order (WhereNeed.cs)
                if (mode == "bot-tests") return BotTests.Run(content, args);   // 23 Nov: one small scene per concept fault (BotTests.cs)
                if (mode == "plan-concepts") return PlanSearch.Concepts(content, args);   // 22 Nov: each concept of a plan bot off in turn (PlanBot.Concepts)
                if (mode == "plan-search") return PlanSearch.Search(content, args);
                if (mode == "sense") return PlanSearch.Sense(content, args);
                if (mode == "plan-films") return PlanSearch.Films(content, args);   // 21 Nov: films of the plan bots for the Replays menu   // 21 Nov: the sense rules over any bots (SenseRules.cs)   // 21 Nov: the base plan bot (PlanBot.cs)
                if (mode == "state-diff" && args.Length > 3) return StateDiff.Run(content, args[1], args[2], ulong.Parse(args[3]));
                if (mode == "state-types" && args.Length > 1)
                {
                    // 13 Nov evening (his Continue refused): the type table of a saved state, read only.
                    foreach (var n in Hollowtide.Game.Snapshot.TypeNames(System.IO.File.ReadAllBytes(args[1]))) System.Console.WriteLine(n);
                    return 0;
                }
                if (mode == "colossus-sweep") return ColossusSweep.Run(content);
                if (mode == "enemy-sweep") return EnemySweep.Run(content);
                if (mode == "boss-trace" && args.Length > 2) return BossBench.TraceOne(content, args[1], args[2], args.Length > 3 && !args[3].StartsWith("--") ? int.Parse(args[3]) : 120);
                if (mode == "check-maps") return CheckMaps(content);
                if (mode == "replay" && args.Length > 1 && Array.IndexOf(args, "--tickhash") > 0) return ReplayTickHash.Run(content, args);   // 24 Nov: the web proof's tick by tick hashes
                if (mode == "replay" && args.Length > 1) return Replay.Run(content, args[1]);
                if (mode == "inspect-save" && args.Length > 1) return Inspect.Run(content, args[1], args.Length > 2 && !args[2].StartsWith("--") ? args[2] : null);
                if (mode == "belt-golden" && args.Length > 2) return BeltGolden.Run(content, args[1], args[2], Array.IndexOf(args, "--bless") >= 0);
                if (mode == "sieve") return Sieve.Run(content, args.Length > 1 && !args[1].StartsWith("--") ? args[1] : null);
                if (mode == "necro-night") return NecroNight.Run(content, args);
                if (mode == "night-from-state") return NightFromState.Run(content, args);
                if (mode == "his-base") return HisNights.Base(content, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(args, a => a.EndsWith(".state"))));
                if (mode == "try-night" && args.Length > 2) return HisNights.Night(content, args[1], 600, args[2]);
                if (mode == "his-layout" && args.Length > 1) return StyleBase.Layout(content, args[1]);
                if (mode == "start-set" && args.Length > 1) return StartSetTool.Run(content, args);   // 19 Nov night: his save as the abbey's start set
                if (mode == "sight" && mapFile != null) return Sight.Run(content, MapPath(content, mapFile.EndsWith(".json") ? mapFile : mapFile + ".json"), args);   // 20 Nov: which towers see which points (rules 95)
                if (mode == "style-night" && args.Length > 3) return StyleBase.Night(content, args[1], args[2], args[3], args);
                // A map with an "endless" block is an equilibrium map; any other map is played like the first one, honest and full.
                if (mapFile != null && MapData.FromFile(MapPath(content, mapFile)).Endless != null) return Equilibrium.PlayTwice(content, mapFile, seed, minutes);
                return PlayTwice(content, seed, ring);
            }
            catch (Exception e)
            {
                Console.WriteLine("FAILED: " + e);
                return 1;
            }
        }

        /// <summary>Loads every map file at its own ring (its maxRing, or the full build) and prints ok or each problem on its own line. Exit 1 on any problem.</summary>
        static int CheckMaps(string content)
        {
            var set = ContentSet.FromDirectory(content);
            var files = new System.Collections.Generic.List<string>(Directory.GetFiles(Path.Combine(content, "maps"), "*.json"));
            files.Sort(StringComparer.Ordinal);
            files.RemoveAll(f => f.EndsWith("-design.json"));   // 16 Nov: the wave page's file sits in maps/ but is no map
            int bad = 0;
            foreach (var f in files)
            {
                try
                {
                    var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(f), set, 1);
                    // Ground roads per rift (separate when no 16 m plug blocks both); a rift with none fails the map.
                    var routes = sim.GroundRoutesPerRift();
                    var names = new System.Collections.Generic.List<string>();
                    bool cut = false;
                    for (int i = 0; i < routes.Length; i++) { names.Add($"{sim.State.Rifts[i].Name} {(routes[i] >= 8 ? "open" : routes[i].ToString())}"); if (routes[i] == 0) cut = true; }
                    if (cut) { bad++; Console.WriteLine($"ERROR  {f} (ring {sim.State.Ring}): a rift has no ground road to the fire; roads per rift: {string.Join(", ", names)}"); }
                    else Console.WriteLine($"ok     {f} (ring {sim.State.Ring}), roads per rift: {string.Join(", ", names)}");
                }
                catch (Exception e)
                {
                    bad++;
                    Console.WriteLine($"ERROR  {f}");
                    string msg = e is ContentException ? e.Message : e.ToString();
                    foreach (var line in msg.Split(new[] { "; " }, StringSplitOptions.None)) Console.WriteLine("       " + line);
                }
            }
            Console.WriteLine(bad == 0 ? $"all {files.Count} maps load" : $"{bad} of {files.Count} maps do not load");
            return bad == 0 ? 0 : 1;
        }

        /// <summary>A hash of every content file's bytes, in name order, so two people can tell whether they ran the same content.</summary>
        static ulong ContentFingerprint(string dir)
        {
            var files = new System.Collections.Generic.List<string>(Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories));
            files.Sort(StringComparer.Ordinal);
            var h = StateHash.Start();
            foreach (var f in files)
                foreach (byte b in File.ReadAllBytes(f)) h.Add((int)b);
            return h.Value;
        }

        static string FindContent()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "content", "buildings.json"))) d = d.Parent;
            if (d == null) throw new FileNotFoundException("content/ not found above " + AppContext.BaseDirectory);
            return Path.Combine(d.FullName, "content");
        }

        /// <summary>A map given as a path (absolute, or from where the tool runs), as maps/x.json, or as x.json under content/maps.</summary>
        static string MapPath(string content, string file)
        {
            if (Path.IsPathRooted(file) || File.Exists(file)) return Path.GetFullPath(file);
            return Path.Combine(content, file.StartsWith("maps/") ? file : Path.Combine("maps", file));
        }

        static int PlayTwice(string content, ulong seed, int ring)
        {
            Console.WriteLine($"Hollowtide headless run, map {(mapFile ?? "maps/first.json")}, seed {seed}, ring {ring}, boss lane {(bossLane ? "on" : "off")}, stone box {(stoneBox ? "on" : "off")}, content {content}");
            Console.WriteLine($"content fingerprint {ContentFingerprint(content):x16} (two runs compare only when this, the flags and the sim commit match)");
            Console.WriteLine("== the honest run: the bot plays until it wins or the fire goes out ==");
            int honest = PlayTwiceWith(content, seed, ring, fireCannotGoOut: false);
            Console.WriteLine();
            Console.WriteLine("== the full run: same bot, the fire cannot go out, so all the nights play (twelve with four seasons) ==");
            int full = PlayTwiceWith(content, seed, ring, fireCannotGoOut: true);
            return honest == 0 && full == 0 ? 0 : 1;
        }

        static int PlayTwiceWith(string content, ulong seed, int ring, bool fireCannotGoOut)
        {
            var sw = Stopwatch.StartNew();
            var (hash1, ticks1) = Play(content, seed, ring, print: true, fireCannotGoOut);
            double ms = sw.Elapsed.TotalMilliseconds;
            var (hash2, ticks2) = Play(content, seed, ring, print: false, fireCannotGoOut);
            Console.WriteLine($"run 1 hash {hash1:x16} after {ticks1} ticks ({ticks1 / 20 / 60} min {ticks1 / 20 % 60} s of game) in {ms:0} ms");
            Console.WriteLine($"run 2 hash {hash2:x16} after {ticks2} ticks");
            bool same = hash1 == hash2 && ticks1 == ticks2;
            Console.WriteLine(same ? "DETERMINISTIC: the two runs match" : "NOT DETERMINISTIC: the two runs differ");
            return same ? 0 : 1;
        }

        static (ulong hash, int ticks) Play(string content, ulong seed, int ring, bool print, bool fireCannotGoOut)
        {
            var map = MapData.FromFile(mapFile != null ? MapPath(content, mapFile) : Path.Combine(content, "maps", "first.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(content), seed, new SimOptions { MaxRing = ring, FireCannotGoOut = fireCannotGoOut });
            var bot = new Bot(sim, bossLane);
            bool boxDay1 = false, boxDay3 = false;
            int logged = 0;
            int maxTicks = 20 * 60 * 90; // a safety stop beyond twelve days (about 7 min each)
            while (sim.Outcome == Outcome.Running && sim.TickCount < maxTicks)
            {
                bot.Step();
                if (stoneBox)
                {
                    var clk = sim.State.Clock;
                    if (!boxDay1 && clk.Day == 1 && clk.Tick == 20 * 90) { boxDay1 = true; StoneBox(sim, print); }
                    if (!boxDay3 && clk.Day == 3 && clk.Phase == Phase.Day) { boxDay3 = true; StoneBox(sim, print); }
                }
                var events = sim.Tick();
                if (!print) continue;
                for (; logged < bot.Log.Count; logged++) Console.WriteLine("  bot " + bot.Log[logged]);
                if (sim.TickCount % (5 * SimTime.TicksPerSecond) == 0) PrintBosses(sim);
                if (Environment.GetEnvironmentVariable("BELT_TRACE") == "1" && sim.TickCount == 20 * 1100) BeltTrace(sim);
                if (Environment.GetEnvironmentVariable("HERO_TRACE") == "1" && sim.TickCount % (10 * SimTime.TicksPerSecond) == 0 && sim.State.Clock.Day == 1)
                    Console.WriteLine($"  hero t={sim.State.Clock.Tick / 20,4}s {sim.State.Hero.State} at {sim.State.Hero.Pos} carrying {sim.State.Hero.StackCount}, pile wood {sim.State.PileByItem[sim.State.ItemIndex("wood")]}");
                for (int i = 0; i < events.Length; i++)
                {
                    var e = events[i];
                    var st = sim.State;
                    string when = $"t={st.Clock.Tick / 20,4}s day {st.Clock.Day}";
                    switch ((EventType)e.Type)
                    {
                        case EventType.PhaseChanged:
                            // Dusk is only marked: the towers are reported at nightfall, after the dusk feeding, which is what the night starts with.
                            if ((Phase)e.Kind == Phase.Dusk) { Console.WriteLine($"{when} Dusk  {st.Clock.Season,-6} fire level {st.Hearthfire.Level} hp {st.Hearthfire.Hp:0}"); break; }
                            string towers = (Phase)e.Kind == Phase.Night ? "towers at nightfall" : "towers fed";
                            Console.WriteLine($"{when} {(Phase)e.Kind,-5} {st.Clock.Season,-6} pile {PileLine(st)} | fire level {st.Hearthfire.Level} hp {st.Hearthfire.Hp:0} | enemies alive {st.Enemies.Count} killed {st.Stats["enemiesKilled"]} | {towers} {FedLine(st)}");
                            break;
                        case EventType.SeasonChanged: Console.WriteLine($"{when} season turns to {st.SeasonName(e.Kind)}, lakes frozen {st.LakesFrozen}"); break;
                        case EventType.WaveStarted: Console.WriteLine($"{when} wave of {e.Other} from rift {e.Id:x}"); break;
                        case EventType.HearthfireLevel: Console.WriteLine($"{when} Hearthfire reaches level {e.Other}"); break;
                        case EventType.HeroDied: Console.WriteLine($"{when} hero died"); break;
                        case EventType.TowerFrozen: Console.WriteLine($"{when} {st.BuildingKindName(e.Kind)} frozen for {e.Amount:0} s at {e.Pos}"); break;
                        case EventType.HeroRespawned: Console.WriteLine($"{when} hero back at the fire"); break;
                        case EventType.BuildingDestroyed: Console.WriteLine($"{when} lost a {st.BuildingKindName(e.Kind)}"); break;
                        case EventType.WallDestroyed: Console.WriteLine($"{when} lost a {st.WallKindName(e.Kind)} wall at {e.Pos}"); break;
                        case EventType.HearthfireOut: Console.WriteLine($"{when} the Hearthfire went out"); break;
                        case EventType.RunWon: Console.WriteLine($"{when} RUN WON"); break;
                        case EventType.RunLost: Console.WriteLine($"{when} RUN LOST, at the fire: {EnemiesNear(st, st.Hearthfire.Pos, 6)}; on the way in (30 m): {EnemiesNear(st, st.Hearthfire.Pos, 30)}"); break;
                    }
                }
            }
            if (print)
            {
                var st = sim.State;
                Console.WriteLine($"end: {st.Outcome} on day {st.Clock.Day}, killed {st.Stats["enemiesKilled"]}, alive {st.Enemies.Count}, shots {st.Stats["shotsFired"]}, items made {st.Stats["itemsProduced"]}, buildings lost {st.Stats["towersLost"]}, spawns delayed {st.Stats["spawnsDelayed"]}, flow field refreshes {sim.World.Flow.Refreshes}");
            }
            return (sim.Hash(), sim.TickCount);
        }

        /// <summary>
        /// Scenario: a closed box of stone walls 6 m out round the fire (a gate wherever a belt crosses, since walls may not cross belts),
        /// paid for by the admin. It shows the time-cost rule: walkers must break a wall piece, and they pick the quickest to break.
        /// </summary>
        static void StoneBox(Hollowtide.Game.Sim sim, bool print)
        {
            sim.Apply(new DebugGive("stone", 400));
            sim.Apply(new DebugGive("wood", 100));
            var c = sim.State.Hearthfire.Pos;
            const int half = 6;
            int stone = 0, gates = 0, refused = 0;
            string wallKind = sim.Content.Tables.FindWall("stone") >= 0 ? "stone" : "palisade";
            string why = null;
            var corners = new[] { new Vec2(-half, -half), new Vec2(half, -half), new Vec2(half, half), new Vec2(-half, half) };
            for (int side = 0; side < 4; side++)
            {
                var a = c + corners[side];
                var b = c + corners[(side + 1) % 4];
                var dir = (b - a).Normalized;
                for (int m = 0; m < half * 2; m++)
                {
                    var p0 = a + dir * m;
                    var p1 = a + dir * (m + 1);
                    var r = sim.Apply(new PlaceWall(p0, p1, wallKind));
                    if (r.Ok) { stone++; continue; }
                    var mid = (p0 + p1) * 0.5f;
                    var g = sim.Apply(new PlaceWall(mid - dir * 1.5f, mid + dir * 1.5f, "gate"));
                    if (g.Ok) gates++; else { refused++; why = why ?? r.Reason + " then gate " + g.Reason; }
                }
            }
            if (print) Console.WriteLine($"  scenario: {wallKind} box round the fire, {stone} wall pieces, {gates} gates over belts, {refused} spots refused{(why != null ? " (first refusal: " + why + ")" : "")}");
        }

        /// <summary>One line per living boss every 5 seconds: where it is, its hit points, what hurts it.</summary>
        static void PrintBosses(Hollowtide.Game.Sim sim)
        {
            var st = sim.State;
            var e = st.Enemies;
            var t = sim.Content.Tables;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || !t.Enemy(e.Kind[s]).Boss) continue;
                var pos = new Vec2(e.X[s], e.Y[s]);
                Console.WriteLine($"t={st.Clock.Tick / 20,4}s day {st.Clock.Day} boss {st.EnemyKindName(e.Kind[s])} hp {e.Hp[s]:0} of {e.MaxHp[s]:0} at {pos}, {Vec2.Dist(pos, st.Hearthfire.Pos):0} m from the fire, towers in reach {TowersReaching(st, pos)}");
            }
        }

        static string TowersReaching(State st, Vec2 p)
        {
            var sb = new System.Text.StringBuilder();
            var b = st.Buildings;
            for (int s = 0; s < b.High; s++)
            {
                if (!b.IsAlive(s) || !st.IsTower(b.Items[s])) continue;
                var k = st.BuildingKindOf(b.Items[s]);
                float d = Vec2.Dist(b.Items[s].Pos, p);
                if (d <= k.Range && d >= k.MinRange) sb.Append(k.Name).Append(" (hopper ").Append(b.Items[s].StockTotal).Append(") ");
            }
            return sb.Length == 0 ? "none" : sb.ToString().TrimEnd();
        }

        /// <summary>Debug: every belt piece with its next link, items and whether it is stopped.</summary>
        static void BeltTrace(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var b = w.BeltPieces.Items[p];
                Console.WriteLine($"  piece {b.From} to {b.To} next {b.NextType} items {b.ItemCount} stopped {b.Stopped}");
            }
            for (int s = 0; s < w.Splitters.High; s++)
                if (w.Splitters.IsAlive(s)) Console.WriteLine($"  splitter {w.Splitters.Items[s].Pos} outs {w.Splitters.Items[s].OutCount} held {w.Splitters.Items[s].Held}");
        }

        static string EnemiesNear(State st, Vec2 p, float r)
        {
            var counts = new System.Collections.Generic.SortedDictionary<string, int>();
            var e = st.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || Vec2.Dist(new Vec2(e.X[s], e.Y[s]), p) > r) continue;
                string k = st.EnemyKindName(e.Kind[s]);
                counts[k] = counts.TryGetValue(k, out int n) ? n + 1 : 1;
            }
            var sb = new System.Text.StringBuilder();
            foreach (var kv in counts) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(' ');
            return sb.Length == 0 ? "none" : sb.ToString().TrimEnd();
        }

        static string PileLine(State st)
        {
            var p = st.PileByItem;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < p.Length; i++) if (p[i] != 0) sb.Append(st.ItemName(i)).Append(' ').Append(p[i]).Append(' ');
            return sb.Length == 0 ? "empty" : sb.ToString().TrimEnd();
        }

        static string FedLine(State st)
        {
            var sb = new System.Text.StringBuilder();
            var b = st.Buildings;
            for (int s = 0; s < b.High; s++)
                if (b.IsAlive(s) && st.IsTower(b.Items[s]))
                {
                    var t = b.Items[s];
                    string ammo = t.Ammo >= 0 ? st.ItemName(t.Ammo) : "nothing";
                    // A tower with an arrow store shows its arrows and tips, not the (empty) hopper.
                    string held = st.Arrows(t) > 0 ? $"arrows {st.Arrows(t)}" + (t.StockTotal > 0 ? $" +{t.StockTotal}" : "") : $"x{t.StockTotal}";
                    sb.Append($"{st.BuildingKindName(t.Kind).Replace("_tower", "")}@{t.Pos.x:0},{t.Pos.y:0} {(t.Wrecked ? "RUIN" : $"{t.FedPercent:0}% {ammo} {held}")}; ");
                }
            for (int s2 = 0; s2 < b.High; s2++)
            {
                if (!b.IsAlive(s2)) continue;
                var r = b.Items[s2];
                var kind = st.BuildingKindOf(r);
                if (kind.Role != BuildingRole.Refiner) continue;
                sb.Append($"{kind.Name}@{r.Pos.x:0},{r.Pos.y:0} in");
                for (int i = 0; i < r.Stock.Length; i++) if (r.Stock[i] > 0) sb.Append($" {st.ItemName(i)} {r.Stock[i]}");
                sb.Append(" out");
                for (int i = 0; i < r.Out.Length; i++) if (r.Out[i] > 0) sb.Append($" {st.ItemName(i)} {r.Out[i]}");
                sb.Append($" ({r.Stall}); ");
            }
            return sb.Length == 0 ? "none" : sb.ToString().TrimEnd();
        }
    }
}
