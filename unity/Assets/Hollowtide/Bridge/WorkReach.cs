using UnityEngine;

namespace Hollowtide.Bridge
{
    // The building in the player's hand that works nearby nodes (12 Nov, Yassine after guided-wood: "only one has the golden
    // thing around"): while he holds a lumber camp or a mine, ui says where its ghost is and how far it reaches, every frame;
    // the world makes the trees (or rocks) inside that reach blink slowly so it is obvious which ones count. Nothing is drawn
    // on the nodes out of reach: red reads as forbidden.
    // ui: WorkReach.Hold(ghostPos, row.workRadius, worksTrees) each frame while placing; WorkReach.Drop() when not.
    public static class WorkReach
    {
        public static bool Active { get; private set; }
        public static Vector2 Pos { get; private set; }
        public static float Radius { get; private set; }
        public static bool Trees { get; private set; }
        static int heldFrame = -1;

        public static void Hold(Vector2 pos, float radius, bool trees)
        {
            Active = radius > 0f; Pos = pos; Radius = radius; Trees = trees; heldFrame = Time.frameCount;
        }

        public static void Drop() { Active = false; }

        // Held this frame or the last (ui and the world run in either order); stale after that, so a placement that ended
        // without Drop never leaves trees blinking.
        public static bool Now => Active && Time.frameCount - heldFrame <= 1;

        // A node whose edge is inside the reach (the same measure as ui's count: centre distance minus the node's radius).
        public static bool Reaches(float x, float y, float nodeRadius) =>
            Now && new Vector2(x - Pos.x, y - Pos.y).magnitude - nodeRadius <= Radius;
    }
}
