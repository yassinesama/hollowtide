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
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), log.Seed, new SimOptions { MaxRing = log.Ring, Tutorial = log.Tutorial, CrowdSpacingScale = 1f } /* the game's crowd spacing, as the bridge plays it */);
            Console.WriteLine($"replay {file}: map {log.Map}, ring {log.Ring}, seed {log.Seed}, {log.Commands.Count} commands");
            int refused = 0;
            int after = 0;
            foreach (var (tick, cmd) in log.Commands)
            {
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) { sim.Tick(); if (Lines && sim.TickCount % Every(sim.TickCount) == 0) Line(sim); }
                if (sim.Outcome != Outcome.Running) { after++; continue; } // the game ended here: what the log holds after it is not played (as the bridge does)
                var r = sim.Apply(cmd);
                if (!r.Ok) { refused++; Console.WriteLine($"t={tick / 20,5}s REFUSED {r.Reason}: {cmd}"); }
            }
            if (sim.Outcome == Outcome.Running) sim.Tick();
            if (Lines) Line(sim);
            if (after > 0) Console.WriteLine($"the run ended ({sim.Outcome}) at tick {sim.TickCount}; {after} later commands not played");
            Console.WriteLine($"{refused} refused of {log.Commands.Count}");
            Layout(sim);
            Console.WriteLine($"hash {sim.Hash():x16} after {sim.TickCount} ticks");
            return 0;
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
        }

        /// <summary>REPLAY_PARTS=1: under each line, the hash of each part (Sim.HashReport), to see which part two runs differ in.</summary>
        static readonly bool Parts = Environment.GetEnvironmentVariable("REPLAY_PARTS") == "1";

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
