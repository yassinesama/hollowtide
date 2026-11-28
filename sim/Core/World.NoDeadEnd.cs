#nullable enable

namespace Hollowtide.Core
{
    // 28 Nov, rules 154, FTT-423 (the guided stone game: a refiner lets what it cannot take ride through, rules World.RulesRefinerPass, so its
    // exit belt carries mixed things; a plain junction on it sent the passed stone down the branch to a tower, which never takes stone, and the
    // branch stood full of stone for good). The lead's rule A of 28 Nov: a plain junction never sends a thing down a way whose line ends at a
    // building that never takes that kind, while another of its ways can take it. With no such other way it gives as before. Gates, filters
    // and switches keep their own rule.
    public sealed partial class World
    {
        /// <summary>From rules 154, for a plain junction: does this way lead only to a building that never takes the item.</summary>
        bool DeadEndFor(OutWay way, int item)
        {
            int slot;
            if (way.Kind == OutWayKind.Fork) return false;
            if (way.Kind == OutWayKind.BeltStart)
            {
                int p = way.Slot, hops = 0;
                while (BeltPieces.IsAlive(p) && BeltPieces.items[p].NextType == BeltNext.Piece && hops++ < 4096) p = BeltPieces.items[p].NextSlot;
                if (!BeltPieces.IsAlive(p) || BeltPieces.items[p].NextType != BeltNext.Building) return false;   // an open end or a fork
                slot = BeltPieces.items[p].NextSlot;
            }
            else slot = way.Slot;
            if (!Buildings.IsAlive(slot) || IsJunction(slot)) return false;
            ref readonly Building b = ref Buildings.items[slot];
            var k = Tables.Buildings[b.Kind];
            if (KindTakes(k, item)) return false;
            return !(k.Role == BuildingRole.Refiner && !k.Garrison && b.OutWayCount > 0 && !Hooks.NothingTakes(this, item));   // a refiner lets it ride through
        }

        /// <summary>From rules 154: this plain junction keeps the item off its dead ends, because another of its ways can take it.</summary>
        bool AvoidsDeadEnds(ref Building m, int item)
        {
            if (Rules < RulesRefinerPass || !PlainJunction(m)) return false;
            bool dead = false, live = false;
            for (int w = 0; w < m.OutWayCount; w++) if (DeadEndFor(m.OutWays[w], item)) dead = true; else live = true;
            return dead && live;
        }
    }
}
