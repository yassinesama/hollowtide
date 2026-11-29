#nullable enable
using System;

namespace Hollowtide.Core
{
    // 29 Nov, rules 161 (his shot at rules 156: beside the ore and coal rocks every tile said "Next to the trees or rocks, not on them" and no
    // green tile showed). A node held every tile whose centre lies within its radius, and the abbey's ores have a radius of 2.5 m (the old
    // circle a mine worked) while each is drawn as one boulder at most 2.4 m across. So a ring of tiles round an ore looked free and was held:
    // the mine could stand nowhere next to the rock it saw. From rules 161 a node holds the tiles of its body only, at most NodeBodyRadius
    // from its centre, the size the drawing gives a boulder. Its radius still says how far a gatherer reaches it.
    public sealed partial class World
    {
        public const int RulesNodeBody = 161;

        /// <summary>The largest body a node has on the ground, in metres from its centre: a boulder is drawn at most twice this across.</summary>
        public const float NodeBodyRadius = 1.2f;

        /// <summary>How far from its centre a node of this radius holds tiles under today's rules.</summary>
        float HeldRadius(float radius) => Rules >= RulesNodeBody ? Math.Min(radius, NodeBodyRadius) : radius;
    }
}
