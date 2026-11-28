using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "abbeyfirst" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_abbeyfirst = Scene("abbeyfirst", "maps/abbey", "proof", "front", "480", p => p.AbbeyFirstScene());

        // abbeyfirst -map maps/abbey (16 Nov, design: the jam map as he starts it, sim 6d27391's abbey keys): a new game, no help. Says in
        // plain lines: the phase it opens in, the prebuilt base and units, which rift each new enemy came out of on the opening night and
        // on night 1, whether the opening ends when cleared, the top bar's night count; pictures at the start, at the opening's crowd, at
        // night 1, and a shield husk close. The "Tonight" line and the top strip are read off the pictures.
        IEnumerator AbbeyFirstScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/abbeyfirst" : "../../../../Logs/abbeyfirst");
            System.IO.Directory.CreateDirectory(dir);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            if (Cur == null) { Check("the abbey started", false, "no snapshot"); yield break; }
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            string PhaseName(int p) => p == 0 ? "day" : p == 1 ? "dusk" : "night";
            string Rifts() { var c = Cur; var parts = new List<string>(); for (int i = 0; i < c.RiftCount; i++) parts.Add($"rift {i} {(c.RiftOpen[i] ? "open" : "shut")}{(c.RiftVisible[i] ? "" : " hidden")}"); return string.Join(", ", parts) + $", chosen {c.RiftChosen}"; }
            string Kinds() { var c = Cur; var names = runner.Sim.BuildingNames; var n = new SortedDictionary<string, int>(); for (int i = 0; i < c.BuildingCount; i++) { var k = c.BuildingKind[i] >= 0 && c.BuildingKind[i] < names.Count ? names[c.BuildingKind[i]] : "?"; n[k] = n.TryGetValue(k, out var v) ? v + 1 : 1; } var l = new List<string>(); foreach (var kv in n) l.Add($"{kv.Key} {kv.Value}"); return string.Join(", ", l); }
            string Units() { var c = Cur; var names = runner.Sim.UnitNames; var n = new SortedDictionary<string, int>(); for (int i = 0; i < c.Units.High; i++) if (c.Units.Alive[i]) { var k = c.Units.Kind[i] >= 0 && c.Units.Kind[i] < names.Count ? names[c.Units.Kind[i]] : "?"; n[k] = n.TryGetValue(k, out var v) ? v + 1 : 1; } var l = new List<string>(); foreach (var kv in n) l.Add($"{kv.Key} {kv.Value}"); return l.Count > 0 ? string.Join(", ", l) : "none"; }
            int Alive() { var c = Cur; int a = 0; for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i]) a++; return a; }
            // Each enemy, the first time it is seen, is put to the rift nearest it then: rift A is index 0, B index 1.
            var seen = new HashSet<long>();
            var fromRift = new int[8];
            void Count()
            {
                var c = Cur; if (runner.Map == null) return;
                for (int i = 0; i < c.Enemies.High; i++)
                {
                    if (!c.Enemies.Alive[i]) continue;
                    long key = ((long)c.Enemies.Generation[i] << 20) | (long)i;
                    if (!seen.Add(key)) continue;
                    int best = -1; float bd = float.MaxValue;
                    for (int r = 0; r < runner.Map.Rifts.Count && r < fromRift.Length; r++) { var (_, rx, ry) = runner.Map.Rifts[r]; float d = (rx - c.Enemies.X[i]) * (rx - c.Enemies.X[i]) + (ry - c.Enemies.Y[i]) * (ry - c.Enemies.Y[i]); if (d < bd) { bd = d; best = r; } }
                    if (best >= 0) fromRift[best]++;
                }
            }
            string FromRifts() { var l = new List<string>(); for (int r = 0; runner.Map != null && r < runner.Map.Rifts.Count && r < fromRift.Length; r++) l.Add($"{runner.Map.Rifts[r].Item1} {fromRift[r]}"); return string.Join(", ", l); }
            int shots = 0;
            IEnumerator Watch(string what, float seconds, System.Func<bool> stop = null)
            {
                float until = Time.realtimeSinceStartup + seconds, next = 0f;
                while (Time.realtimeSinceStartup < until && (stop == null || !stop()))
                {
                    foreach (var e in runner.Events) if (e.Type == EventTypes.ShotFired) shots++;
                    Count();
                    if (Time.realtimeSinceStartup >= next)
                    {
                        next = Time.realtimeSinceStartup + 10f; var c = Cur;
                        Debug.Log($"parade {scene}: {what} tick {c.Tick}, day {c.Day} {PhaseName(c.Phase)} ({c.SecondsLeftInPhase:0} s left), {Rifts()}, enemies alive {Alive()}, came out of: {FromRifts()}, shots {shots}, fire {c.HearthHp:0}/{c.HearthMaxHp:0}, outcome {OutcomeName(c.Outcome)}");
                    }
                    yield return null;
                }
            }
            IEnumerator Picture(string name)
            {
                for (int f = 0; f < 20; f++) yield return null;
                string path = System.IO.Path.Combine(dir, name + ".png");
                Photo(path);
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                Debug.Log($"parade {scene}: picture {path}");
            }
            var c0 = Cur;
            Debug.Log($"parade {scene}: start: map {runner.MapName}, day {c0.Day}, {PhaseName(c0.Phase)} ({c0.SecondsLeftInPhase:0} s left), nights in the run {c0.NightsInRun}, {Rifts()}, buildings: {Kinds()}, units: {Units()}, maps from the repo: {ContentSource.RepoMaps ?? "no"}");
            Check("opens at night", c0.Phase == 2, PhaseName(c0.Phase));
            Check("the pyromancer is there", Units().Contains("pyromancer"), Units());
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            yield return Picture("1-start");
            // The opening night: until it ends (cleared) or 150 s.
            int startDay = c0.Day;
            yield return Watch("opening:", 150f, () => Cur.Phase != 2 || Cur.Outcome != 0);
            var c1 = Cur;
            string opening = FromRifts();
            Debug.Log($"parade {scene}: the opening: ended {(c1.Phase != 2 ? $"into {PhaseName(c1.Phase)} at tick {c1.Tick} (day {c1.Day})" : "NOT within 150 s")}, came out of: {opening}, shots {shots}, enemies alive {Alive()}, fire {c1.HearthHp:0}/{c1.HearthMaxHp:0}");
            Check("the opening ends when cleared", c1.Phase != 2 && Alive() == 0, $"{PhaseName(c1.Phase)}, {Alive()} alive");
            Check("only rift A on the opening", fromRift[0] > 0 && fromRift[1] == 0, opening);
            yield return Picture("2-after-opening");
            // Night 1: dusk forced, then the night watched for 75 s.
            System.Array.Clear(fromRift, 0, fromRift.Length);
            ui.Send(new DebugSetPhase { phase = "Dusk" }, r => Debug.Log("dusk: " + (r.ok ? "ok" : r.reason)));
            yield return WaitFor(() => Cur.Phase == 1, 15f);
            yield return Picture("3-dusk-night-1");
            yield return WaitFor(() => Cur.Phase == 2, 90f);
            yield return Watch("night 1:", 75f, () => Cur.Outcome != 0);
            string night1 = FromRifts();
            Debug.Log($"parade {scene}: night 1 (day {Cur.Day}): came out of: {night1}, enemies alive {Alive()}, fire {Cur.HearthHp:0}/{Cur.HearthMaxHp:0}");
            Check("only rift A on night 1", fromRift[0] > 0 && fromRift[1] == 0, night1);
            Pause();
            yield return Picture("4-night-1");
            // The bigger shield husk (size 1.5) in a crowd: three walk in beside the thickest spot, then a close picture.
            var hearth = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            var best = ThickestCrowd(hearth, out int alive, out int most);
            Spawn("shield_husk", best.x + 1.5f, best.z + 1.5f, 3, 1f);
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            for (int f = 0; f < 45; f++) yield return null;
            Pause();
            int sk = IndexOfName(runner.Sim.EnemyNames, "shield_husk"), at = -1;
            { var cc = Cur; for (int i = 0; sk >= 0 && i < cc.Enemies.High; i++) if (cc.Enemies.Alive[i] && cc.Enemies.Kind[i] == sk) { at = i; break; } }
            if (at >= 0 && rig != null)
            {
                CameraRig.NoInput = true; rig.Locked = false;
                rig.Yaw = 45f; rig.Jump(WorldKit.ToWorld(Cur.Enemies.X[at], Cur.Enemies.Y[at]), 12f);
                yield return Picture("5-shield-husk-in-crowd");
            }
            var retiredKinds = new[] { "sawmill", "plank", "gate_plank" };
            var onBar = ui.Catalog == null ? new List<string>() : ui.Catalog.rows.ConvertAll(r => r.kind);
            Check("no retired building on the bar", ui.Catalog != null && !onBar.Exists(k => System.Array.IndexOf(retiredKinds, k) >= 0), string.Join(", ", onBar));
        }
    }
}
