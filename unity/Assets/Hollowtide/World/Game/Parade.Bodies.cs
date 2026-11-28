using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "bodies" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_bodies = Scene("bodies", "maps/test-flat-arena", "-", "-", "-", p => p.Bodies());

        IEnumerator Bodies()
        {
            // Every building kind the sim knows has a model of its own, never the plain box (the sweep of 12 Nov: a check that
            // covers every kind, not only those a test map happens to build).
            var bnames = runner.Sim.BuildingNames; var boxed = new List<string>();
            for (int i = 0; i < bnames.Count; i++) if (!WorldGame.Current.Buildings.HasModel(bnames[i])) boxed.Add(bnames[i]);
            Check("building models", boxed.Count == 0, $"{bnames.Count - boxed.Count} of {bnames.Count} building kinds have a model{(boxed.Count > 0 ? ", a box for: " + string.Join(", ", boxed) : "")}");
            var names = runner.Sim.EnemyNames;
            for (int i = 0; i < names.Count; i++) Spawn(names[i], -20f + (i % 6) * 8f, 6f + (i / 6) * 8f, 1, 0.5f);
            // Then the game stops, so none is shot dead before it is measured (first run: the hero killed the fire elemental).
            yield return new WaitForSeconds(0.4f);
            Send(new SetSpeed { speed = 0 }, "pause");
            yield return new WaitForSeconds(2f);
            var c = Cur; var e = c.Enemies;
            var done = new HashSet<int>();
            for (int s = 0; s < e.High; s++)
            {
                if (!e.Alive[s] || e.Kind[s] >= names.Count || !done.Add(e.Kind[s])) continue;
                string kind = names[e.Kind[s]];
                var box = BodyPicks.EnemyBox(s);
                if (!box.HasValue) { Check("body " + kind, false, "no body box (not drawn, cannot be picked, bar at a guess)"); continue; }
                var b = box.Value;
                float floor = Ground.At(e.X[s], e.Y[s]);
                bool flies = b.min.y - floor > 0.6f;
                var bar = new BarLayer.KindBar { Top = 2.4f, Width = 1f };
                var at = BarLayer.BarPoint(s, e.X[s], e.Y[s], ref bar);
                float gap = at.y - b.max.y;
                bool tall = b.size.y > 0.3f && b.size.y < 12f;
                // The colossus dips on each stomp (BossLook.StompSink 0.45 m, its walk animation, design 12 Nov): allowed below the
                // floor by that much more; a real bug only past it.
                float sink = kind == "skull_colossus" ? 0.45f : 0f;
                bool feet = flies || (b.min.y - floor < 0.35f && b.min.y - floor > -0.35f - sink);
                bool barOk = gap >= 0.2f && gap <= 0.6f;
                Check("body " + kind, tall && feet && barOk,
                    $"box {b.size.y:F2} m tall, feet {b.min.y - floor:+0.00;-0.00} m off the floor{(flies ? " (flies)" : "")}, bar {gap:F2} m over the top");
            }
            for (int i = 0; i < names.Count; i++) if (!done.Contains(i)) Check("body " + names[i], false, "none alive 2.5 s after the spawn");
        }
    }
}
