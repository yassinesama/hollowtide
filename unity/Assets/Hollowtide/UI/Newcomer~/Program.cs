using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.UI.Newcomer
{
    // A newcomer on the valley, first four nights, no window. Each half second he reads what the screen
    // shows (ScreenRead) and does only what a line points to. When nothing does, he waits 20 s, writes
    // "stuck", and lets the sim's bot take one sensible step so the run goes on and finds the next gap.
    // Usage: dotnet run --project <this folder> -- [--seed 7] [--nights 4] [--out dir]
    public static class Program
    {
        const int Tps = 20;

        public static int Main(string[] args)
        {
            ulong seed = 7; int nights = 4; string outDir = null;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--seed") seed = ulong.Parse(args[i + 1]);
                if (args[i] == "--nights") nights = int.Parse(args[i + 1]);
                if (args[i] == "--out") outDir = args[i + 1];
            }
            string root = FindRoot();
            string content = Path.Combine(root, "content");
            // 19 Nov: --content <dir> plays a copy of content (a chapter content has written but not committed yet).
            int ci = Array.IndexOf(args, "--content");
            if (ci >= 0 && ci + 1 < args.Length) content = args[ci + 1];
            outDir ??= Path.Combine(root, "unity", "build", "newcomer");
            Directory.CreateDirectory(outDir);
            if (Array.IndexOf(args, "--guided") >= 0)
            {
                // The guided start (12 Nov): both guided games, only what the spotlight shows.
                // Free steps (12 Nov): three seeds, three sets of spots and routes, so a pass is not one lucky layout.
                var all = new System.Text.StringBuilder();
                var notFinished = new List<string>();
                var stuck = new List<string>();
                int si = Array.IndexOf(args, "--seeds"); ulong seeds = si >= 0 && si + 1 < args.Length ? ulong.Parse(args[si + 1]) : 3;   // FTT-521: --seeds 1 for one quick game
                for (ulong k = 0; k < seeds; k++)
                {
                    var guided = new GuidedRun(content, seed + k);
                    guided.Play();
                    foreach (var g in guided.NotFinished) notFinished.Add("seed " + (seed + k) + ": " + g);
                    foreach (var g in guided.Stuck) stuck.Add("seed " + (seed + k) + ": " + g);
                    string log = Path.Combine(outDir, "guided-log-seed" + (seed + k) + ".txt");
                    File.WriteAllText(log, guided.Log.ToString());
                    foreach (var kv in guided.Runs) File.WriteAllText(Path.Combine(outDir, "guided-run-" + kv.Key + "-seed" + (seed + k) + ".jsonl"), kv.Value.ToString());
                    all.AppendLine("=== seed " + (seed + k) + " ===").AppendLine(guided.Report()).AppendLine("log: " + log).AppendLine();
                }
                // One last line that says it all, and the exit code the gate reads: 0 only when every guided game of every seed was
                // played to its end and no step was called STUCK on the way (20 Nov: it always gave 0, so a stuck step went by unseen).
                bool good = notFinished.Count == 0 && stuck.Count == 0;
                string verdict = good
                    ? "guided: every guided game finished on 3 seeds, no step stuck"
                    : "guided: FAIL"
                        + (notFinished.Count > 0 ? ", " + notFinished.Count + " not finished: " + string.Join("; ", notFinished) : "")
                        + (stuck.Count > 0 ? ", " + stuck.Count + " stuck: " + string.Join("; ", stuck) : "");
                all.AppendLine(verdict);
                File.WriteAllText(Path.Combine(outDir, "guided-report.txt"), all.ToString());
                Console.WriteLine(all.ToString());
                return good ? 0 : 1;
            }
            var run = new Run(content, seed, nights);
            run.Play();
            File.WriteAllText(Path.Combine(outDir, "newcomer-log.txt"), run.Log.ToString());
            var report = run.Report();
            File.WriteAllText(Path.Combine(outDir, "newcomer-report.txt"), report);
            Console.WriteLine(report);
            Console.WriteLine("log: " + Path.Combine(outDir, "newcomer-log.txt"));
            return 0;
        }

        static string FindRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "content", "maps", "valley.json"))) dir = dir.Parent;
            if (dir == null) throw new Exception("cannot find the repo root (content/maps/valley.json) above " + AppContext.BaseDirectory);
            return dir.FullName;
        }
    }

    public sealed class Run
    {
        const int Tps = 20, Every = 10, StuckWait = 20 * Tps, FallbackMax = 10 * Tps;
        readonly Sim sim;
        readonly Names names;
        readonly ScreenRead screen;
        readonly Bot fallback;
        readonly int nights;
        public readonly StringBuilder Log = new StringBuilder();

        // What the report counts.
        int firstBuilding = -1, firstBelt = -1, firstShot = -1;
        readonly List<string> stuck = new List<string>();
        readonly HashSet<string> unlockedSeen = new HashSet<string>();
        readonly HashSet<string> namedByText = new HashSet<string>();
        readonly Dictionary<string, int> plainless = new Dictionary<string, int>();
        readonly Dictionary<string, string> cannotFollow = new Dictionary<string, string>();
        readonly List<string> nightsLog = new List<string>();
        readonly HashSet<string> shownLines = new HashSet<string>();
        int fallbackSteps;
        int lastStuckLogged = -100000;
        int stuckSince = -1, fallbackUntil = -1;
        Phase lastPhase;
        int nightsDone;
        bool lost; int lostNight;

        // One errand at a time for the hero.
        string task; int taskId; int taskUntil; Vec2 taskAt;

        public Run(string content, ulong seed, int nights)
        {
            this.nights = nights;
            names = new Names(content);
            sim = Sim.Create(MapData.FromFile(Path.Combine(content, "maps", "valley.json")), ContentSet.FromDirectory(content), seed, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f });
            screen = new ScreenRead(sim, names);
            fallback = new Bot(sim, newcomer: true, keepBuildCircle: true);
            lastPhase = sim.State.Clock.Phase;
            Say("valley, seed " + seed + ", " + nights + " nights");
        }

        int T => sim.TickCount;
        string When => (T / Tps / 60) + ":" + (T / Tps % 60).ToString("00");
        void Say(string line) => Log.Append(When).Append("  ").AppendLine(line);

        public void Play()
        {
            int limit = Tps * 60 * 60;
            while (sim.Outcome == Outcome.Running && nightsDone < nights && T < limit)
            {
                if (T < fallbackUntil) { int before = fallback.Log.Count; fallback.Step(); Fallen(before); }
                else if (T % Every == 0) Decide();
                var events = sim.Tick();
                screen.Events(events);
                Watch(events);
            }
            if (sim.Outcome == Outcome.Lost && !lost) { lost = true; lostNight = sim.State.Clock.TotalNights; }
            Say("end: " + sim.Outcome + ", nights done " + nightsDone);
        }

        void Fallen(int before)
        {
            for (int i = before; i < fallback.Log.Count; i++) { Say("  fallback: " + fallback.Log[i]); fallbackSteps++; }
            if (fallback.Log.Count > before) fallbackUntil = -1;
        }

        void Watch(ReadOnlySpan<SimEvent> events)
        {
            var st = sim.State;
            foreach (var e in events)
                if (e.Type == CoreEvents.ShotFired && firstShot < 0 && st.Buildings.TryResolve(e.Id, out _)) { firstShot = T; Say("first tower shot"); }
            if (st.Clock.Phase != lastPhase)
            {
                if (lastPhase == Phase.Night && st.Clock.Phase == Phase.Day)
                {
                    nightsDone++;
                    string line = "night " + nightsDone + " survived, core " + (int)st.Hearthfire.Hp + " of " + (int)st.Hearthfire.MaxHp;
                    nightsLog.Add(line); Say(line);
                }
                lastPhase = st.Clock.Phase;
                Say("phase " + st.Clock.Phase + ", day " + st.Clock.Day);
                if (st.Clock.Phase == Phase.Day) defending = false;
                // Night: the tonight line said they come; a beginner stands by the tower nearest his core.
                if (st.Clock.Phase == Phase.Night && task == null)
                    Defend(new ScreenLine { Where = "tonight", Words = "night falls", At = st.Hearthfire.Pos });
            }
            if (sim.Outcome == Outcome.Lost && !lost) { lost = true; lostNight = nightsDone + 1; nightsLog.Add("night " + lostNight + " lost: the core went out"); Say("LOST on night " + lostNight); }
        }

        Result Do(Command cmd, string why, bool byScreen = true)
        {
            var r = sim.Apply(cmd);
            // The same words the screen floats: a belt short of bridge wood says so (HollowtideUI.Applied).
            string words = null;
            if (!r.Ok && (cmd is PlaceBelt || cmd is PlaceBeltPiece))
                words = screen.Reasons.BridgeShort(r.Reason, r.Bridges != null ? r.Bridges.Count : 0, r.BridgeCost != null ? new Dictionary<string, int>(r.BridgeCost) : null);
            if (!r.Ok) words ??= screen.Reasons.Refused(r.Reason);
            Say((r.Ok ? "do " : "REFUSED ") + cmd + "  (" + why + ")" + (r.Ok ? "" : ": " + r.Reason + " = \"" + words + "\""));
            if (!r.Ok)
            {
                screen.LastRefusal = r.Reason; screen.LastRefusalWords = words; screen.LastRefusalTick = T;
                if (r.Reason != null && r.Reason.StartsWith("locked")) { coreAsked = true; coreWhy = screen.Reasons.Refused(r.Reason); }
                if (!screen.Plain(r.Reason)) plainless[r.Reason] = plainless.TryGetValue(r.Reason, out var n) ? n + 1 : 1;
            }
            else
            {
                if (cmd is PlaceBuilding && firstBuilding < 0) { firstBuilding = T; Say("first building"); }
                if (cmd is PlaceBelt && firstBelt < 0) { firstBelt = T; Say("first belt"); }
            }
            return r;
        }

        // ---- reading and choosing ----

        void Decide()
        {
            var st = sim.State;
            int stack = st.Hero.StackCounts[0] + st.Hero.StackCounts[1];
            bool wallHurt = false;
            for (int i = 0; i < st.Walls.High; i++) if (st.Walls.IsAlive(i)) { ref readonly var w = ref st.Walls.Get(i); if (w.Hp < w.MaxHp) { wallHurt = true; break; } }
            int hint = screen.Hints.Update(T / (float)Tps, true, st.Tutorial.Active, sim.Outcome == Outcome.Running, stack > 0, stack, wallHurt, out _);
            var lines = screen.Lines(hint);
            foreach (var l in lines)
            {
                if (l.Where == "bar") { unlockedSeen.Add(l.Words.Split(':')[0]); continue; }
                foreach (var kv in names.Building) if (l.Words.Contains(kv.Value)) namedByText.Add(kv.Value);
                if (shownLines.Add(l.Where + ": " + l.Words)) Say("screen  " + l);
            }
            Remember(hint);

            if (TaskBusy()) return;
            foreach (var l in Ordered(lines))
                if (Try(l)) { stuckSince = -1; return; }
            foreach (var goal in goals) if (!goal.done && TryGoal(goal)) { stuckSince = -1; return; }

            if (stuckSince < 0) stuckSince = T;
            if (T - stuckSince < StuckWait) return;
            if (T - lastStuckLogged > 60 * Tps)
            {
                lastStuckLogged = T;
                string s = "stuck at " + When + " (tick " + T + "): nothing on screen says what to do. " + StateWords(lines);
                stuck.Add(s); Say(s);
            }
            fallbackUntil = T + FallbackMax; stuckSince = -1;
        }

        string StateWords(List<ScreenLine> lines)
        {
            var st = sim.State;
            var pile = string.Join(", ", st.Pile.Where(kv => kv.Value > 0).Select(kv => kv.Value + " " + kv.Key));
            var idle = lines.Where(l => l.Where == "card").Select(l => l.Words).ToList();
            var built = new HashSet<string>();
            for (int i = 0; i < st.Buildings.High; i++) if (st.Buildings.IsAlive(i)) built.Add(names.Show(st.BuildingKindName(st.Buildings.Get(i).Kind)));
            var unused = st.Unlocked().Select(names.Show).Where(n => !built.Contains(n)).ToList();
            return "Has: " + (pile.Length > 0 ? pile : "nothing") + ". Idle: " + (idle.Count > 0 ? string.Join("; ", idle) : "none") + ". Unlocked, not built: " + string.Join(", ", unused) + ".";
        }

        static IEnumerable<ScreenLine> Ordered(List<ScreenLine> lines)
        {
            string[] order = { "alert", "refusal", "card", "core" };
            foreach (var w in order) foreach (var l in lines) if (l.Where == w && l.Points != null) yield return l;
        }

        // A hint is gone after 8 s; the newcomer remembers what it asked until it is done.
        sealed class Goal { public int hint; public bool done; }
        readonly List<Goal> goals = new List<Goal>();
        void Remember(int hint)
        {
            if (hint < 0 || hint > 2 || goals.Exists(g => g.hint == hint)) return;
            goals.Add(new Goal { hint = hint });
            if (hint == 2) goals.Add(new Goal { hint = 20 });   // "... then a belt"
        }

        bool TryGoal(Goal g)
        {
            var st = sim.State;
            switch (g.hint)
            {
                case 0:
                    if (carried) { g.done = true; return false; }
                    return Gather("wood", "hint: " + HintPlan.Lines[0]);
                case 1:
                    if (unloadedOnce) { g.done = true; return false; }
                    if (Stack() == 0) return Gather("wood", "hint: " + HintPlan.Lines[1] + " (first something to bring)");
                    return Unload(st.Hearthfire.Id, "hint: " + HintPlan.Lines[1]);
                case 2:
                    if (Count("lumber_camp") > 0) { g.done = true; return false; }
                    return Build("lumber_camp", "woods", "hint: " + HintPlan.Lines[2]);
                case 20:
                    if (st.Belts.Count > 0) { g.done = true; return false; }
                    int camp = First("lumber_camp");
                    if (camp == 0) return false;
                    return Belt(camp, "hint: " + HintPlan.Lines[2] + " (the belt)");
            }
            return false;
        }

        bool Try(ScreenLine l)
        {
            var p = l.Points;
            // The core's Level up sits on its panel: a newcomer opens it only when a line sent him there (a "Needs level" refusal).
            if (p == "grow_core") return coreAsked && Do(new GrowHearthfire(), "core: Level up (after \"" + coreWhy + "\")").Ok;
            if (p == "defend") return Defend(l);
            if (p == "walk") return taskAt.x != 0 || taskAt.y != 0 ? Walk(taskAt, "refusal: " + l.Words, "walk") : false;
            if (p.StartsWith("gather:")) return Gather(p.Substring(7), "refusal: " + l.Words, then: sim.State.Hearthfire.Id);
            if (p.StartsWith("feed:"))
            {
                int id = int.Parse(p.Substring(5));
                // At night he leaves his tower only to feed a tower, never a maker.
                if (sim.State.Clock.Phase == Phase.Night && sim.State.Buildings.TryResolve(id, out int fs) && !sim.State.IsTower(sim.State.Buildings.Get(fs))) return false;
                return Feed(id, l.Words);
            }
            if (p.StartsWith("belt:")) return Belt(int.Parse(p.Substring(5)), "card: " + l.Words);
            return false;
        }

        // ---- the hero's errands ----

        bool carried, unloadedOnce;
        int Stack() => sim.State.Hero.StackCounts[0] + sim.State.Hero.StackCounts[1];

        bool TaskBusy()
        {
            var h = sim.State.Hero;
            if (Stack() > 0) carried = true;
            if (task == null) return false;
            if (T > taskUntil) { Say("gave up: " + task); task = null; return false; }
            switch (task)
            {
                case "gather":
                    if (Stack() >= h.StackMax) { int to = taskId; task = null; if (to != 0) Unload(to, "full, bring it in"); return true; }
                    return h.State == HeroState.Gathering || h.State == HeroState.Walking;
                case "unload":
                    if (Stack() == 0) { unloadedOnce = true; task = null; return false; }
                    return h.State == HeroState.Unloading || h.State == HeroState.Walking;
                case "load":
                    if (Stack() > 0) { int to = taskId; task = null; Unload(to, "carry it to the tower"); return true; }
                    return h.State == HeroState.Loading || h.State == HeroState.Walking;
                case "walk": case "defend":
                    if (Dist(h.Pos, taskAt) < 4f) { task = null; return false; }
                    return h.State == HeroState.Walking || h.State == HeroState.Shooting;
            }
            task = null; return false;
        }

        bool Gather(string item, string why, int then = 0)
        {
            var st = sim.State;
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < st.Nodes.High; i++)
            {
                if (!st.Nodes.IsAlive(i)) continue;
                ref readonly var n = ref st.Nodes.Get(i);
                if (n.Remaining <= 0 || !st.NodeKnown(n) || st.ItemName(n.Item) != item) continue;
                float d = Dist(st.Hero.Pos, n.Pos);
                if (d < bestD) { bestD = d; best = n.Id; }
            }
            if (best == 0) { CannotFollow(why, "no " + item + " the hero has seen"); return false; }
            if (!Do(new HeroGather(best), why).Ok) return false;
            task = "gather"; taskId = then; taskUntil = T + 60 * Tps;
            return true;
        }

        bool Unload(int target, string why)
        {
            if (!Do(new HeroUnload(target), why).Ok) return false;
            task = "unload"; taskUntil = T + 40 * Tps;
            return true;
        }

        // An alert: a fair beginner goes to the tower nearest the trouble and stands there, his bow does the
        // rest. Once there he stays until a new alert lands somewhere else (one walk order per place).
        Vec2 defendSpot; bool defending;
        bool Defend(ScreenLine l)
        {
            var st = sim.State;
            Vec2 best = l.At; float bestD = float.MaxValue;
            for (int i = 0; i < st.Buildings.High; i++)
            {
                if (!st.Buildings.IsAlive(i)) continue;
                ref readonly var b = ref st.Buildings.Get(i);
                if (!st.IsTower(b) || b.Wrecked) continue;
                float d = Dist(b.Pos, l.At);
                if (d < bestD) { bestD = d; best = b.Pos; }
            }
            if (defending && Dist(best, defendSpot) < 3f) return false;
            defending = true; defendSpot = best;
            return Walk(best, "alert: " + l.Words + " (stand by the nearest tower)", "defend");
        }

        bool coreAsked; string coreWhy;

        bool Walk(Vec2 at, string why, string kind)
        {
            if (!Do(new HeroMove(at), why).Ok) return false;
            task = kind; taskAt = at; taskUntil = T + 40 * Tps;
            return true;
        }

        // A tower or maker that says it waits for something: bring it what its tooltip says it eats.
        bool Feed(int id, string words)
        {
            var st = sim.State;
            if (!st.Buildings.TryResolve(id, out int slot)) return false;
            ref readonly var b = ref st.Buildings.Get(slot);
            string item = null;
            foreach (var kv in st.Pile) if (st.AcceptsItem(b, st.ItemIndex(kv.Key))) { if (item == null || kv.Key == "wood") item = kv.Key; }
            if (item == null) { CannotFollow("card: " + words, "nothing the pile holds is taken by it"); return false; }
            if (Stack() > 0) return Unload(id, "card: " + words);
            int store = First("storehouse");
            if (store != 0 && st.Pile.TryGetValue(item, out int have) && have > 0)
            {
                if (!Do(new HeroLoad(store, item), "card: " + words + " (take " + item + " from the storehouse)").Ok) return false;
                task = "load"; taskId = id; taskUntil = T + 40 * Tps; return true;
            }
            return Gather(item, "card: " + words + " (no storehouse to load from: gather " + item + ")", then: id);
        }

        bool Build(string kind, string nodeKind, string why)
        {
            var st = sim.State;
            var spots = new List<Vec2>();
            for (int i = 0; i < st.Nodes.High; i++)
            {
                if (!st.Nodes.IsAlive(i)) continue;
                ref readonly var n = ref st.Nodes.Get(i);
                if (st.NodeKindName(n.Kind) != nodeKind || !st.NodeKnown(n)) continue;
                spots.Add(n.Pos);
            }
            spots.Sort((a, c) => Dist(a, st.Hero.Pos).CompareTo(Dist(c, st.Hero.Pos)));
            string lastNo = null;
            foreach (var s in spots.Take(6))
                for (int r = 0; r <= 4; r++)
                    for (int dx = -r; dx <= r; dx++)
                        for (int dy = -r; dy <= r; dy++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                            var at = new Vec2((float)Math.Round(s.x) + dx, (float)Math.Round(s.y) + dy);
                            var c = sim.Check(new PlaceBuilding(kind, at, 0));
                            if (c.Ok) return Do(new PlaceBuilding(kind, at, 0), why).Ok;
                            lastNo = c.Reason;
                            if (c.Reason == "too_far") { taskAt = at; screen.LastRefusal = "too_far"; screen.LastRefusalTick = T; return Walk(at, why + " (too far: walk closer)", "walk"); }
                            if (c.Reason != null && c.Reason.StartsWith("not_enough_")) { Do(new PlaceBuilding(kind, at, 0), why); return false; }
                        }
            CannotFollow(why, spots.Count == 0 ? "no " + nodeKind + " the hero has seen" : "no spot takes it, last answer " + lastNo + " = \"" + screen.Reasons.Refused(lastNo) + "\"");
            return false;
        }

        bool Belt(int fromId, string why)
        {
            var r = sim.RouteBelt(fromId, sim.State.Hearthfire.Id);
            if (!r.Ok || r.Points == null) { CannotFollow(why, "no belt route to the core: " + r.Reason + " = \"" + screen.Reasons.Refused(r.Reason) + "\""); return false; }
            var res = Do(new PlaceBelt(new List<Vec2>(r.Points)), why);
            if (!res.Ok && res.Reason == "too_far") { taskAt = r.Points[r.Points.Count / 2]; return Walk(taskAt, why + " (too far: walk closer)", "walk"); }
            return res.Ok;
        }

        void CannotFollow(string line, string why)
        {
            if (!cannotFollow.ContainsKey(line)) { cannotFollow[line] = When + ": " + why; Say("cannot follow \"" + line + "\": " + why); }
        }

        int Count(string kind) { int n = 0; var st = sim.State; for (int i = 0; i < st.Buildings.High; i++) if (st.Buildings.IsAlive(i) && st.BuildingKindName(st.Buildings.Get(i).Kind) == kind) n++; return n; }
        int First(string kind) { var st = sim.State; for (int i = 0; i < st.Buildings.High; i++) if (st.Buildings.IsAlive(i) && st.BuildingKindName(st.Buildings.Get(i).Kind) == kind) return st.Buildings.Get(i).Id; return 0; }
        static float Dist(Vec2 a, Vec2 b) { float dx = a.x - b.x, dy = a.y - b.y; return (float)Math.Sqrt(dx * dx + dy * dy); }
        string At(int tick) => tick < 0 ? "never" : (tick / Tps / 60) + ":" + (tick / Tps % 60).ToString("00");

        // ---- the report ----

        public string Report()
        {
            var r = new StringBuilder();
            r.AppendLine("Newcomer run on the valley: does only what the screen says, first " + nights + " nights.");
            r.AppendLine("First building: " + At(firstBuilding) + ". First belt: " + At(firstBelt) + ". First tower shot: " + At(firstShot) + ".");
            r.AppendLine("Nights: " + (nightsLog.Count > 0 ? string.Join("; ", nightsLog) : "none finished") + ".");
            r.AppendLine("Night 1 survived: " + (nightsDone >= 1 ? "yes" : "no") + ". Night 2 survived: " + (nightsDone >= 2 ? "yes" : "no") + ".");
            r.AppendLine("Fallback steps (the sim's bot moved because the screen said nothing): " + fallbackSteps + ".");
            r.AppendLine();
            r.AppendLine("Stuck moments (" + stuck.Count + "):");
            foreach (var s in stuck) r.AppendLine("- " + s);
            r.AppendLine();
            var never = unlockedSeen.Where(n => !namedByText.Contains(n)).ToList();
            r.AppendLine("Unlocked, never named by any line outside the build bar (" + never.Count + "): " + string.Join(", ", never) + ".");
            r.AppendLine();
            r.AppendLine("Refusals with no plain words (" + plainless.Count + "):");
            foreach (var kv in plainless) r.AppendLine("- " + kv.Key + " (" + kv.Value + " times) shows \"" + screen.Reasons.Refused(kv.Key) + "\"");
            r.AppendLine();
            r.AppendLine("Lines shown that could not be followed (" + cannotFollow.Count + "):");
            foreach (var kv in cannotFollow) r.AppendLine("- \"" + kv.Key + "\" at " + kv.Value);
            return r.ToString();
        }
    }
}
