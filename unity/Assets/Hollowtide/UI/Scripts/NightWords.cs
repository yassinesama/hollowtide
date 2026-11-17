using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hollowtide.UI
{
    // One kind of enemy coming tonight. Filled from State.NextNight.
    public class UiNightGroup
    {
        public string enemy;
        public int swarms, count;     // count is the size of one swarm
        public float secondsApart;
    }

    // The line at the top: "Tonight: 2 swarms of 10 runners, 20 s apart". No Unity in here so a plain
    // dotnet test can check it (make ui-check).
    public static class NightWords
    {
        // The coming night as kind to total count, in the order they come (17 Nov: pictures in the strip, the line in the tooltip).
        public static List<(string kind, int count)> Kinds(List<UiNightGroup> groups)
        {
            var list = new List<(string kind, int count)>();
            if (groups == null) return list;
            foreach (var g in groups)
            {
                if (g == null || string.IsNullOrEmpty(g.enemy)) continue;
                int n = Math.Max(1, g.swarms) * g.count, at = list.FindIndex(x => x.kind == g.enemy);
                if (n <= 0) continue;   // a kind with none coming is not a picture (17 Nov: "Tonight 0")
                if (at >= 0) list[at] = (g.enemy, list[at].count + n); else list.Add((g.enemy, n));
            }
            return list;
        }

        public static string Line(List<UiNightGroup> groups, Func<string, string> name)
        {
            if (groups == null || groups.Count == 0) return "";
            if (groups.Count > ShortFrom) return Short(groups, name);
            var sb = new StringBuilder("Tonight: ");
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                if (i > 0) sb.Append(", then ");
                sb.Append(g.swarms).Append(g.swarms == 1 ? " swarm of " : " swarms of ").Append(g.count).Append(' ');
                string n = name(g.enemy).ToLowerInvariant();
                sb.Append(g.count == 1 && n.EndsWith("s") ? n.Substring(0, n.Length - 1) : n);
                if (g.swarms > 1 && g.secondsApart > 0f)
                    sb.Append(", ").Append(g.secondsApart.ToString("0.#", CultureInfo.InvariantCulture)).Append(" s apart");
            }
            return sb.ToString();
        }

        // Past two kinds the long form ran off the screen (13 Nov, night 5, 7 kinds): "Tonight: 5 x 159 runners,
        // 16 bone archers, 12 drowned". A count of swarms only when more than one; no gaps in seconds.
        public const int ShortFrom = 2;
        static string Short(List<UiNightGroup> groups, Func<string, string> name)
        {
            var sb = new StringBuilder("Tonight: ");
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                if (i > 0) sb.Append(", ");
                if (g.swarms > 1) sb.Append(g.swarms).Append(" x ");
                string n = name(g.enemy).ToLowerInvariant();
                sb.Append(g.count).Append(' ').Append(g.count == 1 && n.EndsWith("s") ? n.Substring(0, n.Length - 1) : n);
            }
            return sb.ToString();
        }
    }
}
