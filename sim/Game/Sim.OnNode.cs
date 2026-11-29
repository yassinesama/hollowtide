#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 27 Nov, FTT-371: a gatherer that stands on its node (World.OnNode.cs) is offered on its nodes. A guided step's gold spots (SpotsFor)
    /// try each free node of a kind it works within 40 m of the fire, as the ring search tries its points; a ring point rarely lands on one.
    /// </summary>
    public sealed partial class Sim
    {
        void NodeSpots(string kind, int k, float size, Vec2 fire, List<(Vec2 at, float d)> cands)
        {
            var bk = Content.Tables.Buildings[k];
            if (!World.OnNodeNow(bk) || World.BesideNow(bk)) return;   // rules 156: beside its nodes, the ring search finds its spots as before
            var nodes = World.Nodes;
            for (int s = 0; s < nodes.High; s++)
            {
                if (!nodes.IsAlive(s)) continue;
                ref readonly Node n = ref nodes.items[s];
                if (n.Kind < 0 || !bk.Works(n.Kind) || n.OccupiedBy != 0 || n.Remaining < 1f || Vec2.Dist(n.Pos, fire) > 40f) continue;
                var at = SnapBuilding(n.Pos, size);
                var c = Check(new PlaceBuilding(kind, at, 0));
                if (!c.Ok || c.Warning != null || OnRoad(at, size * 0.5f + 2f)) continue;
                cands.Add((at, Vec2.Dist(at, fire)));
            }
        }
    }
}
