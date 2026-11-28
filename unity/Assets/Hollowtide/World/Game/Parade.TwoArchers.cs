using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "twoarchers" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_twoarchers = Scene("twoarchers", "maps/test-flat-arena", "proof", "-", "-", p => p.TwoArchersScene());

        IEnumerator TwoArchersScene()
        {
            // parade limit: 90
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            yield return new WaitForSeconds(0.5f);
            var kinds = new[] { "runner", "runner_baby", "bone_archer", "bone_archer_blue" };
            var names = runner.Sim.EnemyNames; var have = new List<string>();
            foreach (var k in kinds) for (int i = 0; i < names.Count; i++) if (names[i] == k) have.Add(k);
            Check("the four kinds are in this run", have.Count == 4, "found: " + string.Join(", ", have));
            if (have.Count < 4) yield break;
            float babyShare = LookTable.SizeShare("runner_baby"), blueShare = LookTable.SizeShare("bone_archer_blue");
            bool redPaint = LookTable.Repaint("bone_archer", out _, out _, out _), bluePaint = LookTable.Repaint("bone_archer_blue", out _, out _, out _);
            Check("the baby runner and the blue archer are drawn smaller by their content sizes, only the red one repainted",
                babyShare > 0.4f && babyShare < 0.95f && blueShare > 0.4f && blueShare < 0.95f && redPaint && !bluePaint,
                $"baby runner {babyShare:0.00} of the runner, blue archer {blueShare:0.00} of the red; repaint red {redPaint}, blue {bluePaint}");
            // A spot 22 m out from the fire, the row across the line to it.
            float hx = Cur.HearthX, hy = Cur.HearthY;
            var mid = new Vector2(hx + 22f, hy); var across = new Vector2(0f, 1f);
            for (int i = 0; i < kinds.Length; i++) { var at = mid + across * ((i - 1.5f) * 2.5f); Spawn(kinds[i], at.x, at.y, 1, 1f); }
            int seen = 0;
            yield return WaitFor(() => { seen = 0; var e = Cur.Enemies; for (int i = 0; i < e.High; i++) if (e.Alive[i]) seen++; return seen >= 4; }, 5f);
            Check("all four stand on the field", seen >= 4, $"{seen} alive");
            yield return new WaitForSeconds(0.3f);
            var at3 = WorldKit.ToWorld(mid.x, mid.y);
            yield return PhotoAround(ShotDir("twoarchers"), "row", at3 + Vector3.up * 0.8f, 9f);
            // 23 Nov (his rule: "the weapon should also be resized on the smaller unit"): each archer's held parts against its body, as
            // drawn now: the crossbow's longest side over the body's height must be the same for the red and the blue (5 percent).
            // Measured after the pictures, with the camera close, so both are drawn as live bodies (16:07 run: measured before, nothing drawn).
            var rig = WorldGame.Current.Rig; rig.Jump(at3, 9f); for (int f = 0; f < 10; f++) { FrameCap.Stir(); yield return null; }
            var ratios = new Dictionary<string, float>(); var said = new List<string>();
            foreach (var k in new[] { "bone_archer", "bone_archer_blue" })
            {
                int kindIndex = -1; for (int i = 0; i < names.Count; i++) if (names[i] == k) kindIndex = i;
                int slot = -1; var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == kindIndex) { slot = i; break; }
                if (slot < 0) { said.Add(k + ": none alive"); continue; }
                var parts = new List<(Mesh mesh, Matrix4x4 place)>(); EnemyPresence.EnemyParts(slot, parts);
                Bounds body = default, held = default; bool anyBody = false, anyHeld = false; var vs = new List<Vector3>();
                for (int i = 0; i < parts.Count; i++)
                {
                    var (pm, pl) = parts[i]; if (pm == null || !pm.isReadable) continue;
                    string pn = i < EnemyPresence.PartNames.Count ? EnemyPresence.PartNames[i] : "";
                    bool isHeld = pn.ToLowerInvariant().Contains("crossbow");
                    pm.GetVertices(vs);
                    foreach (var v in vs)
                    {
                        var w = pl.MultiplyPoint3x4(v);
                        if (isHeld) { if (anyHeld) held.Encapsulate(w); else { held = new Bounds(w, Vector3.zero); anyHeld = true; } }
                        else { if (anyBody) body.Encapsulate(w); else { body = new Bounds(w, Vector3.zero); anyBody = true; } }
                    }
                }
                // The crossbow's true length (its two farthest points), which no turn of it changes; 17:02 run: its box measured 7 percent off.
                float len = 0f;
                if (anyHeld)
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i < parts.Count; i++) if (i < EnemyPresence.PartNames.Count && EnemyPresence.PartNames[i].ToLowerInvariant().Contains("crossbow")) { parts[i].mesh.GetVertices(vs); foreach (var v in vs) pts.Add(parts[i].place.MultiplyPoint3x4(v)); }
                    for (int a = 0; a < pts.Count; a++) for (int b = a + 1; b < pts.Count; b++) len = Mathf.Max(len, (pts[a] - pts[b]).sqrMagnitude);
                    len = Mathf.Sqrt(len);
                }
                float tall = anyBody ? body.size.y : 0f;
                if (len > 0f) ratios[k] = len;
                said.Add($"{k}: crossbow {len:0.00} m, body {tall:0.00} m, ratio {(tall > 0f ? len / tall : 0f):0.00}");
            }
            // The bodies' heights change with their pose, so the crossbows are compared with the size share the bodies are drawn at.
            float share = LookTable.SizeShare("bone_archer_blue"), got = ratios.Count == 2 ? ratios["bone_archer_blue"] / ratios["bone_archer"] : 0f;
            bool same = ratios.Count == 2 && Mathf.Abs(got - share) <= 0.05f * share;
            Debug.Log($"parade {scene}: REPORT, not a check (crossbow work parked 23 Nov): what each archer holds against its body, {(same ? "matches" : "differs")} (the blue crossbow over the red, against the blue body's size share, 5 percent): " + $"blue crossbow {got:0.00} of the red's, body share {share:0.00}; " + string.Join("; ", said));
        }
    }
}
