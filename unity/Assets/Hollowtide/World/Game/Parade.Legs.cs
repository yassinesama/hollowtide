using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "legs" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_legs = Scene("legs", "maps/test-flat-arena", "-", "-", "-", p => p.Legs());

        IEnumerator Legs()
        {
            var hero = WorldGame.Current.Hero;
            var home = ui.State.hero.pos;
            // A target beside him while he walks: a strafe. Then one behind him while he walks away: the backward walk. The strafe
            // first (first run: done second, he still aimed at the husk behind him, so no frame was ever beside).
            yield return LegCase("strafe", null, home + new Vector2(9f, 0f), home + new Vector2(0f, 14f), 90f, 115f, hero);
            Send(new HeroMove { pos = home }, "back");
            yield return WaitFor(() => Cur.HeroState != RenderSnapshot.HeroWalking, 15f);
            yield return LegCase("backward", AimLegs.WalkBackward, home + new Vector2(0f, -7f), home + new Vector2(0f, 14f), 150f, 180f, hero);
        }

        IEnumerator LegCase(string name, string want, Vector2 enemyAt, Vector2 walkTo, float fromDeg, float toDeg, HeroLook hero)
        {
            Spawn("husk", enemyAt.x, enemyAt.y, 1, 1f);   // slow and sturdy: it stays a target the whole walk
            yield return new WaitForSeconds(1.5f);
            Send(new HeroMove { pos = walkTo }, "walk " + name);
            int seen = 0, right = 0; string wrong = "";
            float end = Time.time + 8f;
            while (Time.time < end)
            {
                yield return null;
                var c = Cur;
                if (c.HeroState != RenderSnapshot.HeroWalking || c.HeroAimId == 0) continue;
                if (!FeelHooks.EnemyPoint(c, c.HeroAimId, out var aim)) continue;
                var me = WorldKit.ToWorld(c.HeroX, c.HeroY);
                float moveYaw = AimLegs.YawOf(new Vector3(c.HeroMoveX, 0f, c.HeroMoveY)), aimYaw = AimLegs.YawOf(aim - me);
                float off = Mathf.Abs(Mathf.DeltaAngle(moveYaw, aimYaw));
                if (off < fromDeg || off > toDeg) continue;
                seen++;
                bool ok = want != null ? hero.Playing == want : hero.Playing == AimLegs.StrafeLeftClip || hero.Playing == AimLegs.StrafeRightClip;
                if (ok) right++; else if (wrong.Length == 0) wrong = $", wrong clip {hero.Playing} at {off:F0} degrees";
            }
            Check("legs " + name, seen >= 5 && right >= seen * 0.8f, $"{right} of {seen} frames with the target {fromDeg:F0} to {toDeg:F0} degrees off the walk play {want ?? "a strafe"}{wrong}");
        }
    }
}
