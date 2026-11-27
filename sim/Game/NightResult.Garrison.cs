#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 27 Nov, FTT-323 (the balance proof of barracks-rows reads it): the night's life taken off monsters, overkill left out as in DamageBy, by
    /// who took it: the garrison soldiers, the towers, the hero. The rest (other units, traps, burns) is in none of the three.
    /// </summary>
    public sealed partial class NightResult
    {
        public float DamageBySoldiers, DamageByTowers, DamageByHero;
    }

    public sealed partial class Sim
    {
        /// <summary>One hit on a monster at night into the soldiers', the towers' or the hero's share.</summary>
        void ShareDamage(NightResult r, int attacker, float taken)
        {
            if (attacker != 0 && attacker == heroUnitId) r.DamageByHero += taken;
            else if (World.IsSoldier(attacker)) r.DamageBySoldiers += taken;
            else if (World.Buildings.TryResolve(attacker, out int bs) && Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role == BuildingRole.Tower) r.DamageByTowers += taken;
        }
    }
}
