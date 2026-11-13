using System;
using System.Runtime.CompilerServices;

// 13 Nov, the engine split (shift-sim): does .NET compute "a + b * c" on floats with one rounding (fused) or two? Run: dotnet run -c Release --project tools/headless/probes/fma. Result that day: 200000 random triples, 892 where one and two roundings differ; a + b * c gave the two-rounding result in all 892, x * x + y * y in all 161. So .NET rounds each step as written; Unity's Mono is the one that keeps extra precision.
// Does .NET compute "a + b * c" on floats with one rounding (fused) or two? Compared over random values with MathF.FusedMultiplyAdd (one
// rounding) and with the product forced through a call (two roundings), and the same for a Vec2-like Normalized and a length.
static class Program
{
    [MethodImpl(MethodImplOptions.NoInlining)] static float Mul(float a, float b) => a * b;
    [MethodImpl(MethodImplOptions.NoInlining)] static float Plain(float a, float b, float c) => a + b * c;
    [MethodImpl(MethodImplOptions.NoInlining)] static float PlainCast(float a, float b, float c) => a + (float)(b * c);
    [MethodImpl(MethodImplOptions.NoInlining)] static float SumSquares(float x, float y) => x * x + y * y;

    static void Main()
    {
        var rng = new Random(1);
        int plainFused = 0, plainTwo = 0, castTwo = 0, both = 0, sqFused = 0, sqTwo = 0, n = 200000;
        for (int i = 0; i < n; i++)
        {
            float a = (float)(rng.NextDouble() * 200 - 100), b = (float)(rng.NextDouble() * 2 - 1), c = (float)(rng.NextDouble() * 0.5);
            float fused = MathF.FusedMultiplyAdd(b, c, a), two = a + Mul(b, c);
            if (fused == two) { both++; continue; }
            float p = Plain(a, b, c);
            if (p == fused) plainFused++; else if (p == two) plainTwo++;
            if (PlainCast(a, b, c) == two) castTwo++;
            float x = b * 3, y = c * 7;
            float sf = MathF.FusedMultiplyAdd(x, x, Mul(y, y)), st = Mul(x, x) + Mul(y, y), s = SumSquares(x, y);
            if (sf != st) { if (s == sf) sqFused++; else if (s == st) sqTwo++; }
        }
        Console.WriteLine($"{n} tries, {n - both} where one and two roundings differ: a + b * c gave the fused result {plainFused} times, the two-rounding result {plainTwo} times; with (float)(b * c) the two-rounding result {castTwo} times; x * x + y * y fused {sqFused}, two roundings {sqTwo}");
    }
}
