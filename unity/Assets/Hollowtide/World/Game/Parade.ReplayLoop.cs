using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "replayloop" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_replayloop = Scene("replayloop", "maps/abbey", "proof", "front", "720", p => p.ReplayLoopScene());

        // replayloop -map maps/abbey -repomaps <copy>/content/maps (16 Nov, design: prove his tuning loop for real). The game reads its maps
        // from a copy of the repo's (parade.sh makes it, so his abbey.json is never written), so night trials and the live/ link are on as in
        // his own start; live/ is <copy>/live. Night 1 is played to its dawn at 3x, then night 1's row in the copy's abbey.json is changed
        // (runners 30 to 12, one group), retry_night is written to live/command.json as the page does, and the scene checks: the command
        // done, the clock back at night 1's start, a second attempt, a second results row whose runners spawned are 12, and the end of
        // night panel shown (a picture of each attempt's panel).
        IEnumerator ReplayLoopScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/replayloop" : "../../../../Logs/replayloop");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            if (ContentSource.RepoMaps == null) { Check("maps from the copy", false, "the run did not read -repomaps"); yield break; }
            string live = System.IO.Path.GetFullPath(System.IO.Path.Combine(ContentSource.RepoMaps, "..", "..", "live"));
            string mapFile = System.IO.Path.Combine(ContentSource.RepoMaps, "abbey.json");
            Debug.Log($"parade {scene}: maps from {ContentSource.RepoMaps}, live files in {live}");
            yield return WaitFor(() => NightTrialsView.Now.On, 10f);
            Check("night trials on", NightTrialsView.Now.On, "NightTrials(true) at the run's start");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            // The opening night (0) ends when cleared; then dusk is forced so night 1 comes at once.
            yield return WaitFor(() => Cur.Day >= 1 && Cur.Phase == 0, 150f);
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            yield return WaitFor(() => Cur.Phase == 2 && Cur.Day >= 1, 60f);
            int nightTick = Cur.Tick;
            Debug.Log($"parade {scene}: night 1 began at tick {nightTick}");
            yield return WaitFor(() => NightTrialsView.Now.ResultNight == 1 && NightTrialsView.Now.ResultAttempt == 1, 240f);
            var first = NightTrialsView.Now;
            Check("night 1 ended in trials", first.ResultNight == 1, $"result night {first.ResultNight}, attempt {first.ResultAttempt}, {(first.ResultLost ? "lost" : "held")}, can retry {first.CanRetry}");
            int dawnTick = Cur.Tick;
            ui.Send(new SetSpeed { speed = 0 }, _ => { }); runner.SetSpeed(0);
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "1-panel-attempt-1.png"));
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(1.5f);   // the live link writes its row
            int RowsIn() { try { var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(live, "results.json"))); return ((Newtonsoft.Json.Linq.JArray)j["attempts"]).Count; } catch { return 0; } }
            int rows1 = RowsIn();
            // Sim 2ebb3e5: the panel's damage bars (damage dealt by who, hits blocked, damage taken), read from ui's own state.
            var nr = ui.State.nightResult;
            Check("damage in the end of night panel", nr != null && nr.damageTotal > 0 && nr.damageBy.Count > 0,
                nr == null ? "no nightResult" : $"dealt {nr.damageTotal} by {string.Join(", ", System.Linq.Enumerable.Select(nr.damageBy, kv => kv.Key + " " + kv.Value))}; blocked {nr.hitsBlocked}; taken fire {nr.damageTakenFire}, walls {nr.damageTakenWalls}, buildings {nr.damageTakenBuildings}, units {nr.damageTakenUnits}");
            Check("a results row for attempt 1", rows1 >= 1, $"{rows1} rows in live/results.json");
            // The page's Save: night 1's row changed in the copy's abbey.json.
            var map = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(mapFile));
            int rowRunners = 0;   // night 1's own runners at rift_a before the rewrite
            foreach (var row in (Newtonsoft.Json.Linq.JArray)map["waves"]["nights"])
                if ((int?)row["night"] == 1) foreach (var g in (Newtonsoft.Json.Linq.JArray)row["byRift"]["rift_a"]) if ((string)g["enemy"] == "runner") rowRunners += (int)g["count"];
            int firstRunners = first.Result?["spawned"]?["rift_a"]?["runner"] != null ? (int)first.Result["spawned"]["rift_a"]["runner"] : -1;
            foreach (var row in (Newtonsoft.Json.Linq.JArray)map["waves"]["nights"])
                if ((int?)row["night"] == 1) row["byRift"]["rift_a"] = Newtonsoft.Json.Linq.JArray.Parse("[{\"enemy\":\"runner\",\"count\":12,\"groups\":1,\"secondsApart\":5}]");
            System.IO.File.WriteAllText(mapFile, map.ToString());
            // The page's retry, as it writes it.
            string id = "replayloop-" + System.DateTime.UtcNow.Ticks;
            var cmd = new Newtonsoft.Json.Linq.JObject { ["version"] = 1, ["id"] = id, ["written"] = System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"), ["do"] = "retry_night", ["map"] = "abbey", ["night"] = 1, ["reload"] = true };
            System.IO.File.WriteAllText(System.IO.Path.Combine(live, "command.json.tmp"), cmd.ToString());
            System.IO.File.Move(System.IO.Path.Combine(live, "command.json.tmp"), System.IO.Path.Combine(live, "command.json"));
            string answer = null;
            yield return WaitFor(() =>
            {
                try { var st = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(live, "status.json"))); var lc = st["lastCommand"]; if (lc != null && lc.Type == Newtonsoft.Json.Linq.JTokenType.Object && (string)lc["id"] == id) answer = $"{lc["result"]}: {lc["why"]}"; } catch { }
                return answer != null;
            }, 15f);
            Check("retry_night done", answer != null && answer.StartsWith("done"), answer ?? "no answer in live/status.json");
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            yield return WaitFor(() => NightTrialsView.Now.Attempt == 2, 10f);
            int backTick = Cur.Tick;
            // 16 Nov, sim: read after up to 10 s at 3x, so a correct restore can be some 600 ticks past night 1's start; only "went back" counts.
            Check("the dusk state came back", backTick < dawnTick && backTick <= nightTick + 700, $"tick {dawnTick} at the dawn, {backTick} after the retry (night 1 began at {nightTick})");
            Check("a second attempt", NightTrialsView.Now.Attempt == 2, $"attempt {NightTrialsView.Now.Attempt}");
            yield return WaitFor(() => NightTrialsView.Now.ResultNight == 1 && NightTrialsView.Now.ResultAttempt == 2, 240f);
            var second = NightTrialsView.Now;
            ui.Send(new SetSpeed { speed = 0 }, _ => { }); runner.SetSpeed(0);
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "2-panel-attempt-2.png"));
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(1.5f);
            int rows2 = RowsIn();
            int runners = -1;
            // Only rift_a's runners: the row written changes rift_a alone, the other rifts keep their own wave (16 Nov: 15 counted over
            // every rift, 12 at rift_a and the rest from rift_b's unchanged row).
            string perRift = "";
            if (second.Result?["spawned"] is Newtonsoft.Json.Linq.JObject sp) { runners = (int?)sp["rift_a"]?["runner"] ?? 0; foreach (var rift in sp.Properties()) perRift += $" {rift.Name} {(int?)rift.Value["runner"] ?? 0}"; }
            Check("a second results row", rows2 == rows1 + 1, $"{rows1} then {rows2} rows");
            // 16 Nov, sim: a night counts every enemy already out at its dusk (night 0's leftovers; day leftovers from sim's next
            // commit), the agreed default. So attempt 2 is the 12 written plus the same leftovers attempt 1 had over its own row.
            int leftovers = firstRunners - rowRunners;
            Check("the new wave came", runners == 12 + leftovers, $"runners at rift_a in attempt 2: {runners}, expected 12 written + {leftovers} already out at dusk (attempt 1: {firstRunners} for a row of {rowRunners}); by rift:{perRift}");
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            Check("the end of night panel showed", ui.State.nightResult != null && ui.State.nightResult.attempt == 2, $"state nightResult {(ui.State.nightResult == null ? "none" : $"night {ui.State.nightResult.night} attempt {ui.State.nightResult.attempt}")}");
        }
    }
}
