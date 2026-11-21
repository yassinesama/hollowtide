namespace Hollowtide.Bridge
{
    // Which map goes with which way to play, in one place. Fallback is where a run lands when its own
    // map fails to load.
    public static class GameMaps
    {
        // 19 Nov (Yassine: "The menu shouldn't load shit, it should just be an image"): the paused run behind the start menu is this small
        // empty flat (no rocks, nothing drawn: the world camera is off while the menu is up); a game builds its own map when picked.
        public const string MenuStandIn = "maps/test-flat-arena";
        public const string Play = "maps/mountain-hold", Tutorial = "maps/first", Fallback = Tutorial;

        // The file name alone, as a map is asked for by id: "maps/first" gives "first".
        public static string Id(string map) => map.StartsWith("maps/") ? map.Substring(5) : map;

        // A map a player plays for real, whose run saves (Continue) and counts on the leaderboard: not a test bed (test-*) and not
        // Range, his lanes of one monster kind each (19 Nov). One rule for a menu start and a -map launch (21 Nov: the menu's Play
        // starts "map:abbey", and every "map:" start was taken for a test map, so no game started from the menu ever saved).
        public static bool Playable(string map)
        {
            string id = Id(map ?? "");
            return id.Length > 0 && !id.StartsWith("test") && id != "range";
        }
    }
}
