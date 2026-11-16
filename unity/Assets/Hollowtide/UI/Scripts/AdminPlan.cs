using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The admin panel's "Next night" chapter (16 Nov): the coming night's enemies, one line per kind with
    // its count for the whole night over every open rift (the same number content's nights file holds),
    // changed by the buttons. No Unity in here so a plain dotnet test checks it (make ui-check).
    public static class AdminPlan
    {
        // The buttons on each line, in the order they show.
        public static readonly int[] Steps = { -10, -1, 1, 10 };

        public struct Kind { public string kind; public int total; }

        // One line per kind in the order the night lists them, every swarm of it added up.
        public static List<Kind> NextNight(List<UiNightGroup> groups)
        {
            var list = new List<Kind>();
            if (groups == null) return list;
            foreach (var g in groups)
            {
                if (string.IsNullOrEmpty(g.enemy)) continue;
                int n = System.Math.Max(1, g.swarms) * g.count;
                int i = list.FindIndex(x => x.kind == g.enemy);
                if (i < 0) { list.Add(new Kind { kind = g.enemy, total = n }); continue; }
                var k = list[i]; k.total += n; list[i] = k;
            }
            return list;
        }

        // "Runners: 160", "Bats: none" once taken out.
        public static string Words(string name, int total)
        {
            string n = string.IsNullOrEmpty(name) ? "?" : char.ToUpperInvariant(name[0]) + name.Substring(1);
            return n + ": " + (total <= 0 ? "none" : total.ToString());
        }
    }
}
