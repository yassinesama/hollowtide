#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hollowtide.Core;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Core
{
    /// <summary>
    /// 24 Nov, rules 115 (his order: the command replay plays the same game in the web build; it parted from the Mac at the first tower shot,
    /// Math.Atan2 differing in the last bit between Apple's math library and the browser's): the rules' math is DetMath, whose exact bits are
    /// written here so every engine is held to them, and no platform sin, cos, tan, atan, asin, acos, exp, log or pow is left in sim/.
    /// </summary>
    public class DetMathTests
    {
        readonly ITestOutputHelper output;
        public DetMathTests(ITestOutputHelper o) { output = o; }

        static readonly (float y, float x)[] Aims =
        {
            (0f, 1f), (1f, 0f), (0f, -1f), (-1f, 0f), (1f, 1f), (-1f, -1f), (3f, 4f), (-4f, 3f), (4f, -3f), (-3f, -4f),
            (0.1f, 7.5f), (7.5f, 0.1f), (-12.25f, 0.5f), (2.5f, -30f), (1e-3f, -1f), (123.456f, 78.9f), (-0.333f, -0.777f), (0f, 0f),
        };

        static readonly int[] AimBits =
        {
            0x00000000, 0x3FC90FDB, 0x40490FDB, unchecked((int)0xBFC90FDB), 0x3F490FBE, unchecked((int)0xC016CBEC), 0x3F24BC97, unchecked((int)0xBF6D631F), 0x400DB713, unchecked((int)0xC01FE0B5),
            0x3C5A6F7A, 0x3FC75AFC, unchecked((int)0xBFC3D728), 0x4043BDB2, 0x4048FF79, 0x3F8045AC, unchecked((int)0xC02F261A), 0x00000000,
        };

        [Fact]
        public void Atan2_gives_these_exact_bits()
        {
            var got = Aims.Select(a => BitConverter.SingleToInt32Bits(DetMath.Atan2(a.y, a.x))).ToArray();
            output.WriteLine(string.Join(", ", got.Select(b => "0x" + b.ToString("X8"))));
            Assert.Equal(AimBits, got);
        }

        [Fact]
        public void Atan2_is_within_five_millionths_of_a_radian_everywhere()
        {
            float worst = 0f;
            for (int i = 0; i < 3600; i++)
            {
                double a = i * Math.PI / 1800.0 - Math.PI + 1e-4;
                foreach (float len in new[] { 0.01f, 1f, 37f, 900f })
                {
                    float y = (float)(Math.Sin(a) * len), x = (float)(Math.Cos(a) * len);
                    worst = Math.Max(worst, Math.Abs(DetMath.Atan2(y, x) - (float)Math.Atan2(y, x)));
                }
            }
            output.WriteLine($"worst error {worst:E2} radians");
            Assert.True(worst < 5e-6f, $"worst {worst}");
            Assert.Equal(0f, DetMath.Atan2(0f, 0f));
            Assert.Equal(90f, DetMath.Degrees(1f, 0f), 3);
        }

        [Fact]
        public void Pow_multiplies_the_same_way_every_time()
        {
            Assert.Equal(1f, DetMath.Pow(1.2f, 0));
            Assert.Equal(1.2f, DetMath.Pow(1.2f, 1));
            Assert.Equal(1.2f * 1.2f * 1.2f, DetMath.Pow(1.2f, 3));
            Assert.Equal(1f / (1.25f * 1.25f), DetMath.Pow(1.25f, -2));
            output.WriteLine($"1.1^10 = 0x{BitConverter.SingleToInt32Bits(DetMath.Pow(1.1f, 10)):X8}");
            Assert.Equal(0x4025FFE2, BitConverter.SingleToInt32Bits(DetMath.Pow(1.1f, 10)));
        }

        /// <summary>No platform math in the rules: a call to Math.Sin and its kin (or MathF) anywhere in sim/ is refused, so it cannot come back.</summary>
        [Fact]
        public void The_rules_call_no_platform_math()
        {
            var call = new Regex(@"(?<![A-Za-z_.])Math[F]?\s*\.\s*(Sin|Cos|Tan|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|Asinh|Acosh|Atanh|Exp|Log|Log2|Log10|Pow|Cbrt|FusedMultiplyAdd|ScaleB|ILogB)\s*\(");
            var parse = new Regex(@"\b(float|double|decimal|Single|Double)\s*\.\s*(Try)?Parse\s*\(");
            string dir = Path.Combine(Fixtures.RepoRoot, "sim");
            var found = new System.Collections.Generic.List<string>();
            foreach (var f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (f.Contains(Path.DirectorySeparatorChar + ".build" + Path.DirectorySeparatorChar) || f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
                var lines = File.ReadAllLines(f);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = lines[i];
                    int cut = code.IndexOf("//", StringComparison.Ordinal);
                    if (cut >= 0) code = code.Substring(0, cut);
                    if (call.IsMatch(code) || parse.IsMatch(code)) found.Add($"{Path.GetRelativePath(Fixtures.RepoRoot, f)}:{i + 1}: {lines[i].Trim()}");
                }
            }
            Assert.True(found.Count == 0, "platform math in the rules (use DetMath):\n" + string.Join("\n", found));
        }
    }
}
