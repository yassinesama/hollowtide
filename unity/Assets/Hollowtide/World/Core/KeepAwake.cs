using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Hollowtide.World
{
    // The screen stays on from inside the app during a scripted run (13 Nov, macos-issues' freeze root cause: a helper process
    // in the terminal's group ending at the instant shells start there locks the kernel; the tool scripts ran caffeinate beside
    // the game, and it ended the moment the game quit). A Mac window stalls with the display asleep (11 Nov), so a scripted run
    // asks macOS itself, through IOKit's power assertions, the same calls caffeinate makes:
    // - at start, "user activity": wakes a sleeping display (caffeinate -u);
    // - for the whole run, "no idle display sleep" (caffeinate -d). macOS drops it by itself when the process ends.
    // Screen.sleepTimeout is not used: on a Mac player it does nothing (it is for phones). The player's own game needs neither:
    // he is at the keyboard. Each step logs one line ("keep awake: ...").
    public static class KeepAwake
    {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        const string IOKit = "/System/Library/Frameworks/IOKit.framework/IOKit";
        const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const uint kCFStringEncodingUTF8 = 0x08000100, kIOPMAssertionLevelOn = 255, kIOPMUserActiveLocal = 0;

        [DllImport(CF)] static extern IntPtr CFStringCreateWithCString(IntPtr alloc, string s, uint encoding);
        [DllImport(CF)] static extern void CFRelease(IntPtr cf);
        [DllImport(IOKit)] static extern int IOPMAssertionCreateWithName(IntPtr type, uint level, IntPtr name, out uint id);
        [DllImport(IOKit)] static extern int IOPMAssertionDeclareUserActivity(IntPtr name, uint userType, ref uint id);
        [DllImport(IOKit)] static extern int IOPMAssertionRelease(uint id);

        static uint displayId, activityId;
        static bool held;

        public static void Hold(string why)
        {
            if (held) return;
            IntPtr name = IntPtr.Zero, type = IntPtr.Zero;
            try
            {
                name = CFStringCreateWithCString(IntPtr.Zero, "Hollowtide " + why, kCFStringEncodingUTF8);
                type = CFStringCreateWithCString(IntPtr.Zero, "PreventUserIdleDisplaySleep", kCFStringEncodingUTF8);
                int woke = IOPMAssertionDeclareUserActivity(name, kIOPMUserActiveLocal, ref activityId);
                int kept = IOPMAssertionCreateWithName(type, kIOPMAssertionLevelOn, name, out displayId);
                held = kept == 0;
                Debug.Log($"keep awake: display woken {(woke == 0 ? "ok" : "error " + woke)}, idle sleep held {(kept == 0 ? "ok" : "error " + kept)} ({why})");
            }
            catch (Exception e) { Debug.LogWarning("keep awake: not held: " + e.Message); }
            finally { if (name != IntPtr.Zero) CFRelease(name); if (type != IntPtr.Zero) CFRelease(type); }
        }

        public static void Release()
        {
            if (!held) return;
            held = false;
            try { IOPMAssertionRelease(displayId); if (activityId != 0) IOPMAssertionRelease(activityId); } catch (Exception) { }
        }
#else
        public static void Hold(string why) { }
        public static void Release() { }
#endif
    }
}
