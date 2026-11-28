using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The tools of a maker moved from the words of its look row (dips, taps, turns, swings, spins, tips), and what one made item does to them.
    // Split out of MakerPass.cs (FTT-413, docs/design/file-split-scheme.md): no behaviour change.
    public sealed partial class MakerPass
    {
        // The local axis a part's mesh is thinnest along (a disk's axle), or fallback when it has no mesh.
        static Vector3 Thinnest(Transform part, Vector3 fallback)
        {
            var mf = part != null ? part.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return fallback;
            var s = mf.sharedMesh.bounds.size;
            return s.x <= s.y && s.x <= s.z ? Vector3.right : s.y <= s.z ? Vector3.up : Vector3.forward;
        }

        // FTT-301 (his "the machine moves at the rhythm at which it produces, one hit for each thing produced"): the tool words of a look row,
        // "dips" (the part that comes down), "dipMetres", "dipSeconds", "turns" (a name start: its wheels numbered from 1) and "swings" (a
        // balance). Nothing here knows a kind: a row that says them gets the motion. The dip is started by the rules' produced event only.
        public static int DipsStarted;   // checks: arm dips begun, one per produced event of a maker that has an arm
        public static float DipDeepest;  // checks: the deepest the arm was seen down, in metres
        public static string TipNow = "", TipKeys = "";   // checks: the arrow tip shown on the last maker with tips, and the tips its model has
        public static string TipKey(string item, string end) => item != null && end != null && item.EndsWith(end) ? item.Substring(0, item.Length - end.Length) : item;
        public static float TapNow;   // checks: how far down the last swinging part is this frame, 0 up to 1 at the bottom of its swing
        public static float ArmDepthNow, WheelAngleNow;  // checks: how far down the last arm is this frame, and the last wheel's angle
        static float[] TapDownOf(string word)
        {
            if (word == null) return null;
            var bits = word.Split(','); var list = new float[bits.Length];
            for (int i = 0; i < bits.Length; i++) float.TryParse(bits[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out list[i]);
            return list;
        }

        static void ToolParts(Maker m, string kind)
        {
            string dips = FeelKinds.Word(kind, "dips"), turns = FeelKinds.Word(kind, "turns"), swings = FeelKinds.Word(kind, "swings");
            if (dips != null) { m.Arm = Oak.Find(m.Root, dips); if (m.Arm != null) m.ArmRest = m.Arm.localPosition; }
            var row = LookTable.Building(kind);
            m.DipMetres = LookTable.F(row, "dipMetres", 0.3f); m.DipSeconds = Mathf.Max(0.1f, LookTable.F(row, "dipSeconds", 0.4f));
            if (swings != null) m.Balance = Oak.Find(m.Root, swings);
            m.DipDelay = LookTable.F(row, "dipDelay", 0f); m.Bed = LookTable.F(row, "bedMetres", 0f);
            string taps = FeelKinds.Word(kind, "taps");
            if (taps != null) { m.Tap = Oak.FindPart(m.Root, taps); if (m.Tap != null) { m.TapRest = m.Tap.localRotation; m.TapDegrees = LookTable.F(row, "tapDegrees", -35f); m.TapDelay = LookTable.F(row, "tapDelay", 0f); m.TapAxis = AxisOf(FeelKinds.Word(kind, "tapAxis")); m.TapUp = LookTable.F(row, "tapUp", 0f); m.TapDown = TapDownOf(LookTable.S(row, "tapDown")); } }
            CraneParts(m, kind);
            LaneParts(m, kind);
            OreParts(m, kind);
            string hangs = FeelKinds.Word(kind, "hangs");
            if (hangs != null) { m.Hang = Oak.Find(m.Root, hangs); if (m.Hang != null) m.HangRest = Quaternion.Inverse(m.Root.rotation) * m.Hang.rotation; m.HookDrop = LookTable.F(row, "hookDrop", 0.6f); }
            if (m.Hang == null) m.HookDrop = LookTable.F(row, "hookDrop", 0f);   // a gather machine's chute: its piece starts this far below the machine's middle (negative: above)
            m.Spot = m.Half - LookTable.F(row, "workZ", 0f);   // the one belt line works an item north (+) or south (-) of its middle: along runs 0 at the entry, 2 Half at the exit
            m.PieceWait = LookTable.F(row, "pieceSeconds", m.DipSeconds); m.HeldMax = Mathf.RoundToInt(LookTable.F(row, "mostHeld", MostHeld));   // how many pieces may be on their way at once: a fast machine needs more than a slow one, or its belt item appears with no piece near it
            ToolSpins(m, FeelKinds.Word(kind, "spins"));
            string tips = FeelKinds.Word(kind, "tips");
            if (tips != null)
            {
                m.TipEnd = FeelKinds.Word(kind, "tipEnd") ?? "";
                var all = new List<Transform>();
                foreach (var t in m.Root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(tips)) all.Add(t);
                m.Tips = all.ToArray();
            }
            ChoreoParts(m, kind);
            if (turns == null) return;
            var found = new List<Transform>();
            for (int n = 1; n < 9; n++) { var w = Oak.Find(m.Root, turns + n); if (w == null) break; found.Add(w); }
            m.Wheels = found.ToArray();
        }

        // "spins": "partname:degrees a second, partname:degrees a second" (a part that is not found is left out).
        static void ToolSpins(Maker m, string word)
        {
            if (word == null) return;
            var parts = new List<Transform>(); var rates = new List<float>();
            foreach (var one in word.Split(','))
            {
                var bits = one.Trim().Split(':');
                var t = Oak.Find(m.Root, bits[0]);
                if (t == null || bits.Length < 2 || !float.TryParse(bits[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float rate)) continue;
                parts.Add(t); rates.Add(rate);
            }
            m.Spins = parts.ToArray(); m.SpinRates = rates.ToArray(); m.SpinAngles = new float[parts.Count];
        }

        // The tip shown is the one named by the item last made: the item's name without its end ("stone_arrow" with end "_arrow" shows "stone").
        static void ToolTip(Maker m)
        {
            if (m.Tips == null || m.Tips.Length == 0) return;
            var keys = new List<string>();
            foreach (var t in m.Tips) { string key = t.name.Substring(t.name.LastIndexOf('_') + 1); keys.Add(key); t.gameObject.SetActive(m.Tip != null && key == m.Tip); }
            TipNow = m.Tip ?? ""; TipKeys = string.Join(",", keys);
        }

        static void ToolMotion(Maker m, bool working, float dt)
        {
            m.DipClock += dt;
            if (m.Arm != null && m.Fl == null)
            {
                float down = Mathf.Sin(Mathf.PI * Mathf.Clamp01((m.DipClock - m.DipDelay) / m.DipSeconds));   // up, down, up again in DipSeconds
                m.Arm.localPosition = m.ArmRest - Vector3.up * (m.DipMetres * down);
                DipDeepest = Mathf.Max(DipDeepest, m.DipMetres * down);
                ArmDepthNow = m.DipMetres * down;
            }
            if (m.Tap != null && m.Fl == null && m.TapUp != 0f)
            {
                // FTT-367 (his words: the tool goes up, smashes down, goes up again, one smash for each thing the rules gather): raised at rest, down fast, back up slowly.
                float u = Mathf.Clamp01((m.DipClock - m.TapDelay) / m.DipSeconds), shape = u < 0.3f ? Ease(u / 0.3f) : 1f - Ease((u - 0.3f) / 0.7f);
                int size = FeelHooks.NodeSize(m.Node);
                float bottom = m.TapDown != null && size < m.TapDown.Length ? m.TapDown[size] : 0f;
                TapNow = shape;
                m.Tap.localRotation = m.TapRest * Quaternion.AngleAxis(Mathf.Lerp(m.TapUp, bottom, shape), m.TapAxis);
            }
            else if (m.Tap != null && m.Fl == null) { TapNow = Mathf.Sin(Mathf.PI * Mathf.Clamp01((m.DipClock - m.TapDelay) / m.DipSeconds)); m.Tap.localRotation = m.TapRest * Quaternion.AngleAxis(m.TapDegrees * TapNow, m.TapAxis); }
            if (m.Cr != null) CraneMotion(m, dt);
            if (m.Lt != null) LaneMotion(m, working, dt);
            if (m.Hang != null) m.Hang.rotation = m.Root.rotation * m.HangRest;   // the line swings with the rod and stays hanging straight down
            if (m.Spins != null) for (int n = 0; n < m.Spins.Length; n++) { if (working) m.SpinAngles[n] = Mathf.Repeat(m.SpinAngles[n] + m.SpinRates[n] * dt, 360f); m.Spins[n].localRotation = Quaternion.AngleAxis(m.SpinAngles[n], Vector3.right); }
            ToolTip(m);
            if (m.Wheels == null && m.Balance == null) return;
            if (working) m.ToolAngle += 92f * dt;   // only while it works: a stalled machine stands still
            WheelAngleNow = m.ToolAngle;
            for (int n = 0; m.Wheels != null && n < m.Wheels.Length; n++) m.Wheels[n].localRotation = Quaternion.AngleAxis((n == 1 ? -1f : 1f) * m.ToolAngle, Vector3.right);
            if (m.Balance != null) m.Balance.localRotation = Quaternion.AngleAxis(63f * Mathf.Sin(m.ToolAngle * Mathf.Deg2Rad * 2f * 1.2f / 1.6f), Vector3.up);
        }

        void Spin(Maker m, bool working, float dt)
        {
            if (m.Spinner == null) return;
            float fast = m.How == "wheel" ? WheelFast : FastSpin;
            m.SpinAngle = Mathf.Repeat(m.SpinAngle + (working ? fast : IdleSpin) * dt, 360f);
            m.Spinner.localRotation = Quaternion.AngleAxis(m.SpinAngle, m.SpinAxis);
        }

        // What a made item does to the tools: the arm comes down once for each thing the rules made (a choreographed maker plays its own press), the sign takes its tip.
        public static readonly System.Collections.Generic.Dictionary<int, int> HitsBy = new System.Collections.Generic.Dictionary<int, int>();   // checks: tool hits begun, by building id (the abbey has camps and mines of its own: a scene counts only its own)
        static void NoteMade(Maker m, int building, string item)
        {
            if ((m.Arm != null || m.Tap != null || m.Lt != null) && m.Fl == null) { m.DipClock = 0f; DipsStarted++; HitsBy[building] = (HitsBy.TryGetValue(building, out int h) ? h : 0) + 1; }
            if (m.Tips != null && item != null) m.Tip = TipKey(item, m.TipEnd);
        }
    }
}
