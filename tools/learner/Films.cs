using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Game;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Learner
{
    /// <summary>
    /// 23 Nov (his ask: the learner's best and worst game in his Replays menu, named "Brute force learner"): the policy plays the test seeds
    /// through the bots' own game loop (Tournament.Play with its outside bot hook), each game filmed in the bots' film format; the best and the
    /// worst are kept in out/films with an index.json in the shape the replay viewer reads. films.sh then adds them beside the films installed.
    /// </summary>
    public static class Films
    {
        public const string ShownAs = "Brute force learner";

        public static int Run(string content, string map, int nights, List<ulong> seeds, Policy policy)
        {
            string all = Path.Combine(Train.Here(), "out", "films-all");
            string keep = Path.Combine(Train.Here(), "out", "films");
            Directory.CreateDirectory(all);
            Directory.CreateDirectory(keep);
            foreach (var f in Directory.GetFiles(keep)) File.Delete(f);
            var set = ContentSet.FromDirectory(content);
            var games = new List<(Tournament.GameResult r, string path)>();
            foreach (var seed in seeds)   // one at a time: a film holds every frame in memory until it is written
            {
                string path = Path.Combine(all, $"learner-{map}-{seed}.film");
                var r = Tournament.Play(content, set, "optimiser", map, seed, nights,   // a real name: Play looks one up even for an outside bot (told bots, 23 Nov); only the dials label reads it, written below as "outside"
                    filmPath: path, outside: sim => new Player(sim, policy, null).Step);
                Console.WriteLine($"seed {seed}: {(r.LostNight > 0 ? $"fire out on night {r.LostNight}" : "held to the end")}, fire lowest {r.LowestCorePct:0}%, film {new FileInfo(path).Length / 1048576.0:0.0} MB");
                games.Add((r, path));
            }
            var best = games.OrderByDescending(g => g.r.Won).ThenByDescending(g => g.r.LastNight).ThenByDescending(g => g.r.LowestCorePct).ThenBy(g => g.r.Seed).First();
            var worst = games.Where(g => g != best).OrderBy(g => g.r.LastNight).ThenBy(g => g.r.LowestCorePct).ThenBy(g => g.r.Seed).First();
            var index = new JArray();
            foreach (var (g, which) in new[] { (best, "best"), (worst, "worst") })
            {
                var r = g.r;
                string id = $"learner-{which}-{map}-{r.Seed}";
                File.Copy(g.path, Path.Combine(keep, id + ".film"), true);
                string held = r.LostNight > 0 ? $"holds {r.LostNight - 1} nights, falls on night {r.LostNight}" : $"holds all {r.LastNight} nights";
                index.Add(new JObject
                {
                    ["id"] = id, ["file"] = id + ".film", ["personality"] = ShownAs, ["map"] = r.Map, ["seed"] = r.Seed, ["dials"] = "outside", ["bot_version"] = r.Version,
                    ["result"] = r.Won ? "won" : r.LostNight > 0 ? "lost" : "cut", ["last_night"] = r.LastNight, ["lowest_core_pct"] = Math.Round(r.LowestCorePct, 1),
                    ["why"] = $"{which} of {games.Count} test games: {held}",
                    ["ticks"] = r.Ticks, ["end_tick"] = r.Ticks, ["hash"] = r.SimHash.ToString("x16"), ["sim"] = "unknown", ["content"] = "unknown",
                    ["bytes"] = new FileInfo(g.path).Length, ["marks"] = new JArray(r.Marks),
                });
                Console.WriteLine($"{which}: seed {r.Seed}, {held}");
            }
            File.WriteAllText(Path.Combine(keep, "index.json"), index.ToString() + "\n");
            Console.WriteLine("films: 2 written to " + keep);
            return 0;
        }
    }
}
