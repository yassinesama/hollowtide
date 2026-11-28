using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-372 (his words 27 Nov: "buildings and belts are one system"): a refiner with two lanes (art's *_lanes models) has its tools in pairs, one per lane, named
    // <model>_<word>_1 and <model>_<word>_2 (arm_1, blade_2, stamp_1, press_2, hammer_1, feather_2, tread_1, wheel_2 ...). The row's "laneTools" block says what each word does:
    //   FTT-372, the one belt line (art2's <kind>_line models, parts named <model>_<word>): each entry is "word:amount:axis", axis x, y or z of the part's own frame (default x);
    //   slide:  "word:metres:axis, ..."   slides that far (signed) along its local axis for each item made (the saw arm, the mason's stamp, the arrow maker's press), then back up;
    //   swing:  "word:degrees, ..."  swings about its local x that far for each item made (the forge's hammer);
    //   spin:   "word:degrees a second, ..."  turns about its local x while the machine works (blades, wheels, feathers);
    //   scroll: "word:speed"         runs its band's picture along the way the items ride while the machine works (the treads).
    // Lane one moves with the rules' work. Lane two stays idle until the picture says its own state (asked of core: lane two's progress and stall).
    // Nothing here names a kind: the words are the row's.
    public sealed partial class MakerPass
    {
        sealed class LaneTool
        {
            public Transform Part; public string How; public float Amount, Angle; public Vector3 Axis;
            public Vector3 RestPos; public Quaternion RestTurn; public Material Band;
        }

        public static float LaneSlideRow;   // checks: the longest slide the row asks for, metres
        public static int LaneToolsFound, LaneToolsMoved;   // checks: lane tools found on makers, and lane tools moved this frame

        static void LaneParts(Maker m, string kind)
        {
            var block = LookTable.Building(kind)?["laneTools"];
            if (block == null) return;
            var list = new List<LaneTool>();
            foreach (var how in new[] { "slide", "swing", "spin", "scroll" })
                foreach (var one in (LookTable.S(block, how) ?? "").Split(','))
                {
                    var bits = one.Trim().Split(':');
                    if (bits.Length < 2 || !float.TryParse(bits[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float amount)) continue;
                    var axis = bits.Length > 2 && bits[2] == "z" ? Vector3.forward : bits.Length > 2 && bits[2] == "y" ? Vector3.up : Vector3.right;   // "word:amount:axis", the part's own local axis (default x)
                    var part = LanePart(m.Root, bits[0], 0);   // the one belt line has one lane (lane 0: _<word>); the two-lane models' lane one is _<word>_1
                    if (part == null) continue;
                    var tool = new LaneTool { Part = part, How = how, Amount = amount, RestPos = part.localPosition, RestTurn = part.localRotation, Axis = axis };
                    if (how == "scroll") { var r = part.GetComponentInChildren<Renderer>(); if (r != null) tool.Band = r.material; }
                    if (how == "slide") LaneSlideRow = Mathf.Max(LaneSlideRow, Mathf.Abs(amount));
                    list.Add(tool);
                }
            if (list.Count > 0) { m.Lt = list; LaneToolsFound += list.Count; }
        }

        // The part of a lane: the one whose name ends with _<word>_<lane>, in any step of the model.
        static Transform LanePart(Transform root, string word, int lane)
        {
            string end = lane == 0 ? "_" + word : "_" + word + "_" + lane;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith(end)) return t;
            return null;
        }

        static void LaneMotion(Maker m, bool working, float dt)
        {
            float down = Mathf.Sin(Mathf.PI * Mathf.Clamp01(m.DipClock / m.DipSeconds));   // down and back up in DipSeconds after each item made
            LaneToolsMoved = 0; float deep = 0f; bool wheel = false;
            foreach (var t in m.Lt)
            {
                if (t.Part == null) continue;
                switch (t.How)
                {
                    case "slide": t.Part.localPosition = t.RestPos + t.Axis * (t.Amount * down); deep = Mathf.Max(deep, Mathf.Abs(t.Amount * down)); break;   // signed: along its local axis, then back
                    case "swing": t.Part.localRotation = t.RestTurn * Quaternion.AngleAxis(t.Amount * down, t.Axis); break;
                    case "spin": if (working) t.Angle = Mathf.Repeat(t.Angle + t.Amount * dt, 360f); t.Part.localRotation = t.RestTurn * Quaternion.AngleAxis(t.Angle, t.Axis); if (!wheel) { WheelAngleNow = t.Angle; wheel = true; } break;
                    case "scroll": if (working && t.Band != null) { var off = t.Band.mainTextureOffset; off.y = Mathf.Repeat(off.y + t.Amount * dt, 1f); t.Band.mainTextureOffset = off; } break;
                }
                LaneToolsMoved++;
            }
            ArmDepthNow = deep; DipDeepest = Mathf.Max(DipDeepest, deep);   // the checks of the sawmill scene read these for the one belt line too
        }
    }
}
