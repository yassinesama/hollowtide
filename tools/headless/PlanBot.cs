#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 21 Nov (his ask: bots that play well enough to watch them go through the nights; design: a base plan bot, player commands only).
    /// A plan is an ordered list of player moves; the bot plays a real game from day 1 and tries the next move each second by day.
    /// Nothing is free: no build anywhere switch, no gift. A move out of the hero's reach is taken by the rules as a walk to build.
    ///   build   a building of a kind at a spot (a camp, a tower, a sawmill, a mine)
    ///   link    a belt from one planned building to another or to the fire, its path asked of the rules (World.RouteBelt)
    ///   wall    a wall line of a kind; gate: true makes its middle a gate once it stands
    ///   upgrade the next tier of a planned building
    ///   grow    the fire's next level
    /// A move the pile cannot pay waits (a day at most, then it is skipped); a move refused for any other reason is skipped, with the reason
    /// kept in Skipped. A locked move (locked_2: the fire's level) tries to grow the fire first. By day the hero unloads, gathers wood, and
    /// the ruins and broken wall lines of the plan are put back; at dusk he stands among the towers.
    /// </summary>
    public sealed partial class PlanBot
    {
        public sealed class Move
        {
            public string Do = "build", Kind = "", Id = "", From = "", To = "";
            public Vec2 At, A, B;
            public int Rot;
            public bool Gate;
            /// <summary>A belt laid along these points as they are (from a player's log).</summary>
            public List<Vec2>? Points;
            public JObject Json()
            {
                var o = new JObject { ["do"] = Do };
                if (Id != "") o["id"] = Id;
                if (Kind != "") o["kind"] = Kind;
                if (Do == "build" || Do == "stand" || Do == "move") { o["x"] = At.x; o["y"] = At.y; }
                if (Do == "build" || Do == "move") o["rot"] = Rot;
                if (Do == "move") o["a"] = new JArray(A.x, A.y);
                if (Do == "link") { o["from"] = From; o["to"] = To; }
                if (Do == "upgrade") o["of"] = From;
                if (Do == "belt" && Points != null) o["points"] = new JArray(Points.Select(p => new JArray(p.x, p.y)));
                if (Do == "wall") { o["a"] = new JArray(A.x, A.y); o["b"] = new JArray(B.x, B.y); if (Gate) o["gate"] = true; }
                return o;
            }
            public static Move Parse(JToken j)
            {
                Vec2 P(JToken? a) => a == null ? default : new Vec2((float)a[0]!, (float)a[1]!);
                return new Move
                {
                    Do = (string?)j["do"] ?? "build", Kind = (string?)j["kind"] ?? "", Id = (string?)j["id"] ?? "",
                    From = (string?)j["from"] ?? (string?)j["of"] ?? "", To = (string?)j["to"] ?? "",
                    At = new Vec2((float?)j["x"] ?? 0, (float?)j["y"] ?? 0), Rot = (int?)j["rot"] ?? 0,
                    A = P(j["a"]), B = P(j["b"]), Gate = (bool?)j["gate"] ?? false,
                    Points = j["points"] is JArray pts ? pts.Select(P).ToList() : null,
                };
            }
            public Move Copy() { var c = (Move)MemberwiseClone(); if (Points != null) c.Points = new List<Vec2>(Points); return c; }
        }

        public sealed class Plan
        {
            public string Name = "plan";
            public List<Move> Moves = new List<Move>();
            /// <summary>How the bot waits, part of what the search tunes: seconds a move waits for its price, seconds the fire's growth
            /// waits, how many later moves may go first meanwhile.</summary>
            public int Wait = 40, GrowWait = 40, Ahead = 3;
            /// <summary>From this day on the bot grows the fire whenever the pile can pay it (0: only the plan's grow moves).</summary>
            public int GrowFrom;
            /// <summary>The concepts this bot does not know (its file's "concepts" block, a flag per concept; Concepts lists them).</summary>
            public HashSet<string> Off = new HashSet<string>();
            /// <summary>23 Nov (his "prevent them from using storehouse, cause I will probably get rid of that"): building kinds this bot never
            /// builds, its file's "exclude" list. No build:/upgrade: concept is made for them and no other concept puts one up.</summary>
            public HashSet<string> Exclude = new HashSet<string>();
            /// <summary>23 Nov (his stages for the concept learner, DESIGN.md: stage 1 "wood first supply + arrow towers only"): the building, trap
            /// and wall kinds this bot may build, its file's "allow" list; null: all. Junctions (a line's belt pieces) are always allowed.</summary>
            public HashSet<string>? Allow;
            /// <summary>Seconds a building of the bot's may show its red light before the cure, and again before it is taken down (its file's "redSeconds").</summary>
            public int RedSeconds = 60;
            /// <summary>23 Nov (his "take the hero as an extra so the game really learns"): "aside" parks the hero out of the fight at night,
            /// where his bow reaches no road (his file's "hero"); by day he builds, repairs and carries as ever. "extra": the game's own
            /// SimOptions.HeroDoesNotAttack (core, 2b512a86): he never attacks, and walks to his builds day and night. "fight": as before.</summary>
            public string Hero = "fight";
            /// <summary>
            /// 23 Nov (the concept learner, his three bots side by side): asked each time a concept it knows would run, with the game and the
            /// concept's name; false skips it this time. Null: always on. Not saved in the file; the learner sets it.
            /// </summary>
            public Func<Sim, string, bool>? Chooser;
            /// <summary>
            /// 23 Nov (the concept learner, his "a concept's priority must drop once its need is met"): the score of a concept now, asked of
            /// every concept that could act; those above 0 act highest first, and when one cannot act yet the next one does (no stall).
            /// Null: the Chooser alone. Not saved in the file.
            /// </summary>
            public Func<PlanBot, string, double>? Scorer;
            /// <summary>22 Nov (the rules bot): its dials; the game's moves are written from them and the map at the start (RulesBot.Expand). Null: a plan of moves.</summary>
            public JObject? Rules;
            public Plan Copy() => new Plan { Name = Name, Moves = Moves.Select(m => m.Copy()).ToList(), Wait = Wait, GrowWait = GrowWait, Ahead = Ahead, GrowFrom = GrowFrom, Off = new HashSet<string>(Off), Exclude = new HashSet<string>(Exclude), Allow = Allow == null ? null : new HashSet<string>(Allow), Hero = Hero, RedSeconds = RedSeconds, Chooser = Chooser, Scorer = Scorer, Rules = (JObject?)Rules?.DeepClone() };
            public string Json()
            {
                var o = new JObject { ["name"] = Name, ["wait"] = Wait, ["growWait"] = GrowWait, ["ahead"] = Ahead, ["growFrom"] = GrowFrom };
                o["concepts"] = new JObject(Concepts.Select(c => new JProperty(c.Name, !Off.Contains(c.Name))));
                if (Exclude.Count > 0) o["exclude"] = new JArray(Exclude.OrderBy(x => x));
                if (Allow != null) o["allow"] = new JArray(Allow.OrderBy(x => x));
                if (Hero != "fight") o["hero"] = Hero;
                if (RedSeconds != 60) o["redSeconds"] = RedSeconds;
                if (Rules != null) o["rules"] = Rules;
                o["moves"] = new JArray(Rules != null ? Enumerable.Empty<JObject>() : Moves.Select(m => m.Json()));
                return o.ToString(Newtonsoft.Json.Formatting.Indented);
            }
            public static Plan Read(string file)
            {
                var j = JObject.Parse(File.ReadAllText(file));
                return new Plan { Name = (string?)j["name"] ?? Path.GetFileNameWithoutExtension(file), Moves = (j["moves"] ?? new JArray()).Select(Move.Parse).ToList(), Rules = j["rules"] as JObject,
                                  Wait = (int?)j["wait"] ?? 40, GrowWait = (int?)j["growWait"] ?? 40, Ahead = (int?)j["ahead"] ?? 3, GrowFrom = (int?)j["growFrom"] ?? 0, Off = ReadOff(j, file),
                                  Exclude = new HashSet<string>((j["exclude"] as JArray)?.Select(x => (string)x!) ?? Enumerable.Empty<string>()),
                                  Allow = j["allow"] is JArray al ? new HashSet<string>(al.Select(x => (string)x!)) : null, Hero = (string?)j["hero"] ?? "fight", RedSeconds = (int?)j["redSeconds"] ?? 60 };
            }

            /// <summary>
            /// The "concepts" block: every concept with true (it knows it) or false; one left out is known, a name that is no concept is
            /// refused. A file from before 22 Nov (no block) reads its old switches: "smart" false (a weaker player: offroad, sight, spare,
            /// depot off), "relink" false (belts off), "spendSpare" false (grow and upgrade off).
            /// </summary>
            static HashSet<string> ReadOff(JObject j, string file)
            {
                var off = new HashSet<string>();
                if (j["concepts"] is JObject c)
                {
                    foreach (var kv in c)
                    {
                        if (!IsGenerated(kv.Key) && !Concepts.Any(x => x.Name == kv.Key)) throw new ArgumentException($"{file}: \"{kv.Key}\" is no concept ({string.Join(", ", Concepts.Select(x => x.Name))})");
                        if (!(bool)kv.Value!) off.Add(kv.Key);
                    }
                    return off;
                }
                if (!((bool?)j["smart"] ?? false)) off.UnionWith(new[] { "offroad", "sight", "spare", "depot" });
                if (!((bool?)j["relink"] ?? true)) off.Add("belts");
                if (!((bool?)j["spendSpare"] ?? true)) off.UnionWith(new[] { "grow", "upgrade" });
                return off;
            }
        }

        /// <summary>
        /// 22 Nov, his "I want the logic of the bots to be built so that it understands concepts and each concept is a function" (DESIGN.md
        /// 85411726), so a bot can play like a player who does not know one: each piece of game knowledge is one named function, run in the
        /// loop when it can or should, switched by a flag in the bot's file ("concepts"), and tested by make bots-concepts (with it the bot
        /// does what it says at least once over the seeds, without it never, and the nights held with and without it). Order: the loop's order.
        /// </summary>
        public static readonly (string Name, string What)[] Concepts =
        {
            ("rebuild", "rebuilds its wrecked buildings before any new move, and places a lost tower or junction again at its spot"),
            ("repair", "by day mends anything under 60 percent of its life, the most hurt first, the hero walking to a far one (repair at night is slow)"),
            ("upgrade", "puts towers up a step: the plan's upgrade moves, spare planks while a move waits, spare wood once the plan is done"),
            ("grow", "grows the fire with spare wood: from the plan's growFrom day, and once the plan is done"),
            ("spare", "spare wood (300 or more) into one more tower every 10 s, high ground first"),
            ("counter", "which tower beats which monster: no ballista before a tank comes, a volley tower on a night of runners, ballistas aimed at husks, rams and catapults"),
            ("aim", "sets each tower's aim: arrow towers shoot archers first (the snipers), volley towers the weakest"),
            ("stone", "from the day before wood burners come: wooden walls up to stone, towers up their stone step"),
            ("stonearrows", "from then on, unloaders onto stone arrows once the pile holds 30"),
            ("junctions", "a belt into something already fed joins that belt by a junction (one trunk, not a belt each)"),
            ("overflow", "a belt planned into the overflow junction goes there (the tower lane first, the rest to the fire); without it, into the fire"),
            ("belts", "a camp or maker with nowhere to send its goods is belted to a hungry tower or the fire; a hungry tower gets a camp of its own"),
            ("camps", "lumber camps out of an archer's shot of the road with 3.5 trees of their own, moved within 12 m when the plan's spot is not"),
            ("depot", "feeds the towers from the pile: a storehouse by them and an unloader of wood for every two towers"),
            ("sight", "never a tower that sees no road; one that does is taken down"),
            ("offroad", "the hero stands at night beside the road, not on it"),
        };

        readonly Sim sim;
        readonly Plan plan;
        int next;
        int waitSince = -1;
        int heroStandDay = -1;
        HeroState stuckState; Vec2 stuckAt; int stuckSeconds;
        /// <summary>Where the hero stands at night, from the plan's last "stand" move; among the towers when none.</summary>
        Vec2? standSpot;
        /// <summary>Planned building id to its building id in the game, once it stands (or stood).</summary>
        readonly Dictionary<string, int> ids = new Dictionary<string, int>();
        readonly HashSet<string> skippedIds = new HashSet<string>();
        public readonly List<string> Skipped = new List<string>();
        public readonly List<string> Log = new List<string>();
        public int Done;
        public int WoodSpentRebuilding;

        public PlanBot(Sim sim, Plan plan)
        {
            this.sim = sim; this.plan = plan; WaitLimit = plan.Wait * 20; Ahead = plan.Ahead;
            off = new HashSet<string>(plan.Off.Concat(Off));
            foreach (var o in Off) if (!IsGenerated(o) && !Concepts.Any(c => c.Name == o)) throw new ArgumentException($"PLAN_OFF: \"{o}\" is no concept");
            Credit.PlacedBy = PlacedBy;
            Credit.Also = NightEvent;
        }
        /// <summary>23 Nov (his concepts page): what each concept earned this game, from the game's events (Tournament feeds it).</summary>
        public readonly ConceptCredit Credit = new ConceptCredit();
        /// <summary>A planned id placed or changed by a concept, not as the plan wrote it (a counter swap, a camp moved).</summary>
        readonly Dictionary<string, string> keyConcept = new Dictionary<string, string>();
        /// <summary>The concept that placed this thing: its planned id's, or by its key (spare towers, the depot's buildings, camps for hungry
        /// towers), "plan" for the plan's own moves and every wall, "start" for the start set.</summary>
        string? PlacedBy(int id)
        {
            if (Ids.Kind(id) == Ids.KindWall) return "plan";
            if (Ids.Kind(id) != Ids.KindBuilding) return null;
            foreach (var kv in ids)
                if (kv.Value == id)
                    return keyConcept.TryGetValue(kv.Key, out var c) ? c : IsGenerated(kv.Key) ? kv.Key.Split('#')[0] : kv.Key.StartsWith("spare") ? "spare" : kv.Key == "depot" || kv.Key.StartsWith("unloader") ? "depot" : kv.Key.StartsWith("extra") ? "belts" : "plan";
            return "start";
        }
        int PileOf(params string[] items) => items.Sum(i => St.ItemIndex(i) is int x && x >= 0 && x < St.PileByItem.Length ? St.PileByItem[x] : 0);
        /// <summary>Runs one concept's function and books what it spent from the pile to it.</summary>
        void Run(string concept, Action f)
        {
            int w = PileOf("wood"), st = PileOf("stone", "block"), pl = PileOf("plank");
            f();
            Credit.Spent(concept, w - PileOf("wood"), st - PileOf("stone", "block"), pl - PileOf("plank"));
        }
        readonly HashSet<string> off;
        /// <summary>The bot knows this concept (its file's flag, and PLAN_OFF for a test) and its plan's Chooser, when it has one, says yes now.</summary>
        bool Knows(string concept) => !off.Contains(concept) && !(concept == "depot" && plan.Exclude.Contains("storehouse")) && (plan.Chooser == null || plan.Chooser(sim, concept)) && (plan.Scorer == null || KnowsByNeed(concept));
        /// <summary>What a concept did: a log line tagged with its name ("[repair] ..."), counted by make bots-concepts.</summary>
        void Did(string concept, string what) { Log.Add($"[{concept}] {what}"); actedDay[concept] = St.Clock.Day; factsCache = null; }   // an act changes the game: measure again
        /// <summary>The last day each concept acted (Facts: "acted:&lt;concept&gt;").</summary>
        readonly Dictionary<string, int> actedDay = new Dictionary<string, int>();

        Tables T => sim.Content.Tables;
        /// <summary>The longest a move waits for its price before the bot gives it up (two minutes of game; the moves behind it go on meanwhile).</summary>
        public int WaitLimit = 40 * 20;
        State St => sim.State;
        /// <summary>Building time: the day and the dusk before the night (a player builds through dusk too).</summary>
        bool Day => St.Clock.Phase == Phase.Day || St.Clock.Phase == Phase.Dusk;
        /// <summary>21 Nov (sense at the cause): no new building in the last 25 s of the day, so what stands at dusk has had time to be belted and fed;
        /// none at dusk either (night6-jump: three towers put up at dusk 4 met the night with no shots and burnt first).</summary>
        // 22 Nov (his game that held 5 nights: every tower of his first two nights went up at dusk): dusk is for building; PLAN_ON=dusk brings
        // back the old habit of nothing new at dusk (a test switch)
        bool LateDay => (St.Clock.Phase == Phase.Day && St.Clock.SecondsLeftInPhase < 25) || (St.Clock.Phase == Phase.Dusk && DuskHabit);
        static readonly bool DuskHabit = (Environment.GetEnvironmentVariable("PLAN_ON") ?? "").Split(',').Contains("dusk");

        /// <summary>One decision step. Call once per tick, before sim.Tick(); it acts once a second.</summary>
        public void Step()
        {
            StrikeTick();
            if (sim.TickCount % SimTime.TicksPerSecond != 0) return;
            if (DebugBeltsAt > 0 && sim.TickCount == DebugBeltsAt) DebugBelts();
            ResolveIds();
            if (Trace && sim.TickCount % (10 * SimTime.TicksPerSecond) == 0)
                Log.Add($"day {St.Clock.Day} {St.Clock.Phase} t={St.Clock.Tick / 20}s fire {St.Hearthfire.Hp:0}/{St.Hearthfire.MaxHp:0} hero {St.Hero.State} at ({St.Hero.Pos.x:0},{St.Hero.Pos.y:0}) carrying {St.Hero.StackCount}, queue {St.BuildQueue.Count}, pile " + string.Join(" ", St.Pile.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key} {kv.Value}")));
            Hero();
            NightSecond();
            // his "they can build during night too" (building is slower, not forbidden): with needs, the round runs at night as well
            if (!Day && plan.Scorer == null) return;
            if (sim.TickCount % (5 * SimTime.TicksPerSecond) == 0) Mend();
            bool waits = false;
            if (Knows("rebuild")) Run("rebuild", () => waits = RebuildWrecks());
            if (waits) return;
            if (Knows("grow") && plan.GrowFrom > 0 && St.Clock.Day >= plan.GrowFrom && sim.TickCount % (5 * SimTime.TicksPerSecond) == 0 && sim.Apply(new GrowHearthfire()).Ok)
                Did("grow", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the fire grows to level {St.Hearthfire.Level}");
            Run("plan", () =>
            {
                for (int guard = 0; guard < 4 && next < plan.Moves.Count; guard++)
                    if (!TryNext()) { TryAhead(); break; }
            });
        }

        /// <summary>Tries the next move. True when it is settled (done or skipped) so the one after may go in the same second.</summary>
        bool TryNext()
        {
            var m = plan.Moves[next];
            if (early.Contains(m)) return Settle(m, null);
            // A belt whose end is still a move further down (it stepped back for the fire's level) follows that move.
            if (m.Do == "link")
            {
                int last = Math.Max(BuildIndex(m.From), BuildIndex(m.To));
                if (last > next && !early.Contains(plan.Moves[last])) { plan.Moves.RemoveAt(next); plan.Moves.Insert(last, m); waitSince = -1; return false; }
            }
            if (m.Do == "build" && LateDay) return false;   // waits for the next day; the wait clock does not run
            if (m.Do == "build" && plan.Exclude.Contains(m.Kind)) return Settle(m, "skipped: this bot never builds a " + m.Kind);
            if (m.Do == "build" && Blind(m.Kind, m.At)) return Settle(m, "skipped: a tower there would see no road");
            if (m.Do == "link" && Knows("junctions") && Junctions(m)) { Done++; return Settle(m, null); }
            var c = CommandFor(m, out string? wait, out string? skip);
            if (skip != null) return Settle(m, "skipped: " + skip);
            if (m.Do == "stand") return Settle(m, null);
            if (c == null) return Wait(m, wait ?? "waiting");
            var r = sim.Apply(c);
            if (r.Ok)
            {
                if (m.Do == "build" && r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[m.Id] = r.Id;
                if (m.Do == "wall" && m.Gate) pendingGates.Add((m.A + m.B) * 0.5f);
                if (m.Do == "link") Fed(End(m.To)).Add(End(m.From));
                if (m.Do == "upgrade" && ids.TryGetValue(m.From, out int upId)) { Credit.Touched(upId, "upgrade"); Did("upgrade", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the plan's step: {Describe(m)}"); }
                if (m.Do == "link" && m.To == "overflow" && Knows("overflow")) Did("overflow", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Describe(m)}: into the overflow junction");
                Done++;
                Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Describe(m)}{(r.Reason == Reasons.WalkToBuild ? " (walks there)" : "")}");
                return Settle(m, null);
            }
            if (r.Reason.StartsWith("not_enough_") || r.Reason == Reasons.WalkToBuild) return Wait(m, r.Reason);
            if (r.Reason.StartsWith("locked_"))
            {
                var g = sim.Apply(new GrowHearthfire());
                if (g.Ok) return false;
                // 21 Nov (the bigger bot): a move for a later fire level steps 6 places back instead of holding up the plan (20 times at most)
                deferred[m] = deferred.GetValueOrDefault(m) + 1;
                if (deferred[m] > 20) return Settle(m, $"skipped: {r.Reason}, the fire never grew (fire {g.Reason})");
                plan.Moves.RemoveAt(next);
                plan.Moves.Insert(Math.Min(plan.Moves.Count, next + 6), m);
                waitSince = -1;
                return false;
            }
            if (r.Reason == "busy" || r.Reason.StartsWith("too_far")) return Wait(m, r.Reason);
            // Its spot taken (a belt or a building laid since): the nearest free spot within 4 m, as a player would shift it.
            // 22 Nov (rules bot, seed 7: its one ballista against shield husks was blocked and dropped): a rules plan's tower looks 8 m round.
            if (m.Do == "build" && (r.Reason == "blocked" || r.Reason.StartsWith("belt_crosses")))
                foreach (var off in Around(plan.Rules != null && T.FindBuilding(m.Kind) >= 0 && T.Buildings[T.FindBuilding(m.Kind)].Role == BuildingRole.Tower ? 8 : 4))
                {
                    var at = m.At + off;
                    if (Blind(m.Kind, at)) { shiftRefused["blind"] = shiftRefused.GetValueOrDefault("blind") + 1; continue; }
                    var r2 = sim.Apply(new PlaceBuilding(m.Kind, at, m.Rot));
                    if (!r2.Ok) { shiftRefused[r2.Reason] = shiftRefused.GetValueOrDefault(r2.Reason) + 1; continue; }
                    Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Describe(m)} taken, moved to ({at.x:0.#},{at.y:0.#})");
                    m.At = at;
                    if (r2.Reason != Reasons.WalkToBuild && r2.Id != 0) ids[m.Id] = r2.Id;
                    Done++;
                    return Settle(m, null);
                }
            // a free spot round it the pile could not pay yet: wait for the money, as for any move
            var shortOf = shiftRefused.Keys.FirstOrDefault(k => k.StartsWith("not_enough_"));
            if (shortOf != null && plan.Rules != null) { shiftRefused.Clear(); return Wait(m, shortOf); }
            var why = r.Reason + (shiftRefused.Count > 0 ? " (round it: " + string.Join(", ", shiftRefused.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key} {kv.Value}")) + ")" : "");
            shiftRefused.Clear();
            return Settle(m, "skipped: " + why);
        }
        readonly Dictionary<string, int> shiftRefused = new Dictionary<string, int>();

        string lastWait = "";
        /// <summary>
        /// While the next move waits for its price, the following few build moves that the pile can pay now go first (a player builds what
        /// he can afford), with their belts and walls. Upgrades and the fire's growth keep their turn.
        /// </summary>
        void TryAhead()
        {
            for (int i = next + 1; i < Math.Min(plan.Moves.Count, next + 1 + Ahead); i++)
            {
                var m = plan.Moves[i];
                if (early.Contains(m) || m.Do == "upgrade" || m.Do == "grow" || m.Do == "stand") continue;
                if (m.Do == "build" && (LateDay || Blind(m.Kind, m.At))) continue;
                var c = CommandFor(m, out _, out _);
                if (c == null) continue;
                var r = sim.Apply(c);
                if (!r.Ok) continue;
                early.Add(m);
                if (m.Do == "build" && r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[m.Id] = r.Id;
                if (m.Do == "wall" && m.Gate) pendingGates.Add((m.A + m.B) * 0.5f);
                Done++;
                Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Describe(m)} (ahead of its turn)");
                if (m.Do == "link" && m.To == "overflow" && Knows("overflow")) Did("overflow", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Describe(m)}: into the overflow junction (ahead of its turn)");
                return;
            }
        }

        /// <summary>How many moves past a waiting one may go first.</summary>
        public int Ahead = 3;
        /// <summary>PLAN_TRACE=1: a line every 10 s (phase, fire, hero, pile).</summary>
        static readonly bool Trace = Environment.GetEnvironmentVariable("PLAN_TRACE") == "1";
        /// <summary>PLAN_OFF=<concept>,<concept>: those concepts off on top of the bot's file (a test switch; make bots-concepts does it per concept).</summary>
        static readonly HashSet<string> Off = new HashSet<string>((Environment.GetEnvironmentVariable("PLAN_OFF") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
        readonly HashSet<Move> early = new HashSet<Move>();
        readonly Dictionary<Move, int> deferred = new Dictionary<Move, int>();

        bool Wait(Move m, string why)
        {
            if (why != lastWait) { lastWait = why; Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Describe(m)} waits: {why}; pile " + string.Join(" ", St.Pile.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key} {kv.Value}"))); }
            if (waitSince < 0) waitSince = sim.TickCount;
            int limit = m.Do == "grow" || why.StartsWith("locked_") ? plan.GrowWait * 20 : WaitLimit;
            if (sim.TickCount - waitSince > limit) return Settle(m, $"skipped after {limit / 20} s waiting: " + why);
            return false;
        }

        bool Settle(Move m, string? skipped)
        {
            if (skipped != null) { Skipped.Add($"day {St.Clock.Day} {Describe(m)}: {skipped}"); if (m.Id != "") skippedIds.Add(m.Id); }
            next++;
            waitSince = -1;
            return true;
        }

        Command? CommandFor(Move m, out string? wait, out string? skip)
        {
            wait = null; skip = null;
            switch (m.Do)
            {
                case "build":
                    if (obeyed.Add(m)) { Counter(m); if (Camps(m) is string no) { skip = no; return null; } }   // each build move looked at once
                    return new PlaceBuilding(m.Kind, m.At, m.Rot);
                case "stand": standSpot = m.At; return null;
                case "move":
                {
                    // 22 Nov (his lane: the start tower stepped aside so its belt runs on): the building of that kind standing at A goes to At
                    int k = T.FindBuilding(m.Kind);
                    for (int s = 0; s < St.Buildings.High; s++)
                        if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == k && Vec2.Dist(St.Buildings.Items[s].Pos, m.A) < 1.01f) return new MoveBuilding(St.Buildings.Items[s].Id, m.At, m.Rot);
                    skip = $"no {m.Kind} at ({m.A.x:0.#},{m.A.y:0.#})"; return null;
                }
                case "grow": return new GrowHearthfire();
                case "belt": return new PlaceBelt(new List<Vec2>(m.Points ?? new List<Vec2>()));
                case "wall": return new PlaceWall(m.A, m.B, m.Kind);
                case "upgrade":
                    if (!Knows("upgrade")) { skip = "it does not know upgrades"; return null; }
                    if (skippedIds.Contains(m.From)) { skip = m.From + " was never built"; return null; }
                    if (!ids.TryGetValue(m.From, out int uid)) { wait = m.From + " not standing yet"; return null; }
                    return new UpgradeBuilding(uid);
                case "link":
                    if (skippedIds.Contains(m.From) || skippedIds.Contains(m.To)) { skip = "an end was never built"; return null; }
                    int a = End(m.From), b = End(m.To);
                    if (a == 0 || b == 0) { wait = "an end is not standing yet"; return null; }
                    var r = sim.RouteBelt(a, b);   // the rules' own route, as the screen's belt tool and the old bots ask it
                    if (!r.Ok && r.Reason == "no_output" && r.FromJunction) r = sim.RouteBelt(r.OutputTo, b);
                    if (!r.Ok && r.Reason != null && r.Reason.StartsWith("not_enough_")) { wait = r.Reason; return null; }
                    if (!r.Ok) { skip = "no belt path: " + r.Reason; return null; }
                    return new PlaceBelt(new List<Vec2>(r.Points));
                default: skip = "unknown move " + m.Do; return null;
            }
        }

        /// <summary>Whole metre steps around a spot, nearest first, up to r metres (the spot itself left out).</summary>
        static IEnumerable<Vec2> Around(int r)
        {
            var l = new List<Vec2>();
            for (int x = -r; x <= r; x++) for (int y = -r; y <= r; y++) if (x != 0 || y != 0) l.Add(new Vec2(x, y));
            return l.OrderBy(v => v.x * v.x + v.y * v.y);
        }

        /// <summary>Where the build move of a planned id stands in the queue (-1: none, or the fire).</summary>
        int BuildIndex(string id) => id == "fire" ? -1 : plan.Moves.FindIndex(x => x.Do == "build" && x.Id == id);

        int End(string id) => id == "fire" || (id == "overflow" && !Knows("overflow")) ? St.Hearthfire.Id : id == "overflow" ? Overflow() : ids.TryGetValue(id, out int v) ? v : 0;

        /// <summary>22 Nov (his lane): the overflow junction standing nearest the fire (the start set's, the head of the tower lane: the lane
        /// first, the rest into the fire); 0 when none stands.</summary>
        int Overflow()
        {
            int best = 0; float bd = float.MaxValue;
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s) || St.Buildings.Items[s].Wrecked || !T.Buildings[St.Buildings.Items[s].Kind].Overflow) continue;
                float d = Vec2.Dist(St.Buildings.Items[s].Pos, St.Hearthfire.Pos);
                if (d < bd) { bd = d; best = St.Buildings.Items[s].Id; }
            }
            return best;
        }

        /// <summary>A move placed by walking: its building is found by kind and spot once it stands.</summary>
        void ResolveIds()
        {
            for (int e = 0; e < extraCamps.Count; e++)
            {
                if (ids.ContainsKey("extra" + e)) continue;
                int ck = T.FindBuilding("lumber_camp");
                for (int s = 0; s < St.Buildings.High; s++)
                    if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == ck && Vec2.Dist(St.Buildings.Items[s].Pos, extraCamps[e]) < 0.6f) { ids["extra" + e] = St.Buildings.Items[s].Id; break; }
            }
            foreach (var (key, kind, at) in extras)
            {
                if (ids.ContainsKey(key)) continue;
                int xk = T.FindBuilding(kind);
                for (int s = 0; s < St.Buildings.High; s++)
                    if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == xk && Vec2.Dist(St.Buildings.Items[s].Pos, at) < 1.2f) { ids[key] = St.Buildings.Items[s].Id; break; }   // a wide building's spot is its middle
            }
            for (int i = 0; i < plan.Moves.Count; i++)
            {
                if (i >= next && !early.Contains(plan.Moves[i])) continue;
                var m = plan.Moves[i];
                if (m.Do != "build" || m.Id == "" || ids.ContainsKey(m.Id) || skippedIds.Contains(m.Id)) continue;
                int k = T.FindBuilding(m.Kind);
                for (int s = 0; s < St.Buildings.High; s++)
                {
                    if (!St.Buildings.IsAlive(s)) continue;
                    var x = St.Buildings.Items[s];
                    if (x.Kind == k && Vec2.Dist(x.Pos, m.At) < 0.6f) { ids[m.Id] = x.Id; break; }
                }
            }
        }

        readonly List<Vec2> pendingGates = new List<Vec2>();

        /// <summary>By day: ruins of the plan rebuilt, gates made on their standing lines, broken wall lines laid again over the gaps.</summary>
        static readonly Dictionary<string, string> FocusOf = new Dictionary<string, string> { ["arrow_tower"] = "ranged", ["volley_tower"] = "lowest_hp", ["ballista_mast"] = "strongest" };
        readonly Dictionary<int, string> focusRule = new Dictionary<int, string>();

        /// <summary>The kinds the coming night sends (the game's own preview, as the player reads it by day).</summary>
        HashSet<string> Coming() => new HashSet<string>(St.NextNight.Where(g => g.Count > 0).Select(g => g.Kind));

        /// <summary>
        /// 21 Nov (night6-jump: night 8 was lost to shield husks and the rift mother): what a ballista or catapult shoots first, by the coming
        /// night and the game's counters. Ballista: shield husks (it alone pierces their dome), then rams, then any boss. Catapult: bosses.
        /// </summary>
        string CounterFocus(string kind, int id)
        {
            if (kind == "catapult") return "boss";
            var c = Coming();
            // night 9 (skeleton catapults throw runners over the walls and break towers from 22 m; arrow towers cannot reach them): the
            // ballistas share the coming threats in turn, the boss among them when one comes, so none is left unanswered.
            var threats = new[] { "shield_husk", "skeleton_catapult", "ram_carrier" }.Where(c.Contains).ToList();
            if (threats.Count == 0) return "boss";
            if (St.NextNight.Any(g => g.Boss && g.Count > 0)) threats.Add("boss");
            var mine = ids.Values.Distinct().Where(i => St.Buildings.TryResolve(i, out int s) && T.Buildings[St.Buildings.Items[s].Kind].Name == "ballista_mast").OrderBy(i => i).ToList();
            int at = Math.Max(0, mine.IndexOf(id));
            return threats[at % threats.Count];
        }

        readonly Dictionary<int, int> relinkedOnDay = new Dictionary<int, int>();
        readonly Dictionary<int, int> standingSince = new Dictionary<int, int>();
        readonly HashSet<int> campFor = new HashSet<int>();
        readonly Dictionary<int, int> relinkTries = new Dictionary<int, int>(), hungrySeconds = new Dictionary<int, int>();
        readonly List<Vec2> extraCamps = new List<Vec2>();
        public int Relinks;

        /// <summary>
        /// Concept "belts". A sensible player's fix (21 Nov, the sense rules): a camp or maker of ours with nowhere to send its goods gets a belt to a hungry
        /// tower within 20 m, else to the fire; 15 s after it stands (its own planned belt first), then every 30 s, the path asked of the rules.
        /// </summary>
        void Belts()
        {
            if (!Knows("belts")) return;
            var hungry = new List<(int id, Vec2 at)>();
            var stuck = new List<(int id, Vec2 at)>();
            // with needs (a Scorer) belts are an optimising loop over every building of ours, the start set too (test optimise belts-with-every-need-off)
            foreach (var id in plan.Scorer == null ? ids.Values.ToList() : AllBuildingIds())
            {
                if (!St.Buildings.TryResolve(id, out int s)) continue;
                var b = St.Buildings.Items[s];
                if (b.Wrecked || b.Rising || PlanStillLaid(b.Pos)) continue;   // a frame still rising, or a plan's building before its belts, has no belt yet by right
                if (!standingSince.TryGetValue(id, out int since)) { standingSince[id] = sim.TickCount; continue; }
                if (sim.TickCount - since < (plan.Scorer != null ? 3 : 15) * SimTime.TicksPerSecond) continue;   // its own planned belt may still be coming (with needs there is none: join at once)
                sim.World.LightOfId(id, out var why);
                var role = T.Buildings[b.Kind].Role;
                if (role == BuildingRole.Tower && (why == LightReason.EmptyShots || why == LightReason.NoBelt)) hungry.Add((id, b.Pos));
                if ((role == BuildingRole.Extractor || role == BuildingRole.Refiner || role == BuildingRole.Unloader) && (why == LightReason.NoBelt || (why == LightReason.OutputFull && b.OutWayCount == 0))) stuck.Add((id, b.Pos));
            }
            // A hungry tower with no stuck camp near to give it wood: a new camp on the nearest trees within 15 m (once per tower); the
            // belt follows by the rule above once the camp stands.
            if (Knows("depot")) Depot(hungry, stuck);
            foreach (var (tid, tat) in hungry)
            {
                // with needs (a Scorer) a tower's supply is its line's: no camp a tower (his "otherwise it rapidly becomes madness")
                if (plan.Scorer != null || campFor.Contains(tid) || stuck.Any(c => Vec2.Dist(c.at, tat) <= 20)) continue;
                campFor.Add(tid);
                if (NewCampNear(tat, "a hungry tower")) Did("belts", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a camp for the hungry tower at ({tat.x:0},{tat.y:0})");
            }
            // A tower empty for three minutes of daylight, after its camp was tried, is taken down: a sensible player stops paying for it.
            foreach (var (tid, tat) in hungry)
            {
                hungrySeconds[tid] = hungrySeconds.GetValueOrDefault(tid) + 5;
                // with needs the red watch does this for every kind (PlanBot.Needs.Economy.cs)
                if (plan.Scorer == null && hungrySeconds[tid] >= 180 && sim.Apply(new Remove(tid)).Ok) { TakenDown++; Did("belts", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a tower at ({tat.x:0},{tat.y:0}) empty for 3 minutes of day: taken down"); }
            }
            foreach (var k in hungrySeconds.Keys.ToList()) if (!hungry.Any(h => h.id == k)) hungrySeconds.Remove(k);
            foreach (var (id, at) in stuck)
            {
                if (relinkedOnDay.TryGetValue(id, out int d) && sim.TickCount - d < 30 * SimTime.TicksPerSecond) continue;
                relinkedOnDay[id] = sim.TickCount;
                relinkTries[id] = relinkTries.GetValueOrDefault(id) + 1;
                if (relinkTries[id] > 3)
                {   // three tries, no belt anywhere: taken down
                    if (sim.Apply(new Remove(id)).Ok) { TakenDown++; Did("belts", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a camp or maker at ({at.x:0},{at.y:0}) has no belt anywhere: taken down"); }
                    continue;
                }
                bool unloader = St.Buildings.TryResolve(id, out int us) && T.Buildings[St.Buildings.Items[us].Kind].Role == BuildingRole.Unloader;
                // with needs: his "1 belt per use case won't do ... merge them": a stuck camp or maker joins the nearest junction of a belt
                // network standing within JoinReach before any belt of its own to the fire
                if (plan.Scorer != null && !unloader && JoinNearest(id, at)) { Relinks++; relinkTries.Remove(id); continue; }
                // only a tower that takes what this maker gives (a stuck sawmill was belted to a hungry tower: test optimise wrong-goods-cleared)
                var goods = St.Buildings.TryResolve(id, out int gs) ? GoodsOf(sim, St.Buildings.Items[gs]).ToList() : new List<int>();
                var targets = hungry.Where(h => Vec2.Dist(h.at, at) <= (unloader ? 30 : 20) && (goods.Count == 0 || (St.Buildings.TryResolve(h.id, out int hs) && goods.All(g => Takes(T.Buildings[St.Buildings.Items[hs].Kind], g))))).OrderBy(h => Vec2.Dist(h.at, at)).Select(h => h.id);
                foreach (var to in unloader ? targets : targets.Append(St.Hearthfire.Id))   // wood from the pile back into the fire is no use
                {
                    var r = sim.RouteBelt(id, to);
                    if (!r.Ok || !LayBelt(new List<Vec2>(r.Points), id).Ok) continue;
                    Relinks++; relinkTries.Remove(id);
                    Did("belts", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a stuck {T.Buildings[St.Buildings.Items[St.Buildings.TryResolve(id, out int ss) ? ss : 0].Kind].Name} at ({at.x:0},{at.y:0}) belted to {(to == St.Hearthfire.Id ? "the fire" : "a hungry tower")}");
                    hungry.RemoveAll(h => h.id == to);
                    break;
                }
            }
        }

        /// <summary>
        /// 21 Nov (night6-jump: a ballista put up on day 2 saw no road and was taken down 7 s later): a tower of this kind at this spot would
        /// reach and see no road point (the rules' own reach and sight, asked of a tower that is not built). Not a tower: false.
        /// </summary>
        bool Blind(string kind, Vec2 at)
        {
            int k = T.FindBuilding(kind);
            if (k < 0 || T.Buildings[k].Role != BuildingRole.Tower || !Knows("sight")) return false;
            return !SenseRules.SeesRoad(sim, new Building { Kind = k, Pos = at }, Live);
        }

        int depotId, depotTick = -100000;
        Vec2 depotAt;

        /// <summary>
        /// 21 Nov (night6-jump: night 7 lost with 3311 tower-seconds of empty towers and thousands of wood in the pile): by day every tower
        /// fills up and looks fed, then in a fight it shoots faster than one lumber camp brings wood, and runs dry. A player feeds his towers
        /// from the pile: one storehouse by the towers (the free spot 5 to 16 m from the fire, 5 m or more off the road, nearest the towers), then unloaders against it set to
        /// wood, one each 10 s until there is one for every two towers (16 at most; another storehouse when one has no room left), each belted straight to the nearest tower no unloader
        /// feeds yet. Needs 150 wood in the pile; nothing new late in the day.
        /// </summary>
        void Depot(List<(int id, Vec2 at)> hungry, List<(int id, Vec2 at)> stuck)
        {
            foreach (var kv in ids)   // an unloader placed by a walk gets its wood once it stands
                if (kv.Key.StartsWith("unloader") && unloaderSet.Add(kv.Value) && !sim.Apply(new SetUnloaderItem(kv.Value, St.ItemIndex("wood"))).Ok) unloaderSet.Remove(kv.Value);
            if (ids.TryGetValue("depot", out int placed)) depotId = placed;
            var towers = new List<(int id, Vec2 at)>();
            foreach (var id in ids.Values.Distinct())
                if (St.Buildings.TryResolve(id, out int ts) && !St.Buildings.Items[ts].Wrecked && St.IsTower(St.Buildings.Items[ts])) towers.Add((id, St.Buildings.Items[ts].Pos));
            // each standing unloader with no belt out: a belt to the nearest tower no unloader feeds yet
            foreach (var kv in ids.Where(k => k.Key.StartsWith("unloader")).ToList())
            {
                if (!St.Buildings.TryResolve(kv.Value, out int us)) continue;
                var u = St.Buildings.Items[us];
                if (u.Rising || u.Wrecked || u.OutWayCount > 0) continue;
                foreach (var t in towers.Where(t => !fedByUnloader.Contains(t.id)).OrderBy(t => Vec2.Dist(t.at, u.Pos)))
                {
                    var r = sim.RouteBelt(kv.Value, t.id);
                    if (!r.Ok || !LayBelt(new List<Vec2>(r.Points)).Ok) continue;
                    fedByUnloader.Add(t.id);
                    Did("depot", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s unloader at ({u.Pos.x:0.#},{u.Pos.y:0.#}) belted to the tower at ({t.at.x:0},{t.at.y:0})");
                    break;
                }
            }
            depotWants = towers.Count > 2 * Unloaders && Unloaders < 16 && depotId > 0 && St.Buildings.TryResolve(depotId, out int dws) && !St.Buildings.Items[dws].Rising;
            if (LateDay || St.Clock.Phase != Phase.Day || sim.TickCount - depotTick < 10 * SimTime.TicksPerSecond) return;
            if (towers.Count <= 2 * Unloaders || Unloaders >= 16 || St.PileByItem[St.ItemIndex("wood")] < 150) return;
            depotTick = sim.TickCount;
            if (depotId == -1) return;   // walking there to build it
            if (depotId == 0 || !St.Buildings.TryResolve(depotId, out int ds) || St.Buildings.Items[ds].Wrecked)
            {
                if (depotId != 0) { extras.RemoveAll(x => x.key == "depot"); ids.Remove("depot"); }
                if (depotFull) { extras.RemoveAll(x => x.key == "depot"); ids.Remove("depot"); depotFull = false; }
                depotId = 0;
                var fire = St.Hearthfire.Pos;
                var mid = new Vec2(towers.Average(h => h.at.x), towers.Average(h => h.at.y));
                var road = new List<Vec2>();
                foreach (var r in St.EnemyRoad) if (Live == null || Live.Contains(r.RiftId)) road.AddRange(r.Points);
                var spots = new List<Vec2>();
                for (int x = -16; x <= 16; x++)
                    for (int y = -16; y <= 16; y++)
                    {
                        var at = new Vec2((float)Math.Round(fire.x) + x, (float)Math.Round(fire.y) + y);
                        float d = Vec2.Dist(at, fire);
                        if (d < 5 || d > 16 || road.Any(q => Vec2.DistSq(q, at) < 25)) continue;
                        spots.Add(at);
                    }
                foreach (var at in spots.OrderBy(p => Vec2.Dist(p, mid)))
                {
                    var c = sim.Check(new PlaceBuilding("storehouse", at, 0));
                    if (!c.Ok && c.Reason != Reasons.WalkToBuild) { refused[c.Reason] = refused.GetValueOrDefault(c.Reason) + 1; continue; }
                    var r = sim.Apply(new PlaceBuilding("storehouse", at, 0));
                    if (!r.Ok) { refused[r.Reason] = refused.GetValueOrDefault(r.Reason) + 1; continue; }
                    extras.Add(("depot", "storehouse", at));
                    depotAt = at;
                    if (r.Reason != Reasons.WalkToBuild && r.Id != 0) { depotId = r.Id; ids["depot"] = r.Id; } else depotId = -1;
                    Did("depot", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s towers to feed: a storehouse at ({at.x:0},{at.y:0}) to feed them from the pile");
                    break;
                }
                if (depotId == 0 && refused.Count > 0) { Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s no spot for a storehouse: " + string.Join(", ", refused.Select(kv => $"{kv.Key} {kv.Value}"))); refused.Clear(); }
                return;
            }
            if (St.Buildings.Items[ds].Rising) return;
            bool placedOne = false;
            foreach (var off in Around(4))
                foreach (int rot in new[] { 0, 90 })
                {
                    var at = depotAt + off;
                    var r = sim.Apply(new PlaceBuilding("unloader", at, rot));
                    if (!r.Ok) continue;
                    string key = "unloader" + Unloaders++;
                    extras.Add((key, "unloader", at));
                    if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                    Did("depot", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s towers to feed: an unloader of wood at ({at.x:0.#},{at.y:0.#})");
                    placedOne = true;
                    return;
                }
            // no room left around this storehouse (and not short of planks): the next round puts up another one
            if (!placedOne && St.PileByItem[St.ItemIndex("plank")] >= 25) { depotFull = true; depotId = 0; extras.RemoveAll(x => x.key == "depot"); ids.Remove("depot"); Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s towers to feed: no room for an unloader by the storehouse, another storehouse next"); }
        }
        bool depotFull;
        readonly HashSet<int> fedByUnloader = new HashSet<int>();
        /// <summary>The depot still wants unloaders: planks go to it before tower upgrades.</summary>
        bool depotWants;
        readonly Dictionary<string, int> refused = new Dictionary<string, int>();
        public int Unloaders;
        readonly HashSet<int> unloaderSet = new HashSet<int>();

        /// <summary>For each target, the buildings this bot belted into it (their belts are the trunk a new feeder may join).</summary>
        readonly Dictionary<int, List<int>> feeders = new Dictionary<int, List<int>>();
        List<int> Fed(int to) => feeders.TryGetValue(to, out var l) ? l : feeders[to] = new List<int>();

        /// <summary>
        /// 22 Nov (his "the bot should optimise one belt ... he could use just 1 or at least just a few", SenseRules "trunk"): a belt into a
        /// target that already gets one from this bot joins that belt instead, by a junction on the tile of it nearest the new feeder, when
        /// that belt is shorter than its own way in. The junction is taken back when no belt reaches it.
        /// </summary>
        bool Junctions(Move m)
        {
            int from = End(m.From), to = End(m.To);
            if (from == 0 || to == 0 || !feeders.TryGetValue(to, out var before) || !St.Buildings.TryResolve(from, out int fs)) return false;
            var fromAt = St.Buildings.Items[fs].Pos;
            var direct = sim.RouteBelt(from, to);
            int directLen = direct.Ok ? direct.Points.Count : int.MaxValue;
            var cells = new List<int>(); var junctions = new List<int>();
            foreach (int f in before.Where(f => St.Buildings.TryResolve(f, out _))) sim.World.OutputNetwork(f, junctions, cells);
            var grid = sim.World.Grid;
            foreach (int cell in cells.Distinct().OrderBy(c => Vec2.Dist(grid.CellCentre(c), fromAt)).Take(6))
            {
                var at = grid.CellCentre(cell);
                if (Vec2.Dist(at, fromAt) + 2 >= directLen) break;
                if (sim.World.TouchesJunction(cell)) continue;
                var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0));
                if (!j.Ok || j.Id == 0) continue;
                var r = sim.RouteBelt(from, j.Id);
                if (r.Ok && r.Points.Count < directLen && LayBelt(new List<Vec2>(r.Points), from).Ok)
                {
                    before.Add(from);
                    Did("junctions", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Describe(m)} joins the trunk at ({at.x:0},{at.y:0}): {r.Points.Count} pieces, not {(directLen == int.MaxValue ? "none" : directLen.ToString())}");
                    return true;
                }
                sim.Apply(new Remove(j.Id));
            }
            return false;
        }

        readonly HashSet<Move> obeyed = new HashSet<Move>();
        /// <summary>
        /// Concept "counter" on a build move (22 Nov, his rules after the strong bot's replay; SenseRules "counter"): a ballista (a tower that
        /// pierces domes) before any tank comes by the next night is built as the volley tower (the tower that aims at the thickest group)
        /// instead; any other tower is the volley tower when a crowd of runners comes tonight and none stands.
        /// </summary>
        void Counter(Move m)
        {
            int k = T.FindBuilding(m.Kind);
            if (!Knows("counter") || k < 0) return;
            var bk = (GameBuildingKind)T.Buildings[k];
            if (bk.Role != BuildingRole.Tower) return;
            int v = Enumerable.Range(0, T.Buildings.Count).FirstOrDefault(i => T.Buildings[i].Role == BuildingRole.Tower && T.Buildings[i].AimDensest && !T.Buildings[i].Retired, -1);
            if (v < 0) return;
            if (bk.PiercesDome && !SenseRules.TankBy(sim, St.Clock.Day + 1))
            {
                keyConcept[m.Id] = "counter"; Did("counter", $"day {St.Clock.Day} {m.Kind} for {m.Id}: no tank comes yet, a {T.Buildings[v].Name} instead"); m.Kind = T.Buildings[v].Name;
            }
            else if (!bk.AimDensest && Standing(T.Buildings[v].Name) == 0 && SenseRules.RunnerNight(sim, St.Clock.Day))
            {
                keyConcept[m.Id] = "counter"; Did("counter", $"day {St.Clock.Day} {m.Kind} for {m.Id}: runners come and no volley tower stands, a {T.Buildings[v].Name} instead"); m.Kind = T.Buildings[v].Name;
            }
        }

        /// <summary>
        /// Concept "camps" on a build move (his rules "safe" and "grove"): a lumber camp within an archer's shot of the road before the walls,
        /// or with fewer than 3.5 trees of its own, moves to the safe spot with enough trees nearest it within 12 m (20 m for trees alone);
        /// none: not built at all. Returns why it is not built, else null.
        /// </summary>
        string? Camps(Move m)
        {
            if (!Knows("camps") || m.Kind != "lumber_camp") return null;
            var bk = T.Buildings[T.FindBuilding(m.Kind)];
            float reach = SenseRules.ArcherReach(sim);
            var open = SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), Live);
            var trees = SenseRules.Trees(sim, true);
            float share = SenseRules.GroveShare(m.At, trees, SenseRules.Camps(sim), bk.WorkRadius);
            bool rich = share >= SenseRules.TreesPerCamp - 0.01f;
            if (rich && SenseRules.CampSafe(m.At, open, reach)) return null;
            var to = SenseRules.SafeCampSpot(sim, m.At, 12, SenseRules.TreesPerCamp, open, reach, trees)
                     ?? (rich ? null : SenseRules.SafeCampSpot(sim, m.At, 20, SenseRules.TreesPerCamp, new List<Vec2>(), 0, trees));
            if (to is Vec2 p)
            {
                keyConcept[m.Id] = "camps";
                Did("camps", $"day {St.Clock.Day} camp {m.Id} at ({m.At.x:0},{m.At.y:0}) {(rich ? "is in archer range" : $"has {share:0.#} trees of its own")}: moved to ({p.x:0},{p.y:0})");
                m.At = p;
                return null;
            }
            return rich ? null : $"no grove with {SenseRules.TreesPerCamp:0.#} trees of its own within 20 m (his grove rule)";
        }

        /// <summary>A lumber camp on the nearest trees within 15 m of a tower, for it; the stuck camp rule belts it to the tower once it stands.</summary>
        bool NewCampNear(Vec2 tat, string why)
        {
            var spots = new List<Vec2>();
            for (int s = 0; s < St.Nodes.High; s++)
            {
                if (!St.Nodes.IsAlive(s)) continue;
                var n = St.Nodes.Items[s];
                if (n.Kind < 0 || n.Remaining < 1 || St.NodeKindName(n.Kind) != "woods" || Vec2.Dist(n.Pos, tat) > 15) continue;
                spots.Add(new Vec2((float)Math.Round(n.Pos.x), (float)Math.Round(n.Pos.y)));
            }
            // 22 Nov (his rule "safe"): spots out of an archer's shot of the road before the walls first, then the nearest
            float reach = SenseRules.ArcherReach(sim);
            var open = SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), Live);
            var groves = SenseRules.Trees(sim, true); var camps = SenseRules.Camps(sim); float radius = T.Buildings[T.FindBuilding("lumber_camp")].WorkRadius;
            foreach (var p in spots.Where(p => !Knows("camps") || SenseRules.GroveShare(p, groves, camps, radius) >= SenseRules.TreesPerCamp - 0.01f).OrderBy(p => SenseRules.CampSafe(p, open, reach) ? 0 : 1).ThenBy(p => Vec2.Dist(p, tat)))
            {
                var r = sim.Apply(new PlaceBuilding("lumber_camp", p, 0));
                if (!r.Ok) continue;
                Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s {why} at ({tat.x:0},{tat.y:0}): new camp at ({p.x:0},{p.y:0})");
                extraCamps.Add(p);
                return true;
            }
            return false;
        }

        readonly HashSet<int> sightChecked = new HashSet<int>();
        public int TakenDown;

        List<int> AllBuildingIds()
        {
            var l = new List<int>();
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s)) l.Add(St.Buildings.Items[s].Id);
            return l;
        }

        /// <summary>Concept "sight": a tower of ours that stands and reaches no road point it can see is taken down (its price partly back), once.</summary>
        void Sight()
        {
            if (!Knows("sight")) return;
            foreach (var kv in ids.ToList())
            {
                if (sightChecked.Contains(kv.Value) || !St.Buildings.TryResolve(kv.Value, out int s)) continue;
                var b = St.Buildings.Items[s];
                if (b.Wrecked || b.Rising || !St.IsTower(b)) continue;
                sightChecked.Add(kv.Value);
                if (SenseRules.SeesRoad(sim, b, Live)) continue;
                if (sim.Apply(new Remove(kv.Value)).Ok) { TakenDown++; Did("sight", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {T.Buildings[b.Kind].Name} at ({b.Pos.x:0},{b.Pos.y:0}) sees no road: taken down"); }
            }
        }

        /// <summary>
        /// Concept "grow" (21 Nov, sense: spends what it gathers): the plan done and 300 wood or more in the pile by day, the fire's next level.
        /// </summary>
        void Grow()
        {
            if (!Knows("grow") || (St.Clock.Phase != Phase.Day && plan.Scorer == null) || next < plan.Moves.Count || St.PileByItem[St.ItemIndex("wood")] < 300) return;
            if (sim.Apply(new GrowHearthfire()).Ok) { grewAt = sim.TickCount; Did("grow", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s spare wood: the fire grows to level {St.Hearthfire.Level}"); }
        }
        int grewAt = -1;

        /// <summary>
        /// Concept "upgrade" by day, one step a 5 s round (the plan's own upgrade moves are this concept too): while the next move waits on
        /// anything but planks (21 Nov, night6-jump: dusk 4 with 220 planks in the pile while the plan waited on stone), planks over 60 into
        /// the next step of a standing tower, lowest first; the plan done, 300 wood or more and the fire not growing this round, the standing
        /// tower on its lowest material.
        /// </summary>
        void Upgrade()
        {
            if (!Knows("upgrade") || (St.Clock.Phase != Phase.Day && plan.Scorer == null)) return;
            if (plan.Scorer != null) { UpgradeNeed(); return; }   // the brain asked: act or say why (PlanBot.Needs.Economy.cs)
            if (next < plan.Moves.Count)
            {
                if (waitSince < 0 || lastWait.Contains("plank") || depotWants) return;
                int pi = St.ItemIndex("plank");
                if (pi < 0 || St.PileByItem[pi] < 60) return;
                foreach (var id in ids.Values.OrderBy(i => St.Buildings.TryResolve(i, out int s) ? sim.World.TierCount(i) : 99))
                {
                    if (!St.Buildings.TryResolve(id, out int s) || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Rising || !St.IsTower(St.Buildings.Items[s])) continue;
                    if (sim.Apply(new UpgradeBuilding(id)).Ok) { Credit.Touched(id, "upgrade"); Did("upgrade", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s spare planks while waiting: tower at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) upgraded"); return; }
                }
                return;
            }
            if (St.PileByItem[St.ItemIndex("wood")] < 300 || grewAt == sim.TickCount || (Knows("grow") && sim.Check(new GrowHearthfire()).Ok)) return;
            foreach (var id in ids.Values.OrderBy(i => St.Buildings.TryResolve(i, out int s) ? St.Buildings.Items[s].Material : 99))
            {
                if (!St.Buildings.TryResolve(id, out int s) || St.Buildings.Items[s].Wrecked || !St.IsTower(St.Buildings.Items[s])) continue;
                if (sim.Apply(new UpgradeBuilding(id)).Ok) { Credit.Touched(id, "upgrade"); Did("upgrade", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s spare wood: tower at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) upgraded"); return; }
            }
        }

        readonly List<(string key, string kind, Vec2 at)> extras = new List<(string, string, Vec2)>();
        int spareTowerTick = -100000;

        /// <summary>
        /// Concept "spare" while the plan runs. 21 Nov (night6-jump: towers cost wood only and eat wood, yet the bot met night 4 with 7 towers and over 1000 wood): by day, with
        /// 300 wood or more in the pile and the next move not waiting for wood, one more tower every 10 s (every other one a volley tower when
        /// 30 planks are spare, else an arrow tower), on a spot 3 to 7 m from a
        /// standing tower of ours where it sees the road; high ground first (the dragon walks the low road and burns what is beside it), then
        /// nearest the fire. The hungry tower rule then gives it a camp and a belt.
        /// </summary>
        void Spare()
        {
            if (!Knows("spare") || next >= plan.Moves.Count) return;
            if (LateDay || St.Clock.Phase != Phase.Day || sim.TickCount - spareTowerTick < 10 * SimTime.TicksPerSecond) return;
            if (waitSince >= 0 && lastWait.Contains("wood")) return;
            if (St.PileByItem[St.ItemIndex("wood")] < 300) return;
            // every other one a volley tower (a crowd of runners is its job) when 30 planks are spare
            string kind = SpareTowers % 2 == 1 && St.PileByItem[St.ItemIndex("plank")] >= 30 ? "volley_tower" : "arrow_tower";
            // the coming night's counters first: husks, rams and skeleton catapults want ballistas (one per two of them, at least two)
            var coming = St.NextNight.Where(g => g.Kind == "shield_husk" || g.Kind == "ram_carrier" || g.Kind == "skeleton_catapult").Sum(g => g.Count);
            if (Knows("counter") && coming > 0 && St.PileByItem[St.ItemIndex("plank")] >= 10 && Standing("ballista_mast") < Math.Max(2, (coming + 1) / 2)) kind = "ballista_mast";
            int k = T.FindBuilding(kind);
            var fire = St.Hearthfire.Pos;
            var spots = new List<(Vec2 at, bool high, float d)>();
            foreach (var id in ids.Values)
            {
                if (!St.Buildings.TryResolve(id, out int s) || St.Buildings.Items[s].Wrecked || !St.IsTower(St.Buildings.Items[s])) continue;
                var c = St.Buildings.Items[s].Pos;
                for (int x = -7; x <= 7; x++)
                    for (int y = -7; y <= 7; y++)
                    {
                        float r = (float)Math.Sqrt(x * x + y * y);
                        if (r < 3 || r > 7) continue;
                        var at = new Vec2((float)Math.Round(c.x) + x, (float)Math.Round(c.y) + y);
                        float d = Vec2.Dist(at, fire);
                        if (d < 5 || d > 30 || Blind(kind, at)) continue;
                        var probe = new Building { Kind = k, Pos = at };
                        float reach = sim.World.TowerReach(probe);
                        spots.Add((at, sim.World.HighestReach(probe, reach) > reach, d));
                    }
            }
            spareTowerTick = sim.TickCount;
            foreach (var sp in spots.OrderByDescending(v => v.high).ThenBy(v => v.d))
            {
                var r = sim.Apply(new PlaceBuilding(kind, sp.at, 0));
                if (!r.Ok) continue;
                string key = "spare" + extras.Count;
                extras.Add((key, kind, sp.at));
                if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                SpareTowers++;
                Did("spare", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s spare wood: {kind.Replace('_', ' ')} at ({sp.at.x:0},{sp.at.y:0}){(sp.high ? " on high ground" : "")}");
                return;
            }
        }
        public int SpareTowers;
        int Standing(string kind)
        {
            int k = T.FindBuilding(kind), n = 0;
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == k && !St.Buildings.Items[s].Wrecked) n++;
            return n;
        }
        /// <summary>The rifts that send monsters on this map (SenseRules.LiveRifts); null: every road counts.</summary>
        public ICollection<int>? Live;

        int burnNight, stoneTick = -100000;
        /// <summary>
        /// 22 Nov (his "from night 7 or 8 stone becomes mandatory", SenseRules "stone"): from the day before the first night a monster that
        /// burns wood comes, by day, one step every 3 s the pile can pay (concept "stone"): a wooden wall piece up one kind (plank, then
        /// stone), else a tower that has a stone step up to it.
        /// </summary>
        void Stone()
        {
            if (!Knows("stone") || St.Clock.Phase != Phase.Day || sim.TickCount - stoneTick < 3 * SimTime.TicksPerSecond) return;
            if (burnNight == 0) burnNight = SenseRules.BurnNight(sim);
            if (St.Clock.Day < burnNight - 1) return;
            stoneTick = sim.TickCount;
            var w = sim.World;
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s)) continue;
                var wall = w.Walls.items[s]; var wk = T.Walls[wall.Kind];
                if (wk.Material != Materials.Wood) continue;
                foreach (int up in Enumerable.Range(0, T.Walls.Count).Where(i => !T.Walls[i].Retired && T.Walls[i].Level >= wk.Level && i != wall.Kind).OrderBy(i => T.Walls[i].Level))
                    if (sim.Apply(new PlaceWall(wall.From, wall.To, T.Walls[up].Name)).Ok) { Did("stone", $"day {St.Clock.Day} wall at ({wall.From.x:0},{wall.From.y:0}) up to {T.Walls[up].Name}"); return; }
            }
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s]; var bk = T.Buildings[b.Kind];
                if (b.Wrecked || b.Rising || bk.Role != BuildingRole.Tower || b.Material != Materials.Wood || bk.Tiers == null || !bk.Tiers.Any(x => x.Material == Materials.Stone)) continue;
                if (sim.Apply(new UpgradeBuilding(b.Id)).Ok) { Credit.Touched(b.Id, "stone"); Did("stone", $"day {St.Clock.Day} {bk.Name} at ({b.Pos.x:0},{b.Pos.y:0}) up a step for stone"); return; }
            }
        }
        int arrowsTick = -100000;
        /// <summary>Concept "stonearrows": from the day before the first wood burners, by day, every 3 s, an unloader of ours onto the best ammo the pile holds 30 of (stone arrows).</summary>
        void StoneArrows()
        {
            if (!Knows("stonearrows") || St.Clock.Phase != Phase.Day || sim.TickCount - arrowsTick < 3 * SimTime.TicksPerSecond) return;
            if (burnNight == 0) burnNight = SenseRules.BurnNight(sim);
            if (St.Clock.Day < burnNight - 1) return;
            arrowsTick = sim.TickCount;
            int best = -1;
            for (int i = 0; i < T.ItemLevel.Length && i < St.PileByItem.Length; i++)
                if (T.ItemLevel[i] >= 2 && St.PileByItem[i] >= 30 && T.Items[i].Contains("arrow") && (best < 0 || T.ItemLevel[i] > T.ItemLevel[best])) best = i;
            if (best < 0) return;
            foreach (var kv in ids.Where(k => k.Key.StartsWith("unloader")))
                if (stoneUnloaders.Add(kv.Value) && sim.Apply(new SetUnloaderItem(kv.Value, best)).Ok) { Did("stonearrows", $"day {St.Clock.Day} unloader {kv.Key} onto {T.Items[best]}"); return; }
        }
        readonly HashSet<int> stoneUnloaders = new HashSet<int>();

        /// <summary>
        /// The plan's wrecked buildings rebuilt, every second before any new move (22 Nov, card night-repair: a camp wrecked by day stood
        /// wrecked into the night because each new tower took the wood first). True when one waits for the pile: the new moves wait too.
        /// Concept "rebuild", with ReplaceLost.
        /// </summary>
        bool RebuildWrecks()
        {
            bool waits = false;
            foreach (var id in ids.Values)
            {
                if (!St.Buildings.TryResolve(id, out int s) || !St.Buildings.Items[s].Wrecked) continue;
                var before = St.PileByItem[St.ItemIndex("wood")];
                var rb = AskRebuild(id, s);
                if (rb.Ok) rb = sim.Apply(new Rebuild(id));
                if (rb.Ok) { WoodSpentRebuilding += Math.Max(0, before - St.PileByItem[St.ItemIndex("wood")]); Credit.Touched(id, "rebuild"); Did("rebuild", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the wrecked {T.Buildings[St.Buildings.Items[s].Kind].Name} at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) rebuilt"); }
                else { if ((rb.Reason ?? "").StartsWith("not_enough")) waits = true; if (rebuildRefused.Add((id, St.Clock.Day, rb.Reason ?? ""))) Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s rebuild of {T.Buildings[St.Buildings.Items[s].Kind].Name} at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) refused {rb.Reason}"); }
            }
            return waits;
        }

        readonly Dictionary<Command, (Asked asked, Result answer)> answers = new Dictionary<Command, (Asked, Result)>();
        /// <summary>What the game's answer to a rebuild or a mend depends on: the pile, the phase, the hero's place and life, the layout (an outpost's circle), the fire's level, the thing's own life, an enemy on it.</summary>
        sealed record Asked(string Pile, Phase Phase, int Day, Vec2 Hero, string HeroState, int Layout, int Level, float Hp, float MaxHp, bool OnIt);
        /// <summary>
        /// The game's answer to a rebuild or a mend, before it is ordered (24 Nov, his record of night 8: 4,182 of 5,228 refused orders were the same wrecks
        /// ordered again every second): a thing out of reach or short of its price is asked again only when something that answer depends on changed. Any
        /// other answer is asked each time.
        /// </summary>
        Result AskFirst(Command c, float hp, float maxHp, bool onIt = false)
        {
            var now = new Asked(string.Join(",", St.PileByItem.ToArray()), St.Clock.Phase, St.Clock.Day, St.Hero.Pos, St.Hero.State.ToString(), sim.World.LayoutVersion, St.Hearthfire.Level, hp, maxHp, onIt);
            if (answers.TryGetValue(c, out var had) && had.asked == now) return had.answer;
            var r = sim.Check(c);
            if (!r.Ok && ((r.Reason ?? "").StartsWith("too_far") || (r.Reason ?? "").StartsWith("not_enough"))) answers[c] = (now, r); else answers.Remove(c);
            return r;
        }
        Result AskRebuild(int id, int slot)
        {
            ref readonly var b = ref sim.World.Buildings.items[slot]; var en = sim.World.Enemies; bool onIt = false;
            for (int e = 0; e < en.High && !onIt; e++) onIt = en.IsAlive(e) && Math.Abs(en.x[e] - b.Pos.x) <= b.Half && Math.Abs(en.y[e] - b.Pos.y) <= b.Half;
            return AskFirst(new Rebuild(id), b.Hp, b.MaxHp, onIt);
        }

        /// <summary>
        /// Concept "aim": his focus habits on each tower of ours (19 Nov, StyleBase): volley towers the weakest, arrow towers the archers (his
        /// 22 Nov snipers); 21 Nov (night6-jump): the ballista reads the coming night (CounterFocus, concept "counter"; without it, the boss).
        /// </summary>
        void Aim()
        {
            if (!Knows("aim")) return;
            // every tower standing, the map's own too; his picks (24 Nov): the ballista the strongest, the arrow tower the archers, the volley tower the weakest
            for (int fs = 0; fs < St.Buildings.High; fs++)
            {
                if (!St.Buildings.IsAlive(fs) || St.Buildings.Items[fs].Wrecked || !St.IsTower(St.Buildings.Items[fs])) continue;
                int id = St.Buildings.Items[fs].Id;
                string k = T.Buildings[St.Buildings.Items[fs].Kind].Name;
                string? rule = AimOf(St.Buildings.Items[fs].Kind) ?? (k == "catapult" ? (Knows("counter") ? CounterFocus(k, id) : "boss") : FocusOf.GetValueOrDefault(k));
                if (rule == null || (focusRule.TryGetValue(id, out var had) && had == rule)) continue;
                if (sim.Apply(new SetFocus(new List<int> { id }, rule)).Ok) { focusRule[id] = rule; Did("aim", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {k.Replace('_', ' ')} at ({St.Buildings.Items[fs].Pos.x:0},{St.Buildings.Items[fs].Pos.y:0}) shoots {rule} first"); }
            }
        }

        /// <summary>Every 5 s by day and dusk: the concepts in their order (Concepts), then the plan's gates and broken wall lines.</summary>
        void Mend()
        {
            Run("spare", Spare);
            Generated();
            Run("grow", Grow);
            Run("upgrade", Upgrade);
            Run("sight", Sight);
            Run("stone", Stone);
            Run("stonearrows", StoneArrows);
            Run("belts", Belts);
            Run("aim", Aim);
            Run("rebuild", ReplaceLost);
            Run("repair", Repair);
            Run("rebuild", RestoreWalls);   // after Repair, which clears repairWalk: a ruin out of reach sets it
            var w = sim.World;
            if (plan.Scorer != null) GateLines();
            for (int i = pendingGates.Count - 1; i >= 0; i--)
            {
                int best = -1; float bd = 1.6f;
                for (int s = 0; s < w.Walls.High; s++)
                    if (w.Walls.IsAlive(s)) { float d = Vec2.Dist((w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f, pendingGates[i]); if (d < bd) { bd = d; best = s; } }
                if (best < 0) continue;
                var r = sim.Apply(new MakeGate(w.Walls.IdOf(best)));
                if (r.Ok || r.Reason == "already_a_gate") pendingGates.RemoveAt(i);
            }
            if (St.Clock.Tick % (60 * SimTime.TicksPerSecond) == 0)
                for (int i = 0; i < next; i++)
                    if (plan.Moves[i].Do == "wall") sim.Apply(new PlaceWall(plan.Moves[i].A, plan.Moves[i].B, plan.Moves[i].Kind));
        }

        /// <summary>
        /// His "repair or rebuild during the day ... during the night 10 to 15 times slower" (22 Nov, card night-repair): by day and dusk,
        /// every building and wall under SenseRules.RepairBelow of its life is mended whole, the most hurt first, one a call. Never at night,
        /// where it is slow (concept "repair").
        /// </summary>
        void Repair()
        {
            if (!Knows("repair") || (St.Clock.Phase == Phase.Night && plan.Scorer == null)) return;
            var w = sim.World;
            var hurt = new List<(float share, Command fix, Vec2 at, float hp, float maxHp)>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s) || w.Buildings.items[s].Wrecked || w.Buildings.items[s].MaxHp <= 0) continue;
                // his "We can't mend the fire ... once it takes dmg, it's forever": the fire (the building that takes items, a sink) is never mended
                if (T.Buildings[w.Buildings.items[s].Kind].Role == BuildingRole.Sink) continue;
                float share = w.Buildings.items[s].Hp / w.Buildings.items[s].MaxHp;
                if (share < SenseRules.RepairBelow) hurt.Add((share, new RepairBuilding(w.Buildings.items[s].Id), w.Buildings.items[s].Pos, w.Buildings.items[s].Hp, w.Buildings.items[s].MaxHp));
            }
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s) || w.Walls.items[s].MaxHp <= 0) continue;
                float share = w.Walls.items[s].Hp / w.Walls.items[s].MaxHp;
                if (share < SenseRules.RepairBelow) hurt.Add((share, new RepairWall(w.Walls.items[s].Id), (w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f, w.Walls.items[s].Hp, w.Walls.items[s].MaxHp));
            }
            repairWalk = null;
            foreach (var (share, fix, at, hp, maxHp) in hurt.OrderBy(h => h.share))
            {
                var r = AskFirst(fix, hp, maxHp);
                if (r.Ok) r = sim.Apply(fix);
                if (r.Ok) { Repaired++; if (fix is RepairWall) wallsMended++; Credit.Of("repair").Mended += maxHp - hp; Did("repair", $"day {St.Clock.Day} {fix} mended from {share:0%}"); return; }
                if (repairWalk == null && (r.Reason ?? "").StartsWith("too_far")) repairWalk = at;
            }
        }
        /// <summary>A hurt thing out of the build circle: by day the hero walks toward it (Hero), so the next call can mend it.</summary>
        Vec2? repairWalk;
        public int Repaired;
        readonly HashSet<(int, int, string)> rebuildRefused = new HashSet<(int, int, string)>();

        /// <summary>By day: unload, then gather wood, never while he walks to build. At dusk: stand among the towers, once a night.</summary>
        void Hero()
        {
            var h = St.Hero;
            if (h.Hp <= 0 || St.BuildQueue.Count > 0) return;
            bool goStand = St.Clock.Phase == Phase.Night || (St.Clock.Phase == Phase.Dusk && St.Clock.SecondsLeftInPhase < 12);
            if (goStand)
            {
                // a bot of needs whose hero fights: at the stack point behind the innermost wall, stepping back when hurt (StackStand)
                // his "I hope it came from the brain": with needs, the hero's night is the brain's (HeroNeeds); "scripted" keeps the fixed rules for the bench
                if (plan.Scorer != null && plan.Hero == "fight") { HeroNeeds(); return; }
                if (plan.Scorer != null && plan.Hero == "scripted") { StackStand(); return; }
                if (heroStandDay == St.Clock.Day) return;
                var at = plan.Hero == "aside" ? Aside() : standSpot is Vec2 ss ? OffTheRoad(ss) : Stand();
                if (sim.Apply(new HeroMove(at)).Ok) heroStandDay = St.Clock.Day;
                return;
            }
            // Stuck (the same chore in the same spot for 15 s): back to the fire, so the next order starts afresh.
            if (h.State == stuckState && Vec2.Dist(h.Pos, stuckAt) < 0.3f && h.State != HeroState.Idle) { if (++stuckSeconds >= 15) { sim.Apply(new HeroMove(St.Hearthfire.Pos + new Vec2(0, -4))); stuckSeconds = 0; Log.Add($"day {St.Clock.Day} t={St.Clock.Tick / 20}s hero stuck {h.State}, sent to the fire"); } }
            else { stuckState = h.State; stuckAt = h.Pos; stuckSeconds = 0; }
            if (h.State == HeroState.Gathering || h.State == HeroState.Unloading || h.State == HeroState.Loading || h.State == HeroState.Walking) return;
            // with a brain whose hero is its own (fight or extra), his day work is its choice too (HeroDay)
            if (plan.Scorer != null && (plan.Hero == "fight" || plan.Hero == "extra")) { if (repairWalk is Vec2 rw0 && sim.Apply(new HeroMove(OffTheRoad(rw0))).Ok) { repairWalk = null; return; } HeroDay(); return; }
            if (h.StackCount > 0 && sim.Apply(new HeroUnload(St.Hearthfire.Id)).Ok) return;
            if (repairWalk is Vec2 rw && sim.Apply(new HeroMove(OffTheRoad(rw))).Ok) { repairWalk = null; return; }
            int node = NearestWoods(h.Pos);
            if (node != 0) sim.Apply(new HeroGather(node));
        }

        /// <summary>The middle of the planned towers that stand, pulled to within 12 m of the fire; the fire when none stands.</summary>
        Vec2 Stand()
        {
            var fire = St.Hearthfire.Pos;
            float sx = 0, sy = 0; int n = 0;
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s];
                if (b.Wrecked || !St.IsTower(b)) continue;
                sx += b.Pos.x; sy += b.Pos.y; n++;
            }
            if (n == 0) return fire + new Vec2(0, -4);
            var mid = new Vec2(sx / n, sy / n);
            float d = Vec2.Dist(mid, fire);
            return OffTheRoad(d <= 12 ? mid : fire + (mid - fire) * (12f / d));
        }

        /// <summary>
        /// 21 Nov (night6-jump: the hero stood 4 m from the runners' lane on night 4 and died there): the nearest spot within 8 m that is 7 m
        /// or more from every point of a road monsters walk, so he shoots into the crowd from beside it; the spot itself when none is.
        /// </summary>
        Vec2 OffTheRoad(Vec2 at)
        {
            if (!Knows("offroad")) return at;
            var road = new List<Vec2>();
            foreach (var r in St.EnemyRoad) if (Live == null || Live.Contains(r.RiftId)) road.AddRange(r.Points);
            if (road.Count == 0) return at;
            foreach (var off in Around(8).Prepend(new Vec2(0, 0)))
            {
                var p = at + off;
                if (road.All(q => Vec2.DistSq(q, p) >= 49) && sim.Check(new HeroMove(p)).Ok) { if (!p.Equals(at)) Did("offroad", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero stands at ({p.x:0},{p.y:0}), off the road, not ({at.x:0},{at.y:0})"); return p; }
            }
            return at;
        }

        int NearestWoods(Vec2 from)
        {
            int best = 0; float bd = float.MaxValue;
            for (int s = 0; s < St.Nodes.High; s++)
            {
                if (!St.Nodes.IsAlive(s)) continue;
                var n = St.Nodes.Items[s];
                if (n.Kind < 0 || n.Remaining < 1 || St.NodeKindName(n.Kind) != "woods") continue;
                float d = Vec2.DistSq(n.Pos, from);
                if (d < bd) { bd = d; best = n.Id; }
            }
            return best;
        }

        int replaceTick = -100000;
        List<(string kind, Vec2 at, int rot)>? startJunctions;
        /// <summary>
        /// 22 Nov (his lane: bone archers broke 7 of its junctions on night 2 and nothing came back, so night 3 starved): by day, one planned
        /// tower or junction that stood and is gone (not a wreck, which Rebuild mends) is placed again at its spot, every 3 s.
        /// </summary>
        void ReplaceLost()
        {
            if (startJunctions == null)
            {   // the start set's junctions (the abbey's overflow at the head of the lane), as they stood when the game began
                startJunctions = new List<(string, Vec2, int)>();
                for (int s = 0; s < St.Buildings.High; s++)
                    if (St.Buildings.IsAlive(s) && T.Buildings[St.Buildings.Items[s].Kind].Name.StartsWith("belt_")) startJunctions.Add((T.Buildings[St.Buildings.Items[s].Kind].Name, St.Buildings.Items[s].Pos, St.Buildings.Items[s].Rotation));
            }
            if (!Knows("rebuild") || LateDay || St.Clock.Phase != Phase.Day || sim.TickCount - replaceTick < 3 * SimTime.TicksPerSecond) return;
            // a wrecked junction anywhere (the start set's overflow is not one of the plan's own buildings) is mended
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Wrecked && T.Buildings[St.Buildings.Items[s].Kind].Name.StartsWith("belt_") && sim.Check(new Rebuild(St.Buildings.Items[s].Id)).Ok && sim.Apply(new Rebuild(St.Buildings.Items[s].Id)).Ok)
                {
                    replaceTick = sim.TickCount; Replaced++;
                    Did("rebuild", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a wrecked {T.Buildings[St.Buildings.Items[s].Kind].Name.Replace('_', ' ')} at ({St.Buildings.Items[s].Pos.x:0.#},{St.Buildings.Items[s].Pos.y:0.#}) rebuilt");
                    return;
                }
            foreach (var (kind, at, rot) in startJunctions)
            {
                int jk = T.FindBuilding(kind); bool there = false;
                for (int s = 0; s < St.Buildings.High && !there; s++) there = St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == jk && Vec2.Dist(St.Buildings.Items[s].Pos, at) < 0.6f;
                if (there) continue;
                replaceTick = sim.TickCount;
                if (!sim.Apply(new PlaceBuilding(kind, at, rot)).Ok) continue;
                Replaced++;
                Did("rebuild", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the start {kind.Replace('_', ' ')} at ({at.x:0.#},{at.y:0.#}) was lost: placed again");
                return;
            }
            for (int i = 0; i < next && i < plan.Moves.Count; i++)
            {
                var m = plan.Moves[i];
                if (m.Do != "build" || skippedIds.Contains(m.Id)) continue;
                int mkind = T.FindBuilding(m.Kind);
                var mk = T.Buildings[mkind];
                if (mk.Role != BuildingRole.Tower && !m.Kind.StartsWith("belt_")) continue;   // towers and the lane's junctions; a camp the bot took down stays down
                bool stands = false;
                for (int s = 0; s < St.Buildings.High && !stands; s++)
                    stands = St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == mkind && Vec2.Dist(St.Buildings.Items[s].Pos, m.At) < 1.2f;
                if (stands) continue;
                replaceTick = sim.TickCount;
                var r = sim.Apply(new PlaceBuilding(m.Kind, m.At, m.Rot));
                if (!r.Ok) continue;
                Replaced++;
                Did("rebuild", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {m.Kind} {m.Id} lost in the night: placed again at ({m.At.x:0.#},{m.At.y:0.#})");
                return;
            }
        }
        public int Replaced;

        static readonly int DebugBeltsAt = int.TryParse(Environment.GetEnvironmentVariable("PLAN_BELTS_AT"), out int dbt) ? dbt : 0;
        /// <summary>PLAN_BELTS_AT=tick (a test switch): every belt piece then, where it goes and what it carries, and every tower's light.</summary>
        void DebugBelts()
        {
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                string next = q.NextType == BeltNext.Building ? T.Buildings[w.Buildings.Items[q.NextSlot].Kind].Name : q.NextType.ToString();
                Console.WriteLine($"belt {q.From} > {q.To} into {next}{(q.Stopped ? " STOPPED" : "")}: {q.ItemCount} items");
            }
            foreach (var id in ids.Values)
                if (St.Buildings.TryResolve(id, out int s) && St.IsTower(St.Buildings.Items[s])) { w.LightOfId(id, out var why); Console.WriteLine($"tower at {St.Buildings.Items[s].Pos}: {why}"); }
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && T.Buildings[St.Buildings.Items[s].Kind].Name.StartsWith("belt_")) Console.WriteLine($"{T.Buildings[St.Buildings.Items[s].Kind].Name} at {St.Buildings.Items[s].Pos}{(St.Buildings.Items[s].Wrecked ? " WRECK" : "")}");
            Console.WriteLine($"start junctions known: {startJunctions?.Count ?? -1}, replaced {Replaced}");
        }

        public static string Describe(Move m) => m.Do switch
        {
            "build" => $"{m.Kind} {m.Id} at ({m.At.x:0.#},{m.At.y:0.#})",
            "link" => $"belt {m.From} to {m.To}",
            "move" => $"{m.Kind} at ({m.A.x:0.#},{m.A.y:0.#}) moved to ({m.At.x:0.#},{m.At.y:0.#})",
            "wall" => $"{m.Kind}{(m.Gate ? " with gate" : "")} ({m.A.x:0},{m.A.y:0}) to ({m.B.x:0},{m.B.y:0})",
            "upgrade" => $"upgrade {m.From}",
            "stand" => $"hero stands at night at ({m.At.x:0},{m.At.y:0})",
            "belt" => $"belt of {m.Points?.Count} points from ({m.Points?[0].x:0.#},{m.Points?[0].y:0.#})",
            _ => m.Do,
        };
    }
}
