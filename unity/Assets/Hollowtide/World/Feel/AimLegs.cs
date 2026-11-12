using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The weapon faces the target and the body follows (Yassine, 12 Nov). The legs face where he walks while the torso and
    // crossbow turn toward the target, up to TwistLimit each side (CrossbowShot does that turn). Past it the legs give way:
    // between TwistLimit and StrafeLimit he strafes, the root side on to the walk; past StrafeLimit he walks backward,
    // the root facing the target. Standing still while aiming, the root turns to the target.
    //
    // World owns the root and the leg clip (HeroLook, UnitLook) and asks here which way and which legs: Pick, each frame,
    // per body. The root turns at TurnRate so it never snaps, and a mode holds until the angle is Margin past its edge
    // so it does not flicker on the line. Angles are Unity yaw (degrees about up, 0 is +z, clockwise from above).
    public static class AimLegs
    {
        public const float TwistLimit = 80f, StrafeLimit = 120f, Margin = 8f, TurnRate = 540f;

        public enum Legs { Forward, StrafeLeft, StrafeRight, Backward }

        // The KayKit clips for each, on every body that has them (Barbarian, RogueHooded, Skeleton_Rogue).
        public const string WalkBackward = "Walking_Backwards", StrafeLeftClip = "Running_Strafe_Left", StrafeRightClip = "Running_Strafe_Right";

        sealed class Body { public Legs Legs; public float Root; public bool Set; }
        static readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();

        // id: the body (hero or unit id). moving: walking this frame. moveYaw: the way he walks. aiming: he has a target.
        // aimYaw: toward it. rootYaw comes back eased; the legs say which clip to play (Forward: the usual walk or idle).
        public static Legs Pick(int id, bool moving, float moveYaw, bool aiming, float aimYaw, float dt, out float rootYaw)
        {
            if (!bodies.TryGetValue(id, out var b)) bodies[id] = b = new Body();
            float want;
            Legs legs;
            if (!aiming) { legs = Legs.Forward; want = moving ? moveYaw : (b.Set ? b.Root : moveYaw); }
            else if (!moving) { legs = Legs.Forward; want = aimYaw; }
            else
            {
                float off = Mathf.DeltaAngle(moveYaw, aimYaw);   // + the target is to the right of the walk
                float a = Mathf.Abs(off);
                // the edges move Margin outward for the mode he is in, so he stays in it on the line
                // (the forward edge never goes past TwistLimit, so the torso never has to turn more than it can: 12 Nov, FeelChecks)
                float twistEdge = TwistLimit - (b.Legs == Legs.Forward ? 0f : Margin);
                float strafeEdge = StrafeLimit + (b.Legs == Legs.Backward ? -Margin : Margin);
                if (a < twistEdge) { legs = Legs.Forward; want = moveYaw; }
                else if (a < strafeEdge)
                {
                    // side on to the walk, chest toward the target: target on the right, he faces right and steps to his left
                    legs = off > 0f ? Legs.StrafeLeft : Legs.StrafeRight;
                    want = moveYaw + (off > 0f ? 90f : -90f);
                }
                else { legs = Legs.Backward; want = moveYaw + 180f; }
            }
            if (!b.Set) { b.Root = want; b.Set = true; }
            b.Root = Mathf.MoveTowardsAngle(b.Root, want, TurnRate * dt);
            b.Legs = legs;
            rootYaw = b.Root;
            return legs;
        }

        public static string Clip(Legs legs) => legs == Legs.Backward ? WalkBackward : legs == Legs.StrafeLeft ? StrafeLeftClip : legs == Legs.StrafeRight ? StrafeRightClip : null;

        public static void Forget(int id) => bodies.Remove(id);
        public static void Clear() => bodies.Clear();

        // Sim degrees (0 east, counter clockwise) to Unity yaw, and a flat direction to Unity yaw.
        public static float FromSim(float simDegrees) => 90f - simDegrees;
        public static float YawOf(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
    }
}
