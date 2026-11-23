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
        }.Concat(Roles.Select(r => (r.ToString().ToLowerInvariant(), $"buildings of the {r.ToString().ToLowerInvariant()} kind standing, 10 as 1"))).ToArray();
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
            }.Concat(byRole.Select(n => Math.Min(1.0, n / 10.0))).ToArray();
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
        public static void Use(Tables t) => Concepts = PlanBot.ConceptsOf(t).Select(c => c.Name).Where(n => !Barred.Contains(n) && !Held.ContainsKey(n)).ToArray();

        /// <summary>
        /// Concepts it may never choose (always "no"), by name. 23 Nov, his "prevent them from using storehouse, cause I will probably get rid
        /// of that": the storehouse's build and upgrade, and depot, which puts up a storehouse by the towers.
        /// </summary>
        public static readonly HashSet<string> Barred = new HashSet<string> { "build:storehouse", "upgrade:storehouse", "depot" };

        /// <summary>
        /// Concepts held off while a fault found in them waits for its test and fix by feed-the-towers-bots (his rule of 23 Nov: hold training
        /// on a fault's concept, train the rest). tools/concept-learner/held.json: concept name to the fault, emptied as fixes land.
        /// </summary>
        public static readonly Dictionary<string, string> Held = File.Exists(Path.Combine(Program.Here(), "held.json"))
            ? JObject.Parse(File.ReadAllText(Path.Combine(Program.Here(), "held.json"))).Properties().ToDictionary(p => p.Name, p => (string)p.Value)
            : new Dictionary<string, string>();
        public static int Size => Concepts.Length * Situation.Size;
        public readonly double[] W;
        public Policy(double[] w) { W = w; }

        public double Score(int concept, double[] f)
        {
            double s = 0; int o = concept * Situation.Size;
            for (int i = 0; i < f.Length; i++) s += W[o + i] * f[i];
            return s;
        }

        /// <summary>The starting point: what the bot's file knows leans on, the rest off.</summary>
        public static double[] Start(PlanBot.Plan from)
        {
            var w = new double[Size];
            var cs = Concepts;
            for (int c = 0; c < cs.Length; c++) w[c * Situation.Size] = from.Off.Contains(cs[c]) ? -1 : 0.2;   // a light leaning on, so the first generations try each concept both ways
            return w;
        }

        public JObject Json()
        {
            var o = new JObject();
            var cs = Concepts;
            for (int c = 0; c < cs.Length; c++)
                o[cs[c]] = new JObject(Situation.Parts.Select((p, i) => new JProperty(p.Name, Math.Round(W[c * Situation.Size + i], 4))));
            return o;
        }

        /// <summary>Reads weights by name: a concept or a part not in the file starts at the given defaults (a new concept needs no code here).</summary>
        public static double[] Read(JObject j, double[] defaults)
        {
            var w = (double[])defaults.Clone();
            var cs = Concepts;
            for (int c = 0; c < cs.Length; c++)
                if (j[cs[c]] is JObject row)
                    for (int i = 0; i < Situation.Size; i++)
                        if (row[Situation.Parts[i].Name] is JToken v) w[c * Situation.Size + i] = (double)v;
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
                var ctx = Ctx.For(sim);
                if (!index.TryGetValue(concept, out int c)) return false;   // barred (or not in this content): never
                if (ctx.Asked[c] == sim.TickCount) return ctx.Said[c];
                ctx.Asked[c] = sim.TickCount;
                double s = Score(c, ctx.F);
                bool yes = s > 0;
                ctx.Said[c] = yes;
                Recorder.Current?.Add(sim.State.Clock.Day, c, s, yes, ctx.F);
                return yes;
            };
            return p;
        }

        /// <summary>Per game (a game runs on one thread start to end), the situation of this tick and each concept's answer.</summary>
        sealed class Ctx
        {
            [ThreadStatic] static Ctx current;
            Sim sim; int tick = -1;
            public double[] F;
            public readonly int[] Asked = Enumerable.Repeat(-1, Concepts.Length).ToArray();
            public readonly bool[] Said = new bool[Concepts.Length];
            public static Ctx For(Sim sim)
            {
                if (current == null || !ReferenceEquals(current.sim, sim)) current = new Ctx { sim = sim };
                if (current.tick != sim.TickCount) { current.tick = sim.TickCount; current.F = Situation.Read(sim); }
                return current;
            }
        }
    }

    /// <summary>What the chooser said in the test games, kept per concept and situation bucket (only when a recorder is set on the thread).</summary>
    public sealed class Recorder
    {
        [ThreadStatic] public static Recorder Current;
        public sealed class Cell { public double Score; public int Yes, Asks; }
        public readonly Dictionary<(int concept, string tag), Cell> Cells = new Dictionary<(int, string), Cell>();
        public readonly Dictionary<(int concept, int night), Cell> ByNight = new Dictionary<(int, int), Cell>();

        public void Add(int day, int concept, double score, bool yes, double[] f)
        {
            foreach (var tag in Situation.Tags(day, f)) Put(Cells, (concept, tag), score, yes);
            Put(ByNight, (concept, day), score, yes);
        }
        static void Put<K>(Dictionary<K, Cell> d, K k, double s, bool yes)
        {
            if (!d.TryGetValue(k, out var c)) d[k] = c = new Cell();
            c.Score += s; c.Asks++; if (yes) c.Yes++;
        }
        public void Merge(Recorder o)
        {
            foreach (var kv in o.Cells) { if (!Cells.TryGetValue(kv.Key, out var c)) Cells[kv.Key] = c = new Cell(); c.Score += kv.Value.Score; c.Asks += kv.Value.Asks; c.Yes += kv.Value.Yes; }
            foreach (var kv in o.ByNight) { if (!ByNight.TryGetValue(kv.Key, out var c)) ByNight[kv.Key] = c = new Cell(); c.Score += kv.Value.Score; c.Asks += kv.Value.Asks; c.Yes += kv.Value.Yes; }
        }
    }
}
