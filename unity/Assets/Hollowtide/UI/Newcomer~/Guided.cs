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
    // spotlight shows (the step's Allow list, its sentence, its button, its glowing spot or line), like a
    // player who sees nothing else. Each step's time, every refusal with its words, every step where the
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
            Log.AppendLine("== guided game " + tv.GameId + " (" + (tv.Game + 1) + " of " + tv.Games + ") on " + Path.GetFileName(path) + " ==");
            report.AppendLine();
            report.AppendLine("Game " + tv.GameId + ":");
            lastStep = -1; stepAt = 0; stuckSaid = false;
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
                    lastStep = tv.Step; stepAt = T; stuckSaid = false; lastActKey = null; doneThisStep.Clear();
                    Say("step " + (tv.Step + 1) + " of " + tv.Steps + ", mission " + tv.Mission + " \"" + MissionPlan.Line(tv.MissionText, tv.MissionCount, tv.MissionTotal) + "\": \"" + tv.Text + "\"  allow: " + string.Join(" ", tv.Allow) + (tv.Button.Length > 0 ? "  button: " + tv.Button : ""));
                }
                if (T % Every == 0) Act(tv, refusals);
                if (T - stepAt > StuckAfter && !stuckSaid)
                {
                    stuckSaid = true;
                    string s = "- STUCK on step " + (tv.Step + 1) + " for 60 s: \"" + tv.Text + "\" (shows: " + string.Join(" ", tv.Allow) + ")";
                    report.AppendLine(s); Say(s);
                }
                if (T - stepAt > GiveUpAfter) { report.AppendLine("- gave up on step " + (tv.Step + 1) + " after 3 min"); Say("gave up"); break; }
                sim.Tick();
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
        string acting;

        void Do(Command cmd, string why, Dictionary<string, int> refusals)
        {
            var r = sim.Apply(cmd);
            if (r.Ok && acting != null) doneThisStep.Add(acting);
            string words = r.Ok ? "" : (cmd is PlaceBelt ? reasons.BridgeShort(r.Reason, r.Bridges != null ? r.Bridges.Count : 0, r.BridgeCost != null ? new Dictionary<string, int>(r.BridgeCost) : null) : null) ?? reasons.Refused(r.Reason);
            Say((r.Ok ? "do " : "REFUSED ") + cmd.GetType().Name + "  (" + why + ")" + (r.Ok ? "" : ": " + r.Reason + " = \"" + words + "\""));
            if (!r.Ok) { string k = r.Reason + " = \"" + words + "\""; refusals[k] = refusals.TryGetValue(k, out int n) ? n + 1 : 1; }
        }

        void Act(TutorialView tv, Dictionary<string, int> refusals)
        {
            if (T - stepAt < 2 * Tps) return;   // he reads the sentence first
            var allow = new HashSet<string>(tv.Allow);
            if (tv.Button.Length > 0) { if (Once("button")) Do(new TutorialButton(tv.Button), "card button " + tv.Button, refusals); return; }
            // The sentence's order: a building to put down comes before the belt that joins it ("Put a junction
            // on the first belt, then draw..."), so place: tokens are tried first.
            foreach (var a in tv.Allow.OrderBy(x => x.StartsWith("place:") ? 0 : x == "belt" ? 1 : 2))
            {
                if (a.StartsWith("place:") && doneThisStep.Contains("place " + a.Substring(6))) continue;
                if (a == "belt" && doneThisStep.Contains("belt")) continue;
                if (a.StartsWith("place:"))
                {
                    if (!tv.HasSpot) continue;
                    string kind = a.Substring(6);
                    if (!Once("place " + kind)) return;
                    foreach (int rot in new[] { 0, 90, 180, 270 })
                        foreach (var at in Near(tv.Spot))
                            if (sim.Check(new PlaceBuilding(kind, at, rot)).Ok) { Do(new PlaceBuilding(kind, at, rot), "the glowing spot", refusals); return; }
                    Do(new PlaceBuilding(kind, tv.Spot, 0), "the glowing spot, nothing fits", refusals);
                    return;
                }
                if (a == "belt")
                {
                    if (!Once("belt")) return;
                    // The step's one line when the sim gives it (BeltLine); else the route a drag from From to To gets.
                    var r = sim.RouteBeltPoints(tv.From, tv.To);
                    var pts = tv.BeltLine != null && tv.BeltLine.Length >= 2 ? new List<Vec2>(tv.BeltLine)
                        : r.Ok && r.Points != null && r.Points.Count >= 2 ? new List<Vec2>(r.Points) : new List<Vec2> { tv.From, tv.To };
                    Do(new PlaceBelt(pts), "the glowing line" + (r.Ok ? "" : " (no route: " + r.Reason + ")"), refusals);
                    return;
                }
                // "Click the sawmill": he opens the card of the lit building, or of one of that kind.
                if (a.StartsWith("select:"))
                {
                    int id = tv.LookAt != 0 ? tv.LookAt : int.TryParse(a.Substring(7), out int n) ? n : FirstOf(a.Substring(7));
                    if (id != 0 && Once("select " + id)) { Do(new SelectBuilding(id), "click the " + a.Substring(7), refusals); return; }
                    continue;
                }
                if (a == "core:grow") { if (Once("grow") && sim.Check(new GrowHearthfire()).Ok) Do(new GrowHearthfire(), "Level up", refusals); return; }
                if (a == "card:reinforce" && tv.LookAt != 0) { if (Once("reinforce")) Do(new UpgradeBuilding(tv.LookAt), "card: Reinforce", refusals); return; }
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

        void Gather(Dictionary<string, int> refusals)
        {
            var st = sim.State;
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < st.Nodes.High; i++)
            {
                if (!st.Nodes.IsAlive(i)) continue;
                ref readonly var n = ref st.Nodes.Get(i);
                if (n.Remaining <= 0 || !st.NodeKnown(n)) continue;
                float d = Math.Abs(n.Pos.x - st.Hero.Pos.x) + Math.Abs(n.Pos.y - st.Hero.Pos.y);
                if (d < bestD) { bestD = d; best = n.Id; }
            }
            if (best != 0) Do(new HeroGather(best), "hero: gather", refusals);
        }

        static IEnumerable<Vec2> Near(Vec2 s)
        {
            yield return s;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) yield return new Vec2(s.x + dx * 0.5f, s.y + dy * 0.5f);
        }

        public string Report() => report.ToString();
    }
}
