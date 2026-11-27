using System;
using System.Globalization;

namespace Hollowtide.UI
{
    // Which build is this (13 Nov, Yassine played an old build for an hour without knowing): a clear line in the start
    // menu and a small stamp in the top strip, from the build time, its kind and the sim commit world stamps in run logs.
    // No Unity here, so make ui-check counts it.
    public static class VersionPlan
    {
        static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        // "2026-11-13T23:09" (or with seconds) to "13 Nov 23:09"; null when it cannot be read.
        public static string When(string buildTime)
        {
            if (string.IsNullOrEmpty(buildTime)) return null;
            if (!DateTime.TryParse(buildTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return null;
            return t.Day + " " + Months[t.Month - 1] + " " + t.Hour.ToString("00") + ":" + t.Minute.ToString("00");
        }

        // The start menu's line: "Build 13 Nov 23:09 · quick".
        public static string Menu(string buildTime, string kind)
        {
            if (buildTime == "editor") return "Build: Unity editor";   // world's value when run from the editor
            string when = When(buildTime);
            if (when == null) return "Build unknown";
            return "Build " + when + (string.IsNullOrEmpty(kind) ? "" : " · " + kind);
        }

        // Small under it: "sim e26fa93 · content 4b1c2d0", empty when neither is known.
        public static string Sim(string simCommit, string contentCommit = null, bool live = false)
        {
            string s = string.IsNullOrEmpty(simCommit) ? "" : "sim " + simCommit;
            if (!string.IsNullOrEmpty(contentCommit)) s += (s.Length > 0 ? " · " : "") + (live ? "live numbers " : "content ") + contentCommit;
            return s;
        }

        // The top strip's corner: "13 Nov 23:09 quick".
        public static string Strip(string buildTime, string kind)
        {
            if (buildTime == "editor") return "editor";
            string when = When(buildTime);
            if (when == null) return "build unknown";
            return when + (string.IsNullOrEmpty(kind) ? "" : " " + kind);
        }
    }
}
