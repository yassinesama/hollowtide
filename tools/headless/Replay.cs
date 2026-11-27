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
    static partial class Replay
    {
        public static int Run(string content, string file)
        {
            var log = CommandLog.Read(File.ReadAllLines(file));
            foreach (var p in log.Problems) Console.WriteLine("UNREAD " + p);
            // 26 Nov (FTT-103): his game is played on the content it was written with (the log's content commit), so a replay after a content change
            // is still his game and his saved states load for the resync. REPLAY_CONTENT=live: today's content instead.
            if (log.ContentCommit != null && log.ContentCommit != "dev" && Environment.GetEnvironmentVariable("REPLAY_CONTENT") != "live")
            {
                var hisContent = HisNights.ContentAt(content, log.ContentCommit);
                if (hisContent != null) { content = hisContent; Console.WriteLine($"content of his game: {log.ContentCommit} ({hisContent})"); }
                else Console.WriteLine($"WARNING: content {log.ContentCommit} is not in git here, today's content plays");
            }
            string mapPath = Path.IsPathRooted(log.Map) || File.Exists(log.Map) ? log.Map : Path.Combine(content, "maps", Path.GetFileName(log.Map));
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), log.Seed, new SimOptions { MaxRing = log.Ring, Tutorial = log.Tutorial, GuidedGame = log.GuidedGame, GuidedId = log.GuidedId, CrowdSpacingScale = 1f, FireCannotGoOut = Environment.GetEnvironmentVariable("REPLAY_FIREON") == "1" } /* REPLAY_FIREON=1: the run never ends, for layouts past where a replay drifts; the game's crowd spacing, as the bridge plays it */);
            log.RulesOn(sim);                                               // 14 Nov: the rules the log was begun under (World.Rules)
            if (Environment.GetEnvironmentVariable("REPLAY_PEACE") == "1") { sim.Apply(new DebugWaveMultiplier(0)); sim.Apply(new DebugHeroGodMode(true)); }   // 14 Nov: no waves, his layout without his fights (past where a replay drifts)
            sim.World.LegacyBeltJoins = log.LegacyBelts && Environment.GetEnvironmentVariable("REPLAY_NEWBELTS") != "1"; // a game begun before 12 Nov keeps the old belt joins (REPLAY_NEWBELTS=1: the new rule from the start)
            // REPLAY_STATE=file (15 Nov): start from a state snapshot the game wrote beside the log (past where a replay from the start drifts);
            // the log's commands before its tick are skipped.
            var statePath = Environment.GetEnvironmentVariable("REPLAY_STATE");
            if (!string.IsNullOrEmpty(statePath))
            {
                var bytes = File.ReadAllBytes(statePath);
                int at = 0;
                for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                    if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
                if (at > 0) bytes = bytes.Skip(at).ToArray();
                var fromState = Hollowtide.Game.Sim.ResumeState(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), bytes, new SimOptions { MaxRing = log.Ring, CrowdSpacingScale = 1f, FireCannotGoOut = Environment.GetEnvironmentVariable("REPLAY_FIREON") == "1" });
                fromState.World.LegacyBeltJoins = sim.World.LegacyBeltJoins;
                sim = fromState;
                Console.WriteLine($"started from the state at tick {sim.TickCount}");
            }
            var nights = NightsAsked(log.Map); nights?.On(sim);           // FTT-343, Replay.Nights.cs: NIGHTS=<file>, one line per night
            Console.WriteLine($"replay {file}: map {log.Map}, ring {log.Ring}, seed {log.Seed}, {log.Commands.Count} commands, written by sim {log.SimCommit ?? "unstamped"} content {log.ContentCommit ?? "unstamped"}, replayed by sim {SimBuild.Commit}");
            if (log.SimCommit != null && log.SimCommit != "dev" && SimBuild.Commit != "dev" && log.SimCommit != SimBuild.Commit) Console.WriteLine("WARNING: another sim wrote this log; check out that commit to replay it exactly");
            int refused = 0;
            // REPLAY_PROFILE=1 (12 Nov): time each part of the tick and print where it goes; REPLAY_UPTO=tick stops the replay there.
            bool profile = Environment.GetEnvironmentVariable("REPLAY_PROFILE") == "1";
            int.TryParse(Environment.GetEnvironmentVariable("REPLAY_UPTO"), out int upTo);
            // REPLAY_RULESAT=tick,level (14 Nov): from that tick the game plays by that rules level (his layout under today's rules).
            int rulesAt = 0, rulesLevel = World.RulesNow;
            int.TryParse(Environment.GetEnvironmentVariable("REPLAY_NOCIRCLE"), out int noCircleAt);
            var rulesArg = Environment.GetEnvironmentVariable("REPLAY_RULESAT");
            if (!string.IsNullOrEmpty(rulesArg)) { var ra = rulesArg.Split(','); rulesAt = int.Parse(ra[0]); if (ra.Length > 1) rulesLevel = int.Parse(ra[1]); }
            sim.World.Profile = profile;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int after = 0;
            // REPLAY_CHECKS=1: before each tick, Check the next command of the log (as the game's preview ghosts do every frame), to see whether
            // a Check leaves anything behind in the sim: a replay with them should end on the same hash as one without.
            bool checks = Environment.GetEnvironmentVariable("REPLAY_CHECKS") == "1";
            bool saves = Environment.GetEnvironmentVariable("REPLAY_SAVES") == "1";
            int lastPhase = -1;
            var basesOut = Environment.GetEnvironmentVariable("REPLAY_BASES"); int basesDay = 0;
            if (!string.IsNullOrEmpty(basesOut)) File.WriteAllText(basesOut, ""); else basesOut = null;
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
            // REPLAY_COMPARE=1 (26 Nov, FTT-103, his 21:22 game drifted): the game keeps its whole state beside the log at each dusk and dawn
            // (<run>.<tick>.state); at each of those ticks the replay loads it and prints whether the two agree, and the parts that differ.
            // REPLAY_RESYNC=1: and the replay goes on from his state, not its own. His Mac game runs the rules on Unity's Mono, the replay on .NET;
            // the two round some float sums differently (his 21:22 game: bodies 8 millionths of a metre apart on day 1, a fight that tips on
            // night 2, a tower standing in his game and a ruin in the replay on day 7). From his own state at every dusk and dawn the gap never
            // grows past half a day. On by default for REPLAY_BASES (make his-bases: his base as he had it); REPLAY_RESYNC=0 turns it off.
            var resyncArg = Environment.GetEnvironmentVariable("REPLAY_RESYNC");
            bool resync = resyncArg == "1" || resyncArg == "self" || (resyncArg != "0" && basesOut != null);
            var compare = Environment.GetEnvironmentVariable("REPLAY_COMPARE") == "1" || resync ? StateFiles(file) : null;
            // and between states, the counts his game's perf log sampled every few seconds (enemies, projectiles, belt items, buildings, units)
            var samples = Environment.GetEnvironmentVariable("REPLAY_COMPARE") == "1" ? Samples(file) : null; int countsShown = 0;
            int statesSame = 0, statesApart = 0;
            var ourRefusals = new System.Collections.Generic.List<string>();
            Hollowtide.View.SnapshotFiller filler = null; Hollowtide.Bridge.RenderSnapshot snap = null;
            if (samples != null)
            {
                var limits = Directory.GetFiles(content, "*.json").ToDictionary(f => Path.GetFileName(f), File.ReadAllText);
                snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.FromLimits(limits, false));
                filler = new Hollowtide.View.SnapshotFiller(sim);
            }
            void Compare()
            {
                if (samples != null && samples.TryGetValue(sim.TickCount, out var hisCounts) && countsShown < 8)
                {
                    filler.Fill(snap);   // the same picture the game's perf log counts from
                    int[] ours = { snap.Enemies.High, snap.ProjectileCount, snap.BeltItemCount, snap.BuildingCount, snap.Units.High };
                    if (!ours.SequenceEqual(hisCounts)) { countsShown++; Console.WriteLine($"COUNTS tick {sim.TickCount} (enemies, projectiles, belt items, buildings, units): his {string.Join(" ", hisCounts)}, replay {string.Join(" ", ours)}"); }
                }
                if (compare == null || !compare.TryGetValue(sim.TickCount, out var statePath)) return;
                compare.Remove(sim.TickCount);
                // REPLAY_RESYNC=self: goes on from its OWN state saved and loaded at those ticks, to prove a load adds no gap of its own
                var bytes = resyncArg == "self" ? sim.SaveState() : File.ReadAllBytes(statePath);
                var his = Hollowtide.Game.Sim.ResumeState(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), bytes, new SimOptions { MaxRing = log.Ring, CrowdSpacingScale = 1f });
                var a = his.HashReport().Split('\n'); var b = sim.HashReport().Split('\n');
                var differ = Enumerable.Range(0, Math.Max(a.Length, b.Length)).Where(i => (i < a.Length ? a[i] : "") != (i < b.Length ? b[i] : "")).ToList();
                Console.WriteLine($"COMPARE tick {sim.TickCount} day {sim.State.Clock.Day} phase {sim.State.Clock.Phase}: {(differ.Count == 0 ? "same" : differ.Count + " parts differ")}");
                foreach (int i in differ.Take(12)) Console.WriteLine($"  his:    {(i < a.Length ? a[i] : "(none)")}\n  replay: {(i < b.Length ? b[i] : "(none)")}");
                if (differ.Count > 0) EnemyGap(his, sim);
                if (differ.Count == 0) statesSame++; else statesApart++;
                if (!resync) return;
                his.World.LegacyBeltJoins = sim.World.LegacyBeltJoins;
                his.World.Rules = sim.World.Rules;
                sim = his;
                nights?.On(sim);                                            // his game played with the count off
                if (filler != null) filler = new Hollowtide.View.SnapshotFiller(sim);
                Console.WriteLine($"RESYNC at tick {sim.TickCount}: on from his state");
            }
            foreach (var (tick, cmd) in log.Commands)
            {
                if (upTo > 0 && tick > upTo) break;
                if (tick < sim.TickCount) continue;                         // before a state it started from
                if (rulesAt > 0 && tick >= rulesAt) sim.World.Rules = rulesLevel;
                // REPLAY_NOCIRCLE=tick (14 Nov evening): from that tick the build circle is off, where a rebuilt layout's hero stands elsewhere than his did.
                if (noCircleAt > 0 && tick >= noCircleAt) { sim.Apply(new DebugBuildRadius(0)); noCircleAt = 0; }
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running)
                {
                    Compare();
                    if (checks) sim.Check(cmd);
                    if (saves)
                    {
                        // REPLAY_SAVES=1: what the game does while it runs: the text save every 10 s, the whole state at each dawn.
                        if (sim.TickCount % 200 == 0) sim.SaveText();
                        int phase = (int)sim.State.Clock.Phase;
                        if (phase == 0 && lastPhase > 0) sim.SaveState();
                        lastPhase = phase;
                    }
                    // REPLAY_BASES=file (22 Nov, bot-rules): his base as it meets each night (the end of dusk) as one his-layout line (his saves do not load on a newer sim)
                    if (basesOut != null && sim.State.Clock.Phase == Phase.Night && sim.State.Clock.Day > basesDay) { basesDay = sim.State.Clock.Day; var lay = StyleBase.LayoutOf(sim); lay["tick"] = sim.TickCount; lay["hard"] = new Newtonsoft.Json.Linq.JArray(SenseRules.CheckHard(sim, sim.State.Clock.Day, SenseRules.LiveRifts(sim, mapPath))); File.AppendAllText(basesOut, lay.ToString(Newtonsoft.Json.Formatting.None) + "\n"); }
                    var tickEvents = sim.Tick();
                    nights?.After(sim, tickEvents);
                    if (NecroTrace.On || NecroTrace.Mill) NecroTrace.After(sim, tickEvents);   // 26 Nov, FTT-261: REPLAY_NECRO=1
                    foreach (var e in tickEvents)
                        if (e.Type == CoreEvents.ItemProduced) Made[e.Id] = (Made.TryGetValue(e.Id, out int n) ? n : 0) + (int)e.Amount;
                        else if (e.Type == CoreEvents.UnitMade) { Made[e.Other] = (Made.TryGetValue(e.Other, out int n) ? n : 0) + 1; UnitsMade.Add((e.Id, e.Kind, e.Other, sim.TickCount)); }
                    if (Lines && sim.TickCount % Every(sim.TickCount) == 0) Line(sim);
                }
                if (sim.Outcome != Outcome.Running) { after++; continue; } // the game ended here: what the log holds after it is not played (as the bridge does)
                Compare();                                                  // a state written at this very tick was written before its commands
                var r = sim.Apply(cmd);
                if (!r.Ok) { refused++; Console.WriteLine($"t={tick / 20,5}s REFUSED {r.Reason}: {cmd}"); ourRefusals.Add($"{tick} {cmd.GetType().Name} {r.Reason}"); }
                if (trace != null && tick >= trace.Value.t0 && tick <= trace.Value.t1) Trace(sim, tick, cmd, r, trace.Value);
            }
            if (sim.Outcome == Outcome.Running) { var lastEvents = sim.Tick(); nights?.After(sim, lastEvents); }   // a lost night ends the game here too (the tick is played with no night file too)
            // 26 Nov, monsters-mill: REPLAY_MILL=1 with REPLAY_UPTO past the log's last command plays on with nobody at the controls to that tick (his screenshot came after his last command)
            while (NecroTrace.Mill && upTo > 0 && sim.TickCount < upTo && sim.Outcome == Outcome.Running) NecroTrace.After(sim, sim.Tick());
            // REPLAY_PROBE=file (13 Nov evening, the belt batch): each line of the file is a command line as the log writes them ({"tick":..,"cmd":..,"args":..});
            // at the end of the replay (REPLAY_UPTO), each is Checked and its answer printed: reason, points, and every tile the preview lists.
            var probe = Environment.GetEnvironmentVariable("REPLAY_PROBE");
            if (!string.IsNullOrEmpty(probe))
            {
                var lines = new System.Collections.Generic.List<string> { File.ReadLines(file).First() };
                lines.AddRange(File.ReadAllLines(probe).Where(l => l.Trim().Length > 0));
                foreach (var (_, pc) in CommandLog.Read(lines.ToArray()).Commands)
                {
                    var pr = sim.Check(pc);
                    Console.WriteLine($"PROBE {pc}: {(pr.Ok ? "ok" : "refused " + pr.Reason)}");
                    if (pr.Points != null) Console.WriteLine("  points " + string.Join(" ", pr.Points.Select(p => $"({p.x:0.0},{p.y:0.0})")));
                    if (pr.Tiles != null) foreach (var t in pr.Tiles) Console.WriteLine($"  tile ({t.Pos.x:0.0},{t.Pos.y:0.0}) from {t.FromSide} to {t.ToSide}{(t.IsNew ? " new" : "")}{(t.Bridge ? " bridge" : "")}{(t.OpenEnd ? " open" : "")}");
                    if (pc is PlaceBelt pb && pb.Points.Count >= 2)
                    {
                        var route = sim.RouteBeltPoints(pb.Points[0], pb.Points[pb.Points.Count - 1]);
                        Console.WriteLine($"  RouteBeltPoints: {(route.Ok ? "ok" : "refused " + route.Reason)}{(route.Points != null ? " " + string.Join(" ", route.Points.Select(p => $"({p.x:0.0},{p.y:0.0})")) : "")}");
                        var w = sim.World;
                        for (int k = 1; k < pb.Points.Count; k++)
                        {
                            var a = pb.Points[k - 1]; var b = pb.Points[k];
                            int n = (int)Math.Round(Vec2.Dist(a, b));
                            for (int s = 0; s <= n; s++)
                            {
                                var p = a + (b - a) * (n == 0 ? 0 : s / (float)n);
                                int c = w.Grid.CellOf(p);
                                Console.WriteLine($"  under ({p.x:0.0},{p.y:0.0}): belt out {w.TileOut(c)}, building {w.BuildingOn(c)}, fork {w.ForkOn(c)}, tree {w.Grid.tree[c]}, empty {w.TileEmpty(c)}");
                            }
                        }
                    }
                }
            }
            // REPLAY_LINKS=x,y: the building standing there, its idle reason, ways out and every belt link the game lists for it (several: x,y;x,y).
            var linksAll = Environment.GetEnvironmentVariable("REPLAY_LINKS");
            if (!string.IsNullOrEmpty(linksAll)) foreach (var linksAt in linksAll.Split(';'))
            {
                var xy = linksAt.Split(',');
                var lat = new Vec2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
                int bs = sim.World.BuildingOn(sim.World.Grid.CellOf(lat));
                if (bs < 0) Console.WriteLine($"LINKS nothing at {lat}");
                else
                {
                    var b = sim.World.Buildings.Items[bs];
                    Console.WriteLine($"LINKS {sim.Content.Tables.Buildings[b.Kind].Name} {b.Id} at {b.Pos} rot {b.Rotation}: idle {b.Idle}, out total {b.OutTotal}, ways out {b.OutWayCount}, stock {b.Stock}");
                    foreach (var l in sim.BuildingLinks(b.Id)) Console.WriteLine($"  link {(l.Out ? "out" : "in")} side {"NESW"[l.Side]} to {l.OtherKind} {l.OtherId}");
                    for (int s = 0; s < 4; s++) Console.WriteLine($"  gives on {"NESW"[s]}: {sim.World.GivesOn(bs, s)}");
                }
            }
            // REPLAY_JUNCTIONS=1 (13 Nov evening, "I can't build the router"): a junction Checked on every belt tile; each refusal with its tile and what is round it.
            if (Environment.GetEnvironmentVariable("REPLAY_JUNCTIONS") == "1")
            {
                var w = sim.World;
                int tried = 0, refusedJ = 0;
                for (int c = 0; c < w.Grid.CellCount; c++)
                {
                    if (w.TileOut(c) < 0) continue;
                    tried++;
                    var at = w.Grid.CellCentre(c);
                    var jr = sim.Check(new PlaceBuilding(CommandLog.Junction, at, 0));
                    if (jr.Ok || jr.Reason.StartsWith("not_enough")) continue;
                    refusedJ++;
                    var round = new System.Collections.Generic.List<string>();
                    for (int s = 0; s < 4; s++) { int n = w.Neighbour(c, s); if (n >= 0) round.Add($"{"NESW"[s]}:{(w.BuildingOn(n) >= 0 ? sim.Content.Tables.Buildings[w.Buildings.Items[w.BuildingOn(n)].Kind].Name : w.TileOut(n) >= 0 ? "belt>" + "NESW"[w.TileOut(n)] : "-")}"); }
                    Console.WriteLine($"JUNCTION ({at.x:0.0},{at.y:0.0}) belt>{"NESW"[w.TileOut(c)]} refused {jr.Reason}; round {string.Join(" ", round)}");
                }
                Console.WriteLine($"junctions: {refusedJ} refused of {tried} belt tiles");
            }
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
            Hollowtide.Headless.StepSplit.Print(sim);
            if (after > 0) Console.WriteLine($"the run ended ({sim.Outcome}) at tick {sim.TickCount}; {after} later commands not played");
            Console.WriteLine($"{refused} refused of {log.Commands.Count}");
            if (nights != null) Console.WriteLine($"nights: {nights.Written} written to {Environment.GetEnvironmentVariable("REPLAY_NIGHTS")}");
            if (compare != null) Console.WriteLine($"his saved states: {statesSame} the same as the replay, {statesApart} apart{(resync ? " (each time the replay went on from his)" : "")}, {compare.Count} not reached");
            if (compare != null) SameRefusals(file, ourRefusals);
            Layout(sim);
            Where(sim, Environment.GetEnvironmentVariable("REPLAY_KIND"));
            if (Environment.GetEnvironmentVariable("REPLAY_MAKERS") == "1") Makers(sim);
            Around(sim, Environment.GetEnvironmentVariable("REPLAY_AROUND"));
            // REPLAY_NODES=x,y,r (14 Nov, "no tree visible there"): every node within r metres of x,y: id, kind, centre, radius, what is left, a camp on it.
            var nodesAt = Environment.GetEnvironmentVariable("REPLAY_NODES");
            if (!string.IsNullOrEmpty(nodesAt))
            {
                var a = nodesAt.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                var w = sim.World;
                for (int s = 0; s < w.Nodes.High; s++)
                {
                    if (!w.Nodes.IsAlive(s)) continue;
                    var n = w.Nodes.items[s];
                    if (Vec2.Dist(n.Pos, new Vec2(a[0], a[1])) > a[2]) continue;
                    Console.WriteLine($"NODE {w.Nodes.IdOf(s)} {(n.Kind >= 0 ? sim.Content.Tables.Items[n.Kind] : "none")} at ({n.Pos.x:0.00},{n.Pos.y:0.00}) radius {n.Radius:0.00} remaining {n.Remaining:0.0} camp {n.OccupiedBy}");
                }
            }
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
            Console.WriteLine("parts " + sim.HashReport());   // FTT-343: which part two replays differ in (BotTests.ReplayNights.cs)
            return 0;
        }

        /// <summary>REPLAY_COMPARE: how far apart the enemies of two games are: alive in one only, and the largest gap in place and life.</summary>
        static void EnemyGap(Hollowtide.Game.Sim his, Hollowtide.Game.Sim sim)
        {
            var e = his.World.Enemies; var f = sim.World.Enemies;
            int onlyHis = 0, onlyReplay = 0, both = 0; float far = 0, life = 0; int farId = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                int id = e.IdOf(s);
                if (!f.TryResolve(id, out int t)) { onlyHis++; continue; }
                both++;
                float d = Math.Max(Math.Abs(e.X[s] - f.X[t]), Math.Abs(e.Y[s] - f.Y[t]));
                if (d > far) { far = d; farId = id; }
                life = Math.Max(life, Math.Abs(e.Hp[s] - f.Hp[t]));
            }
            for (int s = 0; s < f.High; s++) if (f.IsAlive(s) && !e.TryResolve(f.IdOf(s), out _)) onlyReplay++;
            // the bodies on the ground count in the enemies part too: where each fell, in order
            var hc = his.World.Corpses; var rc = sim.World.Corpses; float bodyGap = 0, timeGap = 0;
            for (int i = 0; i < Math.Min(hc.Count, rc.Count); i++) { bodyGap = Math.Max(bodyGap, Vec2.Dist(hc[i].Pos, rc[i].Pos)); timeGap = Math.Max(timeGap, Math.Abs(hc[i].SecondsLeft - rc[i].SecondsLeft)); }
            Console.WriteLine(System.FormattableString.Invariant($"  bodies: his {hc.Count}, replay {rc.Count}; largest gap where they fell {bodyGap:G6} m, in time left {timeGap:G6} s"));
            // the buildings: the first few that differ in life, stock, output or work done
            var hb = his.World.Buildings; var rb = sim.World.Buildings; int shown = 0;
            for (int s = 0; s < hb.High && shown < 4; s++)
            {
                if (!hb.IsAlive(s)) continue;
                var x = hb.Items[s];
                if (!rb.TryResolve(x.Id, out int t)) { Console.WriteLine($"  building {x.Id} only in his"); shown++; continue; }
                var y = rb.Items[t];
                if (x.Hp == y.Hp && x.StockTotal == y.StockTotal && x.OutTotal == y.OutTotal && x.Progress == y.Progress && x.Wrecked == y.Wrecked) continue;
                shown++;
                Console.WriteLine(System.FormattableString.Invariant($"  building {x.Id} {his.State.BuildingKindName(x.Kind)}: his hp {x.Hp:G7} stock {x.StockTotal} out {x.OutTotal} work {x.Progress:G7}{(x.Wrecked ? " ruin" : "")}; replay hp {y.Hp:G7} stock {y.StockTotal} out {y.OutTotal} work {y.Progress:G7}{(y.Wrecked ? " ruin" : "")}"));
            }
            Console.WriteLine(System.FormattableString.Invariant($"  enemies: {both} in both, {onlyHis} only in his, {onlyReplay} only in the replay; largest gap {far:G6} m (enemy {farId}), life {life:G6}"));
        }

        /// <summary>
        /// The orders the rules refused in his game (run.refused.jsonl, "from": "sim") against the replay's: tick, order and reason. The same list
        /// says he and the replay lived the same game; each order refused in only one is printed (his day 7 upgrade: "no iron" in his, "a ruin" in a
        /// drifted replay).
        /// </summary>
        static void SameRefusals(string runLog, System.Collections.Generic.List<string> ours)
        {
            string path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(runLog)), Path.GetFileNameWithoutExtension(runLog) + ".refused.jsonl");
            if (!File.Exists(path)) return;
            var his = new System.Collections.Generic.List<string>();
            foreach (var line in File.ReadLines(path))
            {
                var o = Newtonsoft.Json.Linq.JObject.Parse(line);
                if ((string)o["from"] == "sim") his.Add($"{(int)o["tick"]} {(string)o["tried"]} {(string)o["reason"]}");
            }
            // one for one: four towers refused "no iron" at the same tick are four lines, matched four times
            var onlyOurs = new System.Collections.Generic.List<string>(ours); var onlyHis = new System.Collections.Generic.List<string>();
            foreach (var s in his) if (!onlyOurs.Remove(s)) onlyHis.Add(s);
            Console.WriteLine($"refused orders: {his.Count} in his game, {ours.Count} in the replay, {his.Count - onlyHis.Count} in both{(onlyHis.Count + onlyOurs.Count == 0 ? ": the same game" : "")}");
            foreach (var s in onlyHis.Take(10)) Console.WriteLine($"  only his:    t={int.Parse(s.Split(' ')[0]) / 20}s {s}");
            foreach (var s in onlyOurs.Take(10)) Console.WriteLine($"  only replay: t={int.Parse(s.Split(' ')[0]) / 20}s {s}");
        }

        /// <summary>The counts in the samples of the perf log beside a run log (run.perf.jsonl), by tick: enemies, projectiles, belt items, buildings, units.</summary>
        static System.Collections.Generic.Dictionary<int, int[]> Samples(string runLog)
        {
            var found = new System.Collections.Generic.Dictionary<int, int[]>();
            string perf = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(runLog)), Path.GetFileNameWithoutExtension(runLog) + ".perf.jsonl");
            if (!File.Exists(perf)) return found;
            foreach (var line in File.ReadLines(perf))
            {
                var o = Newtonsoft.Json.Linq.JObject.Parse(line);
                if ((string)o["kind"] != "sample") continue;
                found[(int)o["tick"]] = new[] { (int)o["enemies"], (int)o["projectiles"], (int)o["belt_items"], (int)o["buildings"], (int)o["units"] };
            }
            return found;
        }

        /// <summary>The state files the game wrote beside a run log, by tick: run.jsonl gives run.&lt;tick&gt;.state.</summary>
        static System.Collections.Generic.Dictionary<int, string> StateFiles(string runLog)
        {
            var found = new System.Collections.Generic.Dictionary<int, string>();
            string stem = Path.GetFileNameWithoutExtension(runLog);
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(runLog)), stem + ".*.state"))
                if (int.TryParse(Path.GetFileNameWithoutExtension(f).Substring(stem.Length + 1), out int t)) found[t] = f;
            return found;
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
            // 14 Nov: the floor levels too (digit = level, r = ramp), for cliffs.
            Console.WriteLine("levels:");
            for (int y = ccy + r; y >= ccy - r; y--)
            {
                var line = new System.Text.StringBuilder();
                for (int x = ccx - r; x <= ccx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= g.Width || y >= g.Height) { line.Append(' '); continue; }
                    int c = y * g.Width + x;
                    line.Append(g.ramp[c] ? 'r' : (char)('0' + System.Math.Min(9, (int)g.level[c])));
                }
                Console.WriteLine(line.ToString());
            }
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
