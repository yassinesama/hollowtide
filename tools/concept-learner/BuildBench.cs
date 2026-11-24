using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hollowtide.Headless;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// The build bench (23 Nov, his "Go for night 3 and 4 now", with the two guards of that day): whole games from day 1 with the real
    /// economy, the bots' scripts doing the building in a fixed order of needs (no brain), so a night's wave is judged against a build the
    /// scripts can really make and the days before it can really pay for. One row per build: per night, held or not, fire damage, wall
    /// pieces lost, towers by kind and how many fired, the worst seconds a tower stood empty, sawmills, wood left, the hero's kills.
    ///   bench-build --nights 3 --night-wave "3=runner:25@0,bone_archer:6@40" [--night-wave4 "4=..."] --builds "name=kind+kind+...;name=..."
    ///     [--order need:income=3,need:planks=2.6,need:damage=2.4,need:supply=2,need:walls=-1,need:upgrade=-1] [--hero extra|fight|scripted] [--seeds 1-2]
    /// A build is the list of kinds the scripts may build (lumber_camp, sawmill, palisade and the tower kinds), so "the previous night's
    /// best build, unchanged" is the same order with the new tower kind left out. Out: out/bench-build.txt
    /// </summary>
    public static class BuildBench
    {
        static string WithNights(string content, string dir, IEnumerable<string> nightWaves)
        {
            Directory.CreateDirectory(Path.Combine(dir, "maps"));
            foreach (var f in Directory.GetFiles(content, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
            var map = JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", Games.Map + ".json")));
            var nights = (JArray)map["waves"]["nights"];
            foreach (string nw in nightWaves)
            {
                int eq = nw.IndexOf('='); int n = int.Parse(nw.Substring(0, eq));
                var night = (JObject)nights[n - 1]; var rifts = (JObject)night["byRift"];
                string open = rifts.Properties().First(p => ((JArray)p.Value).Count > 0).Name;
                foreach (var p in rifts.Properties().ToList()) rifts[p.Name] = new JArray();
                rifts[open] = new JArray(Bench.ParseWave(nw.Substring(eq + 1)).Select(g => new JObject { ["enemy"] = g.enemy, ["count"] = g.count, ["groups"] = 1, ["secondsApart"] = 0, ["delaySeconds"] = g.delay }));
            }
            File.WriteAllText(Path.Combine(dir, "maps", Games.Map + ".json"), map.ToString());
            return dir;
        }

        public static int Run(string content, Dictionary<string, string> a)
        {
            int nights = int.Parse(a.GetValueOrDefault("nights", "3"));
            var waves = a.Where(kv => kv.Key.StartsWith("night-wave")).Select(kv => kv.Value).ToList();
            string dir = waves.Count == 0 ? content : WithNights(content, Path.Combine(Program.Here(), "out", "bench-build-content", string.Concat(string.Join("_", waves).Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).GetHashCode().ToString("x")), waves);
            var order = a.GetValueOrDefault("order", "need:income=3,need:planks=2.6,need:damage=2.4,need:supply=2,need:walls=-1,need:upgrade=-1,need:repair=1,need:rebuild=1.5")
                .Split(',').Select(p => p.Split('=')).ToDictionary(p => p[0], p => double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
            var builds = a.GetValueOrDefault("builds", "arrows=lumber_camp+arrow_tower+palisade;volleys=lumber_camp+arrow_tower+palisade+sawmill+volley_tower")
                .Split(';').Select(b => b.Split('=')).Select(b => (name: b[0], allow: b[1].Split('+'))).ToList();
            var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1"));
            string hero = a.GetValueOrDefault("hero", "extra");
            var jobs = (from b in builds from s in seeds select (b, s)).ToList();
            var rows = new string[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, j =>
            {
                var (b, seed) = jobs[j];
                var plan = Games.BasePlan(); plan.Allow = new HashSet<string>(b.allow); plan.Hero = hero;
                var rec = new Recorder { Light = true };
                plan.Chooser = (sim, concept) => { rec.Watch(sim); return true; };
                plan.Scorer = (bot, need) => { rec.Bot = bot; rec.Watch(bot.Game); return order.TryGetValue(need, out double s) ? s : need.StartsWith("hero:") ? (need == "hero:gather" ? 1 : need == "hero:stand" ? 0.5 : -1) : -1; };
                Recorder.Current = rec;
                Tournament.GameResult r;
                try { r = Tournament.Play(dir, ContentSet.FromDirectory(dir), "concept", Games.Map, seed, nights, plan: plan); } finally { Recorder.Current = null; }
                var sb = new StringBuilder();
                sb.AppendLine($"{b.name} (may build: {string.Join(", ", b.allow)}), seed {seed}: {(r.LostNight > 0 ? "the fire falls on night " + r.LostNight : "holds to night " + r.LastNight)}{(r.Error != null ? " ERROR " + r.Error : "")}");
                foreach (var n in r.Nights.OrderBy(x => x.Night))
                {
                    var bn = rec.Bot?.Nights.FirstOrDefault(x => x.Night == n.Night);
                    string towers = bn == null ? "-" : string.Join(", ", bn.Towers.Values.GroupBy(t => t.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key.Replace("_tower", "").Replace("_mast", "")} ({g.Count(t => t.Shots > 0)} fired, dealt {g.Sum(t => t.Dealt):0})"));
                    sb.AppendLine($"  night {n.Night}: {(n.Night == r.LostNight ? "LOST" : "held")} | fire damage {n.CoreDamage:0} | wall pieces lost {bn?.WallsLost ?? 0}, wall damage {bn?.WallsTaken ?? 0:0} | towers: {towers} | worst seconds empty {(bn == null || bn.Towers.Count == 0 ? 0 : bn.Towers.Values.Max(t => t.EmptySeconds))} | "
                        + $"sawmills {(n.StandingAtDusk.TryGetValue("sawmill", out int sm) ? sm : 0)}, camps {(n.StandingAtDusk.TryGetValue("lumber_camp", out int lc) ? lc : 0)}, fire level {(n.StandingAtDusk.TryGetValue("core_level", out int cl) ? cl : 0)} | wood in that day {n.PileAdded}, left at nightfall {(rec.WoodAtNightfall.TryGetValue(n.Night, out int wl) ? wl : 0)}, planks at dusk {n.PlanksAtDusk} | "
                        + $"kills: towers {Games.TowerKills(n)}, hero {Games.HeroKills(n)} | cleared in {rec.HeroFightSeconds(n.Night):0} s");
                }
                foreach (string l in r.PlanLog.Where(l => l.StartsWith("[need:planks]") || (l.StartsWith("[need:damage]") && !l.Contains("arrow tower"))).Take(8)) sb.AppendLine("    " + l);
                rows[j] = sb.ToString();
            });
            var all = new StringBuilder();
            all.AppendLine($"Build bench, abbey, {nights} nights, hero {hero}, content {Program.ContentStamp(dir)}, {DateTime.Now:yyyy-MM-dd HH:mm}");
            foreach (string w in waves) all.AppendLine($"  wave of night {w}");
            all.AppendLine($"  order of needs: {string.Join(", ", order.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Select(kv => kv.Key.Replace("need:", "")))}");
            foreach (string r in rows) all.Append(r);
            File.AppendAllText(Path.Combine(Program.Here(), "out", "bench-build.txt"), all.ToString() + "\n");
            Console.Write(all.ToString());
            return 0;
        }
    }
}
