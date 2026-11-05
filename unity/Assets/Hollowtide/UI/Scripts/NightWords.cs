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
        public static string Line(List<UiNightGroup> groups, Func<string, string> name)
        {
            if (groups == null || groups.Count == 0) return "";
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
    }
}
