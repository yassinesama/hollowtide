using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class State
    {
        public StructStore<Wall> Walls => sim.World.Walls;

        /// <summary>
        /// 12 Nov, for the newcomer bot: the building and wall kinds the core's level lets him place now, by name (the Hearthfire left out).
        /// PlaceBuilding and PlaceWall refuse the others with locked_at_N. A new list each call.
        /// </summary>
        /// <summary>
        /// 12 Nov (world guessed it from the name): a wall or gate kind's material, from what mends it: "wood" (palisade, gate), "plank" or
        /// "stone" (mended with blocks). Null for an unknown kind. A building's own is Building.Material (0 as built, 1 reinforced in stone).
        /// </summary>
        public string WallMaterial(string kind)
        {
            int k = t.FindWall(kind);
            if (k < 0 || t.Walls[k].RepairItem < 0) return null;
            string item = t.Items[t.Walls[k].RepairItem];
            return item == "block" || item == "stone" ? "stone" : item;
        }
    }
}
