using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// headless inspect-save save.txt [save.txt.state]: a player's save as it stands (the state when it loads, else the command log played back),
    /// then every tower: kind, light and why, stall, hold fire, ammo held and what it takes; every belt piece that ends in a tower, with the items on it.
    /// </summary>
    static class Inspect
    {
        public static int Run(string content, string text, string state)
        {
            // The game's slot file starts with a "#map ..." line of its own; the command log is what follows.
            string saveText = string.Join("\n", File.ReadAllText(text).Split('\n').Where(l => !l.StartsWith("#")));
            var log = CommandLog.Read(saveText.Split('\n').Where(l => !l.StartsWith("#")).ToArray());
            var map = MapData.FromFile(Path.Combine(content, "maps", Path.GetFileName(log.Map)));
            var cs = ContentSet.FromDirectory(content);
            var opts = new SimOptions { CrowdSpacingScale = 1f, FireCannotGoOut = Environment.GetEnvironmentVariable("INSPECT_FIREON") == "1" };   // INSPECT_FIREON=1: the fire never goes out, to run on past a lost night
            Hollowtide.Game.Sim sim = null;
            if (state != null && File.Exists(state))
            {
                var bytes = File.ReadAllBytes(state);
                // The game's slot file puts a header of its own before the sim's bytes: start at the sim's "HTS1" magic.
                int at = 0;
                for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                    if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
                if (at > 0) bytes = bytes.Skip(at).ToArray();
                try { sim = Hollowtide.Game.Sim.ResumeState(map, cs, bytes, opts); Console.WriteLine($"loaded the state snapshot (skipped {at} bytes of the game's own header)"); }
                catch (Exception e) { Console.WriteLine("state refused: " + e.Message); }
            }
            if (sim == null) { sim = Hollowtide.Game.Sim.Resume(map, cs, saveText, opts); Console.WriteLine($"played the command log back (differs from the game: {sim.ResumeDiffers})"); }
            if (opts.FireCannotGoOut) sim.fireImmortal = true;   // a loaded state keeps its own; this check overrides it
            var st = sim.State;
            var w = sim.World;
            var t = sim.Content.Tables;
            Console.WriteLine($"tick {sim.TickCount}, day {st.Clock.Day}, phase {st.Clock.Phase}");
            // 14 Nov evening (his slow winter game): the living enemies by kind and state, and where they stand, in 10 m squares.
            {
                var byKind = new SortedDictionary<string, int>();
                var bySquare = new Dictionary<(int, int), int>();
                int alive = 0, stuckAtWall = 0;
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s)) continue;
                    alive++;
                    string key = $"{t.Enemies[w.Enemies.Kind[s]].Name} {(EnemyState)w.Enemies.State[s]}";
                    byKind[key] = (byKind.TryGetValue(key, out int n) ? n : 0) + 1;
                    var sq = ((int)Math.Floor(w.Enemies.X[s] / 10f), (int)Math.Floor(w.Enemies.Y[s] / 10f));
                    bySquare[sq] = (bySquare.TryGetValue(sq, out int m) ? m : 0) + 1;
                }
                Console.WriteLine($"ENEMIES alive {alive}: " + string.Join(", ", byKind.Select(kv => $"{kv.Key} {kv.Value}")));
                Console.WriteLine("ENEMIES by 10 m square (x,y from the square's low corner): " + string.Join(", ", bySquare.OrderByDescending(kv => kv.Value).Take(15).Select(kv => $"({kv.Key.Item1 * 10},{kv.Key.Item2 * 10}) {kv.Value}")));
            }
            var saved = sim.SaveText().TrimEnd('\n').Split('\n');
            Console.WriteLine($"its log now: header {saved[0]}; {saved.Length - 2} commands; last {string.Join(" | ", saved.Skip(Math.Max(1, saved.Length - 3)).Take(2))}");
            for (int b = 0; b < w.Buildings.High; b++)
            {
                if (!w.Buildings.IsAlive(b)) continue;
                var x = w.Buildings.Items[b];
                var k = t.Buildings[x.Kind];
                if (k.Role != BuildingRole.Tower) continue;
                var held = new List<string>();
                var takes = new List<string>();
                for (int i = 0; i < k.FeedByItem.Length; i++)
                {
                    if (k.FeedByItem[i] == null) continue;
                    takes.Add(st.ItemName(i));
                    if (x.Stock[i] > 0 || x.Shots[i] > 0) held.Add($"{st.ItemName(i)} stock {x.Stock[i]} shots {x.Shots[i]}");
                }
                Console.WriteLine($"tower {x.Id} {k.Name} at {x.Pos}{(x.Wrecked ? " WRECK" : "")}{(x.Rising ? " RISING" : "")}{(x.Paused ? " PAUSED" : "")}: light {x.Light} ({x.LightReason}), stall {x.Stall}, hold {x.HoldFire}, fed {x.FedPercent:0}%, holds [{string.Join(", ", held)}], takes [{string.Join(", ", takes)}]");
            }
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                // INSPECT_NEAR=x,y,r: every belt piece within r metres of x,y too, wherever it goes.
                bool near = false;
                var nearArg = Environment.GetEnvironmentVariable("INSPECT_NEAR");
                if (!string.IsNullOrEmpty(nearArg))
                {
                    var a = nearArg.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    near = Vec2.Dist(q.Pos, new Vec2(a[0], a[1])) <= a[2];
                }
                bool intoTower = q.NextType == BeltNext.Building && t.Buildings[w.Buildings.Items[q.NextSlot].Kind].Role == BuildingRole.Tower;
                if (!intoTower && !near) continue;
                string next = q.NextType == BeltNext.Building ? $"{t.Buildings[w.Buildings.Items[q.NextSlot].Kind].Name} {w.Buildings.Items[q.NextSlot].Id}" : q.NextType == BeltNext.Piece ? $"piece {w.BeltPieces.IdOf(q.NextSlot)}" : q.NextType.ToString();
                var items = new Dictionary<string, int>();
                for (int it = q.Head, n = 0; it >= 0 && n < q.ItemCount; it = w.BeltItems.next[it], n++)
                {
                    string name = st.ItemName(w.BeltItems.item[it]);
                    items[name] = (items.TryGetValue(name, out int c) ? c : 0) + 1;
                }
                Console.WriteLine($"belt {w.BeltPieces.IdOf(p)} {q.From} > {q.To} into {next}{(q.Stopped ? " STOPPED" : "")}: {string.Join(", ", items.Select(kv => kv.Key + " " + kv.Value))}");
            }
            // Routers (15 Nov, his day 5 exit save): as loaded, then run on INSPECT_RUN ticks (default 2400) and time how long each one's lead item
            // sits at its edge, and how long it sat there while another exit could have taken it (OPENWAIT). INSPECT_RULES=n runs on under that level.
            if (int.TryParse(Environment.GetEnvironmentVariable("INSPECT_RULES"), out int rulesAt)) { w.Rules = rulesAt; Console.WriteLine($"rules level set to {rulesAt}"); }
            Func<OutWay, string> wayName = o => o.Kind == OutWayKind.BeltStart ? $"belt {w.BeltPieces.IdOf(o.Slot)}" : o.Kind == OutWayKind.Fork ? "fork" : $"{t.Buildings[w.Buildings.Items[o.Slot].Kind].Name} {w.Buildings.Items[o.Slot].Id}";
            Action<string> dump = label =>
            {
                for (int b = 0; b < w.Buildings.High; b++)
                {
                    if (!w.Buildings.IsAlive(b)) continue;
                    var m = w.Buildings.Items[b];
                    if (t.Buildings[m.Kind].Role != BuildingRole.Merge) continue;
                    var cross = new List<string>();
                    for (int i = 0; i < m.CrossCount; i++) { var f = m.Crossing[i]; cross.Add($"{st.ItemName(f.Item)} way {f.Way} {f.Dist:0.00}/{f.Leg1 + f.Leg2:0.00}"); }
                    var outs = new List<string>();
                    for (int i = 0; i < m.OutWayCount; i++) outs.Add($"{i}:{wayName(m.OutWays[i])}");
                    Console.WriteLine($"{label} router {m.Id} at {m.Pos}: idle {m.Idle}, ins {m.InPieceCount}+{m.InFromCount}+{m.InForkCount}, outs [{string.Join(", ", outs)}], crossing [{string.Join("; ", cross)}]");
                }
            };
            dump("LOADED");
            int run = int.TryParse(Environment.GetEnvironmentVariable("INSPECT_RUN"), out int rr) ? rr : 2400;
            var waitSince = new Dictionary<int, (int item, int tick)>();
            var worst = new Dictionary<int, (int ticks, int item, int way, int atTick)>();
            var stuckOpen = new Dictionary<int, int>();
            var lastCount = new Dictionary<int, int>();
            for (int k2 = 0; k2 < run && sim.Outcome == Outcome.Running; k2++)
            {
                sim.Tick();
                // INSPECT_TRACE=routerId[,every]: that router's crossing and what each exit would take, every n ticks (default 20).
                var traceArg = Environment.GetEnvironmentVariable("INSPECT_TRACE");
                if (!string.IsNullOrEmpty(traceArg))
                {
                    var ta = traceArg.Split(',');
                    int every = ta.Length > 1 ? int.Parse(ta[1]) : 20;
                    if (sim.TickCount % every == 0)
                        for (int b = 0; b < w.Buildings.High; b++)
                        {
                            if (!w.Buildings.IsAlive(b) || w.Buildings.Items[b].Id != int.Parse(ta[0])) continue;
                            var m = w.Buildings.Items[b];
                            var cross = new List<string>();
                            for (int i = 0; i < m.CrossCount; i++) { var f = m.Crossing[i]; cross.Add($"{st.ItemName(f.Item)} way {f.Way} {f.Dist:0.00}/{f.Leg1 + f.Leg2:0.00}"); }
                            var outs = new List<string>();
                            for (int i = 0; i < m.OutWayCount; i++)
                            {
                                var o = m.OutWays[i];
                                string s = wayName(o);
                                if (o.Kind == OutWayKind.Building)
                                {
                                    var ob = w.Buildings.Items[o.Slot];
                                    s += m.CrossCount > 0 ? $" takes {w.Accepts(ob, m.Crossing[0].Item)}" : "";
                                    if (t.Buildings[ob.Kind].Role == BuildingRole.Merge) s += $" crossing {ob.CrossCount}";
                                    else { var sh = new List<string>(); for (int i2 = 0; i2 < ob.Shots.Length; i2++) if (ob.Shots[i2] > 0 || ob.Stock[i2] > 0) sh.Add($"{st.ItemName(i2)} {ob.Stock[i2]}/{ob.Shots[i2]}"); s += $" [{string.Join(" ", sh)}]"; }
                                }
                                outs.Add($"{i}:{s}");
                            }
                            Console.WriteLine($"TRACE t{sim.TickCount} router {m.Id}: stall {m.Stall}, robin {m.OutRoundRobin}, crossing [{string.Join("; ", cross)}], outs [{string.Join(", ", outs)}]");
                        }
                }
                for (int b = 0; b < w.Buildings.High; b++)
                {
                    if (!w.Buildings.IsAlive(b)) continue;
                    var m = w.Buildings.Items[b];
                    if (t.Buildings[m.Kind].Role != BuildingRole.Merge) continue;
                    bool waiting = m.CrossCount > 0 && m.Crossing[0].Dist >= m.Crossing[0].Leg1 + m.Crossing[0].Leg2 - 1e-4f;
                    if (!waiting) { waitSince.Remove(m.Id); continue; }
                    var lead = m.Crossing[0];
                    if (!waitSince.TryGetValue(m.Id, out var ws) || ws.item != lead.Item) { ws = (lead.Item, sim.TickCount); waitSince[m.Id] = ws; }
                    int held = sim.TickCount - ws.tick;
                    if (!worst.TryGetValue(m.Id, out var wv) || held > wv.ticks) worst[m.Id] = (held, lead.Item, lead.Way, sim.TickCount);
                    // Another exit could take it right now while it waits for its own: the fault level 10 fixes.
                    bool otherOpen = false;
                    for (int i = 0; i < m.OutWayCount && !otherOpen; i++)
                    {
                        if (i == lead.Way) continue;
                        var o = m.OutWays[i];
                        if (o.Kind == OutWayKind.BeltStart) otherOpen = w.CanAppend(o.Slot, w.Tables.Belt.Spacing);
                        else if (o.Kind == OutWayKind.Building)
                        {
                            var ob = w.Buildings.Items[o.Slot];
                            otherOpen = t.Buildings[ob.Kind].Role != BuildingRole.Merge && w.Working(o.Slot) && w.Accepts(ob, lead.Item);   // a router beside it only pulls what it can pass on: not counted, as the sim's own give-up
                        }
                    }
                    if (otherOpen) { stuckOpen[m.Id] = (stuckOpen.TryGetValue(m.Id, out int so) ? so : 0) + 1; }
                }
            }
            Console.WriteLine($"ran {run} ticks to tick {sim.TickCount}: day {st.Clock.Day}, phase {st.Clock.Phase}, rules {w.Rules}");
            {
                // 15 Nov: what stands on the map after the run (the groups work: his standing crowd), by kind and state, and how many wave enemies wait to come out.
                var byKind = new SortedDictionary<string, int>();
                int alive = 0, wave = 0, sheltering = 0;
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s)) continue;
                    alive++;
                    if (w.Enemies.tag[s] > 0) wave++;
                    if (w.Enemies.gatherer[s]) sheltering++;
                    string key = $"{t.Enemies[w.Enemies.Kind[s]].Name} {(EnemyState)w.Enemies.State[s]}";
                    byKind[key] = (byKind.TryGetValue(key, out int n) ? n : 0) + 1;
                }
                Console.WriteLine($"ENEMIES AFTER alive {alive} (wave {wave}, waiting on a leash {sheltering}, still to come out {w.PendingSpawns}): " + string.Join(", ", byKind.Select(kv => $"{kv.Key} {kv.Value}")));
            }
            foreach (var kv in worst.OrderByDescending(kv => kv.Value.ticks))
                Console.WriteLine($"WAIT router {kv.Key}: lead held up to {kv.Value.ticks} ticks ({kv.Value.ticks / 20f:0.0} s), {st.ItemName(kv.Value.item)} on way {kv.Value.way}, ending tick {kv.Value.atTick}");
            foreach (var kv in stuckOpen.OrderByDescending(kv => kv.Value))
                Console.WriteLine($"OPENWAIT router {kv.Key}: {kv.Value} ticks ({kv.Value / 20f:0.0} s) its lead waited while another exit could take it");
            Console.WriteLine($"OPENWAIT total routers {stuckOpen.Count}");
            dump("AFTER");
            return 0;
        }
    }
}
