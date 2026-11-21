using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hollowtide.UI
{
    // The run's result from the rules (sim RunScore, copied by the bridge; moved here from UiModel.cs on 21 Nov): nights held,
    // seconds into the night it fell, fire at the last dawn, and the summary: what put the fire out (an enemy kind, null unknown),
    // monsters killed, buildings built, seconds played. 0 or null while the rules do not say yet.
    public class UiRunScore { public int nightsSurvived, fireHpAtLastDawn; public float secondsInLastNight; public bool won; public string cause; public int killed, built; public float secondsPlayed; }

    // The leaderboard (21 Nov, card leaderboard; why note docs/why/RunBoard.md). One finished run: the score line the board
    // shows and the run summary kept beside it. Every number is copied from the rules' RunScore by the bridge; the screens
    // never work one out. runId names the run, so sending it again (a new name typed after the fire went out) replaces it.
    public sealed class RunLine
    {
        public string runId, device, name, map, date, build;
        public int nights, fireHp;            // nights held; the Hearthfire's life at the last dawn
        public float seconds;                 // seconds held into the night it fell
        // The run summary: what put the fire out (an enemy kind, null unknown), monsters killed, buildings built, minutes played.
        public string cause;
        public int killed, built;
        public float minutes;
    }

    // The one store of finished runs. Today a file on the device (Bridge/LocalRunBoard.cs); later a hosted store behind the
    // same two calls (docs/leaderboard-server.md). Both answer through a callback on the main thread, so a store over the
    // network fits without touching the screens. Top gives the best first; the local store keeps every run of this device.
    public interface IRunBoard
    {
        string Device { get; }                            // the hidden random id of this device
        string LastName { get; }                          // the name typed last, for the box; null none
        void Submit(RunLine line, Action<bool> done);
        void Top(int n, Action<List<RunLine>> done);
    }

    public static class RunBoardPlan
    {
        public const int BoardSize = 20, NameMax = 16;
        public const string FileName = "leaderboard.json";
        public const string NoName = "Keeper";

        // Better first: more nights, then more seconds into the night it fell, then more fire at the last dawn, then the older run.
        public static int Compare(RunLine a, RunLine b)
        {
            if (a.nights != b.nights) return b.nights.CompareTo(a.nights);
            if (Math.Abs(a.seconds - b.seconds) > 0.001f) return b.seconds.CompareTo(a.seconds);
            if (a.fireHp != b.fireHp) return b.fireHp.CompareTo(a.fireHp);
            return string.CompareOrdinal(a.date ?? "", b.date ?? "");
        }

        public static List<RunLine> Sorted(IEnumerable<RunLine> lines)
        {
            var l = new List<RunLine>(lines);
            // A stable sort: equal runs keep the order they were saved in.
            var order = new Dictionary<RunLine, int>();
            for (int i = 0; i < l.Count; i++) order[l[i]] = i;
            l.Sort((a, b) => { int c = Compare(a, b); return c != 0 ? c : order[a].CompareTo(order[b]); });
            return l;
        }

        // Where this run stands among the others (1 the best), counting itself once.
        public static int Rank(IEnumerable<RunLine> others, RunLine run)
        {
            int rank = 1;
            foreach (var o in others) if (o.runId != run.runId && Compare(o, run) < 0) rank++;
            return rank;
        }

        // The run's line from the rules' result as the bridge copied it (UiRunScore); the screens add only the name, the map, the
        // build and the date. Minutes played are the rules' seconds played over 60.
        public static RunLine FromScore(UiRunScore s, string runId, string name, string map, string build, DateTime now) => new RunLine
        {
            runId = runId, name = CleanName(name), map = map, build = build, date = now.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            nights = s.nightsSurvived, seconds = s.secondsInLastNight, fireHp = s.fireHpAtLastDawn,
            cause = s.cause, killed = s.killed, built = s.built, minutes = s.secondsPlayed / 60f,
        };

        // Does this ended run go on the board: a lost run of a map without a last night (the abbey), not the tutorial, not a test.
        public static bool Counts(UiRunScore s, int nightCount, bool tutorial, bool runCounts) => s != null && !s.won && nightCount <= 0 && !tutorial && runCounts;

        // The run summary in one line: "Put out by a ram. 142 monsters killed, 23 buildings built, 41 minutes played."
        public static string Summary(RunLine r, Func<string, string> enemyName)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(r.cause)) sb.Append("Put out by ").Append(enemyName != null ? enemyName(r.cause) : r.cause).Append(". ");
            sb.Append(r.killed).Append(r.killed == 1 ? " monster" : " monsters").Append(" killed, ");
            sb.Append(r.built).Append(r.built == 1 ? " building" : " buildings").Append(" built, ");
            int m = (int)Math.Round(r.minutes);
            if (m < 1) sb.Append("under a minute played.");
            else sb.Append(m).Append(m == 1 ? " minute" : " minutes").Append(" played.");
            return sb.ToString();
        }

        // Adds the run, or replaces the one with its id.
        public static List<RunLine> Put(IEnumerable<RunLine> lines, RunLine run)
        {
            var l = new List<RunLine>();
            foreach (var o in lines) if (o.runId != run.runId) l.Add(o);
            l.Add(run);
            return l;
        }

        // The best line of this device: the one the board lights up. Null when it has none.
        public static RunLine BestOf(IEnumerable<RunLine> sorted, string device)
        {
            foreach (var l in sorted) if (l.device == device) return l;
            return null;
        }

        // The typed name: trimmed, no control signs, at most 16 letters; empty becomes "Keeper".
        public static string CleanName(string typed)
        {
            var sb = new StringBuilder();
            foreach (var ch in typed ?? "") if (!char.IsControl(ch)) sb.Append(ch);
            var s = sb.ToString().Trim();
            if (s.Length > NameMax) s = s.Substring(0, NameMax).TrimEnd();
            return s.Length == 0 ? NoName : s;
        }

        // "7 nights, 2:00 into night 8".
        public static string Held(RunLine r) => r.nights + (r.nights == 1 ? " night" : " nights") + ", " + NightResultPlan.Clock(r.seconds) + " into night " + (r.nights + 1);

        // "Rank 3 of 12".
        public static string RankWords(int rank, int count) => "Rank " + rank + " of " + Math.Max(rank, count);

        // One board row: "1.  Ana  7 nights  2:00".
        public static string Row(int place, RunLine r) => place + ".  " + r.name + "  " + r.nights + (r.nights == 1 ? " night" : " nights") + "  " + NightResultPlan.Clock(r.seconds);

        // The board's date, short: "21 Nov".
        public static string Day(string iso)
        {
            return DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d.ToString("d MMM", CultureInfo.InvariantCulture) : "";
        }

        // ----- the file (and the body a hosted store sends): {"version":1,"device":"...","lastName":"...","runs":[{...}]} -----

        public static string ToJson(string device, string lastName, IEnumerable<RunLine> runs)
        {
            var sb = new StringBuilder();
            sb.Append("{\"version\":1,\"device\":").Append(MiniJson.Quote(device)).Append(",\"lastName\":").Append(MiniJson.Quote(lastName)).Append(",\"runs\":[");
            bool first = true;
            foreach (var r in runs)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(LineJson(r));
            }
            return sb.Append("]}").ToString();
        }

        public static string LineJson(RunLine r)
        {
            string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            return "{\"runId\":" + MiniJson.Quote(r.runId) + ",\"device\":" + MiniJson.Quote(r.device) + ",\"name\":" + MiniJson.Quote(r.name)
                + ",\"map\":" + MiniJson.Quote(r.map) + ",\"nights\":" + r.nights + ",\"seconds\":" + F(r.seconds) + ",\"fireHp\":" + r.fireHp
                + ",\"date\":" + MiniJson.Quote(r.date) + ",\"build\":" + MiniJson.Quote(r.build)
                + ",\"summary\":{\"cause\":" + MiniJson.Quote(r.cause) + ",\"killed\":" + r.killed + ",\"built\":" + r.built + ",\"minutes\":" + F(r.minutes) + "}}";
        }

        // Reads the file back. A missing or broken file reads as an empty board, never an error.
        public static (string device, string lastName, List<RunLine> runs) FromJson(string text)
        {
            var runs = new List<RunLine>();
            Dictionary<string, object> o = null;
            try { o = MiniJson.Obj(MiniJson.Parse(text ?? "")); } catch (Exception) { o = null; }
            if (o == null) return (null, null, runs);
            if (o.TryGetValue("runs", out var v) && v is List<object> list)
                foreach (var item in list)
                {
                    var r = MiniJson.Obj(item);
                    if (r == null || MiniJson.Str(r, "runId") == null) continue;
                    var sm = MiniJson.Obj(r, "summary");
                    runs.Add(new RunLine
                    {
                        runId = MiniJson.Str(r, "runId"), device = MiniJson.Str(r, "device"), name = MiniJson.Str(r, "name") ?? NoName, map = MiniJson.Str(r, "map"),
                        nights = (int)MiniJson.Num(r, "nights"), seconds = (float)MiniJson.Num(r, "seconds"), fireHp = (int)MiniJson.Num(r, "fireHp"),
                        date = MiniJson.Str(r, "date"), build = MiniJson.Str(r, "build"),
                        cause = MiniJson.Str(sm, "cause"), killed = (int)MiniJson.Num(sm, "killed"), built = (int)MiniJson.Num(sm, "built"), minutes = (float)MiniJson.Num(sm, "minutes"),
                    });
                }
            return (MiniJson.Str(o, "device"), MiniJson.Str(o, "lastName"), runs);
        }
    }
}
