#nullable enable
using System;
using System.IO;
using System.Text.RegularExpressions;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 27 Nov, FTT-355 (shift-audit's web check of 0cdc1964): the game's fetch of the live rows file (unity/.../Bridge/ContentSource.Live.cs)
    /// must send no request header of its own. In a browser any custom header makes it ask the site first (a CORS pre-check, OPTIONS);
    /// Cloudflare Pages answers that with 405, so the browser refuses the fetch and the web game never gets live numbers. The Mac never shows
    /// it, so this reads the code itself.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] LiveFetchTests =
        {
            ("live rows fetch sends no header", _ =>
            {
                // HT_LIVE_FETCH_FILE: another copy of the file to judge (the red run reads the old one, from git)
                string file = Environment.GetEnvironmentVariable("HT_LIVE_FETCH_FILE") is { Length: > 0 } other ? other
                    : Path.Combine(Path.GetDirectoryName(FindContentDir())!, "unity", "Assets", "Hollowtide", "Bridge", "ContentSource.Live.cs");
                if (!File.Exists(file) && !Directory.Exists(Path.Combine(Path.GetDirectoryName(FindContentDir())!, "unity")))
                {
                    Console.WriteLine("     no unity folder in this tree (the commit gate's copy holds only the rules and tools): nothing to judge");
                    return null;
                }
                if (!File.Exists(file)) return "not found: " + file;
                string code = Regex.Replace(File.ReadAllText(file), @"//[^\n]*", "");   // comments may name it
                if (!code.Contains("UnityWebRequest.Get(url)")) return "the fetch is no longer UnityWebRequest.Get(url): look at this test again";
                if (Regex.IsMatch(code, @"SetRequestHeader\s*\(")) return "the live rows fetch sets a request header: browsers send a CORS pre-check first and Cloudflare Pages refuses it";
                if (!Regex.IsMatch(code, @"string url = from \+ [^;]*""t="" \+ System\.DateTimeOffset\.UtcNow\.ToUnixTimeSeconds\(\)")) return "the fetch address no longer carries the ?t=<unix seconds> stamp (a fresh copy without a header)";
                return null;
            }),
        };
    }
}
