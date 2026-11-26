using System;

namespace Hollowtide.World
{
    // The ground pick's walk, in plain numbers (no Unity types) so a scratch project can prove it outside Unity: WorldKit.PickGround
    // asks it with a screen ray and the rules' ground height (Ground.At, MapView.HeightAt).
    public static partial class WorldKit
    {
        const float FaceMargin = 0.05f;   // the slack for a rounded height

        // The ground point (x and z) under a ray from (ox, oy, oz) going (dx, dy, dz), the ground's height given by heightAt, nothing
        // standing above top. steepest is the steepest ramp the rules allow, metres up per metre along (MapView.SteepestGrade); a bigger
        // step is a cliff face. 11 Nov: on the valley's high ground every click hit the flat plane at height 0 instead, metres past what
        // the player pointed at, so "No trees in reach". Walks the ray from where it crosses top down to where it crosses 0, in 0.25 m
        // steps, and stops at the first point under the ground, then halves the last step a few times. Null when the ray never comes down.
        public static (float x, float z)? PickOver(Func<float, float, float> heightAt, float top, float steepest, float ox, float oy, float oz, float dx, float dy, float dz)
        {
            if (dy > -1e-4f) return null;
            float t0 = Math.Max(0f, (oy - top) / -dy), t1 = oy / -dy;
            if (t1 <= 0f) return null;
            float step = 0.25f / Math.Max(0.05f, (float)Math.Sqrt(dx * dx + dz * dz) + -dy);
            float X(float t) => ox + dx * t;
            float Y(float t) => oy + dy * t;
            float Z(float t) => oz + dz * t;
            float prev = t0;
            for (float t = t0; t <= t1 + step; t += step)
            {
                float tt = Math.Min(t, t1);
                if (Y(tt) <= heightAt(X(tt), Z(tt)))
                {
                    float lo = prev, hi = tt;
                    for (int k = 0; k < 8; k++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (Y(mid) <= heightAt(X(mid), Z(mid))) hi = mid; else lo = mid;
                    }
                    // 26 Nov (shot-gate-drag, his wall left a hole from some camera angles): a ray that comes down onto a cliff FACE
                    // first goes under the ground on the raised side, so the pick landed on the top tile or, from another angle,
                    // on the tile at the foot. Now the face always gives the foot: when the ground just beyond the pick is a step
                    // above the ground just before it (no ramp rises more than steepest metres per metre), the point just
                    // before is returned, the low cell next to the rock, the same from every angle that can see the face.
                    float hx = X(hi), hz = Z(hi), bx = X(lo), bz = Z(lo);
                    float rise = heightAt(hx, hz) - heightAt(bx, bz);
                    float apart = (float)Math.Sqrt((hx - bx) * (hx - bx) + (hz - bz) * (hz - bz));
                    if (rise > apart * steepest + FaceMargin) return (bx, bz);
                    return (hx, hz);
                }
                prev = tt;
            }
            return (X(t1), Z(t1));
        }
    }
}
