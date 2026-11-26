#nullable enable
namespace Hollowtide.Core
{
    /// <summary>26 Nov, rules 136 (card shock-snapshot): what a tower's shot knows of the ammo it is.</summary>
    public partial class ShotKind
    {
        /// <summary>The item this feed fires (index in Tables.Items), -1 for a shot that is no tower's feed. Set from content at every start.</summary>
        [NotSaved] public int Item = -1;
    }
}
