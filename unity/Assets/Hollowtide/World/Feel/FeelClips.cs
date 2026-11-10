using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Short clips of a moment for the sound choice pages (8 Nov, Yassine: "show the move with the sound"). In a
    // muted test run with -clips, a picture switch (-creatureshots, later others) names a moment and this writes the
    // frames around it: Before seconds ahead of it (from a small store of the last frames, so a moment nobody saw
    // coming still gets its lead in) to After seconds past, a frame every Every seconds, as
    // <folder>/clips/<name>/frame_000.png and on, plus moment.txt: the frame the moment lands on.
    // unity/tools/clips_to_webm.py then makes one muted webm per moment. Frames are read at the end of the frame,
    // once everything is drawn (WorkLayer runs EndOfFrame after WaitForEndOfFrame).
    public static class FeelClips
    {
        const float Before = 0.3f, After = 1.2f, Every = 0.1f;
        const int Kept = 4;   // 0.4 s of frames held for the lead in

        sealed class Frame { public Texture2D Tex; public float At; }
        sealed class Clip { public string Dir, Name; public float At, To, LastAt = -1f; public int Frames, MomentFrame = -1; }

        static readonly List<Frame> kept = new List<Frame>();
        static readonly List<Clip> clips = new List<Clip>();
        static float nextGrab;
        static bool? on;

        public static bool On
        {
            get
            {
                if (!on.HasValue)
                {
                    var args = System.Environment.GetCommandLineArgs();
                    on = TestRun.Muted && (System.Array.IndexOf(args, "-clips") >= 0 || System.Array.IndexOf(args, "-clipsound") >= 0);
                }
                return on.Value;
            }
        }

        // Record a clip named <name> under folder of a moment at the time at (Time.time; now or a little ahead).
        public static void Record(string folder, string name, float at, float after = After)
        {
            if (!On || folder == null) return;
            foreach (var c in clips) if (c.Name == name) return;
            var clip = new Clip { Name = name, Dir = System.IO.Path.Combine(folder, "clips", name), At = at, To = at + after };
            System.IO.Directory.CreateDirectory(clip.Dir);
            clips.Add(clip);
            Debug.Log($"clip: {name}, moment at {at:F2}");
        }

        // Every frame once it is drawn: every Every seconds a frame goes to the store and to each clip that wants it.
        public static void EndOfFrame()
        {
            if (!On || Time.time < nextGrab) return;
            nextGrab = Time.time + Every;
            var now = new Frame { Tex = ScreenCapture.CaptureScreenshotAsTexture(), At = Time.time };
            foreach (var c in clips)
            {
                foreach (var old in kept) Write(c, old);   // the lead in, the first time a clip is due
                Write(c, now);
            }
            kept.Add(now);
            while (kept.Count > Kept) { Object.Destroy(kept[0].Tex); kept.RemoveAt(0); }
            for (int i = clips.Count - 1; i >= 0; i--)
            {
                var c = clips[i];
                if (Time.time < c.To) continue;
                System.IO.File.WriteAllText(System.IO.Path.Combine(c.Dir, "moment.txt"), c.MomentFrame.ToString());
                Debug.Log($"clip done: {c.Name}, {c.Frames} frames, the moment on frame {c.MomentFrame}");
                clips.RemoveAt(i);
            }
        }

        static void Write(Clip c, Frame f)
        {
            if (f.At <= c.LastAt || f.At < c.At - Before - 0.01f) return;
            if (c.MomentFrame < 0 && f.At >= c.At - 0.05f) c.MomentFrame = c.Frames;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(c.Dir, $"frame_{c.Frames:000}.png"), f.Tex.EncodeToPNG());
            c.Frames++;
            c.LastAt = f.At;
        }

        // -clipsound <row> <folder>, any number of times: the first time that sound row plays (FeelHooks.SoundPlayed,
        // raised before the mute check), a clip of it under <folder>/clips/<row as a file name>. The run aims the camera
        // beforehand (camera=x_y_d): the clip's lead in comes from frames already taken, so a camera moved at the moment
        // would show the wrong place. <row>:N takes the Nth time it plays (BannerChanged:2 passes the banner a new
        // building gets).
        static readonly Dictionary<string, (string folder, int left)> soundClips = new Dictionary<string, (string, int)>();

        public static void ListenForSounds()
        {
            if (!On) return;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 2 < args.Length; i++)
                if (args[i] == "-clipsound")
                {
                    var row = args[i + 1]; int nth = 1, colon = row.LastIndexOf(':');
                    if (colon > 0 && int.TryParse(row.Substring(colon + 1), out var n) && n > 0) { nth = n; row = row.Substring(0, colon); }
                    soundClips[row] = (args[i + 2], nth);
                }
            if (soundClips.Count == 0) return;
            FeelHooks.SoundPlayed -= Played;
            FeelHooks.SoundPlayed += Played;
            Debug.Log("clipsound: waiting for " + string.Join(", ", soundClips.Keys));
        }

        static void Played(string row, Vector3? at)   // null for the sounds heard everywhere
        {
            if (row == null || !soundClips.TryGetValue(row, out var want)) return;
            if (want.left > 1) { soundClips[row] = (want.folder, want.left - 1); Debug.Log($"clipsound: {row} played, waiting for a later one"); return; }
            soundClips.Remove(row);
            Record(want.folder, row.ToLowerInvariant().Replace('.', '_'), Time.time);
        }

        // -clipevent <name> <folder> [seconds], any number of times: a clip named <name> the first time feel sees that
        // moment, for moments with no sound row yet (sound's pages, 10 Nov). Feel's own code says when (Event below):
        // fire_arrow, shield_burn, necro_raise, necro_death, and work.<kind> when a building of that kind makes an
        // item (a clip of the seconds given, default the usual 1.2, for a looping work sound).
        static readonly Dictionary<string, (string folder, float after)> eventClips = new Dictionary<string, (string, float)>();
        static bool eventsRead;

        public static void Event(string name, float lead = 0f)
        {
            if (!On || name == null) return;
            if (!eventsRead)
            {
                eventsRead = true;
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i + 2 < args.Length; i++)
                    if (args[i] == "-clipevent")
                    {
                        float after = After;
                        if (i + 3 < args.Length && float.TryParse(args[i + 3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s)) after = s;
                        eventClips[args[i + 1]] = (args[i + 2], after);
                    }
            }
            if (!eventClips.TryGetValue(name, out var want)) return;
            eventClips.Remove(name);
            Record(want.folder, name, Time.time + lead, want.after);
        }

        public static void Clear()
        {
            clips.Clear();
            foreach (var f in kept) Object.Destroy(f.Tex);
            kept.Clear();
        }
    }
}
