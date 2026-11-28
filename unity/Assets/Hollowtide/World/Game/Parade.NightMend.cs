using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "nightmend" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_nightmend = Scene("nightmend", "maps/test-flat-arena", "proof", "-", "-", p => p.NightMendScene());

        // nightmend (card night-repair, rules 101): a tower and a stone wall dented by runners at night, then repaired. At night the
        // repair is a mend site (SiteMend): the tower stands whole the whole time with a scaffold and a tapping hammer and a green bar
        // over it, the wall stands with its hammer, and both end whole. Needs limits "nightWorkSlow" above 1, or the repair is instant.
        IEnumerator NightMendScene()
        {
            // parade limit: 150
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            var wg = WorldGame.Current; var rig = wg.Rig; rig.Locked = false; string dir = ShotDir("nightmend");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var spot = RealSim.SnapBuilding(new Vector2(hx + 10f, hy), 2f);
            Send(new PlaceBuilding { kind = "arrow_tower", pos = spot, byPlayer = true }, "tower");
            Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 12f, hy + 6f), to = new Vector2(hx - 12f, hy - 6f) }, "wall");
            int tower = 0;
            yield return WaitFor(() => { for (int i = 0; i < Cur.BuildingCount; i++) if (Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), spot) < 1.6f && Cur.SiteCount == 0) { tower = Cur.BuildingId[i]; return true; } return false; }, 40f);
            int wall = 0; float best = 1e9f; Vector2 wallAt = default;
            for (int i = 0; i < Cur.WallCount; i++)
            {
                var m = new Vector2(Cur.WallFromX[i] + Cur.WallToX[i], Cur.WallFromY[i] + Cur.WallToY[i]) / 2f;
                float d = Vector2.Distance(m, new Vector2(hx - 12f, hy));
                if (d < best) { best = d; wall = Cur.WallId[i]; wallAt = m; }
            }
            Check("a tower and a wall stand", tower != 0 && wall != 0, $"tower {tower}, wall piece {wall}");
            if (tower == 0 || wall == 0) yield break;
            float Hp(int id) { for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == id) return Cur.BuildingHp01[i]; for (int i = 0; i < Cur.WallCount; i++) if (Cur.WallId[i] == id) return Cur.WallHp01[i]; return -1f; }
            int Row(int id) { for (int i = 0; i < Cur.SiteCount; i++) if (Cur.SiteId[i] == id) return i; return -1; }
            // Night, then both dented by the rules' own hit (DebugHit). Three runs (b4870556, 6bc62cc4, 34081983) sent runners instead:
            // the tower and the crossbowman shot every one before it struck anything. A first small hit measures the whole, then a
            // hit takes each to about half, never near a ruin.
            Send(new DebugSetPhase { phase = "Night" }, "night");
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            yield return new WaitForSeconds(0.3f);
            foreach (int id in new[] { tower, wall })
            {
                float before = Hp(id);
                Hit(id, 10f);
                yield return WaitFor(() => Hp(id) < before - 0.0001f, 3f);
                float share = before - Hp(id);
                if (share > 0f) Hit(id, 10f / share * Mathf.Max(0f, Hp(id) - 0.5f));
                yield return WaitFor(() => Hp(id) < 0.75f, 3f);
            }
            Debug.Log($"parade {scene}: dented to tower {Hp(tower):0.00}, wall {Hp(wall):0.00}");
            Send(new DebugKillAllEnemies(), "clear");
            yield return new WaitForSeconds(0.5f);
            float towerHp0 = Hp(tower), wallHp0 = Hp(wall);
            Check("both dented at night", towerHp0 < 0.9f && wallHp0 < 0.9f, $"tower {towerHp0:0.00}, wall {wallHp0:0.00} of 1");
            // b666b19e run: with no waves the night ended between the dent and the repair, so the repair was a day one, whole at once.
            // Night again right before each repair, sent in the same frame (the mend's length is fixed when it starts).
            Send(new DebugSetPhase { phase = "Night" }, "night for the repair");
            Send(new RepairBuilding { id = tower }, "repair tower");
            yield return WaitFor(() => Row(tower) >= 0 || Hp(tower) > 0.99f, 5f);
            int tr = Row(tower);
            Check("the night repair is a mend site", tr >= 0 && Cur.SiteMend[tr], tr >= 0 ? $"site row {tr}, mend {Cur.SiteMend[tr]}, down {Cur.SiteDown[tr]}" : $"no site: the tower went to {Hp(tower):0.00} at once (limits nightWorkSlow is 1?)");
            if (tr < 0) yield break;
            // While it mends: drawn whole, never shrunk like a frame.
            float lowest = 1f; int seen = 0;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { FrameCap.Stir(); lowest = Mathf.Min(lowest, wg.Buildings.ShownHeight(tower)); seen++; yield return null; }
            Check("the tower stands whole while it mends", lowest > 0.99f && wg.Buildings.MendsDrawn > 0, $"lowest drawn height {lowest:0.00} over {seen} frames, {wg.Buildings.MendsDrawn} mend draws");
            yield return PhotoAround(dir, "1-tower-mending", WorldKit.ToWorld(spot.x, spot.y) + Vector3.up * 2f, 14f);
            Send(new DebugSetPhase { phase = "Night" }, "night for the wall");
            Send(new RepairWall { id = wall }, "repair wall");
            yield return WaitFor(() => Row(wall) >= 0, 5f);
            yield return WaitFor(() => wg.Walls.MendsDrawn > 0, 3f);
            Check("the wall is drawn mending", wg.Walls.MendsDrawn > 0, $"{wg.Walls.MendsDrawn} wall mend draws, site row {Row(wall)}");
            yield return PhotoAround(dir, "2-wall-mending", WorldKit.ToWorld(wallAt.x, wallAt.y) + Vector3.up * 1.5f, 12f);
            // The health comes back bit by bit, then the scaffold goes.
            float mid = Hp(tower);
            yield return WaitFor(() => Row(tower) < 0 && Row(wall) < 0, 120f);
            yield return null; FrameCap.Stir(); yield return null;
            Check("both end whole with the scaffold gone", Hp(tower) > 0.99f && Hp(wall) > 0.99f && wg.Buildings.FrameTop(tower) == 0f && wg.Buildings.ShownHeight(tower) > 0.99f,
                $"tower {towerHp0:0.00} then {mid:0.00} then {Hp(tower):0.00}, wall {wallHp0:0.00} then {Hp(wall):0.00}; scaffold top {wg.Buildings.FrameTop(tower):0.0}");
            yield return PhotoAround(dir, "3-tower-mended", WorldKit.ToWorld(spot.x, spot.y) + Vector3.up * 2f, 14f);
        }
    }
}
