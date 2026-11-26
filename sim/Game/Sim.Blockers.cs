#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 23 Nov (his: "when it can't it says why + give coordinate ... if multiple things block, they should be shown and passed"): a refused
    // placement or belt says everything in its way (Result.Blockers, BeltRoute.Blockers), not only the first; the one word Reason stays.
    public sealed partial class Sim
    {
        /// <summary>Everything in the way of this building here: its footprint's tiles (World.FootprintBlockers), and "far" or "fog" for the spot itself.</summary>
        public List<Blocker> PlacementBlockers(int kind, Vec2 pos, int rotation = 0)
        {
            var list = new List<Blocker>();
            World.FootprintBlockers(kind, pos, list, rotation);
            if (!InBuildCircle(pos)) list.Add(new Blocker { Kind = "far", At = pos });
            if (World.Options.PlaceOnlyInRevealed && !World.Fog.IsRevealed(pos)) list.Add(new Blocker { Kind = "fog", At = pos });
            return list;
        }

        /// <summary>Everything in the way of a belt along these points (each leg's straight line, World.LineBlockers), its two end buildings excepted; "far" for a point outside the build circle.</summary>
        public List<Blocker> BeltBlockers(IReadOnlyList<Vec2> points, bool water, int fromId = 0, int toId = 0)
        {
            var list = new List<Blocker>();
            for (int i = 0; i + 1 < points.Count; i++) World.LineBlockers(points[i], points[i + 1], water, fromId, toId, list);
            foreach (var p in points) if (!InBuildCircle(p)) { list.Add(new Blocker { Kind = "far", At = p }); break; }
            return list;
        }

        /// <summary>A refused belt route between two buildings: what stands on the straight line from one to the other.</summary>
        List<Blocker> RouteBlockers(int fromId, int toId)
        {
            var list = new List<Blocker>();
            if (World.Buildings.TryResolve(fromId, out int a) && World.Buildings.TryResolve(toId, out int b))
                World.LineBlockers(World.Buildings.items[a].Pos, World.Buildings.items[b].Pos, false, fromId, toId, list);
            return list;
        }
    }
}
