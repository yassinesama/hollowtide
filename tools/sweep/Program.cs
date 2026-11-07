using System;
using System.IO;
using System.Linq;
using Hollowtide.Game;

/// Plays every maps/sweep-*.json with nobody at the controls: what stands is what the map's prebuilt block placed. One line a night. Argument: content folder.
static class Sweep
{
    static void Main(string[] args)
    {
        string content = args[0];
        Console.WriteLine("map,night,hpAtDawn,lowestHp,killed,alive,wallsLeft,fed,outcome");
        foreach (var path in Directory.GetFiles(Path.Combine(content, "maps"), "sweep-*.json").OrderBy(p => p, StringComparer.Ordinal))
            Play(content, path);
    }

    static void Play(string content, string path)
    {
        var map = MapData.FromFile(path);
        var sim = Sim.Create(map, ContentSet.FromDirectory(content), ulong.Parse(Environment.GetEnvironmentVariable("SEED") ?? "1"), new SimOptions { MaxRing = 0, CrowdSpacingScale = float.Parse(Environment.GetEnvironmentVariable("SPACING") ?? "1", System.Globalization.CultureInfo.InvariantCulture) });
        sim.Apply(new DebugBuildRadius(0)); // a careful player walks to every breach: this one mends from where it stands
        string name = Path.GetFileNameWithoutExtension(path);
        Console.WriteLine("start," + name);
        var last = sim.State.Clock.Phase;
        int night = 0, cap = 20 * 60 * 40;
        float low = 1e9f;
        string fed = "";
        while (sim.Outcome == Outcome.Running && sim.TickCount < cap)
        {
            sim.Tick();
            var st = sim.State;
            var ph = st.Clock.Phase;
            if (ph == Phase.Night) low = Math.Min(low, st.Hearthfire.Hp);
            if (ph != last)
            {
                if (ph == Phase.Night) { night = st.Clock.Day; low = st.Hearthfire.Hp; fed = Fed(st); }
                if (ph == Phase.Day && night > 0)
                {
                    Row(name, night, st, low, fed, sim.Outcome);
                    if (name.Contains("Mend")) Mend(sim);
                }
                last = ph;
            }
        }
        Row(name, night, sim.State, 0, fed, sim.Outcome);
    }

    const int West = -3, East = 3;   // the wall line in tiles, y -3, the gate at -1
    const float LineY = -6;          // in world units

    /// <summary>A careful player at dawn: rebuilds every broken edge of the hold's wall from the pile.</summary>
    static void Mend(Sim sim)
    {
        var seen = new System.Collections.Generic.HashSet<int>();
        var w = sim.State.Walls;
        for (int s = 0; s < w.High; s++)
            if (w.IsAlive(s)) seen.Add((int)Math.Floor(Math.Min(w.Items[s].From.x, w.Items[s].To.x) / 2));
        for (int x = West; x < East; x++)
            if (!seen.Contains(x))
            {
                // Nobody here runs a sawmill, so a broken gate is closed with wood, as a player without planks would.
                var r = sim.Apply(new PlaceWall(new Hollowtide.Core.Vec2(x * 2, LineY), new Hollowtide.Core.Vec2((x + 1) * 2, LineY), "palisade"));
                if (!r.Ok) Console.WriteLine("mend refused at " + x + ": " + r.Reason);
            }
    }

    static string Fed(State st)
    {
        int towers = 0, full = 0;
        var b = st.Buildings;
        for (int s = 0; s < b.High; s++)
            if (b.IsAlive(s) && st.IsTower(b.Items[s])) { towers++; if (st.Arrows(b.Items[s]) > 0) full++; }
        return full + "of" + towers;
    }

    static void Row(string name, int night, State st, float low, string fed, Outcome o)
    {
        int walls = 0;
        var w = st.Walls;
        float minHp = 1e9f;
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int s = 0; s < w.High; s++)
            if (w.IsAlive(s))
            {
                walls++;
                var wall = w.Items[s];
                minHp = Math.Min(minHp, wall.Hp);
                seen.Add((int)Math.Floor(Math.Min(wall.From.x, wall.To.x) / 2));
            }
        string missing = "";
        for (int x = West; x < East; x++) if (!seen.Contains(x)) missing += x + " ";
        Console.WriteLine($"{name},{night},{st.Hearthfire.Hp:0},{low:0},{st.Stats["enemiesKilled"]},{st.Enemies.Count},{walls},{fed},{o},wallMin {minHp:0},missing {missing}");
    }
}
