using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The numbers of the kinds the drawers ask about, found ONCE a run in ONE place. A kind's number changes with the map (19 Nov, the
    // Range: "for the archer, I see the giant as well": drawers kept their own numbers from the map before), so no drawer keeps its own:
    // it asks here, by what the kind IS in the look table (a word of its row), never by its name.
    public sealed partial class WorldGame
    {
        static readonly bool newRunKinds = PerRun(w => w.kindNumbers.Clear());
        readonly Dictionary<(char table, string key, string value), int> kindNumbers = new Dictionary<(char, string, string), int>();

        /// <summary>The number of the building kind whose look row has this word (and value); -1 when this run has none.</summary>
        int BuildingKindWith(string key, string value = null)
        {
            if (!kindNumbers.TryGetValue(('b', key, value), out int k)) kindNumbers[('b', key, value)] = k = IndexOf(runner.Sim.BuildingNames, LookTable.BuildingWith(key, value));
            return k;
        }

        /// <summary>The number of the enemy kind whose look row has this block (the last such kind of the run); -1 when none.</summary>
        int EnemyKindWith(string block)
        {
            if (kindNumbers.TryGetValue(('e', block, null), out int k)) return k;
            k = -1;
            var names = runner.Sim.EnemyNames;
            for (int i = 0; i < names.Count; i++) if (LookTable.Row(names[i])?[block] != null) k = i;
            return kindNumbers[('e', block, null)] = k;
        }

        /// <summary>The number of a projectile by the rules' own name for it; -1 when none.</summary>
        int ProjectileNumber(string name)
        {
            if (!kindNumbers.TryGetValue(('p', name, null), out int k)) kindNumbers[('p', name, null)] = k = IndexOf(runner.Sim.ProjectileNames, name);
            return k;
        }
    }
}
