using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The glowing side (docs/DESIGN.md, 10 Nov): at dusk one rift wakes and only that side attacks
    // tonight; a boss night wakes both. Pure, tested in Check~.
    public static class RiftWords
    {
        // The compass side of a rift seen from the core: dx, dy is rift minus core.
        public static string Side(float dx, float dy)
        {
            if (System.Math.Abs(dx) >= System.Math.Abs(dy)) return dx < 0 ? "west" : "east";
            return dy < 0 ? "south" : "north";
        }

        // "The west rift wakes", "The west and east rifts wake"; null with no side. A side named
        // twice (two rifts in the west) is said once.
        public static string Wakes(IList<string> sides)
        {
            var once = new List<string>();
            if (sides != null) foreach (var s in sides) if (s != null && !once.Contains(s)) once.Add(s);
            if (once.Count == 0) return null;
            if (once.Count == 1) return "The " + once[0] + " rift wakes";
            string list = string.Join(", ", once.GetRange(0, once.Count - 1)) + " and " + once[once.Count - 1];
            return "The " + list + " rifts wake";
        }
    }

    // The necromancer holds the night (10 Nov): the bar's two lines.
    public static class HolderLine
    {
        // "Necromancer: the night will not end while he lives".
        public static string Title(string name)
        {
            string n = string.IsNullOrEmpty(name) ? "Necromancer" : name;
            if (n.StartsWith("the ")) n = n.Substring(4);
            n = char.ToUpperInvariant(n[0]) + n.Substring(1);
            if (n.EndsWith("s")) n = n.Substring(0, n.Length - 1);
            return n + ": the night will not end while he lives";
        }

        // "Next boss in 0:42: the rift mother", or "Next boss in 0:42". With no timer from the game
        // (0 and no name) it says what he does instead of a clock stuck at 0:00.
        public static string Next(float seconds, string bossName)
        {
            if (seconds < 0) return "He has no boss left to call: kill him to end the night";   // his list is done (-1)
            if (seconds == 0 && string.IsNullOrEmpty(bossName)) return "He calls a boss every minute";   // the game gives no timer
            int s = seconds <= 0 ? 0 : (int)System.Math.Ceiling(seconds);
            string clock = s / 60 + ":" + (s % 60).ToString("00");
            return "Next boss in " + clock + (string.IsNullOrEmpty(bossName) ? "" : ": " + bossName);
        }
    }

    // Units stay few (cap 8, 10 Nov): the barracks says how many of the cap are out, and why it pauses.
    public static class UnitCap
    {
        public const string Stall = "unit_cap";

        // "5 of 8 units, 3 from here"; without a cap from the game only "3 units out".
        public static string Line(int units, int cap, int fromHere)
        {
            if (cap <= 0) return fromHere == 1 ? "1 unit out" : fromHere + " units out";
            return units + " of " + cap + " units, " + fromHere + " from here";
        }

        // Why the barracks waits, or null while it trains: the game's unit_cap, or simply full.
        public static string Paused(string stall, int units, int cap, int nextCap)
        {
            if (stall != Stall && (cap <= 0 || units < cap)) return null;
            return nextCap > cap ? "Paused at the cap: grow the Hearthfire for " + nextCap : "Paused at the cap";
        }
    }
}
