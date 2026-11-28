using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "attackedloop" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_attackedloop = Scene("attackedloop", "maps/test-flat-arena", "proof", "-", "-", p => p.AttackedLoopScene());

        // ---------- the "attacked" sound loop (26 Nov, card attacked-sound-hook, for FTT-269) ----------
        // Monsters hit a stone wall: the loop's rule (SoundPlayer.AnyHittingStructure) must be true while any of them attacks it, and false
        // once the last attacker is dead. The loop "fight.pulse" itself is listed if it plays (its row comes from art).
        IEnumerator AttackedLoopScene()
        {
            // parade limit: 120
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 500 }, it);
            yield return new WaitForSeconds(0.5f);
            float hx = Cur.HearthX, hy = Cur.HearthY;
            Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 5f, hy + 14f), to = new Vector2(hx + 5f, hy + 14f) }, "wall");
            yield return new WaitForSeconds(1f);
            Check("quiet before any monster", !SoundPlayer.AnyHittingStructure(Cur), "a structure is already being hit");
            Send(new SetSpeed { speed = 1 }, "run");
            Spawn("runner", hx, hy + 22f, 6, 1f);
            yield return WaitFor(() => SoundPlayer.AnyHittingStructure(Cur), 40f);
            Check("on while monsters hit the wall", SoundPlayer.AnyHittingStructure(Cur), "nobody hit the wall in 40 s");
            // 26 Nov (build 61efc70c: the runners hit the wall yet fight.pulse was not audible and the phase stayed day): the loop's own row
            // must be heard while the wall is hit (it fades in over 1 s; its row comes from art), and the phase is said so a day is plain.
            yield return WaitFor(() => SoundPlayer.Audible.Contains("fight.pulse"), 6f);
            Check("the fight.pulse loop is audible while the wall is hit", SoundPlayer.Audible.Contains("fight.pulse"), $"audible: {string.Join(", ", SoundPlayer.Audible)}; phase {Cur.Phase} (the night sets it at the start)");
            Debug.Log($"parade {scene}: loops audible now: {string.Join(", ", SoundPlayer.Audible)}, phase {Cur.Phase}");
            Send(new DebugKillAllEnemies(), "clear");
            yield return WaitFor(() => !SoundPlayer.AnyHittingStructure(Cur), 5f);
            Check("off once the last attacker is dead", !SoundPlayer.AnyHittingStructure(Cur), "still hitting after every monster died");
            // The loop fades out over 3 s once nothing is hit (art's row): gone from the audible list after 3.5 s.
            yield return WaitFor(() => !SoundPlayer.Audible.Contains("fight.pulse"), 3.5f);
            Check("the fight.pulse loop is gone 3.5 s after the last attacker died", !SoundPlayer.Audible.Contains("fight.pulse"), $"audible: {string.Join(", ", SoundPlayer.Audible)}");
        }
    }
}
