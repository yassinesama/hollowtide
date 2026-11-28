using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "storelabel" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_storelabel = Scene("storelabel", "maps/test-flat-arena", "proof", "-", "-", p => p.StoreLabelScene());

        // ---------- the label over a storehouse (26 Nov, card FTT-253) ----------
        // Two storehouses of one kind (wood), a quarter and three quarters full: each label must show its OWN count with the wood icon,
        // never the town total. Four sides of each, label in the picture.
        IEnumerator StoreLabelScene()
        {
            // parade limit: 120
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = it, count = 2000 }, it);
            yield return new WaitForSeconds(0.5f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var spots = new[] { new Vector2(hx + 9f, hy - 11f), new Vector2(hx + 15f, hy - 11f) };
            foreach (var sp in spots) Send(new PlaceBuilding { kind = "storehouse", pos = sp, byPlayer = true }, "storehouse");
            yield return WaitFor(() => { int n = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "storehouse" && !b.rising) n++; return n == 2; }, 30f);
            var ids = new int[2];
            for (int i = 0; i < 2; i++) foreach (var b in hud.Game.State.buildings) if (b.kind == "storehouse" && Vector2.Distance(b.pos, spots[i]) < 1.5f) ids[i] = b.id;
            Check("two storehouses stand", ids[0] != 0 && ids[1] != 0, $"ids {ids[0]}, {ids[1]}");
            if (ids[0] == 0 || ids[1] == 0) yield break;
            WorldGame.Current.Rig.Locked = false;
            int HeldOf(int id) { foreach (var b in hud.Game.State.buildings) if (b.id == id) return b.hopper.count; return -1; }
            int most = 0; for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == ids[0]) most = Cur.BuildingHopperMax[i];
            Check("the snapshot gives the store's most", most >= 4, $"most {most}");
            int[] want = { most / 4, most * 3 / 4 };
            for (int i = 0; i < 2; i++)
            {
                string verdict = null;
                runner.Send(new Hollowtide.Game.DebugFillStore(ids[i], "wood", want[i]), (ok, reason) => verdict = ok ? "ok" : reason);
                yield return WaitFor(() => verdict != null, 5f);
                Check($"store {i} filled with wood", verdict == "ok", verdict ?? "no answer");
            }
            yield return WaitFor(() => { FrameCap.Stir(); return HeldOf(ids[0]) == want[0] && HeldOf(ids[1]) == want[1]; }, 5f);
            Check("each store holds its own, different count", HeldOf(ids[0]) == want[0] && HeldOf(ids[1]) == want[1] && want[0] != want[1], $"held {HeldOf(ids[0])} and {HeldOf(ids[1])}");
            string dir = ShotDir("storelabel");
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = Vector3.zero;
                foreach (var b in hud.Game.State.buildings) if (b.id == ids[i]) at = WorldKit.ToWorld(b.pos.x, b.pos.y) + Vector3.up * 1.2f;
                FrameCap.Stir();
                yield return PhotoAround(dir, "store-" + (i + 1) + "-holds-" + want[i], at, 7f);
            }
        }
    }
}
