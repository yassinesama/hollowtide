#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// His question on the night 8 record (24 Nov: "Can the brain take the response from the script as input for next action?"): the game's own answers to
    /// what need:rebuild and need:repair would order now (Sim.Check, which changes nothing), never a rule typed here. Closed for the learner until its next
    /// widening (tools/concept-learner/masks.json, reserved).
    /// </summary>
    public sealed partial class PlanBot
    {
        static readonly string[] Answered = { "rebuild", "repair" };

        /// <summary>The items a building or a wall can cost, or is mended with, by the rows.</summary>
        static List<int> PriceItems(Tables T)
        {
            var items = new HashSet<int>();
            for (int k = 0; k < T.Buildings.Count; k++) if (!T.Buildings[k].Retired && T.Buildings[k].Cost?.Items is int[] bi) items.UnionWith(bi);
            for (int k = 0; k < T.Walls.Count; k++) { foreach (var c in new[] { T.Walls[k].CostPerTile, T.Walls[k].FixedCost, T.Walls[k].RuinCost }) if (c?.Items is int[] wi) items.UnionWith(wi); if (T.Walls[k].RepairItem >= 0) items.Add(T.Walls[k].RepairItem); }
            return items.OrderBy(i => i).ToList();
        }

        static void AnswerNames(Tables T, List<(string, string)> names)
        {
            foreach (var n in Answered)
            {
                string what = n == "rebuild" ? "wrecks and fallen wall pieces" : "hurt buildings and wall pieces";
                names.Add(($"{n}:ready", $"{what} the game would take the order for now"));
                names.Add(($"{n}:far", $"{what} refused only for the hero's reach"));
                foreach (int it in PriceItems(T)) names.Add(($"{n}:lacks:{T.Items[it]}", $"{T.Items[it]} the pile lacks for the cheapest of the {what} refused for their price (0: none, or it is paid)"));
            }
        }

        /// <summary>The orders need:rebuild (rebuild) or need:repair would send, as their scripts pick them: RebuildWrecks, ReplaceLost, RestoreWalls; Repair.</summary>
        IEnumerable<Command> OrdersOf(string concept)
        {
            var w = sim.World;
            if (concept == "rebuild")
            {
                for (int s = 0; s < w.Buildings.High; s++)
                    if (w.Buildings.IsAlive(s) && w.Buildings.items[s].Wrecked && (ids.ContainsValue(w.Buildings.items[s].Id) || T.Buildings[w.Buildings.items[s].Kind].Name.StartsWith("belt_"))) yield return new Rebuild(w.Buildings.items[s].Id);
                foreach (var r in w.Ruins) yield return new RestoreWall(r.Id);
                yield break;
            }
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (!b.Wrecked && b.MaxHp > 0 && T.Buildings[b.Kind].Role != BuildingRole.Sink && b.Hp < SenseRules.RepairBelow * b.MaxHp) yield return new RepairBuilding(b.Id);
            }
            for (int s = 0; s < w.Walls.High; s++)
                if (w.Walls.IsAlive(s) && w.Walls.items[s].MaxHp > 0 && w.Walls.items[s].Hp < SenseRules.RepairBelow * w.Walls.items[s].MaxHp) yield return new RepairWall(w.Walls.items[s].Id);
        }

        void MeasureAnswers(List<(string, string, float)> facts)
        {
            foreach (var n in Answered)
            {
                int ready = 0, far = 0; Result? cheapest = null;
                foreach (var c in OrdersOf(n))
                {
                    var r = sim.Check(c); string why = r.Reason ?? "";
                    // a wall mend out of reach is taken as an order to walk there: it is out of reach
                    if (r.Ok && why != Reasons.WalkToBuild) ready++;
                    else if (r.Ok || why.StartsWith("too_far")) far++;
                    else if (r.Missing != null && (cheapest == null || (r.Cost?.Values.Sum() ?? 0) < (cheapest.Cost?.Values.Sum() ?? 0))) cheapest = r;
                }
                facts.Add(($"{n}:ready", "", ready)); facts.Add(($"{n}:far", "", far));
                foreach (int it in PriceItems(T)) facts.Add(($"{n}:lacks:{T.Items[it]}", "", cheapest?.Missing != null && cheapest.Missing.TryGetValue(T.Items[it], out int m) ? m : 0));
            }
        }
    }
}
