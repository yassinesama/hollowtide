#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// The stun, one way in for every source (a tower's shot, a trap's stop). Rules 134: a great enemy is never held. Rules 136 (card
    /// shock-snapshot, for the buzz and the electrified look): a stun of lightning damage also shocks, the Shocked bit beside Stunned while
    /// it runs, and the ammo item that stunned is kept (ShockItem) for the picture. A stun of any other kind never shocks.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Enemy id to the ammo item of the lightning stun on it now; gone when the stun wears off.</summary>
        [SaveAdded(38)] internal Dictionary<int, int>? shockOf;

        /// <summary>Stuns this enemy for these seconds (the longest stun wins); by: the shot that stunned it, null for a trap.</summary>
        void Stun(int s, float seconds, ShotKind? by)
        {
            if (Rules >= RulesLightning && Tables.Enemies[Enemies.kind[s]].Great) return;
            if (Rules >= RulesShock && by != null && by.DamageKind == DamageKind.Lightning && seconds >= Enemies.stunLeft[s])
                (shockOf ??= new Dictionary<int, int>())[Enemies.IdOf(s)] = by.Item;
            Enemies.stunLeft[s] = Math.Max(Enemies.stunLeft[s], seconds);
        }

        /// <summary>The Shocked bit for this enemy's turn (after its stun timer moved): set while a lightning stun runs; forgets it when the stun is over.</summary>
        byte ShockBit(int s)
        {
            if (shockOf == null || shockOf.Count == 0) return 0;
            int id = Enemies.IdOf(s);
            if (!shockOf.ContainsKey(id)) return 0;
            if (Enemies.stunLeft[s] > 0f) return (byte)Effects.Shocked;
            shockOf.Remove(id);
            return 0;
        }

        /// <summary>The ammo item (index in Tables.Items) of the lightning stun on this enemy now, -1 when it is not shocked.</summary>
        public int ShockItem(int enemyId) => shockOf != null && shockOf.TryGetValue(enemyId, out int item) ? item : -1;
    }
}
