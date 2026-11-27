#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-331 (for the drawing of his barracks: counted on the wall while inside, then out, running to a fight, home again). Read only:
    /// what the picture needs to tell a garrison soldier from any other unit, and when a barracks' door stands open or its bell rings.
    /// Nothing here changes the game.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The garrison barracks this unit belongs to (its id, also when that barracks is gone), 0 for any other unit.</summary>
        public int SoldierHome(int unitId) => soldierOf != null && soldierOf.TryGetValue(unitId, out int home) ? Math.Abs(home) : 0;

        /// <summary>
        /// One pass over the soldiers. A door is open while one of its soldiers stands within DoorMetres of it on its way through: it walks to
        /// the door (going in), or it has just come out and not yet left for its stroll. A bell rings while the game calls GarrisonFight and one
        /// of its soldiers is on a monster. Both sets hold barracks ids; they are cleared first.
        /// </summary>
        public void GarrisonDoors(HashSet<int> doorOpen, HashSet<int> bellRinging)
        {
            doorOpen.Clear(); bellRinging.Clear();
            if (soldierOf == null || soldierOf.Count == 0) return;
            var u = Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s) || u.hp[s] <= 0 || !soldierOf.TryGetValue(u.IdOf(s), out int home) || home <= 0) continue;
                int bs = StandingBarracks(home);
                if (bs < 0) continue;
                var door = Buildings.items[bs].Rally;
                if (GarrisonCall == GarrisonFight && u.focus[s] != 0) bellRinging.Add(home);
                if (u.focus[s] == 0 && u.orderX[s] == door.x && u.orderY[s] == door.y && Vec2.Dist(new Vec2(u.x[s], u.y[s]), door) <= DoorMetres) doorOpen.Add(home);
            }
        }
    }
}
