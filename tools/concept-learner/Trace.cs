using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hollowtide.Headless;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// The trace of one test game (23 Nov, for a verdict brain, body or wave from one game's trail): for each kind of game, on a chosen day,
    /// every need's score as the chooser gave it (how often asked, how often above zero, how often the top one), the bots' coverage, spot and
    /// plank facts at the day's start and end, the bot's own log of that day, and per night what the hero chose second by second.
    /// Usage: trace --seed 1 --nights 2 --day 2 [--kind base|hero|together, default all]     out/trace.txt
    /// </summary>
    public static class Trace
    {
        public static int Run(string content, Dictionary<string, string> a)
        {
            ulong seed = ulong.Parse(a.GetValueOrDefault("seed", "1"));
            int nights = int.Parse(a.GetValueOrDefault("nights", "2")), day = int.Parse(a.GetValueOrDefault("day", nights.ToString()));
            string only = a.GetValueOrDefault("kind", null);
            var basePlan = Games.BasePlan();
            var mine = Report.Best(basePlan, out _);
            int gen = Learn.State.Load(basePlan).Generation;
            var sb = new StringBuilder();
            sb.AppendLine($"Trace of test game seed {seed}, generation {gen}, games to night {nights}, stage {Games.Stage}, content {Program.ContentStamp(content)}");
            foreach (var kd in Games.Kinds)
            {
                if (only != null && kd.Name != only) continue;
                var rec = new Recorder { Light = true, Trace = new List<Recorder.Ask>() };
                var g = Games.Play(content, mine, seed, nights, rec, kd.Hero, kd.Drill);
                sb.AppendLine().AppendLine($"=== {kd.Name} (hero {kd.Hero}{(kd.Drill ? ", drill" : "")}): {(g.LostNight > 0 ? "the fire falls on night " + g.LostNight : "holds to night " + g.LastNight)}; reward {Games.Reward(g, rec):R}, with the drill's own slope {Games.DrillReward(g, rec):R}; price of what was built and stands at nightfall, towers apart: {string.Join(", ", rec.BuiltPriceAtNightfall.OrderBy(kv => kv.Key).Select(kv => $"night {kv.Key} {kv.Value:0}"))}; wood in per day against the day's best: {string.Join(", ", g.Nights.Select(n => $"day {n.Night} {n.PileAdded} of {Games.BestWood(n.Night):0}"))}; first camp ordered at second {Games.FirstCampSecond(g)}; towers and walls ordered early while a camp was worth adding, per day: {string.Join(", ", g.Nights.Select(n => $"day {n.Night} {rec.DefenceBeforeEconomy(g, n.Night)}"))}; wood by the hero's hands per day: {string.Join(", ", g.Nights.Select(n => $"day {n.Night} {Games.HeroHands(g, n.Night)}"))}; seconds makers stood idle per day: {string.Join(", ", g.Nights.Select(n => $"day {n.Night} {n.IdleProducerSeconds.Values.Sum()} ({string.Join(" ", n.IdleProducerSeconds.Select(kv => kv.Key + " " + kv.Value))})"))}");
                // the points term by term (reward.json keys), and what the new terms of version 26 Nov p read at each nightfall
                var terms = new Dictionary<string, double>(); Games.Reward(g, rec, terms, kd.Drill);
                sb.AppendLine($"  points by term: {string.Join(", ", terms.Where(kv => Math.Abs(kv.Value) >= 0.05).OrderBy(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value:0.#}"))}");
                foreach (var (nn, nf) in rec.AtNightfall.OrderBy(kv => kv.Key))
                    sb.AppendLine($"  nightfall {nn}: idle goods {nf.IdleGoods:0}, step unbought {nf.StepUnbought}, next covered {nf.CoverNext:0.##}, reserve {nf.Reserve:0.##}, ruins to pay {nf.RuinPrice:0}, useless pieces {nf.Useless:0}, road life {nf.RoadLife:0}, hold {nf.Hold:0} s, towers need {nf.KillSeconds:0} s"
                        + $"{(rec.BossLife.TryGetValue(nn, out var bl) ? $", boss life taken {bl.taken:0} of {bl.life:0}" : "")}, after the last group {rec.AfterLastGroupSeconds(nn):0} s");

                // the building needs on the chosen day (dusk counts as day: he allows building through dusk)
                var dayAsks = rec.Trace.Where(x => x.Day == day && !x.Night && x.Need.StartsWith("need:")).ToList();
                if (dayAsks.Count > 0)
                {
                    var byTick = dayAsks.GroupBy(x => x.Tick).OrderBy(x => x.Key).ToList();
                    sb.AppendLine($"  day {day}: the chooser was asked on {byTick.Count} ticks (first {byTick[0].Key}, last {byTick[byTick.Count - 1].Key})");
                    sb.AppendLine("  need | ticks asked (never asked: the bot did not offer it) | share above zero | mean score | lowest | highest | ticks it was the top one above zero");
                    var tops = byTick.Select(t => t.Where(x => x.Score > 0).OrderByDescending(x => x.Score).FirstOrDefault()?.Need).ToList();
                    foreach (string need in Policy.Concepts.Where(c => c.StartsWith("need:")))
                    {
                        var xs = dayAsks.Where(x => x.Need == need).ToList();
                        sb.AppendLine(xs.Count == 0 ? $"  {need} | never asked" :
                            $"  {need} | {xs.Count} | {100.0 * xs.Count(x => x.Score > 0) / xs.Count:0}% | {xs.Average(x => x.Score):0.00} | {xs.Min(x => x.Score):0.00} | {xs.Max(x => x.Score):0.00} | {tops.Count(t => t == need)}");
                    }
                    foreach (var (label, tick) in new[] { ("at the day's first ask", byTick[0].Key), ("at mid day", byTick[byTick.Count / 2].Key), ("at the day's last ask", byTick[byTick.Count - 1].Key) })
                    {
                        var f = rec.TraceFacts[tick];
                        var shown = Situation.Parts.Select((p, i) => (p.Name, i)).Where(p => p.Name.StartsWith("cover:") || p.Name.StartsWith("spots:") || p.Name.Contains("plank") || p.Name == "pile:wood")
                            .Select(p => p.Name.StartsWith("pile:") ? $"{p.Name} {Math.Exp(f[p.i] * Math.Log(1001)) - 1:0}" : $"{p.Name} {Situation.Raw(Math.Abs(f[p.i])) * Math.Sign(f[p.i]):0.##}");
                        sb.AppendLine($"  facts {label} (tick {tick}): {string.Join(", ", shown)}");
                    }
                    // --asks N: every ask of the day's first N seconds, each need offered with its score (a need not listed was not offered at that ask)
                    if (a.TryGetValue("asks", out var asksFor))
                    {
                        int first = byTick[0].Key;
                        sb.AppendLine($"  each ask of the first {asksFor} s of day {day} (second of the day: the needs offered, highest score first; wood in the pile):");
                        foreach (var t in byTick.Where(t => t.Key - first <= int.Parse(asksFor) * 20))
                            sb.AppendLine($"    {(t.Key - first) / 20,4} s: {string.Join(", ", t.OrderByDescending(x => x.Score).Select(x => $"{x.Need.Replace("need:", "")} {x.Score:0.00}"))}; wood {Math.Exp(rec.TraceFacts[t.Key][Situation.Index("pile:wood")] * Math.Log(1001)) - 1:0}");
                    }
                    sb.AppendLine($"  the bot's own log of day {day}:");
                    foreach (string l in g.PlanLog.Where(l => l.Contains($" day {day} "))) sb.AppendLine("    " + l);
                    sb.AppendLine($"  could not do on day {day} (each reason once, with how often):");
                    foreach (var grp in g.PlanSkipped.Where(l => l.StartsWith($"day {day} ")).Select(l => l.Substring(l.IndexOf(' ', l.IndexOf(" t=") + 1) + 1)).GroupBy(l => l).OrderByDescending(x => x.Count()).Take(25))
                        sb.AppendLine($"    {grp.Count()} x {grp.Key}");
                }

                foreach (string l in g.PlanLog.Where(l => l.StartsWith("[night]"))) sb.AppendLine("  " + l);
                // where the hero stood from the last minute of the chosen day into its night, every 3 seconds, with his top choice then
                var late = rec.Trace.Where(x => x.Day == day && x.Need.StartsWith("hero:") && x.Need != "hero:sword" && x.Need != "hero:bow").GroupBy(x => x.Tick / 60).OrderBy(x => x.Key).ToList();
                int firstNight = late.FindIndex(x => x.Any(y => y.Night));
                if (firstNight >= 0)
                    sb.AppendLine($"  the hero from 60 s before night {day} (second on the game clock, where, top choice; N marks the night): " + string.Join(" | ", late.Skip(Math.Max(0, firstNight - 20)).Select(x =>
                    { var w = rec.TraceHero[x.First().Tick]; var t = x.Where(y => y.Tick == x.First().Tick && y.Score > 0).OrderByDescending(y => y.Score).FirstOrDefault(); return $"{x.Key * 3}{(x.First().Night ? "N" : "")} ({w.x:0},{w.y:0}) {(t == null ? "none" : t.Need.Replace("hero:", ""))}"; })));
                // the hero, night by night: his top choice each second he was asked, the changes of choice, where he stood, what he dealt
                for (int n = 1; n <= nights; n++)
                {
                    var asks = rec.Trace.Where(x => x.Day == n && x.Night && x.Need.StartsWith("hero:")).ToList();
                    if (asks.Count == 0) continue;
                    var secs = asks.GroupBy(x => x.Tick / 20).OrderBy(x => x.Key).ToList();
                    var top = secs.Select(s => s.Where(x => x.Need != "hero:sword" && x.Need != "hero:bow" && x.Score > 0).OrderByDescending(x => x.Score).FirstOrDefault()?.Need ?? "none above zero").ToList();
                    int changes = Enumerable.Range(1, Math.Max(0, top.Count - 1)).Count(i => top[i] != top[i - 1]);
                    var where = secs.Select(s => rec.TraceHero[s.First().Tick]).ToList();
                    double moved = Enumerable.Range(1, Math.Max(0, where.Count - 1)).Sum(i => Math.Sqrt(Math.Pow(where[i].x - where[i - 1].x, 2) + Math.Pow(where[i].y - where[i - 1].y, 2)));
                    var night = g.Nights.FirstOrDefault(x => x.Night == n);
                    sb.AppendLine($"  night {n}, the hero: asked on {secs.Count} seconds; seconds per top choice: {string.Join(", ", top.GroupBy(t => t).OrderByDescending(t => t.Count()).Select(t => $"{t.Key.Replace("hero:", "")} {t.Count()}"))}; changes of choice {changes}; "
                        + $"he started at ({where[0].x:0},{where[0].y:0}), ended at ({where[where.Count - 1].x:0},{where[where.Count - 1].y:0}), walked {moved:0} m; "
                        + $"sword above bow on {secs.Count(s => (s.FirstOrDefault(x => x.Need == "hero:sword")?.Score ?? -9) > (s.FirstOrDefault(x => x.Need == "hero:bow")?.Score ?? -9))} seconds; "
                        + (night == null ? "" : $"he dealt {string.Join(", ", night.DamageBy.Where(kv => kv.Key.StartsWith("hero")).Select(kv => $"{kv.Key} {kv.Value:0}"))}, kills {Games.HeroKills(night)}, life lost {night.HeroDamageTaken:0}, deaths {night.HeroDeaths}; fire damage {night.CoreDamage:0}"));
                    // the run of choices, in order (a choice and how many seconds it lasted)
                    var runs = new List<string>(); int k = 0;
                    while (k < top.Count) { int j = k; while (j < top.Count && top[j] == top[k]) j++; runs.Add($"{top[k].Replace("hero:", "")} {j - k}s at ({where[k].x:0},{where[k].y:0})"); k = j; }
                    sb.AppendLine("    in order: " + string.Join(" > ", runs.Take(40)) + (runs.Count > 40 ? $" > ... ({runs.Count} runs)" : ""));
                    sb.AppendLine("    mean score per choice: " + string.Join(", ", asks.GroupBy(x => x.Need).OrderByDescending(x => x.Average(y => y.Score)).Select(x => $"{x.Key.Replace("hero:", "")} {x.Average(y => y.Score):0.00}")));
                }
            }
            string file = Path.Combine(Program.Here(), "out", "trace.txt");
            File.WriteAllText(file, sb.ToString());
            Console.Write(sb.ToString());
            return 0;
        }
    }
}
