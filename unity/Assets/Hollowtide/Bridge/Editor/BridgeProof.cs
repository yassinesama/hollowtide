using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.Bridge.Editor
{
    // What the architecture pass compares before and after a step in Bridge (replay hashes cannot see
    // Bridge, they play the sim alone). Writes into unity/Logs/proof: every catalog row, and for three
    // run logs played on the real bridge, one line of counts and summed positions every 1,000 ticks and
    // at the end. The same content commit with no play change gives the same files: diff must be empty.
    public static class BridgeProof
    {
        const int Every = 1000, MostTicks = 200000;
        static readonly string[] RunLogs = { "2026-11-06-093124-mountain-hold", "2026-11-06-092727-mountain-hold", "2026-11-06-103912-equilibrium" };

        public static void Run(IReadOnlyDictionary<string, string> content)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "proof"));
            Directory.CreateDirectory(folder);
            RunLog.Enabled = false;
            UiGameBridge.TutorialRun = false;
            string runs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library/Logs/hollowtide/runs");
            bool catalogDone = false;
            foreach (var name in RunLogs)
            {
                earlyLogged = false;
                string path = Path.Combine(runs, name + ".jsonl");
                if (!File.Exists(path)) { Debug.LogError("bridge proof: no run log " + path); continue; }
                var file = ReplayFile.Load(path);
                var sim = new RealSim { MaxRing = file.Ring, Replay = file };
                sim.Create(content, "maps/" + Path.GetFileNameWithoutExtension(file.Map), file.Seed, Caps.Default(false));
                // After the first sim exists: the catalog may read its tables.
                if (!catalogDone) { catalogDone = true; File.WriteAllText(Path.Combine(folder, "catalog.txt"), Catalog(content)); }
                File.WriteAllText(Path.Combine(folder, name + ".txt"), Play(sim, file, name.StartsWith("2026-11-06-093124")));
                Debug.Log($"bridge proof: {name} played, hash {file.Hash}, state at tick {Every} {earlyHash}");
                Debug.Log($"bridge proof parts: {name} tick {Every} {partsAt1000}");
            }
            Debug.Log("bridge proof: files in " + folder);
        }

        // 093124 parts from sim's headless replay between ticks 4000 and 4804 (8 Nov): its state hash and
        // line every CloseEvery ticks there, to find the first tick that differs.
        const int CloseFrom = 4000, CloseTo = 4804, CloseEvery = 50;
        static bool earlyLogged;
        static string earlyHash = "none", partsAt1000 = "none";

        static string Play(RealSim sim, ReplayFile file, bool close)
        {
            var text = new StringBuilder();
            var shot = new RenderSnapshot(Caps.Default(false));
            var events = new List<WorldEvent>();
            for (int t = 1; t <= MostTicks && !file.Over; t++)
            {
                events.Clear();
                sim.Tick(events);
                // The sim's state hash before the snapshot is filled, as headless takes it (it never fills one), and
                // after: if they differ, filling touches something the hash covers (8 Nov: 093124 differed from
                // headless at tick 1000 yet agreed at 4000). With the sim's own tick count beside the loop's.
                bool line = t % Every == 0 || file.Over;
                string before = line ? sim.StateHash() : null;
                if (t == Every) partsAt1000 = sim.StateParts();
                sim.Fill(shot);
                // Each line opens with the sim's state hash, so sim can confirm the early ticks match its headless
                // replay before the float split (Mono and .NET 8 drift apart later; the bridge keeps its own baselines).
                if (line)
                {
                    string after = sim.StateHash();
                    if (!earlyLogged && t == Every) { earlyLogged = true; earlyHash = $"{before} (after fill {after}, sim tick {sim.SimTick}, loop {t})"; }
                    text.AppendLine("state " + before + " filled " + after + " simtick " + sim.SimTick + " " + Line(shot));
                }
                if (close && shot.Tick >= CloseFrom && shot.Tick <= CloseTo && shot.Tick % CloseEvery == 0)
                {
                    string at = "state " + sim.StateHash() + " " + Line(shot);
                    text.AppendLine(at);
                    Debug.Log("bridge proof close: " + at);
                }
            }
            text.AppendLine("applied " + file.Applied + " refused " + file.Refused + " hash " + file.Hash);
            return text.ToString();
        }

        static string Line(RenderSnapshot s)
        {
            int enemies = 0, units = 0, pile = 0;
            float enemySum = 0f, unitSum = 0f, buildingSum = 0f, itemSum = 0f;
            for (int i = 0; i < s.Enemies.High; i++) if (s.Enemies.Alive[i]) { enemies++; enemySum += s.Enemies.X[i] + s.Enemies.Y[i] + s.Enemies.Hp01[i]; }
            for (int i = 0; i < s.Units.High; i++) if (s.Units.Alive[i]) { units++; unitSum += s.Units.X[i] + s.Units.Y[i]; }
            for (int i = 0; i < s.BuildingCount; i++) buildingSum += s.BuildingX[i] + s.BuildingY[i] + s.BuildingHp01[i];
            for (int i = 0; i < s.BeltItemCount; i++) itemSum += s.ItemX[i] + s.ItemY[i];
            foreach (int count in s.Pile) pile += count;
            return string.Format(CultureInfo.InvariantCulture, "tick {0} phase {1} hero {2:F3} {3:F3} hearth {4:F2} pile {5} enemies {6} {7:F3} units {8} {9:F3} buildings {10} {11:F3} belts {12} items {13} {14:F3} walls {15} shots {16}",
                s.Tick, s.Phase, s.HeroX, s.HeroY, s.HearthHp, pile, enemies, enemySum, units, unitSum, s.BuildingCount, buildingSum, s.BeltCount, s.BeltItemCount, itemSum, s.WallCount, s.ProjectileCount);
        }

        // Every public field of the catalog and of each row, at the widest ring and at ring 0.
        static string Catalog(IReadOnlyDictionary<string, string> content)
        {
            var text = new StringBuilder();
            foreach (int ring in new[] { int.MaxValue, 0 })
            {
                var catalog = UiGameBridge.MakeCatalog(content, ring);
                text.AppendLine("== ring " + ring);
                foreach (var field in typeof(UiCatalog).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (field.Name != nameof(UiCatalog.rows)) text.AppendLine(field.Name + ": " + Words(field.GetValue(catalog)));
                foreach (var row in catalog.rows)
                {
                    text.AppendLine("-- " + row.kind);
                    foreach (var field in typeof(BarRow).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        text.AppendLine(field.Name + ": " + Words(field.GetValue(row)));
                }
            }
            return text.ToString();
        }

        static string Words(object value)
        {
            if (value == null) return "null";
            if (value is string plain) return plain;
            if (value is IFormattable number) return number.ToString(null, CultureInfo.InvariantCulture);
            if (value is IEnumerable list) return "[" + string.Join(", ", list.Cast<object>().Select(Words).OrderBy(w => w, StringComparer.Ordinal)) + "]";
            return value.ToString();
        }
    }
}
