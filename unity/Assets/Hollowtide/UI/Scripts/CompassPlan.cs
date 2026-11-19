using System;

namespace Hollowtide.UI
{
    // Where something is, by compass from the main base (17 Nov, Yassine: "the south wall is under attack", "enemy is coming
    // south, or west"), and where an arrow for an off screen place sits on the screen's edge. Map north is +y. No Unity in
    // here (make ui-check).
    public static class CompassPlan
    {
        static readonly string[] Names = { "east", "north east", "north", "north west", "west", "south west", "south", "south east" };

        // A sim side (0 north, 1 east, 2 south, 3 west) as a word; null for an unknown side.
        public static string SideWord(int side) => side == 0 ? "north" : side == 1 ? "east" : side == 2 ? "south" : side == 3 ? "west" : null;

        // Angle of the place from the base, in degrees, 0 east, 90 north.
        public static float Degrees(float bx, float by, float x, float y) => (float)(Math.Atan2(y - by, x - bx) * 180.0 / Math.PI);

        // "south west"; "" when the place is at the base itself.
        public static string Side(float bx, float by, float x, float y)
        {
            float dx = x - bx, dy = y - by;
            if (dx * dx + dy * dy < 4f) return "";
            float a = Degrees(bx, by, x, y);
            int i = (int)Math.Round(((a % 360f) + 360f) % 360f / 45f) % 8;
            return Names[i];
        }

        public static bool OnScreen(float sx, float sy, bool behind, float w, float h) => !behind && sx >= 0 && sx <= w && sy >= 0 && sy <= h;

        // The arrow's spot: on the line from the screen's middle toward the place, pulled in to an inset frame. A place behind
        // the camera projects mirrored, so its direction is turned round first.
        public static (float x, float y) EdgeSpot(float sx, float sy, bool behind, float w, float h, float inset)
        {
            float cx = w / 2f, cy = h / 2f, dx = sx - cx, dy = sy - cy;
            if (behind) { dx = -dx; dy = -dy; if (Math.Abs(dx) < 1e-3f && Math.Abs(dy) < 1e-3f) dy = -1f; }
            float hw = cx - inset, hh = cy - inset;
            float k = Math.Min(Math.Abs(dx) > 1e-6f ? hw / Math.Abs(dx) : float.MaxValue, Math.Abs(dy) > 1e-6f ? hh / Math.Abs(dy) : float.MaxValue);
            return (cx + dx * k, cy + dy * k);
        }

        // A wall at a quarter of its health or less is about to fall (a breach coming).
        public static bool Breach(float hp, float maxHp) => maxHp > 0 && hp <= maxHp * 0.25f;

        // The tooltip: "Wall under attack, south west", "Wall about to fall, north".
        public static string AttackWords(string what, string side, bool breach)
        {
            string w = string.IsNullOrEmpty(what) ? "Something" : char.ToUpperInvariant(what[0]) + what.Substring(1);
            return w + (breach ? " about to fall" : " under attack") + (string.IsNullOrEmpty(side) ? "" : ", " + side);
        }

        public static string NewSideWords(string side) => "new: from the " + side;
    }
}
