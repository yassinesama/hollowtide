using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.UI.Newcomer
{
    // The newcomer on the guided start (12 Nov): plays guided-wood then guided-stone doing only what the
    // spotlight shows (the step's Allow list, its sentence, its button), like a player who sees nothing else.
    // Free steps (12 Nov, Yassine: "let me build whatever I want"): the step's spot and line are hints only.
    // The bot builds at a spot the seed picks among the valid ones near the hint (a camp where the trees
    // in reach are enough, when it can), and lays belts between the buildings that really stand there. Each step's time, every refusal with its words, every step where the
    // shown control could not do what the sentence asks, and how the night went.
    public sealed class GuidedRun
    {
        const int Tps = 20, Every = 10, StuckAfter = 60 * Tps, GiveUpAfter = 180 * Tps, GameLimit = 20 * 60 * Tps;
        readonly string content;
        readonly ulong seed;
        readonly Names names;
        readonly ReasonWords reasons;
        public readonly StringBuilder Log = new StringBuilder();
        readonly StringBuilder report = new StringBuilder();
        // Each game's accepted commands as a run file the game replays (sim CommandLog: a header line, then tick and command
        // lines), for world's real-app pictures of a step (17 Nov). Game id to its lines.
        public readonly Dictionary<string, StringBuilder> Runs = new Dictionary<string, StringBuilder>();
        StringBuilder run;
        Sim sim;
        int stepAt, lastStep = -1, lastActTick = -1000;
        string lastActKey;
        bool stuckSaid;

        public GuidedRun(string content, ulong seed)
        {
            this.content = content; this.seed = seed;
            names = new Names(content);
            reasons = new ReasonWords(names.Item);
        }

        int T => sim.TickCount;
        string When(int t) => (t / Tps / 60) + ":" + (t / Tps % 60).ToString("00");
        void Say(string line) => Log.Append(When(T)).Append("  ").AppendLine(line);

        // The guided games this run did not finish, each with the step it stopped on. Empty: every game was played to its end.
        // A game that does not finish also stops the chain, so the games after it were not played at all.
        public readonly List<string> NotFinished = new List<string>();
        // The steps this run called STUCK (a minute with the step not passed, three for a wait step), even when they passed later.
        public readonly List<string> Stuck = new List<string>();

        public void Play()
        {
            report.AppendLine("Newcomer on the guided start: does only what the spotlight shows.");
            string id = null, map = null;
            for (int game = 0; game < 4; game++)
            {
                var next = PlayOne(id, map);
                if (next.id == null) break;
                id = next.id; map = next.map;
            }
        }

        string MapPath(string map)
        {
            if (string.IsNullOrEmpty(map)) return null;
            string m = map.StartsWith("maps/") ? map.Substring(5) : map;
            if (!m.EndsWith(".json")) m += ".json";
            return Path.Combine(content, "maps", m);
        }

        (string id, string map) PlayOne(string id, string map)
        {
            var opts = new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, Tutorial = true, GuidedId = id };
            string path = MapPath(map) ?? MapPath(StartMap());
            sim = Sim.Create(MapData.FromFile(path), ContentSet.FromDirectory(content), seed, opts);
            var tv = sim.State.Tutorial;
            int ring = (int?)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path))["maxRing"] ?? 0;
            run = new StringBuilder().AppendLine(CommandLog.Header(seed, "maps/" + Path.GetFileNameWithoutExtension(path), ring, true, false, tv.Game));
            Runs[tv.GameId] = run;
            Log.AppendLine("== guided game " + tv.GameId + " (" + (tv.Game + 1) + " of " + tv.Games + ") on " + Path.GetFileName(path) + " ==");
            report.AppendLine();
            report.AppendLine("Game " + tv.GameId + ":");
            lastStep = -1; stepAt = 0; stuckSaid = false; fedTowers.Clear();
            var refusals = new Dictionary<string, int>();
            var nights = new List<string>();
            Phase lastPhase = sim.State.Clock.Phase;
            while (sim.Outcome == Outcome.Running && T < GameLimit)
            {
                tv = sim.State.Tutorial;
                if (tv.Finished) break;
                if (tv.Step != lastStep)
                {
                    if (lastStep >= 0) report.AppendLine("- step " + (lastStep + 1) + " passed in " + ((T - stepAt) / Tps) + " s");
                    lastStep = tv.Step; stepAt = T; stuckSaid = false; lastActKey = null;
                    // A belt that fed a tower last step keeps feeding it: remember the tower (split or straight).
                    foreach (var k in doneThisStep) if (k.StartsWith("feed ") && int.TryParse(k.Substring(k.LastIndexOf(' ') + 1), out int fedId)) fedTowers.Add(fedId);
                    doneThisStep.Clear(); pendingJunction = 0;   // a junction laid for the last step is not this step's
                    Say("step " + (tv.Step + 1) + " of " + tv.Steps + ", mission " + tv.Mission + " \"" + MissionPlan.Line(tv.MissionText, tv.MissionCount, tv.MissionTotal) + "\": \"" + tv.Text + "\"  allow: " + string.Join(" ", tv.Allow) + (tv.Button.Length > 0 ? "  button: " + tv.Button : ""));
                }
                if (T % Every == 0) Act(tv, refusals);
                // A wait step (pileReached) takes its time by design: three times as long before it counts as stuck, twice before giving
                // up. A fight that lasts until the enemies are dead (enemiesDead) gets 90 s, no more (20 Nov, shift-game-design: rules 95
                // made guided-stone's "Hold until dawn" take 64 s; the map moves the tower spots to see the road, and a blind setup must
                // still fail here).
                string trigger = (string)StepRule(tv)?["trigger"];
                bool wait = trigger == "pileReached";
                float stuckTimes = wait ? 3f : trigger == "enemiesDead" ? 1.5f : 1f;
                if (T - stepAt > stuckTimes * StuckAfter && !stuckSaid)
                {
                    stuckSaid = true;
                    string s = "- STUCK on step " + (tv.Step + 1) + " for " + (int)Math.Round(stuckTimes * StuckAfter / Tps) + " s: \"" + tv.Text + "\" (shows: " + string.Join(" ", tv.Allow) + ")";
                    report.AppendLine(s); Say(s);
                    Stuck.Add(tv.GameId + " step " + (tv.Step + 1));
                }
                if (T - stepAt > (wait ? 2 : 1) * GiveUpAfter) { report.AppendLine("- gave up on step " + (tv.Step + 1) + " after " + (wait ? 6 : 3) + " min"); Say("gave up"); break; }
                sim.Tick();
                // 16 Nov, sim bacb9c1: a step that passes on its first look, before he did anything, teaches nothing: a fail line.
                if (sim.State.Tutorial.MetAtStart && metSaid.Add(sim.State.Tutorial.GameId + " " + sim.State.Tutorial.Step))
                {
                    // 19 Nov (content's repair step): a step with a "skippedText" may pass at once on purpose (nothing was hurt).
                    string skipped = (string)StepNode(sim.State.Tutorial)?["skippedText"];
                    string f = skipped != null
                        ? "- step " + (sim.State.Tutorial.Step + 1) + " skipped on its first look, as content allows: \"" + skipped + "\""
                        : "- FAIL step " + (sim.State.Tutorial.Step + 1) + " passed on its first look, before he did anything: \"" + sim.State.Tutorial.Text + "\"";
                    report.AppendLine(f); Say(f);
                }
                var ph = sim.State.Clock.Phase;
                if (ph != lastPhase)
                {
                    if (lastPhase == Phase.Night) nights.Add("night held, core " + (int)sim.State.Hearthfire.Hp + " of " + (int)sim.State.Hearthfire.MaxHp);
                    Say("phase " + ph); lastPhase = ph;
                }
            }
            tv = sim.State.Tutorial;
            if (tv.Finished && lastStep >= 0) report.AppendLine("- step " + (lastStep + 1) + " passed in " + ((T - stepAt) / Tps) + " s");
            report.AppendLine("Result: " + (tv.Finished ? "finished" : sim.Outcome == Outcome.Lost ? "LOST" : "not finished") + " at " + When(T) + (nights.Count > 0 ? "; " + string.Join("; ", nights) : "") + ".");
            if (refusals.Count > 0) report.AppendLine("Refusals: " + string.Join("; ", refusals.Select(kv => kv.Key + " (" + kv.Value + ")")) + ".");
            if (!tv.Finished) NotFinished.Add(tv.GameId + " (step " + (tv.Step + 1) + " of " + tv.Steps + ")");
            Say("end of " + tv.GameId + ": " + (tv.Finished ? "finished" : sim.Outcome.ToString()));
            return tv.Finished && tv.NextGame >= 0 && !string.IsNullOrEmpty(tv.NextGameId) ? (tv.NextGameId, tv.NextMap) : (null, null);
        }

        string StartMap()
        {
            var j = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(content, "tutorial.json")));
            string start = (string)j["start"];
            if (j["games"] is Newtonsoft.Json.Linq.JArray games)
                foreach (var g in games) if ((string)g["id"] == start) return (string)g["map"];
            return "first";
        }

        // One try a second at most for the same thing, so a refusal is not hammered.
        bool Once(string key)
        {
            if (doneThisStep.Contains(key)) return false;
            if (key == lastActKey && T - lastActTick < Tps) return false;
            lastActKey = key; lastActTick = T; acting = key; return true;
        }

        // What already worked on this step: a player does not place or draw the same thing twice.
        readonly HashSet<string> doneThisStep = new HashSet<string>();
        readonly HashSet<string> metSaid = new HashSet<string>();   // each step's "passed on its first look" said once
        string acting;

        void Do(Command cmd, string why, Dictionary<string, int> refusals)
        {
            var r = sim.Apply(cmd);
            if (r.Ok && acting != null) doneThisStep.Add(acting);
            if (r.Ok) run?.AppendLine(CommandLog.Line(T, cmd));
            string words = r.Ok ? "" : (cmd is PlaceBelt ? reasons.BridgeShort(r.Reason, r.Bridges != null ? r.Bridges.Count : 0, r.BridgeCost != null ? new Dictionary<string, int>(r.BridgeCost) : null) : null) ?? reasons.Refused(r.Reason);
            Say((r.Ok ? "do " : "REFUSED ") + cmd.GetType().Name + "  (" + why + ")" + (r.Ok ? "" : ": " + r.Reason + " = \"" + words + "\""));
            if (!r.Ok) { string k = r.Reason + " = \"" + words + "\""; refusals[k] = refusals.TryGetValue(k, out int n) ? n + 1 : 1; }
        }

        void Act(TutorialView tv, Dictionary<string, int> refusals)
        {
            if (T - stepAt < 2 * Tps) return;   // he reads the sentence first
            var allow = new HashSet<string>(tv.Allow);
            if (tv.Button.Length > 0) { if (Once("button")) Do(new TutorialButton(tv.Button), "card button " + tv.Button, refusals); return; }
            // Free steps (12 Nov): what the step wants is its pass rule; he builds and belts towards it his own way.
            if (PlanStep(tv, allow, refusals)) return;
            // The sentence's order: a building to put down comes before the belt that joins it ("Put a junction
            // on the first belt, then draw..."), so place: tokens are tried first.
            foreach (var a in tv.Allow.OrderBy(x => x.StartsWith("place:") ? 0 : x == "belt" ? 1 : 2))
            {
                if (a.StartsWith("place:") && doneThisStep.Contains("place " + a.Substring(6))) continue;
                if (a == "belt" && doneThisStep.Contains("belt")) continue;
                // "Click the mason": he opens the card of the lit building, or of one of that kind.
                if (a.StartsWith("select:"))
                {
                    int id = tv.LookAt != 0 ? tv.LookAt : int.TryParse(a.Substring(7), out int n) ? n : FirstOf(a.Substring(7));
                    if (id != 0 && Once("select " + id)) { Do(new SelectBuilding(id), "click the " + a.Substring(7), refusals); return; }
                    continue;
                }
                if (a == "core:grow") { if (Once("grow") && sim.Check(new GrowHearthfire()).Ok) Do(new GrowHearthfire(), "Level up", refusals); return; }
                if (a == "card:upgrade" && tv.LookAt != 0) { if (Once("upgrade")) Do(new UpgradeBuilding(tv.LookAt), "card: Upgrade", refusals); return; }
                if (a == "card:pause" && tv.LookAt != 0) { if (Once("pause")) Do(new SetPaused(tv.LookAt, true), "card: Pause", refusals); return; }
                if (a == "hero:gather") { if (Once("gather")) Gather(refusals); return; }
                if (a == "hero:unload") { if (Once("unload")) Do(new HeroUnload(tv.LookAt != 0 ? tv.LookAt : sim.State.Hearthfire.Id), "hero: unload", refusals); return; }
            }
            // A step that only lets him walk, with a place shown: walk there.
            if (allow.Contains("hero:move") && tv.HasSpot && !allow.Any(a => a.StartsWith("place:") || a == "belt"))
            {
                var h = sim.State.Hero.Pos;
                if (Math.Abs(h.x - tv.Spot.x) + Math.Abs(h.y - tv.Spot.y) > 3f && Once("move")) Do(new HeroMove(tv.Spot), "click the ground there", refusals);
            }
        }

        int FirstOf(string kind)
        {
            var st = sim.State;
            for (int i = 0; i < st.Buildings.High; i++)
                if (st.Buildings.IsAlive(i) && st.BuildingKindName(st.Buildings.Get(i).Kind) == kind) return st.Buildings.Get(i).Id;
            return 0;
        }

        // The nearest known node with something left; with item, only a node that gives that item (content T0: stone is the
        // quarry rocks, not the trees beside them).
        void Gather(Dictionary<string, int> refusals, string item = null)
        {
            var st = sim.State;
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < st.Nodes.High; i++)
            {
                if (!st.Nodes.IsAlive(i)) continue;
                ref readonly var n = ref st.Nodes.Get(i);
                if (n.Remaining <= 0 || !st.NodeKnown(n)) continue;
                if (item != null && st.ItemName(n.Item) != item) continue;
                float d = Math.Abs(n.Pos.x - st.Hero.Pos.x) + Math.Abs(n.Pos.y - st.Hero.Pos.y);
                if (d < bestD) { bestD = d; best = n.Id; }
            }
            if (best != 0) Do(new HeroGather(best), "hero: gather", refusals);
        }

        // ----- the planner: the step's pass rule, then the shortest way there with the shown tools -----

        Newtonsoft.Json.Linq.JObject tutorialJson, buildingsJson;
        // A named place of a guided game (tutorial.json "places"), null when it has none.
        Vec2? PlacePos(string gameId, string name)
        {
            if (name == null) return null;
            StepRule(null);
            if (tutorialJson["games"] is Newtonsoft.Json.Linq.JArray games)
                foreach (var g in games)
                    if ((string)g["id"] == gameId && g["places"]?[name]?["pos"] is Newtonsoft.Json.Linq.JArray p && p.Count >= 2) return new Vec2((float)p[0], (float)p[1]);
            return null;
        }

        Newtonsoft.Json.Linq.JToken StepRule(TutorialView tv) => StepNode(tv)?["pass"];

        // The step's whole row in content's tutorial.json, or null.
        Newtonsoft.Json.Linq.JToken StepNode(TutorialView tv)
        {
            tutorialJson ??= Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(content, "tutorial.json")));
            if (tv == null) return null;
            if (tutorialJson["games"] is Newtonsoft.Json.Linq.JArray games)
                foreach (var g in games)
                    if ((string)g["id"] == tv.GameId && g["steps"] is Newtonsoft.Json.Linq.JArray steps)
                        foreach (var st in steps) if ((string)st["id"] == tv.Id) return st;
            return null;
        }

        // Each maker's recipes from content (in and out items); raw items come from a camp or a mine.
        List<(Dictionary<string, int> ins, Dictionary<string, int> outs)> Recipes(string kind)
        {
            buildingsJson ??= Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(content, "buildings.json")));
            var list = new List<(Dictionary<string, int>, Dictionary<string, int>)>();
            Newtonsoft.Json.Linq.JToken row = buildingsJson[kind] ?? (buildingsJson["buildings"] is Newtonsoft.Json.Linq.JObject bo ? bo[kind] : null);
            if (row == null && buildingsJson["buildings"] is Newtonsoft.Json.Linq.JArray ba) foreach (var r in ba) if ((string)r["id"] == kind) row = r;
            if (row?["recipes"] is Newtonsoft.Json.Linq.JArray rs)
                foreach (var r in rs)
                    list.Add((((Newtonsoft.Json.Linq.JObject)r["in"]).Properties().ToDictionary(q => q.Name, q => (int)q.Value),
                              ((Newtonsoft.Json.Linq.JObject)r["out"]).Properties().ToDictionary(q => q.Name, q => (int)q.Value)));
            return list;
        }

        // Who makes an item: any content building with a recipe for it (17 Nov: the arrow chain's stick and point makers were
        // missing from a hand list); one already standing first, so a prebuilt sawmill is used before a new one is placed.
        string MakerOf(string item)
        {
            if (item == "wood") return "lumber_camp";
            if (item == "stone") return "mine";
            Recipes("lumber_camp");   // loads buildingsJson
            string any = null;
            foreach (var p in buildingsJson.Properties())
            {
                if (!(p.Value is Newtonsoft.Json.Linq.JObject) || (bool?)p.Value["retired"] == true) continue;
                foreach (var r in Recipes(p.Name))
                    if (r.outs.ContainsKey(item)) { if (Of(p.Name).Count > 0) return p.Name; any ??= p.Name; }
            }
            return any;
        }

        List<int> Of(string kind)
        {
            var st = sim.State; var ids = new List<int>();
            if (kind == "hearthfire" || kind == "core") { ids.Add(st.Hearthfire.Id); return ids; }
            for (int i = 0; i < st.Buildings.High; i++)
                if (st.Buildings.IsAlive(i) && st.BuildingKindName(st.Buildings.Get(i).Kind) == kind) ids.Add(st.Buildings.Get(i).Id);
            ids.Sort();
            return ids;
        }

        // A belt whose end goes nowhere and carries the item: draw on from that last tile to the target (the takeover rule
        // turns the tile into the new line's head, the tile behind still hands into it).
        bool OpenEnd(string item, int to, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (!Allowed(allow, "belt") || doneThisStep.Contains("open end " + item + " " + to)) return false;
            var bs = sim.State.Belts;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                var p = bs.Get(i);
                if (p.Bridge || p.NextType != Hollowtide.Core.BeltNext.None || !TileCarries(p.Pos, item)) continue;
                var r = sim.RouteBeltPoints(p.Pos, DoorOf(to, p.Pos));
                if (!r.Ok || r.Points == null || r.Points.Count < 2) { Say("OPEN END NO " + item + " at " + p.Pos.x + "," + p.Pos.y + ": " + r.Reason); continue; }
                doneThisStep.Add("open end " + item + " " + to);
                Do(new PlaceBelt(new List<Vec2>(r.Points)), "draw on the " + item + " belt's open end", refusals);
                return true;
            }
            return false;
        }

        // Tiles seen carrying each item since the game began (17 Nov: a stone point passes a tile in a moment; "now" missed it).
        readonly Dictionary<string, HashSet<(int, int)>> seenOn = new Dictionary<string, HashSet<(int, int)>>();
        int seenAt = -1;
        void LookAtBelts()
        {
            if (seenAt == T) return;
            seenAt = T;
            var st = sim.State; var bi = st.BeltItems;
            for (int i = 0; i < bi.High; i++)
            {
                if (!bi.IsAlive(i)) continue;
                var p = st.Belts.Get(bi.Piece[i]).Pos;
                string name = st.ItemName(bi.Item[i]);
                if (!seenOn.TryGetValue(name, out var set)) seenOn[name] = set = new HashSet<(int, int)>();
                set.Add(((int)Math.Round(p.x * 2), (int)Math.Round(p.y * 2)));
            }
        }
        // Has the item ridden this tile (now or before), and is a belt still there?
        bool TileCarried(Vec2 pos, string item)
        {
            LookAtBelts();
            return seenOn.TryGetValue(item, out var set) && set.Contains(((int)Math.Round(pos.x * 2), (int)Math.Round(pos.y * 2)));
        }

        // Is the item on the belt tile at this spot now?
        bool TileCarries(Vec2 pos, string item)
        {
            var st = sim.State;
            var bi = st.BeltItems;
            for (int i = 0; i < bi.High; i++)
            {
                if (!bi.IsAlive(i) || st.ItemName(bi.Item[i]) != item) continue;
                var p = st.Belts.Get(bi.Piece[i]).Pos;
                if (Math.Abs(p.x - pos.x) < 0.1f && Math.Abs(p.y - pos.y) < 0.1f) return true;
            }
            return false;
        }

        // Does this junction carry the item: one of it on a belt tile that runs into it or out of it? (17 Nov, guided-stone seed 8: the
        // junction sim offered sat on the wood belt; following tiles from the maker also caught belts passing beside it.)
        bool Carries(int junction, string item)
        {
            var st = sim.State;
            var at = PosOf(junction);
            var bi = st.BeltItems;
            for (int i = 0; i < bi.High; i++)
            {
                if (!bi.IsAlive(i) || st.ItemName(bi.Item[i]) != item) continue;
                // On a belt tile that runs into the junction or out of it (a belt passing beside it does not count).
                var bp = st.Belts.Get(bi.Piece[i]);
                bool Touches(Vec2 q) => Math.Abs(q.x - at.x) <= 0.55f && Math.Abs(q.y - at.y) <= 0.55f;
                if (Touches(bp.To) || Touches(bp.From)) return true;
            }
            return false;
        }

        // A building with doors (18 Nov, sim rules 36): the door tile nearest the belt, so the line ends on a door and is not refused
        // no_door; a building without doors: its middle, as before.
        readonly List<(Vec2 at, int side)> doorBuf = new List<(Vec2 at, int side)>();
        Vec2 DoorOf(int id, Vec2 from)
        {
            if (!sim.World.Buildings.TryResolve(id, out int slot)) return PosOf(id);
            sim.World.Doors(slot, doorBuf);
            if (doorBuf.Count == 0) return PosOf(id);
            float h = sim.World.Grid.CellSize * 0.5f, bd = float.MaxValue;
            Vec2 best = PosOf(id);
            foreach (var (at, side) in doorBuf)
            {
                var inner = new Vec2(at.x - (side == 1 ? h : side == 3 ? -h : 0), at.y - (side == 0 ? h : side == 2 ? -h : 0));
                float dx = inner.x - from.x, dy = inner.y - from.y, dd = dx * dx + dy * dy;
                if (dd < bd) { bd = dd; best = inner; }
            }
            return best;
        }

        Vec2 PosOf(int id)
        {
            var st = sim.State;
            if (id == st.Hearthfire.Id) return st.Hearthfire.Pos;
            for (int i = 0; i < st.Buildings.High; i++) if (st.Buildings.IsAlive(i) && st.Buildings.Get(i).Id == id) return st.Buildings.Get(i).Pos;
            return st.Hearthfire.Pos;
        }

        bool Allowed(HashSet<string> allow, string token) => allow.Count == 0 || allow.Contains(token);

        // One action a call at most; true when he did (or tried) something this second.
        bool PlanStep(TutorialView tv, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            LookAtBelts();
            var rule = StepRule(tv);
            if (rule == null) return false;
            string trigger = (string)rule["trigger"], kind = (string)rule["kind"], item = (string)rule["item"];
            int count = (int?)rule["count"] ?? 1;
            switch (trigger)
            {
                case "buildingPlaced":
                    // 19 Nov, the Tutorial's camps step: "count" of them, on the gold spots sim proposes when it gives any.
                    if (Of(kind).Count >= count) return false;
                    if (tv.Spots.Count > 0 && (string.IsNullOrEmpty(tv.SpotsKind) || tv.SpotsKind == kind)) return PlaceOnSpot(kind, tv, allow, refusals);
                    return Place(kind, allow, refusals);
                // 19 Nov, the Tutorial's junction step: a junction on the belt into the first tower, belted on to the second.
                case "junctionSplit":
                    {
                        string toKind = kind == null || kind == "belt_junction" ? "ballista_mast" : kind;   // content names the junction itself (19 Nov)
                        var to = Of(toKind);
                        if (to.Count == 0) return Place(toKind, allow, refusals);
                        if (doneThisStep.Contains("split " + to[to.Count - 1])) return false;   // laid: wait for the wood to run
                        var feeders = Of("volley_tower");
                        var near = feeders.Count > 0 ? PosOf(feeders[feeders.Count - 1]) : sim.State.Hearthfire.Pos;
                        return Junction(near, j => Belt(j, to[to.Count - 1], "split the wood off to the " + toKind, allow, refusals, "split " + to[to.Count - 1]), allow, refusals, item ?? "wood");
                    }
                case "itemsArrived":
                    {
                        var to = Of(kind);
                        if (to.Count == 0) return Place(kind, allow, refusals);
                        return Feed(item, to[to.Count - 1], allow, refusals);
                    }
                case "itemsMade":
                case "buildingLight":
                    {
                        var at = Of(kind);
                        if (at.Count == 0) return Place(kind, allow, refusals);
                        int maker = at[at.Count - 1];
                        foreach (var r in Recipes(kind))
                        {
                            if (item != null && !r.outs.ContainsKey(item)) continue;
                            foreach (var input in r.ins.Keys)
                            {
                                // A light wants every producer joined in (the green step: a second camp into the maker).
                                if (trigger == "buildingLight") { foreach (var p in Of(MakerOf(input) ?? "")) if (Join(p, maker, allow, refusals)) return true; }
                                else if (Feed(input, maker, allow, refusals)) return true;
                            }
                            if (item != null) break;
                        }
                        // Its output must go somewhere or it stops: to the fire.
                        return Belt(maker, sim.State.Hearthfire.Id, "out of the " + kind + " to the fire", allow, refusals);
                    }
                // 19 Nov, the repair lesson: what the arrow points at (a ruin first, else the most hurt building or wall piece), select
                // it and press R, one at a time.
                case "nothingHurt":
                    return RepairWorst(refusals);
                // 19 Nov, the guided opening's "save" step: wait while the camps keep filling the pile.
                // A wait for an item in the pile: make sure ONE maker of it stands, fed and belted to the fire, and wait, as a plain
                // player does (20 Nov, his planksWait 80 to 20: the bot built three sawmills here, which the step never asks for, and
                // hid how long the wait really was). Nothing to do for an item no building makes.
                case "pileReached":
                    if (rule["items"] is Newtonsoft.Json.Linq.JObject waitFor)
                        foreach (var p in waitFor.Properties())
                        {
                            string mk = MakerOf(p.Name);
                            if (mk != null && Produce(mk, p.Name, allow, refusals, 1)) return true;
                        }
                    return false;
                // The tower steps: a tower of the kind within reach of the night's road (the step's place first, else a road
                // point a little way out from the fire). Sim says "too_far_from_road" when the one he stood is not: another, closer.
                case "towerCovers":
                    {
                        var towers = Of(kind);
                        bool tooFar = tv.Why == "too_far_from_road";
                        if (towers.Count >= count && !tooFar) return false;
                        if (!Allowed(allow, "place:" + kind)) return false;
                        var hint = tv.HasSpot && !tooFar ? tv.Spot : RoadPoint();
                        if (!Once("cover " + kind + " " + towers.Count)) return false;
                        if (FreeSpot(kind, hint, out var at, out int rot, out string why, nearest: true)) { Do(new PlaceBuilding(kind, at, rot), "by the monsters' road: " + why, refusals); return true; }
                        Do(new PlaceBuilding(kind, hint, 0), "nothing fits by the road", refusals);
                        return true;
                    }
                case "towerFed":
                case "towerHolding":
                    {
                        var towers = Of(kind);
                        if (towers.Count < count) return Place(kind, allow, refusals);
                        string what = item ?? "wood";
                        foreach (var t in towers) if (!fedTowers.Contains(t) && Feed(what, t, allow, refusals)) return true;
                        return false;
                    }
                case "selected":
                    {
                        var ids = Of(kind);
                        if (ids.Count > 0 && Once("select " + ids[0])) { Do(new SelectBuilding(ids[0]), "click the " + kind, refusals); return true; }
                        return false;
                    }
                // A unit of that kind into the place (content's mage step, 17 Nov): click it, then right click by the place.
                case "unitNear":
                    {
                        Vec2? at = tv.HasPlace ? tv.Place : PlacePos(tv.GameId, (string)rule["place"]);
                        if (at == null || !Allowed(allow, "unit:move")) return false;
                        var u = sim.State.Units;
                        for (int i = 0; i < u.High; i++)
                        {
                            if (!u.IsAlive(i) || sim.State.UnitKindName(u.Kind[i]) != kind) continue;
                            float dx = u.X[i] - at.Value.x, dy = u.Y[i] - at.Value.y;
                            if (dx * dx + dy * dy <= 4f) return true;   // there: wait for the step
                            if (Once("move " + kind + " " + T / (Tps * 5))) Do(new MoveUnits(new List<int> { u.IdOf(i) }, at.Value), "click the " + kind + ", right click by the " + (string)rule["place"], refusals);
                            return true;
                        }
                        return false;
                    }
                // Walk to the marked place (content T0 "walk", "away"): right click the spot the step shows.
                case "heroNear":
                    {
                        if (!tv.HasSpot) return false;
                        var hp = sim.State.Hero.Pos;
                        if (Math.Abs(hp.x - tv.Spot.x) + Math.Abs(hp.y - tv.Spot.y) <= 2f) return true;   // there: wait for the step
                        if (Once("walk " + T / (Tps * 5))) Do(new HeroMove(tv.Spot), "right click the marked spot", refusals);
                        return true;
                    }
                // The night's enemies dead (content T0 "bow", "clump"): the bow shoots by itself, so he waits; with the sword he
                // right clicks near them, the way the step says.
                case "enemiesDead":
                    {
                        // A step that names the bow ("Take the bow (Tab) for the bats"): Tab first if he holds the sword.
                        bool wantsBow = (tv.Text ?? "").IndexOf("bow", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (wantsBow && sim.State.Hero.Weapon == Weapon.Sword && Allowed(allow, "hero:weapon"))
                        {
                            if (Once("bow for this")) Do(new HeroToggleWeapon(), "press Tab for the bow", refusals);
                            return true;
                        }
                        if (sim.State.Hero.Weapon != Weapon.Sword && !tv.HasSpot) return false;
                        // Right click near them is a walk there: the step's arrow spot when it has one (arrowToEnemy).
                        if (!tv.HasSpot) { if (metSaid.Add("no spot " + tv.GameId + " " + tv.Step)) Say("sword step with no spot to walk to (sim gives arrowToEnemy no Spot)"); return true; }
                        if (Once("walk to them " + T / (Tps * 3))) Do(new HeroMove(tv.Spot), "right click near them", refusals);
                        return true;
                    }
                // Something on his back (content T0 "chop", "dig"): gather that item, from a node that gives it.
                case "heroCarrying":
                    {
                        if (!Allowed(allow, "hero:gather")) return false;
                        var hc = sim.State.Hero;
                        if (hc.State == HeroState.Gathering) return true;   // at it: let him work
                        if (Once("gather " + item + " " + T / (Tps * 5))) Gather(refusals, item);
                        return true;
                    }
                // Wood carried home by hand (content T0 "carry it home"): gather until his back is full, then unload at the fire.
                case "handedToCore":
                    {
                        var h = sim.State.Hero;
                        int carried = Math.Max(h.StackCount, h.StackCounts[0] + h.StackCounts[1]);
                        bool carrying = carried > 0;
                        // Home once his back holds the step's count (or is full), or he stopped gathering with something on it.
                        bool enough = carried >= Math.Max(1, Math.Min(count, h.StackMax > 0 ? h.StackMax : count));
                        if ((enough || (carrying && h.State != HeroState.Gathering && h.State != HeroState.Walking)) && Allowed(allow, "hero:unload"))
                        {
                            if (Once("unload " + T / (Tps * 5))) Do(new HeroUnload(sim.State.Hearthfire.Id), "right click the fire to unload", refusals);
                            return true;   // on his way home: no gathering meanwhile
                        }
                        if (!carrying && Allowed(allow, "hero:gather") && Once("gather " + T / (Tps * 5))) { Gather(refusals, item); return true; }
                        return carrying;
                    }
                // The hero tutorial's triggers (content T0, sim bacb9c1): what his keys and the hero box do.
                case "heroWeapon":
                    {
                        string want = (string)rule["weapon"];
                        string now = sim.State.Hero.Weapon.ToString().ToLowerInvariant();
                        if ((want == null || !now.Contains(want.ToLowerInvariant())) && Once("weapon")) { Do(new HeroToggleWeapon(), "press Tab", refusals); return true; }
                        return false;
                    }
                case "heroRecalled":
                    if (Once("recall")) { Do(new RecallHero(), "press Shift+H", refusals); return true; }
                    return false;
                case "unitsCalled":
                    if (Once("call")) { Do(new HeroCallUnits(12f), "press C", refusals); return true; }
                    return false;
                case "unitsReleased":
                    if (Once("release")) { Do(new HeroReleaseUnits(), "press V", refusals); return true; }
                    return false;
                case "focusSet":
                    {
                        string focus = (string)rule["focus"] ?? "nearest";
                        // Every unit he has (the hero's own included), as the Focus first box sets the selected ones.
                        var ids = new List<int>();
                        var us = sim.State.Units;
                        for (int i = 0; i < us.High; i++) if (us.IsAlive(i)) ids.Add(us.IdOf(i));
                        if (Once("focus " + focus)) { Do(new SetFocus(ids, focus), "Focus first: " + focus, refusals); return true; }
                        return false;
                    }
                // Mend a hurt wall (content's repair step, 17 Nov): the Repair tool (Y) on the most hurt piece.
                case "wallMended":
                    {
                        if (!Allowed(allow, "wall:repair")) return false;
                        var ws = sim.State.Walls;
                        int worst = -1; float low = 1f;
                        for (int i = 0; i < ws.High; i++)
                            if (ws.IsAlive(i)) { var w = ws.Get(i); if (w.MaxHp > 0f && w.Hp < w.MaxHp && w.Hp / w.MaxHp < low) { low = w.Hp / w.MaxHp; worst = i; } }
                        if (worst < 0) return false;
                        if (Once("mend " + ws.Get(worst).Id + " " + T / (Tps * 5))) Do(new RepairWall(ws.Get(worst).Id), "press Y, click the hurt wall", refusals);
                        return true;
                    }
                // 19 Nov (the Tutorial's ammo step): the better ammo belted into the tower until it shoots it.
                case "ammoChanged":
                    {
                        var towers = Of(kind ?? "arrow_tower");
                        if (towers.Count == 0) return Place(kind ?? "arrow_tower", allow, refusals);
                        string what = item ?? "stone_arrow";
                        foreach (var t in towers) if (Feed(what, t, allow, refusals)) return true;
                        return false;
                    }
                case "wallEdges":
                    return Wall(kind ?? "palisade", count, refusals);
                case "coreLevel":
                    if (Allowed(allow, "core:grow") && sim.Check(new GrowHearthfire()).Ok && Once("grow")) { Do(new GrowHearthfire(), "Level up", refusals); return true; }
                    return false;
            }
            return false;
        }

        // A wall of count pieces on open ground near the fire, a row tried at a time; a gate goes into the middle of the last line
        // he laid (wallEdges, content T1: six palisade pieces, then a gate).
        (Vec2 a, Vec2 b)? lastWall;
        // No belt tile and no building along the line from a to b.
        bool OpenGround(Vec2 a, Vec2 b)
        {
            var st = sim.State;
            float len = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
            for (float s = 0f; s <= len + 0.01f; s += 0.5f)
            {
                float f = len > 0f ? s / len : 0f;
                float x = a.x + (b.x - a.x) * f, y = a.y + (b.y - a.y) * f;
                for (int i = 0; i < st.Belts.High; i++)
                    if (st.Belts.IsAlive(i)) { var p = st.Belts.Get(i).Pos; if (Math.Abs(p.x - x) < 0.75f && Math.Abs(p.y - y) < 0.75f) return false; }
                for (int i = 0; i < st.Buildings.High; i++)
                    if (st.Buildings.IsAlive(i)) { var bd = st.Buildings.Get(i); if (Math.Abs(bd.Pos.x - x) <= bd.Half + 0.5f && Math.Abs(bd.Pos.y - y) <= bd.Half + 0.5f) return false; }
            }
            return true;
        }

        bool Wall(string kind, int count, Dictionary<string, int> refusals)
        {
            // 19 Nov (the Tutorial's wall step counts gates): no wall of his yet, so the wall across the right goes first, then
            // its gate is made from it on the next try.
            if (kind.StartsWith("gate") && lastWall == null) { kind = "palisade"; count = Math.Max(count, 6); }
            if (!Once("wall " + kind + " " + count)) return false;
            var c = sim.State.Hearthfire.Pos;
            if (kind.StartsWith("gate") && lastWall is (Vec2 a0, Vec2 b0))
            {
                // 19 Nov (Yassine, "like in Age of Mythology"): a gate is made from the wall, not placed. He clicks the piece in the
                // middle of the line he laid and presses Make gate (L) on its card.
                var mid = new Vec2((a0.x + b0.x) / 2f, (a0.y + b0.y) / 2f);
                var ws = sim.State.Walls;
                int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < ws.High; i++)
                {
                    if (!ws.IsAlive(i)) continue;
                    var w = ws.Get(i);
                    float mx = (w.From.x + w.To.x) / 2f - mid.x, my = (w.From.y + w.To.y) / 2f - mid.y;
                    if (mx * mx + my * my < bd) { bd = mx * mx + my * my; best = i; }
                }
                if (best >= 0) Do(new MakeGate(ws.Get(best).Id), "click a piece of his wall, Make gate (L)", refusals);
                return true;
            }
            // 17 Nov (content, seed 9 with the sawmill): a row north of the fire ran over the sawmill's belt and never counted. The
            // wall now goes on the right, across the way the right rift comes (spawnRight 34,0), on ground with no belt or
            // building, then the old rows north and south as a fallback.
            var tries = new List<(Vec2 a, Vec2 b)>();
            foreach (float dx in new[] { 8f, 10f, 12f, 6f, 14f })
            {
                var a = new Vec2((float)Math.Round(c.x) + dx, (float)Math.Round(c.y) - count / 2f);
                tries.Add((a, new Vec2(a.x, a.y + count)));
            }
            foreach (float dy in new[] { 8f, -8f, 10f, -10f, 12f, -12f, 6f, -6f })
            {
                var a = new Vec2((float)Math.Round(c.x) - count / 2f, (float)Math.Round(c.y) + dy);
                tries.Add((a, new Vec2(a.x + count, a.y)));
            }
            foreach (var (a, b) in tries)
            {
                if (!OpenGround(a, b) || !sim.Check(new PlaceWall(a, b, kind)).Ok) continue;
                lastWall = (a, b);
                Do(new PlaceWall(a, b, kind), "a wall of " + count, refusals);
                return true;
            }
            Say("no open row near the fire for a wall of " + count);
            return false;
        }

        // On the first gold spot sim proposes (best first), one building a try.
        bool PlaceOnSpot(string kind, TutorialView tv, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (kind == null || !Allowed(allow, "place:" + kind)) return false;
            if (!Once("spot " + kind + " " + Of(kind).Count)) return false;
            var hint = tv.Spots[0];
            if (FreeSpot(kind, hint, out var at, out int rot, out string why, nearest: true)) { Do(new PlaceBuilding(kind, at, rot), "on the gold spot: " + why, refusals); return true; }
            Do(new PlaceBuilding(kind, hint, 0), "on the gold spot as it is", refusals);
            return true;
        }

        bool Place(string kind, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (kind == null || !Allowed(allow, "place:" + kind)) return false;
            if (!Once("place " + kind + " " + Of(kind).Count)) return false;   // one a try, and another once that one stands
            var near = Around(kind);
            if (FreeSpot(kind, near, out var at, out int rot, out string why)) { Do(new PlaceBuilding(kind, at, rot), why, refusals); return true; }
            Do(new PlaceBuilding(kind, near, 0), "nothing fits near where he looked", refusals);
            return true;
        }

        // A belt of the item into the target: from its maker straight, else a junction on a belt near the maker
        // splits one off. No maker yet: build one first.
        bool Feed(string item, int to, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            // 17 Nov (content's arrow chain: the sawmill's planks run to an open end): a belt end carrying the item that goes
            // nowhere is drawn on to the target from its last tile, before any maker is looked for.
            if (OpenEnd(item, to, allow, refusals)) return true;
            string mk = MakerOf(item);
            if (mk == null) return false;
            var makers = Of(mk);
            if (makers.Count == 0) return Place(mk, allow, refusals);
            int from = makers[makers.Count - 1];
            if (doneThisStep.Contains("feed " + from + " " + to)) return false;
            var r = sim.RouteBelt(from, to);
            if (r.Ok) return Belt(from, to, "feed " + item, allow, refusals, "feed " + from + " " + to) && Fed(to);
            // The maker's output is taken: split its belt. The target's input is taken: join into its belt.
            // No free output, or no way round the belts already there (sim a08df40 answers no_route for a maker
            // whose one output is taken): split its belt with a junction, as the step's sentence says.
            // No free output: the junction goes on the taken output belt itself (sim 9bf7d39 OutputAt).
            // sim 26c9b3c: a junction already standing with a free side toward the target: start the belt there.
            // 17 Nov (content, guided-stone seed 8): sim answered a junction on the combiner's wood belt in, so the second tower
            // got wood; it is taken only when the item is on the belt at it.
            if (r.Reason == "no_output" && r.FromJunction && Carries(r.OutputTo, item)) return Belt(r.OutputTo, to, "from the junction already on the belt", allow, refusals, "feed " + from + " " + to);
            // FTT-418 (rules 150): a one entry building whose entry has a belt carrying this item already is fed (the stone's belt, say): no second line.
            if ((r.Reason == "no_output" || r.Reason == "no_route") && EntryCarries(to, item)) return false;
            if ((r.Reason == "no_output" || r.Reason == "no_route") && doneThisStep.Contains("joined " + to + " " + item)) return MergeAtEntry(to, allow, refusals);
            // ... and one whose entry carries another item takes this one by a line joined into that belt: a junction on the maker's belt, then the line.
            if ((r.Reason == "no_output" || r.Reason == "no_route") && !doneThisStep.Contains("split tried " + from + " " + to) && Junction(r.Reason == "no_output" ? r.OutputAt : PosOf(from), j => sim.RouteBelt(j, to).Reason == "no_branch" && EntryTile(to, out _) ? JoinIntoEntry(j, to, item, allow, refusals) : Belt(j, to, "split " + item + " off at a junction", allow, refusals, "feed " + from + " " + to), allow, refusals, item)) return true;
            if (r.Reason == "no_input") return Junction(PosOf(to), j => Belt(from, j, "join " + item + " in at a junction", allow, refusals, "feed " + from + " " + to), allow, refusals);
            // FTT-418 (rules 150): a building with one entry tile whose entry already has a belt (the stone's) takes the second item by a belt joined
            // into that belt, not into the building: a junction on the maker's own belt, then a line from it ending on the belt at the entry.
            if (r.Reason == "no_branch" && !EntryCarries(to, item)) return Junction(PosOf(from), j => JoinIntoEntry(j, to, item, allow, refusals), allow, refusals, item);
            // Any other no from the route planner: said once a step, with the player's words for it.
            if (Once("route no " + from + " " + to)) { acting = null; Say("ROUTE NO from " + mk + " to " + to + " for " + item + ": " + r.Reason + " = \"" + reasons.Route(r.Reason, mk, "tower") + "\""); }
            return false;
        }

        // A producer joined into a target that already has its input belt: straight if it can, else into a
        // junction on a belt near the target.
        bool Join(int from, int to, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (doneThisStep.Contains("join " + from + " " + to)) return false;
            var r = sim.RouteBelt(from, to);
            if (r.Ok) return Belt(from, to, "join into the " + to, allow, refusals, "join " + from + " " + to);
            if (r.Reason != "no_input") return false;   // no free output: this one is joined already
            return Junction(PosOf(to), j => Belt(from, j, "join at a junction", allow, refusals, "join " + from + " " + to), allow, refusals);
        }

        // A junction on the belt tile nearest a point (within 10 m), then the belt the caller wants from or to it.
        int pendingJunction;
        readonly Dictionary<int, int> junctionTries = new Dictionary<int, int>();
        // carrying: a tile with that item on it comes first (17 Nov, guided-stone seed 8: the nearest tile was on the wood belt).
        bool Junction(Vec2 near, Func<int, bool> then, HashSet<string> allow, Dictionary<string, int> refusals, string carrying = null)
        {
            if (!Allowed(allow, "place:belt_junction") || !Allowed(allow, "belt")) return false;
            // One junction per feed: the one he just laid is used, kept for the next tries, never stacked with a second.
            if (pendingJunction != 0 && Of("belt_junction").Contains(pendingJunction))
            {
                int j = pendingJunction;
                if (then(j)) { pendingJunction = 0; return true; }
                if (Once("junction route no " + j)) { acting = null; Say("ROUTE NO from the junction " + j + ": the belt from it was not laid"); }
                // 17 Nov (guided-stone seed 7, the arrow chain): a junction no belt can leave is given up after a few tries and
                // the next tile is tried, instead of waiting on it for good.
                junctionTries[j] = junctionTries.TryGetValue(j, out int n) ? n + 1 : 1;
                if (junctionTries[j] < 4) return true;   // waits on this junction a little
                Say("giving up on the junction " + j + ", trying another tile");
                pendingJunction = 0;
            }
            var tiles = sim.State.BeltTiles.Where(t => Math.Abs(t.Pos.x - near.x) + Math.Abs(t.Pos.y - near.y) <= 10f)
                .OrderBy(t => Math.Abs(t.Pos.x - near.x) + Math.Abs(t.Pos.y - near.y)).ToList();
            // Only on a tile that carries the item (17 Nov, guided-stone seed 7: with no arrow on the belt that moment, junctions
            // went on the plank belt and on its crossing with the arrow belt, and none could feed the tower). None yet: wait.
            if (carrying != null)
            {
                tiles = tiles.Where(t => TileCarried(t.Pos, carrying)).ToList();
                if (tiles.Count == 0) { if (Once("wait for " + carrying)) Say("no " + carrying + " on a belt near yet: waiting"); return true; }
            }
            foreach (var t in tiles)
                foreach (int rot in new[] { 0, 90, 180, 270 })
                    if (sim.Check(new PlaceBuilding("belt_junction", t.Pos, rot)).Ok)
                    {
                        if (!Once("junction " + t.Pos.x + "," + t.Pos.y)) return false;
                        var before = Of("belt_junction");
                        Do(new PlaceBuilding("belt_junction", t.Pos, rot), "a junction on the belt", refusals);
                        var after = Of("belt_junction").Except(before).ToList();
                        if (after.Count > 0) pendingJunction = after[0];
                        return true;
                    }
            // No belt tile takes a junction: try the nearest once, so the log says why.
            if (tiles.Count > 0 && Once("junction why " + tiles[0].Pos.x + "," + tiles[0].Pos.y)) { Do(new PlaceBuilding("belt_junction", tiles[0].Pos, 0), "a junction, though the check said no", refusals); return true; }
            if (tiles.Count == 0 && Once("junction none")) Say("no belt tile within 10 m to put a junction on");
            return false;
        }

        // Towers fed in an earlier step stay fed: the next step's second tower is the one to feed.
        readonly HashSet<int> fedTowers = new HashSet<int>();
        bool Fed(int to) { if (doneThisStep.Any(k => k.EndsWith(" " + to))) fedTowers.Add(to); return true; }

        bool Belt(int from, int to, string why, HashSet<string> allow, Dictionary<string, int> refusals, string key = null)
        {
            if (!Allowed(allow, "belt")) return false;
            key ??= "belt " + from + " " + to;
            if (doneThisStep.Contains(key)) return false;
            var r = sim.RouteBelt(from, to);
            if (!r.Ok || r.Points == null || r.Points.Count < 2)
            {
                if (!doneThisStep.Contains("said belt no " + from + " " + to)) { doneThisStep.Add("said belt no " + from + " " + to); Say("BELT NO " + why + " (" + from + " to " + to + "): " + r.Reason); }
                return false;
            }
            if (!Once(key)) return true;
            Do(new PlaceBelt(new List<Vec2>(r.Points)), why, refusals);
            return true;
        }

        // A valid spot within 6 tiles of the hint, picked by the seed (so three seeds build in three places).
        // A camp or mine takes the spot whose reach is enough (InReach >= Needed) when there is one.
        bool Produce(string makerKind, string item, HashSet<string> allow, Dictionary<string, int> refusals, int most = 3)
        {
            var at = Of(makerKind);
            if (at.Count < most && Place(makerKind, allow, refusals)) return true;
            foreach (var maker in at)
            {
                foreach (var r in Recipes(makerKind))
                {
                    if (item != null && !r.outs.ContainsKey(item)) continue;
                    foreach (var input in r.ins.Keys) if (Feed(input, maker, allow, refusals)) return true;
                    break;
                }
                if (Belt(maker, sim.State.Hearthfire.Id, "out of the " + makerKind + " to the fire", allow, refusals)) return true;
            }
            return false;
        }

        bool RepairWorst(Dictionary<string, int> refusals)
        {
            var st = sim.State;
            int bestB = -1, bestW = -1; float low = 1f; bool ruin = false;
            for (int i = 0; i < st.Buildings.High; i++)
            {
                if (!st.Buildings.IsAlive(i)) continue;
                var b = st.Buildings.Get(i);
                if (b.Id == st.Hearthfire.Id) continue;
                if (b.Wrecked) { if (!ruin) { ruin = true; bestB = i; } continue; }
                if (!ruin && b.MaxHp > 0f && b.Hp < b.MaxHp - 0.5f && b.Hp / b.MaxHp < low) { low = b.Hp / b.MaxHp; bestB = i; }
            }
            if (!ruin)
                for (int i = 0; i < st.Walls.High; i++)
                {
                    if (!st.Walls.IsAlive(i)) continue;
                    var w = st.Walls.Get(i);
                    if (w.MaxHp > 0f && w.Hp < w.MaxHp && w.Hp / w.MaxHp < low) { low = w.Hp / w.MaxHp; bestW = i; bestB = -1; }
                }
            if (bestB >= 0)
            {
                var b = st.Buildings.Get(bestB);
                if (!Once("mend " + b.Id + " " + (int)(b.Hp / 10f))) return false;
                Do(new SelectBuilding(b.Id), "click what the arrow shows", refusals);
                if (ruin) Do(new Rebuild(b.Id), "R: Restore", refusals); else Do(new RepairBuilding(b.Id), "R: Repair", refusals);
                return true;
            }
            if (bestW >= 0)
            {
                var w = st.Walls.Get(bestW);
                if (!Once("mend wall " + w.Id + " " + (int)(w.Hp / 10f))) return false;
                Do(new RepairWall(w.Id), "click the hurt wall piece, R: Repair", refusals);
                return true;
            }
            return false;
        }

        // A point of the night's road 8 m or more from the fire, the nearest such on any road; the fire when no road is known.
        Vec2 RoadPoint()
        {
            var core = sim.State.Hearthfire.Pos;
            Vec2 best = core; float bd = float.MaxValue;
            foreach (var road in sim.State.EnemyRoad)
                foreach (var p in road.Points)
                {
                    float d = (p.x - core.x) * (p.x - core.x) + (p.y - core.y) * (p.y - core.y);
                    if (d >= 64f && d < bd) { bd = d; best = p; }
                }
            return best;
        }

        // FTT-418 (rules 150): does this kind have one entry tile and one exit tile in these rules, and how well its exit at this rotation faces the
        // fire (the cosine of the turn from the way out to the way to the fire; 0 for a kind with sides). Read from the row and the rules, no offset typed.
        // The belt tile at a building's taken entry (the first input port with a belt on it), none when no entry is taken.
        bool EntryTile(int building, out Vec2 tile)
        {
            tile = default;
            var ports = sim.Inputs(building);
            for (int i = 0; i < ports.Count; i++) if (ports[i].Taken) { tile = ports[i].Tile; return true; }
            return false;
        }

        bool EntryCarries(int building, string item) => EntryTile(building, out var tile) && TileCarried(tile, item);

        // A line from this junction ending on the belt at the building's entry: it joins that belt, the items merge into it.
        bool JoinIntoEntry(int junction, int to, string item, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (!EntryTile(to, out var tile)) return false;
            var r = sim.RouteBeltPoints(PosOf(junction), tile);
            if (!r.Ok || r.Points == null || r.Points.Count < 2) return false;
            if (!Once("merge " + junction + " " + to)) return true;
            Do(new PlaceBelt(new List<Vec2>(r.Points)), "join into the belt at the entry", refusals);
            doneThisStep.Add("joined " + to + " " + item);   // one line a step: the wood is on its way, the step waits for it
            return true;
        }

        // The line joined the belt at the entry; two belts only share a tile through a junction, so one goes on that tile (once).
        bool MergeAtEntry(int to, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (!Allowed(allow, "place:belt_junction") || !EntryTile(to, out var tile) || !Once("merge junction " + to)) return false;
            foreach (int rot in new[] { 0, 90, 180, 270 })
                if (sim.Check(new PlaceBuilding("belt_junction", tile, rot)).Ok) { Do(new PlaceBuilding("belt_junction", tile, rot), "a junction where the two belts meet at the entry", refusals); return true; }
            return false;
        }

        bool Ported(string kind)
        {
            var k = KindOf(kind);
            return k != null && Hollowtide.Core.World.PortedFor(k, sim.World.Rules) && k.OutSides > 0 && (k.OutSides & (k.OutSides - 1)) == 0;
        }

        BuildingKind KindOf(string kind)
        {
            var all = sim.World.Tables.Buildings;
            for (int i = 0; i < all.Count; i++) if (all[i].Name == kind) return all[i];
            return null;
        }

        // FTT-418 (rules 150): a belt stands on this building's entry or exit tile when it is put here at this turn. The tiles are one past the
        // building's ends along its way through (half its depth from the middle), read from the row, no offset typed.
        bool PortsCovered(string kind, int rotation, Vec2 at)
        {
            if (!Ported(kind)) return false;
            var k = KindOf(kind);
            int bits = Sides.Rotate(k.OutSides, rotation), side = 0;
            while (side < 3 && (bits & (1 << side)) == 0) side++;
            var way = side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
            float reach = (k.Depth > 0f ? k.Depth : k.Size) * 0.5f + 0.5f;
            var bs = sim.State.Belts;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                var bp = bs.Get(i).Pos;
                foreach (float sign in new[] { 1f, -1f })
                {
                    float tx = at.x + way.x * reach * sign, ty = at.y + way.y * reach * sign;
                    if (Math.Abs(bp.x - tx) < 0.6f && Math.Abs(bp.y - ty) < 0.6f) return true;
                }
            }
            return false;
        }

        float ExitFacing(string kind, int rotation, Vec2 at)
        {
            if (!Ported(kind)) return 0f;
            var k = KindOf(kind);
            int bits = Sides.Rotate(k.OutSides, rotation), side = 0;
            while (side < 3 && (bits & (1 << side)) == 0) side++;
            var way = side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
            // The entry (straight across from the exit) faces what feeds it: the nearest belt tile already carrying the first input (a junction
            // goes there), else the maker of it; the exit then leans toward the fire. No source known: the exit toward the fire.
            var fire = sim.State.Hearthfire.Pos;
            bool haveSource = false; Vec2 src = at; float bestD = float.MaxValue;
            foreach (var r in Recipes(kind))
                foreach (var input in r.ins.Keys)
                {
                    var bs = sim.State.Belts;
                    for (int i = 0; i < bs.High; i++)
                    {
                        if (!bs.IsAlive(i)) continue;
                        var bp = bs.Get(i);
                        if (bp.Bridge || !TileCarries(bp.Pos, input)) continue;
                        float d = (bp.Pos.x - at.x) * (bp.Pos.x - at.x) + (bp.Pos.y - at.y) * (bp.Pos.y - at.y);
                        if (d < bestD) { bestD = d; src = bp.Pos; haveSource = true; }
                    }
                    if (!haveSource)
                    {
                        string mk = MakerOf(input);
                        var makers = mk == null ? null : Of(mk);
                        if (makers != null && makers.Count > 0) { src = PosOf(makers[makers.Count - 1]); haveSource = true; }
                    }
                    if (haveSource) break;
                }
            float sx = src.x - at.x, sy = src.y - at.y, sl = (float)Math.Sqrt(sx * sx + sy * sy);
            float fx = fire.x - at.x, fy = fire.y - at.y, fl = (float)Math.Sqrt(fx * fx + fy * fy);
            float toFire = fl < 0.01f ? 0f : (way.x * fx + way.y * fy) / fl;
            float toSource = !haveSource || sl < 0.01f ? 0f : (way.x * sx + way.y * sy) / sl;
            return haveSource ? -toSource + 0.25f * toFire : toFire;
        }

        bool FreeSpot(string kind, Vec2 hint, out Vec2 at, out int rot, out string why, bool nearest = false)
        {
            var ok = new List<(Vec2 p, int rot, int inReach, int needed)>();
            for (int dx = -6; dx <= 6; dx++)
                for (int dy = -6; dy <= 6; dy++)
                {
                    var p = new Vec2(hint.x + dx, hint.y + dy);
                    int best = -1; float bestFace = float.MinValue;
                    foreach (int r in new[] { 0, 90, 180, 270 })
                    {
                        var c = sim.Check(new PlaceBuilding(kind, p, r));
                        if (!c.Ok) continue;
                        if (PortsCovered(kind, r, p)) continue;   // FTT-418: its entry or exit tile is under a belt already: a belt there could never be laid
                        // FTT-418 (rules 150): a one entry, one exit building gives only on its out side, so the player turns it the way a person
                        // does, the exit toward the fire; a building with sides keeps the first rotation that fits (face stays 0).
                        float face = ExitFacing(kind, r, p);
                        if (best < 0 || face > bestFace) { best = r; bestFace = face; ok.RemoveAll(o => o.p.x == p.x && o.p.y == p.y); ok.Add((p, r, c.InReach, c.Needed)); }
                        if (!Ported(kind)) break;
                    }
                }
            at = hint; rot = 0; why = null;
            if (ok.Count == 0) return false;
            var enough = ok.Where(o => o.needed <= 0 || o.inReach >= o.needed).ToList();
            var pool = enough.Count > 0 ? enough : ok;
            var pick = nearest ? pool.OrderBy(o => (o.p.x - hint.x) * (o.p.x - hint.x) + (o.p.y - hint.y) * (o.p.y - hint.y)).First()
                : pool[(int)((seed * 2654435761UL) % (ulong)pool.Count)];
            at = pick.p; rot = pick.rot;
            why = "his own spot, " + ok.Count + " valid near the hint" + (pick.needed > 0 ? ", trees in reach " + pick.inReach + " / " + pick.needed + " needed" : "");
            return true;
        }

        // Where a player looks for a spot with no hint: the nearest seen trees for a camp, rocks for a mine
        // (the seed picks among the three nearest), else the Hearthfire.
        Vec2 Around(string kind)
        {
            var st = sim.State; var core = st.Hearthfire.Pos;
            bool camp = kind == "lumber_camp", mine = kind == "mine";
            // A maker whose input waits on an open belt end goes by that end, as a step says "by its plank belt" (17 Nov).
            if (!camp && !mine)
            {
                foreach (var r in Recipes(kind))
                    foreach (var input in r.ins.Keys)
                    {
                        var bs = st.Belts;
                        for (int i = 0; i < bs.High; i++)
                        {
                            if (!bs.IsAlive(i)) continue;
                            var p = bs.Get(i);
                            if (p.Bridge || p.NextType != Hollowtide.Core.BeltNext.None || !TileCarries(p.Pos, input)) continue;
                            return new Vec2(p.To.x + (p.To.x - p.Pos.x) * 5f, p.To.y + (p.To.y - p.Pos.y) * 5f);   // a few tiles past its end
                        }
                    }
                return core;
            }
            var found = new List<(float d, Vec2 p)>();
            for (int i = 0; i < st.Nodes.High; i++)
            {
                if (!st.Nodes.IsAlive(i)) continue;
                ref readonly var n = ref st.Nodes.Get(i);
                if (n.Remaining <= 0 || !st.NodeKnown(n)) continue;
                bool woods = st.NodeKindName(n.Kind) == "woods";
                if (woods != camp) continue;
                found.Add((Math.Abs(n.Pos.x - core.x) + Math.Abs(n.Pos.y - core.y), n.Pos));
            }
            if (found.Count == 0) return core;
            found.Sort((x, y) => x.d.CompareTo(y.d));
            return found[(int)(seed % (ulong)Math.Min(3, found.Count))].p;
        }

        // The building whose middle is nearest this point, 0 when none within 10 tiles (his own spot may sit up
        // to 6 tiles from the hint).
        int Nearest(Vec2 p)
        {
            var st = sim.State; int best = 0; float bestD = 10f;
            for (int i = 0; i < st.Buildings.High; i++)
            {
                if (!st.Buildings.IsAlive(i)) continue;
                var b = st.Buildings.Get(i);
                float d = Math.Abs(b.Pos.x - p.x) + Math.Abs(b.Pos.y - p.y);
                if (d < bestD) { bestD = d; best = b.Id; }
            }
            if (best == 0 && Math.Abs(st.Hearthfire.Pos.x - p.x) + Math.Abs(st.Hearthfire.Pos.y - p.y) < 6f) best = st.Hearthfire.Id;
            return best;
        }

        public string Report() => report.ToString();
    }
}
