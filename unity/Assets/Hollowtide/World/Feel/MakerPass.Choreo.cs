using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-328 (27 Nov, his "one wood cut into all its sticks, one stone into all its heads, sticks and heads meet as rows under the press in one
    // beat, then the feather"): a maker whose look row has a "choreo" block plays one whole cycle of its work from the RULES' own progress toward
    // the next item (0 to 1), never from a timer of its own: so a stalled maker stands still halfway, and the press, the head drop and the sticks
    // reaching the press are the same moment by construction.
    //   0 to 0.25   the stick blades (the row's "cuts" of them) spin, the wood is cut into as many sticks as the craft makes arrows, the
    //               sticks part into a row; the hammer comes down on the stone (0.12 to 0.26).
    //   0.25 to 0.55  the sticks ride to the press; the heads, as many, fall as a row: along the upper line, down the chute, onto the bed. Both
    //               arrive at the press at 0.55.
    //   0.55 to 0.70  the press comes down (lowest at 0.625) and fixes the heads on the sticks (a stick with its head replaces the two).
    //   0.70 to 0.97  the sticks with their heads ride on to the feather wheel, which turns only now.
    // The number of arrows a craft makes is read from the rules' recipes of the kind. Every number but that is a word of the row's "choreo"
    // block (the parts, the places along the model's z, the heights). No kind is named here.
    public sealed partial class MakerPass
    {
        public static int PressesStarted;   // checks: presses begun, one for each craft (a craft makes Batch arrows)
        public static int BatchShown;       // checks: the arrows a craft makes, as read from the rules
        public static float PressDepthNow;  // checks: how far down the last choreographed press is
        public static float StickPressGap = -1f, HeadPressGap = -1f, PressBottomAt = -1f;   // checks: at the press's lowest, how far the sticks and the heads were from the press place (metres), and the progress it was at

        sealed class Choreo
        {
            public int Count;
            public Transform Blade, Model; public Transform[] Blades;
            public Transform[] Sticks, Heads, Both;
            public float StickZ, HammerZ, PressZ, FeatherZ, UpperY, ChuteY, BedY, ChuteFrom, ChuteTo, Spread, BladeRate, FeatherRate;
            public Transform Feather; public float BladeAngle, FeatherAngle;
            public bool Pressed;   // this cycle's press has started (counted once)
            public float LastProgress;
        }

        static int BatchOf(string kind)
        {
            var real = SimRunner.Instance != null ? SimRunner.Instance.Sim as RealSim : null;
            if (real == null || real.Sim == null || kind == null) return 1;
            var names = real.BuildingNames; var kinds = real.Sim.Content.Tables.Buildings;
            for (int i = 0; i < names.Count && i < kinds.Count; i++)
            {
                if (names[i] != kind) continue;
                int best = 1;
                foreach (var r in kinds[i].Recipes) { int sum = 0; foreach (var c in r.OutCount) sum += c; best = Mathf.Max(best, sum); }
                return Mathf.Clamp(best, 1, 6);
            }
            return 1;
        }

        static Transform[] Row(Transform root, string part, int count, Color tint)
        {
            var all = new Transform[count];
            if (part == null) return all;
            for (int i = 0; i < count; i++)
            {
                var go = Oak.Make(root, part);
                if (go == null) continue;
                // the riding props come in one neutral grey for world to tint (art, FTT-299)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = Oak.Palette(tint);
                all[i] = go.transform; go.SetActive(false);
            }
            return all;
        }

        // Called once when a maker is first seen (ToolParts): reads the row's choreo block and makes the rows of sticks and heads.
        static void ChoreoParts(Maker m, string kind)
        {
            var c = LookTable.Building(kind)?["choreo"];
            if (c == null) return;
            var ch = new Choreo { Count = BatchOf(kind) };
            ch.StickZ = LookTable.F(c, "stickZ", -0.5f); ch.HammerZ = LookTable.F(c, "hammerZ", -0.5f); ch.PressZ = LookTable.F(c, "pressZ", 0.4f); ch.FeatherZ = LookTable.F(c, "featherZ", 0.7f);
            ch.UpperY = LookTable.F(c, "upperY", 1.2f); ch.ChuteY = LookTable.F(c, "chuteY", 0.9f); ch.BedY = LookTable.F(c, "bedY", 0.5f); ch.Spread = LookTable.F(c, "spread", 0.13f);
            if (!LookTable.Pair(c, "chute", out ch.ChuteFrom, out ch.ChuteTo)) { ch.ChuteFrom = 0.1f; ch.ChuteTo = 0.3f; }
            ch.BladeRate = LookTable.F(c, "bladeSpin", 500f); ch.FeatherRate = LookTable.F(c, "featherSpin", 170f);
            ch.Blade = Oak.Find(m.Root, LookTable.S(c, "blade") ?? "");
            ch.Model = ch.Blade != null && ch.Blade.parent != null ? ch.Blade.parent : m.Root;   // the model's own frame (it may be turned: the row's turnModel): the pieces live in it
            ch.Feather = Oak.Find(m.Root, LookTable.S(c, "feather") ?? "");
            int cuts = Mathf.Max(1, Mathf.RoundToInt(LookTable.F(c, "cuts", 3f)));
            ch.Blades = new Transform[cuts];
            for (int i = 0; i < cuts; i++)
            {
                if (ch.Blade == null) break;
                if (i == 0) { ch.Blades[0] = ch.Blade; continue; }
                var clone = Object.Instantiate(ch.Blade.gameObject, ch.Blade.parent, false);
                clone.name = ch.Blade.name + "_cut" + i;
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;   // a copy of a batched renderer is born switched off: the batcher takes it again
                ch.Blades[i] = clone.transform;
            }
            for (int i = 0; i < cuts; i++) if (ch.Blades[i] != null) { var p = ch.Blades[i].localPosition; ch.Blades[i].localPosition = new Vector3((i - (cuts - 1) / 2f) * ch.Spread * 2f, p.y, p.z); }
            ch.Sticks = Row(ch.Model, LookTable.S(c, "stick"), ch.Count, LookTable.Colour(c, "stickTint", Color.white));
            ch.Heads = Row(ch.Model, LookTable.S(c, "head"), ch.Count, LookTable.Colour(c, "headTint", Color.white));
            ch.Both = Row(ch.Model, LookTable.S(c, "both"), ch.Count, LookTable.Colour(c, "stickTint", Color.white));
            BatchShown = ch.Count;
            m.Fl = ch;
        }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float Within(float p, float from, float to) => Mathf.Clamp01((p - from) / (to - from));

        // (the step check is told where each shown piece of a row is, so the arrow made at the end appears where the sticks were: its neighbour a frame before)
        static void Show(Transform[] row, bool on)
        {
            foreach (var t in row)
            {
                if (t == null) continue;
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                if (on) StepNote(t.position, "choreo " + t.name);
            }
        }
        static void PutRow(Transform[] row, float z, float y, float spread, float together = 1f)
        {
            for (int i = 0; i < row.Length; i++) if (row[i] != null) row[i].localPosition = new Vector3((i - (row.Length - 1) / 2f) * spread * together, y, z);
        }

        // One frame of a choreographed cycle: everything placed from the rules' progress.
        static void ChoreoMotion(Maker m, float dt)
        {
            var c = m.Fl;
            float p = m.Progress;
            bool going = p > 0.002f && m.InView;   // up to and including 1: the last tick of a cycle, when the arrow is made and appears, keeps the sticks in view
            if (p < c.LastProgress - 0.3f) c.Pressed = false;   // the next cycle began
            c.LastProgress = p;
            bool spinning = going && m.Stall == "";

            ChoreoTools(m, c, p, going, spinning, dt);
            ChoreoRows(m, c, p, going);
        }

        // The moving tools of a cycle: blades, feather wheel, hammer and press, each at its stretch of the progress.
        static void ChoreoTools(Maker m, Choreo c, float p, bool going, bool spinning, float dt)
        {
            // the stick blades: they turn while the wood is cut
            bool cutting = spinning && p < 0.25f;
            c.BladeAngle = cutting ? Mathf.Repeat(c.BladeAngle + c.BladeRate * dt, 360f) : c.BladeAngle;
            foreach (var b in c.Blades) if (b != null) b.localRotation = Quaternion.AngleAxis(c.BladeAngle, Vector3.right);
            // the feather wheel: only after the press
            bool feathering = spinning && p >= 0.7f;
            c.FeatherAngle = feathering ? Mathf.Repeat(c.FeatherAngle + c.FeatherRate * dt, 360f) : c.FeatherAngle;
            if (c.Feather != null) c.Feather.localRotation = Quaternion.AngleAxis(c.FeatherAngle, Vector3.right);

            // the hammer comes down on the stone once, early
            if (m.Tap != null) m.Tap.localRotation = m.TapRest * Quaternion.AngleAxis(m.TapDegrees * Mathf.Sin(Mathf.PI * Within(p, 0.12f, 0.26f)), Vector3.right);

            // the press: down and up between 0.55 and 0.70
            float down = Mathf.Sin(Mathf.PI * Within(p, 0.55f, 0.70f));
            if (m.Arm != null) m.Arm.localPosition = m.ArmRest - Vector3.up * (m.DipMetres * down);
            PressDepthNow = m.DipMetres * down; ArmDepthNow = PressDepthNow; DipDeepest = Mathf.Max(DipDeepest, PressDepthNow);
            if (going && p >= 0.55f && !c.Pressed) { c.Pressed = true; PressesStarted++; DipsStarted++; }
        }

        // The rows of sticks, heads and sticks with heads, placed from the progress.
        static void ChoreoRows(Maker m, Choreo c, float p, bool going)
        {
            if (!going) { Show(c.Sticks, false); Show(c.Heads, false); Show(c.Both, false); return; }

            float bedLift = c.BedY + 0.02f;
            // the sticks: a bundle at the blades, parted into a row as it is cut, then riding to the press
            float stickZ = Mathf.Lerp(c.StickZ, c.PressZ, Ease(Within(p, 0.25f, 0.55f)));
            // the heads: hammered at the upper line at 0.26, along it to the chute, down the chute, onto the bed at the press
            float headZ, headY;
            float along = Ease(Within(p, 0.26f, 0.38f)), fall = Ease(Within(p, 0.38f, 0.5f)), land = Ease(Within(p, 0.5f, 0.55f));
            if (p < 0.38f) { headZ = Mathf.Lerp(c.HammerZ, c.ChuteFrom, along); headY = c.UpperY; }
            else if (p < 0.5f) { headZ = Mathf.Lerp(c.ChuteFrom, c.ChuteTo, fall); headY = Mathf.Lerp(c.UpperY, c.ChuteY, fall); }
            else { headZ = Mathf.Lerp(c.ChuteTo, c.PressZ, land); headY = Mathf.Lerp(c.ChuteY, bedLift + 0.03f, land); }
            bool pressed = p >= 0.625f;   // at the bottom of the press the heads are fixed on the sticks
            if (!pressed)
            {
                PutRow(c.Sticks, stickZ, bedLift, c.Spread, 1f - 0.6f * (1f - Ease(Within(p, 0.02f, 0.25f))));   // a tight bundle opening into the row as it is cut
                PutRow(c.Heads, headZ, headY, c.Spread);
                Show(c.Sticks, p > 0.02f); Show(c.Heads, p >= 0.26f); Show(c.Both, false);
                if (p >= 0.5f) { StickPressGap = Mathf.Abs(stickZ - c.PressZ); HeadPressGap = Mathf.Abs(headZ - c.PressZ); PressBottomAt = p; }
            }
            else
            {
                // to the feather wheel, then on to the out edge (the model's flow is +z after the turn), where the made arrows take their place
                float bothZ = p < 0.85f ? Mathf.Lerp(c.PressZ, c.FeatherZ, Ease(Within(p, 0.70f, 0.85f))) : Mathf.Lerp(c.FeatherZ, m.Half, Ease(Within(p, 0.85f, 1f)));
                PutRow(c.Both, bothZ, bedLift, c.Spread);
                Show(c.Sticks, false); Show(c.Heads, false); Show(c.Both, true);
            }
        }

        // An arrow whose belt item has appeared goes a moment later.
        void ChoreoLeave(Maker m)
        {
            for (int n = m.Pieces.Count - 1; n >= 0; n--)
            {
                var q = m.Pieces[n];
                if (q.LeaveAt <= 0f) continue;
                if (Time.time < q.LeaveAt) { BothFrames++; continue; }
                if (q == watched) watched = null;
                Drop(q); m.Pieces.RemoveAt(n);
            }
        }

        // The craft's arrows, side by side at the out edge in the row the sticks were in, each waiting there until the sim puts its own item on the
        // belt (ItemOut): then it is gone and the belt item stands where it was. Nothing rides out over a hiding belt item, so nothing pops.
        void ChoreoMade(Maker m, string item)
        {
            var c = m.Fl;
            int held = 0; foreach (var p in m.Pieces) if (p.Made && p.Held) held++;
            if (held >= c.Count * 2) return;
            for (int i = 0; i < c.Count; i++)
            {
                var a = Make(item, 1f);
                if (a == null) continue;
                m.Pieces.Add(new Piece { A = a, Item = item, Made = true, Held = true, Along = m.Half * 2f, MadeAt = m.Half, Side = (i - (c.Count - 1) / 2f) * c.Spread });
            }
        }

        // The place along the way out where a made arrow starts: from the feather wheel, so it does not go back to the middle first.
        static float FeatherAlong(Maker m)
        {
            if (m.Fl == null) return 0f;
            return m.Fl.FeatherZ * Vector3.Dot(m.Fl.Model.forward, m.OutDir);
        }
    }
}
