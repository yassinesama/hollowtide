using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "snow" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_snow = Scene("snow", "maps/test-flat-arena", "small", "front", "-", p => p.SnowScene());

        // Winter snow patches (13 Nov, Yassine: "all the buildings and unit with some snow residuals on them to show it's winter",
        // after the flat caps hid what each building was). A sawmill, an arrow tower, a palisade and an archer, a knight and a
        // pyromancer, pictured in summer and then in winter from the same camera (snow-summer.png, snow-winter.png beside the
        // log). Each thing's box on the picture is compared: in winter some of it must change (snow shows: over 2 %) and most of
        // it must not (still recognisable: under 40 % changed). Graphics on, parade.sh opens it in a small window behind the others.
        IEnumerator SnowScene()
        {
            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("snow", false, "no camera rig"); yield break; }
            Send(new DebugSetSeason { season = "summer" }, "summer");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = item, count = 400 }, "give");
            var things = new List<(string name, Vector2 at, float half)>
            {
                ("sawmill", new Vector2(-6f, 4f), 3f), ("arrow tower", new Vector2(4f, 4f), 2.5f), ("palisade", new Vector2(0f, -2f), 3f),
                ("archer", new Vector2(-4f, -6f), 1.2f), ("knight", new Vector2(0f, -6f), 1.2f), ("pyromancer", new Vector2(4f, -6f), 1.2f),
            };
            Send(new PlaceBuilding { kind = "sawmill", pos = things[0].at }, "sawmill");
            Send(new PlaceBuilding { kind = "arrow_tower", pos = things[1].at }, "tower");
            Send(new PlaceWall { kind = "palisade", from = new Vector2(-3f, -2f), to = new Vector2(3f, -2f) }, "wall");
            Send(new DebugSpawnUnit { kind = "archer", pos = things[3].at, count = 1 }, "archer");
            Send(new DebugSpawnUnit { kind = "knight", pos = things[4].at, count = 1 }, "knight");
            Send(new DebugSpawnUnit { kind = "pyromancer", pos = things[5].at, count = 1 }, "pyromancer");
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(12f);   // built, the light eased into summer
            Send(new SetSpeed { speed = 1 }, "speed 1");
            // The sim applies commands only when it steps, so it keeps running (speed 1) for the season change; the units stand idle.
            rig.Locked = false;
            rig.Jump(WorldKit.ToWorld(0f, -1f), 26f);
            yield return null; yield return null;
            var summer = Picture(cam, "snow-summer.png");
            Send(new DebugSetSeason { season = "winter" }, "winter");
            yield return new WaitForSeconds(6f);   // the snow eases in over 4 s
            var winter = Picture(cam, "snow-winter.png");
            foreach (var (name, at, half) in things)
            {
                // The thing's box on screen: its spot and a cube of its size round it, projected.
                var w = WorldKit.ToWorld(at.x, at.y);
                Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
                for (int c = 0; c < 8; c++)
                {
                    var corner = w + new Vector3((c & 1) == 0 ? -half : half, (c & 2) == 0 ? 0f : half * 2f, (c & 4) == 0 ? -half : half);
                    var sp = cam.WorldToViewportPoint(corner);
                    lo = Vector2.Min(lo, sp); hi = Vector2.Max(hi, sp);
                }
                int x0 = Mathf.Clamp((int)(lo.x * PicW), 0, PicW - 1), x1 = Mathf.Clamp((int)(hi.x * PicW), 0, PicW - 1);
                int y0 = Mathf.Clamp((int)(lo.y * PicH), 0, PicH - 1), y1 = Mathf.Clamp((int)(hi.y * PicH), 0, PicH - 1);
                int all = 0, changed = 0;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var a = summer[y * PicW + x]; var b = winter[y * PicW + x];
                        all++;
                        if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 90) changed++;
                    }
                float share = all > 0 ? 100f * changed / all : 0f;
                Check($"snow on the {name}", all > 0 && share > 2f && share < 40f, $"{share:0.0} % of its box changed in winter ({all} px; wants some snow, still recognisable)");
            }
        }
    }
}
