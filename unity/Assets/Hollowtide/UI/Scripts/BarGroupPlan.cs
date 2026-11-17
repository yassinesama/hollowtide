namespace Hollowtide.UI
{
    // Which bar group a content building goes in, from content's own "kind" (17 Nov, Yassine on the abbey: "Still only one type
    // of tower level 1... where are the others? The sawmill isn't there too": a building the UI's list did not name went to
    // Tools, behind Take down). No Unity in here (make ui-check).
    public static class BarGroupPlan
    {
        public static string GroupFor(string contentKind, string name)
        {
            if (name == "outpost") return "Store";
            switch (contentKind)
            {
                case "tower": return "Towers";
                case "extractor": return "Gather";
                case "refiner": return "Refine";
                case "storehouse": case "unloader": case "barracks": case "outpost": return "Store";
                case "merge": case "split": case "junction": return "Belts";
                case "wall": case "gate": return "Walls";
                default: return "Tools";
            }
        }
    }
}
