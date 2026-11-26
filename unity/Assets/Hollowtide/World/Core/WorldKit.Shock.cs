#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The shock's body look, shared by every drawer that tints a monster (26 Nov, FTT-250 and shock-body-look, art's shock.json): while a
    // lightning stun runs (the rules' Effects.Shocked) the body flickers a flat bright then a flat dark every flip and jitters stiffly;
    // when a full shock (silver) ends it is sooty and fades back over sootSeconds; the short jolt (copper) leaves no soot. A drawer asks
    // ShockLevel for the colour to multiply its body by (0 = its own), ShockShake for the offset in metres. Numbers: the look table's
    // "shock" block (WorldGame.Shock.cs draws the glow, bolts and sparks from the same block). No kind is named here.
    public static partial class WorldKit
    {
        public const int ShockSootSteps = 3;   // a drawer that cannot take any colour (a material per tint) gets the soot in this many steps
        public const int ShockBright = 1, ShockDark = 2, ShockSoot = 3;   // levels from ShockLevel: 0 none, 1 bright, 2 dark, 3.. soot (3 the darkest)
        const int Bodies = 8192;
        static readonly float[] shockSince = new float[Bodies], shockUntil = new float[Bodies];
        static readonly bool[] shockJolt = new bool[Bodies];

        public static System.Func<int, bool>? JoltItem;   // set by the world: is this ammo item's stun the short jolt (item index, -1 none)
        public static bool IsJolt(int item) => item >= 0 && JoltItem != null && JoltItem(item);

        struct ShockNumbers { public float Flip, SootSeconds, Metres, Hz, Stiff; public Color Bright, Dark, Soot; }
        static ShockNumbers numbers; static bool numbersRead;
        static ShockNumbers Numbers()
        {
            if (numbersRead) return numbers;
            var look = LookTable.Section("shock");
            var body = look?["body"]; var shake = look?["shake"];
            float Strength(string key, float or) => LookTable.F(body, key, or);
            Color Times(string colourKey, string strengthKey, Color or, float orStrength) { var c = LookTable.Colour(body?[colourKey], or); float k = Strength(strengthKey, orStrength); return new Color(c.r * k, c.g * k, c.b * k, 1f); }
            numbers = new ShockNumbers
            {
                Flip = Mathf.Max(0.02f, Strength("flipSeconds", 0.07f)),
                Bright = Times("bright", "brightStrength", new Color(0.86f, 0.97f, 1f), 2.2f),
                Dark = Times("dark", "darkStrength", new Color(0.06f, 0.08f, 0.22f), 1f),
                Soot = LookTable.Colour(body?["soot"], new Color(0.16f, 0.15f, 0.15f)),
                SootSeconds = LookTable.F(look?["after"], "sootSeconds", 1f),
                Metres = LookTable.F(shake, "metres", 0.05f), Hz = LookTable.F(shake, "hz", 28f), Stiff = LookTable.F(shake, "stiff", 1.06f),
            };
            numbersRead = true; return numbers;
        }

        // Which look this body has now: 0 its own, ShockBright or ShockDark while shocked, then ShockSoot (darkest) up to
        // ShockSoot + ShockSootSteps - 1 (lightest) while the soot fades. key is the body's slot; fx the effect bits; jolt whether the
        // stun's ammo is the short one (no soot afterwards); now the clock the drawer uses.
        public static int ShockLevel(int key, byte fx, bool jolt, float now)
        {
            if (key < 0 || key >= Bodies) return 0;
            var n = Numbers();
            if ((fx & (byte)Hollowtide.Core.Effects.Shocked) != 0)
            {
                if (now - shockUntil[key] > 0.25f) shockSince[key] = now;   // a fresh stun starts bright
                shockUntil[key] = now; shockJolt[key] = jolt;
                return (int)((now - shockSince[key]) / n.Flip) % 2 == 0 ? ShockBright : ShockDark;
            }
            if (shockUntil[key] <= 0f || shockJolt[key]) return 0;
            float since = now - shockUntil[key];
            if (since >= n.SootSeconds) { shockUntil[key] = 0f; return 0; }
            int step = Mathf.Min(ShockSootSteps - 1, (int)(since / n.SootSeconds * ShockSootSteps));
            return ShockSoot + step;
        }

        // The colour to multiply a body by at that level (white for 0). Soot fades from its dark colour to white across the steps.
        public static Color ShockColour(int level)
        {
            if (level <= 0) return Color.white;
            var n = Numbers();
            if (level == ShockBright) return n.Bright;
            if (level == ShockDark) return n.Dark;
            float back = (level - ShockSoot + 0.5f) / ShockSootSteps;
            return Color.Lerp(n.Soot, Color.white, back);
        }

        // What a drawer does for one body in one call: the colour to multiply it by (its own tint colour when not shocked or just hit), the
        // tint index for a drawer with a material per tint (bright: white, dark and soot: blue), and the stiff shake added to its place.
        public static Color ShockApply(int key, byte fx, int shockItem, float now, bool flashing, Color own, ref int tint, ref Vector3 pos, float height)
        {
            int level = ShockLevel(key, fx, IsJolt(shockItem), now);
            if (level == 0) return own;
            pos += ShockShake(key, fx, height, now);
            if (flashing) return own;
            tint = level == ShockBright ? 1 : 3;
            return ShockColour(level);
        }

        // The stiff jitter while shocked: a sideways offset of metres times the body's height, hz times a second, else zero.
        public static Vector3 ShockShake(int key, byte fx, float height, float now)
        {
            if ((fx & (byte)Hollowtide.Core.Effects.Shocked) == 0) return Vector3.zero;
            var n = Numbers();
            float phase = now * n.Hz * 2f * Mathf.PI;
            return new Vector3(Mathf.Sin(phase + key), 0f, Mathf.Cos(phase * 0.83f + key * 1.7f)) * n.Metres * height;
        }
    }
}
