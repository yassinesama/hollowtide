using System;
using System.IO;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // -datadir <folder> (14 Nov evening, side by side test copies): every file a copy of the game writes for itself goes under that folder
    // instead of the shared places, so copies started together never write the same save, replay, record or run log. Without it: the usual
    // places (Application Support for saves and replays, ~/Library/Logs/hollowtide for run logs). The errors inbox stays shared on purpose:
    // one place to read every error from (each line says who wrote it).
    public static class DataDir
    {
        public static readonly string Arg = Find();
        static string Find()
        {
            var a = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(a, "-datadir");
            if (at < 0 || at + 1 >= a.Length) return null;
            try { Directory.CreateDirectory(a[at + 1]); return a[at + 1]; } catch (Exception) { return null; }
        }
        // Saves, replays, records, films. On the web the browser's database (IndexedDB), kept by itself on each write
        // (MainScene.KeepWebFiles); the web's films are downloaded instead (ReplayStore.Ready).
        public static string Data => Arg ?? Application.persistentDataPath;
        // Run logs and their side files (refused, errors, perf, snapshots). Mac only: on the web RunLog.Start, the snapshots and
        // ErrorInbox are off, so nothing is written here.
        // After a write that must outlive the page (the save): on the web the files are pushed into the browser's database now
        // (DataDir.jslib); elsewhere the file is already on disk and this does nothing.
        public static void Flush()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            HollowtideDataFlush();
#endif
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void HollowtideDataFlush();
#endif

        public static string Runs => Arg != null ? Path.Combine(Arg, "runs") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library", "Logs", "hollowtide", "runs");
    }
}
