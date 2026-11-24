using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// What the learner looks at, the moment a need is scored: the situation as a player reads it from the screen. A few parts read here
    /// from the game (the night, the pile, the fire, what comes), then every fact the bots measure (PlanBot.FactNames: supply against use
    /// per material now and once what is ordered stands, the supply lines, towers ready and fighting against what tonight asks, how far
    /// each need is met, what acted today). Plain numbers, no "met or not" flag: the weights learn how much gap to accept (his words,
    /// 23 Nov). Each is brought to about 0 to 1 so one weight means the same on each. A new fact from the bots arrives by itself.
    /// </summary>
    public static class Situation
    {
        static readonly (string Name, string What)[] Own =
        {
            ("always", "a constant: the need's own leaning, whatever the situation"),
            ("night", "the day number, 1 to 10 as 0.1 to 1"),
            ("fire", "the fire's life, 1 when whole"),
            ("hurt", "buildings under 60 percent of their life, 5 as 1"),
            ("tank", "a tank (a monster only a ballista beats) comes by the next night"),
            ("runners", "a crowd of fast small monsters comes tonight"),
            ("burners", "monsters that burn wood come from tomorrow on"),
            ("boss", "a boss comes on the next night"),
            ("crowd", "monsters coming tonight, all kinds together, 50 as 1 (so more can be built when more comes)"),
            ("to night", "time until the night starts, the dusk included (towers may go up through dusk, his call of 23 Nov): 10 minutes as 1, 0 at night"),
        };
        const int Fire = 2, Hurt = 3, Tank = 4, Runners = 5, Burners = 6, Boss = 7, Crowd = 8, Nightfall = 9;
        /// <summary>
        /// One part per item of the content's item rows, "pile:&lt;item&gt;": how much of it is in the pile (0 to about 1000, on a log scale),
        /// zeros included, so iron, blocks or a new arrow kind is seen from the start and a new item arrives by itself (his "why is iron
        /// not among the inputs, even if it's 0", 23 Nov). They sit after the parts above, before the bots' facts.
        /// </summary>
        static string[] items = new string[0];
        static int Wood = -1;

        public static (string Name, string What)[] Parts { get; private set; } = Own;
        public static int Size => Parts.Length;
        /// <summary>The parts of this content and stage: the ones read here, then the bots' facts as that bot lists them (each squashed: x over 1 plus x, so 1 reads 0.5, 9 reads 0.9).</summary>
        public static void Use(PlanBot probe)
        {
            var t = probe.Game.Content.Tables;
            items = Enumerable.Range(0, t.Items.Count).Select(i => t.Items[i]).ToArray();
            Parts = Own.Concat(items.Select(n => ("pile:" + n, $"{n.Replace('_', ' ')} in the pile (0 to about 1000, on a log scale)")))
                       .Concat(probe.Facts().Select(f => (f.Name, f.What + " (x over 1 plus x)"))).ToArray();
            index = Parts.Select((p, i) => (p.Name, i)).ToDictionary(x => x.Name, x => x.i);
            Wood = Index("pile:wood");
        }

        /// <summary>The situation now. Pure: the same game at the same tick gives the same numbers.</summary>
        public static double[] Read(PlanBot bot)
        {
            var sim = bot.Game; var st = sim.State;
            double Log(string item) { int i = st.ItemIndex(item); return i < 0 ? 0 : Math.Log(1 + Math.Max(0, st.PileByItem[i])) / Math.Log(1001); }
            int hurt = 0;
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var b = st.Buildings.Items[s];
                if (b.Wrecked || (b.MaxHp > 0 && b.Hp / b.MaxHp < SenseRules.RepairBelow)) hurt++;
            }
            int day = st.Clock.Day;
            var f = new double[Size];
            f[0] = 1.0;
            f[1] = Math.Min(1.0, day / 10.0);
            for (int i = 0; i < items.Length; i++) f[Own.Length + i] = Log(items[i]);
            f[Fire] = st.Hearthfire.MaxHp > 0 ? Math.Max(0, st.Hearthfire.Hp) / st.Hearthfire.MaxHp : 1;
            f[Hurt] = Math.Min(1.0, hurt / 5.0);
            f[Tank] = SenseRules.TankBy(sim, day + 1) ? 1 : 0;
            f[Runners] = SenseRules.RunnerNight(sim, day) ? 1 : 0;
            f[Burners] = day >= SenseRules.BurnNight(sim) - 1 ? 1 : 0;
            f[Boss] = st.NextNight.Any(g => g.Boss && g.Count > 0) ? 1 : 0;
            f[Crowd] = Math.Min(1.0, st.NextNight.Sum(g => g.Count) / 50.0);
            var clock = st.Clock;
            double toNight = clock.Phase == Phase.Night ? 0 : clock.SecondsLeftInPhase + (clock.Phase == Phase.Day ? sim.Content.Calendar.DuskSeconds : 0);
            f[Nightfall] = Math.Min(1.0, toNight / 600.0);
            var facts = bot.Facts();
            int factsAt = Own.Length + items.Length;
            if (facts.Count != Size - factsAt) throw new InvalidOperationException($"the bot gave {facts.Count} facts, its FactNames list has {Size - factsAt}");
            for (int i = 0; i < facts.Count; i++) { double x = facts[i].Value; f[factsAt + i] = x / (1 + Math.Abs(x)); }
            return f;
        }

        /// <summary>Where a part sits, by its name (-1 when this content has none), and a bots' fact back from its squashed form.</summary>
        public static int Index(string name) => index.TryGetValue(name, out int i) ? i : -1;
        static Dictionary<string, int> index = new Dictionary<string, int>();
        public static double Raw(double squashed) => squashed >= 1 ? 99 : squashed / (1 - squashed);

        /// <summary>The situation in a few words, for the advice table: which buckets this moment falls in.</summary>
        public static IEnumerable<string> Tags(int day, double[] f)
        {
            yield return day <= 3 ? "nights 1 to 3" : day <= 6 ? "nights 4 to 6" : "nights 7 and on";
            if (f[Tank] > 0) yield return "a tank comes";
            if (f[Runners] > 0) yield return "runners come";
            if (f[Burners] > 0) yield return "wood burners come";
            if (f[Boss] > 0) yield return "a boss comes";
            if (f[Fire] < 0.7) yield return "fire hurt";
            if (f[Hurt] >= 0.4) yield return "base hurt";
            if (Wood >= 0 && f[Wood] >= Math.Log(301) / Math.Log(1001)) yield return "wood 300+";
            else if (Wood >= 0 && f[Wood] < Math.Log(101) / Math.Log(1001)) yield return "wood under 100";
        }
    }

    /// <summary>
    /// The chooser, his decide loop (docs/DESIGN.md, 23 Nov): it only ranks the needs the bots list (PlanBot.NeedsOf: towers for the coming
    /// night, their supply, walls, income, repair, rebuild, grow, upgrade); where and how each is answered is the bots' scripts, and belts,
    /// overflow and aim run always, outside these scores. A need's score is a direct part (one weight per part of the situation, the
    /// readable advice) plus a hidden part: Hidden units, each a tanh of the situation (which holds how far each need is met and what
    /// acted today, so it can learn "this one with that one" and "this one after that one"), each unit then weighing on every need. The
    /// bot acts on the highest score above zero first, and on the next when the best cannot act yet.
    /// Layout of W: direct (need x part), hidden in (unit x part), hidden out (need x unit).
    /// </summary>
    public sealed class Policy
    {
        /// <summary>The needs it ranks, from the bots' list for this content, the held ones left out. (Named Concepts since the first version.)</summary>
        public static string[] Concepts { get; private set; } = new string[0];
        public static void Use(PlanBot probe)
        {
            names = null;
            Situation.Use(probe);
            // the needs it ranks: what to build and mend (NeedsOf), and what the hero does each second of the night (HeroNeedList: stand,
            // guard the fire, step back, carry, sword or bow; his "I hope it came from the brain", 23 Nov), asked only when the hero fights
            Concepts = PlanBot.NeedsOf(probe.Game.Content.Tables, null).Select(c => c.Name).Concat(PlanBot.HeroNeedList.Select(h => h.Name))
                // what each tower kind shoots first (24 Nov, his order on tower focus; the fight session's aim choices, 985d0a3c): one choice per
                // kind and focus word, each masked to its own kind's facts (masks.json)
                // they open with a stage (stages.json: "aimChoices": true), so they join training at a pin of their own (design, 24 Nov)
                .Concat((bool?)Games.Stages["stages"][Games.Stage]["aimChoices"] == true ? PlanBot.AimChoices(probe.Game.Content.Tables).Select(h => h.Name) : Enumerable.Empty<string>()).Where(n => !Held.ContainsKey(n)).ToArray();
            open = null;
        }

        /// <summary>
        /// Needs held off while a fault found in their script waits for its test and fix by feed-the-towers-bots (his rule of 23 Nov: hold
        /// training on a fault's concept, train the rest). tools/concept-learner/held.json: name to the fault, emptied as fixes land.
        /// </summary>
        public static readonly Dictionary<string, string> Held = File.Exists(Path.Combine(Program.Here(), "held.json"))
            ? JObject.Parse(File.ReadAllText(Path.Combine(Program.Here(), "held.json"))).Properties().ToDictionary(p => p.Name, p => (string)p.Value)
            : new Dictionary<string, string>();

        /// <summary>
        /// --camp-cap N, a trial only (his "maybe the number of lumber jack should be capped based on the level of the main building", 23 Nov;
        /// no rule exists yet): at N camps and mines standing or rising, the needs that add one (income, supply) are refused. 0: no cap.
        /// </summary>
        public static int CampCap;
        public static int Extractors(Sim sim)
        {
            var st = sim.State; int n = 0;
            for (int s = 0; s < st.Buildings.High; s++)
                if (st.Buildings.IsAlive(s) && !st.Buildings.Items[s].Wrecked && st.BuildingKindOf(st.Buildings.Items[s]).Role == BuildingRole.Extractor) n++;
            return n;
        }

        /// <summary>Hidden units: 12 by default; --hidden N for a run that measures another size (the names of the weights follow it).</summary>
        /// <summary>--profile yes: time spent in the network's own arithmetic and in reading the situation (the bots' facts), summed over all threads, to say where a round's time goes.</summary>
        public static bool Profile; public static long NetTicks, ReadTicks;
        public static int Hidden = 12;
        /// <summary>A second hidden layer after the first (--hidden 24,12): 0 for none. The last layer's units weigh on the needs.</summary>
        public static int Hidden2 = 0;
        /// <summary>A third hidden layer after the second (--hidden 24,24,24): 0 for none. --hidden 0 is no hidden layer at all: the needs read the situation directly and nothing else.</summary>
        public static int Hidden3 = 0;
        /// <summary>The network's shape in words, for a curve's recipe.</summary>
        public static string Shape => Hidden == 0 ? "no hidden layer" : Hidden3 > 0 ? $"{Hidden} then {Hidden2} then {Hidden3}" : Hidden2 > 0 ? $"{Hidden} then {Hidden2}" : Hidden.ToString();
        /// <summary>--masks file: another masks file than masks.json (the "reduced inputs" shape of the comparison).</summary>
        public static string MasksFile = "masks.json";
        static int Last => Hidden3 > 0 ? Hidden3 : Hidden2 > 0 ? Hidden2 : Hidden;
        static int S => Situation.Size;
        static int C => Concepts.Length;
        static int InAt => C * S;
        static int MidAt => InAt + Hidden * S;
        static int Mid2At => MidAt + Hidden2 * Hidden;
        /// <summary>Is this weight part of the hidden layers (into a unit, between layers, or out of the last one)? The direct weights come first.</summary>
        public static bool IsHidden(int i) => i >= InAt;
        static int OutAt => Mid2At + Hidden3 * Hidden2;
        static string[] names;
        /// <summary>The name of every weight, the only key the state file uses: a new need or part starts fresh, the rest keep what they learnt.</summary>
        public static string[] Names => names ??= BuildNames();
        static string[] BuildNames()
        {
            var cs = Concepts; var l = new List<string>();
            foreach (var c in cs) foreach (var part in Situation.Parts) l.Add($"{c}|{part.Name}");
            for (int h = 0; h < Hidden; h++) foreach (var part in Situation.Parts) l.Add($"h{h}<{part.Name}");
            for (int g = 0; g < Hidden2; g++) for (int h = 0; h < Hidden; h++) l.Add($"g{g}<h{h}");
            for (int k = 0; k < Hidden3; k++) for (int g = 0; g < Hidden2; g++) l.Add($"k{k}<g{g}");
            string last = Hidden3 > 0 ? "k" : Hidden2 > 0 ? "g" : "h";
            foreach (var c in cs) for (int h = 0; h < Last; h++) l.Add($"{c}|{last}{h}");
            return l.ToArray();
        }
        public static int Size => Names.Length;
        static bool[] open;
        /// <summary>
        /// Per weight: may it be searched? (masks.json, 24 Nov.) A choice under a mask reads only the inputs the mask names, and the hidden
        /// units only when the mask says so; every other weight of it is closed: zero, never nudged. With no mask every weight is open.
        /// </summary>
        public static bool[] Open => open ??= BuildOpen();
        static bool[] BuildOpen()
        {
            var o = Enumerable.Repeat(true, Size).ToArray();
            string file = Path.Combine(Program.Here(), MasksFile);
            if (!File.Exists(file) || !(JObject.Parse(File.ReadAllText(file))["masks"] is JArray masks)) return o;
            var cs = Concepts;
            for (int c = 0; c < cs.Length; c++)
            {
                var m = masks.FirstOrDefault(x => cs[c].StartsWith((string)x["choicesStartingWith"], StringComparison.Ordinal));
                if (m == null) continue;
                var seg = cs[c].Split(':');
                var starts = ((JArray)m["inputsStartingWith"]).Select(x => ((string)x).Replace("{2}", seg.Length > 1 ? seg[1] : "")).ToList();
                for (int i = 0; i < S; i++) o[c * S + i] = starts.Any(pre => Situation.Parts[i].Name.StartsWith(pre, StringComparison.Ordinal));
                if ((bool?)m["hidden"] == false) for (int h = 0; h < Last; h++) o[OutAt + c * Last + h] = false;
            }
            // inputs kept for some choices only ("reserved"): closed for every other choice and for the hidden units, so a block of facts
            // made for a few choices (a tower kind's aim facts) does not add a weight to every other choice
            if (JObject.Parse(File.ReadAllText(file))["reserved"] is JArray reserved)
                foreach (var r in reserved)
                {
                    string pre = (string)r["inputsStartingWith"];
                    // one start or a list of starts; "hiddenReads": true leaves the block open to the hidden units
                    var only = r["onlyForChoicesStartingWith"] is JArray oa ? oa.Select(x => (string)x).ToList() : new List<string> { (string)r["onlyForChoicesStartingWith"] };
                    bool hiddenReads = (bool?)r["hiddenReads"] == true;
                    for (int i = 0; i < S; i++)
                    {
                        if (!Situation.Parts[i].Name.StartsWith(pre, StringComparison.Ordinal)) continue;
                        for (int c = 0; c < cs.Length; c++) if (!only.Any(st => cs[c].StartsWith(st, StringComparison.Ordinal))) o[c * S + i] = false;
                        if (!hiddenReads) for (int h = 0; h < Hidden; h++) o[InAt + h * S + i] = false;
                    }
                }
            return o;
        }
        public readonly double[] W;
        public Policy(double[] w) { W = w; }

        /// <summary>The last hidden layer's units now, from the situation (through the first layer when there are two).</summary>
        public double[] Units(double[] f)
        {
            var u = new double[Hidden];
            for (int h = 0; h < Hidden; h++)
            {
                int o = InAt + h * S; double x = 0;
                for (int i = 0; i < f.Length; i++) x += W[o + i] * f[i];
                u[h] = Math.Tanh(x);
            }
            if (Hidden2 == 0) return u;
            var v = new double[Hidden2];
            for (int g = 0; g < Hidden2; g++)
            {
                int o = MidAt + g * Hidden; double x = 0;
                for (int h = 0; h < Hidden; h++) x += W[o + h] * u[h];
                v[g] = Math.Tanh(x);
            }
            if (Hidden3 == 0) return v;
            var t = new double[Hidden3];
            for (int k = 0; k < Hidden3; k++)
            {
                int o = Mid2At + k * Hidden2; double x = 0;
                for (int g = 0; g < Hidden2; g++) x += W[o + g] * v[g];
                t[k] = Math.Tanh(x);
            }
            return t;
        }
        public double Direct(int concept, double[] f)
        {
            double s = 0; int o = concept * S;
            for (int i = 0; i < f.Length; i++) s += W[o + i] * f[i];
            return s;
        }
        public double HiddenPart(int concept, double[] units)
        {
            double s = 0; int o = OutAt + concept * Last;
            for (int h = 0; h < Last; h++) s += W[o + h] * units[h];
            return s;
        }

        /// <summary>
        /// The starting point, set once (23 Nov): every need leans lightly on, then the few plain leanings written in base.json ("leanings":
        /// need, part, weight, and one line of why), so it begins from sense instead of zero; training then moves them freely, and no weight
        /// is edited by hand after training starts. The hidden layer starts at zero.
        /// </summary>
        public static double[] Start(PlanBot.Plan from)
        {
            var w = new double[Size];
            for (int c = 0; c < C; c++) w[c * S] = 0.2;
            if (JObject.Parse(File.ReadAllText(Games.Base))["leanings"] is JArray leanings)
                foreach (var l in leanings)
                {
                    int c = Array.IndexOf(Concepts, (string)l["need"]), i = Situation.Index((string)l["part"]);
                    if (c < 0 && Held.ContainsKey((string)l["need"])) continue;
                    if ((c < 0 || i < 0) && (bool?)l["whenItExists"] == true) continue;   // a lean written ahead of a need or fact another session is still landing
                    if (c < 0 || i < 0) throw new InvalidOperationException($"base.json leaning: no need \"{l["need"]}\" or no part \"{l["part"]}\"");
                    w[c * S + i] = (double)l["weight"];
                }
            var op = Open;
            for (int i = 0; i < w.Length; i++) if (!op[i]) w[i] = 0;
            return w;
        }

        /// <summary>How wide the search starts per weight: the direct part 0.5, into a hidden unit 0.3, out of one 0.15. The floor of the search is a third of it.</summary>
        public static double[] StartSpread()
        {
            var w = new double[Size];
            var op = Open;
            for (int i = 0; i < w.Length; i++) w[i] = !op[i] ? 0 : i < InAt ? 0.5 : i < OutAt ? 0.3 : 0.15;
            return w;
        }

        public JObject Json()
        {
            var o = new JObject(); var n = Names;
            for (int i = 0; i < n.Length; i++) o[n[i]] = Math.Round(W[i], 4);
            return o;
        }

        /// <summary>
        /// Reads weights by name: one not in the file starts at the given default. So a new need, a need back from held.json (it is not
        /// written while held) and a new part of the situation start fresh, mean and spread both: old weights would mean nothing for them.
        /// </summary>
        public static double[] Read(JObject j, double[] defaults)
        {
            var w = (double[])defaults.Clone(); var n = Names;
            for (int i = 0; i < n.Length; i++)
            {
                if (j[n[i]] is JToken v) { w[i] = (double)v; continue; }
                // the three pile parts typed by hand until 23 Nov keep what they learnt under their new names
                string was = n[i].EndsWith("pile:wood") ? n[i].Replace("pile:wood", "wood") : n[i].EndsWith("pile:plank") ? n[i].Replace("pile:plank", "planks") : n[i].EndsWith("pile:stone") ? n[i].Replace("pile:stone", "stone") : null;
                if (was != null && j[was] is JToken old) w[i] = (double)old;
                // need:towers became need:damage (23 Nov, "add damage where tonight's gap is biggest"): the weights learnt under the old names carry over
                string before = n[i].Replace("need:damage", "need:towers").Replace("spots:damage", "spots:towers");
                if (before != n[i] && j[before] is JToken kept) w[i] = (double)kept;
            }
            return w;
        }

        /// <summary>
        /// The plan bot's Scorer for this policy. The situation is read once per game tick; the score per need is kept for that tick, so the
        /// many asks inside one round agree. A need not in the list (held) scores under zero: never.
        /// </summary>
        public PlanBot.Plan Into(PlanBot.Plan plan)
        {
            var p = plan.Copy();
            p.Off.Clear();
            p.Chooser = (sim, concept) => { Recorder.Current?.Watch(sim); return true; };   // asked every step: only a watch on the fight's clock, every always-on concept stays on
            var index = Concepts.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i);
            p.Scorer = (bot, need) =>
            {
                if (!index.TryGetValue(need, out int c)) return -1;
                if (CampCap > 0 && (need == "need:income" || need == "need:supply") && Extractors(bot.Game) >= CampCap) return -1;   // a trial of his "capped by the fire's level": no more camps at the cap
                var ctx = Ctx.For(bot, this);
                if (Recorder.Current != null) { Recorder.Current.Bot = bot; Recorder.Current.Watch(bot.Game); }
                int tick = bot.Game.TickCount;
                if (ctx.Asked[c] == tick) return ctx.Said[c];
                ctx.Asked[c] = tick;
                long t0 = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                double hidden = HiddenPart(c, ctx.U), s = Direct(c, ctx.F) + hidden;
                if (Profile) System.Threading.Interlocked.Add(ref NetTicks, System.Diagnostics.Stopwatch.GetTimestamp() - t0);
                ctx.Said[c] = s;
                Recorder.Current?.HeroAsk(tick, need, s);
                Recorder.Current?.NeedAsk(bot, need, s);
                Recorder.Current?.Econ(bot, ctx.F);
                Recorder.Current?.TraceAsk(bot, need, s, ctx.F);
                Recorder.Current?.Add(bot.Game.State.Clock.Day, c, s, hidden, s > 0, ctx.F);
                return s;
            };
            return p;
        }

        /// <summary>Per game (a game runs on one thread start to end): the situation and the hidden units of this tick, and each need's score.</summary>
        sealed class Ctx
        {
            [ThreadStatic] static Ctx current;
            PlanBot bot; int tick = -1;
            public double[] F, U;
            public readonly int[] Asked = Enumerable.Repeat(-1, Concepts.Length).ToArray();
            public readonly double[] Said = new double[Concepts.Length];
            public static Ctx For(PlanBot bot, Policy policy)
            {
                if (current == null || !ReferenceEquals(current.bot, bot)) current = new Ctx { bot = bot };
                var x = current;
                if (x.tick != bot.Game.TickCount)
                {
                    x.tick = bot.Game.TickCount;
                    long t0 = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    x.F = Situation.Read(bot);
                    long t1 = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    x.U = policy.Units(x.F);
                    if (Profile) { System.Threading.Interlocked.Add(ref ReadTicks, t1 - t0); System.Threading.Interlocked.Add(ref NetTicks, System.Diagnostics.Stopwatch.GetTimestamp() - t1); }
                }
                return x;
            }
        }
    }

    /// <summary>What the chooser said in the test games, kept per concept and situation bucket (only when a recorder is set on the thread).</summary>
    public sealed class Recorder
    {
        [ThreadStatic] public static Recorder Current;
        public sealed class Cell { public double Score, Hidden; public int Yes, Asks; }
        public readonly Dictionary<(int concept, string tag), Cell> Cells = new Dictionary<(int, string), Cell>();
        public readonly Dictionary<(int concept, int night), Cell> ByNight = new Dictionary<(int, int), Cell>();

        /// <summary>Light: no advice cells are kept (training games: only the bot is kept, for its per night numbers).</summary>
        public bool Light;
        /// <summary>The bot of this game (its per night numbers are read after the game: towers empty, ammo, damage dealt, walls, repair).</summary>
        public PlanBot Bot;

        /// <summary>
        /// Seconds of the nights the hero spent on each of his choices, as the chooser ranked them (the top one above zero each second he was
        /// asked; sword and bow apart from the places), and seconds with the sword in hand.
        /// </summary>
        /// <summary>
        /// His "the thing that should be ranked highest is lumberjack in the first seconds" (23 Nov): on day 1, the first ask where
        /// need:income is offered while no camp stands: every need offered at that ask with its score (null: never offered so).
        /// </summary>
        public Dictionary<string, double> IncomeFirstAsk;
        public int IncomeFirstAskSecond = -1;
        readonly Dictionary<string, double> askNow = new Dictionary<string, double>();
        int askTick = -1; bool incomeAskDone, campEarly; string firstIncomeNote;
        public void NeedAsk(PlanBot bot, string need, double score)
        {
            if (incomeAskDone || !need.StartsWith("need:")) return;
            int tick = bot.Game.TickCount;
            if (tick != askTick)
            {
                if (IncomeFirstAsk != null) { IncomeFirstAsk = new Dictionary<string, double>(askNow); incomeAskDone = true; return; }
                askTick = tick; askNow.Clear();
            }
            askNow[need] = score;
            if (need == "need:income" && firstIncomeNote == null) campEarly = bot.Game.State.Clock.Day == 1 && tick / 20 <= 15 && Policy.Extractors(bot.Game) > 0;
            if (need == "need:income" && firstIncomeNote == null) firstIncomeNote = $"its first offer was on day {bot.Game.State.Clock.Day} at second {tick / 20} with {Policy.Extractors(bot.Game)} camps standing";
            if (IncomeFirstAsk == null && need == "need:income" && bot.Game.State.Clock.Day == 1 && Policy.Extractors(bot.Game) == 0) { IncomeFirstAsk = askNow; IncomeFirstAskSecond = tick / 20; }
        }
        /// <summary>The camp first rule on this game: passes when need:income has the highest score at that ask; the line says the scores.</summary>
        public bool CampFirst(out string line)
        {
            if (IncomeFirstAsk == null) { line = "need:income was never offered on day 1 while no camp stood" + (firstIncomeNote == null ? " (never offered at all)" : $" ({firstIncomeNote})") + (campEarly ? ": a camp already stood within the first 15 seconds, built through another need, which is the rule's aim" : ""); return campEarly; }
            var ranked = IncomeFirstAsk.OrderByDescending(kv => kv.Value).ToList();
            line = $"at second {IncomeFirstAskSecond}: " + string.Join(", ", ranked.Select(kv => $"{kv.Key.Replace("need:", "")} {kv.Value:0.00}"));
            return ranked[0].Key == "need:income";
        }

        /// <summary>
        /// For "economy before defence": per game second asked, whether one more camp was still worth adding (the bots' plan:camp:net over 0),
        /// and per day the second it began and the second its night fell.
        /// </summary>
        readonly Dictionary<int, bool> campWorth = new Dictionary<int, bool>();
        readonly Dictionary<int, int> dayStart = new Dictionary<int, int>(), nightfall = new Dictionary<int, int>();
        static int campNetAt = -2;
        public void Econ(PlanBot bot, double[] f)
        {
            int sec = bot.Game.TickCount / 20; if (campWorth.ContainsKey(sec)) return;
            if (campNetAt == -2) campNetAt = Situation.Index("plan:camp:net");
            campWorth[sec] = campNetAt >= 0 && f[campNetAt] > 0;
            var clock = bot.Game.State.Clock; int day = clock.Day;
            if (clock.Phase == Phase.Night) { if (!nightfall.ContainsKey(day)) nightfall[day] = sec; }
            else if (!dayStart.ContainsKey(day)) dayStart[day] = sec;
        }
        /// <summary>Towers and walls ordered on a day in the first half of its daylight while one more camp was still worth adding.</summary>
        public int DefenceBeforeEconomy(Tournament.GameResult r, int day)
        {
            if (!dayStart.TryGetValue(day, out int from)) return 0;
            int to = nightfall.TryGetValue(day, out int nf) ? nf : from + 180, half = from + (to - from) / 2, count = 0;
            foreach (var b in Games.Built(r))
            {
                if (b.day != day || b.second > half) continue;
                if (!(b.what == "wall" || b.what.EndsWith(" tower") || b.what == "ballista")) continue;
                // the nearest second the chooser was asked at or before the order
                bool worth = false; for (int k = b.second; k >= b.second - 6; k--) if (campWorth.TryGetValue(k, out worth)) break;
                if (worth) count++;
            }
            return count;
        }

        /// <summary>The trace of one game (the trace mode only): every score the chooser gave, with the situation and where the hero stood at that tick.</summary>
        public sealed class Ask { public int Tick, Day; public bool Night; public string Need; public double Score; }
        public List<Ask> Trace;
        public readonly Dictionary<int, double[]> TraceFacts = new Dictionary<int, double[]>();
        public readonly Dictionary<int, (double x, double y)> TraceHero = new Dictionary<int, (double, double)>();
        public void TraceAsk(PlanBot bot, string need, double score, double[] f)
        {
            if (Trace == null) return;
            var st = bot.Game.State; int tick = bot.Game.TickCount;
            Trace.Add(new Ask { Tick = tick, Day = st.Clock.Day, Night = st.Clock.Phase == Phase.Night, Need = need, Score = score });
            if (!TraceFacts.ContainsKey(tick)) { TraceFacts[tick] = f; TraceHero[tick] = (st.Hero.Pos.x, st.Hero.Pos.y); }
        }

        public readonly SortedDictionary<string, int> HeroSeconds = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public int SwordSeconds;
        int heroTick = -1; string heroBest; double heroBestScore;
        public void HeroAsk(int tick, string need, double score)
        {
            if (!need.StartsWith("hero:")) return;
            if (tick != heroTick)
            {
                if (heroBest != null) HeroSeconds[heroBest] = (HeroSeconds.TryGetValue(heroBest, out int n) ? n : 0) + 1;
                heroTick = tick; heroBest = null; heroBestScore = 0;
            }
            if (need == "hero:sword" || need == "hero:bow") return;
            if (score > heroBestScore) { heroBest = need; heroBestScore = score; }
        }

        /// <summary>Per night: the tick a tower first had a target and the tick the last monster died (the fight's length, for the speed part of the reward).</summary>
        public readonly Dictionary<int, (int first, int last)> Fight = new Dictionary<int, (int, int)>();
        int watched = -1, alivePrev;
        /// <summary>Per night, at the dawn after it: planks in the pile and sawmills standing (what was made ready for the next night).</summary>
        public readonly Dictionary<int, (int planks, int sawmills)> AtDawn = new Dictionary<int, (int, int)>();
        int nightSeen;
        /// <summary>
        /// Coverage, from the bots' arithmetic (cover:tonight:have over cover:tonight:need, in damage, no tower kind named): the share of the
        /// coming night's hardest need that fed towers cover, 1 when covered or nothing comes. Read as a night starts (for that night) and at
        /// the dawn after it (for the next night).
        /// </summary>
        public readonly Dictionary<int, double> CoverAtNightfall = new Dictionary<int, double>(), CoverNextAtDawn = new Dictionary<int, double>();
        /// <summary>
        /// Per night, read as the night starts from the fight session's facts (bffbd24a): the road's wall pieces by material and whether every
        /// rift's way runs into a standing wall; and for tonight and the night after, what its fire can burn (0: no fire comes) and the
        /// shares of the road's walls and towers that do not burn. Missing (an older pin): nothing is recorded and the terms pay nothing.
        /// </summary>
        public readonly Dictionary<int, (double wood, double plank, double stone, double iron, bool closed)> RoadAtNightfall = new Dictionary<int, (double, double, double, double, bool)>();
        public readonly Dictionary<int, (double need, double stone)> FireTonightAtNightfall = new Dictionary<int, (double, double)>(), FireNextAtNightfall = new Dictionary<int, (double, double)>();
        /// <summary>The two counts asked of the fight session (names to be confirmed with its commit): the road's towers whose row has a stone step, and those of them standing in stone.</summary>
        public const string TowersThatCanBeStone = "fire:road:towers", TowersInStone = "fire:road:stone-towers";
        void ReadRoadAndFire(int day)
        {
            if (Bot == null) return;
            var f = new Dictionary<string, double>();
            foreach (var x in Bot.Facts()) if (x.Name.StartsWith("walls:road:", StringComparison.Ordinal) || x.Name.StartsWith("fire:", StringComparison.Ordinal)) f[x.Name] = x.Value;
            if (!f.ContainsKey("walls:road:closed")) return;
            double G(string k) => f.TryGetValue(k, out double v) ? v : 0;
            RoadAtNightfall[day] = (G("walls:road:wood"), G("walls:road:plank"), G("walls:road:stone"), G("walls:road:iron"), G("walls:road:closed") > 0.5);
            // the fire terms wait for the counts behind the towers share (design, 24 Nov: only towers whose row has a stone step count, and
            // walls and towers are weighed by their number): until the fight session's facts give them, nothing is recorded and nothing is paid
            if (!f.ContainsKey(TowersThatCanBeStone)) return;
            double pieces = G("walls:road:wood") + G("walls:road:plank") + G("walls:road:stone") + G("walls:road:iron"), can = G(TowersThatCanBeStone), are = G(TowersInStone);
            double Share(string when) => pieces + can <= 0 ? 0 : (G($"fire:{when}:stone-walls") * pieces + are) / (pieces + can);
            FireTonightAtNightfall[day] = (G("fire:tonight:need"), Share("tonight"));
            FireNextAtNightfall[day] = (G("fire:next:need"), Share("next"));
        }
        /// <summary>Per night: the hero's life as the night starts, as a share of full (the hero session's fact hero:hp-missing, 824d0b8a; nothing on an older pin).</summary>
        public readonly Dictionary<int, double> HeroLifeAtNightfall = new Dictionary<int, double>();
        double Cover(string when)
        {
            if (Bot == null) return -1;
            double need = -1, have = 0;
            foreach (var f in Bot.Facts()) { if (f.Name == $"cover:{when}:need") need = f.Value; else if (f.Name == $"cover:{when}:have") have = f.Value; }
            return need < 0 ? -1 : need <= 0 ? 1 : Math.Min(1.0, have / need);
        }
        /// <summary>Per night: wood in the pile when the night starts (what the day left unspent).</summary>
        public readonly Dictionary<int, int> WoodAtNightfall = new Dictionary<int, int>();
        /// <summary>Per night: blocks in the pile when the night starts (what the stone chain made and nothing has bought yet).</summary>
        public readonly Dictionary<int, int> BlocksAtNightfall = new Dictionary<int, int>();
        /// <summary>Per night, the seconds it lasted (looked at once a second while the phase is night).</summary>
        public readonly Dictionary<int, int> NightLength = new Dictionary<int, int>();
        /// <summary>Per night, wood in the pile at the dawn after it.</summary>
        public readonly Dictionary<int, int> WoodAtDawn = new Dictionary<int, int>();
        /// <summary>
        /// Per night, the price (all materials added up) of what stands at nightfall, was built in this game and is not a tower: walls, camps,
        /// sawmills and the rest. What the map started with is left out (seen at the first look of the game).
        /// </summary>
        public readonly Dictionary<int, double> BuiltPriceAtNightfall = new Dictionary<int, double>();
        HashSet<int> startIds;
        static double Sum(Cost c) { double x = 0; for (int i = 0; i < c.Counts.Length; i++) x += c.Counts[i]; return x; }
        /// <summary>Per night: the price of what stands at nightfall for the FIRST time (towers, walls, camps, sawmills; the map's own left out): each thing is charged once, the first night it stands (reward version night l).</summary>
        public readonly Dictionary<int, double> NewPriceAtNightfall = new Dictionary<int, double>();
        readonly HashSet<int> chargedBuildings = new HashSet<int>(), chargedWalls = new HashSet<int>();
        double NewPrice(Sim sim)
        {
            var st = sim.State; var T = sim.Content.Tables; double price = 0;
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var b = st.Buildings.Items[s];
                if (b.Wrecked || (startIds != null && startIds.Contains(b.Id)) || !chargedBuildings.Add(b.Id)) continue;
                price += Sum(st.BuildingKindOf(b).Cost);
            }
            for (int s = 0; s < st.Walls.High; s++)
            {
                if (!st.Walls.IsAlive(s)) continue;
                var w = st.Walls.Items[s];
                if ((startIds != null && startIds.Contains(w.Id)) || !chargedWalls.Add(w.Id)) continue;
                var k = T.Walls[w.Kind];
                price += Sum(k.FixedCost.IsFree ? k.CostPerTile : k.FixedCost);
            }
            return price;
        }
        double BuiltPrice(Sim sim, bool collect)
        {
            var st = sim.State; var T = sim.Content.Tables; double price = 0;
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var b = st.Buildings.Items[s];
                if (collect) { startIds.Add(b.Id); continue; }
                if (b.Wrecked || st.IsTower(b) || startIds.Contains(b.Id)) continue;
                price += Sum(st.BuildingKindOf(b).Cost);
            }
            for (int s = 0; s < st.Walls.High; s++)
            {
                if (!st.Walls.IsAlive(s)) continue;
                var w = st.Walls.Items[s];
                if (collect) { startIds.Add(w.Id); continue; }
                if (startIds.Contains(w.Id)) continue;
                var k = T.Walls[w.Kind];
                price += Sum(k.FixedCost.IsFree ? k.CostPerTile : k.FixedCost);
            }
            return price;
        }

        public void Watch(Sim sim)
        {
            if (startIds == null) { startIds = new HashSet<int>(); BuiltPrice(sim, true); }
            if (sim.TickCount == watched) return;
            if (sim.State.Clock.Phase != Phase.Night)
            {
                if (nightSeen > 0 && !AtDawn.ContainsKey(nightSeen))
                {
                    var s0 = sim.State; int pl = s0.ItemIndex("plank"), mills = 0;
                    for (int s = 0; s < s0.Buildings.High; s++)
                        if (s0.Buildings.IsAlive(s) && !s0.Buildings.Items[s].Wrecked && s0.BuildingKindOf(s0.Buildings.Items[s]).Role == BuildingRole.Refiner) mills++;
                    // planks made ready: in the pile, and those already spent on towers that cost planks (a volley built on day 1 or in the night counts in full)
                    int ready = pl < 0 ? 0 : s0.PileByItem[pl];
                    if (pl >= 0)
                        for (int s = 0; s < s0.Buildings.High; s++)
                        {
                            if (!s0.Buildings.IsAlive(s) || s0.Buildings.Items[s].Wrecked || !s0.IsTower(s0.Buildings.Items[s])) continue;
                            var cost = s0.BuildingKindOf(s0.Buildings.Items[s]).Cost;
                            for (int i = 0; i < cost.Items.Length; i++) if (cost.Items[i] == pl) ready += (int)cost.Counts[i];
                        }
                    AtDawn[nightSeen] = (ready, mills);
                    int w0 = s0.ItemIndex("wood"); WoodAtDawn[nightSeen] = w0 < 0 ? 0 : s0.PileByItem[w0];
                    CoverNextAtDawn[nightSeen] = Cover("tonight");   // at the dawn after a night, "tonight" is the next night: what was made ready for it
                }
                return;
            }
            if (sim.TickCount % 20 == 0 && sim.State.Hero.Weapon == Weapon.Sword) SwordSeconds++;
            if (sim.TickCount % 20 == 0) { int dn = sim.State.Clock.Day; NightLength[dn] = (NightLength.TryGetValue(dn, out int nl) ? nl : 0) + 1; }
            watched = sim.TickCount;
            var st = sim.State; int day = st.Clock.Day;
            if (nightSeen != day)
            {
                int w = st.ItemIndex("wood"); WoodAtNightfall[day] = w < 0 ? 0 : st.PileByItem[w];
                int bl = st.ItemIndex("block"); BlocksAtNightfall[day] = bl < 0 ? 0 : st.PileByItem[bl];
                BuiltPriceAtNightfall[day] = BuiltPrice(sim, false);
                NewPriceAtNightfall[day] = NewPrice(sim);
                CoverAtNightfall[day] = Cover("tonight");   // how far tonight's need of damage is covered as the night starts
                ReadRoadAndFire(day);
                if (Bot != null) foreach (var x in Bot.Facts()) if (x.Name == "hero:hp-missing") { HeroLifeAtNightfall[day] = Math.Max(0, Math.Min(1, 1 - x.Value)); break; }
            }
            nightSeen = day;
            Fight.TryGetValue(day, out var f);
            if (f.first == 0)
                for (int s = 0; s < st.Buildings.High; s++)
                    if (st.Buildings.IsAlive(s) && st.IsTower(st.Buildings.Items[s]) && st.Buildings.Items[s].TargetId != 0) { f.first = sim.TickCount; break; }
            int alive = 0; var e = st.Enemies;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) alive++;
            HeroFight.TryGetValue(day, out var hf);
            if (hf.first == 0 && alive > 0) hf.first = sim.TickCount;
            if (alive < alivePrev) hf.last = sim.TickCount;
            HeroFight[day] = hf;
            if (alive < alivePrev) f.last = sim.TickCount;
            alivePrev = alive;
            Fight[day] = f;
        }
        /// <summary>Per night: the tick the first monster was seen and the tick the last one died (the fight's length where no tower stands: the hero drill).</summary>
        public readonly Dictionary<int, (int first, int last)> HeroFight = new Dictionary<int, (int, int)>();
        public double HeroFightSeconds(int night) => HeroFight.TryGetValue(night, out var f) && f.first > 0 && f.last >= f.first ? (f.last - f.first) / 20.0 : -1;
        /// <summary>Seconds from the first tower with a target to the last monster killed that night; -1 when no tower fought.</summary>
        public double FightSeconds(int night) => Fight.TryGetValue(night, out var f) && f.first > 0 && f.last >= f.first ? (f.last - f.first) / 20.0 : -1;

        public void Add(int day, int concept, double score, double hidden, bool yes, double[] f)
        {
            if (Light) return;
            var tags = Situation.Tags(day, f).ToList();
            foreach (var tag in tags) Put(Cells, (concept, tag), score, hidden, yes);
            // pairs of situations at once (the night bucket aside), where combinations show
            for (int i = 1; i < tags.Count; i++) for (int j = i + 1; j < tags.Count; j++) Put(Cells, (concept, tags[i] + " and " + tags[j]), score, hidden, yes);
            Put(ByNight, (concept, day), score, hidden, yes);
        }
        static void Put<K>(Dictionary<K, Cell> d, K k, double s, double hidden, bool yes)
        {
            if (!d.TryGetValue(k, out var c)) d[k] = c = new Cell();
            c.Score += s; c.Hidden += hidden; c.Asks++; if (yes) c.Yes++;
        }
        public void Merge(Recorder o)
        {
            Into(o.Cells, Cells); Into(o.ByNight, ByNight);
        }
        static void Into<K>(Dictionary<K, Cell> from, Dictionary<K, Cell> to)
        {
            foreach (var kv in from) { if (!to.TryGetValue(kv.Key, out var c)) to[kv.Key] = c = new Cell(); c.Score += kv.Value.Score; c.Hidden += kv.Value.Hidden; c.Asks += kv.Value.Asks; c.Yes += kv.Value.Yes; }
        }
    }
}
