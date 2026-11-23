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

        public static int Run(string content, Dictionary<string, string> a)
        {
            var kinds = a.GetValueOrDefault("kinds", "runner,bat,bone_archer,exploder,husk,shield_husk").Split(',');
            var waves = new List<(string name, (string enemy, int count)[] groups)>();
            foreach (var k in kinds) foreach (int n in Sizes) waves.Add(($"{k} x{n}", new[] { (k, n) }));
            foreach (var mix in a.GetValueOrDefault("mixes", "runner:10+bone_archer:5,runner:20+husk:5,runner:10+bat:10,shield_husk:5+exploder:5,husk:10+bone_archer:10").Split(','))
                waves.Add((mix.Replace(":", " x").Replace("+", " + "), mix.Split('+').Select(p => (p.Split(':')[0], int.Parse(p.Split(':')[1]))).ToArray()));
            var jobs = waves.SelectMany((w, wi) => Towers.Select(t => (wi, t))).ToList();
            var rows = new string[jobs.Count];
            string root = Path.Combine(Program.Here(), "out", "bench-content");
            var dirs = waves.Select((w, wi) => Copy(content, Path.Combine(root, $"w{wi}"), w.groups)).ToArray();
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, j =>
            {
                var (wi, towers) = jobs[j];
                rows[j] = One(dirs[wi], waves[wi].name, waves[wi].groups.Sum(g => g.count), towers);
            });
            var sb = new StringBuilder();
            sb.AppendLine($"Tower bench, abbey night 1, hero not fighting, arrow towers fed on a line by the road (bots' scripts), {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine("wave | towers asked | towers that fired | sent | killed by towers | fire damage | damage per tower | per tower per minute of night | seconds empty (worst)");
            foreach (var r in rows) sb.AppendLine(r);
            File.WriteAllText(Path.Combine(Program.Here(), "out", "bench.txt"), sb.ToString());
            Console.Write(sb.ToString());
            return 0;
        }

        /// <summary>A copy of the content with night 1 of the abbey replaced by the test wave, no monsters by day, and wood to spare.</summary>
        static string Copy(string content, string dir, (string enemy, int count)[] groups)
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
            File.WriteAllText(Path.Combine(dir, "maps", Games.Map + ".json"), map.ToString());
            return dir;
        }

        static string One(string contentDir, string wave, int sent, int towers)
        {
            var plan = Games.BasePlan();
            var rec = new Recorder { Light = true };
            int nightStart = -1;
            // the bots' scripts do the placing: towers until the count asked stands, then supply so they are fed; nothing else
            plan.Scorer = (bot, need) =>
            {
                rec.Bot = bot;
                if (nightStart < 0 && bot.Game.State.Clock.Phase == Phase.Night) nightStart = bot.Game.TickCount;
                if (need == "need:towers") return bot.Facts().First(f => f.Name == "towers").Value < towers ? 2 : -1;
                return need == "need:supply" ? 1 : -1;
            };
            var r = Tournament.Play(contentDir, ContentSet.FromDirectory(contentDir), "concept", Games.Map, 1, 1, plan: plan);
            if (r.Error != null) return $"{wave} | {towers} | error: {r.Error}";
            var n = r.Nights.FirstOrDefault();
            var b = rec.Bot?.Nights.FirstOrDefault();
            if (n == null || b == null) return $"{wave} | {towers} | no night played";
            var fired = b.Towers.Values.Where(t => t.Shots > 0).ToList();
            double dealt = b.Towers.Values.Sum(t => t.Dealt), minutes = nightStart < 0 ? 0 : (r.Ticks - nightStart) / 20.0 / 60.0;
            double per = fired.Count == 0 ? 0 : dealt / fired.Count;
            return $"{wave} | {towers} | {fired.Count} of {b.Towers.Count} | {sent} | {Games.TowerKills(n)} | {n.CoreDamage:0} | {per:0} | {(minutes > 0 ? per / minutes : 0):0} | {(b.Towers.Count == 0 ? 0 : b.Towers.Values.Max(t => t.EmptySeconds))}";
        }
    }
}
