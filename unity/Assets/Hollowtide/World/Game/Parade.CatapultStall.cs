using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "catapultstall" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_catapultstall = Scene("catapultstall", "maps/test-flat-arena", "proof", "-", "120", p => p.CatapultStallScene());

        IEnumerator CatapultStallScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugSetCoreLevel { level = 2 }, "level 2");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY), wy = hy - 8f;
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 20f, wy), to = new Vector2(hx + 20f, wy) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            Vector2? tower = null;
            yield return PlaceFirst("arrow_tower", Around(new Vector2(hx, hy - 4f)), v => tower = v);
            Send(new DebugFillHoppers(), "tower loaded");
            int skulls0 = PosedPresenter.Strikes("skeleton_catapult"), thrown0 = WorldGame.RunnersThrown;
            Spawn("skeleton_catapult", hx, hy - 27f, 1, 1f);
            Spawn("runner", hx + 1f, hy - 28f, 5, 1f);
            int told = -1;
            runner.Ask(() => runner.Sim is RealSim real ? real.DebugFollow("runner", "skeleton_catapult") : -1, r => told = r is int v ? v : -1);
            yield return WaitFor(() => told >= 0, 3f);
            float y0 = float.NaN, y1 = float.NaN;
            int ck = IndexOfName(runner.Sim.EnemyNames, "skeleton_catapult");
            float CatY() { var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == ck) return en.Y[i]; return float.NaN; }
            yield return new WaitForSeconds(1f); y0 = CatY();
            yield return WaitFor(() => PosedPresenter.Strikes("skeleton_catapult") > skulls0 || WorldGame.RunnersThrown > thrown0, 60f);
            y1 = CatY();
            bool threw = PosedPresenter.Strikes("skeleton_catapult") > skulls0 || WorldGame.RunnersThrown > thrown0;
            Check("a catapult out of reach behind a closed wall walks into reach and throws over it", wallWhy == "ok" && tower != null && threw,
                  (wallWhy != "ok" || tower == null ? "SETUP FAILED; " : "") + $"{told} runners following; catapult from {y0 - hy:0.0} to {y1 - hy:0.0} m (tower at {(tower?.y ?? 0) - hy:0.0}); {PosedPresenter.Strikes("skeleton_catapult") - skulls0} skulls, {WorldGame.RunnersThrown - thrown0} runners thrown in 60 s");
        }
    }
}
