using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "rampcheck" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_rampcheck = Scene("rampcheck", "maps/abbey", "proof", "front", "300", p => p.RampCheckScene());

        // rampcheck -map maps/abbey (16 Nov, his picture of the hook plateau: the hero stepped on from the side and jumped metres
        // up, and the sides looked like a green wall): says what the world built for each plateau (its drawn rims, their points,
        // how many edges are ramp), then walks the hero from the clearing up the ramp onto the top and pictures him halfway up,
        // with his drawn height against the ground's there, and the plateau's sides from play height.
        IEnumerator RampCheckScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/rampcheck" : "../../../../Logs/rampcheck");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var map = runner.Map;
            if (map == null || map.Plateaus.Count == 0) { Check("a plateau on the map", false, "none"); yield break; }
            Debug.Log($"parade {scene}: {map.Plateaus.Count} plateaus, {Ground.Rims.Count} drawn rims, sim grid {(map.GridLevel != null ? map.GridLevel.Length : 0)} cells of {map.GridCell} m, ramp rises {(map.GridRampRise != null ? map.GridRampRise.Length : 0)}");
            foreach (var rim in Ground.Rims)
            {
                int rampEdges = 0; foreach (var r in rim.RampAfter) if (r) rampEdges++;
                Debug.Log($"parade {scene}: rim of plateau {rim.Plateau}: {rim.Points.Count} points, {rampEdges} ramp edges");
            }
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "none"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) cv.enabled = false;
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            var (poly, ramps) = map.Plateaus[0];
            float cx = 0f, cy = 0f; foreach (var (x, y) in poly) { cx += x; cy += y; } cx /= poly.Count; cy /= poly.Count;
            IEnumerator Shot(string name, Vector3 at, float dist, float yaw)
            {
                rig.Yaw = yaw; rig.Jump(at, dist);
                for (int f = 0; f < 25; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                Debug.Log($"parade {scene}: picture {name}");
            }
            yield return Shot("1-plateau-play-height", WorldKit.ToWorld(cx, cy), 40f, 0f);
            yield return Shot("2-plateau-side-close", WorldKit.ToWorld(cx, cy), 18f, 90f);
            // The hero to the plateau's middle: the sim walks him round to the ramp.
            Send(new HeroMove { pos = new Vector2(cx, cy) }, "hero up");
            float top = Ground.HeightOf(0), best = 99f; bool half = false;
            Debug.Log($"parade {scene}: plateau 0 is {top:0.0} m high");
            float until = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < until)
            {
                var c = Cur;
                float g = Ground.At(c.HeroX, c.HeroY);
                if (!half && g > top * 0.35f && g < top * 0.65f)
                {
                    half = true;
                    Pause();
                    var hero = WorldKit.ToWorld(c.HeroX, c.HeroY);
                    Debug.Log($"parade {scene}: hero halfway up at ({c.HeroX:0.0}, {c.HeroY:0.0}), ground {g:0.00} m");
                    yield return Shot("3-hero-halfway-up-the-ramp", hero, 12f, 300f);
                    ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                }
                if (Vector2.Distance(new Vector2(c.HeroX, c.HeroY), new Vector2(cx, cy)) < 1f) break;
                yield return null;
            }
            var e = Cur;
            Debug.Log($"parade {scene}: hero at ({e.HeroX:0.0}, {e.HeroY:0.0}), ground there {Ground.At(e.HeroX, e.HeroY):0.00} m");
            Check("the hero went up the ramp", half, half ? "pictured halfway" : "never between a third and two thirds of the plateau's height");
            yield return Shot("4-hero-on-top", WorldKit.ToWorld(e.HeroX, e.HeroY), 16f, 300f);

            // 16 Nov, sim 1e69c97 (rules 20, design's extra shot): a floor change is a wall, so the hero clicked onto the pad from its
            // side walks round to the ramp's foot and up, never up the side. He is first sent down beside the pad's west side, then
            // clicked to its middle; his ground is watched for any jump of more than 1.5 m between two frames, and he is pictured near
            // the foot (the ramp's middle, out by its plateau's slope length).
            var (rax, ray, rbx, rby) = ramps[0];
            var rmid = new Vector2((rax + rbx) / 2f, (ray + rby) / 2f);
            var outward = (rmid - new Vector2(cx, cy)).normalized;
            // The slope's length, measured on the rules' own ground height: out from the ramp's top edge until the ground is flat again.
            float run = 0.5f;
            while (run < 40f && map.HeightAt(rmid.x + outward.x * run, rmid.y + outward.y * run) > 0.01f) run += 0.25f;
            var foot = rmid + outward * run;
            float minX = float.MaxValue; foreach (var (x, y) in poly) minX = Mathf.Min(minX, x);
            var beside = new Vector2(minX - 3f, cy);
            Debug.Log($"parade {scene}: ramp foot at ({foot.x:0.0}, {foot.y:0.0}), slope {run:0.0} m; hero sent beside the pad at ({beside.x:0.0}, {beside.y:0.0})");
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            Send(new HeroMove { pos = beside }, "hero beside the pad");
            yield return WaitFor(() => Vector2.Distance(new Vector2(Cur.HeroX, Cur.HeroY), beside) < 1.2f, 40f);
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            var b0 = Cur;
            Debug.Log($"parade {scene}: hero beside the pad at ({b0.HeroX:0.0}, {b0.HeroY:0.0}), ground {Ground.At(b0.HeroX, b0.HeroY):0.00} m");
            Send(new HeroMove { pos = new Vector2(cx, cy) }, "hero clicked onto the pad from its side");
            // 20 Nov: "by the ramp" is judged on the ground under him (he was seen part way up a slope, and his ground never jumped),
            // not on passing within 2 m of one guessed foot point: a plateau has several ramps and none need point away from its
            // middle (the abbey's run outside the plateaus since cb1ff8d7), so the old point was 9 to 13 m from where he really walked.
            float lastG = Ground.At(b0.HeroX, b0.HeroY), jump = 0f, nearFoot = 99f; bool footShot = false, onSlope = false;
            until = Time.realtimeSinceStartup + 50f;
            while (Time.realtimeSinceStartup < until)
            {
                var c = Cur;
                float g = Ground.At(c.HeroX, c.HeroY);
                jump = Mathf.Max(jump, Mathf.Abs(g - lastG)); lastG = g;
                float df = Vector2.Distance(new Vector2(c.HeroX, c.HeroY), foot);
                nearFoot = Mathf.Min(nearFoot, df);
                if (g > top * 0.2f && g < top * 0.8f) onSlope = true;
                if (!footShot && g > top * 0.1f && g < top * 0.4f)
                {
                    footShot = true;
                    Pause();
                    Debug.Log($"parade {scene}: hero at the ramp foot ({c.HeroX:0.0}, {c.HeroY:0.0}), ground {g:0.00} m");
                    yield return Shot("5-hero-clicked-from-the-side-at-the-ramp-foot", WorldKit.ToWorld(c.HeroX, c.HeroY), 16f, 300f);
                    ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                }
                if (Vector2.Distance(new Vector2(c.HeroX, c.HeroY), new Vector2(cx, cy)) < 1f) break;
                yield return null;
            }
            var f2 = Cur;
            float g2 = Ground.At(f2.HeroX, f2.HeroY);
            Check("clicked from the side, he walks round by the ramp", onSlope && jump < 1.5f && g2 > top * 0.9f,
                $"{(onSlope ? "seen part way up a slope" : "never seen on a slope")}, closest to the first ramp's foot {nearFoot:0.0} m, biggest ground step between frames {jump:0.00} m, ends at ({f2.HeroX:0.0}, {f2.HeroY:0.0}) ground {g2:0.00} m");

            // 20 Nov (rules 92: a building may stand on a ramp, its floor the highest ground under it): an arrow tower halfway down each
            // ramp, pictured; under each, a plinth from its floor to the slope: its top at the floor (1 cm), every point of its bottom
            // edge at or under the ground (at most PlinthSink plus 2 cm under), so no gap and no floating corner.
            Send(new DebugBuildRadius { tiles = 120f }, "radius");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");   // core c67de2c5: building on a slope needs stone, open from level 2
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 2000 }, it);   // block: the stone wall laid beside a tower
            yield return new WaitForSeconds(0.5f);
            int gw = map.GridWidth, gh = map.GridHeight; float gc = map.GridCell;
            var rampSpots = new List<Vector2>();
            for (int i = 0; i < gw * gh && map.GridRamp.Length == gw * gh; i++)
            {
                if (!map.GridRamp[i] || map.GridLevel[i] != 0 || map.GridRampRise[i] < 0.4f || map.GridRampRise[i] > 0.6f) continue;
                var cc = new Vector2(map.GridOriginX + (i % gw + 0.5f) * gc, map.GridOriginY + (i / gw + 0.5f) * gc);
                bool sameRamp = false; foreach (var r in rampSpots) if (Vector2.Distance(r, cc) < 8f) sameRamp = true;
                if (!sameRamp) rampSpots.Add(cc);
            }
            var B = WorldGame.Current.Buildings;
            int lastId = 0; float lastX = 0f, lastY = 0f, lastYaw = 300f;
            int placedOnRamps = 0, plinths = 0, k = 0, unfinished = 0, baseSamples = 0; float worstSpread = 0f; var baseColours = new List<string>(); float worstTop = 0f, worstGap = 0f, worstUnder = 0f; string refused = "";
            foreach (var spot in rampSpots)
            {
                k++;
                Vector2? placedAt = null;
                yield return PlaceFirst("arrow_tower", Around(spot, 1f, 2), v => placedAt = v);
                if (placedAt == null) { refused += $"({spot.x:0.0}, {spot.y:0.0}) "; continue; }
                placedOnRamps++;
                // 20 Nov (his review: the pictures showed the scaffold): pictured once the tower is finished. The game runs fast until it
                // stops rising (60 s at most), then back to normal speed.
                ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
                bool Rising()
                {
                    var r = Cur;
                    for (int i = 0; i < r.BuildingCount; i++)
                        if (Vector2.Distance(new Vector2(r.BuildingX[i], r.BuildingY[i]), placedAt.Value) < 1.5f) return r.BuildingRising[i];
                    return true;
                }
                yield return WaitFor(() => !Rising(), 60f);
                bool finished = !Rising(); if (!finished) unfinished++;
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                yield return new WaitForSeconds(1.5f);
                var c = Cur; int id = 0; float bx = 0f, by = 0f, bhalf = 0f;
                for (int i = 0; i < c.BuildingCount; i++)
                    if (Vector2.Distance(new Vector2(c.BuildingX[i], c.BuildingY[i]), placedAt.Value) < 1.5f) { id = c.BuildingId[i]; bx = c.BuildingX[i]; by = c.BuildingY[i]; bhalf = c.BuildingHalf[i]; }
                var pl = id != 0 ? B.PlinthOf(id) : null;
                if (pl != null)
                {
                    plinths++;
                    worstTop = Mathf.Max(worstTop, Mathf.Abs(pl.Floor - Ground.Footprint(bx, by, bhalf > 0f ? bhalf : RenderSnapshot.TileSize / 2f)));
                    foreach (var b in pl.Bottom)
                    {
                        float under = Ground.At(b.x, b.z) - b.y;   // how far its bottom is under the ground there
                        if (under < 0f) worstGap = Mathf.Max(worstGap, -under); else worstUnder = Mathf.Max(worstUnder, under);
                    }
                }
                // 20 Nov (his review: show it from every side): one close picture side on, square to the slope, then the four sides.
                var towerAt = WorldKit.ToWorld(bx, by, 1f);
                if (pl != null) { lastId = id; lastX = bx; lastY = by; lastYaw = map.GridRampUpX.Length > 0 ? SideOnYaw(bx, by) : 300f; }
                yield return Shot($"{5 + k}-tower-on-ramp-{k}-close-side-on", towerAt, 6f, map.GridRampUpX.Length > 0 ? SideOnYaw(bx, by) : 300f);
                // 20 Nov (his words: "It still looks brown, it should be grey at least"): the base's colour read on the picture, from two
                // opposite sides (one in the sun, one in the shade), as lit in the game and as painted (the colour only view).
                if (pl != null)
                {
                    float yaw0 = map.GridRampUpX.Length > 0 ? SideOnYaw(bx, by) : 300f;
                    foreach (float yaw in new[] { yaw0, yaw0 + 180f })
                    {
                        rig.Yaw = yaw; rig.Jump(towerAt, 6f);
                        for (int f = 0; f < 6; f++) { FrameCap.Stir(); yield return null; }
                        foreach (bool painted in new[] { false, true })
                        {
                            float viewWas = Shader.GetGlobalFloat("_HollowtideView");
                            if (painted) Shader.SetGlobalFloat("_HollowtideView", 4f);
                            FrameCap.Stir(); yield return null;
                            yield return new WaitForEndOfFrame();
                            var shot = ScreenCapture.CaptureScreenshotAsTexture();
                            Shader.SetGlobalFloat("_HollowtideView", viewWas);
                            var cam = Camera.main;
                            for (int sd = 0; sd < 4 && cam != null; sd++)
                            {
                                Vector2 ea = pl.Corners[sd], eb = pl.Corners[(sd + 1) % 4], em = (ea + eb) * 0.5f;
                                var faceOut = new Vector3(eb.y - ea.y, 0f, -(eb.x - ea.x)).normalized;
                                if (Vector3.Dot(faceOut, new Vector3(em.x - bx, 0f, em.y - by)) < 0f) faceOut = -faceOut;
                                float groundMid = Ground.At(em.x, em.y);
                                if (pl.Floor - groundMid < 0.15f || Vector3.Dot(faceOut, cam.transform.forward) > -0.2f) continue;   // too low to read, or turned away
                                var sp = cam.WorldToScreenPoint(new Vector3(em.x, (pl.Floor + groundMid) * 0.5f, em.y) + faceOut * 0.02f);
                                float sx = sp.x * shot.width / Screen.width, sy = sp.y * shot.height / Screen.height;
                                if (sp.z <= 0f || sx < 3 || sy < 3 || sx > shot.width - 4 || sy > shot.height - 4) continue;
                                Color sum = Color.black;
                                for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++) sum += shot.GetPixel((int)sx + dx, (int)sy + dy);
                                var col = sum / 25f;
                                float hi = Mathf.Max(col.r, Mathf.Max(col.g, col.b)), lo = Mathf.Min(col.r, Mathf.Min(col.g, col.b)), spread = hi > 0.01f ? (hi - lo) / hi : 0f;
                                string line = $"tower {k} side {sd} seen from {yaw % 360f:0} {(painted ? "painted" : "lit")}: rgb {col.r * 255f:0} {col.g * 255f:0} {col.b * 255f:0}, spread {spread * 100f:0} percent";
                                Debug.Log($"parade {scene}: base colour {line}");
                                baseColours.Add(line);
                                if (!painted) { baseSamples++; worstSpread = Mathf.Max(worstSpread, spread); }
                            }
                            Object.Destroy(shot);
                        }
                    }
                }
                yield return PhotoAround(dir, $"{5 + k}-tower-on-ramp-{k}", towerAt, 10f);
            }
            // Any slope: the same plinth shape (BuildingRenderer.PlanPlinth) on made up ramps (flat, a slope, flat) at 1 in 3, 2 in 3 and
            // 1 in 1, footprints of 2 and 3 m at the foot, the middle and the top; its floor the rules' (MapView.HighestUnder). Its bottom
            // edge, sampled every 5 cm, must stay at or under the ground (no gap) and its top at the floor.
            float madeGap = 0f; int madePlinths = 0; string madeLine = "";
            foreach (float grade in new[] { 1f / 3f, 2f / 3f, 1f })
            {
                float runLen = 6f; float Slope(float x, float y) => grade * Mathf.Clamp(y, 0f, runLen);
                float gradeGap = 0f;
                foreach (float bh in new[] { 1f, 1.5f })
                    foreach (float py in new[] { 0f, runLen * 0.5f, runLen })
                    {
                        float floor = MapView.HighestUnder(Slope, 0.5f, py, bh);
                        var plan = Hollowtide.World.BuildingRenderer.PlanPlinth(Slope, 0.5f, py, bh, floor);
                        if (plan == null) continue;
                        madePlinths++;
                        for (int c = 0; c < 4; c++)
                            for (int q = 0; q + 1 < plan.PerEdge; q++)
                            {
                                Vector3 a = plan.Bottom[c * plan.PerEdge + q], b = plan.Bottom[c * plan.PerEdge + q + 1];
                                for (float u = 0f; u <= 1f; u += 0.05f / Mathf.Max(0.05f, Vector3.Distance(a, b)))
                                {
                                    var at = Vector3.Lerp(a, b, u);
                                    gradeGap = Mathf.Max(gradeGap, at.y - Slope(at.x, at.z));   // above the ground: a gap
                                }
                            }
                    }
                madeLine += $"grade {grade:0.00}: worst gap {Mathf.Max(0f, gradeGap) * 100f:0.0} cm; ";
                madeGap = Mathf.Max(madeGap, gradeGap);
            }
            // 26 Nov (his shot: towers at a cliff top on a wall pillar down the cliff): a made up cliff (6 m from y = 0 on, 0 before it)
            // and footprints standing on the top whose very edge (the full half width) is 2 cm across the border: the rules read the
            // ground at 0.95 of the half width, so they stand on the top and the plan must be none (no plinth on a cliff). The same
            // footprint on a ramp (a 1 in 2 slope) keeps its plinth.
            int cliffPlinths = 0, cliffTried = 0, rampKept = 0;
            foreach (float cliffHalf in new[] { 1f, 1.5f })
                foreach (float across in new[] { 0.02f, 0.04f })
                {
                    float Cliff(float x, float y) => y >= 0f ? 6f : 0f;
                    float cliffY = cliffHalf - across;
                    float floor = MapView.HighestUnder(Cliff, 0.5f, cliffY, cliffHalf);
                    cliffTried++;
                    if (Hollowtide.World.BuildingRenderer.PlanPlinth(Cliff, 0.5f, cliffY, cliffHalf, floor) != null) cliffPlinths++;
                    float Ramp(float x, float y) => 0.5f * Mathf.Clamp(y, 0f, 6f);
                    float rf = MapView.HighestUnder(Ramp, 0.5f, 3f, cliffHalf);
                    if (Hollowtide.World.BuildingRenderer.PlanPlinth(Ramp, 0.5f, 3f, cliffHalf, rf) != null) rampKept++;
                }
            Check("no plinth at a cliff top: footprints standing on the top, their edge 2 and 4 cm over the border, get none", cliffTried > 0 && cliffPlinths == 0, $"{cliffPlinths} of {cliffTried} got a plinth");
            Check("a footprint on a ramp keeps its plinth", rampKept == cliffTried, $"{rampKept} of {cliffTried}");
            // FTT-216 again (Codex: the brick sides sampled the tile's very edge): a footprint on a ramp (so it has a plinth) whose west edge
            // is 2 cm over a 6 m cliff. The bricks of the west side must stop where the plain skin stops (the ground the rules read, 0.95 of
            // the half width), which is on the ramp (1 to 2 m up), never down the cliff (-5 m).
            float RampAndCliff(float x, float y) => (x < 0f ? -6f : 0f) + 0.5f * Mathf.Clamp(y, 0f, 6f);
            float rcFloor = MapView.HighestUnder(RampAndCliff, 0.98f, 3f, 1f);
            var rcPlan = Hollowtide.World.BuildingRenderer.PlanPlinth(RampAndCliff, 0.98f, 3f, 1f, rcFloor);
            float westLowest = rcPlan != null ? Hollowtide.World.BuildingRenderer.SideLowest(rcPlan, 3) : -99f;
            Check("brick sides at a cliff top stop at the ground the footprint stands on", rcPlan != null && westLowest > 0.5f, rcPlan == null ? "no plinth planned" : $"west side bricks reach down to {westLowest:0.00} m (the cliff is at -6)");
            // 20 Nov (his pick, B: the base takes a lamp's glow like the stone beside it): the last tower with a base, a stone wall laid
            // beside it, pictured in daylight and at dusk; the base's and the wall's colours logged in each, judged in daylight.
            var lastBase = lastId != 0 ? B.PlinthOf(lastId) : null;
            float tintGap = 99f; string tintLine = "not read";
            if (lastBase?.Body != null)
            {
                string wallSaid = null;
                ui.Send(new PlaceWall { kind = "stone", from = new Vector2(lastX + 3f, lastY - 1.5f), to = new Vector2(lastX + 3f, lastY + 1.5f) }, r => wallSaid = r.ok ? "ok" : r.reason);
                for (float t0 = Time.realtimeSinceStartup; wallSaid == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                Debug.Log($"parade {scene}: stone wall beside the last tower: {wallSaid ?? "no answer"}");
                yield return new WaitForSeconds(2f);
                var subject = WorldKit.ToWorld(lastX + 1.5f, lastY, 1f);
                foreach (var (phase, name) in new[] { ("Day", "base-and-wall-daylight"), ("Dusk", "base-and-wall-dusk") })
                {
                    Send(new DebugSetPhase { phase = phase }, phase);
                    yield return new WaitForSeconds(2f);
                    // 20 Nov (side build of 9653d2ae: a tree's crown filled the view): the four sides are tried in turn, the first that shows
                    // both the base and the wall in stone is read and pictured.
                    bool seen = false;
                    foreach (float tryYaw in new[] { lastYaw, lastYaw + 90f, lastYaw + 180f, lastYaw + 270f })
                    {
                    if (seen) break;
                    rig.Yaw = tryYaw; rig.Jump(subject, 10f);   // both the base and the wall in the picture
                    for (int f = 0; f < 6; f++) { FrameCap.Stir(); yield return null; }
                    // 20 Nov (side build of bb2d7de2: both readings were grass, 95 163 23): each reading is taken where the colour only
                    // view shows stone (within 30 of the stone's painted 191 183 171), on the base's and the wall's faces turned to the camera.
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    float viewWas = Shader.GetGlobalFloat("_HollowtideView");
                    Shader.SetGlobalFloat("_HollowtideView", 4f);
                    FrameCap.Stir(); yield return null;
                    yield return new WaitForEndOfFrame();
                    var paintedShot = ScreenCapture.CaptureScreenshotAsTexture();
                    Shader.SetGlobalFloat("_HollowtideView", viewWas);
                    var cam = Camera.main;
                    Color Read(Texture2D tex, Vector3 at)   // alpha 0: off the picture
                    {
                        var sp = cam.WorldToScreenPoint(at);
                        float sx = sp.x * tex.width / Screen.width, sy = sp.y * tex.height / Screen.height;
                        if (sp.z <= 0f || sx < 3 || sy < 3 || sx > tex.width - 4 || sy > tex.height - 4) return new Color(0f, 0f, 0f, 0f);
                        Color sum = Color.black;
                        for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++) sum += tex.GetPixel((int)sx + dx, (int)sy + dy);
                        var col = sum / 25f; col.a = 1f;
                        return col;
                    }
                    string Say(Color c) => c.a < 0.5f ? "not found" : $"rgb {c.r * 255f:0} {c.g * 255f:0} {c.b * 255f:0}";
                    // Stone, not grass or sky, in the colour only view: the stone wall's own cells are tan (219 198 134, 205 151 74), so only
                    // green (grass, leaves) and nothing at all are refused.
                    bool Stone(Color c) => c.a > 0.5f && c.r + c.g + c.b > 0.3f && !(c.g > c.r * 1.2f && c.g > c.b * 1.3f);
                    string tried = "";
                    // 20 Nov (side build of 157ae485: one point on the base and one on the wall each landed on a different stone of the
                    // same pattern, 187 176 156 against 207 193 132): the average over every point of the face that shows stone.
                    Color FirstStone(string what, IEnumerable<Vector3> candidates, out Color paintedAt)
                    {
                        int n = 0, got = 0; paintedAt = new Color(0f, 0f, 0f, 0f);
                        Color litSum = Color.black, paintSum = Color.black;
                        foreach (var at in candidates)
                        {
                            n++;
                            var painted = Read(paintedShot, at);
                            if (!Stone(painted)) continue;
                            var lit = Read(shot, at);
                            if (lit.a < 0.5f) continue;
                            litSum += lit; paintSum += painted; got++;
                        }
                        if (n == 0) tried += $"{what}: no face turned to the camera; ";
                        if (got == 0) { tried += $"{what}: no stone among {n} points; "; return new Color(0f, 0f, 0f, 0f); }
                        tried += $"{what}: {got} of {n} points on stone; ";
                        paintedAt = paintSum / got; paintedAt.a = 1f;
                        var litAvg = litSum / got; litAvg.a = 1f;
                        return litAvg;
                    }
                    IEnumerable<Vector3> BaseSpots()
                    {
                        for (int sd = 0; sd < 4; sd++)
                        {
                            Vector2 ea = lastBase.Corners[sd], eb = lastBase.Corners[(sd + 1) % 4];
                            var faceOut = new Vector3(eb.y - ea.y, 0f, -(eb.x - ea.x)).normalized;
                            if (Vector3.Dot(faceOut, new Vector3((ea.x + eb.x) * 0.5f - lastX, 0f, (ea.y + eb.y) * 0.5f - lastY)) < 0f) faceOut = -faceOut;
                            if (Vector3.Dot(faceOut, cam.transform.forward) > -0.2f) continue;
                            for (float along = 0.1f; along < 0.95f; along += 0.1f)
                            {
                                var e = Vector2.Lerp(ea, eb, along); float g = Ground.At(e.x, e.y);
                                for (float up = 0.15f; up < 0.9f; up += 0.15f) yield return new Vector3(e.x, Mathf.Lerp(g, lastBase.Floor, up), e.y) + faceOut * 0.02f;
                            }
                        }
                    }
                    IEnumerable<Vector3> WallSpots()
                    {
                        foreach (float side in new[] { -1f, 1f })
                        {
                            var faceOut = new Vector3(side, 0f, 0f);   // the wall runs north to south at lastX + 3: its faces look east and west
                            if (Vector3.Dot(faceOut, cam.transform.forward) > -0.2f) continue;
                            for (float dy = -1.2f; dy <= 1.21f; dy += 0.3f)
                                for (float up = 0.4f; up <= 1.61f; up += 0.2f)
                                    yield return new Vector3(lastX + 3f, Ground.At(lastX + 3f, lastY + dy) + up, lastY + dy) + faceOut * (WallRenderer.Thickness * 0.5f + 0.02f);
                        }
                    }
                    var baseCol = FirstStone("base", BaseSpots(), out var basePainted);
                    var wallCol = FirstStone("wall", WallSpots(), out var wallPainted);
                    if (tried.Length > 0) Debug.Log($"parade {scene}: {name} from {tryYaw % 360f:0}: {tried}");
                    Object.Destroy(paintedShot);
                    Debug.Log($"parade {scene}: {name}: base lit {Say(baseCol)} painted {Say(basePainted)}, stone wall lit {Say(wallCol)} painted {Say(wallPainted)}");
                    if (phase == "Day" && basePainted.a > 0.5f && wallPainted.a > 0.5f)
                    {
                        // 20 Nov (shift-audit: the base and the wall face the sun at different angles, so a lit comparison mixes colour with
                        // light): the same stone is judged on the colour only view, each colour's share of the three; the lit reading only
                        // has to be neither black nor glowing.
                        float bs = basePainted.r + basePainted.g + basePainted.b, ws = wallPainted.r + wallPainted.g + wallPainted.b;
                        if (bs > 0.02f && ws > 0.02f)
                            tintGap = Mathf.Max(Mathf.Abs(basePainted.r / bs - wallPainted.r / ws), Mathf.Max(Mathf.Abs(basePainted.g / bs - wallPainted.g / ws), Mathf.Abs(basePainted.b / bs - wallPainted.b / ws)));
                        float litSum = baseCol.r + baseCol.g + baseCol.b;
                        if (baseCol.a < 0.5f || litSum < 0.25f || Mathf.Max(baseCol.r, Mathf.Max(baseCol.g, baseCol.b)) > 0.99f) tintGap = Mathf.Max(tintGap, 0.5f);   // black or glowing
                        tintLine = $"painted: base {Say(basePainted)}, stone wall {Say(wallPainted)}; lit: base {Say(baseCol)}, stone wall {Say(wallCol)}";
                    }
                    Object.Destroy(shot);
                    if (baseCol.a > 0.5f && wallCol.a > 0.5f) { seen = true; yield return Shot(name, subject, 10f, tryYaw); }
                    }
                    if (!seen) yield return Shot(name, subject, 7f, lastYaw);
                }
                Send(new DebugSetPhase { phase = "Day" }, "day");
            }
            // 20 Nov: the stone's own colour is a light warm grey (painted 191 183 171), so "grey" is judged against the stone wall in the
            // same light, not as an absolute: the base's tint (each colour's share of the three) within 3 points of the wall's, in daylight.
            // Every face's reading stays in the log (lit and painted) beside it.
            // 26 Nov (card rampcheck-back): the base colour and the building on each ramp checks, retired in af5d4c54 while no building
            // could stand on a sloped tile (rules 127 to 129), are back: rules 130 (FTT-206) lets buildings stand on ramps again.
            Check("the base under a tower on a ramp is the same stone as the wall beside it (painted tint within 3 points) and lit neither black nor glowing",
                  tintGap <= 0.03f, $"tint gap {(tintGap < 50f ? tintGap * 100f : 99f):0.0} points ({tintLine}); faces: {baseSamples} read, widest spread {worstSpread * 100f:0} percent; " + string.Join("; ", baseColours));
            Check("the plinth closes on any slope: made up ramps at 1 in 3, 2 in 3 and 1 in 1, its bottom edge never above the ground", madePlinths > 0 && madeGap <= 0.001f, $"{madePlinths} plinths; {madeLine}");
            Check("a building on each ramp stands on a plinth from its floor to the slope: top at the floor, no gap, no floating corner",
                  rampSpots.Count > 0 && placedOnRamps == rampSpots.Count && plinths == placedOnRamps && unfinished == 0 && worstTop <= 0.01f && worstGap <= 0.001f && worstUnder <= Hollowtide.World.BuildingRenderer.PlinthSink + 0.02f,
                  $"{rampSpots.Count} ramps, {placedOnRamps} towers placed ({unfinished} still rising after 60 s){(refused.Length > 0 ? ", refused at " + refused : "")}, {plinths} plinths; top off the floor {worstTop * 100f:0.0} cm, bottom over the ground {worstGap * 100f:0.0} cm, under it {worstUnder * 100f:0} cm; pictures 6 on");
        }
    }
}
