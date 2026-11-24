#nullable enable
using System;

namespace Hollowtide.Core
{
    /// <summary>
    /// The rules' math in plain float steps (+ - * /, Math.Floor, Math.Abs, Math.Sqrt, all exact in IEEE): every engine gets the same bits,
    /// which the platform's Math.Sin, Atan2 and Pow do not promise (a replay made on a Mac must match in the browser and on a phone). The
    /// rules call nothing else; PlatformMathTests refuses a platform sin, cos, tan, atan, asin, acos, exp, log or pow anywhere in sim/.
    /// </summary>
    public static class DetMath
    {
        const float Pi = 3.14159265f, Tau = 6.2831853f, HalfPi = 1.57079633f;

        /// <summary>Good to about five decimal places, plenty for a spawn offset or a cone.</summary>
        public static float Sin(float x)
        {
            x -= Tau * (float)Math.Floor((x + Pi) / Tau);
            if (x > HalfPi) x = Pi - x;
            else if (x < -HalfPi) x = -Pi - x;
            float x2 = x * x;
            return x * (1f + x2 * (-0.16666667f + x2 * (0.008333331f + x2 * (-0.00019840874f + x2 * 2.7525562e-6f))));
        }

        public static float Cos(float x) => Sin(x + HalfPi);

        /// <summary>
        /// 24 Nov, rules 115 (the replay parted in the browser from the Mac at the first tower shot of night 1: Math.Atan2 differs in the last
        /// bit between Apple's math library and the browser's): the angle of (x, y) in radians, -pi..pi. Good to about 2e-6 radians. (0, 0) gives 0.
        /// </summary>
        public static float Atan2(float y, float x)
        {
            float ax = Math.Abs(x), ay = Math.Abs(y);
            if (ax == 0f && ay == 0f) return 0f;
            bool steep = ay > ax;
            float z = steep ? ax / ay : ay / ax, z2 = z * z;
            float r = z * (0.99997726f + z2 * (-0.33262347f + z2 * (0.19354346f + z2 * (-0.11643287f + z2 * (0.05265332f + z2 * -0.01172120f)))));
            if (steep) r = HalfPi - r;
            if (x < 0f) r = Pi - r;
            return y < 0f ? -r : r;
        }

        /// <summary>The angle of (x, y) in degrees (0 east, 90 north), from Atan2.</summary>
        public static float Degrees(float y, float x) => Atan2(y, x) * (180f / Pi);

        /// <summary>24 Nov, rules 115: b to a whole power by repeated multiplying, the same bits on every engine. A negative power is one over it.</summary>
        public static float Pow(float b, int n)
        {
            if (n < 0) return 1f / Pow(b, -n);
            float r = 1f;
            for (int i = 0; i < n; i++) r *= b;
            return r;
        }
    }
}
