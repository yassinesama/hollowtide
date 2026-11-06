using System;

namespace Hollowtide.UI
{
    // Phones: a tool works exactly under the finger, and a small zoomed window (see Loupe) shows what
    // the finger hides. No Unity in here so a plain dotnet test can check it (make ui-check). All
    // numbers are screen pixels, y up.
    public static class PickLift
    {
        public const float MovePixels = 12f, HoldSeconds = 0.2f;

        // How far from the finger the window's centre sits: above the finger, or below it when above
        // would run under the top strip. With no room either way, the side with more room.
        public static float Lift(float fingerY, float reach, float screenHeight, float topKept, float bottomKept)
        {
            float above = screenHeight - topKept - fingerY, below = fingerY - bottomKept;
            if (above >= reach) return reach;
            if (below >= reach) return -reach;
            return above >= below ? reach : -reach;
        }

        // A finger that moved or stayed down is aiming. Anything shorter is a tap.
        public static bool Aiming(float movedPixels, float heldSeconds) => movedPixels >= MovePixels || heldSeconds >= HoldSeconds;
    }

    // What the world tools see this frame: where they point, and the press as they should read it.
    public struct PickFrame
    {
        public float x, y;
        public bool down, held, up;
        public bool world;   // this press began on the world, even if the finger is now over a panel
    }

    // Turns a raw finger into a PickFrame. The press is held back until the finger shows what it means,
    // then given at the spot the finger first touched:
    //   a quick tap: pressed and lifted there
    //   a slide or a hold: pressed there, then the spot follows the finger
    //   a second finger before that: no press at all, the two fingers are the camera's
    // After the lift the spot stays, so tapping Place or Rotate does not move it. Fingers that start on
    // a button are ignored.
    public class PickGate
    {
        float startX, startY, startAt, pickX, pickY;
        bool waiting, tapUp, hasPick;

        public bool Aiming { get; private set; }

        public void Reset()
        {
            waiting = tapUp = hasPick = false;
            Aiming = false;
        }

        public PickFrame Step(float x, float y, bool down, bool held, bool up, bool overUi, bool twoFingers, float now)
        {
            var f = new PickFrame { x = hasPick ? pickX : x, y = hasPick ? pickY : y };
            if (tapUp) { tapUp = false; f.up = f.world = true; return f; }
            if (waiting)
            {
                if (twoFingers) { waiting = false; return f; }
                if (up || !held)
                {
                    waiting = false; tapUp = true;
                    return Pressed();
                }
                float dx = x - startX, dy = y - startY;
                if (!PickLift.Aiming((float)Math.Sqrt(dx * dx + dy * dy), now - startAt)) return f;
                waiting = false; Aiming = true;
                return Pressed();
            }
            if (Aiming)
            {
                pickX = x; pickY = y;
                f.x = x; f.y = y; f.world = true;
                if (up || !held) { Aiming = false; f.up = true; } else f.held = true;
                return f;
            }
            if (down && !overUi) { waiting = true; startX = x; startY = y; startAt = now; }
            return f;
        }

        PickFrame Pressed()
        {
            pickX = startX; pickY = startY; hasPick = true;
            return new PickFrame { x = startX, y = startY, down = true, held = true, world = true };
        }
    }

    // The building ghost on a phone: a finger that starts near it carries it, and the same tap or aim
    // rule says whether the zoomed window shows. Step says when the ghost goes to the finger.
    public class GhostDrag
    {
        float startX, startY, startAt;

        public bool Dragging { get; private set; }
        public bool Aiming { get; private set; }

        public bool Step(float x, float y, bool down, bool held, bool up, bool nearGhost, float now)
        {
            bool moved = false;
            if (down && nearGhost)
            {
                Dragging = true; Aiming = false;
                startX = x; startY = y; startAt = now;
                moved = true;
            }
            if (Dragging && held)
            {
                float dx = x - startX, dy = y - startY;
                if (PickLift.Aiming((float)Math.Sqrt(dx * dx + dy * dy), now - startAt)) Aiming = true;
                moved = true;
            }
            if (up || !held)
            {
                if (Dragging && !Aiming) moved = true;
                Dragging = Aiming = false;
            }
            return moved;
        }
    }
}
