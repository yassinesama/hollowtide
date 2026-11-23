using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hollowtide.Game;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// The tower bench (23 Nov, his "let's build level per level": the waves are his to redesign, from measures instead of guesses). With
    /// the hero out of the fight, N fed arrow towers put up by the bots' own scripts on the abbey (the towers need, then the supply need;
    /// a big pile of wood so wood is never the limit) meet one test wave on night 1: one monster kind in sizes 5, 10, 20 and 40, and a few
    /// small mixes. Per run: how many the towers killed, what reached the fire (its damage), the damage per tower and per tower per minute
    /// of the night. The wave lives in a copy of the content under out/bench-content (the real content is never touched).
    ///   make concept-learner-chunk ARGS="bench"   writes out/bench.txt
    /// </summary>
    public static class Bench
    {
        static readonly int[] Towers = { 1, 2, 3, 5 };
        static readonly int[] Sizes = { 5, 10, 20, 40 };

        /// <summary>
        /// Three benches side by side (his "how about if they are blocked by a wall"): "no wall" (the map's own palisade and gate taken out of
        /// the copy), "map wall" (the abbey as it is: its palisade with a gate across the road), "script wall" (the map's own taken out, a
        /// palisade put across the road inside the towers' reach by the bots' wall script).
        /// </summary>
        static readonly string[] Walls = { "no wall", "map wall", "script wall" };

        public static int Run(string content, Dictionary<string, string> a)
        {
            var kinds = a.GetValueOrDefault("kinds", "runner,bat,bone_archer,exploder,husk,shield_husk").Split(',');
            var waves = new List<(string name, (string enemy, int count)[] groups)>();
            foreach (var k in kinds) foreach (int n in Sizes) waves.Add(($"{k} x{n}", new[] { (k, n) }));
            foreach (var mix in a.GetValueOrDefault("mixes", "runner:10+bone_archer:5,runner:20+husk:5,runner:10+bat:10,shield_husk:5+exploder:5,husk:10+bone_archer:10").Split(','))
                waves.Add((mix.Replace(":", " x").Replace("+", " + "), mix.Split('+').Select(p => (p.Split(':')[0], int.Parse(p.Split(':')[1]))).ToArray()));
            string root = Path.Combine(Program.Here(), "out", "bench-content");
            var jobs = (from v in Enumerable.Range(0, Walls.Length) from wi in Enumerable.Range(0, waves.Count) from t in Towers select (v, wi, t)).ToList();
            var dirs = new Dictionary<(int, int), string>();
            foreach (int v in Enumerable.Range(0, Walls.Length)) for (int wi = 0; wi < waves.Count; wi++) dirs[(v, wi)] = Copy(content, Path.Combine(root, $"v{v}w{wi}"), waves[wi].groups, removeWalls: v != 1);
            var cells = new Cell[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, j =>
            {
                var (v, wi, towers) = jobs[j];
                cells[j] = One(dirs[(v, wi)], waves[wi].groups.Sum(g => g.count), towers, scriptWall: v == 2);
            });
            Cell At(int v, int wi, int t) => cells[jobs.IndexOf((v, wi, t))];
            var sb = new StringBuilder();
            sb.AppendLine($"Tower bench, abbey night 1, hero not fighting, arrow towers fed on a line by the road (bots' scripts), {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine();
            sb.AppendLine("The short table: the biggest single group that passes clean (no damage to the fire), per monster kind, towers and wall");
            sb.AppendLine("kind | towers | " + string.Join(" | ", Walls));
            foreach (var k in kinds) foreach (int t in Towers)
                sb.AppendLine($"{k} | {t} | " + string.Join(" | ", Enumerable.Range(0, Walls.Length).Select(v =>
                {
                    var ok = Sizes.Where(n => { var c = At(v, waves.FindIndex(w => w.name == $"{k} x{n}"), t); return c.Error == null && c.Fire <= 0; }).ToList();
                    return ok.Count == 0 ? "none" : ok.Max().ToString();
                })));
            sb.AppendLine();
            sb.AppendLine("What a wall adds, per monster kind (all sizes and tower counts together): tower damage and kills with it over without, and what the wall took");
            foreach (var k in kinds)
            {
                var wis = Enumerable.Range(0, waves.Count).Where(wi => waves[wi].name.StartsWith(k + " x")).ToList();
                string Line(int v)
                {
                    var with = wis.SelectMany(wi => Towers.Select(t => At(v, wi, t))).Where(c => c.Error == null).ToList();
                    var none = wis.SelectMany(wi => Towers.Select(t => At(0, wi, t))).Where(c => c.Error == null).ToList();
                    double d0 = none.Sum(c => c.Dealt), k0 = none.Sum(c => c.Kills);
                    return $"{Walls[v]}: tower damage x{(d0 > 0 ? with.Sum(c => c.Dealt) / d0 : 0):0.0}, kills x{(k0 > 0 ? with.Sum(c => c.Kills) / k0 : 0):0.0}, clean runs {with.Count(c => c.Fire <= 0)} of {with.Count} (no wall: {none.Count(c => c.Fire <= 0)}), wall damage {with.Average(c => c.WallTaken):0} a run, pieces lost in {with.Count(c => c.WallsLost > 0)} runs";
                }
                sb.AppendLine($"{k}: {Line(1)}; {Line(2)}");
            }
            sb.AppendLine();
            sb.AppendLine("Not measured: whether a wall was climbed (the game keeps no count of it). A run where the fire was hurt and no wall piece was lost means they went over or through the gate.");
            foreach (int v in Enumerable.Range(0, Walls.Length))
            {
                sb.AppendLine();
                sb.AppendLine($"Every run, {Walls[v]}");
                sb.AppendLine("wave | towers asked | towers that fired | sent | killed by towers | fire damage | damage per tower | per tower per minute of night | seconds empty (worst) | wall damage | wall pieces lost | shots (time under fire)");
                for (int wi = 0; wi < waves.Count; wi++) foreach (int t in Towers) sb.AppendLine($"{waves[wi].name} | {t} | {At(v, wi, t).Row}");
            }
            File.WriteAllText(Path.Combine(Program.Here(), "out", "bench.txt"), sb.ToString());
            Console.Write(sb.ToString().Substring(0, sb.ToString().IndexOf("Every run")));
            return 0;
        }

        sealed class Cell { public string Error, Row; public double Fire, Dealt, WallTaken; public int Kills, WallsLost, Shots; }

        /// <summary>A copy of the content with night 1 of the abbey replaced by the test wave, no monsters by day, and wood to spare.</summary>
        static string Copy(string content, string dir, (string enemy, int count)[] groups, bool removeWalls)
        {
            Directory.CreateDirectory(Path.Combine(dir, "maps"));
            foreach (var f in Directory.GetFiles(content, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
            var map = JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", Games.Map + ".json")));
            var night = (JObject)((JArray)map["waves"]["nights"])[0];
            var rifts = (JObject)night["byRift"];
            string open = rifts.Properties().First(p => ((JArray)p.Value).Count > 0).Name;
            foreach (var p in rifts.Properties().ToList()) rifts[p.Name] = new JArray();
            rifts[open] = new JArray(groups.Select((g, i) => new JObject { ["enemy"] = g.enemy, ["count"] = g.count, ["groups"] = 1, ["secondsApart"] = 0, ["delaySeconds"] = 10 * i }));
            night.Remove("day");
            map["startPile"] = new JObject { ["wood"] = 3000 };
            if (removeWalls && map["prebuilt"] is JObject pre) pre["walls"] = new JArray();
            File.WriteAllText(Path.Combine(dir, "maps", Games.Map + ".json"), map.ToString());
            return dir;
        }

        static Cell One(string contentDir, int sent, int towers, bool scriptWall)
        {
            var plan = Games.BasePlan();
            if (scriptWall) plan.Allow.Add("palisade");
            var rec = new Recorder { Light = true };
            int nightStart = -1;
            // the bots' scripts do the placing: towers until the count asked stands, then the wall across the road in their reach, then supply so they are fed
            plan.Scorer = (bot, need) =>
            {
                rec.Bot = bot;
                if (nightStart < 0 && bot.Game.State.Clock.Phase == Phase.Night) nightStart = bot.Game.TickCount;
                if (need == "need:towers") return bot.Facts().First(f => f.Name == "towers").Value < towers ? 2 : -1;
                if (need == "need:walls") return scriptWall ? 1.5 : -1;
                return need == "need:supply" ? 1 : -1;
            };
            var r = Tournament.Play(contentDir, ContentSet.FromDirectory(contentDir), "concept", Games.Map, 1, 1, plan: plan);
            if (r.Error != null) return new Cell { Error = r.Error, Row = "error: " + r.Error };
            var n = r.Nights.FirstOrDefault();
            var b = rec.Bot?.Nights.FirstOrDefault();
            if (n == null || b == null) return new Cell { Error = "no night", Row = "no night played" };
            var fired = b.Towers.Values.Where(t => t.Shots > 0).ToList();
            double dealt = b.Towers.Values.Sum(t => t.Dealt), minutes = nightStart < 0 ? 0 : (r.Ticks - nightStart) / 20.0 / 60.0;
            double per = fired.Count == 0 ? 0 : dealt / fired.Count;
            int shots = b.Towers.Values.Sum(t => t.Shots);
            return new Cell
            {
                Fire = n.CoreDamage, Dealt = dealt, Kills = Games.TowerKills(n), WallTaken = b.WallsTaken, WallsLost = b.WallsLost, Shots = shots,
                Row = $"{fired.Count} of {b.Towers.Count} | {sent} | {Games.TowerKills(n)} | {n.CoreDamage:0} | {per:0} | {(minutes > 0 ? per / minutes : 0):0} | {(b.Towers.Count == 0 ? 0 : b.Towers.Values.Max(t => t.EmptySeconds))} | {b.WallsTaken:0} | {b.WallsLost} | {shots}",
            };
        }
    }
}
