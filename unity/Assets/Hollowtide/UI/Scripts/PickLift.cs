using System;

namespace Hollowtide.UI
{
    // Phones: the spot a tool works on sits above the finger, so the finger does not hide it. No Unity
    // in here so a plain dotnet test can check it (make ui-check). All numbers are screen pixels, y up.
    public static class PickLift
    {
        public const float MovePixels = 12f, HoldSeconds = 0.2f, ExtraPoints = 60f;

        // How far from the finger the spot sits: one tile plus a little, above the finger, or below it
        // when above would run under the top strip. With no room either way, the side with more room.
        public static float Lift(float fingerY, float tilePixels, float extraPixels, float screenHeight, float topKept, float bottomKept)
        {
            float up = tilePixels + extraPixels;
            float above = screenHeight - topKept - fingerY, below = fingerY - bottomKept;
            if (above >= up) return up;
            if (below >= up) return -up;
            return above >= below ? up : -up;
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

    // Turns a raw finger into a PickFrame. The press is held back until the finger shows what it means:
    //   a quick tap: pressed and lifted exactly under the finger
    //   a slide or a hold: pressed at the lifted spot, which then follows the finger
    //   a second finger before that: no press at all, the two fingers are the camera's
    // After the lift the spot stays, so tapping Place or Rotate does not move it. Fingers that start on
    // a button are ignored.
    public class PickGate
    {
        float startX, startY, startAt, lift, pickX, pickY;
        bool waiting, tapUp, hasPick;

        public bool Aiming { get; private set; }

        public void Reset()
        {
            waiting = tapUp = hasPick = false;
            Aiming = false;
        }

        // lift is read on the frame of the press only, so one press never flips half way.
        public PickFrame Step(float x, float y, bool down, bool held, bool up, bool overUi, bool twoFingers, float now, float lift)
        {
            var f = new PickFrame { x = hasPick ? pickX : x, y = hasPick ? pickY : y };
            if (tapUp) { tapUp = false; f.up = f.world = true; return f; }
            if (waiting)
            {
                if (twoFingers) { waiting = false; return f; }
                if (up || !held)
                {
                    waiting = false; tapUp = true;
                    return Pressed(x, y);
                }
                float dx = x - startX, dy = y - startY;
                if (!PickLift.Aiming((float)Math.Sqrt(dx * dx + dy * dy), now - startAt)) return f;
                waiting = false; Aiming = true;
                return Pressed(x, y + this.lift);
            }
            if (Aiming)
            {
                pickX = x; pickY = y + this.lift;
                f.x = pickX; f.y = pickY; f.world = true;
                if (up || !held) { Aiming = false; f.up = true; } else f.held = true;
                return f;
            }
            if (down && !overUi) { waiting = true; startX = x; startY = y; startAt = now; this.lift = lift; }
            return f;
        }

        PickFrame Pressed(float x, float y)
        {
            pickX = x; pickY = y; hasPick = true;
            return new PickFrame { x = x, y = y, down = true, held = true, world = true };
        }
    }
}
