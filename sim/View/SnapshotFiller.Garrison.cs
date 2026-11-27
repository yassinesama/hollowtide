#nullable enable
using System.Collections.Generic;
using Hollowtide.Bridge;

namespace Hollowtide.View
{
    /// <summary>27 Nov, FTT-331: the garrison's part of the picture (RenderSnapshot.Garrison.cs), from World.Garrison.Picture.cs. Read only.</summary>
    public sealed partial class SnapshotFiller
    {
        HashSet<int>? doorOpen, bellRinging;

        /// <summary>After FillBuildings and FillMovers: per building its garrison entries, door and bell; per unit slot its barracks.</summary>
        void FillGarrison(RenderSnapshot s)
        {
            var w = sim.World;
            w.GarrisonDoors(doorOpen ??= new HashSet<int>(), bellRinging ??= new HashSet<int>());
            for (int bc = 0; bc < s.BuildingCount; bc++)
            {
                int id = s.BuildingId[bc], at = bc * RenderSnapshot.MaxGarrison;
                var k = sim.Content.Tables.Buildings[s.BuildingKind[bc]];
                int n = k.Garrison && !s.BuildingWrecked[bc] ? System.Math.Min(k.Recipes.Length, RenderSnapshot.MaxGarrison) : 0;
                for (int e = 0; e < RenderSnapshot.MaxGarrison; e++)
                {
                    s.BuildingGarrisonUnit[at + e] = e < n ? k.Recipes[e].UnitKind : -1;
                    s.BuildingGarrisonInside[at + e] = e < n ? w.GarrisonInside(id, e) : 0;
                }
                s.BuildingDoorOpen[bc] = doorOpen.Contains(id);
                s.BuildingBellRinging[bc] = bellRinging.Contains(id);
            }
            var un = sim.State.Units;
            for (int i = 0; i < s.Units.High; i++) s.UnitBarracks[i] = s.Units.Alive[i] ? w.SoldierHome(un.IdOf(i)) : 0;
        }
    }
}
