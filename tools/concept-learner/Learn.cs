using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// The learning, the same shape as tools/learner (the cross-entropy method): a bell curve over every weight, each generation a
    /// population drawn from it in mirrored pairs plays the same fresh seeds, the curve moves to the best quarter. The difference is what it starts from and
    /// what it chooses: every concept the plan bot has (no plan of moves underneath since 23 Nov, his "drop lane bot"), each on or off by the situation; it begins
    /// with every concept leaning on. State in out/state.json, so training goes in chunks of a few minutes.
    /// </summary>
    public static class Learn
    {
        /// <summary>--state name: a side copy of the training state (out/name.json) for a trial that must not touch the main one.</summary>
        public static string StateName = "state";
        /// <summary>--play centre (default) or best: which weights of a state the games play.</summary>
        public static string Play = "centre";
        public static string StateFile => Path.Combine(Program.Here(), "out", StateName + ".json");

        public sealed class State
        {
            public int Generation; public double Best = double.MinValue;
            /// <summary>Games played and seconds trained so far (for the curves of a run).</summary>
            public long Games; public double Seconds;
            public double[] Mean, Spread, BestW;
            /// <summary>
            /// The weights that are PLAYED (test points, briefs, films, the pass of a night, guard weights): the centre of the bell curve
            /// since 24 Nov (design: the best copy is one of 48 picked on 3 seeds, its luck was in every verdict). --play best gives the old
            /// way. The other one is printed beside at each point.
            /// </summary>
            public double[] Played => Learn.Play == "best" ? (BestW ?? Mean) : Mean;
            public double[] NotPlayed => Learn.Play == "best" ? (BestW == null ? null : Mean) : BestW;
            public JArray History = new JArray();
            /// <summary>Starting leans applied to these weights by hand, once each (lean.json): what, when, each weight and the value added.</summary>
            public JArray Leans = new JArray();
            /// <summary>The shrinking floor (floor.json, a trial): the round the stage began at (-1: never used), what the stage was (reward version and nights), and per choice the round its floor was last set back.</summary>
            public int FloorFrom = -1; public string FloorKey; public JObject FloorFromByChoice = new JObject();
            /// <summary>All nudges and their floor times this (1 at the start; halved at each rollback: mode halve).</summary>
            public double NudgeScale = 1;

            public static State Load(PlanBot.Plan basePlan)
            {
                var start = Policy.Start(basePlan);
                var s = new State { Mean = start, Spread = Policy.StartSpread(), BestW = null };
                if (!File.Exists(StateFile)) return s;
                var j = JObject.Parse(File.ReadAllText(StateFile));
                s.Generation = (int)j["generation"]; s.Best = (double)j["best"];
                s.Games = (long?)j["games"] ?? 0; s.Seconds = (double?)j["seconds"] ?? 0;
                s.Mean = Policy.Read((JObject)j["mean"], start);
                s.Spread = Policy.Read((JObject)j["spread"], s.Spread);
                s.BestW = j["bestPolicy"] is JObject b ? Policy.Read(b, start) : null;
                s.History = (JArray)j["history"] ?? new JArray();
                s.Leans = (JArray)j["leans"] ?? new JArray();
                // a weight closed by a mask stays at zero and is never nudged, whatever an older file held
                var op = Policy.Open;
                for (int i = 0; i < op.Length; i++) if (!op[i]) { s.Mean[i] = 0; s.Spread[i] = 0; if (s.BestW != null) s.BestW[i] = 0; }
                // and a weight a mask has opened again must be able to move: it was saved with no nudge while closed
                var st0 = Policy.StartSpread();
                for (int i = 0; i < op.Length; i++) if (op[i] && s.Spread[i] <= 0) s.Spread[i] = st0[i];
                s.NudgeScale = (double?)j["nudgeScale"] ?? 1;
                s.FloorFrom = (int?)j["floorFrom"] ?? -1; s.FloorKey = (string)j["floorKey"]; s.FloorFromByChoice = (JObject)j["floorFromByChoice"] ?? new JObject();
                return s;
            }

            public void Save()
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StateFile));
                var o = new JObject
                {
                    ["generation"] = Generation, ["best"] = Best, ["games"] = Games, ["seconds"] = Math.Round(Seconds, 1),
                    ["mean"] = new Policy(Mean).Json(), ["spread"] = new Policy(Spread).Json(),
                    ["bestPolicy"] = BestW == null ? null : new Policy(BestW).Json(), ["history"] = History, ["leans"] = Leans,
                    ["nudgeScale"] = NudgeScale, ["floorFrom"] = FloorFrom, ["floorKey"] = FloorKey, ["floorFromByChoice"] = FloorFromByChoice,
                };
                File.WriteAllText(StateFile + ".tmp", o.ToString());
                File.Move(StateFile + ".tmp", StateFile, true);
            }
        }

        /// <summary>
        /// A one time starting lean (23 Nov, his "tweak the reinforcement learning so the brain learns to ... prioritise lumber jack early
        /// game. And economy first before the defense"; design: once, written down, repeatable): the values of lean.json are added to the
        /// centre of the named weights and to the best weights; the spread is left as it is, so training can still move them. A lean file
        /// already applied to a state (by its id) is refused. Usage: lean --state <name> [--file lean.json]
        /// </summary>
        public static int Lean(Dictionary<string, string> a)
        {
            var basePlan = Games.BasePlan();
            var st = State.Load(basePlan);
            string file = Path.Combine(Program.Here(), a.GetValueOrDefault("file", "lean.json"));
            var lean = JObject.Parse(File.ReadAllText(file));
            string id = (string)lean["id"];
            if (st.Leans.Any(l => (string)l["id"] == id)) { Console.WriteLine($"lean \"{id}\" is already in these weights: nothing done"); return 0; }
            var names = Policy.Names; int done = 0;
            foreach (JObject w in (JArray)lean["weights"])
            {
                int i = Array.IndexOf(names, (string)w["weight"]);
                if (i < 0) { Console.WriteLine($"lean: no weight named {w["weight"]}: stopped, nothing saved"); return 2; }
                double add = (double)w["add"];
                Console.WriteLine($"  {w["weight"]}: centre {st.Mean[i]:0.00} to {st.Mean[i] + add:0.00}{(st.BestW != null ? $", best {st.BestW[i]:0.00} to {st.BestW[i] + add:0.00}" : "")}");
                st.Mean[i] += add; if (st.BestW != null) st.BestW[i] += add; done++;
            }
            st.Leans.Add(new JObject { ["id"] = id, ["atRound"] = st.Generation, ["why"] = lean["why"], ["weights"] = lean["weights"] });
            st.Save();
            Console.WriteLine($"lean \"{id}\": {done} weights moved at round {st.Generation}, spread untouched");
            return 0;
        }

        /// <summary>
        /// A one time widening (design's yes, 23 Nov night): when the facts a group of inputs carries change meaning, the nudge size (the
        /// spread) of every weight reading such an input goes back to its starting size; the weights themselves stay. Written down like a
        /// lean (widen.json: id, why, the inputs by the start of their name) and refused a second time. Usage: widen --state name [--file widen.json]
        /// </summary>
        public static int Widen(Dictionary<string, string> a)
        {
            var st = State.Load(Games.BasePlan());
            var w = JObject.Parse(File.ReadAllText(Path.Combine(Program.Here(), a.GetValueOrDefault("file", "widen.json"))));
            string id = (string)w["id"];
            if (st.Leans.Any(l => (string)l["id"] == id)) { Console.WriteLine($"widening \"{id}\" is already in these weights: nothing done"); return 0; }
            // by the inputs the weights read (inputsStartingWith), or by the choices they belong to (choicesStartingWith: every weight of the choice)
            var starts = ((JArray)w["inputsStartingWith"] ?? new JArray()).Select(x => (string)x).ToList();
            var choices = ((JArray)w["choicesStartingWith"] ?? new JArray()).Select(x => (string)x).ToList();
            var open = Policy.Open;
            var names = Policy.Names; var start = Policy.StartSpread(); int done = 0; double before = 0;
            for (int i = 0; i < names.Length; i++)
            {
                // a weight's input is the part after "need|" or after "hN<"
                string input = names[i].Contains('<') ? names[i].Substring(names[i].IndexOf('<') + 1) : names[i].Substring(names[i].IndexOf('|') + 1);
                string choice = names[i].Contains('|') ? names[i].Substring(0, names[i].IndexOf('|')) : "";
                if (!open[i] || (!starts.Any(pre => input.StartsWith(pre, StringComparison.Ordinal)) && !(choice != "" && choices.Any(pre => choice.StartsWith(pre, StringComparison.Ordinal))))) continue;
                before += st.Spread[i] / start[i]; st.Spread[i] = start[i]; done++;
            }
            if (done == 0) { Console.WriteLine("widen: no weight reads such an input: stopped, nothing saved"); return 2; }
            // a corrected starting lean may ride with the widening (one id, one record): values added to the centre and the best copy
            var adds = w["weights"] as JArray;
            if (adds != null)
                foreach (JObject ad in adds)
                {
                    int i = Array.IndexOf(names, (string)ad["weight"]);
                    if (i < 0) { Console.WriteLine($"widen: no weight named {ad["weight"]}: stopped, nothing saved"); return 2; }
                    double add = (double)ad["add"];
                    Console.WriteLine($"  {ad["weight"]}: centre {st.Mean[i]:0.00} to {st.Mean[i] + add:0.00}");
                    st.Mean[i] += add; if (st.BestW != null) st.BestW[i] += add;
                }
            st.Leans.Add(new JObject { ["id"] = id, ["kind"] = "widening: nudge sizes back to their start, weights untouched", ["atRound"] = st.Generation, ["why"] = w["why"], ["commit"] = w["commit"], ["inputsStartingWith"] = w["inputsStartingWith"], ["choicesStartingWith"] = w["choicesStartingWith"], ["weights"] = done, ["added"] = adds });
            st.Save();
            Console.WriteLine($"widening \"{id}\": the nudge size of {done} weights back to its start at round {st.Generation} (it stood at {before / done:0.00} of the start on average)");
            return 0;
        }

        /// <summary>
        /// fresh-hidden --state name: the start of a shapes comparison (design, 24 Nov): the brain's direct weights are kept, every weight of
        /// the hidden layers goes back to zero with its starting nudge size, so each shape grows its own hidden layer from the same
        /// trained base. Written into the weights file's record; refused a second time.
        /// </summary>
        public static int FreshHidden(Dictionary<string, string> a)
        {
            var st = State.Load(Games.BasePlan());
            const string id = "fresh-hidden-layer-for-the-shapes";
            if (st.Leans.Any(l => (string)l["id"] == id)) { Console.WriteLine("fresh-hidden: already done on these weights: nothing done"); return 0; }
            var start = Policy.StartSpread(); int n = 0;
            for (int i = 0; i < st.Mean.Length; i++)
            {
                if (!Policy.IsHidden(i)) continue;
                st.Mean[i] = 0; st.Spread[i] = start[i]; n++;
            }
            st.BestW = (double[])st.Mean.Clone();
            st.Leans.Add(new JObject { ["id"] = id, ["kind"] = "the hidden layers' weights back to zero with their starting nudge size; the direct weights kept; the best copy set to the centre", ["atRound"] = st.Generation, ["weights"] = n });
            st.Save();
            Console.WriteLine($"fresh-hidden: {n} hidden layer weights back to zero at round {st.Generation}; {st.Mean.Length - n} direct weights kept");
            return 0;
        }

        /// <summary>
        /// halve --state name: after a rollback (design, 24 Nov: a centre that loses nights at a test point is not kept; the accepted one
        /// is put back and the nudges are halved): every nudge size and the floor under it times one half, recorded in the weights file.
        /// </summary>
        public static int Halve(Dictionary<string, string> a)
        {
            var st = State.Load(Games.BasePlan());
            for (int i = 0; i < st.Spread.Length; i++) st.Spread[i] *= 0.5;
            st.NudgeScale *= 0.5;
            st.Leans.Add(new JObject { ["id"] = $"nudges-halved-{st.Leans.Count(l => ((string)l["id"]).StartsWith("nudges-halved")) + 1}", ["kind"] = "a rollback: every nudge size and its floor halved", ["atRound"] = st.Generation, ["nudgeScale"] = st.NudgeScale });
            st.Save();
            Console.WriteLine($"halve: every nudge size halved at round {st.Generation}; the nudges now stand at {st.NudgeScale:0.###} of the recipe's size");
            return 0;
        }

        public static int Run(string content, Dictionary<string, string> a)
        {
            double minutes = double.Parse(a.GetValueOrDefault("minutes", "4"));
            int pop = int.Parse(a.GetValueOrDefault("pop", "48")), seedsPer = int.Parse(a.GetValueOrDefault("seeds", "4"));
            int nights = int.Parse(a.GetValueOrDefault("nights", "9"));
            var basePlan = Games.BasePlan();
            var st = State.Load(basePlan);
            int elite = Math.Max(2, pop / 4);
            var startSpread = Policy.StartSpread();
            var floor = startSpread.Select(x => x / 3).ToArray();   // the bell curve never narrows under a third of its start, so it keeps exploring
            // --floor floor.json (a trial): the floor falls in steps with the rounds since the stage began; a new night or new reward numbers
            // set it back for every weight (the stage's key changes), floor-reset sets it back for one choice. --floor-from N: the round
            // the stage began at, for weights that never trained with a shrinking floor.
            (int after, double share)[] steps = null;
            if (a.TryGetValue("floor", out string floorFile))
            {
                steps = FloorSteps(floorFile);
                string key = $"{Games.RewardVersion} | nights {nights}";
                if (st.FloorKey != key)
                {
                    st.FloorKey = key; st.FloorFrom = a.TryGetValue("floor-from", out string ff) && st.FloorFrom < 0 ? int.Parse(ff) : st.Generation; st.FloorFromByChoice = new JObject();
                    // the stage begins: every nudge starts at the floor's first step at most, the widened choices too (design, 24 Nov:
                    // "the widened choices at the same small size"), so no group of weights is nudged three times harder than the rest
                    for (int i = 0; i < st.Spread.Length; i++) st.Spread[i] = Math.Min(st.Spread[i], startSpread[i] * steps[0].share * st.NudgeScale);
                }
                Console.WriteLine($"{Program.Stamp()} shrinking floor ({floorFile}): the stage began at round {st.FloorFrom}; steps {string.Join(", ", steps.Select(x => $"from round {x.after} of the stage {x.share:0.####} of the start"))}");
            }
            var watch = Stopwatch.StartNew();
            Console.WriteLine($"{Program.Stamp()} chunk starts at generation {st.Generation}: {Policy.Size} weights{(Policy.Open.All(x => x) ? "" : $", {Policy.Open.Count(x => x)} of them open to the search (masks.json)")} ({Policy.Concepts.Length} needs x {Situation.Size} parts of the situation, plus {Policy.Hidden} hidden units), {pop} choosers x {seedsPer} seeds, {minutes} min");
            // --move 0.3: how far the centre goes toward the top quarter each round (0.7 until 24 Nov; 0.3 in the "small steps" recipe:
            // at eight nights five rounds at 0.7 walked the centre off a brain that held seven nights)
            double move = double.Parse(a.GetValueOrDefault("move", "0.7"), System.Globalization.CultureInfo.InvariantCulture);
            if (steps == null && st.NudgeScale != 1) for (int i = 0; i < floor.Length; i++) floor[i] *= st.NudgeScale;
            double lastGen = 0;
            // --generations N: stop after N rounds whatever the clock says (a proof run must not depend on how fast the machine was)
            int rounds = int.Parse(a.GetValueOrDefault("generations", "0")), startGen = st.Generation;
            while (rounds > 0 ? st.Generation - startGen < rounds : watch.Elapsed.TotalMinutes + lastGen / 60 < minutes)
            {
                double genStart = watch.Elapsed.TotalSeconds;
                if (steps != null)
                {
                    var nm = Policy.Names;
                    for (int i = 0; i < floor.Length; i++) floor[i] = st.NudgeScale * startSpread[i] * FloorShare(steps, st.Generation - Math.Max(st.FloorFrom, (int?)st.FloorFromByChoice[nm[i].Split('|')[0]] ?? -1));
                }
                // --draw N: another set of random draws for the same recipe (the repeats of a fair comparison); the games' seeds do not change
                var rnd = new Random(7000 + st.Generation + 100003 * int.Parse(a.GetValueOrDefault("draw", "0")));
                var seeds = Enumerable.Range(0, seedsPer).Select(i => (ulong)(10000 + st.Generation * seedsPer + i)).ToList();   // fresh each generation, never the test seeds
                var cands = new List<double[]>();
                if (st.BestW != null) cands.Add(st.BestW);   // the best so far plays again on the new seeds
                cands.Add((double[])st.Mean.Clone());
                cands.AddRange(Nudged(st.Mean, st.Spread, rnd, pop - cands.Count));
                // --variants yes: each training seed of the round plays a variant of the wave: its size times 0.75 to 1.5 and each monster kind
                // times 0.75 to 1.5 on its own, drawn from the round's number (a proof run repeats them), in copies of the content
                var contents = seeds.Select(_ => content).ToList();
                if (a.GetValueOrDefault("variants", "no") == "yes")
                {
                    string root = Path.Combine(Program.Here(), "out", "variant-content");
                    if (Directory.Exists(root)) foreach (var old in Directory.GetDirectories(root, StateName + "-g*")) if (!old.EndsWith($"-g{st.Generation}")) Directory.Delete(old, true);
                    for (int i = 0; i < seeds.Count; i++)
                    {
                        var vr = new Random(9000 + st.Generation * 31 + i);
                        double total = 0.75 + 0.75 * vr.NextDouble();
                        var kinds = new Dictionary<string, double>();
                        contents[i] = Games.Variant(content, Path.Combine(root, $"{StateName}-g{st.Generation}", $"s{i}"), nights, total, k => kinds.TryGetValue(k, out double x) ? x : kinds[k] = 0.75 + 0.75 * vr.NextDouble());
                    }
                }
                // the hero drill draws its waves from the top of the range (x1.25 to x1.5), so there is something to hold
                var drillContents = new List<string>(contents);
                if (a.GetValueOrDefault("variants", "no") == "yes" && a.GetValueOrDefault("hero", "") == "three")
                {
                    string root = Path.Combine(Program.Here(), "out", "variant-content");
                    string drillRoot = Path.Combine(Program.Here(), "out", "drill-content");
                    if (Directory.Exists(drillRoot)) foreach (var old in Directory.GetDirectories(drillRoot, $"*{StateName}-g*")) if (!old.Contains($"{StateName}-g{st.Generation}-")) Directory.Delete(old, true);
                    for (int i = 0; i < seeds.Count; i++)
                    {
                        var vr = new Random(19000 + st.Generation * 31 + i);
                        double total = 1.25 + 0.25 * vr.NextDouble();
                        var kinds = new Dictionary<string, double>();
                        drillContents[i] = Games.Variant(content, Path.Combine(root, $"{StateName}-g{st.Generation}", $"d{i}"), nights, total, k => kinds.TryGetValue(k, out double x) ? x : kinds[k] = 0.9 + 0.2 * vr.NextDouble());
                    }
                }
                var plans = cands.Select(w => new Policy(w).Into(basePlan)).ToList();
                // --hero three: every chooser plays each seed three ways (Games.Kinds) and its reward is their weighted mean
                bool three = a.GetValueOrDefault("hero", "") == "three";
                int kindsN = three ? Games.Kinds.Length : 1;
                var jobs = new List<(int ci, ulong s, int kd)>(); var outs = new List<Tournament.GameResult>();
                var dusks = new List<Recorder>();   // towers ready at each dusk, for the reward
                var kindTicks = new long[kindsN];   // --profile yes: thread time per kind of game
                var errors = new List<string>();   // games that threw this round: reported, left out, never counted
                var reward = new double[cands.Count]; var held = new double[cands.Count];
                double weights = three ? Games.Kinds.Sum(kd => kd.Weight) : 1;
                // one batch of games: these copies on these seeds, in every kind; each game's reward goes into `into`, divided by `per`
                void PlayBatch(List<int> who, List<ulong> onSeeds, double[] into, double[] heldInto, double per)
                {
                    var bj = who.SelectMany(ci => onSeeds.SelectMany(sd => Enumerable.Range(0, kindsN).Select(kd => (ci, s: sd, kd)))).ToList();
                    var bo = new Tournament.GameResult[bj.Count]; var bd = new Recorder[bj.Count];
                    Parallel.For(0, bj.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, k =>
                    {
                        long t0 = Policy.Profile ? Stopwatch.GetTimestamp() : 0;
                        bo[k] = Games.PlayCaught((three && Games.Kinds[bj[k].kd].Drill ? drillContents : contents)[seeds.IndexOf(bj[k].s)], plans[bj[k].ci], bj[k].s, nights, bd[k] = new Recorder { Light = true },
                            three ? Games.Kinds[bj[k].kd].Hero : HeroOf(a, seeds.IndexOf(bj[k].s)), three && Games.Kinds[bj[k].kd].Drill);
                        if (Policy.Profile) System.Threading.Interlocked.Add(ref kindTicks[bj[k].kd], Stopwatch.GetTimestamp() - t0);
                    });
                    // a game that threw is left out of its copy's average (the rest is scaled up to stand for it); a copy with nothing left is cut
                    var missing = new double[cands.Count]; var missingHeld = new double[cands.Count];
                    for (int k = 0; k < bj.Count; k++)
                    {
                        double wgt = three ? Games.Kinds[bj[k].kd].Weight / weights : 1;
                        if (!Games.Ok(bo[k])) { missing[bj[k].ci] += wgt / onSeeds.Count; if (bj[k].kd == 0) missingHeld[bj[k].ci] += 1.0 / onSeeds.Count; continue; }
                        into[bj[k].ci] += wgt * (three && Games.Kinds[bj[k].kd].Drill ? Games.DrillReward(bo[k], bd[k]) : Games.Reward(bo[k], bd[k])) / per;
                        if (bj[k].kd == 0) heldInto[bj[k].ci] += Games.Held(bo[k]) / per;   // nights held: the base alone
                    }
                    foreach (int ci in who.Where(c => missing[c] > 0 || missingHeld[c] > 0))
                    {
                        // missing[ci] is the share of this copy's weighted games in the batch that threw
                        into[ci] = Rescale(into[ci], missing[ci]);
                        heldInto[ci] = Rescale(heldInto[ci], missingHeld[ci]);
                    }
                    // error games are kept out of the lists the round's lines read (lengths, nights, the dump)
                    for (int k = 0; k < bj.Count; k++) if (Games.Ok(bo[k])) { jobs.Add(bj[k]); outs.Add(bo[k]); dusks.Add(bd[k]); } else errors.Add(bo[k].Error);
                }
                // --race yes (23 Nov, design's yes, for speed): every copy plays the round's first seed, then only the better half plays the
                // other seeds, and the top quarter is taken from those. The copies not nudged (the best so far, the centre) always play every
                // seed. A mirrored pair is judged by what each of its two played (a pair may be split). Without it: every copy on every seed.
                var ranked = Enumerable.Range(0, cands.Count).ToList();
                bool race = a.GetValueOrDefault("race", "no") == "yes" && seedsPer > 1;
                List<int> firstOrder = null;
                if (!race) PlayBatch(ranked, seeds, reward, held, seedsPer);
                else
                {
                    var first = new double[cands.Count]; var firstHeld = new double[cands.Count]; var rest = new double[cands.Count]; var restHeld = new double[cands.Count];
                    PlayBatch(ranked, seeds.Take(1).ToList(), first, firstHeld, 1);
                    firstOrder = ranked.OrderByDescending(i => first[i]).ToList();
                    var keep = new HashSet<int>(firstOrder.Take(cands.Count / 2));
                    for (int i = 0; i < (st.BestW != null ? 2 : 1); i++) keep.Add(i);   // the copies not nudged
                    ranked = ranked.Where(keep.Contains).ToList();
                    PlayBatch(ranked, seeds.Skip(1).ToList(), rest, restHeld, 1);
                    for (int i = 0; i < cands.Count; i++)
                    {
                        reward[i] = keep.Contains(i) ? (first[i] + rest[i]) / seedsPer : double.NegativeInfinity;   // a copy cut after the first seed is never taken
                        held[i] = keep.Contains(i) ? (firstHeld[i] + restHeld[i]) / seedsPer : firstHeld[i];
                    }
                }
                // --dump yes: every game of the round (chooser, seed, game hash, length, reward), to find what differs between two runs of one recipe
                if (a.GetValueOrDefault("dump", "no") == "yes")
                    File.WriteAllLines(Path.Combine(Program.Here(), "out", $"games-{StateName}-gen{st.Generation + 1}.txt"),
                        Enumerable.Range(0, jobs.Count).Select(k => $"{jobs[k].ci} {jobs[k].s} {jobs[k].kd} {outs[k].SimHash:x16} {outs[k].Ticks} {Games.Reward(outs[k], dusks[k]):0.000} fight {dusks[k].FightSeconds(1):0.00} pile {outs[k].Nights.FirstOrDefault()?.PileAdded}"));
                var order = ranked.OrderByDescending(i => reward[i]).ToList();
                var top = order.Take(elite).ToList();
                // cut-line cases: copies of the final top quarter that were ranked 20 to 28 on the first seed alone (does one seed's luck decide too much?)
                int cutLine = firstOrder == null ? -1 : top.Count(t => { int r1 = firstOrder.IndexOf(t) + 1; return r1 >= 20 && r1 <= 28; });
                double meanReward = ranked.Average(i => reward[i]), meanHeld = ranked.Average(i => held[i]);
                for (int i = 0; i < st.Mean.Length; i++)
                {
                    double m = top.Average(t => cands[t][i]);
                    double v = top.Average(t => (cands[t][i] - m) * (cands[t][i] - m));
                    st.Mean[i] = move * m + (1 - move) * st.Mean[i];
                    st.Spread[i] = Math.Max(floor[i], move * Math.Sqrt(v) + (1 - move) * st.Spread[i]);   // a floor so it keeps trying: the first chunk shrank to one chooser in 6 generations
                }
                // the best so far is kept only while it stays best on new seeds (no luck kept): it played this round's seeds as copy 0, so it
                // is compared with the others on the SAME seeds (BestOfRound), never with its own score of the round before on other seeds
                { int keep = BestOfRound(reward); st.Best = reward[keep]; st.BestW = cands[keep]; }
                st.Generation++;
                st.History.Add(new JObject { ["gen"] = st.Generation, ["top"] = Math.Round(reward[order[0]], 1), ["mean"] = Math.Round(meanReward, 1), ["topHeld"] = held[order[0]], ["meanHeld"] = Math.Round(meanHeld, 2), ["bestHeld"] = held[0] });
                if (race) { var h = (JObject)st.History.Last; h["raced"] = ranked.Count; h["cutLine"] = cutLine; }
                lastGen = watch.Elapsed.TotalSeconds - genStart;
                st.Games += jobs.Count; st.Seconds += lastGen;
                if (Policy.Profile)
                {
                    double all = lastGen * Games.Threads, net = Policy.NetTicks / (double)Stopwatch.Frequency, read = Policy.ReadTicks / (double)Stopwatch.Frequency;
                    Console.WriteLine($"{Program.Stamp()} where the round's time went (thread seconds, {Games.Threads} threads): the network's arithmetic {net:0.0} s ({100 * net / all:0.0}%), reading the situation and the bots' facts {read:0.0} s ({100 * read / all:0.0}%), playing the games (rules and bot scripts) and the rest {all - net - read:0.0} s ({100 * (all - net - read) / all:0.0}%)");
                    if (three) Console.WriteLine($"{Program.Stamp()} where the round's time went by kind of game (thread seconds): " + string.Join(", ", Enumerable.Range(0, kindsN).Select(kd => $"{Games.Kinds[kd].Name} {kindTicks[kd] / (double)Stopwatch.Frequency:0.0} s ({100.0 * kindTicks[kd] / Math.Max(1, kindTicks.Sum()):0.0}%)")));
                    Policy.NetTicks = 0; Policy.ReadTicks = 0;
                }
                st.Save();
                if (errors.Count > 0) Console.WriteLine($"{Program.Stamp()} error in {errors.Count} of {outs.Count + errors.Count} games (left out of the averages, never counted as a night lost or held), the first: {errors[0]}");
                Console.WriteLine($"{Program.Stamp()} generation {st.Generation}: best {reward[order[0]]:0.0} (held {held[order[0]]:0.00} nights a game), mean {meanReward:0.0} (held {meanHeld:0.00}){(race ? $", raced: {ranked.Count} of {cands.Count} copies played every seed, {cutLine} of the top {top.Count} were cut-line cases (ranked 20 to 28 on the first seed)" : "")}; falls on night {outs.Min(o => o.LostNight > 0 ? o.LostNight : 99)} to {outs.Max(o => o.LostNight > 0 ? o.LostNight : 99)}, {outs.Select(o => o.Ticks).Distinct().Count()} different lengths; {jobs.Count} games in {lastGen:0} s");
            }
            Console.WriteLine($"{Program.Stamp()} chunk ends at generation {st.Generation}");
            return 0;
        }

        /// <summary>
        /// --hero mix: the training seeds of a round alternate "extra" (the towers alone must hold) and "fight" (the hero fights, the chooser
        /// ranks his choices), so one brain learns a base that holds by itself and a hero that helps. --hero fight or extra: all the same.
        /// </summary>
        public static string HeroOf(Dictionary<string, string> a, int seedIndex)
        {
            string h = a.GetValueOrDefault("hero", null);
            return h == "mix" ? (seedIndex % 2 == 0 ? "extra" : "fight") : h;
        }

        /// <summary>
        /// Which copy of a round is kept as the best so far: the one with the highest reward on this round's seeds; on a tie the lowest
        /// number, so the best so far (copy 0) stays. (Until 23 Nov the top copy had to beat the best's score of the round BEFORE, on other
        /// seeds: a copy that beat the best on the same seeds was refused when the new seeds were harder, and after a change of the
        /// reward's numbers the old version's score counted once. Found by a Codex review of the method.)
        /// </summary>
        public static int BestOfRound(double[] reward)
        {
            int best = 0;
            for (int i = 1; i < reward.Length; i++) if (reward[i] > reward[best]) best = i;
            return best;
        }

        /// <summary>
        /// The nudged copies of a round, drawn in mirrored pairs (centre + n, centre - n; 23 Nov, from the same review): each pair tries a
        /// step and its opposite, so a round's luck in the draws cancels out of the new centre. An odd count ends on one single copy.
        /// </summary>
        public static List<double[]> Nudged(double[] mean, double[] spread, Random rnd, int count)
        {
            var list = new List<double[]>();
            while (list.Count < count)
            {
                var plus = new double[mean.Length]; var minus = new double[mean.Length];
                for (int i = 0; i < mean.Length; i++) { double n = spread[i] * Gauss(rnd); plus[i] = mean[i] + n; minus[i] = mean[i] - n; }
                list.Add(plus); if (list.Count < count) list.Add(minus);
            }
            return list;
        }

        public static (int after, double share)[] FloorSteps(string file) =>
            ((JArray)JObject.Parse(File.ReadAllText(Path.Combine(Program.Here(), file)))["steps"]).Select(x => ((int)x["afterRounds"], (double)x["share"])).OrderBy(x => x.Item1).ToArray();

        /// <summary>The floor's share of the starting nudge, so many rounds into the stage: the last step reached.</summary>
        public static double FloorShare((int after, double share)[] steps, int roundsIn)
        {
            double share = steps[0].share;
            foreach (var x in steps) if (roundsIn >= x.after) share = x.share;
            return share;
        }

        /// <summary>floor-reset --state S --choice need:income: one choice's script or fact changed, so the floor of its weights goes back to the first step from this round on.</summary>
        public static int FloorReset(Dictionary<string, string> a)
        {
            var st = State.Load(Games.BasePlan()); string choice = a["choice"];
            int n = Policy.Names.Count(x => x.Split('|')[0] == choice);
            if (n == 0) { Console.WriteLine($"floor-reset: no weight belongs to a choice named {choice}: nothing done"); return 2; }
            st.FloorFromByChoice[choice] = st.Generation; st.Save();
            Console.WriteLine($"floor-reset: the floor of the {n} weights of {choice} goes back to the first step from round {st.Generation}");
            return 0;
        }

        /// <summary>
        /// An average with a share of its games missing (they threw): what is there is scaled up to stand for the whole; with nothing left
        /// the copy cannot be judged and is cut (minus infinity), never given a zero.
        /// </summary>
        public static double Rescale(double sum, double missingShare) => missingShare <= 0 ? sum : missingShare >= 1 - 1e-9 ? double.NegativeInfinity : sum / (1 - missingShare);

        /// <summary>learn-test: the small checks of the two functions above (no game played). Exit 0 when all pass.</summary>
        public static int SelfTest()
        {
            int bad = 0;
            void Check(bool ok, string what) { Console.WriteLine((ok ? "passes: " : "FAILS: ") + what); if (!ok) bad++; }
            Check(BestOfRound(new[] { 100.0, 90, 120 }) == 2, "a copy that beats the best so far on the same seeds is kept, though under the best's 500 of the round before");
            Check(BestOfRound(new[] { 100.0, 90, 80 }) == 0, "the best so far stays when no copy beats it on the same seeds");
            Check(BestOfRound(new[] { 100.0, 100, 100 }) == 0, "on a tie the best so far stays");
            double[] m = { 1, -2, 0.5 }, sp = { 0.3, 0.1, 0.2 };
            var n = Nudged(m, sp, new Random(1), 46);
            Check(n.Count == 46, "46 nudged copies asked, 46 drawn");
            Check(Enumerable.Range(0, 23).All(k => Enumerable.Range(0, 3).All(i => Math.Abs(n[2 * k][i] + n[2 * k + 1][i] - 2 * m[i]) < 1e-12)), "each pair is the centre plus a step and the centre minus the same step");
            Check(Enumerable.Range(0, 23).Any(k => Math.Abs(n[2 * k][0] - m[0]) > 1e-6), "the steps are not zero");
            Check(Nudged(m, sp, new Random(1), 47).Count == 47, "an odd count ends on one single copy");
            var fs = new[] { (0, 0.3333), (10, 0.1667), (30, 0.0833) };
            Check(FloorShare(fs, 0) == 0.3333 && FloorShare(fs, 9) == 0.3333 && FloorShare(fs, 10) == 0.1667 && FloorShare(fs, 29) == 0.1667 && FloorShare(fs, 30) == 0.0833 && FloorShare(fs, 500) == 0.0833, "the floor falls a step at round 10 and at round 30 of a stage, never between");
            Check(FloorShare(fs, -5) == 0.3333, "a stage not begun yet has the first step");
            // a game that throws: reported, left out, never a loss
            Check(Math.Abs(Rescale(100.0 * 2 / 3, 1.0 / 3) - 100) < 1e-9, "one of a copy's three games threw: its average is the average of the two that played (100 and 100 give 100, not 67)");
            Check(double.IsNegativeInfinity(Rescale(0, 1)), "a copy whose games all threw cannot be judged and is cut, not given a zero");
            Check(Rescale(55.5, 0) == 55.5, "with no game thrown the average is untouched");
            var three3 = new[] { new Tournament.GameResult { LostNight = 0, LastNight = 6 }, new Tournament.GameResult { Error = "thrown" }, new Tournament.GameResult { LostNight = 6, LastNight = 6 } };
            Check(Games.HeldCount(three3, 6) == (1, 2), "of three games, one held night 6, one threw, one fell on it: night 6 reads held in 1 of 2, the thrown game is neither held nor lost");
            Check(!Games.Ok(three3[1]) && Games.Ok(three3[0]), "a thrown game is told apart by its error");
            Games.ThrowSeed = 777; var caught = Games.PlayCaught(null, null, 777, 1); Games.ThrowSeed = 0;
            Check(caught.Error != null && caught.Error.Contains("thrown on purpose"), "a game that throws comes back as an error game with the message, the program goes on");
            return bad == 0 ? 0 : 1;
        }

        static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
    }
}
