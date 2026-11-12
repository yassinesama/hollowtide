using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.UI.Newcomer
{
    // One line a newcomer can read on the screen now, and what it asks him to do.
    public sealed class ScreenLine
    {
        public string Where;    // hint, tonight, bar, card, alert, refusal, core
        public string Words;
        public string Points;   // gather_wood, unload_core, build:<kind>, belt:<id>, feed:<id>, grow_core, defend, gather:<item>, walk, or null when it only informs
        public int Id;
        public Vec2 At;
        public override string ToString() => Where + ": " + Words + (Points != null ? "  -> " + Points : "");
    }

    // The names and tooltips the screen shows, read from content like the UI catalog does.
    public sealed class Names
    {
        public readonly Dictionary<string, string> Building = new Dictionary<string, string>();
        public readonly Dictionary<string, string> What = new Dictionary<string, string>();
        public readonly Dictionary<string, string> EnemyPlural = new Dictionary<string, string>();
        public readonly Dictionary<string, string> ItemName = new Dictionary<string, string>();

        public Names(string content)
        {
            using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "buildings.json"))))
                foreach (var p in doc.RootElement.EnumerateObject())
                {
                    if (p.Value.ValueKind != JsonValueKind.Object) continue;
                    if (p.Name == "walls") { foreach (var w in p.Value.EnumerateObject()) Add(w.Name, w.Value); continue; }
                    Add(p.Name, p.Value);
                }
            using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "enemies.json"))))
                foreach (var p in doc.RootElement.EnumerateObject())
                    if (p.Value.ValueKind == JsonValueKind.Object && p.Value.TryGetProperty("plural", out var pl)) EnemyPlural[p.Name] = pl.GetString();
            using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "items.json"))))
                foreach (var p in doc.RootElement.EnumerateObject())
                    if (p.Value.ValueKind == JsonValueKind.Object && (p.Value.TryGetProperty("plural", out var n) || p.Value.TryGetProperty("name", out n))) ItemName[p.Name] = n.GetString();   // the UI catalog names items in the plural
        }

        void Add(string id, JsonElement row)
        {
            if (row.TryGetProperty("displayName", out var d)) Building[id] = d.GetString();
            if (row.TryGetProperty("what", out var w)) What[id] = w.GetString();
        }

        public string Show(string kind) => kind != null && Building.TryGetValue(kind, out var n) ? n : kind;
        public string Item(string item) => item != null && ItemName.TryGetValue(item, out var n) ? n : item?.Replace('_', ' ');
        public string Enemy(string kind) => kind != null && EnemyPlural.TryGetValue(kind, out var n) ? n : kind;
    }

    // What the screen shows for a sim state, worded with the panels' own tables (LightWords, ReasonWords,
    // NightWords, AlertPlan, HintPlan). No renderer: the same rules the panels follow, line by line.
    public sealed class ScreenRead
    {
        readonly Sim sim;
        readonly Names names;
        public readonly ReasonWords Reasons;
        public readonly HintPlan Hints = new HintPlan();

        public ScreenRead(Sim sim, Names names)
        {
            this.sim = sim; this.names = names;
            Reasons = new ReasonWords(names.Item);
        }

        // An alert the screen shows for a few seconds: our building hit, with where.
        public sealed class Alert { public string Words; public Vec2 At; public int Tick; }
        public readonly List<Alert> Alerts = new List<Alert>();
        public string LastRefusal, LastRefusalWords; public int LastRefusalTick;

        public void Events(ReadOnlySpan<SimEvent> events)
        {
            var st = sim.State;
            foreach (var e in events)
            {
                if (e.Type != CoreEvents.BuildingDamaged) continue;
                if (!st.Buildings.TryResolve(e.Id, out int slot)) continue;
                var kind = st.BuildingKindName(st.Buildings.Get(slot).Kind);
                Alerts.Add(new Alert { Words = AlertPlan.UnderAttack(names.Show(kind)), At = e.Pos, Tick = sim.TickCount });
            }
            Alerts.RemoveAll(a => Now - a.Tick > 20 * 8);
        }

        int Now => sim.TickCount;

        public static string IdleName(IdleReason r) => r == IdleReason.None ? null : r.ToString();
        public static string HoldName(HoldFire h) => h == HoldFire.None ? null : h.ToString();

        public List<ScreenLine> Lines(int hint)
        {
            var st = sim.State;
            var lines = new List<ScreenLine>();
            if (hint >= 0) lines.Add(new ScreenLine { Where = "hint", Words = HintPlan.Lines[hint], Points = hint == 0 ? "gather_wood" : hint == 1 ? "unload_core" : hint == 2 ? "build:lumber_camp" : "repair_wall" });

            // The top strip: tonight's wave, by day and dusk.
            if (st.Clock.Phase != Phase.Night)
            {
                var groups = new List<UiNightGroup>();
                foreach (var g in st.NextNight)
                {
                    int swarms = Math.Max(1, g.Groups);
                    groups.Add(new UiNightGroup { enemy = g.Kind, swarms = swarms, count = g.Count / swarms, secondsApart = g.SecondsApart });
                }
                var night = NightWords.Line(groups, names.Enemy);
                if (night.Length > 0) lines.Add(new ScreenLine { Where = "tonight", Words = night });
            }

            // The build bar: every unlocked kind, its name and its tooltip.
            foreach (var kind in st.Unlocked())
                lines.Add(new ScreenLine { Where = "bar", Words = names.Show(kind) + ": " + (names.What.TryGetValue(kind, out var w) ? w : ""), Points = null, At = default, Id = 0 });

            // Every building's card line: why it does nothing (the panel's IdleLine, else its light's words).
            var bs = st.Buildings;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                ref readonly var b = ref bs.Get(i);
                if (b.Rising || b.Wrecked) continue;
                string kind = st.BuildingKindName(b.Kind);
                var light = st.LightOfId(b.Id, out var why);
                string words = LightWords.IdleLine(IdleName(b.Idle), HoldName(b.HoldFire))
                    ?? LightWords.Text((UiLight)(int)light, why.ToString(), kind);
                if (words == null) continue;
                string points = null;
                if (b.Idle == IdleReason.NoAmmo || b.Idle == IdleReason.NoInput || (why.ToString() == "FeedSlow")) points = "feed:" + b.Id;
                else if (b.Idle == IdleReason.OutputFull) points = "belt:" + b.Id;
                lines.Add(new ScreenLine { Where = "card", Words = names.Show(kind) + ": " + words, Points = points, Id = b.Id, At = b.Pos });
            }

            // Alerts, while they show.
            foreach (var a in Alerts) lines.Add(new ScreenLine { Where = "alert", Words = a.Words, Points = "defend", At = a.At });

            // The core's panel: Level up when the pile can pay it.
            var grow = sim.Check(new GrowHearthfire());
            if (grow.Ok) lines.Add(new ScreenLine { Where = "core", Words = "Level up", Points = "grow_core" });

            // The last refusal, for two seconds.
            if (LastRefusal != null && Now - LastRefusalTick < 40)
            {
                string pts = LastRefusal.StartsWith("not_enough_") ? "gather:" + LastRefusal.Substring("not_enough_".Length) : LastRefusal == "too_far" ? "walk" : null;
                lines.Add(new ScreenLine { Where = "refusal", Words = LastRefusalWords ?? Reasons.Refused(LastRefusal), Points = pts });
            }
            return lines;
        }

        // True when the words for a refusal are only the code with its underscores turned to spaces: no plain words.
        public bool Plain(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return false;
            var words = Reasons.Text(reason);
            var raw = reason.Replace('_', ' ');
            raw = char.ToUpper(raw[0]) + raw.Substring(1);
            return words != raw && !words.Contains("_");
        }
    }
}
