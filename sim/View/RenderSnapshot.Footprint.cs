#nullable enable
namespace Hollowtide.Bridge
{
    public sealed partial class RenderSnapshot
    {
        /// <summary>
        /// 26 Nov (refiner-footprint-2x1): the tiles each building covers, counted along world x (BuildingTilesX) and along world y (BuildingTilesY),
        /// after its turn (World.FootSpan). Its cells are the BuildingTilesX by BuildingTilesY tiles centred on BuildingX, BuildingY: a 2 by 1 sawmill
        /// turned with its long side east to west says 2 and 1. A square says its size twice. Read these, not BuildingHalf, for where a building stands.
        /// </summary>
        public int[] BuildingTilesX = new int[0], BuildingTilesY = new int[0];
    }
}
