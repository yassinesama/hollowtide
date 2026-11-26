#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-182 (design asks before FTT-097 is final): how many of the buildings he placed in his 25 Nov games stood on a tile rules 127 calls sloped.
    /// A measure, not a check: it reads his run logs on this Mac (~/Library/Logs/hollowtide/runs, read only), each on the content of its own log's
    /// commit (git archive into the temp folder), and asks the rules' own World.FootprintOnSlope of every building he placed (his run log's
    /// PlaceBuilding orders: a save loads only on its exact content, so the orders are read, not the saves). Runs only with HT_MEASURE=1 (his
    /// logs are not in the repo); prints one line per order on a slope, with the night from his dusk and dawn saves.
    /// </summary>
    public class HisSlopeCountTests
    {
        readonly ITestOutputHelper output;
        public HisSlopeCountTests(ITestOutputHelper o) { output = o; }

        static readonly string Runs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Logs", "hollowtide", "runs");

        static string ContentAt(string hash)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ht-slope-count-" + hash);
            string repo = Path.GetFullPath(Path.Combine(Fixtures.LiveContentDir, ".."));
            if (!Directory.Exists(Path.Combine(dir, "content")))
            {
                Directory.CreateDirectory(dir);
                Run("git", $"-C \"{repo}\" archive -o \"{dir}/c.tar\" {hash} content");
                Run("tar", $"-xf \"{dir}/c.tar\" -C \"{dir}\"");
            }
            Run("python3", $"-I \"{repo}/content/fill_moved_fields.py\" \"{dir}/content\"");   // content from before 25 Nov: the numbers the rules used to type, written in (a field already there is left alone)
            // Blocks the rules need since (rocks): today's, for what is missing. Only the footprint and the ground matter to this measure.
            string limitsFile = Path.Combine(dir, "content", "limits.json");
            var limits = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(limitsFile));
            var live = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.LiveContentDir, "limits.json")));
            foreach (var p in live.Properties()) if (limits[p.Name] == null) limits[p.Name] = p.Value.DeepClone();
            File.WriteAllText(limitsFile, limits.ToString());
            return Path.Combine(dir, "content");
        }

        static void Run(string file, string args)
        {
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
            p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit();
        }

        [Fact]
        public void His_25_Nov_buildings_on_a_sloped_tile()
        {
            if (Environment.GetEnvironmentVariable("HT_MEASURE") != "1" || !Directory.Exists(Runs)) return;
            int total = 0, onSlope = 0, towersOnSlope = 0;
            foreach (var log in Directory.GetFiles(Runs, "2026-11-25-*-abbey.jsonl").OrderBy(f => f))
            {
                string stem = Path.GetFileNameWithoutExtension(log);
                // his saves are written at each dusk and dawn: their ticks tell which night an order fell in (about: a save is the first frame after)
                var saves = Directory.GetFiles(Runs, stem + ".*.state").Select(f => int.Parse(Regex.Match(Path.GetFileName(f), @"\.(\d+)\.state$").Groups[1].Value)).OrderBy(x => x).ToList();
                if (saves.Count == 0) continue;
                var lines = File.ReadLines(log).ToList();
                string hash = Regex.Match(lines[0], "\"content\":\"([0-9a-f]+)\"").Groups[1].Value;
                string content = ContentAt(hash);
                var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(content, "maps", "abbey.json")), GameContent.Build(ContentSet.FromDirectory(content)), 1, new SimOptions { IgnoreFog = true });
                var w = sim.World; var t = w.Tables;
                int gameTotal = 0, gameSlope = 0;
                foreach (var line in lines.Skip(1))
                {
                    var o = Newtonsoft.Json.Linq.JObject.Parse(line);
                    if ((string?)o["cmd"] != "PlaceBuilding") continue;
                    var a = o["args"]!;
                    int kind = t.FindBuilding((string)a["Kind"]!);
                    if (kind < 0) continue;
                    gameTotal++;
                    var pos = new Vec2((float)a["Pos"]!["x"]!, (float)a["Pos"]!["y"]!);
                    if (!w.FootprintOnSlope(kind, pos)) continue;
                    gameSlope++;
                    var k = t.Buildings[kind];
                    bool tower = k.Role == BuildingRole.Tower;
                    if (tower) towersOnSlope++;
                    int tick = (int)o["tick"]!, c = w.Grid.CellOf(pos);
                    output.WriteLine($"{stem} night {1 + saves.Count(x => x <= tick) / 2} (tick {tick}): {k.Name} at ({pos.x}, {pos.y}), tile {c % w.Grid.Width},{c / w.Grid.Width}{(tower ? " TOWER" : "")}");
                }
                output.WriteLine($"{stem}: {gameSlope} of {gameTotal} placing orders on a sloped tile (content {hash})");
                total += gameTotal; onSlope += gameSlope;
            }
            output.WriteLine($"all 25 Nov games: {onSlope} of {total} placing orders on a sloped tile, {towersOnSlope} of them towers");
        }
    }
}
