using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// What he reads: the night each test game falls on (never a total, never against another bot, his words 23 Nov), what killed it, and
    /// the learnt chooser as advice. A new record (the test games fall later) is written to out/records.log and re-filmed into his Replays.
    /// </summary>
    public static class Report
    {
        static string Out(string name) { Directory.CreateDirectory(Path.Combine(Program.Here(), "out")); return Path.Combine(Program.Here(), "out", name); }

        /// <summary>The best chooser so far, or the mean when none is kept yet.</summary>
        /// <summary>--policy file: an older chooser kept in a file (a record's "policy", read by name) instead of the current best, for a like for like look.</summary>
        public static string PolicyFile;
        internal static PlanBot.Plan Best(PlanBot.Plan basePlan, out Policy policy)
        {
            var st = Learn.State.Load(basePlan);
            policy = new Policy(st.Played);
            if (PolicyFile != null)
            {
                var j = JObject.Parse(File.ReadAllText(PolicyFile));
                policy = new Policy(Policy.Read((JObject)(j["policy"] ?? j), Policy.Start(basePlan)));
            }
            var p = policy.Into(basePlan); p.Name = "concept-learner";
            return p;
        }

        /// <summary>The night a game falls on, or "held 9" when it held them all.</summary>
        public static string FallsOn(Tournament.GameResult r) => r.LostNight > 0 ? $"{r.LostNight}" : $"held {r.LastNight}";

        /// <summary>What hurt the fire on the night it fell, the worst three.</summary>
        static string Killers(Tournament.GameResult r)
        {
            var n = r.Nights.FirstOrDefault(x => x.Night == r.LostNight);
            if (n == null) return "";
            return string.Join(", ", n.CoreDamageBy.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key} {kv.Value:0}"));
        }

        public static int Eval(string content, Dictionary<string, string> a)
        {
            var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-4"));
            int nights = int.Parse(a.GetValueOrDefault("nights", "9"));
            var basePlan = Games.BasePlan();
            var mine = Best(basePlan, out var policy);
            var recs = seeds.Select(_ => new Recorder()).ToArray();
            var games = new Tournament.GameResult[seeds.Count];
            string hero = a.GetValueOrDefault("hero", null);   // --hero fight: the test games with the hero fighting; default: the plan's own (he does not attack)
            Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => games[i] = Games.Play(content, mine, seeds[i], nights, recs[i], hero));
            var rec = new Recorder();
            foreach (var r in recs) rec.Merge(r);
            int gen = Learn.State.Load(basePlan).Generation;
            string falls = $"stage {Games.Stage}, {(hero == "fight" ? "hero fighting (his choices by the chooser)" : "hero not fighting")}: falls on nights " + string.Join(", ", games.Select(FallsOn));
            var sb = new StringBuilder();
            sb.AppendLine($"Concept learner, abbey, test seeds {a.GetValueOrDefault("seeds", "1-4")}, generation {(PolicyFile != null ? "of " + Path.GetFileName(PolicyFile) : gen.ToString())}, games to night {nights}: {falls}");
            sb.AppendLine($"  content {Program.ContentStamp(content)}, day 1 lasts {Program.Day1Seconds:0} s");
            var toBar = new int[seeds.Count];
            for (int i = 0; i < seeds.Count; i++)
            {
                toBar[i] = Games.HeldToBar(games[i], recs[i], out string why);
                sb.AppendLine($"  seed {seeds[i]}: falls on {FallsOn(games[i])}; nights held to his bar {toBar[i]}{(why == "" ? "" : " (" + why + ")")}");
                { bool camp = Games.CampFirst(games[i], out string cfl); sb.AppendLine($"    camp first: {(camp ? "yes" : "NO")}; {cfl}"); }
                foreach (var n in games[i].Nights)
                {
                    var b = recs[i].Bot?.Nights.FirstOrDefault(x => x.Night == n.Night);
                    if (b != null && b.Towers.Count > 0)
                        sb.AppendLine($"    towers of night {n.Night} (where, damage dealt, shots, seconds empty, when it first stood): {string.Join("; ", b.Towers.Values.OrderByDescending(t => t.Dealt).Select(t => $"({t.At.x:0.#},{t.At.y:0.#}) {t.Dealt:0} {t.Shots} {t.EmptySeconds} {(t.StoodDay < 0 ? "never seen" : $"day {t.StoodDay} t={t.StoodSecond}s")}"))}");
                    sb.AppendLine($"    night {n.Night}: fight {recs[i].FightSeconds(n.Night):0} s (first target to last kill), reward {Games.Reward(games[i], recs[i]):0}; towers that fired {b?.Towers.Values.Count(t => t.Shots > 0) ?? 0} of {b?.Towers.Count ?? 0}; fire damage {n.CoreDamage:0}; wall damage {b?.WallsTaken ?? 0:0}, walls lost {b?.WallsLost ?? 0}; kills towers {Games.TowerKills(n)} hero {Games.HeroKills(n)}; "
                                + $"damage by towers {b?.Towers.Values.Sum(t => t.Dealt) ?? 0:0}; ammo used {b?.Towers.Values.Sum(t => t.Ammo) ?? 0:0}; seconds empty per tower {(b == null || b.Towers.Count == 0 ? "no tower" : string.Join(" ", b.Towers.Values.Select(t => t.EmptySeconds)))}; repair cost {b?.RepairCost ?? 0:0}; wood into the pile that day {n.PileAdded}, wood left at nightfall {(recs[i].WoodAtNightfall.TryGetValue(n.Night, out int wl) ? wl : 0)}; buildings idle for lack of belt, input or shots at dusk {n.NotConnectedAtDusk}, seconds idle by cause {(n.IdleProducerSeconds.Count == 0 ? "none" : string.Join(", ", n.IdleProducerSeconds.Select(kv => $"{kv.Key} {kv.Value}")))}; at the dawn after: planks made ready {(recs[i].AtDawn.TryGetValue(n.Night, out var dw) ? dw.planks : 0)} (in the pile or in plank towers built), refiners {(recs[i].AtDawn.TryGetValue(n.Night, out var dw2) ? dw2.sawmills : 0)}; standing {string.Join(", ", n.StandingAtDusk.Where(kv => kv.Key.Contains("camp") || kv.Key.Contains("tower") || kv.Key.Contains("mill") || kv.Key.Contains("wall")).Select(kv => $"{kv.Key} {kv.Value}"))}");
                }
            }
            sb.AppendLine();
            sb.Append(Advice(policy, rec));
            bool look = a.GetValueOrDefault("record", "yes") == "no";   // a look only (the bots, before a script commit): its own files, no record, no films
            File.WriteAllText(Out(look ? "advice-look.txt" : "advice.txt"), sb.ToString());
            if (!look) File.WriteAllText(Out("best-chooser.json"), policy.Json().ToString());
            File.WriteAllText(Out(look ? "why-look.txt" : "why.txt"), $"generation {gen}: {falls}\n" + string.Concat(games.Select(Why.Explain)));
            Console.Write(sb.ToString());

            // the three kinds of game apart (the hero drill and everything together beside the base alone above), with the hero's own numbers
            if (a.GetValueOrDefault("kinds", "no") == "yes")
                foreach (var kd in Games.Kinds)
                {
                    var krecs = seeds.Select(_ => new Recorder { Light = true }).ToArray();
                    var kg = new Tournament.GameResult[seeds.Count];
                    Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => kg[i] = Games.Play(content, mine, seeds[i], nights, krecs[i], kd.Hero, kd.Drill));
                    var n0 = kg[0].Nights.FirstOrDefault(); var b0 = krecs[0].Bot?.Nights.FirstOrDefault();
                    string line = $"  {kd.Name}: score {Enumerable.Range(0, seeds.Count).Average(i => kd.Drill ? Games.DrillReward(kg[i], krecs[i]) : Games.Reward(kg[i], krecs[i])):0}, falls on nights {string.Join(", ", kg.Select(FallsOn))}; seed {seeds[0]} night 1: fire damage {n0?.CoreDamage ?? 0:0}, wall damage {b0?.WallsTaken ?? 0:0}, pieces lost {b0?.WallsLost ?? 0}, towers {b0?.Towers.Count ?? 0}, kills towers {(n0 == null ? 0 : Games.TowerKills(n0))} hero {(n0 == null ? 0 : Games.HeroKills(n0))}, hero life lost {n0?.HeroDamageTaken ?? 0:0}, deaths {n0?.HeroDeaths ?? 0}, sword in hand {krecs[0].SwordSeconds} s, his seconds by choice: {(krecs[0].HeroSeconds.Count == 0 ? "none" : string.Join(", ", krecs[0].HeroSeconds.Select(kv => $"{kv.Key.Replace("hero:", "")} {kv.Value}")))}";
                    Console.WriteLine(line);
                    File.AppendAllText(Out(look ? "advice-look.txt" : "advice.txt"), line + "\n");
                }
            // --scales 0.75,1.25,1.5,2: the same chooser on held out variants of the wave (never trained on): a good brain builds more when more comes
            if (a.TryGetValue("scales", out var scales))
                foreach (var sc in scales.Split(','))
                {
                    double x = double.Parse(sc, System.Globalization.CultureInfo.InvariantCulture);
                    string dir = Games.Variant(content, Path.Combine(Program.Here(), "out", "variant-content", "held-out-" + sc), nights, x, _ => 1.0);
                    var vrec = new Recorder { Light = true };
                    var g = Games.Play(dir, mine, seeds[0], nights, vrec);
                    string line = $"  wave x{sc} (held out, seed {seeds[0]}): falls on {FallsOn(g)}; " + string.Join("; ", g.Nights.Select(n =>
                    {
                        var b = vrec.Bot?.Nights.FirstOrDefault(y => y.Night == n.Night);
                        return $"night {n.Night}: towers {b?.Towers.Count ?? 0} ({b?.Towers.Values.Count(t => t.Shots > 0) ?? 0} fired), fire damage {n.CoreDamage:0}, wall damage {b?.WallsTaken ?? 0:0}, pieces lost {b?.WallsLost ?? 0}, camps {(n.StandingAtDusk.TryGetValue("lumber_camp", out int cc) ? cc : 0)}";
                    }));
                    Console.WriteLine(line);
                    File.AppendAllText(Out(look ? "advice-look.txt" : "advice.txt"), line + "\n");
                }
            // each test game's own trail, for the bots: what every need and the belts did, and what could not be done
            for (int i = 0; i < seeds.Count; i++)
                File.WriteAllLines(Out($"botlog-{(look ? "look-" : "")}seed{seeds[i]}.txt"),
                    new[] { $"generation {gen}, games to night {nights}, content {Program.ContentStamp(content)}: {FallsOn(games[i])}", "== log ([need:...] and [belts] lines)" }
                    .Concat(games[i].PlanLog.Where(l => l.StartsWith("[need:") || l.StartsWith("[belts]") || l.StartsWith("[night]")))
                    .Concat(new[] { "== could not do" }).Concat(games[i].PlanSkipped));
            if (look) return 0;
            // a record: the nights held to his bar, per test game sorted, each as many or more, and one more (so no game gets worse for another)
            var held = toBar.OrderBy(x => x).ToArray();
            var recFile = Out("record.json");
            var old = File.Exists(recFile) ? ((JArray)JObject.Parse(File.ReadAllText(recFile))["held"]).Select(x => (int)x).ToArray() : null;
            bool better = old == null || old.Length != held.Length || (held.Zip(old, (h, o) => h >= o).All(x => x) && held.Zip(old, (h, o) => h > o).Any(x => x));
            if (better)
            {
                File.WriteAllText(recFile, new JObject { ["held"] = new JArray(held), ["generation"] = gen, ["falls"] = falls, ["policy"] = policy.Json() }.ToString());
                File.AppendAllText(Out("records.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm} generation {gen}: {falls}\n");
                File.WriteAllText(Out($"record-advice-gen{gen}.txt"), sb.ToString());   // the record's own numbers, kept
                Console.WriteLine($"NEW RECORD: {falls}");
                Film(content, mine, games, nights);
            }
            return 0;
        }

        /// <summary>
        /// The chooser in words. Per concept: the nights it ran on (more than half the times it was asked), and the part of the situation that
        /// pushes it most (the biggest weight after its own leaning). Then per situation: the three concepts it leans on most.
        /// </summary>
        public static string Advice(Policy policy, Recorder rec)
        {
            var sb = new StringBuilder();
            var cs = Policy.Concepts;
            sb.AppendLine("Advice, concept by concept (on: the nights it ran on in the test games; pushed by: what in the situation moves it most)");
            for (int c = 0; c < cs.Length; c++)
            {
                var nightsOn = rec.ByNight.Where(kv => kv.Key.concept == c && kv.Value.Asks > 0).OrderBy(kv => kv.Key.night).Select(kv => (kv.Key.night, on: kv.Value.Yes * 2 > kv.Value.Asks)).ToList();
                string when = nightsOn.Count == 0 ? "never asked" : nightsOn.All(x => x.on) ? "always" : nightsOn.All(x => !x.on) ? "never" : "on nights " + Ranges(nightsOn.Where(x => x.on).Select(x => x.night).ToList());
                int strongest = Enumerable.Range(1, Situation.Size - 1).OrderByDescending(i => Math.Abs(policy.W[c * Situation.Size + i])).First();
                double w = policy.W[c * Situation.Size + strongest];
                sb.AppendLine($"  {cs[c],-12} {when}; pushed {(w >= 0 ? "on" : "off")} by {Situation.Parts[strongest].Name} ({w:+0.0;-0.0}): {Situation.Parts[strongest].What}");
            }
            sb.AppendLine();
            sb.AppendLine("Which concepts weigh most in which situation (mean score when asked; above 0 means it runs)");
            foreach (var tag in rec.Cells.Keys.Select(k => k.tag).Where(t => !t.Contains(" and ")).Distinct().OrderBy(TagOrder))
            {
                var top = rec.Cells.Where(kv => kv.Key.tag == tag && kv.Value.Asks > 0).Select(kv => (c: kv.Key.concept, s: kv.Value.Score / kv.Value.Asks)).OrderByDescending(x => x.s).ToList();
                var off = top.Where(x => x.s <= 0).Select(x => cs[x.c]).ToList();
                sb.AppendLine($"  {tag,-18} first {string.Join(", ", top.Take(3).Select(x => $"{cs[x.c]} {x.s:0.0}"))}{(off.Count > 0 ? "; off: " + string.Join(", ", off) : "")}");
            }
            // The combinations: where the hidden layer moves a concept's score most (its mean push in that situation, pairs of situations
            // included), so what it learnt beyond one weight per part shows. The order above already counts it.
            var moved = rec.Cells.Where(kv => kv.Value.Asks >= 20).Select(kv => (kv.Key.tag, c: kv.Key.concept, h: kv.Value.Hidden / kv.Value.Asks, s: kv.Value.Score / kv.Value.Asks))
                                 .OrderByDescending(x => Math.Abs(x.h)).Take(12).ToList();
            sb.AppendLine();
            sb.AppendLine("Combinations it learnt (where the hidden layer pushes a concept most; flips means it changes on to off or back)");
            if (moved.Count == 0 || Math.Abs(moved[0].h) < 0.05) sb.AppendLine("  none yet: the hidden layer moves no score by 0.05 or more");
            else foreach (var x in moved.Where(x => Math.Abs(x.h) >= 0.05))
                sb.AppendLine($"  {x.tag,-34} {cs[x.c],-22} pushed {(x.h >= 0 ? "on" : "off")} by {Math.Abs(x.h):0.00}, score {x.s:+0.0;-0.0}{((x.s > 0) != (x.s - x.h > 0) ? ", flips" : "")}");
            return sb.ToString();
        }

        static int TagOrder(string t) => t.StartsWith("nights") ? 0 : 1;

        static string Ranges(List<int> n)
        {
            var parts = new List<string>();
            for (int i = 0; i < n.Count;)
            {
                int j = i;
                while (j + 1 < n.Count && n[j + 1] == n[j] + 1) j++;
                parts.Add(i == j ? $"{n[i]}" : $"{n[i]} to {n[j]}");
                i = j + 1;
            }
            return string.Join(", ", parts);
        }

        /// <summary>
        /// Its best and worst test game as films, written by the bots' own film writer (hash checked), then added to his Replays menu next to
        /// the films already there (install_films.sh replaces the whole folder, so this adds instead): its old films and their index lines go,
        /// the others stay.
        /// </summary>
        public static int Films(string content, Dictionary<string, string> a)
        {
            var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-4"));
            int nights = int.Parse(a.GetValueOrDefault("nights", "9"));
            var mine = Best(Games.BasePlan(), out _);
            if (a.TryGetValue("hero", out var hero)) mine.Hero = hero;   // --hero fight: the film of the real game, the hero's choices by the chooser
            var results = new Tournament.GameResult[seeds.Count];
            Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => results[i] = Games.Play(content, mine, seeds[i], nights));
            // --films no: the record only (24 Nov, his word: films are not made any more for him, a record is enough)
            return Film(content, mine, results, nights, a.GetValueOrDefault("name", "Concept learner").Replace('_', ' '), a.GetValueOrDefault("films", "yes") != "no");   // --name with _ for spaces
        }

        /// <summary>name: how the films show in his Replays (films of the same name are replaced, every other film stays).</summary>
        static int Film(string content, PlanBot.Plan mine, Tournament.GameResult[] results, int nights, string name = "Concept learner", bool film = true)
        {
            var ranked = results.OrderByDescending(r => Games.Reward(r)).ThenBy(r => r.Seed).ToList();   // the reward, so games that all fall on the same night are told apart by how long they lasted
            string Line(Tournament.GameResult r) => r.LostNight > 0 ? $"falls on night {r.LostNight} (seed {r.Seed})" : $"holds all {r.LastNight} nights (seed {r.Seed})";
            var picks = new List<(Tournament.GameResult, string)> { (ranked[0], $"best of {ranked.Count}: {Line(ranked[0])}") };
            if (ranked.Count > 1) picks.Add((ranked[^1], $"worst of {ranked.Count}: {Line(ranked[^1])}"));
            string outDir = Out("films-run");
            // the bots' writer names a game's files by who, map and seed, so two recordings of the same seed land in the same folder: a
            // record's keys folder kept the states of the game recorded before it (24 Nov, found by shift-audit: the Iterative record
            // held five key states of the Blank none game). The run's folders are emptied before anything is written.
            foreach (string sub in new[] { "films", "records" }) { string old = Path.Combine(outDir, sub); if (Directory.Exists(old)) Directory.Delete(old, true); }
            int filmed = 0;
            if (film)
            {
                Console.WriteLine(Tournament.Films(content, outDir, picks.Select(p => p.Item1).ToArray(), new[] { "concept" }, new[] { Games.Map }, 1, nights, Games.Threads, false,
                                                   new Dictionary<string, PlanBot.Plan> { ["concept"] = mine }, picks, _ => name));
                Stamp(Path.Combine(outDir, "films"), false);
                filmed = Install(Path.Combine(outDir, "films"), name);
            }
            // 24 Nov, his word "Let's have both for now": every filmed bot game also saves its commands (the record: log.txt with the sim
            // and content commits, a state at each dusk and dawn, the marks). The bots' writer plays the game again and throws when the
            // end hash differs, so a record that is written is the same game as the film.
            Console.WriteLine(Tournament.Films(content, outDir, picks.Select(p => p.Item1).ToArray(), new[] { "concept" }, new[] { Games.Map }, 1, nights, Games.Threads, true,
                                               new Dictionary<string, PlanBot.Plan> { ["concept"] = mine }, picks, _ => name));
            Stamp(Path.Combine(outDir, "records"), true);
            int recorded = InstallRecords(Path.Combine(outDir, "records"), film ? Path.Combine(outDir, "films") : null, name);
            return filmed != 0 ? filmed : recorded;
        }

        /// <summary>
        /// The sim and content commits of films and records written by a PINNED program. The bots' writer asks git about the folder it
        /// runs in, and a pin is a copy of a commit's files with no history of its own, so it writes "unknown". pinned.sh knows the
        /// commits and leaves them in the pin's STAMPS file (the last commit of sim and of content as of the pinned commit): they
        /// replace "unknown" in the index rows and, for a record, in the first line of its log.txt. Nothing else is touched.
        /// </summary>
        static void Stamp(string dir, bool record)
        {
            string src = Environment.GetEnvironmentVariable("PROOF_SRC"), file = src == null ? null : Path.Combine(src, "STAMPS");
            if (file == null || !File.Exists(file)) return;
            var st = File.ReadAllText(file).Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (st.Length < 2) return;
            var rows = JArray.Parse(File.ReadAllText(Path.Combine(dir, "index.json")));
            foreach (var e in rows)
            {
                if ((string)e["sim"] == "unknown") e["sim"] = st[0];
                if ((string)e["content"] == "unknown") e["content"] = st[1];
                // what the rules and the content are, whatever their commit is called (pinned.sh works them out; shift-audit's fields)
                if (st.Length >= 4) { e["rules_tree"] = st[2]; e["content_tree"] = st[3]; }
                string log = Path.Combine(dir, (string)e["file"], "log.txt");
                if (!record || !File.Exists(log)) continue;
                var lines = File.ReadAllLines(log);
                if (lines.Length == 0) continue;
                lines[0] = lines[0].Replace("\"sim\":\"unknown\"", $"\"sim\":\"{st[0]}\"").Replace("\"content\":\"unknown\"", $"\"content\":\"{st[1]}\"");
                File.WriteAllLines(log, lines);
                // the header grew by a few letters: the row's size is the record's size on disk again
                e["bytes"] = Directory.GetFiles(Path.Combine(dir, (string)e["file"]), "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            }
            File.WriteAllText(Path.Combine(dir, "index.json"), "[\n" + string.Join(",\n", rows.Select(e => e.ToString(Newtonsoft.Json.Formatting.None))) + "\n]\n");
        }

        /// <summary>
        /// Records from src (an index.json and one folder a record) into his records folder beside the films, each under a folder named
        /// like its film (FilmId). Rows of the same shown name are replaced, every other row is kept as it is. A record whose end hash
        /// is not its film's is refused and said.
        /// </summary>
        internal static int InstallRecords(string src, string films, string name)
        {
            string dst = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "hollowtide", "Hollowtide", "records");
            Directory.CreateDirectory(dst);
            var mine = JArray.Parse(File.ReadAllText(Path.Combine(src, "index.json")));
            // films == null: a record with no film beside it; the bots' writer has already refused a record whose end hash is not the played game's
            var filmRows = films == null ? null : JArray.Parse(File.ReadAllText(Path.Combine(films, "index.json")));
            var index = File.Exists(Path.Combine(dst, "index.json")) ? JArray.Parse(File.ReadAllText(Path.Combine(dst, "index.json"))) : new JArray();
            // a row of the same shown name, or of the same id (a row whose shown name was changed after it was written), is replaced
            var ids = new HashSet<string>(mine.Select(e => FilmId(e)));
            foreach (var old in index.Where(e => (string)e["personality"] == name || ids.Contains((string)e["id"])).ToList())
            {
                index.Remove(old);
                string d = Path.Combine(dst, (string)old["file"]);
                if (Directory.Exists(d) && !index.Any(e => (string)e["file"] == (string)old["file"])) Directory.Delete(d, true);
            }
            var sizes = new List<string>();
            foreach (var e in mine)
            {
                var film = filmRows?.FirstOrDefault(f => (string)f["map"] == (string)e["map"] && (string)f["seed"] == (string)e["seed"]);
                if (filmRows != null && (film == null || (string)film["hash"] != (string)e["hash"])) { Console.WriteLine($"records: NOT written, the record's end hash {(string)e["hash"]} is not its film's {(string)film?["hash"] ?? "(no film)"}"); return 4; }
                string id = FilmId(e), from = Path.Combine(src, (string)e["file"]), to = Path.Combine(dst, id);
                if (Directory.Exists(to)) Directory.Delete(to, true);
                foreach (string f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                {
                    string t = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t, true);
                }
                // every key state must be one of this game's own: no more keys than its dusks and dawns, and none after its end tick
                var keys = Directory.Exists(Path.Combine(to, "keys")) ? Directory.GetFiles(Path.Combine(to, "keys")).Select(Path.GetFileNameWithoutExtension).ToList() : new List<string>();
                var late = keys.Where(k => long.TryParse(new string(k.Where(char.IsDigit).ToArray()), out long tick) && tick > (long)e["end_tick"]).ToList();
                if (late.Count > 0) { Console.WriteLine($"records: NOT written, {id} holds {late.Count} key states after its own end tick {(long)e["end_tick"]} ({string.Join(", ", late.Take(5))}): another game's"); Directory.Delete(to, true); return 5; }
                e["id"] = id; e["file"] = id; index.Add(e);
                sizes.Add($"{id} {(long)e["bytes"] / 1048576.0:0.0} MB, {keys.Count} key states, end hash {(string)e["hash"]}{(filmRows != null ? " as its film" : ", end tick " + (string)e["end_tick"])}");
            }
            if (index.GroupBy(e => (string)e["id"]).Any(g => g.Count() > 1)) { Console.WriteLine("records: the index is NOT written: two rows with one id"); return 3; }
            File.WriteAllText(Path.Combine(dst, "index.json"), "[\n" + string.Join(",\n", index.Select(e => e.ToString(Newtonsoft.Json.Formatting.None))) + "\n]\n");
            Console.WriteLine($"records: {mine.Count} records added beside the films ({index.Count} in all) in {dst}: {string.Join("; ", sizes)}");
            return 0;
        }

        /// <summary>A film's own file name and id: its shown name in small letters and hyphens, then the map and the seed (two films never share a file).</summary>
        static string FilmId(JToken e)
        {
            string slug = new string(((string)e["personality"]).ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
            while (slug.Contains("--")) slug = slug.Replace("--", "-");
            return $"{slug.Trim('-')}-{(string)e["map"]}-{(string)e["seed"]}";
        }

        /// <summary>
        /// Films from src (an index.json and its film files) into his Replays. Each film gets its own file name and id from its shown name
        /// (23 Nov: four rows had pointed at one file, each new film replacing the one before). Rows of the same shown name are replaced;
        /// rows whose file is missing, or shared with a later row, are removed; an index with two rows on one file is never written.
        /// </summary>
        internal static int Install(string src, string name = null)
        {
            string dst = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "hollowtide", "Hollowtide", "films");
            Directory.CreateDirectory(dst);
            var mine = JArray.Parse(File.ReadAllText(Path.Combine(src, "index.json")));
            var index = File.Exists(Path.Combine(dst, "index.json")) ? JArray.Parse(File.ReadAllText(Path.Combine(dst, "index.json"))) : new JArray();
            var names = new HashSet<string>(mine.Select(e => (string)e["personality"]));
            if (name != null) names.Add(name);
            foreach (var old in index.Where(e => names.Contains((string)e["personality"])).ToList())
            {
                index.Remove(old);
                var f = Path.Combine(dst, (string)old["file"]);
                if (File.Exists(f) && !index.Any(e => (string)e["file"] == (string)old["file"])) File.Delete(f);
            }
            foreach (var e in mine)
            {
                string id = FilmId(e), from = Path.Combine(src, (string)e["file"]);
                e["id"] = id; e["file"] = id + ".film";
                File.Copy(from, Path.Combine(dst, id + ".film"), true);
                index.Add(e);
            }
            // rows that no longer have their own file: the file is gone, or a later row took it (the film on disk is the last one written)
            int removed = 0;
            for (int i = index.Count - 1; i >= 0; i--)
            {
                string f = (string)index[i]["file"];
                if (File.Exists(Path.Combine(dst, f)) && !index.Skip(i + 1).Any(e => (string)e["file"] == f)) continue;
                Console.WriteLine($"films: the row \"{(string)index[i]["personality"]}\" is removed, it has no file of its own ({f})");
                index.RemoveAt(i); removed++;
            }
            var twice = index.GroupBy(e => (string)e["file"]).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            var twiceId = index.GroupBy(e => (string)e["id"]).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (twice.Count > 0 || twiceId.Count > 0) { Console.WriteLine($"films: the index is NOT written: two rows on one file or id ({string.Join(", ", twice.Concat(twiceId))})"); return 3; }
            File.WriteAllText(Path.Combine(dst, "index.json"), "[\n" + string.Join(",\n", index.Select(e => e.ToString(Newtonsoft.Json.Formatting.None))) + "\n]\n");
            Console.WriteLine($"films: {mine.Count} films added to his Replays ({index.Count} in all, {removed} rows without their own file removed) in {dst}: {string.Join("; ", mine.Select(e => (string)e["file"]))}");
            return 0;
        }
    }
}
