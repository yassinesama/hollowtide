using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "unloaderlook" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_unloaderlook = Scene("unloaderlook", "maps/test-flat-arena", "-", "-", "-", p => p.UnloaderLookScene());  // 26 Nov (FTT-119): one unloader and its steps on open ground

        // ---------- the unloader's look (26 Nov, card FTT-119) ----------
        // One unloader beside a storehouse, drawn from art's unloader_hall models: pictured from four sides at each step (wood, plank,
        // stone, iron), the item sign on its board. Upgraded with the real button's order (UpgradeBuilding), each step awaited.
        IEnumerator UnloaderLookScene()
        {
            // parade limit: 150
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            Send(new PlaceBuilding { kind = "storehouse", pos = new Vector2(hx + 9f, hy - 11f), byPlayer = true }, "storehouse");
            yield return new WaitForSeconds(4f);
            // An unloader must touch a storehouse (rules: "no_store"). The 2 m storehouse at y - 11 spans y - 12 to - 10, so the unloader
            // goes 2 m north of it, at y - 9 (y - 8 left a 1 m gap and was refused). Proved in the rules alone before the run.
            Send(new PlaceBuilding { kind = "unloader", pos = new Vector2(hx + 9f, hy - 9f), byPlayer = true }, "unloader");
            UiBuilding Un() { foreach (var b in hud.Game.State.buildings) if (b.kind == "unloader") return b; return null; }
            yield return WaitFor(() => Un() != null && !Un().rising, 20f);
            var un = Un();
            Check("an unloader stands", un != null && !un.rising, un == null ? "no unloader placed" : "still being built");
            if (un == null) yield break;
            int id = un.id;
            var rig = WorldGame.Current.Rig; rig.Locked = false;
            string dir = ShotDir("unloaderlook");
            var at = WorldKit.ToWorld(un.pos.x, un.pos.y) + Vector3.up * 1.4f;
            yield return PhotoAround(dir, "1-wood", at, 8f);
            int Tier() { var b = Un(); return b == null ? -1 : b.tier; }
            int LevelNow() { var b = Un(); return b != null ? TowerLevelPlan.Level(b.level, b.stone) : 0; }
            foreach (var step in new[] { "2-plank", "3-stone", "4-iron" })
            {
                int tier0 = Tier(), level0 = LevelNow();
                Send(new UpgradeBuilding { id = id }, step);
                yield return WaitFor(() => Un() != null && (Tier() != tier0 || LevelNow() != level0), 20f);
                yield return WaitFor(() => Un() != null && !Un().rising, 20f);
                bool moved = Un() != null && (Tier() != tier0 || LevelNow() != level0);
                Check("the unloader goes up a step: " + step, moved, $"tier {tier0} to {Tier()}, level {level0} to {LevelNow()}");
                if (!moved) yield break;
                yield return new WaitForSeconds(0.5f);
                yield return PhotoAround(dir, step, at, 8f);
            }
        }
    }
}
