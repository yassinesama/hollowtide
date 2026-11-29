#nullable enable

namespace Hollowtide.Core
{
    public sealed partial class World
    {
        /// <summary>
        /// 29 Nov, rules 158 (FTT-499): a router's lead item leaves with what it had left of its step (StepMerges passes it as the start on the
        /// out belt). The belt steps every item once more later in the same tick, so a carried item moved its leftover plus a whole step, up to
        /// twice the belt speed in one tick, and the picture showed a hop at every junction and overflow. The start is placed one step back so the
        /// belt's own step brings it to exactly its leftover. 0 for any other hand-over, before 158, and for a tile that does not step (burning).
        /// </summary>
        float CarriedStep(int pieceSlot, bool carried)
        {
            if (!carried || Rules < RulesHandoverWait) return 0f;
            ref readonly BeltPiece p = ref BeltPieces.items[pieceSlot];
            return p.BurnLeft > 0f ? 0f : p.Speed * BeltSpeedScale * SimTime.Dt;
        }

        /// <summary>
        /// The room a carried item asks of the out belt's last item: the belt moves that one a step before the new one is stepped, so what is
        /// needed now is the spacing less that step plus the leftover the carried item will stand ahead of the edge. Without it a router passed
        /// less than the belt does (the old double step hid the shortfall by packing items closer than the spacing).
        /// </summary>
        float CarriedSpacing(int pieceSlot, bool carried, float leftOver, float spacing)
        {
            float step = CarriedStep(pieceSlot, carried);
            return step > 0f ? spacing - step + leftOver : spacing;
        }
    }
}
