namespace Hollowtide.UI
{
    // The three ways the UI counts a direction, and the one place that turns one into another.
    // A sim side: 0 north, 1 east, 2 south, 3 west, clockwise.
    // An angle: 0 east, 90 north, counter clockwise, as UiSocket.angle holds it.
    // A rotation: 0 north, 90 east, clockwise.
    // On an exact diagonal SideOf and AngleOf pick east or west (`>=`), where the sim's own SideOf
    // picks north or south (`>`). Belt runs are never diagonal, so the two never disagree in play.
    public static class SideMath
    {
        public static int SideAngle(string side) => side == "east" ? 0 : side == "north" ? 90 : side == "west" ? 180 : 270;
        // A side after the building is turned: rotation goes clockwise seen from above (90 takes
        // north to east), while side angles count counter clockwise from east, so it subtracts.
        public static int Turned(string side, int rotation) => ((SideAngle(side) - rotation) % 360 + 360) % 360;
        public static int SimToAngle(int side) => side == 0 ? 90 : side == 1 ? 0 : side == 2 ? 270 : 180;
        public static int AngleToSim(int angle) { angle = ((angle % 360) + 360) % 360; return angle == 90 ? 0 : angle == 0 ? 1 : angle == 270 ? 2 : 3; }
        public static int SideOf(float dx, float dy) => System.Math.Abs(dx) >= System.Math.Abs(dy) ? (dx >= 0 ? 1 : 3) : (dy >= 0 ? 0 : 2);
        public static int AngleOf(float dx, float dy) => System.Math.Abs(dx) >= System.Math.Abs(dy) ? (dx >= 0 ? 0 : 180) : (dy >= 0 ? 90 : 270);
        // One tile towards this sim side.
        public static (int x, int y) Step(int side) => side == 0 ? (0, 1) : side == 1 ? (1, 0) : side == 2 ? (0, -1) : (-1, 0);
    }
}
