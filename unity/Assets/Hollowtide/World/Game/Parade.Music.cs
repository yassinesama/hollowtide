using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "music" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_music = Scene("music", "maps/test-flat-arena", "-", "-", "-", p => p.MusicScene());

        // Day music in turns (13 Nov, Yassine: more day music of the same kind): the day music row plays one of its tracks; when
        // that track ends a different one starts. The end is forced (SoundPlayer.EndTrack) so the check does not wait minutes.
        IEnumerator MusicScene()
        {
            var sounds = WorldGame.Sounds;
            if (sounds == null) { Check("music", false, "no sound player"); yield break; }
            string row = null, first = null; int played = 0, tracks = 0;
            yield return WaitFor(() => (row = sounds.MusicNow(out first, out played, out tracks)) != null, 20f);
            if (row == null) { Check("music plays", false, "no music row playing within 20 s of the day"); yield break; }
            Check("music plays", true, $"{row} plays {first}, {tracks} tracks in the row");
            if (tracks < 2) { Check("second track", false, $"{row} has {tracks} clip; the row needs a list of clips"); yield break; }
            int before = played;
            sounds.EndTrack();
            string next = null;
            yield return WaitFor(() => sounds.MusicNow(out next, out played, out _) != null && played > before, 3f);
            Check("second track", played > before && next != null && next != first, $"after {first} ended: {next ?? "nothing"} (track {played})");
        }
    }
}
