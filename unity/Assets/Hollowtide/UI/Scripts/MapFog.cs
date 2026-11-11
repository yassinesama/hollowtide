namespace Hollowtide.UI
{
    // How the minimap shades one cell of the sim's fog grid (11 Nov, the valley bug: the world showed
    // the whole map while the minimap kept dark parts). The minimap must read the same cells the world
    // does and shade them the same way, on every map. Pure, tested in Check~.
    //   fog[i] != 0: in sight now (clear).
    //   explored[i] != 0: seen before, out of sight now (dimmed, like the world's remembered ground).
    //   both 0: never seen (dark).
    // No grid from the game (null) means everything is in sight.
    public static class MapFog
    {
        public const int Clear = 0, Dim = 1, Dark = 2;

        public static int Shade(byte[] fog, byte[] explored, int i)
        {
            if (fog == null || i < 0 || i >= fog.Length) return fog == null ? Clear : Dark;
            if (fog[i] != 0) return Clear;
            if (explored != null && i < explored.Length && explored[i] != 0) return Dim;
            return Dark;
        }

        // How many cells of the grid would draw dark: 0 on a fully revealed map.
        public static int DarkCells(byte[] fog, byte[] explored, int count)
        {
            int n = 0;
            for (int i = 0; i < count; i++) if (Shade(fog, explored, i) == Dark) n++;
            return n;
        }
    }
}
