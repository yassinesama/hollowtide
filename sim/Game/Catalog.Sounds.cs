using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// 19 Nov (target B5b): the typed reader of content/sounds.json, the one place that parses it (the rules read nothing of it; the sound
    /// player asks this). A number the file does not write is null here: the player owns the fallbacks, as before.
    /// </summary>
    public sealed class SoundTable
    {
        /// <summary>The "defaults" block: null for a number it does not write.</summary>
        public float? Volume, PitchJitter, StepEveryTiles;
        public int? MaxAtOnce;
        /// <summary>"events" (one shot sounds, keyed by event name), "loops" and "random", each in file order.</summary>
        public readonly List<SoundRow> Events = new List<SoundRow>(), Loops = new List<SoundRow>(), Random = new List<SoundRow>();

        public static SoundTable From(string text)
        {
            var j = JObject.Parse(text);
            var t = new SoundTable();
            if (j["defaults"] is JObject d) { t.Volume = (float?)d["volume"]; t.PitchJitter = (float?)d["pitchJitter"]; t.MaxAtOnce = (int?)d["maxAtOnce"]; t.StepEveryTiles = (float?)d["stepEveryTiles"]; }
            Rows(j["events"], t.Events); Rows(j["loops"], t.Loops); Rows(j["random"], t.Random);
            return t;
        }

        static void Rows(JToken section, List<SoundRow> into)
        {
            if (!(section is JObject rows)) return;
            foreach (var p in rows.Properties())
                if (p.Value is JObject o) into.Add(SoundRow.Of(p.Name, o));
        }
    }

    /// <summary>One row of sounds.json. Every number is null when the row does not write it.</summary>
    public sealed class SoundRow
    {
        public string Key;
        /// <summary>"clip": one file name or a list of them.</summary>
        public readonly List<string> Clips = new List<string>();
        public float? Volume, PitchJitter, Pitch, DelaySeconds, DuckMusic, VolumeJitter, CooldownSeconds, FadeSeconds;
        public int? MaxAtOnce;
        public string Season, Near;
        /// <summary>"playIn": the phases it plays in; null when not written.</summary>
        public List<string> PlayIn;
        /// <summary>"everySeconds": [least, most]; null when not written.</summary>
        public float? EveryMin, EveryMax;

        internal static SoundRow Of(string key, JObject o)
        {
            var r = new SoundRow
            {
                Key = key, Volume = (float?)o["volume"], PitchJitter = (float?)o["pitchJitter"], Pitch = (float?)o["pitch"],
                DelaySeconds = (float?)o["delaySeconds"] ?? (float?)o["delay"], DuckMusic = (float?)o["duckMusic"], VolumeJitter = (float?)o["volumeJitter"],
                CooldownSeconds = (float?)o["cooldownSeconds"], FadeSeconds = (float?)o["fadeSeconds"], MaxAtOnce = (int?)o["maxAtOnce"],
                Season = (string)o["season"], Near = (string)o["near"],
            };
            if (o["clip"] is JArray clips) foreach (var x in clips) r.Clips.Add((string)x);
            else if (o["clip"] != null) r.Clips.Add((string)o["clip"]);
            if (o["playIn"] is JArray playIn) { r.PlayIn = new List<string>(); foreach (var s in playIn) r.PlayIn.Add((string)s); }
            if (o["everySeconds"] is JArray every) { r.EveryMin = (float)every[0]; r.EveryMax = (float)every[1]; }
            return r;
        }
    }
}
