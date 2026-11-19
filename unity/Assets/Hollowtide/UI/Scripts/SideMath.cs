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
        // A trap row's stakes by default (sim World.TrapFacingAway, 18 Nov): square to the row, away from the base; one tile faces
        // the side it lies on from the base.
        public static int TrapAway(float fx, float fy, float tx, float ty, float bx, float by)
        {
            float mx = (fx + tx) / 2f - bx, my = (fy + ty) / 2f - by;
            float rx = System.Math.Abs(tx - fx), ry = System.Math.Abs(ty - fy);
            if (rx < 0.01f && ry < 0.01f) return SideOf(mx, my);
            return rx >= ry ? (my >= 0 ? 0 : 2) : (mx >= 0 ? 1 : 3);
        }

        // A clockwise rotation in degrees (0 north, 90 east) as a sim side: the way a trap's stakes point.
        public static int FromRotation(int rotation) => ((rotation / 90) % 4 + 4) % 4;
        public static int SimToAngle(int side) => side == 0 ? 90 : side == 1 ? 0 : side == 2 ? 270 : 180;
        public static int AngleToSim(int angle) { angle = ((angle % 360) + 360) % 360; return angle == 90 ? 0 : angle == 0 ? 1 : angle == 270 ? 2 : 3; }
        public static int SideOf(float dx, float dy) => System.Math.Abs(dx) >= System.Math.Abs(dy) ? (dx >= 0 ? 1 : 3) : (dy >= 0 ? 0 : 2);
        public static int AngleOf(float dx, float dy) => System.Math.Abs(dx) >= System.Math.Abs(dy) ? (dx >= 0 ? 0 : 180) : (dy >= 0 ? 90 : 270);
        // A building's side bits (N1 E2 S4 W8 at rotation 0) after a clockwise turn of rotation degrees.
        public static int TurnBits(int bits, int rotation)
        {
            int k = ((rotation / 90) % 4 + 4) % 4, o = 0;
            for (int s = 0; s < 4; s++) if ((bits & (1 << s)) != 0) o |= 1 << ((s + k) % 4);
            return o;
        }

        // Splicing into a belt (9 Nov): the turn that takes the belt in at an in side (enter, the
        // upstream end) and out at the out side (exit), trying `prefer` first; -1 when none does.
        public static int SpliceTurn(int ins, int outs, int enter, int exit, int prefer = 0)
        {
            for (int i = 0; i < 4; i++)
            {
                int rot = (((prefer / 90) + i) % 4) * 90;
                if ((TurnBits(ins, rot) & (1 << enter)) != 0 && (TurnBits(outs, rot) & (1 << exit)) != 0) return rot;
            }
            return -1;
        }

        // One tile towards this sim side.
        public static (int x, int y) Step(int side) => side == 0 ? (0, 1) : side == 1 ? (1, 0) : side == 2 ? (0, -1) : (-1, 0);
    }
}
