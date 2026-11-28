using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "feel" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_feel = Scene("feel", "maps/test-flat-arena", "-", "-", "-", p => p.Feel());

        IEnumerator Feel()
        {
            yield return null;
            bool all = FeelChecks.Log();
            var results = FeelChecks.All();
            int bad = 0; foreach (var r in results) if (!r.Pass) bad++;
            Check("feel", all, $"{results.Count} feel checks, {bad} failed (lines starting \"feel check\")");
        }
    }
}
