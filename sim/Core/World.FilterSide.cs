#nullable enable

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-378 (his live bug, a copper filter fed from opposite its yellow arrow threw stone out of the arrow side: "It's not priority,
    /// though: filtered items go there"): a filter's arrow side takes only its picked item. Fed from the side opposite the arrow, straight on
    /// is the arrow side itself; from rules 145 it is not counted as straight on, so anything else waits at the filter (World.ForkChain.cs, OpenWay).
    /// </summary>
    public sealed partial class World
    {
        public const int RulesFilterSideOnly = 145;
    }
}
