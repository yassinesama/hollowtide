#nullable enable
namespace Hollowtide.Core
{
    // 25 Nov (his "every number with one source of truth"): numbers of how enemies and fire behave that the rules once typed, now read from
    // the content's limits (a game's loader fills them; a missing one is its load error). Tables built by hand set the ones they use.
    public partial class Tables
    {
        /// <summary>How long a belt piece burns after a walker that sets things alight touches it, in seconds.</summary>
        [SaveAdded(29)] public float BeltBurnSeconds;
        /// <summary>How long a plain enemy's body lies where it fell, in seconds (World.Dead).</summary>
        [SaveAdded(29)] public float CorpseSeconds;
        /// <summary>How far a breaker looks for something to smash, in metres: as it walks, that sweeps a corridor this wide on each side of its path.</summary>
        [SaveAdded(29)] public float BreakerSight;
        /// <summary>How near a day roamer notices a unit, a building, a wall or a belt and goes for it, in metres.</summary>
        [SaveAdded(29)] public float RoamSight;
        /// <summary>How far one sheltering at dawn strays from where dawn found it, in metres.</summary>
        [SaveAdded(29)] public float ShelterLeash;
        /// <summary>A strolling enemy picks a new spot this often, in seconds, and walks there at RoamStrollShare of its pace.</summary>
        [SaveAdded(29)] public float RoamWanderSeconds, RoamStrollShare;
    }
}
