using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "heavyrunner" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_heavyrunner = Scene("heavyrunner", "maps/test-flat-arena", "proof", "-", "-", p => p.HeavyRunnerScene());

        // ---------- the heavy runner's clips (26 Nov, card FTT-255) ----------
        // Heavy runners run, then strike a stone wall. Fails on any crowd bake complaint ("has no clip ...") or on a runner that never
        // arrives. Four sides of the runners while they run and again at the wall.
        IEnumerator HeavyRunnerScene()
        {
            // parade limit: 150
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var bakeErrors = new List<string>();
            Application.logMessageReceived += (text, stack, type) => { if (text.StartsWith("crowd bake:")) bakeErrors.Add(text); };
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 500 }, it);
            yield return new WaitForSeconds(0.5f);
            var wg = WorldGame.Current; wg.Rig.Locked = false;
            float hx = Cur.HearthX, hy = Cur.HearthY;
            Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 5f, hy + 14f), to = new Vector2(hx + 5f, hy + 14f) }, "wall");
            yield return new WaitForSeconds(1f);
            Send(new SetSpeed { speed = 1 }, "run");
            Spawn("heavy_runner", hx, hy + 24f, 4, 1f);
            int slot = -1;
            yield return WaitFor(() => { slot = FirstOf("heavy_runner"); return slot >= 0; }, 10f);
            Check("a heavy runner is alive", slot >= 0, $"slot {slot}");
            if (slot < 0) yield break;
            string dir = ShotDir("heavyrunner");
            Vector3 Body() => WorldKit.ToWorld(Cur.Enemies.X[slot], Cur.Enemies.Y[slot], 1f);
            yield return new WaitForSeconds(1.2f);
            if (Cur.Enemies.Alive[slot]) yield return PhotoAround(dir, "1-running", Body(), 7f);
            Send(new SetSpeed { speed = 1 }, "run");
            runner.SetSpeed(1);
            yield return WaitFor(() => !Cur.Enemies.Alive[slot] || Cur.Enemies.Y[slot] < hy + 17f, 40f);
            yield return new WaitForSeconds(0.8f);
            if (Cur.Enemies.Alive[slot]) yield return PhotoAround(dir, "2-at-the-wall", Body(), 7f);
            Check("no crowd bake error for the heavy runner", bakeErrors.Count == 0, bakeErrors.Count == 0 ? "none" : string.Join(" | ", bakeErrors));
        }
    }
}
