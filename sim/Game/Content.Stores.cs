#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    public sealed partial class GameContent
    {
        /// <summary>
        /// 24 Nov (the web replay parted at tick 10989: the browser's smaller store refused belt items the Mac kept): the one reader of the store
        /// sizes, for the rules (ReadLimits) and the picture (Caps.FromLimits) alike. They are rules, the same on every platform: read from the
        /// top level of limits.json (the older layout: the desktop block), never from a platform's block, which gives only its drawing pace.
        /// A size not written keeps the one lim holds.
        /// </summary>
        public static void StoreSizes(JObject limits, Limits lim)
        {
            var dk = limits["desktop"] as JObject;
            int Store(string key, int d) => J.I(limits, key, dk != null ? J.I(dk, key, d) : d);
            lim.MaxEnemies = Store("maxEnemies", lim.MaxEnemies); lim.MaxProjectiles = Store("maxProjectiles", lim.MaxProjectiles);
            lim.MaxBeltItems = Store("maxBeltItems", lim.MaxBeltItems); lim.MaxUnits = Store("maxUnits", lim.MaxUnits);
        }
    }
}
