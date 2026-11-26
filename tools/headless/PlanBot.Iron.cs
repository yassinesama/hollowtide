#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// Card bot-iron-blast B5 (26 Nov, his "set things properly to have arrows coming"): iron to the pile by the stone chain's own mechanism. Once the
    /// stone chain stands (or none can), by day, when the fire's level opens every maker the rows ask for iron and the pile pays the first chain: the
    /// first input's extractor, the refiner and its belt to the fire; then one extractor at a time for whichever input runs shortest (the forge's ore and
    /// coal). Iron in the pile pays the iron steps and feeds the arrow workshop's unloader. Not asked by the brain: it runs with the goods watch.
    /// </summary>
    public sealed partial class PlanBot
    {
        readonly Chain ironChain = new Chain("iron", 70);   // ore lies further out than quarries (the abbey's 43 m from the fire)
        ChainNode? IronRoot() => PlanChain(sim, T.Items.Find("iron"), 1, k => !Barred(T.Buildings[k].Name));

        void IronWatch()
        {
            var c = ironChain;
            if (St.Clock.Phase == Phase.Night || !SenseRules.RoadsKnown(sim)) return;
            // a chain begun is laid to its end, as the stone chain is
            if (c.Try != null && !c.Done && c.Try.Next > 0) { IronStep(); return; }
            if (St.Clock.Phase != Phase.Day || SecondsToNight() < 45) return;
            // the blocks first: not while the stone chain is being laid, nor before it stands where it can
            if (stone.Try != null && !stone.Done) return;
            if (!stone.First && StoneChain() != null) return;
            var root = IronRoot(); if (root == null) return;
            foreach (var n in root.All()) if (St.Hearthfire.Level < T.Buildings[n.Kind].Level) { Blocked(c.Owner, $"{Words(T.Buildings[n.Kind].Name)} opens at fire level {T.Buildings[n.Kind].Level}"); return; }
            if (ChainRoom(c, root, ChainEnd.Pile) == 0) { if (c.Why != "") Blocked(c.Owner, c.Why); return; }
            foreach (var it in c.Try!.Price)
                if (St.PileByItem[it.Key] < it.Value) { Blocked(c.Owner, $"not_enough_{T.Items[it.Key]} ({St.PileByItem[it.Key]:0} of {it.Value:0})"); return; }
            IronStep();
        }
        void IronStep()
        {
            var step = LayChain(ironChain, ironChain.Owner, IronRoot(), ChainEnd.Pile, out var why);
            if (step != LayoutStep.Laid && step != LayoutStep.Done) Blocked(ironChain.Owner, why);
        }
    }
}
