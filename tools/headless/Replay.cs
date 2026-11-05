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
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), log.Seed, new SimOptions { MaxRing = log.Ring });
            Console.WriteLine($"replay {file}: map {log.Map}, ring {log.Ring}, seed {log.Seed}, {log.Commands.Count} commands");
            int refused = 0;
            foreach (var (tick, cmd) in log.Commands)
            {
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                var r = sim.Apply(cmd);
                if (!r.Ok) { refused++; Console.WriteLine($"t={tick / 20,5}s REFUSED {r.Reason}: {cmd}"); }
            }
            sim.Tick();
            Console.WriteLine($"{refused} refused of {log.Commands.Count}");
            Layout(sim);
            Console.WriteLine($"hash {sim.Hash():x16} after {sim.TickCount} ticks");
            return 0;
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
                Console.WriteLine($"fork {w.Splitters.IdOf(s)} at {f.Pos}: {f.OutCount} belts out, into building {(f.IntoBuilding >= 0 ? w.Buildings.Items[f.IntoBuilding].Id : 0)}, {f.NextCount} forks after, fed {(f.Up >= 0 ? "yes" : "no")}, holds {(f.Held >= 0 ? st.ItemName(f.Held) : "nothing")}");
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
