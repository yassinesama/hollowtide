using System;
using System.Collections.Generic;
using Hollowtide.UI;
using UnityEngine.Networking;

namespace Hollowtide.Bridge
{
    // The leaderboard shared by everyone (1 Dec, his ask: "does the leaderboard actually work and is updated with the score of people?";
    // the contract is docs/leaderboard-server.md, the server game/server/worker.js). It sits in front of the device's own board
    // (LocalRunBoard), which still keeps every run: a run is written there first, then sent; the board shown is the server's, and the
    // device's own runs when the server cannot be reached. A check run never sends. The typed name also goes on the recorded game
    // (GameUpload.Name).
    public sealed class HostedRunBoard : IRunBoard
    {
        readonly LocalRunBoard local;
        string map = "abbey";   // the board shown: the map of the last run sent (the abbey until one is)

        public HostedRunBoard(LocalRunBoard local) { this.local = local; }

        public string Device => local.Device;
        public string LastName => local.LastName;
        static bool Sends => !TestRun.Muted;

        public void Submit(RunLine line, Action<bool> done)
        {
            local.Submit(line, ok =>
            {
                if (!Sends) { done?.Invoke(ok); return; }
                if (!string.IsNullOrEmpty(line.map)) map = line.map;
                if (line.name != RunBoardPlan.NoName) GameUpload.Name(line.name);
                var req = new UnityWebRequest(GameUpload.Server + "/runs", "POST")
                {
                    uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(RunBoardPlan.LineJson(line))),
                    downloadHandler = new DownloadHandlerBuffer(),
                };
                req.SetRequestHeader("Content-Type", "text/plain");   // a plain send, no extra question first from the browser
                req.timeout = 8;
                // Answered once the server has it, so the board read just after shows this run.
                req.SendWebRequest().completed += _ =>
                {
                    if (req.result != UnityWebRequest.Result.Success) UnityEngine.Debug.LogWarning("leaderboard: not sent: " + req.error);
                    req.Dispose();
                    done?.Invoke(ok);
                };
            });
        }

        public void Top(int n, Action<List<RunLine>> done)
        {
            if (!Sends) { local.Top(n, done); return; }
            var req = UnityWebRequest.Get($"{GameUpload.Server}/top?map={Uri.EscapeDataString(map)}&n={Math.Min(n, 100)}");
            req.timeout = 8;
            req.SendWebRequest().completed += _ =>
            {
                List<RunLine> got = null;
                if (req.result == UnityWebRequest.Result.Success) got = RunBoardPlan.FromJson("{\"runs\":" + req.downloadHandler.text + "}").runs;
                else UnityEngine.Debug.LogWarning("leaderboard: the shared board could not be read, this device's runs shown: " + req.error);
                req.Dispose();
                if (got != null) done?.Invoke(got);
                else local.Top(n, done);
            };
        }
    }
}
