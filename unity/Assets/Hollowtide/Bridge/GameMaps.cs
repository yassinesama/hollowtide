namespace Hollowtide.Bridge
{
    // Which map goes with which way to play, in one place. Fallback is where a run lands when its own
    // map fails to load.
    public static class GameMaps
    {
        // 19 Nov (Yassine: "The menu shouldn't load shit, it should just be an image"): the paused run behind the start menu is this small
        // empty flat (no rocks, nothing drawn: the world camera is off while the menu is up); a game builds its own map when picked.
        public const string MenuStandIn = "maps/test-flat-arena";
        public const string Play = "maps/mountain-hold", Campaign = "maps/valley", Tutorial = "maps/first", Sandbox = "maps/equilibrium", Fallback = Tutorial;

        // The file name alone, as a map is asked for by id: "maps/first" gives "first".
        public static string Id(string map) => map.StartsWith("maps/") ? map.Substring(5) : map;
    }
}
