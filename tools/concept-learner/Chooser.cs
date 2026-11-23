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
    /// What the learner looks at, the moment a concept would run: the situation as a player reads it from the screen. Each is a number
    /// from about 0 to 1 so one weight means the same on each. The names here are the only place they are written.
    /// </summary>
    public static class Situation
    {
        /// <summary>The building roles counted as parts of the situation, from the rules' own list (towers have their own part), so a new role arrives by itself.</summary>
        static readonly BuildingRole[] Roles = Enum.GetValues(typeof(BuildingRole)).Cast<BuildingRole>().Where(r => r != BuildingRole.Plain && r != BuildingRole.Tower).ToArray();

        public static readonly (string Name, string What)[] Parts = new (string Name, string What)[]
        {
            ("always", "a constant: the concept's own leaning, whatever the situation"),
            ("night", "the day number, 1 to 10 as 0.1 to 1"),
            ("wood", "wood in the pile (0 to about 1000, on a log scale)"),
            ("planks", "planks in the pile (log scale)"),
            ("stone", "stone in the pile (log scale)"),
            ("fire", "the fire's life, 1 when whole"),
            ("towers", "towers standing, 10 as 1"),
            ("hurt", "buildings under 60 percent of their life, 5 as 1"),
            ("tank", "a tank (a monster only a ballista beats) comes by the next night"),
            ("runners", "a crowd of fast small monsters comes tonight"),
            ("burners", "monsters that burn wood come from tomorrow on"),
            ("boss", "a boss comes on the next night"),
        }.Concat(Roles.Select(r => (r.ToString().ToLowerInvariant(), $"buildings of the {r.ToString().ToLowerInvariant()} kind standing, 10 as 1")))
         .Concat(new[]
         {
             ("lines", "supply lines standing (one belt feeding many towers), 5 as 1"),
             ("line spare", "the line with the most to spare: what its makers give over what its towers use, 2 as 1 (0.5 is just enough)"),
             ("line short", "the line most short: how far its makers fall under what its towers use, 0 none, 1 nothing given"),
         }).ToArray();
        public static int Size => Parts.Length;


        /// <summary>The situation now. Pure: the same game at the same tick gives the same numbers.</summary>
        public static double[] Read(Sim sim)
        {
            var st = sim.State; var t = sim.Content.Tables;
            double Log(string item) { int i = st.ItemIndex(item); return i < 0 ? 0 : Math.Log(1 + Math.Max(0, st.PileByItem[i])) / Math.Log(1001); }
            int towers = 0, hurt = 0;
            var byRole = new int[Roles.Length];
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var b = st.Buildings.Items[s];
                if (!b.Wrecked && st.IsTower(b)) towers++;
                if (!b.Wrecked) { int r = Array.IndexOf(Roles, st.BuildingKindOf(b).Role); if (r >= 0) byRole[r]++; }
                if (b.Wrecked || (b.MaxHp > 0 && b.Hp / b.MaxHp < SenseRules.RepairBelow)) hurt++;
            }
            int day = st.Clock.Day;
            return new[]
            {
                1.0,
                Math.Min(1.0, day / 10.0),
                Log("wood"), Log("plank"), Log("stone"),
                st.Hearthfire.MaxHp > 0 ? Math.Max(0, st.Hearthfire.Hp) / st.Hearthfire.MaxHp : 1,
                Math.Min(1.0, towers / 10.0),
                Math.Min(1.0, hurt / 5.0),
                SenseRules.TankBy(sim, day + 1) ? 1 : 0,
                SenseRules.RunnerNight(sim, day) ? 1 : 0,
                day >= SenseRules.BurnNight(sim) - 1 ? 1 : 0,
                st.NextNight.Any(g => g.Boss && g.Count > 0) ? 1 : 0,
            }.Concat(byRole.Select(n => Math.Min(1.0, n / 10.0))).Concat(LineFacts(sim)).ToArray();
        }

        /// <summary>The supply lines as the bots measure them (PlanBot.Lines: towers, given, used per line, items a minute): how many, the most spare, the most short.</summary>
        static double[] LineFacts(Sim sim)
        {
            var lines = PlanBot.Lines(sim);
            double spare = 0, shortBy = 0;
            foreach (var l in lines)
            {
                double ratio = l.used > 0 ? l.given / l.used : (l.given > 0 ? 2 : 1);
                spare = Math.Max(spare, Math.Min(1.0, ratio / 2));
                shortBy = Math.Max(shortBy, Math.Max(0, 1 - ratio));
            }
            return new[] { Math.Min(1.0, lines.Count / 5.0), spare, shortBy };
        }

        /// <summary>The situation in a few words, for the advice table: which buckets this moment falls in.</summary>
        public static IEnumerable<string> Tags(int day, double[] f)
        {
            yield return day <= 3 ? "nights 1 to 3" : day <= 6 ? "nights 4 to 6" : "nights 7 and on";
            if (f[8] > 0) yield return "a tank comes";
            if (f[9] > 0) yield return "runners come";
            if (f[10] > 0) yield return "wood burners come";
            if (f[11] > 0) yield return "a boss comes";
            if (f[5] < 0.7) yield return "fire hurt";
            if (f[7] >= 0.4) yield return "base hurt";
            if (f[2] >= Math.Log(301) / Math.Log(1001)) yield return "wood 300+";
            else if (f[2] < Math.Log(101) / Math.Log(1001)) yield return "wood under 100";
        }
    }

    /// <summary>
    /// The chooser: a weight per concept per part of the situation. A concept runs when its score (the weights times the situation,
    /// summed) is above zero. It starts from the base file: a concept it knows leans +0.2, one it turns off -1, every other weight 0; learning
    /// moves the weights from there.
    /// </summary>
    public sealed class Policy
    {
        /// <summary>Every concept of this content (the fixed ones and the build: and upgrade: ones generated from the rows), set once by Use.</summary>
        public static string[] Concepts { get; private set; } = PlanBot.Concepts.Select(c => c.Name).ToArray();
        public static void Use(Tables t, ICollection<string> exclude) { names = null; Concepts = PlanBot.ConceptsOf(t, exclude).Select(c => c.Name).Where(n => !Barred.Contains(n) && !Held.ContainsKey(n)).ToArray(); }

        /// <summary>
        /// 23 Nov, his "prevent them from using storehouse, cause I will probably get rid of that": base.json says "exclude": ["storehouse"],
        /// the bots' own switch, which drops its build and upgrade from the list. depot (a storehouse by the towers) then never runs, so it
        /// is left out of the choices here.
        /// </summary>
        public static readonly HashSet<string> Barred = new HashSet<string> { "depot" };

        /// <summary>
        /// Concepts held off while a fault found in them waits for its test and fix by feed-the-towers-bots (his rule of 23 Nov: hold training
        /// on a fault's concept, train the rest). tools/concept-learner/held.json: concept name to the fault, emptied as fixes land.
        /// </summary>
        public static readonly Dictionary<string, string> Held = File.Exists(Path.Combine(Program.Here(), "held.json"))
            ? JObject.Parse(File.ReadAllText(Path.Combine(Program.Here(), "held.json"))).Properties().ToDictionary(p => p.Name, p => (string)p.Value)
            : new Dictionary<string, string>();
        /// <summary>
        /// The small network (his call of 23 Nov, "to learn combinations of concepts"). A concept's score is a direct part (one weight per part
        /// of the situation, the readable advice) plus a hidden part: Hidden units, each a tanh of the situation and of which concepts already
        /// said yes today, each unit then weighing on every concept. The hidden weights start at zero, so it begins as the direct part alone.
        /// Layout of W: direct (concept x part), hidden in (unit x (part, then "did" per concept)), hidden out (concept x unit).
        /// </summary>
        public const int Hidden = 12;
        static int S => Situation.Size;
        static int C => Concepts.Length;
        static int InAt => C * S;
        static int InWidth => S + C;
        static int OutAt => InAt + Hidden * InWidth;
        static string[] names;
        /// <summary>The name of every weight, the only key the state file uses: a new concept or part starts fresh, the rest keep what they learnt.</summary>
        public static string[] Names => names ??= BuildNames();
        static string[] BuildNames()
        {
            var cs = Concepts; var l = new List<string>();
            foreach (var c in cs) foreach (var part in Situation.Parts) l.Add($"{c}|{part.Name}");
            for (int h = 0; h < Hidden; h++) { foreach (var part in Situation.Parts) l.Add($"h{h}<{part.Name}"); foreach (var c in cs) l.Add($"h{h}<did:{c}"); }
            foreach (var c in cs) for (int h = 0; h < Hidden; h++) l.Add($"{c}|h{h}");
            return l.ToArray();
        }
        public static int Size => Names.Length;
        public readonly double[] W;
        public Policy(double[] w) { W = w; }

        /// <summary>The hidden units now: from the situation and from which concepts said yes today.</summary>
        public double[] Units(double[] f, bool[] did)
        {
            var u = new double[Hidden];
            for (int h = 0; h < Hidden; h++)
            {
                int o = InAt + h * InWidth; double x = 0;
                for (int i = 0; i < f.Length; i++) x += W[o + i] * f[i];
                for (int c = 0; c < did.Length; c++) if (did[c]) x += W[o + S + c];
                u[h] = Math.Tanh(x);
            }
            return u;
        }
        public double Direct(int concept, double[] f)
        {
            double s = 0; int o = concept * S;
            for (int i = 0; i < f.Length; i++) s += W[o + i] * f[i];
            return s;
        }
        public double HiddenPart(int concept, double[] units)
        {
            double s = 0; int o = OutAt + concept * Hidden;
            for (int h = 0; h < Hidden; h++) s += W[o + h] * units[h];
            return s;
        }

        /// <summary>The starting point: every concept leans lightly on (so the first generations try each both ways), the hidden layer at zero.</summary>
        public static double[] Start(PlanBot.Plan from)
        {
            var w = new double[Size];
            var cs = Concepts;
            for (int c = 0; c < cs.Length; c++) w[c * S] = from.Off.Contains(cs[c]) ? -1 : 0.2;
            return w;
        }

        /// <summary>How wide the search starts per weight: the direct part 0.5, into a hidden unit 0.3, out of one 0.15. The floor of the search is a third of it.</summary>
        public static double[] StartSpread()
        {
            var w = new double[Size];
            for (int i = 0; i < w.Length; i++) w[i] = i < InAt ? 0.5 : i < OutAt ? 0.3 : 0.15;
            return w;
        }

        public JObject Json()
        {
            var o = new JObject(); var n = Names;
            for (int i = 0; i < n.Length; i++) o[n[i]] = Math.Round(W[i], 4);
            return o;
        }

        /// <summary>
        /// Reads weights by name: one not in the file starts at the given default. So a new concept, a concept back from held.json (it is not
        /// written while held) and a new part of the situation start fresh, mean and spread both: old weights would mean nothing for them.
        /// </summary>
        public static double[] Read(JObject j, double[] defaults)
        {
            var w = (double[])defaults.Clone(); var n = Names;
            for (int i = 0; i < n.Length; i++) if (j[n[i]] is JToken v) w[i] = (double)v;
            return w;
        }

        /// <summary>
        /// The plan bot's Chooser for this policy. Every concept the plan has is opened to it (the chooser decides them all). The situation is
        /// read once per game tick; the answer per concept is kept for that tick, so the many asks inside one concept agree.
        /// </summary>
        public PlanBot.Plan Into(PlanBot.Plan plan)
        {
            var p = plan.Copy();
            p.Off.Clear();
            var index = Concepts.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i);
            p.Chooser = (sim, concept) =>
            {
                if (!index.TryGetValue(concept, out int c)) return false;   // barred, held (or not in this content): never
                var ctx = Ctx.For(sim, this);
                if (ctx.Asked[c] == sim.TickCount) return ctx.Said[c];
                ctx.Asked[c] = sim.TickCount;
                double hidden = HiddenPart(c, ctx.U), s = Direct(c, ctx.F) + hidden;
                bool yes = s > 0;
                ctx.Said[c] = yes;
                if (yes) ctx.Did[c] = true;
                Recorder.Current?.Add(sim.State.Clock.Day, c, s, hidden, yes, ctx.F);
                return yes;
            };
            return p;
        }

        /// <summary>Per game (a game runs on one thread start to end): the situation and the hidden units of this tick, each concept's answer, and which concepts said yes today.</summary>
        sealed class Ctx
        {
            [ThreadStatic] static Ctx current;
            Sim sim; int tick = -1, day = -1;
            public double[] F, U;
            public readonly int[] Asked = Enumerable.Repeat(-1, Concepts.Length).ToArray();
            public readonly bool[] Said = new bool[Concepts.Length];
            public readonly bool[] Did = new bool[Concepts.Length];
            public static Ctx For(Sim sim, Policy policy)
            {
                if (current == null || !ReferenceEquals(current.sim, sim)) current = new Ctx { sim = sim };
                var x = current;
                if (x.tick != sim.TickCount)
                {
                    x.tick = sim.TickCount;
                    if (x.day != sim.State.Clock.Day) { x.day = sim.State.Clock.Day; Array.Clear(x.Did, 0, x.Did.Length); }
                    x.F = Situation.Read(sim);
                    x.U = policy.Units(x.F, x.Did);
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

        public void Add(int day, int concept, double score, double hidden, bool yes, double[] f)
        {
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
