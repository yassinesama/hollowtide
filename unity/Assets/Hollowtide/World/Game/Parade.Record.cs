using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "record" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_record = Scene("record", "maps/test-flat-arena", "-", "-", "300", p => p.RecordScene());

        IEnumerator RecordScene()
        {
            // parade limit: 1200 (a whole night 8 game is about 77600 ticks, played from its commands to each jump)
            // On the web the records' index comes down after launch (ReplayStore.FetchFilmIndex).
            if (Application.platform == RuntimePlatform.WebGLPlayer) yield return WaitFor(() => ReplayStore.Records().Count > 0, 60f);
            var records = ReplayStore.Records();
            Check("records found", records.Count > 0, $"{records.Count} records installed, exact build {ReplayStore.ExactBuild}");
            if (records.Count == 0) yield break;
            if (!ReplayStore.ExactBuild)
            {
                // Mono: every record greyed with its reason, none playable.
                int greyed = 0; foreach (var e in ui.Replays) if (e.id.StartsWith("rec:") && !e.playable) greyed++;
                Check("records greyed on Mono", greyed == records.Count, $"{greyed} of {records.Count} greyed: {ReplayStore.RecordNotPlayable(records[0])}");
                yield break;
            }
            // The shortest record, so the check plays a whole game quickly; or the one -replaypick names (parade.sh passes PARADE_REPLAY;
            // 24 Nov, shift-audit: does the IL2CPP build compute the learner's game as headless .NET did?).
            var args = TestRun.Args;
            int ai = System.Array.IndexOf(args, "-replaypick");
            string wanted = ai >= 0 && ai + 1 < args.Length && args[ai + 1].Length > 0 ? args[ai + 1] : null;
            var r = wanted != null ? records.Find(x => x.id == wanted) : records.OrderBy(x => x.ticks).First();
            Check("record named", r != null, wanted == null ? "the shortest" : $"{wanted} {(r != null ? "found" : "not among " + string.Join(", ", records.Select(x => x.id)))}");
            if (r == null) yield break;
            Check("record playable", ReplayStore.RecordNotPlayable(r) == null, $"{r.id}: {ReplayStore.RecordNotPlayable(r) ?? "playable"}, {r.ticks} ticks, sim {r.sim}, end hash {r.hash ?? "not in the index"}");
            bool started = false;
            ui.StartReplay("rec:" + r.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 30f);
            int end = ui.Replay.ticks;
            // A named record (24 Nov, shift-audit's IL2CPP check): played straight from tick 0 to its end from its commands, no
            // checkpoint loaded (a checkpoint near the end would prove little: the build must compute the whole game). Steps of 2000
            // ticks on the sim's own thread, its own tick count read after each. The first try jumped like the default below, and
            // every jump came back at tick 0 in under half a second, so this path never jumps.
            if (wanted != null)
            {
                yield return WaitFor(() => !UiGameBridge.WorldLoading, 60f);
                float playFrom = Time.realtimeSinceStartup;
                long simTick = 0; int rounds = 0, keysSame = 0, keysChecked = 0; int partedAt = -1;
                // It stops on each of the record's key states too: the game's hash there against the key's own, so a build that
                // parts from the record says the first key where it does ("record keyframe <tick>: hash <ours>, the key's <theirs>").
                var keyStops = new List<int>(); foreach (int k in r.keys) if (k > 0 && k < end) keyStops.Add(k);
                // -tickhash <from>-<to> (24 Nov, shift-audit: the web build parts from the record between two keys): one tick at a time in
                // that window, "tick N: hash H" for each, and the hash part by part (RealSim.StateParts) at its first tick, every 100th and its last.
                int hashFrom = -1, hashTo = -1;
                int th = System.Array.IndexOf(TestRun.Args, "-tickhash");
                if (th >= 0 && th + 1 < TestRun.Args.Length)
                {
                    var ends = TestRun.Args[th + 1].Split('-');
                    if (ends.Length == 2 && int.TryParse(ends[0], out int a0) && int.TryParse(ends[1], out int a1)) { hashFrom = Mathf.Max(1, a0); hashTo = Mathf.Min(end, a1); }
                }
                while (simTick < end && rounds < 100000)
                {
                    rounds++;
                    bool stepped = false; long told = -1;
                    int nextStop = end; foreach (int k in keyStops) if (k > simTick) { nextStop = k; break; }
                    if (hashFrom > 0 && simTick < hashFrom) nextStop = Mathf.Min(nextStop, hashFrom);
                    else if (hashFrom > 0 && simTick < hashTo) nextStop = (int)simTick + 1;
                    runner.Advance((int)System.Math.Min(2000, nextStop - simTick), () => stepped = true);
                    yield return WaitFor(() => stepped, 300f);
                    runner.Ask(() => runner.Sim is RealSim real ? (object)real.SimTick : -1L, t => told = t is long l ? l : -1L);
                    yield return WaitFor(() => told != -1, 10f);
                    if (!stepped || told <= simTick) { Debug.Log($"parade record: no progress, sim tick {told} after {simTick} (stepped {stepped})"); simTick = told; break; }
                    simTick = told;
                    if (rounds % 5 == 0 && (hashFrom < 0 || simTick < hashFrom || simTick > hashTo)) Debug.Log($"parade record: sim tick {simTick} of {end}, {Time.realtimeSinceStartup - playFrom:0} s");
                    if (hashFrom > 0 && simTick >= hashFrom && simTick <= hashTo)
                    {
                        bool withParts = simTick == hashFrom || simTick == hashTo || simTick % 100 == 0;
                        string[] said = null;
                        runner.Ask(() => runner.Sim is RealSim real ? new[] { real.StateHash(), withParts ? real.StateParts() : null } : null, h => said = h as string[] ?? new string[2]);
                        yield return WaitFor(() => said != null, 10f);
                        Debug.Log($"tick {simTick}: hash {said?[0]}");
                        if (withParts && said?[1] != null) Debug.Log($"tick {simTick} parts: {said[1].Replace("\n", " | ")}");
                    }
                    if (keyStops.Contains((int)simTick))
                    {
                        int keyTick = (int)simTick; bool keyHere = false, keyAsked = false;
                        ReplayStore.KeyReady(r.dir, "records/" + r.file, keyTick, ok => { keyHere = ok; keyAsked = true; });
                        yield return WaitFor(() => keyAsked, 60f);
                        string ours = null, theirs = null; bool hashedKey = false;
                        byte[] keyBytes = null;
                        try { if (keyHere) keyBytes = System.IO.File.ReadAllBytes(System.IO.Path.Combine(r.dir, "keys", keyTick + ".state")); } catch (System.Exception) { }
                        runner.Ask(() => runner.Sim is RealSim real ? new[] { real.StateHash(), keyBytes != null ? real.KeyframeHash(keyBytes) : null } : null, h => { if (h is string[] two) { ours = two[0]; theirs = two[1]; } hashedKey = true; });
                        yield return WaitFor(() => hashedKey, 30f);
                        keysChecked++;
                        bool same = ours != null && ours == theirs;
                        if (same) keysSame++; else if (partedAt < 0 && theirs != null) partedAt = keyTick;
                        Debug.Log($"record keyframe {keyTick}: hash {ours}, the key's {theirs ?? "(not read)"}{(same ? "" : " DIFFERS")}");
                    }
                }
                string fullHash = null; bool hashed = false;
                runner.Ask(() => runner.Sim is RealSim real ? real.StateHash() : "no sim", h => { fullHash = h as string; hashed = true; });
                yield return WaitFor(() => hashed, 10f);
                int wantTick = r.endTick > 0 ? r.endTick : end;
                Check("record exact", simTick == wantTick && (r.hash == null ? fullHash != null : fullHash == r.hash),
                    $"end tick {simTick}, the record's {wantTick}; end hash {fullHash}, the record's {r.hash ?? "(not given)"}; played from tick 0 in {Time.realtimeSinceStartup - playFrom:0} s; key states the same {keysSame} of {keysChecked}{(partedAt >= 0 ? ", first parted at key " + partedAt : "")}");
                bool gone = false; ui.LeaveReplay(() => gone = true); yield return WaitFor(() => gone, 5f);
                yield break;
            }
            // Through the checkpoints: jump to the middle, back to a quarter, then to the end.
            foreach (int target in new[] { end / 2, end / 4, end })
            {
                float asked = Time.realtimeSinceStartup;
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = target });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 400f);
                yield return null; yield return null;
                Check($"record seek {target}", Mathf.Abs(Cur.Tick - target) <= 1, $"asked tick {target}, at {Cur.Tick}, in {(Time.realtimeSinceStartup - asked):F1} s");
            }
            string hash = null; bool asked2 = false;
            runner.Ask(() => runner.Sim is RealSim real ? real.StateHash() : "no sim", h => { hash = h as string; asked2 = true; });
            yield return WaitFor(() => asked2, 5f);
            int wantEnd = r.endTick > 0 ? r.endTick : end;
            Check("record exact", (r.hash == null ? hash != null : hash == r.hash) && Cur.Tick == wantEnd, $"end tick {Cur.Tick}, the record's {wantEnd}; end hash {hash}, the record's {r.hash ?? "(not given: only logged)"}");
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }
    }
}
