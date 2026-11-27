using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // Which build this is, for the player (13 Nov night, Yassine played the 18:51 build for an hour thinking it was the new one).
    // Stamped at build time (MainScene.Build writes World/Resources/World/BuildStamp.txt: "yyyy-MM-ddTHH:mm|quick" or "|full"):
    // - ui shows Text (or its parts) in the menu and in game;
    // - one log line as early as the game can write ("build: ...": Unity's own header lines come before it);
    // - the window's title while windowed ("Hollowtide  13 Nov 23:45 quick, sim e26fa93"), set through macOS itself.
    public static class BuildStamp
    {
        public static string BuiltAt { get; private set; } = "editor";   // local time of the build, ISO "yyyy-MM-ddTHH:mm"
        public static string Kind { get; private set; } = ReplayStore.ExactBuild ? "full" : "quick";   // quick: Mono (make quick), full: IL2CPP (make mac)
        public static string Sim => Hollowtide.Game.SimBuild.Commit;
        // FTT-355: the numbers the game in progress runs on (the live file's commit when live rows are in use; ContentSource.Live.cs)
        public static string Content => ContentSource.InUseCommit;
        // One line for the screen: "13 Nov 23:45, quick build, sim e26fa93, content 7c6b673" (or "live numbers 7c6b673" on live rows).
        public static string Text => $"{Short(BuiltAt)}, {Kind} build, sim {Sim}, {(ContentSource.LiveStamp != null ? "live numbers" : "content")} {Content}";

        static string Short(string at) => DateTime.TryParse(at, out var t) ? t.ToString("d MMM HH:mm") : at;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void Read()
        {
            var asset = Resources.Load<TextAsset>("World/BuildStamp");
            if (asset != null)
            {
                var parts = asset.text.Trim().Split('|');
                if (parts.Length > 0 && parts[0].Length > 0) BuiltAt = parts[0];
                if (parts.Length > 1 && parts[1].Length > 0) Kind = parts[1];
            }
            Debug.Log("build: " + Text);
        }

        // The title while windowed (fullscreen shows none). Called by FrameCap when the mode changes.
        public static void Title(bool windowed)
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            try
            {
                IntPtr app = objc_msgSend(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                IntPtr win = objc_msgSend(app, sel_registerName("mainWindow"));
                if (win == IntPtr.Zero) return;
                string name = Hollowtide.UI.ContentData.GameTitle; string title = windowed ? $"{name}   {Short(BuiltAt)} {Kind}, sim {Sim}" : name;
                IntPtr str = objc_msgSend_str(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), title);
                objc_msgSend_ptr(win, sel_registerName("setTitle:"), str);
            }
            catch (Exception e) { Debug.LogWarning("build: title not set: " + e.Message); }
#endif
        }

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        const string ObjC = "/usr/lib/libobjc.A.dylib";
        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr objc_msgSend_ptr(IntPtr receiver, IntPtr selector, IntPtr arg);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr objc_msgSend_str(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string arg);
#endif
    }
}
