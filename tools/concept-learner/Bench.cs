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
        static string Copy(string content, string dir, (string enemy, int count)[] groups, bool removeWalls) =>
            WaveContent(content, dir, groups.Select((g, i) => (g.enemy, g.count, 10 * i)).ToArray(), removeWalls, false, 3000);

        /// <summary>
        /// A copy of the content (the real one is never touched) where night 1 of the abbey is the given groups (kind, how many, seconds
        /// after the night starts), with no monsters by day. Options: the map's own walls out, its own tower out, a start pile of wood and
        /// planks (0 keeps the map's own).
        /// </summary>
        public static string WaveContent(string content, string dir, (string enemy, int count, int delay)[] groups, bool removeWalls, bool removeTowers, int pile)
        {
            Directory.CreateDirectory(Path.Combine(dir, "maps"));
            foreach (var f in Directory.GetFiles(content, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
            var map = JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", Games.Map + ".json")));
            if (groups != null)   // null: night 1 stays as the content has it
            {
                var night = (JObject)((JArray)map["waves"]["nights"])[0];
                var rifts = (JObject)night["byRift"];
                string open = rifts.Properties().First(p => ((JArray)p.Value).Count > 0).Name;
                foreach (var p in rifts.Properties().ToList()) rifts[p.Name] = new JArray();
                rifts[open] = new JArray(groups.Select(g => new JObject { ["enemy"] = g.enemy, ["count"] = g.count, ["groups"] = 1, ["secondsApart"] = 0, ["delaySeconds"] = g.delay }));
                night.Remove("day");
            }
            if (pile > 0) map["startPile"] = new JObject { ["wood"] = pile, ["plank"] = pile / 6 };
            if (map["prebuilt"] is JObject pre)
            {
                if (removeWalls) pre["walls"] = new JArray();
                if (removeTowers) pre["buildings"] = new JArray(((JArray)pre["buildings"]).Where(b => !((string)b["kind"]).Contains("tower")));
            }
            File.WriteAllText(Path.Combine(dir, "maps", Games.Map + ".json"), map.ToString());
            return dir;
        }

        /// <summary>"runner:3@0,husk:1@25,runner:5@50,husk:2@50" as groups (kind, how many, seconds after the night starts).</summary>
        public static (string enemy, int count, int delay)[] ParseWave(string s) =>
            s.Split(',').Select(p => { var kd = p.Split('@'); var kc = kd[0].Split(':'); return (kc[0], int.Parse(kc[1]), kd.Length > 1 ? int.Parse(kd[1]) : 0); }).ToArray();

        /// <summary>
        /// The timed bench (his "did you time it? If the volley cleans the swarm in 5 sec instead of 30, the wall takes less dmg"): a crowd
        /// held at the map's wall, against 1, 2 or 3 towers of one kind fed with plain wood (the map's own tower taken out, the bench
        /// allows the kind whatever the stage). Per run: seconds from the first tower with a target to the last monster dead, the damage the
        /// wall took, pieces lost, damage to the fire. Towers are compared by this from now on, not by total damage.
        ///   make concept-learner-chunk ARGS="bench-time"   adds its table to out/bench-time.txt
        /// With --wave "runner:3@0,husk:1@25,runner:5@50,husk:2@50" --towers arrow_tower --counts 2,3 --keep-tower yes it times one wave idea.
        /// </summary>
        public static int Time(string content, Dictionary<string, string> a)
        {
            var kinds = a.GetValueOrDefault("towers", "arrow_tower,volley_tower,ballista_mast").Split(',');
            var counts = a.GetValueOrDefault("counts", "1,2,3").Split(',').Select(int.Parse).ToArray();
            bool keep = a.GetValueOrDefault("keep-tower", "no") == "yes";
            var waves = new List<(string name, (string, int, int)[] groups)>();
            if (a.TryGetValue("wave", out var given)) waves.Add((given, ParseWave(given)));
            else
            {
                foreach (int n in new[] { 10, 20, 40 }) waves.Add(($"runner x{n}", new[] { ("runner", n, 0) }));
                foreach (int n in new[] { 1, 3, 5 }) waves.Add(($"husk x{n}", new[] { ("husk", n, 0) }));
            }
            string root = Path.Combine(Program.Here(), "out", "bench-content");
            var dirs = waves.Select((w, wi) => WaveContent(content, Path.Combine(root, $"t{wi}"), w.groups, false, !keep, 3000)).ToArray();
            var jobs = (from wi in Enumerable.Range(0, waves.Count) from k in kinds from c in counts select (wi, k, c)).ToList();
            var rows = new string[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, j => rows[j] = Timed(dirs[jobs[j].wi], waves[jobs[j].wi].name, jobs[j].k, jobs[j].c));
            var sb = new StringBuilder();
            sb.AppendLine($"Timed bench, abbey night 1, a crowd held at the map's wall, hero not fighting, towers fed with wood{(keep ? ", the map's own arrow tower kept" : ", the map's own tower taken out")}, {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine("wave | tower kind | towers asked | towers that fired | seconds from the first target to the last monster killed | monsters left alive at dawn | each group cleared at (seconds into the night; the last one when the night ends) | wall damage | wall pieces lost | fire damage | killed by towers | watched every (s)");
            foreach (var r in rows) sb.AppendLine(r);
            File.AppendAllText(Path.Combine(Program.Here(), "out", "bench-time.txt"), sb.ToString() + "\n");
            Console.Write(sb.ToString());
            return 0;
        }

        /// <summary>
        /// The economy ceiling, measured not learned (his second anchor, 23 Nov: "even if you were to focus only on economy and let the hero
        /// kill the wave, 4k wood is too much. We should barely make it to upgrade to stone night 2"): only lumber camps, asked for whenever
        /// the bots' income script has a spot, the hero fighting so no tower is needed, two nights. Per value tried (--tweaks, a list of
        /// row tweaks separated by ';', "none" for today's content): camps standing at each dusk, wood into the pile on day 1 and on day 2.
        ///   make concept-learner-chunk ARGS="bench-eco --tweaks none;lumber_camp.secondsPerItem=2"   adds to out/bench-eco.txt
        /// </summary>
        public static int Eco(string content, Dictionary<string, string> a)
        {
            var tweaks = a.GetValueOrDefault("tweaks", "none").Split(';');
            var rows = new string[tweaks.Length];
            var dirs = tweaks.Select(t => t == "none" || t.StartsWith("cap=") ? content : Program.Tweaked(content, t)).ToArray();
            Parallel.For(0, tweaks.Length, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i =>
            {
                var plan = EcoPlan();
                int cap = tweaks[i].StartsWith("cap=") ? int.Parse(tweaks[i].Substring(4)) : 0;   // "cap=3": no more camps once 3 stand
                plan.Scorer = (bot, need) => need == "need:income" && (cap == 0 || Policy.Extractors(bot.Game) < cap) ? 2 : -1;
                var r = Tournament.Play(dirs[i], ContentSet.FromDirectory(dirs[i]), "concept", Games.Map, 1, 2, plan: plan);
                if (r.Error != null) { rows[i] = $"{tweaks[i]} | error: {r.Error}"; return; }
                string Night(int n)
                {
                    var x = r.Nights.FirstOrDefault(y => y.Night == n);
                    return x == null ? "not reached | -" : $"{(x.StandingAtDusk.TryGetValue("lumber_camp", out int c) ? c : 0)} | {x.PileAdded}";
                }
                rows[i] = $"{tweaks[i]} | {Night(1)} | {Night(2)} | {(r.LostNight > 0 ? "falls on night " + r.LostNight : "holds both")} | hero kills night 1: {(r.Nights.Count > 0 ? Games.HeroKills(r.Nights[0]) : 0)}";
            });
            var sb = new StringBuilder();
            sb.AppendLine($"Economy ceiling, abbey, only lumber camps (the bots' income script), the hero fighting, content {Program.ContentStamp(content)}, day 1 lasts {Program.Day1Seconds:0} s, {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine("value tried | camps at dusk 1 | wood into the pile on day 1 | camps at dusk 2 | wood into the pile on day 2 | nights | hero");
            foreach (var r in rows) sb.AppendLine(r);
            File.AppendAllText(Path.Combine(Program.Here(), "out", "bench-eco.txt"), sb.ToString() + "\n");
            Console.Write(sb.ToString());
            return 0;
        }

        /// <summary>
        /// The hero bench (23 Nov, "maybe we should also balance him"): the hero alone, no tower (the map's own taken out), nothing built,
        /// against night 1 as the content has it and against single groups. Per run: his kills, damage to the fire, his own life lost and
        /// deaths, seconds from the first monster seen to the last one killed. He stands where the bots' default night stand puts him.
        ///   make concept-learner-chunk ARGS="bench-hero"   writes out/bench-hero.txt
        /// </summary>
        public static int Hero(string content, Dictionary<string, string> a)
        {
            var waves = new List<(string name, (string, int, int)[] groups)> { ("night 1 as the content has it", null) };
            foreach (var w in a.GetValueOrDefault("waves", "runner:10@0;runner:20@0;runner:40@0;husk:3@0;husk:5@0").Split(';')) waves.Add((w, ParseWave(w)));
            // where he stands at night: "default" (the bots' own stand) or "x,y" (a stand move, for example 2,-7: on the road behind the gate)
            // who moves him: "scripted" (the bots' fixed hero) or "learned" (the chooser ranks his choices each second); or "x,y": scripted from a fixed stand
            var stands = a.GetValueOrDefault("stands", "scripted+learned").Split('+', ';');
            var basePlan = Games.BasePlan();
            var learned = new Policy(Learn.State.Load(basePlan).BestW ?? Learn.State.Load(basePlan).Mean).Into(basePlan).Scorer;
            var heroRow = JObject.Parse(File.ReadAllText(Path.Combine(content, "hero.json")));
            double bowDps = (double)heroRow["bowDamage"] * (double)heroRow["bowShotsPerSecond"], reach = (double)heroRow["bowRange"];
            string root = Path.Combine(Program.Here(), "out", "bench-content");
            var jobs = (from st in stands from wi in Enumerable.Range(0, waves.Count) select (st, wi)).ToList();
            var rows = new string[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, j =>
            {
                var (stand, i) = jobs[j];
                string dir = WaveContent(content, Path.Combine(root, $"h{j}"), waves[i].groups, false, true, 0);
                var plan = Games.BasePlan(); plan.Hero = stand == "learned" || stand == "bow" || stand == "sword-wall" ? "fight" : "scripted"; plan.Allow = new HashSet<string>();
                if (stand.Contains(',')) { var xy = stand.Split(','); plan.Moves.Add(new PlanBot.Move { Do = "stand", At = new Hollowtide.Core.Vec2(float.Parse(xy[0]), float.Parse(xy[1])) }); }
                int firstReach = -1, last = -1, prev = 0, lastLook = -1, shooting = 0, idleInReach = 0, noneInReach = 0, walking = 0, looks = 0, sword = 0, back = 0;
                PlanBot seen0 = null;
                double nearestEver = 1e9;
                void Look(Sim sim)
                {
                    if (sim.TickCount == lastLook || sim.State.Clock.Phase != Phase.Night) return;
                    lastLook = sim.TickCount; looks++;
                    var st = sim.State; var h = st.Hero; var e = st.Enemies;
                    int alive = 0; double nearest = 1e9;
                    for (int s = 0; s < e.High; s++)
                        if (e.IsAlive(s)) { alive++; double dx = e.X[s] - h.Pos.x, dy = e.Y[s] - h.Pos.y; nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dy * dy)); }
                    nearestEver = Math.Min(nearestEver, nearest);
                    bool inReach = nearest <= reach;
                    if (inReach && firstReach < 0) firstReach = sim.TickCount;
                    if (alive < prev) last = sim.TickCount;
                    prev = alive;
                    if (firstReach < 0) return;
                    if (h.Weapon == Weapon.Sword) sword++;
                    if (seen0 != null && seen0.Facts().Any(f => f.Name == "acted:hero:back" && f.Value > 0)) back = 1;
                    if (h.State == HeroState.Shooting) shooting++;
                    else if (h.State == HeroState.Walking) walking++;
                    else if (inReach) idleInReach++;
                    else noneInReach++;
                }
                plan.Chooser = (sim, concept) => { Look(sim); return true; };
                // "bow": he stands and shoots, never the sword; "sword-wall": he goes to the wall where they pile up (else guards, else stands) with the sword
                plan.Scorer = (bot, need) =>
                {
                    seen0 = bot; Look(bot.Game);
                    if (!need.StartsWith("hero:")) return -1;
                    if (stand == "learned") return learned(bot, need);
                    if (stand == "bow") return need == "hero:stand" || need == "hero:bow" ? 1 : -1;
                    if (stand == "sword-wall") return need == "hero:wall" ? 3 : need == "hero:guard" ? 2 : need == "hero:stand" || need == "hero:sword" ? 1 : -1;
                    return -1;
                };
                var r = Tournament.Play(dir, ContentSet.FromDirectory(dir), "concept", Games.Map, 1, 1, plan: plan);
                if (r.Error != null) { rows[j] = $"{stand} | {waves[i].name} | error: {r.Error}"; return; }
                var n = r.Nights.FirstOrDefault();
                if (n == null) { rows[j] = $"{stand} | {waves[i].name} | no night played"; return; }
                double dealt = n.DamageBy.Where(kv => kv.Key.StartsWith("hero")).Sum(kv => kv.Value);
                double perLook = looks > 0 ? 1.0 / 20.0 * (lastLook - (firstReach < 0 ? lastLook : firstReach)) / Math.Max(1, shooting + walking + idleInReach + noneInReach) : 0;
                double window = firstReach < 0 ? 0 : ((r.LostNight > 0 || last < firstReach ? r.Ticks : last) - firstReach) / 20.0;
                double expected = bowDps * window;
                rows[j] = $"{stand} | {waves[i].name} | {Games.HeroKills(n)} | {dealt:0} | {expected:0} | {(expected > 0 ? 100 * dealt / expected : 0):0}% | {window:0} | shooting {shooting * perLook:0} s, idle with a monster in reach {idleInReach * perLook:0} s, none in reach {noneInReach * perLook:0} s, walking {walking * perLook:0} s, sword in hand {sword * perLook:0} s, stepped back {(back > 0 ? "yes" : "no")} | {(nearestEver > 1e8 ? "-" : nearestEver.ToString("0.#"))} | {n.CoreDamage:0} | {(r.LostNight > 0 ? "the fire fell" : "held")} | {n.HeroDamageTaken:0} | {n.HeroDeaths}";
            });
            var sb = new StringBuilder();
            sb.AppendLine($"Hero bench, abbey night 1, the hero alone (no tower, nothing built), content {Program.ContentStamp(content)}, {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine($"his bow: {bowDps:0.#} damage a second, reach {reach:0.#} m (hero.json); expected damage = that times the seconds from the first monster in his reach to the last kill (or the fire falling)");
            sb.AppendLine("stand | wave | hero kills | damage he dealt | expected | share | seconds in the fight | what he did | nearest a monster came (m) | fire damage | night | hero life lost | hero deaths");
            foreach (var r in rows) sb.AppendLine(r);
            File.WriteAllText(Path.Combine(Program.Here(), "out", "bench-hero.txt"), sb.ToString());
            Console.Write(sb.ToString());
            return 0;
        }

        /// <summary>The hero alone on night 1 of a content (no tower, nothing built): does the fire stand, its damage, his kills.</summary>
        public static (bool held, double fire, int kills) HeroAlone(string content)
        {
            string dir = WaveContent(content, Path.Combine(Program.Here(), "out", "bench-content", "hero-alone"), null, false, true, 0);
            var plan = Games.BasePlan(); plan.Hero = "scripted"; plan.Allow = new HashSet<string>();
            plan.Scorer = (bot, need) => -1;
            var r = Tournament.Play(dir, ContentSet.FromDirectory(dir), "concept", Games.Map, 1, 1, plan: plan);
            var n = r.Nights.FirstOrDefault();
            return (r.Error == null && r.LostNight == 0, n?.CoreDamage ?? 0, n == null ? 0 : Games.HeroKills(n));
        }

        static PlanBot.Plan EcoPlan() { var p = Games.BasePlan(); p.Hero = "scripted"; p.Allow = new HashSet<string> { "lumber_camp" }; return p; }
        /// <summary>The pure economy play on a content: wood into the pile on day 1 and on day 2 (-1 when the night before was lost).</summary>
        /// <summary>Wood into the pile per day in a camps-only game (the bots' scripts, income always first), for the days the fire stands; at least one day.</summary>
        public static int[] EcoWoodDays(string contentDir, int nights)
        {
            var plan = EcoPlan();
            plan.Scorer = (bot, need) => need == "need:income" ? 2 : -1;
            var r = Tournament.Play(contentDir, ContentSet.FromDirectory(contentDir), "concept", Games.Map, 1, nights, plan: plan);
            return r.Nights.OrderBy(n => n.Night).Select(n => n.PileAdded - Games.HeroHands(r, n.Night)).ToArray();   // the makers only, the hero's hands taken out
        }

        public static (int day1, int day2) EcoWood(string contentDir)
        {
            var plan = EcoPlan();
            plan.Scorer = (bot, need) => need == "need:income" ? 2 : -1;
            var r = Tournament.Play(contentDir, ContentSet.FromDirectory(contentDir), "concept", Games.Map, 1, 2, plan: plan);
            int Day(int n) => r.Nights.FirstOrDefault(y => y.Night == n)?.PileAdded ?? -1;
            return (Day(1), Day(2));
        }

        /// <summary>The numbers of the last Timed run on this thread, for the balance rules.</summary>
        [ThreadStatic] public static (double fire, int wallsLost, double wallTaken, double seconds, bool fell) LastTimed;
        public static string Timed(string contentDir, string wave, string kind, int towers)
        {
            var plan = Games.BasePlan();
            plan.Allow = new HashSet<string> { "lumber_camp", kind };
            plan.Hero = "extra";
            var rec = new Recorder { Light = true };
            int nightStart = -1, first = -1, last = -1, looks = 0, lastLook = -1, peak = 0, prev = 0, left = 0; bool wasAlive = false;
            string leftWho = "";
            var emptyAt = new List<double>();
            void Look(Sim sim)
            {
                if (sim.TickCount == lastLook || sim.State.Clock.Phase != Phase.Night) return;
                lastLook = sim.TickCount; looks++;
                if (nightStart < 0) nightStart = sim.TickCount;
                var st = sim.State; bool fighting = false;
                for (int s = 0; s < st.Buildings.High && !fighting; s++)
                    if (st.Buildings.IsAlive(s) && st.IsTower(st.Buildings.Items[s]) && st.Buildings.Items[s].TargetId != 0) fighting = true;
                int alive = 0; var e = st.Enemies;
                for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) alive++;
                if (fighting && first < 0) first = sim.TickCount;
                if (peak >= 0 && alive < prev) last = sim.TickCount;   // the last moment a monster died
                peak = Math.Max(peak, alive); prev = alive; left = alive;
                // who is left, and where (23 Nov: one monster alive at dawn in every bench row, a scene for the core session)
                leftWho = string.Join("; ", Enumerable.Range(0, e.High).Where(i => e.IsAlive(i)).Take(3).Select(i => $"{sim.Content.Tables.Enemies[e.Kind[i]].Name} at ({e.X[i]:0},{e.Y[i]:0}) hp {e.Hp[i]:0}"));
                // a group counts as cleared when one monster or none is left: in every bench run one straggler stays alive to dawn and never reaches the fire
                if (alive > 1) wasAlive = true;
                else if (wasAlive) { wasAlive = false; emptyAt.Add((sim.TickCount - nightStart) / 20.0); }
            }
            plan.Chooser = (sim, concept) => { Look(sim); return true; };
            plan.Scorer = (bot, need) =>
            {
                rec.Bot = bot; Look(bot.Game);
                if (need == "need:damage") return bot.Facts().First(f => f.Name == "towers").Value < towers ? 2 : -1;
                return need == "need:supply" ? 1 : -1;
            };
            var r = Tournament.Play(contentDir, ContentSet.FromDirectory(contentDir), "concept", Games.Map, 1, 1, plan: plan);
            if (r.Error != null) return $"{wave} | {kind} | {towers} | error: {r.Error}";
            var n = r.Nights.FirstOrDefault(); var b = rec.Bot?.Nights.FirstOrDefault();
            if (n == null || b == null) return $"{wave} | {kind} | {towers} | no night played";
            // who is really left (23 Nov, the core session): a cleared night ends on the tick of its last kill, so the last look inside the
            // night always saw one monster alive. The game's own list says who was out when a night reached its time limit; empty: cleared.
            {
                var cap = rec.Bot.Game.State.CapSurvivors;
                left = cap?.Count ?? 0;
                leftWho = left == 0 ? "" : string.Join("; ", cap.Take(3).Select(c => $"{c.Kind} at ({c.Pos.x:0},{c.Pos.y:0}) {c.State}, still {c.StillSeconds:0} s"));
                if (left == 0 && r.LostNight == 0 && nightStart >= 0) { last = r.Ticks; emptyAt.Add((r.Ticks - nightStart) / 20.0); }
            }
            double every = looks > 1 && nightStart >= 0 ? (lastLook - nightStart) / 20.0 / looks : 0;
            string time = r.LostNight > 0 ? "the fire fell" : first < 0 ? "no tower had a target" : last > first ? ((last - first) / 20.0).ToString("0") : "none died";
            LastTimed = (n.CoreDamage, b.WallsLost, b.WallsTaken, r.LostNight == 0 && last > first && first >= 0 ? (last - first) / 20.0 : -1, r.LostNight > 0);
            return $"{wave} | {kind} | {towers} | {b.Towers.Values.Count(t => t.Shots > 0)} of {b.Towers.Count} | {time} | {left}{(left > 0 ? " (" + leftWho + ")" : "")} | {string.Join(" ", emptyAt.Select(t => t.ToString("0")))} | {b.WallsTaken:0} | {b.WallsLost} | {n.CoreDamage:0} | {Games.TowerKills(n)} | {every:0.0} | stuck monsters the game saw: {(r.Stuck.Count == 0 ? "none" : string.Join("; ", r.Stuck.Skip(Math.Max(0, r.Stuck.Count - 2))))} | towers (place, shots, seconds empty): {string.Join("; ", b.Towers.Values.Select(t => $"({t.At.x:0.#},{t.At.y:0.#}) {t.Shots} {t.EmptySeconds}"))}";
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
                if (need == "need:damage") return bot.Facts().First(f => f.Name == "towers").Value < towers ? 2 : -1;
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
