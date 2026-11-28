using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "newmonsters" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_newmonsters = Scene("newmonsters", "maps/test-flat-arena", "proof", "-", "150", p => p.NewMonstersScene());  // 26 Nov (FTT-214): the wraith, hoard rat and war drummer, four sides walking and winding up

        // ---------- the necromancer's meteor (22 Nov, necro-meteor) ----------
        // A necromancer comes at the fire; over its 3 s wind-up its meteor grows over it (stones in from a ring, then the ball swells and
        // glows; WorldGame.Windup from the rules' Charge01), it is thrown from that ball and lands with its stones thrown out burning.
        // Pictures at art's four moments of the growth (0.12, 0.3, 0.5, all), the full ball from four sides, the flight and the impact.
        // 26 Nov (FTT-214): the wraith, the hoard rat and the war drummer, each drawn by the posed presenter from its own pose table. One at
        // a time: it walks in from the north on the flat arena, a picture from four sides while it walks, then four sides again when it
        // winds up a blow at the fire (the rat and the drummer may not get that far in the time: those pictures are then skipped, said in
        // the log). Names are typed here because proof scenes may name kinds.
        IEnumerator NewMonstersScene()
        {
            // parade limit: 150
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return new WaitForSeconds(0.5f);
            var wg = WorldGame.Current; var rig = wg.Rig; rig.Locked = false;
            float hx = Cur.HearthX, hy = Cur.HearthY;
            foreach (string kind in new[] { "wraith", "hoard_rat", "war_drummer" })
            {
                Send(new SetSpeed { speed = 1 }, "run");
                Send(new DebugKillAllEnemies(), "clear");
                yield return new WaitForSeconds(0.6f);
                Spawn(kind, hx, hy + 30f, 1, 1f);
                int slot = -1;
                yield return WaitFor(() => { slot = FirstOf(kind); return slot >= 0; }, 10f);
                Check($"{kind} is alive", slot >= 0, $"slot {slot}");
                if (slot < 0) continue;
                string dir = ShotDir("newmonsters-" + kind);
                Vector3 Body() => WorldKit.ToWorld(Cur.Enemies.X[slot], Cur.Enemies.Y[slot], 1f);
                yield return new WaitForSeconds(1.5f);
                Check($"{kind} is drawn by the posed presenter", PosedPresenter.DrawnNow(kind) >= 1, $"{PosedPresenter.DrawnNow(kind)} bodies drawn");
                if (Cur.Enemies.Alive[slot]) yield return PhotoAround(dir, "1-walking", Body(), 6f);
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                int windupsBefore = PosedPresenter.Windups(kind);
                yield return WaitFor(() => PosedPresenter.Windups(kind) > windupsBefore || !Cur.Enemies.Alive[slot], 40f);
                if (Cur.Enemies.Alive[slot] && PosedPresenter.Windups(kind) > windupsBefore)
                {
                    yield return new WaitForSeconds(0.25f);
                    yield return PhotoAround(dir, "2-winding-up", Body(), 6f);
                    ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                    Check($"{kind} struck", true, $"{PosedPresenter.Windups(kind) - windupsBefore} wind ups, {PosedPresenter.Strikes(kind)} strikes");
                }
                else Debug.Log($"parade {scene}: {kind} did not wind up a blow in 40 s, no second picture");
            }
            // FTT-238 and the card coil-glow-drummer-scale: the drummer at its drawn scale 1.2 beside the shield giant, who should stand
            // twice as tall. Both are held still (paused) and shot from four sides.
            Send(new DebugKillAllEnemies(), "clear");
            yield return new WaitForSeconds(0.6f);
            Spawn("shield_husk", hx + 3f, hy + 30f, 1, 1f);
            Spawn("war_drummer", hx - 1f, hy + 30f, 1, 1f);
            yield return WaitFor(() => FirstOf("shield_husk") >= 0 && FirstOf("war_drummer") >= 0, 10f);
            yield return new WaitForSeconds(0.4f);
            int gi = FirstOf("shield_husk"), di = FirstOf("war_drummer");
            Check("the giant and the drummer stand side by side", gi >= 0 && di >= 0, $"giant {gi}, drummer {di}");
            if (gi >= 0 && di >= 0)
            {
                var mid = WorldKit.ToWorld((Cur.Enemies.X[gi] + Cur.Enemies.X[di]) * 0.5f, (Cur.Enemies.Y[gi] + Cur.Enemies.Y[di]) * 0.5f, 2.5f);
                yield return PhotoAround(ShotDir("newmonsters-drummer-and-giant"), "beside", mid, 16f);
            }
        }
    }
}
