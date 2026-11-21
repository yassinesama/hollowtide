using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The leaderboard's store on this device (21 Nov, docs/why/RunBoard.md): one file, DataDir.Data/leaderboard.json, holding the
    // device's hidden random id, the name typed last and every finished run with its summary. On the web DataDir.Data is the
    // browser's database, kept by itself on each write. The file's shape is RunBoardPlan's (ToJson, FromJson), the same body a
    // hosted store sends (docs/leaderboard-server.md); a hosted store replaces this class in UiGameBridge.RunBoard only.
    public sealed class LocalRunBoard : IRunBoard
    {
        readonly string path;
        string device, lastName;
        List<RunLine> runs;

        public LocalRunBoard(string folder)
        {
            path = Path.Combine(folder, RunBoardPlan.FileName);
            Load();
        }

        public string Device => device;
        public string LastName => lastName;

        void Load()
        {
            string text = null;
            try { if (File.Exists(path)) text = File.ReadAllText(path); }
            catch (Exception e) { Debug.LogWarning("leaderboard: could not read " + path + ": " + e.Message); }
            var (d, n, r) = RunBoardPlan.FromJson(text);
            device = string.IsNullOrEmpty(d) ? Guid.NewGuid().ToString("N") : d;
            lastName = n;
            runs = r;
            if (string.IsNullOrEmpty(d)) Write();   // a new device id is kept at once
        }

        bool Write()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, RunBoardPlan.ToJson(device, lastName, runs));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                DataDir.Flush();   // on the web the write reaches the browser's database only now (shift-audit, 21 Nov)
                return true;
            }
            catch (Exception e) { Debug.LogWarning("leaderboard: could not write " + path + ": " + e.Message); return false; }
        }

        public void Submit(RunLine line, Action<bool> done)
        {
            line.device = device;
            if (line.name != RunBoardPlan.NoName) lastName = line.name;
            runs = RunBoardPlan.Put(runs, line);
            bool ok = Write();
            Debug.Log("leaderboard: " + line.name + ", " + RunBoardPlan.Held(line) + (ok ? ", saved" : ", NOT saved"));
            done?.Invoke(ok);
        }

        public void Top(int n, Action<List<RunLine>> done)
        {
            var sorted = RunBoardPlan.Sorted(runs);
            if (sorted.Count > n) sorted.RemoveRange(n, sorted.Count - n);
            done?.Invoke(sorted);
        }
    }
}
