using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // The small reading helpers every content reader uses: lengths in tiles, and class J for fields with defaults.
    public sealed partial class GameContent
    {
        /// <summary>How long a tile is in world units (metres): the one place that says it. Every length in content is a count of tiles. One metre since the grid was halved (DESIGN.md, 7 Nov night).</summary>
        public const float TileSize = 1f;

        /// <summary>World units per content length: TileSize once the content file says "lengthsIn": "tiles", 1 for one still in world units.</summary>
        [ThreadStatic] static float lengthScale;
        static float LengthScale => lengthScale > 0 ? lengthScale : 1f;

        /// <summary>A length or a speed from content, in world units. The default is already in world units.</summary>

        static float Len(JObject o, string key, float worldDefault) => o[key] != null ? (float)o[key] * LengthScale : worldDefault;
    }

    /// <summary>Small readers that turn missing JSON fields into defaults.</summary>
    static class J
    {
        public static float F(JObject o, string k, float def) => o[k] == null || o[k].Type == JTokenType.Null ? def : (float)o[k];
        public static int I(JObject o, string k, int def) => o[k] == null || o[k].Type == JTokenType.Null ? def : (int)o[k];
        public static bool B(JObject o, string k, bool def) => o[k] == null || o[k].Type == JTokenType.Null ? def : (bool)o[k];
        public static string S(JObject o, string k) => o[k] == null || o[k].Type == JTokenType.Null ? null : (string)o[k];
        public static Vec2 V(JToken t)
        {
            if (t is JArray a && a.Count >= 2) return new Vec2((float)a[0], (float)a[1]);
            if (t is JObject o) return new Vec2(F(o, "x", 0), F(o, "y", 0));
            return Vec2.Zero;
        }
        public static Dictionary<string, int> ItemMap(JToken t)
        {
            var d = new Dictionary<string, int>();
            if (t is JObject o) foreach (var p in o.Properties()) d[p.Name] = (int)p.Value;
            return d;
        }
    }
}
