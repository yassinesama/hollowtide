using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "cliffmelee" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_cliffmelee = Scene("cliffmelee", "maps/test-cliff-ramp", "-", "-", "-", p => p.CliffMelee());

        IEnumerator CliffMelee()
        {
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = item, count = 300 }, "give");
            Send(new PlaceBuilding { kind = "arrow_tower", pos = new Vector2(8f, 2f) }, "tower on top");
            yield return new WaitForSeconds(1f);
            int tower = -1; var c = Cur;
            for (int i = 0; i < c.BuildingCount; i++) if (Mathf.Abs(c.BuildingX[i] - 8f) < 2f && Mathf.Abs(c.BuildingY[i] - 2f) < 2f) tower = c.BuildingId[i];
            if (tower == 0 || tower == -1) { Check("cliff melee", false, "the tower was not placed on top"); yield break; }
            Spawn("golem", 8f, -2.5f, 1, 1f);
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(20f / 3f);
            float hp = 1f; c = Cur;
            for (int i = 0; i < c.BuildingCount; i++) if (c.BuildingId[i] == tower) hp = c.BuildingHp01[i];
            Check("cliff melee", hp >= 0.999f, $"tower on top at {hp * 100f:F0} % after 20 game seconds with a golem at the cliff foot");
        }
    }
}
