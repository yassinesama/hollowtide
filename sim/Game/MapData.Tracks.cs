#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // 20 Nov (his words: "enemies can walk a little more towards the center too instead of the shortest road so it looks a little more tower
    // defense"): the map's tracks, the dirt roads the ground paints, read once here for the rules (the walkers prefer them) and for the drawing.
    public sealed partial class MapData
    {
        /// <summary>The map's "tracks", in metres: each road's points in order and its width. The one reader of them (MapFill draws these).</summary>
        public readonly List<(Vec2[] Points, float Width)> Tracks = new List<(Vec2[] Points, float Width)>();

        /// <summary>The "tracks" rows ({"id", "points": [[x, y], ...], "width"}), at least two points each; width 2 tiles when unsaid.</summary>
        static void ReadTracks(JObject j, MapData m, float tile)
        {
            if (!(j["tracks"] is JArray tracks)) return;
            foreach (var row in tracks)
            {
                if (!(row is JObject t) || !(t["points"] is JArray pts) || pts.Count < 2) continue;
                var p = new Vec2[pts.Count];
                for (int i = 0; i < p.Length; i++) p[i] = J.V(pts[i]) * tile;
                m.Tracks.Add((p, J.F(t, "width", 2f) * tile));
            }
        }
    }
}
