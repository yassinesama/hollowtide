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
            var opts = new SimOptions { CrowdSpacingScale = 1f };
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
            return 0;
        }
    }
}
