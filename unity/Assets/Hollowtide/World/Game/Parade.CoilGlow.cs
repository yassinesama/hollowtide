using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "coilglow" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_coilglow = Scene("coilglow", "maps/test-flat-arena", "proof", "-", "120", p => p.CoilGlowScene());  // 26 Nov (coil-glow-drummer-scale): the lightning tower charged, four sides

        // Card coil-glow-drummer-scale: the lightning tower (its new coil look) charged and firing at a lone runner on the flat arena,
        // four sides at the charged moment. Look for the glow round the top ball and the arcs jumping between the copper rings.
        IEnumerator CoilGlowScene()
        {
            // parade limit: 120
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugGive { item = "wood", count = 500 }, "wood");
            Send(new DebugGive { item = "block", count = 500 }, "block");
            GrantPriceOf("tesla_tower");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            yield return new WaitForSeconds(0.5f);
            var at = RealSim.SnapBuilding(new Vector2(Cur.HearthX - 14f, Cur.HearthY - 14f), 2f);
            string refused = null;
            ui.Send(new PlaceBuilding { kind = "tesla_tower", pos = at, byPlayer = true }, r => { if (!r.ok) refused = r.reason ?? "refused"; });
            int id = 0;
            bool Built()
            {
                for (int i = 0; i < Cur.BuildingCount; i++)
                    if (Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), at) < 1.5f)
                    {
                        for (int k = 0; k < Cur.SiteCount; k++) if (Cur.SiteId[k] == Cur.BuildingId[i]) return false;
                        id = Cur.BuildingId[i]; return true;
                    }
                return false;
            }
            yield return WaitFor(() => refused != null || Built(), 15f);
            Check("the lightning tower stands", refused == null && id != 0, refused != null ? $"refused: {refused}" : id != 0 ? $"tower {id}" : "not built in 15 s");
            if (id == 0) yield break;
            Send(new DebugFillHoppers(), "fill hoppers");
            Spawn("runner", at.x + 9f, at.y + 9f, 1, 1f);
            yield return new WaitForSeconds(1.2f);
            var body = WorldKit.ToWorld(at.x, at.y, 2.2f);
            string dir = ShotDir("coilglow");
            yield return PhotoAround(dir, "charged", body, 7f);
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
        }
    }
}
