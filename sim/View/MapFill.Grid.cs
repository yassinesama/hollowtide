#nullable enable
namespace Hollowtide.View
{
    public static partial class MapFill
    {
        /// <summary>The rules' own grid for drawing: its cells, floors, ramps and, from rules 122, the height of every rock tile and its peaks.</summary>
        static void FillGrid(Hollowtide.Bridge.MapView map, Hollowtide.Game.Sim sim)
        {
            var g = sim.State.Grid;
            map.GridOriginX = g.Origin.x; map.GridOriginY = g.Origin.y; map.GridCell = g.CellSize;
            map.GridWidth = g.Width; map.GridHeight = g.Height;
            map.GridTerrain = g.Terrain.ToArray();
            map.GridLevel = (byte[])g.level.Clone();
            map.GridRamp = (bool[])g.ramp.Clone();
            map.GridRampRise = (float[])g.RampRise.Clone(); map.GridRampUpX = (float[])g.RampUpX.Clone(); map.GridRampUpY = (float[])g.RampUpY.Clone();
            map.GridRampRun = Hollowtide.Core.Grid.RampRunMetres;
            map.SetRocks(sim.World.RockPeaks, i => sim.World.RockTop(i));   // rules 122: the heights the rules check arrows against
        }
    }
}
