using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 18 Nov (content), Yassine's "barely survive with my few turrets": his saved bases at dusk, played with nobody at the controls.
    ///   his-base state...                  what each saved state holds.
    ///   try-night state wave.json          loads the state, sets tonight's wave from the file, plays to the next dawn (or the fire goes out) and says what the night did.
    /// </summary>
    static class HisNights
    {
        /// <summary>
        /// 26 Nov (FTT-103): the content folder as it was at a commit (git archive into the temp folder, once per commit), so a log or a save is played
        /// on the content it was written with; null when git cannot give it. start-set walks back through these; the replay asks for its log's own.
        /// </summary>
        internal static string ContentAt(string content, string hash)
        {
            string repo = Path.GetFullPath(Path.Combine(content, ".."));
            string dir = Path.Combine(Path.GetTempPath(), "content-at-" + hash.Substring(0, Math.Min(8, hash.Length)));
            if (Directory.Exists(Path.Combine(dir, "content"))) return Path.Combine(dir, "content");
            Directory.CreateDirectory(dir);
            string tar = Path.Combine(dir, "c.tar");
            Git("git", $"-C \"{repo}\" archive -o \"{tar}\" {hash} content");
            if (!File.Exists(tar)) return null;
            Git("tar", $"-xf \"{tar}\" -C \"{dir}\"");
            return Directory.Exists(Path.Combine(dir, "content")) ? Path.Combine(dir, "content") : null;
        }
        static void Git(string file, string arguments)
        {
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
            p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit();
        }

        internal static Hollowtide.Game.Sim Load(string content, string state)
        {
            var bytes = File.ReadAllBytes(state);
            int at = 0;
            for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
            if (at > 0) bytes = bytes.Skip(at).ToArray();
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var cs = ContentSet.FromDirectory(content);
            // 19 Nov (sim e88d8fc8): the content the state was saved on, docs/playtest/replays/<run>-content, so today's content may have gained rows.
            string run = Path.GetFileName(state); run = run.Substring(0, run.IndexOf('.'));
            string saved = Path.Combine(content, "..", "docs", "playtest", "replays", run + "-content");
            var opts = new SimOptions { CrowdSpacingScale = 1f };
            if (Directory.Exists(saved)) { opts.SavedContent = ContentSet.FromDirectory(saved); opts.SavedMap = MapData.FromFile(Path.Combine(saved, "maps", "abbey.json")); map = opts.SavedMap; }   // 19 Nov night: the map moved on since (rift B), so play on the map he saved on
            return Hollowtide.Game.Sim.ResumeState(map, cs, bytes, opts);
        }

        public static int Base(string content, string[] states)
        {
            foreach (var f in states)
            {
                Hollowtide.Game.Sim sim;
                try { sim = Load(content, f); }
                catch (Exception e) { Console.WriteLine($"{Path.GetFileName(f)}: refused: {e.Message}"); continue; }
                Console.WriteLine($"{Path.GetFileName(f)}: " + Describe(sim));
            }
            return 0;
        }

        static string Describe(Hollowtide.Game.Sim sim)
        {
            var st = sim.State; var w = sim.World; var t = sim.Content.Tables;
            var towers = new SortedDictionary<string, int>();
            var others = new SortedDictionary<string, int>();
            for (int b = 0; b < w.Buildings.High; b++)
            {
                if (!w.Buildings.IsAlive(b)) continue;
                var x = w.Buildings.Items[b];
                var k = t.Buildings[x.Kind];
                if (k.Role == BuildingRole.Tower) { string key = $"{k.Name}{(x.Material > 0 ? " m" + x.Material : "")}{(x.Wrecked ? " wreck" : "")}"; towers[key] = towers.GetValueOrDefault(key) + 1; }
                else others[k.Name] = others.GetValueOrDefault(k.Name) + 1;
            }
            var walls = new SortedDictionary<string, int>();
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) { string n = t.Walls[w.Walls.items[s].Kind].Name; walls[n] = walls.GetValueOrDefault(n) + 1; }
            int traps = 0; for (int s = 0; s < w.Traps.High; s++) if (w.Traps.IsAlive(s)) traps++;
            var units = new SortedDictionary<string, int>();
            for (int s = 0; s < w.Units.High; s++) if (w.Units.IsAlive(s)) { string n = t.Units[w.Units.Kind[s]].Name; units[n] = units.GetValueOrDefault(n) + 1; }
            var foes = new SortedDictionary<string, int>();
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s)) { string n = t.Enemies[w.Enemies.Kind[s]].Name; foes[n] = foes.GetValueOrDefault(n) + 1; }
            return $"tick {sim.TickCount} day {st.Clock.Day} {st.Clock.Phase} fire L{st.Hearthfire.Level} hp {st.Hearthfire.Hp:0}; enemies [{string.Join(", ", foes.Select(kv => kv.Key + " " + kv.Value))}]; " +
                   $"towers [{string.Join(", ", towers.Select(kv => kv.Key + " " + kv.Value))}]; walls [{string.Join(", ", walls.Select(kv => kv.Key + " " + kv.Value))}]; traps {traps}; " +
                   $"units [{string.Join(", ", units.Select(kv => kv.Key + " " + kv.Value))}]; other [{string.Join(", ", others.Select(kv => kv.Key + " " + kv.Value))}]";
        }

        public static int Night(string content, string state, int maxSeconds, string waveFile = null)
        {
            var sim = Load(content, state);
            if (waveFile != null)
            {
                var r = sim.Apply(new SetNightWave(sim.State.Clock.Day, File.ReadAllText(waveFile)));
                if (!r.Ok) { Console.WriteLine("wave refused: " + r); return 1; }
            }
            var st = sim.State; var w = sim.World; var t = sim.Content.Tables;
            Console.WriteLine("start: " + Describe(sim));
            int walls0 = 0; for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) walls0++;
            int towers0 = Towers(sim);
            float fireMin = st.Hearthfire.Hp;
            var killed = new SortedDictionary<string, int>();
            int nightStart = -1, end = -1, wallsLost = 0; bool lost = false;
            for (int tk = 1; tk <= maxSeconds * 20; tk++)
            {
                foreach (var e in sim.Tick())
                {
                    if (e.Type == (int)EventType.Died && e.Other == 1) { string n = t.Enemies[e.Kind].Name; killed[n] = killed.GetValueOrDefault(n) + 1; }
                    if (e.Type == (int)EventType.WallDestroyed) wallsLost++;
                    if (e.Type == (int)EventType.HearthfireOut || e.Type == (int)EventType.RunLost) lost = true;
                }
                fireMin = Math.Min(fireMin, sim.State.Hearthfire.Hp);
                if (nightStart < 0 && sim.State.Clock.Phase == Phase.Night) nightStart = tk;
                if (nightStart >= 0 && sim.State.Clock.Phase != Phase.Night && sim.State.Clock.Phase != Phase.Dusk) { end = tk; break; }
                if (lost) { end = tk; break; }
            }
            int enemiesLeft = 0; for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s)) enemiesLeft++;
            string res = lost ? "FIRE OUT" : end > 0 ? "dawn" : $"cut at {maxSeconds} s";
            Console.WriteLine($"result: {res}; night lasted {(end > 0 && nightStart > 0 ? (end - nightStart) / 20f : -1):0} s (started {(nightStart > 0 ? nightStart / 20f : -1):0} s in); fire lowest {fireMin:0} of {sim.State.Hearthfire.MaxHp:0}, now {sim.State.Hearthfire.Hp:0}; " +
                              $"walls lost {wallsLost} of {walls0}; towers {towers0} then {Towers(sim)}; enemies left {enemiesLeft}");
            Console.WriteLine($"killed  [{string.Join(", ", killed.Select(kv => kv.Key + " " + kv.Value))}]");
            Console.WriteLine("end: " + Describe(sim));
            return 0;
        }

        static int Towers(Hollowtide.Game.Sim sim)
        {
            int n = 0; var w = sim.World; var t = sim.Content.Tables;
            for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b) && t.Buildings[w.Buildings.Items[b].Kind].Role == BuildingRole.Tower && !w.Buildings.Items[b].Wrecked) n++;
            return n;
        }
    }
}
