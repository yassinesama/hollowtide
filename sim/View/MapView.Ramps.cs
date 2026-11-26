#nullable enable
namespace Hollowtide.Bridge
{
    // 20 Nov: each ramp's own run and the plateau a ramp cell climbs to, for HeightAt and for the scenes that check the ground.
    public sealed partial class MapView
    {
        /// <summary>26 Nov: the steepest a slope leans, metres up per metre along (the rules' Grid.SteepestGrade): steeper ground is a cliff face.</summary>
        public const float SteepestGrade = Hollowtide.Core.Grid.SteepestGrade;

        /// <summary>20 Nov: the length of a plateau's slopes, foot to top, in metres (its map's "slope"), else GridRampRun. HeightAt reads it.</summary>
        public float PlateauRun(int plateau) => plateau >= 0 && plateau < plateauRun.Length && plateauRun[plateau] > 0f ? plateauRun[plateau] : GridRampRun;

        /// <summary>20 Nov: the plateau a ramp cell's slope climbs to, -1 for a cell that is no ramp on the low ground (or off the grid).</summary>
        public int RampPlateauAt(int cell)
        {
            if (GridCell <= 0f || GridLevel.Length != GridWidth * GridHeight || cell < 0 || cell >= GridLevel.Length) return -1;
            if (rampPlateau == null) FindRampPlateaus();
            return rampPlateau![cell];   // FindRampPlateaus has just made it
        }
    }
}
