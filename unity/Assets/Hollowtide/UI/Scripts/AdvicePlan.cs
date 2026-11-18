namespace Hollowtide.UI
{
    // Advice as small quests (18 Nov, content/advice.json): the sim fires each trigger once a game, content writes the line with
    // {side} for the attack's side, the UI shows one line with its picture and a Find button. No Unity in here (make ui-check).
    public static class AdvicePlan
    {
        public const float ShowSeconds = 45f;   // it fades by itself after this, or when he closes it

        public static string Words(string line, string side) =>
            (line ?? "").Replace("{side}", string.IsNullOrEmpty(side) ? "far side" : side);

        // A new advice shows unless he closed that very one.
        public static bool IsNew(string id, int tick, string closedId, int closedTick) => !string.IsNullOrEmpty(id) && !(id == closedId && tick == closedTick);

        // Content's icon "Enemies/bat" as a group and a name.
        public static (string group, string name) Icon(string path)
        {
            if (string.IsNullOrEmpty(path)) return (null, null);
            int cut = path.IndexOf('/');
            return cut < 0 ? (null, path) : (path.Substring(0, cut), path.Substring(cut + 1));
        }
    }
}
