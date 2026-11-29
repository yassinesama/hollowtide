using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Card gather-place-help (28 Nov, his play: a lumber camp in open grass said "It must sit on trees or rocks" and nothing showed
    // where it could go). While a gatherer is being placed, every spot round the pointer where it may stand lights up. Whether a spot
    // is good is the rules' own place check, asked once per spot (the check passed in); this file knows nothing of the rule (on a
    // node, beside one, how far), so a change of the rule changes the lit spots with no change here. It only picks the window of
    // spots to ask and keeps the yeses. No Unity in here, so make ui-check runs it against the real rules.
    public static class GatherSpotPlan
    {
        // How far round the pointer spots are asked, in tiles each way: a 9 by 9 window (81 questions, asked again only when the
        // pointer moves to another tile or the answers are half a second old).
        public const int Around = 4;

        // The spots to ask: centres one whole tile apart from the snapped pointer (px, py), so each is snapped as the pointer is.
        public static List<(float x, float y)> Candidates(float px, float py, float tile)
        {
            var spots = new List<(float x, float y)>();
            if (tile <= 0f) return spots;
            for (int j = -Around; j <= Around; j++)
                for (int i = -Around; i <= Around; i++)
                    spots.Add((px + i * tile, py + j * tile));
            return spots;
        }

        // The spots the rules accept: check answers true (yes), false (no) or null (no answer yet, left out until it comes).
        public static List<(float x, float y)> Spots(IEnumerable<(float x, float y)> candidates, Func<float, float, bool?> check)
        {
            var yes = new List<(float x, float y)>();
            if (candidates == null || check == null) return yes;
            foreach (var c in candidates) if (check(c.x, c.y) == true) yes.Add(c);
            return yes;
        }

        // Card FTT-509 (29 Nov, his play: a mine he thought would dig copper dug silver): the line from the ghost to the node it will
        // work, and that node's item for the icon at its end. Both come from the rules' answer for the ghost's spot (Result.WorksAt,
        // WorksItem); the screen never picks a node itself. Nothing while the answer is not in yet or the spot is refused.
        public static ((float x, float y) to, string item)? WorksLine(bool sure, bool ok, (float x, float y)? worksAt, string worksItem)
        {
            if (!sure || !ok || worksAt == null || string.IsNullOrEmpty(worksItem)) return null;
            return (worksAt.Value, worksItem);
        }
    }
}
