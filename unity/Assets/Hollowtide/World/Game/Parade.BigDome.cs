using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "bigdome" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_bigdome = Scene("bigdome", "maps/test-flat-arena", "proof", "-", "-", p => p.BigDomeScene());

        // 19 Nov (sim rules 49, Yassine: a transparent light blue dome with a small rise): a shield husk and runners walk at an arrow
        // tower; the dome rises (pictured), arrows stop on it (pictured, counted from Bounced on a sheltering monster).
        // FTT-326 (26 Nov, his "the giant shield is kind of useless; dome two to three times wider so many monsters are protected"): two giants
        // side by side with a pack of husks gathered between them. The drawn dome must be as wide as the rules' radius says (the row's
        // domeRadiusTiles, never a size typed in the drawing), the pack stands under the two domes, and the pictures show it from four sides.
        IEnumerator BigDomeScene()
        {
            string dir = ShotDir("bigdome");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            float radius = 0f;
            if (runner.Sim is RealSim rsim && rsim.Sim != null) { var kinds = rsim.Sim.Content.Tables.Enemies; for (int i = 0; i < kinds.Count; i++) if (runner.Sim.EnemyNames[i] == "shield_husk" && kinds[i] is Hollowtide.Game.GameEnemyKind g) radius = g.DomeRadius; }
            float gap = Mathf.Max(radius, 4f) * 1.5f;   // the two giants a radius and a half apart each side of the middle: their domes overlap over the pack
            float y = hy - 24f;
            Spawn("shield_husk", hx - gap / 2f, y, 1, 1f);
            Spawn("shield_husk", hx + gap / 2f, y, 1, 1f);
            Spawn("husk", hx, y - 1f, 14, 1f);
            yield return WaitFor(() => WorldGame.Current.DomesShown >= 2, 30f);
            yield return new WaitForSeconds(3f);   // the domes steady and the pack gathers under them
            Time.timeScale = 0f;
            float wide = WorldGame.Current.DomeWidthDrawn;
            Check("the drawn dome is as wide as the rules' radius says", radius > 0f && Mathf.Abs(wide - radius * 2f) < radius * 2f * 0.08f, $"drawn {wide:0.0} m across, rules radius {radius:0.0} m (so {radius * 2f:0.0} m across)");
            // the pack under the domes, read from the rules' picture
            var en = Cur.Enemies; var names = runner.Sim.EnemyNames;
            var holders = new List<Vector2>(); int packTotal = 0, packUnder = 0;
            for (int i = 0; i < en.High; i++) if (en.Alive[i] && names[en.Kind[i]] == "shield_husk") holders.Add(new Vector2(en.X[i], en.Y[i]));
            for (int i = 0; i < en.High; i++)
                if (en.Alive[i] && names[en.Kind[i]] == "husk")
                {
                    packTotal++;
                    foreach (var h in holders) if (Vector2.Distance(h, new Vector2(en.X[i], en.Y[i])) <= radius) { packUnder++; break; }
                }
            Check("two giants hold two domes with the pack under them", holders.Count == 2 && packTotal >= 10 && packUnder >= packTotal * 0.6f, $"{holders.Count} giants, {packUnder} of {packTotal} husks inside a dome, radius {radius:0.0} m");
            var mid = holders.Count == 2 ? (holders[0] + holders[1]) / 2f : new Vector2(hx, y);
            yield return PhotoAround(dir, "1-two-domes", WorldKit.ToWorld(mid.x, mid.y, 1.5f), radius * 4.5f);
            Time.timeScale = 1f;
        }
    }
}
