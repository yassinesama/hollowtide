#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 27 Nov, FTT-346 (a fishing hero stood in the middle of the pond): a node kind whose row says "workFromEdge" is worked from the bank.
    /// Sent to it, the hero walks to the walkable tile just outside its circle nearest to him, stops there and turns to its middle; he works
    /// it only from there, never from inside it. Other nodes keep their reach (HeroGathers).
    /// </summary>
    public sealed partial class Sim
    {
        bool FromBank(int nodeKind) => nodeKind >= 0 && Content.NodeWorkFromEdge.Contains(Content.Tables.NodeKinds[nodeKind]);

        /// <summary>A walker stops this close to where he was sent (World.Units step), so a bank spot is this far clear of the water.</summary>
        const float StopShort = 0.25f;

        /// <summary>The middle of the walkable tile nearest the hero in the first ring of tiles outside the circle; the plain approach when there is none.</summary>
        Vec2 BankSpot(Vec2 centre, float radius)
        {
            var g = World.Grid;
            float near = radius + StopShort, far = near + g.CellSize;
            int best = -1;
            float bestD = float.MaxValue;
            for (int y = g.CellY(centre.y - far); y <= g.CellY(centre.y + far); y++)
                for (int x = g.CellX(centre.x - far); x <= g.CellX(centre.x + far); x++)
                {
                    int c = y * g.Width + x;
                    float d = Vec2.Dist(g.CellCentre(c), centre), h = Vec2.DistSq(g.CellCentre(c), heroPos);
                    if (d < near || d >= far || g.Solid(c, World.LakesFrozen) || h >= bestD) continue;
                    best = c; bestD = h;
                }
            return best < 0 ? Approach(centre, radius) : g.CellCentre(best);
        }

        /// <summary>On the bank spot he was sent to: he stops and turns to the node's middle.</summary>
        bool AtBank(Vec2 centre)
        {
            if (Vec2.Dist(heroPos, taskPos) > StopShort) return false;
            StopWalking();
            if (HeroSlot(out int s)) { World.Units.facing[s] = (centre - heroPos).AngleDegrees; heroFacing = World.Units.facing[s]; }
            return true;
        }
    }
}
