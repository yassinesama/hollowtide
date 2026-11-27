#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// FTT-365 (his word, 27 Nov: "There shouldn't be any fog anymore"): the fog is retired, the player sees the whole map. These two answers
    /// stay only while the newcomer bot (UI/Newcomer~) and the headless CodexBot still ask them; both are always yes. Delete this file when
    /// those lines are gone.
    /// </summary>
    public sealed partial class State
    {
        /// <summary>Always true: every node is shown.</summary>
        public bool NodeKnown(in Node n) => true;

        /// <summary>Always true: everything moving is shown.</summary>
        public bool InSight(Vec2 p) => true;
    }
}
