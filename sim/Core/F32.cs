#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// 13 Nov (the engine split): float arithmetic rounded to float after every operation, on every runtime. .NET already does that for
    /// "a + b * c"; Unity's Mono keeps the intermediate at double precision while it sits in a register and rounds only when it is stored, so
    /// the same formula gave 58.22251511 there and 58.22251892 here (one unit in the last place, an enemy's y at tick 27). An explicit (float)
    /// cast compiles to conv.r4, which every runtime must honour, so these give the same bits everywhere. Used where the two engines first parted:
    /// enemy and unit steps and the vector length; more as the per-tick dumps find them.
    /// </summary>
    public static class F32
    {
        public static float Mul(float a, float b) => (float)(a * b);
        public static float Add(float a, float b) => (float)(a + b);
        public static float Sub(float a, float b) => (float)(a - b);
        public static float Div(float a, float b) => (float)(a / b);
        /// <summary>a * b + c, the product rounded, then the sum.</summary>
        public static float MulAdd(float a, float b, float c) => (float)((float)(a * b) + c);
        /// <summary>a + (b - a) * t, each step rounded.</summary>
        public static float Lerp(float a, float b, float t) => (float)(a + (float)((float)(b - a) * t));
        /// <summary>x * x + y * y, each product rounded, then the sum.</summary>
        public static float SumSquares(float x, float y) => (float)((float)(x * x) + (float)(y * y));
        /// <summary>The square root of a float, through double (exact in both runtimes), rounded back.</summary>
        public static float Sqrt(float v) => (float)System.Math.Sqrt(v);
    }
}
