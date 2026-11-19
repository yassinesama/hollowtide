using System;
using System.IO;
using System.Linq;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 19 Nov night (design, his words: "you'll make it the new start, just how I set the buildings"):
    ///   start-set state [--keep-stock] [--out file]
    /// reads his save (a .state from ~/Library/Logs/hollowtide/runs, or a save slot) on the abbey and prints its base as the abbey's start set
    /// (StartSet.From: buildings with place, turn, level, focus, rule, filter; belts; walls and gates). --keep-stock adds each tower's fill and
    /// ammo, the pile ("startPile") and the core level ("startLevel"); without it the start's own are kept. --out writes a copy of
    /// content/maps/abbey.json with that start set in it (content's file is not touched). Either way the start set is laid once in a new
    /// game and every piece that would not go is listed.
    /// </summary>
    static class StartSetTool
    {
        static Hollowtide.Game.Sim FromHistory(string content, string state)
        {
            string repo = Path.GetFullPath(Path.Combine(content, ".."));
            string log = Run("git", $"-C \"{repo}\" log --format=%H -n 60 -- content");
            foreach (var hash in log.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string dir = Path.Combine(Path.GetTempPath(), "startset-content-" + hash.Substring(0, 8));
                if (!Directory.Exists(Path.Combine(dir, "content")))
                {
                    Directory.CreateDirectory(dir);
                    string tar = Path.Combine(dir, "c.tar");
                    Run("git", $"-C \"{repo}\" archive -o \"{tar}\" {hash} content");
                    Run("tar", $"-xf \"{tar}\" -C \"{dir}\"");
                }
                try
                {
                    var sim = HisNights.Load(Path.Combine(dir, "content"), state);
                    Console.Error.WriteLine($"his save loads on content {hash.Substring(0, 8)}");
                    return sim;
                }
                catch (SnapshotRefused) { }
            }
            return null;
        }

        static string Run(string file, string arguments)
        {
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
            string o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return o;
        }

        public static int Run(string content, string[] args)
        {
            string state = args.Length > 1 ? args[1] : null;
            if (state == null || !File.Exists(state)) { Console.Error.WriteLine("start-set: give a .state file"); return 2; }
            bool keep = args.Contains("--keep-stock");
            int oi = Array.IndexOf(args, "--out");
            string outPath = oi >= 0 && oi + 1 < args.Length ? args[oi + 1] : null;
            Hollowtide.Game.Sim sim = null;
            try { sim = HisNights.Load(content, state); }
            catch (SnapshotRefused e)
            {
                // his build plays the content of its own hour: walk back through content's history until one loads his save
                // first the copy his build plays (unity's Resources/Content, stamped at the build), then content's commits
                string built = Path.GetFullPath(Path.Combine(content, "..", "unity", "Assets", "Hollowtide", "Bridge", "Resources", "Content"));
                Console.Error.WriteLine($"today's content refuses it ({e.Message}); trying the build's copy {built}");
                try { sim = HisNights.Load(built, state); Console.Error.WriteLine("his save loads on the build's content (" + File.ReadAllText(Path.Combine(built, "build-stamp.txt")).Trim() + ")"); }
                catch (SnapshotRefused e2) { Console.Error.WriteLine("not that either (" + e2.Message + "); looking back through content's commits"); sim = FromHistory(content, state); }
                if (sim == null) { Console.Error.WriteLine("start-set: no content of the last 60 commits loads this save"); return 3; }
            }
            Console.Error.WriteLine($"loaded: day {sim.State.Clock.Day} {sim.State.Clock.Phase}, core level {sim.State.Hearthfire.Level}");
            var set = StartSet.From(sim, keep);
            string abbeyPath = Path.Combine(content, "maps", "abbey.json");
            var raw = JObject.Parse(File.ReadAllText(abbeyPath));
            raw["prebuilt"] = set["prebuilt"];
            if (keep) { raw["startPile"] = set["startPile"]; raw["startLevel"] = set["startLevel"]; }
            // laid once in a new game: what would not go is said now
            string tmp = Path.Combine(Path.GetTempPath(), "abbey-startset-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(tmp, raw.ToString());
            try
            {
                var map = MapData.FromFile(tmp);
                map.Key = "abbey.json";
                var again = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(content), 1, new SimOptions());
                int b = 0; for (int s = 0; s < again.World.Buildings.High; s++) if (again.World.Buildings.IsAlive(s)) b++;
                Console.Error.WriteLine($"laid in a new game: {b} buildings (the fire included), {again.World.BeltPieces.Count} belt tiles, {again.World.Walls.Count} wall pieces");
            }
            catch (ContentException e) { Console.Error.WriteLine("start-set: laid in a new game, refused: " + e.Message); }
            finally { File.Delete(tmp); }
            if (outPath != null) { File.WriteAllText(outPath, raw.ToString(Newtonsoft.Json.Formatting.Indented)); Console.Error.WriteLine("written: " + Path.GetFullPath(outPath)); }
            else Console.WriteLine(set.ToString(Newtonsoft.Json.Formatting.Indented));
            return 0;
        }
    }
}
