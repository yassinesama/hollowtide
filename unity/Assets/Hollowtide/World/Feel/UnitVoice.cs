using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The units' voices (shift-feel, 10 Nov; docs/DESIGN.md "Units you can command"): a short line when the
    // player selects a unit, orders it to move, orders it to attack. The UI says which (Hollowtide.UI.UiVoice.UnitVoice,
    // once per order: the first unit's kind, "hero" for the hero alone; "select", "move" or "attack"). Two clips each
    // (Art/Feel/Resources/Voices/<kind>_<line>_<n>.wav, Kokoro voices cut by shift-sound, Yassine's pick), never the same one twice
    // running, and the same kind and line not again within 2 s, so clicking fast does not chatter. Heard everywhere,
    // like the UI's own sounds. Silent in muted test runs and with sounds off; the play is still announced
    // (FeelHooks.SoundPlayed, row "UnitVoice.<kind>.<line>") so -clipsound can catch it.
    public static class UnitVoice
    {
        const float Again = 2f, Volume = 0.8f;

        static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, float> lastAt = new Dictionary<string, float>();
        static readonly Dictionary<string, AudioClip> lastClip = new Dictionary<string, AudioClip>();
        static AudioSource source;

        public static void Start(GameObject home)
        {
            clips.Clear();
            var byKey = new Dictionary<string, List<AudioClip>>();
            foreach (var c in Resources.LoadAll<AudioClip>("Voices"))
            {
                int cut = c.name.LastIndexOf('_');   // hero_select_1 -> hero_select
                if (cut <= 0) continue;
                var key = c.name.Substring(0, cut);
                if (!byKey.TryGetValue(key, out var list)) byKey[key] = list = new List<AudioClip>();
                list.Add(c);
            }
            foreach (var kv in byKey) clips[kv.Key] = kv.Value.ToArray();
            source = home.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            Hollowtide.UI.UiVoice.UnitVoice -= Say;
            Hollowtide.UI.UiVoice.UnitVoice += Say;
            // Test runs only, for the sound pages' moment clips: -sayvoice <kind> <seconds> says that kind's select line
            // at that game time and its move line 0.8 s later (inside one moment clip), as a player's click then order would. Repeatable.
            due.Clear();
            if (TestRun.Muted)
            {
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i + 2 < args.Length; i++)
                    if (args[i] == "-sayvoice" && float.TryParse(args[i + 2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var at))
                    {
                        due.Add((at, args[i + 1], "select"));
                        due.Add((at + 0.8f, args[i + 1], "move"));
                    }
            }
        }

        static readonly List<(float at, string kind, string line)> due = new List<(float, string, string)>();

        // Every frame from WorkLayer: the test run's lines that fall due.
        public static void Tick()
        {
            for (int i = due.Count - 1; i >= 0; i--)
                if (Time.time >= due[i].at) { Say(due[i].kind, due[i].line); due.RemoveAt(i); }
        }

        public static void Say(string kind, string line)
        {
            if (kind == null || line == null) return;
            var key = kind + "_" + line;
            if (!clips.TryGetValue(key, out var set) || set.Length == 0) return;
            float now = Time.unscaledTime;
            if (lastAt.TryGetValue(key, out var was) && now - was < Again) return;
            lastAt[key] = now;
            FeelHooks.Sounded("UnitVoice." + kind + "." + line, null);
            if (TestRun.Muted || !UiGameBridge.SoundsOn || source == null) return;
            int pick = Random.Range(0, set.Length);
            if (set.Length > 1 && lastClip.TryGetValue(key, out var prev) && set[pick] == prev) pick = (pick + 1) % set.Length;
            lastClip[key] = set[pick];
            source.Stop();   // one voice at a time: a new order cuts the last line short
            source.PlayOneShot(set[pick], Volume);
        }
    }
}
