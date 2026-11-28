using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "looks" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_looks = Scene("looks", "maps/abbey", "proof", "-", "-", p => p.LooksScene());

        // 18 Nov (Yassine's reference pictures): the same abbey view by day, with the finishing look off, then on. Day and night.
        IEnumerator LooksScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/looks" : "../../../../Logs/looks");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY + 2f), 30f); }
            foreach (var phase in new[] { "Day", "Night" })
            {
                Send(new DebugSetPhase { phase = phase }, phase);
                yield return new WaitForSeconds(4f);   // the light eases to the phase
                foreach (bool on in new[] { false, true })
                {
                    LookGrade.Set(on);
                    for (int f = 0; f < 5; f++) yield return null;
                    Photo(System.IO.Path.Combine(dir, $"{phase.ToLower()}-{(on ? "2-after" : "1-before")}.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
            }
            LookGrade.Set(true);
            // 18 Nov (the moving sun): the same view at sunrise (a day's first moments), morning, noon and sunset (dusk past its half),
            // the sim fast forwarded to each point (Advance), then 1.5 s of frames for the light to ease there.
            IEnumerator Jump(float into)
            {
                int ticks = Mathf.Max(0, Mathf.RoundToInt(Cur.SecondsLeftInPhase * into * 20f));
                bool d = false; runner.SetSpeed(0); runner.Advance(ticks, () => d = true);
                while (!d) yield return null;
                runner.SetSpeed(1);
                yield return new WaitForSeconds(1.5f);
            }
            var wgs = WorldGame.Current; var sunSaid = new List<string>();
            IEnumerator SunShot(string name) { sunSaid.Add($"{name} {wgs.SunHeight:F0} up, {wgs.SunAround:F0} round"); Photo(System.IO.Path.Combine(dir, "sun-" + name + ".png")); yield return new WaitForEndOfFrame(); yield return null; }
            Send(new DebugSetPhase { phase = "Day" }, "day"); yield return new WaitForSeconds(1.5f);
            yield return SunShot("1-sunrise");
            yield return Jump(0.2f); yield return SunShot("2-morning");
            yield return Jump(0.4f); yield return SunShot("3-noon");
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk"); yield return new WaitForSeconds(0.5f);
            yield return Jump(0.6f); yield return SunShot("4-sunset");
            Debug.Log($"parade {scene}: the sun: {string.Join("; ", sunSaid)}");
            // 18 Nov (Yassine: a round shadow follows the camera with a low sun): at sunset, the camera panned toward the map's edge and
            // zoomed out as he plays, pictured with the old fixed 30 m shadow range and with the range that follows the view.
            {
                var edge = new Vector2(Mathf.Lerp(Cur.HearthX, runner.Map.Width * 0.5f, 0.15f), Mathf.Min(runner.Map.Height * 0.5f - 25f, Cur.HearthY + 30f));
                if (rig != null) rig.Jump(WorldKit.ToWorld(edge.x, edge.y), 45f);
                var said2 = new List<string>();
                foreach (bool auto in new[] { false, true })
                {
                    WorldGame.AutoShadowReach = auto;
                    yield return new WaitForSeconds(1f);
                    said2.Add($"{(auto ? "follows the view" : "fixed")}: reach {wgs.ShadowReachNow:F0} m, sun {wgs.SunHeight:F0} up");
                    Photo(System.IO.Path.Combine(dir, auto ? "sunset-edge-2-after.png" : "sunset-edge-1-before.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
                WorldGame.AutoShadowReach = true;
                Check("the shadow range reaches past the screen's far edge at sunset", wgs.ShadowReachNow > 60f, string.Join("; ", said2));
            }
            // The faint build grid, only while a placing tool is in hand: the belt tool picked, by day.
            Send(new DebugSetPhase { phase = "Day" }, "day");
            yield return new WaitForSeconds(3f);
            var hudL = Object.FindFirstObjectByType<HollowtideUI>();
            if (hudL != null) hudL.PickTool("lumber_camp");
            for (int f = 0; f < 20; f++) yield return null;
            bool gridOn = WorldGame.Current.GridShown;
            Photo(System.IO.Path.Combine(dir, "day-3-placing-grid.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Check("the build grid shows while placing", gridOn, $"grid shown {gridOn}");
            if (hudL != null) hudL.Placement.Cancel();
            // 18 Nov (the hero's ring): two arrow towers, one 7 m from the hero (inside his 12 m ring, boosted: motes and a ground glow, no arrow),
            // one 20 m away (outside, plain), pictured side by side with the hero selected so his ring shows.
            {
                Send(new DebugBuildRadius { tiles = 40f }, "radius");
                Send(new DebugGive { item = "wood", count = 600 }, "wood");
                Send(new DebugGive { item = "stone", count = 300 }, "stone");
                float bx = Mathf.Round(Cur.HeroX) + 0.5f, by = Mathf.Round(Cur.HeroY - 3f) + 0.5f;
                var hero0 = new Vector2(Cur.HeroX, Cur.HeroY);
                Vector2? inAt = null, outAt = null;
                yield return host.StartCoroutine(PlaceFirst("arrow_tower", Around(new Vector2(bx + 7f, by), 2f, 2), v => inAt = v));
                var far = new List<Vector2>(); foreach (var v in Around(new Vector2(bx + 20f, by), 2f, 3)) if ((v - hero0).magnitude > 15f) far.Add(v);
                yield return host.StartCoroutine(PlaceFirst("arrow_tower", far, v => outAt = v));
                yield return new WaitForSeconds(6f);
                Send(new DebugFillHoppers(), "fill");
                yield return new WaitForSeconds(3f);
                if (rig != null) rig.Jump(WorldKit.ToWorld(bx + 10f, by), 34f);
                if (hudL != null) hudL.SelectHero();
                for (int f = 0; f < 40; f++) yield return null;
                // Only the two placed here (the abbey's own tower by the fire is in the ring too).
                bool Boosted(Vector2? at) { if (!at.HasValue) return false; var c = Cur; for (int i = 0; i < c.BuildingCount; i++) if (Mathf.Abs(c.BuildingX[i] - at.Value.x) < 0.6f && Mathf.Abs(c.BuildingY[i] - at.Value.y) < 0.6f) return c.BuildingHeroBoosted[i]; return false; }
                int boosted = (Boosted(inAt) ? 1 : 0) + (Boosted(outAt) ? 1 : 0);
                bool rightOne = Boosted(inAt) && !Boosted(outAt);
                Photo(System.IO.Path.Combine(dir, "hero-ring-boosted-tower.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                Check("a tower in the hero's ring shows its boost, one outside does not", inAt.HasValue && outAt.HasValue && rightOne,
                      $"inside {(inAt.HasValue ? inAt.Value.ToString() : "refused")}, outside {(outAt.HasValue ? outAt.Value.ToString() : "refused")}, {boosted} drawn boosted");
            }
            // 18 Nov (design, the tall base hides what is behind it): an arrow tower just behind the base from the camera, pictured with
            // nothing pointing at it (the base solid, the tower hidden), then selected (the base's upper part see through, the tower seen).
            {
                Vector2? behind = null;
                yield return host.StartCoroutine(PlaceFirst("arrow_tower", Around(new Vector2(Mathf.Round(Cur.HearthX) + 0.5f, Mathf.Round(Cur.HearthY + 6.5f) + 0.5f), 1f, 2), v => behind = v));
                yield return new WaitForSeconds(6f);
                if (hudL != null) hudL.Select(0);
                var before = WorldGame.SelectedAt; WorldGame.SelectedAt = null;
                if (rig != null) { rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY + 2f), 24f); }
                yield return new WaitForSeconds(1f);
                bool solid = !WorldGame.Current.BaseSeenThrough;
                Photo(System.IO.Path.Combine(dir, "seethrough-1-hidden.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                if (behind.HasValue) { var at = behind.Value; WorldGame.SelectedAt = () => at; }
                yield return new WaitForSeconds(1f);
                bool through = WorldGame.Current.BaseSeenThrough;
                Photo(System.IO.Path.Combine(dir, "seethrough-2-revealed.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                WorldGame.SelectedAt = before;
                Check("the base turns see through only when it hides the selected tower", behind.HasValue && solid && through,
                      $"tower behind {(behind.HasValue ? behind.Value.ToString() : "refused")}, solid before {solid}, see through when selected {through}");
            }
            // 18 Nov (design: Yassine could not see his own trap on the grass): a stake trap row on the grass and one on the abbey's
            // cart track, at the play distance, by day and by night, then with a trap in hand (every laid trap ringed in gold).
            {
                Send(new DebugBuildRadius { tiles = 60f }, "radius");
                Send(new DebugGive { item = "wood", count = 600 }, "wood");
                Send(new DebugGive { item = "plank", count = 300 }, "plank");   // a stake tile costs planks (the 21:47 run: not_enough_plank)
                float gx = Mathf.Round(Cur.HearthX - 8f) + 0.5f, gy = Mathf.Round(Cur.HearthY - 9f) + 0.5f;
                string grassWhy = null, roadWhy = null;
                ui.Send(new PlaceTrap { kind = "stake_trap", from = new Vector2(gx, gy), to = new Vector2(gx + 5f, gy) }, r => grassWhy = r.ok ? "ok" : r.reason);   // 6 tiles: a set of stakes on each
                // The track point nearest the fire, snapped to a tile.
                Vector2 road = new Vector2(gx + 8f, gy); float bestR = float.MaxValue;
                foreach (var tr in runner.Map.Tracks) foreach (var q in tr.points) { float d = (q.x - Cur.HearthX) * (q.x - Cur.HearthX) + (q.y - Cur.HearthY) * (q.y - Cur.HearthY); if (d < bestR && d > 64f) { bestR = d; road = new Vector2(Mathf.Round(q.x) + 0.5f, Mathf.Round(q.y) + 0.5f); } }
                ui.Send(new PlaceTrap { kind = "stake_trap", from = road, to = road + new Vector2(2f, 0f) }, r => roadWhy = r.ok ? "ok" : r.reason);
                yield return new WaitForSeconds(5f);
                if (hudL != null) { hudL.Select(0); hudL.Placement.Cancel(); }
                var midT = (new Vector2(gx + 1f, gy) + road) * 0.5f;
                if (rig != null) { rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(midT.x, midT.y), 30f); }
                foreach (var phase in new[] { "Day", "Night" })
                {
                    Send(new DebugSetPhase { phase = phase }, phase);
                    yield return new WaitForSeconds(3f);
                    Photo(System.IO.Path.Combine(dir, $"traps-{phase.ToLower()}.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
                Send(new DebugSetPhase { phase = "Day" }, "day");
                yield return new WaitForSeconds(2f);
                if (hudL != null) hudL.PickTool("stake_trap");
                for (int f = 0; f < 20; f++) yield return null;
                int ringed = WorldGame.Current.TrapsRinged;
                Photo(System.IO.Path.Combine(dir, "traps-tool-in-hand.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                // ui 5c50d644: R twice with the trap in hand, then a 6 tile drag east; the laid trap's facing must be the ghost's arrow.
                int arrowBefore = -1, laidFacing = -1, trapsBefore = Cur.TrapCount;
                if (hudL != null && Camera.main != null)
                {
                    var camD = Camera.main;
                    Vector2 Scr(float x, float y) { var p3 = camD.WorldToScreenPoint(WorldKit.ToWorld(x, y)); return new Vector2(p3.x, p3.y); }
                    float dx0 = gx, dy0 = gy + 4f;
                    hudL.ScriptedInput = new UiInput { mouse = Scr(dx0, dy0) };
                    for (int f = 0; f < 5; f++) yield return null;
                    for (int k = 0; k < 2; k++) { hudL.ScriptedInput = new UiInput { mouse = Scr(dx0, dy0), rotate = true }; yield return null; hudL.ScriptedInput = new UiInput { mouse = Scr(dx0, dy0) }; for (int f = 0; f < 3; f++) yield return null; }
                    arrowBefore = hudL.Placement.TrapFacingShown;
                    hudL.ScriptedInput = new UiInput { mouse = Scr(dx0, dy0), leftDown = true, leftHeld = true }; yield return null;
                    for (int step = 1; step <= 10; step++) { hudL.ScriptedInput = new UiInput { mouse = Scr(dx0 + 5f * step / 10f, dy0), leftHeld = true }; yield return null; }
                    hudL.ScriptedInput = new UiInput { mouse = Scr(dx0 + 5f, dy0), leftUp = true }; yield return null;
                    hudL.ScriptedInput = null;
                    yield return new WaitForSeconds(2f);
                    for (int i = 0; i < Cur.TrapCount; i++) if (Mathf.Abs(Cur.TrapFromY[i] - dy0) < 0.6f && Mathf.Abs(Mathf.Min(Cur.TrapFromX[i], Cur.TrapToX[i]) - dx0) < 1.1f) laidFacing = Cur.TrapFacing[i];
                }
                Check("a trap row dragged after R twice points where the ghost's arrow did", laidFacing >= 0 && laidFacing == arrowBefore,
                      $"arrow before the drag {arrowBefore}, laid trap's facing {laidFacing} (0 north, 1 east, 2 south, 3 west), traps {trapsBefore} then {Cur.TrapCount}");
                if (hudL != null) hudL.Placement.Cancel();
                // ui a8ac1439: a laid row selected (uses left, the way its stakes point, its gold arrow), 1.5 s after the click.
                if (hudL != null && ui.State.traps.Count > 0)
                {
                    hudL.Select(ui.State.traps[0].id);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Photo(System.IO.Path.Combine(dir, "traps-selected-card.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                    hudL.Select(0);
                }
                // 26 Nov (build 61efc70c: "trap 0", the sim held rows of 3 and 2 at (-7.5, -6.5)): the row the drag laid sits at gy + 4, not at gy,
                // and the sim may split it in two where the ground refuses a tile. Every row on that line inside the dragged span counts, the
                // tiles the sim laid are added up, and so are the sets of stakes drawn.
                int sixRows = 0, sixTiles = 0, sixDrawn = 0;
                for (int i = 0; i < Cur.TrapCount; i++)
                    if (Mathf.Abs(Cur.TrapFromY[i] - (gy + 4f)) < 0.6f && Mathf.Min(Cur.TrapFromX[i], Cur.TrapToX[i]) > gx - 1.1f && Mathf.Max(Cur.TrapFromX[i], Cur.TrapToX[i]) < gx + 6.1f)
                    { sixRows++; sixTiles += Cur.TrapTiles[i]; sixDrawn += WorldGame.Current.TrapTilesOf(Cur.TrapId[i]); }
                Check("a trap row draws stakes on every tile the sim laid (6 asked)", sixTiles >= 2 && sixDrawn == sixTiles, $"{sixRows} rows on the line, the sim's tiles {sixTiles}, sets of stakes drawn {sixDrawn}; asked ({gx}, {gy + 4f}) to ({gx + 5f}, {gy + 4f}), rows the sim holds: {TrapRowsText()}");
                Check("stake traps laid on grass and road, ringed while a trap is in hand", grassWhy == "ok" && roadWhy == "ok" && ringed >= 2,
                      $"grass {grassWhy ?? "no answer"}, road at ({road.x}, {road.y}) {roadWhy ?? "no answer"}, rows ringed with the tool {ringed}");
            }
            // 18 Nov (design, Yassine in winter): a belt carrying wood, planks and the three arrow packets in winter, by day and night:
            // the items keep their colours, the boards stay wood, only the frame's edges carry a little snow.
            {
                var realW = runner.Sim as RealSim;
                float wx = Mathf.Round(Cur.HearthX + 6f) + 0.5f, wy = Mathf.Round(Cur.HearthY - 12f) + 0.5f;
                string beltWhy = null;
                foreach (var (ox, oy) in new[] { (0f, 0f), (-12f, 0f), (0f, 6f), (-14f, -6f), (-20f, 4f) })   // the 21:47 run: rock at the first
                {
                    string why1 = null; float tx = wx + ox, ty = wy + oy;
                    ui.Send(new PlaceBelt { points = new List<Vector2> { new Vector2(tx, ty), new Vector2(tx + 10f, ty) } }, r => why1 = r.ok ? "ok" : r.reason);
                    for (float t0 = Time.realtimeSinceStartup; why1 == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                    beltWhy = why1;
                    if (why1 == "ok") { wx = tx; wy = ty; break; }
                }
                yield return new WaitForSeconds(4f);
                Send(new DebugSetSeason { season = "Winter" }, "winter");
                var kinds = new[] { "wood", "plank", "arrow", "stone_arrow", "iron_arrow" };
                if (realW != null && beltWhy == "ok")
                    for (int k = 0; k < kinds.Length; k++) { string it = kinds[k]; float x = wx + 1f + k * 2f; runner.Ask(() => realW.DebugBeltDrop(x, wy, it), _ => { }); }
                runner.SetSpeed(0);
                if (rig != null) { rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(wx + 5f, wy), 12f); }
                foreach (var phase in new[] { "Day", "Night" })
                {
                    Send(new DebugSetPhase { phase = phase }, phase);
                    runner.SetSpeed(1); yield return new WaitForSeconds(0.3f); runner.SetSpeed(0);
                    yield return new WaitForSeconds(4f);
                    Photo(System.IO.Path.Combine(dir, $"winter-belt-{phase.ToLower()}.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
                runner.SetSpeed(1);
                Send(new DebugSetSeason { season = "Summer" }, "summer");
                Send(new DebugSetPhase { phase = "Day" }, "day");
                Check("a winter belt with wood, planks and three arrow packets pictured", beltWhy == "ok", $"belt {beltWhy ?? "no answer"}, items {Cur.BeltItemCount} on belts");
            }
            Check("the abbey pictured with the finishing look off and on, by day and night", System.IO.Directory.GetFiles(dir, "*.png").Length >= 3, dir);
        }

        // 26 Nov (FTT-256): every stake row the sim holds, as (from x, y to x), so a red trap check says where the rows really are.
        string TrapRowsText()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Cur.TrapCount; i++) sb.Append($"[{Cur.TrapId[i]}: ({Cur.TrapFromX[i]:0.0}, {Cur.TrapFromY[i]:0.0}) to x {Cur.TrapToX[i]:0.0}, tiles {Cur.TrapTiles[i]}] ");
            return sb.Length == 0 ? "none" : sb.ToString();
        }
    }
}
