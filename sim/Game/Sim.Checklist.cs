using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One row of the plain game's day checklist (19 Nov night, design from his words): its id, whether it is done, and why not when the game knows ("" none).</summary>
    public sealed class ChecklistRow
    {
        public string Id = "";
        public bool Done;
        public string Why = "";
    }

    // 19 Nov night (ui and design, the first day checklist in the plain game; nothing blocks the player): from the start to the first dusk,
    // "camps" (4 lumber camps and a sawmill standing), "towers" (a volley tower and a ballista standing that cover the road or a wall; Why
    // "too_far_from_road" while one of them does not), "link" (both hold wood) and the note "tonight", never done. After night 1, "level_up",
    // done once the base is level 2 (its price is the core's bill the snapshot already carries); shown until the first day after it is done.
    // Worked out with the guided steps' own checks (CoversDefence).
    public sealed partial class Sim
    {
        [NotSaved] List<ChecklistRow> checklist;   // lazy: a restored game gets no field initializers
        /// <summary>The day the level_up row was first seen done (0 not yet).</summary>
        [SaveAdded(25)] int levelUpDoneDay;

        internal IReadOnlyList<ChecklistRow> Checklist => checklist ??= new List<ChecklistRow>(4);

        void Row(int i, string id, bool done, string why)
        {
            checklist ??= new List<ChecklistRow>(4);
            while (checklist.Count <= i) checklist.Add(new ChecklistRow());
            var r = checklist[i];
            r.Id = id; r.Done = done; r.Why = why ?? "";
        }

        internal void FillChecklist()
        {
            int n = 0;
            if (!Guided && !(opening && !tutFinished) && Map.Endless == null)   // the opening's steps show instead while they run
            {
                if (day <= 1 && phase == Phase.Day)
                {
                    var t = Content.Tables;
                    int camp = t.FindBuilding("lumber_camp"), mill = t.FindBuilding("sawmill"), volley = t.FindBuilding("volley_tower"), ballista = t.FindBuilding("ballista_mast"), wood = t.Items.Find("wood");
                    int camps = 0, mills = 0;
                    bool volleyCovers = false, ballistaCovers = false, volleyFar = false, ballistaFar = false, volleyWood = false, ballistaWood = false;
                    var b = World.Buildings;
                    for (int i = 0; i < b.High; i++)
                    {
                        if (!World.Working(i)) continue;
                        ref readonly Building x = ref b.items[i];
                        if (x.Kind == camp) camps++;
                        else if (x.Kind == mill) mills++;
                        else if (x.Kind == volley || x.Kind == ballista)
                        {
                            bool covers = CoversDefence(x);
                            bool holds = wood >= 0 && ((x.Stock != null && x.Stock[wood] > 0) || (x.Shots != null && x.Shots[wood] > 0));
                            if (x.Kind == volley) { volleyCovers |= covers; volleyFar |= !covers; volleyWood |= holds; }
                            else { ballistaCovers |= covers; ballistaFar |= !covers; ballistaWood |= holds; }
                        }
                    }
                    Row(n++, "camps", camps >= Content.FirstDayCamps && mills >= Content.FirstDayMills, "");   // limits.json, the words say the same number
                    bool far = (volleyFar && !volleyCovers) || (ballistaFar && !ballistaCovers);
                    Row(n++, "towers", volleyCovers && ballistaCovers, far ? "too_far_from_road" : "");
                    Row(n++, "link", volleyWood && ballistaWood, "");
                    Row(n++, "tonight", false, "");
                }
                else if (day >= 2)
                {
                    bool done = hearthfireLevel >= 2;
                    if (done && levelUpDoneDay == 0) levelUpDoneDay = day;
                    if (!done || day <= levelUpDoneDay) Row(n++, "level_up", done, "");
                }
            }
            checklist ??= new List<ChecklistRow>(4);
            if (checklist.Count > n) checklist.RemoveRange(n, checklist.Count - n);
        }
    }
}
