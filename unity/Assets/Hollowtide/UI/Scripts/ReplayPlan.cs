using System.Collections.Generic;
using System.Linq;

namespace Hollowtide.UI
{
    // The replay viewer's rules with no Unity in them, so make ui-check counts them (13 Nov, Yassine): the five
    // speeds and their keys, where a mark sits on the scrub line, the time words, and the numbers panel's lines.
    public static class ReplayPlan
    {
        public static readonly int[] Speeds = { 1, 2, 3, 5, 10 };   // keys 1 to 5 pick them in this order
        public const float JumpSeconds = 10f;                       // left and right jump this far

        // Key 1 to 5 to a speed, 0 for any other key.
        public static int SpeedOfKey(int digit) => digit >= 1 && digit <= Speeds.Length ? Speeds[digit - 1] : 0;

        // Where a tick sits on the scrub line, 0 at the left end, 1 at the right.
        public static float At(int tick, int ticks) => ticks <= 0 ? 0f : System.Math.Max(0f, System.Math.Min(1f, tick / (float)ticks));

        // A click on the scrub line at x (0 to 1) asks for this tick.
        public static int TickAt(float x, int ticks) => (int)System.Math.Round(System.Math.Max(0f, System.Math.Min(1f, x)) * ticks);

        // The tick a jump lands on, inside the game.
        public static int Jump(int tick, int ticks, float tps, float seconds) => System.Math.Max(0, System.Math.Min(ticks, tick + (int)System.Math.Round(seconds * tps)));

        // "4:05 / 31:20".
        // The film reached its last frame (23 Nov, Yassine: "When game replay finish ... I can't click exit or anything"): the
        // bar says so in plain words and Play becomes Watch again, from the start.
        // The play bar at the bottom centre, and the foot of what docks bottom left in a film (the one card, the group panel):
        // above the bar, so the bar never covers a card's foot (23 Nov, world's filmclick shot).
        public const float BarBottom = 10f, BarHeight = 104f;
        public const float DockFoot = BarBottom + BarHeight + 10f;

        public static bool Over(int tick, int ticks) => ticks > 0 && tick >= ticks;
        public const string OverWords = "The film is over: Watch again, or Back to list";
        public const string WatchAgain = "Watch again";

        public static string Time(int tick, int ticks, float tps) => Clock(tick, tps) + " / " + Clock(ticks, tps);
        public static string Clock(int tick, float tps)
        {
            int s = tps <= 0 ? 0 : (int)(tick / tps);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        // The numbers panel: night, Hearthfire, then kills by source, most first ("Arrow towers 41").
        public static List<string> Lines(int night, float hp, float hpMax, IDictionary<string, int> killsBy, System.Func<string, string> name)
        {
            var lines = new List<string> { SeasonWords.NightName(night), "Hearthfire " + (int)System.Math.Ceiling(hp) + " of " + (int)System.Math.Ceiling(hpMax) };
            if (killsBy == null || killsBy.Count == 0) { lines.Add("No kills yet"); return lines; }
            foreach (var kv in killsBy.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key))
                lines.Add((name != null ? name(kv.Key) : kv.Key) + " " + kv.Value);
            return lines;
        }

        // A mark's colour group, so night marks and moment marks read apart on the line.
        public const string Night = "night";   // a night mark's kind; the bridge writes it (21 Nov, check B1h)
        public static bool IsNight(string kind) => kind == Night;

        // One game of the index, as the list needs it (the menu copies UiReplayEntry into it, so the check runs without Unity).
        public class Game
        {
            public string id, personality, map, reached, why, notPlayable;
            public bool playable = true;
        }

        // One line of the replay list: a group heading ("yassine on valley") or a game.
        public class Row
        {
            public bool heading, playable = true;
            public string id, title, reached, why;
        }

        // The seed is the number at the end of the id: "yassine-valley-14" is seed 14. -1 when there is none.
        public static int Seed(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            int i = id.Length;
            while (i > 0 && char.IsDigit(id[i - 1])) i--;
            return i < id.Length && int.TryParse(id.Substring(i), out int s) ? s : -1;
        }

        // "yassine, valley, seed 14", so twenty games of one bot on one map read apart (13 Nov, Yassine).
        public static string Title(Game e)
        {
            int seed = Seed(e.id);
            string who = string.IsNullOrEmpty(e.personality) ? "bot" : e.personality;
            string map = string.IsNullOrEmpty(e.map) ? "?" : e.map;
            return seed >= 0 ? who + ", " + map + ", seed " + seed : who + ", " + map + ", " + e.id;
        }

        static string Group(Game e) => (string.IsNullOrEmpty(e.personality) ? "bot" : e.personality) + " on " + (string.IsNullOrEmpty(e.map) ? "?" : e.map);

        public const string OldBuildHead = "Made on an older build: cannot replay";
        // A film this build cannot read (23 Nov, design): a short plain line on its greyed row, never the reader's own error text.
        public const string OlderFilm = "Recorded by an older version of the game";
        public const string UnreadableFilm = "This film cannot be read";

        // The list: playable games first, a heading per bot and map, seeds in order; the greyed ones at the
        // bottom under their own heading, with the reason where the "why" line would be.
        public static List<Row> ListRows(IList<Game> games)
        {
            var rows = new List<Row>();
            if (games == null) return rows;
            var ordered = games.Where(g => g != null)
                .OrderBy(g => g.playable ? 0 : 1)
                .ThenBy(g => g.personality ?? "").ThenBy(g => g.map ?? "")
                .ThenBy(g => Seed(g.id)).ThenBy(g => g.id ?? "")
                .ToList();
            string group = null; bool greyed = false;
            foreach (var g in ordered)
            {
                if (!g.playable && !greyed) { greyed = true; group = null; rows.Add(new Row { heading = true, playable = false, title = OldBuildHead }); }
                string gr = Group(g);
                if (g.playable && gr != group) { group = gr; rows.Add(new Row { heading = true, title = gr }); }
                rows.Add(new Row
                {
                    id = g.id, playable = g.playable, title = Title(g), reached = g.reached ?? "",
                    why = g.playable ? (g.why ?? "") : (g.notPlayable ?? "cannot replay on this build"),
                });
            }
            return rows;
        }
    }
}
