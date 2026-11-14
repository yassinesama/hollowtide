// Refused clicks check (13 Nov evening, Yassine's yes): the player's refused attempts go to a side file beside the run log
// (<run>.refused.jsonl), never into the command record. This makes the mountain-hold run headless, the way RealSim makes it, and
// tries a sawmill on the trees nearest the Hearthfire: the sim must refuse it, and the side file must hold exactly one line
// naming PlaceBuilding, sawmill, the spot, the sim's reason and the sentence the player reads for it. Then one click the screen
// blocks (from "screen") makes it two lines, and the run log path itself is never written. Prints ok or FAIL per check.
// Usage: dotnet run --project unity/tools/refusedcheck
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;

static class Program
{
    static int bad;
    static void Check(bool ok, string what) { if (!ok) bad++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); }

    static int Main()
    {
        string repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
        if (!Directory.Exists(Path.Combine(repo, "content"))) repo = Directory.GetCurrentDirectory();
        string content = Path.Combine(repo, "content"), mapKey = "maps/mountain-hold";
        var files = new Dictionary<string, string>();
        foreach (var name in ContentSet.FileNames)
        {
            var f = Path.Combine(content, name + ".json");
            if (File.Exists(f)) files[name] = File.ReadAllText(f);
        }
        var map = MapData.FromJson(File.ReadAllText(Path.Combine(content, mapKey + ".json")), mapKey);
        var sim = Sim.Create(map, ContentSet.FromJson(files), 1, new SimOptions { MaxRing = 0, Profile = "desktop", Tutorial = false, GuidedId = null, CrowdSpacingScale = 1f });

        string dir = Path.Combine(Path.GetTempPath(), "hollowtide-refusedcheck-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        string runLog = Path.Combine(dir, "2026-11-13-000000-mountain-hold.jsonl");
        var refused = new RefusedLog(runLog);
        Check(refused.Path == Path.Combine(dir, "2026-11-13-000000-mountain-hold.refused.jsonl"), "side file named after the run log: " + Path.GetFileName(refused.Path));

        // The trees nearest the Hearthfire, so fog is not the reason.
        var hf = map.Hearthfire;
        var tree = map.Nodes.Where(n => n.Kind == "woods").OrderBy(n => (n.Pos.x - hf.x) * (n.Pos.x - hf.x) + (n.Pos.y - hf.y) * (n.Pos.y - hf.y)).First();
        var cmd = new PlaceBuilding("sawmill", tree.Pos, 0);
        int tick = sim.TickCount;
        var r = sim.Apply(cmd);
        Check(!r.Ok, $"sawmill on the trees at ({tree.Pos.x}, {tree.Pos.y}) refused by the sim: {r.Reason}");
        Check(r.Reason != "out_of_fog" && !(r.Reason ?? "").StartsWith("not_enough"), "refused for the trees, not fog or the pile");
        if (!r.Ok) refused.Sim(tick, cmd, r.Reason);
        Check(!File.Exists(runLog), "the run log itself is not written");

        var lines = File.Exists(refused.Path) ? File.ReadAllLines(refused.Path) : new string[0];
        Check(lines.Length == 1, $"one line in the side file ({lines.Length})");
        if (lines.Length >= 1)
        {
            Console.WriteLine("     " + lines[0]);
            var o = JObject.Parse(lines[0]);
            string words = new ReasonWords(i => i.Replace('_', ' ')).Refused(r.Reason);
            Check((int)o["tick"] == tick && (string)o["from"] == "sim" && (string)o["tried"] == "PlaceBuilding" && (string)o["kind"] == "sawmill", "tick, from sim, PlaceBuilding, sawmill");
            Check(o["at"] is JArray at && Math.Abs((float)at[0] - tree.Pos.x) < 0.01f && Math.Abs((float)at[1] - tree.Pos.y) < 0.01f, "where: the trees' spot");
            Check((string)o["reason"] == r.Reason && (string)o["words"] == words && ReasonWords.Knows(r.Reason), $"reason and the player's words: \"{words}\"");
        }

        refused.Screen(tick, "PlaceWall", "palisade", new[] { tree.Pos.x, tree.Pos.y }, "out_of_fog", null);
        refused.Dispose();
        lines = File.ReadAllLines(refused.Path);
        Check(lines.Length == 2 && (string)JObject.Parse(lines[1])["from"] == "screen" && (string)JObject.Parse(lines[1])["words"] == "You cannot see there yet", "a screen block adds a second line, from screen, with its words");

        var none = new RefusedLog(Path.Combine(dir, "quiet.jsonl"));
        none.Dispose();
        Check(!File.Exists(none.Path), "a run with no refusal leaves no side file");

        foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        Directory.Delete(dir);
        Console.WriteLine($"refusedcheck: {(bad == 0 ? "all ok" : bad + " failed")}");
        return bad == 0 ? 0 : 1;
    }
}
