#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 29 Nov, rules 163 (his design for the abbey, the tutorial killed: "only mention that they can move the camera ... after 20 sec ...
    // collect as much wood ... then build a max of lumber jack. Then a sawmill ... then the upgrade ... step by step depending on what they
    // have, ping them the next step"). Content's advice rows with "when": "guide" form one chain in file order: a row shows (AdviseRow, once)
    // when the row before it has shown and its own "done" conditions all hold. Conditions (GameContent.GuideRow): seconds since it showed,
    // an item in stock, buildings of a kind standing, any building at an upgrade step.
    public sealed partial class Sim
    {
        /// <summary>The tick the last guide row showed, for its "doneSeconds".</summary>
        [SaveAdded(55)] int guideShownTick;

        /// <summary>Once a second from AdviceStep: shows the next guide row when the one before is done.</summary>
        void GuideStep()
        {
            if (World.Rules < World.RulesGuide || Content.AdviceGuide.Count == 0 || phase != Phase.Day) return;   // by day only: building advice, and a night tick allocates nothing (DeterminismTests)
            var rows = Content.AdviceGuide;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rowAdviceFired != null && rowAdviceFired.Contains(rows[i].Id)) continue;
                if (i > 0 && !GuideDone(rows[i - 1])) return;
                AdviseRow(rows[i].Id, Map.Hearthfire, -1);
                guideShownTick = TickCount;
                return;
            }
        }

        /// <summary>True when every condition of a shown guide row holds.</summary>
        bool GuideDone(GameContent.GuideRow r)
        {
            if (r.Seconds > 0 && TickCount - guideShownTick < r.Seconds * SimTime.TicksPerSecond) return false;
            if (r.StockItem >= 0 && World.Pile[r.StockItem] < r.StockCount) return false;
            if (r.BuiltKind >= 0 && BuiltOf(r.BuiltKind) < r.BuiltCount) return false;
            if (r.Step > 0 && !AnyAtStep(r.Step)) return false;
            return true;
        }

        int BuiltOf(int kind)
        {
            int n = 0;
            for (int s = 0; s < World.Buildings.High; s++)
                if (World.Buildings.IsAlive(s) && World.Buildings.items[s].Kind == kind && !World.Buildings.items[s].Rising) n++;
            return n;
        }

        bool AnyAtStep(int step)
        {
            for (int s = 0; s < World.Buildings.High; s++)
                if (World.Buildings.IsAlive(s) && World.TierCount(World.Buildings.items[s].Id) >= step) return true;
            return false;
        }
    }
}
