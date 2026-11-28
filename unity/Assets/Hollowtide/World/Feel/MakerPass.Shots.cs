using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The pictures a proof run takes of one maker kind (-makershots): entering, at work, made, leaving.
    // Split out of MakerPass.cs (FTT-413, docs/design/file-split-scheme.md): no behaviour change.
    public sealed partial class MakerPass
    {
        void Shots(Maker m, float spot, float exit)
        {
            // A maker with a spinning part takes one more picture about 0.3 s after the at-work one, so the two
            // show it turning. The saw blade has 12 teeth, 30 degrees apart, and at full speed 0.3 s is exactly two
            // teeth on, which would look the same: so it waits for a frame half a tooth off (up to 0.3 s more).
            if (secondFrom >= 0f && m.Spinner != null && Time.time >= secondFrom)
            {
                float turned = Mathf.Repeat(m.SpinAngle - firstAngle, 30f);
                if ((turned > 8f && turned < 22f) || Time.time >= secondFrom + 0.3f)
                {
                    Shot("2b-at-work-later", false);
                    Debug.Log($"maker spin: {m.Kind} turned {Mathf.Repeat(m.SpinAngle - firstAngle, 360f):F0} degrees between the at-work pictures, about local {(m.SpinAxis == Vector3.forward ? "z" : m.SpinAxis == Vector3.up ? "y" : "x")}");
                    secondFrom = -1f;
                }
            }
            if (shotsTaken >= 4) return;
            if (watched == null || !m.Pieces.Contains(watched))
            {
                if (shotsTaken != 0) return;
                foreach (var p in m.Pieces) if (!p.Made) { watched = p; break; }
                if (watched == null) return;
            }
            WorldGame.LookAt = new Vector2(m.Root.position.x, m.Root.position.z);
            WorldGame.LookDistance = 9f;
            var w = watched;
            if (shotsTaken == 0 && !w.Made && w.Along >= 0.3f) Shot("1-entering");
            else if (shotsTaken == 1 && !w.Made && AtWork(m, w, spot))
            {
                Shot("2-at-work");
                if (m.Spinner != null) { secondFrom = Time.time + 0.3f; firstAngle = m.SpinAngle; }
            }
            else if (shotsTaken == 2 && w.Made && w.Along - w.MadeAt > 0.15f) Shot("3-made");
            else if (shotsTaken == 3 && w.Made && exit - w.Along < 0.25f) Shot("4-leaving");
        }

        // The second picture: at the blade, half way through the fire or the vise, half gone under the dome.
        static bool AtWork(Maker m, Piece w, float spot)
        {
            switch (m.How)
            {
                case "saw": return w.Split;   // just cut: 2b, 0.3 s on, shows the halves further apart
                case "kiln": return w.Along >= spot - DomeReach / 2f;
                case "wheel": return w.Work >= 0.4f;
                default: return w.Work >= WorkSeconds / 2f;
            }
        }

        void Shot(string name, bool counts = true)
        {
            string file = shotKind + "-r" + shotTurn + "-" + name;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotFolder, file + ".png"));
            Debug.Log("maker shot: " + file + " at " + Time.time.ToString("F2"));
            if (counts) shotsTaken++;
        }
    }
}
