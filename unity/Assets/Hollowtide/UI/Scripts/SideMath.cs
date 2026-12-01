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
        // FTT-471 (his play, 28 Nov: the cursor at the bottom, left or right edge moves the camera, at the top it barely does): the camera's pan
        // from the cursor at the screen edge, ONE rule for the four edges. The zone is the same thickness on all four and scales with the
        // window (at least 6 pixels), so the edge a cursor cannot quite reach (the top, under the menu bar and the notch of a laptop in
        // full screen) still counts. x is east when positive, z is north when positive, as the camera's own move vector.
        public const float EdgeZoneMin = 6f, EdgeZoneShare = 0.012f;
        public static float EdgeZone(float w, float h) => System.Math.Max(EdgeZoneMin, EdgeZoneShare * System.Math.Min(w, h));
        public static (int x, int z) EdgePan(float mx, float my, float w, float h)
        {
            // 1 Dec (his play: "it works ... left right or down but seems to not work when going upward because of the menu"): at the top
            // the Mac menu bar or the browser's bar slides down over a full screen game and the cursor counts as gone above it. Gone
            // through the top still pans up; gone any other way, no pan.
            if (mx < 0f || my < 0f || mx > w) return (0, 0);   // the cursor left the window
            if (my > h) { float z0 = EdgeZone(w, h); return (mx < z0 ? -1 : mx > w - z0 ? 1 : 0, 1); }
            float zone = EdgeZone(w, h);
            int x = mx < zone ? -1 : mx > w - zone ? 1 : 0;
            int z = my < zone ? -1 : my > h - zone ? 1 : 0;
            return (x, z);
        }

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
