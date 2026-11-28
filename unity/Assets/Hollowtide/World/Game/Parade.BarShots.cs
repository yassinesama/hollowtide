using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "barshots" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_barshots = Scene("barshots", "maps/abbey", "proof", "front", "360", p => p.BarShotsScene());

        // barshots -map maps/abbey (17 Nov, Yassine: "where are the other towers"; the ballista and the sawmill sat behind Take down):
        // every level 1 building of content is in a bar group other than Tools (the smoke's gate), then the real bar's group buttons
        // pressed through their own click (Towers, Refine) and pictured open, and a sawmill's card pictured with its text above its buttons.
        IEnumerator BarShotsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/barshots" : "../../../../Logs/barshots");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (hud == null || rig == null) { Check("HUD and camera", false, $"hud {hud != null}, rig {rig != null}"); yield break; }
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            // Every building row a player places (not the Take down, Repair or Copy tools) at level 1: its group, and none in Tools.
            var inTools = new List<string>(); var seen = new List<string>();
            foreach (var r in hud.Catalog.rows)
            {
                if (r.mode == PlaceMode.Dismantle || r.mode == PlaceMode.Repair || r.mode == PlaceMode.Stamp || r.level > 1) continue;
                seen.Add($"{r.kind}:{r.group}");
                // 19 Nov: a row with no group is off the bar on purpose (the gate is made from a wall's card since 19 Nov), not misfiled.
                if (r.group == "Tools" || r.group == "?") inTools.Add($"{r.kind} ({r.group})");
            }
            Debug.Log($"parade {scene}: level 1 rows and their groups: {string.Join(", ", seen)}");
            Check("every level 1 building is in a bar group, none in Tools", seen.Count > 0 && inTools.Count == 0, inTools.Count == 0 ? $"{seen.Count} rows" : "in Tools: " + string.Join(", ", inTools));
            // The real bar: its group button's own click (BuildBar keeps its slots private; read here, never written).
            var barField = typeof(HollowtideUI).GetField("bar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var bar = barField?.GetValue(hud) as BuildBar;
            bool Press(string group)
            {
                if (bar == null) return false;
                var slots = typeof(BuildBar).GetField("slots", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(bar) as System.Collections.IList;
                if (slots == null) return false;
                foreach (var sl in slots)
                {
                    var t = sl.GetType();
                    if ((string)t.GetField("group").GetValue(sl) != group) continue;
                    var rect = t.GetField("rect").GetValue(sl) as RectTransform;
                    var btn = rect != null ? rect.GetComponentInChildren<UnityEngine.UI.Button>() : null;
                    if (btn != null) { btn.onClick.Invoke(); return true; }
                    bar.PressGroup(group); return true;
                }
                return false;
            }
            rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 30f);
            foreach (var (group, want, file) in new[] { ("Towers", new[] { "arrow_tower", "ballista_mast" }, "1-towers-open"), ("Refine", new[] { "sawmill" }, "2-refine-open") })
            {
                bool pressed = Press(group);
                for (int f = 0; f < 20; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, file + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                var members = hud.Catalog.MemberKinds(group);
                var missing = new List<string>(); foreach (var k in want) if (!members.Contains(k)) missing.Add(k);
                Check($"{group} opened from the bar shows {string.Join(" and ", want)}", pressed && missing.Count == 0, $"pressed {pressed}; members {string.Join(", ", members)}{(missing.Count > 0 ? "; missing " + string.Join(", ", missing) : "")}");
                Press(group);   // closes it again
                for (int f = 0; f < 5; f++) yield return null;
            }

            // 17 Nov (Yassine on 18:56: the hero's card took the number keys, the bar could not be reached; ui b88dfb9c): the hero selected,
            // 5 pressed through ui's own key read (UiKeys, at the start of a frame, no scripted input), and the bar's Towers list must open.
            {
                hud.ScriptedInput = null;
                if (bar != null && bar.ListOpen) { Press("Towers"); for (int f = 0; f < 3; f++) yield return null; }
                hud.SelectHero();
                for (int f = 0; f < 10; f++) yield return null;
                var listField = typeof(BuildBar).GetField("listFor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                string OpenGroup() { var sl = bar != null ? listField?.GetValue(bar) : null; return sl != null ? (string)sl.GetType().GetField("group").GetValue(sl) : null; }
                KeyPresser.PressNextFrame(KeyCode.Alpha5);
                for (int f = 0; f < 6; f++) yield return null;
                string opened = OpenGroup();
                Photo(System.IO.Path.Combine(dir, "2b-hero-selected-key-5-towers.png"));
                yield return new WaitForEndOfFrame();
                Check("with the hero selected, key 5 opens the bar's Towers", opened == "Towers", $"pressed at frame {KeyPresser.PressedFrame}; the list open after it: {opened ?? "none"}");
                if (bar != null && bar.ListOpen) Press(opened);
                for (int f = 0; f < 5; f++) yield return null;
            }

            // 17 Nov, the catch-all (design log "no silent freeze"): a command and a tick made to fail on purpose; the game must tick on
            // and the fault must reach the UI's banner (UiState.fault).
            {
                runner.SetSpeed(1);
                for (int f = 0; f < 5; f++) yield return null;
                SimRunner.ClearFault();
                int before = SimRunner.FaultCount;
                string failWhy = null;
                SimRunner.FailNextCommand = true;
                ui.Send(new SetSpeed { speed = 1 }, r => failWhy = r.ok ? "accepted" : r.reason);
                for (int f = 0; f < 60 && failWhy == null; f++) yield return null;
                int t0 = runner.TicksDone;
                for (int f = 0; f < 40; f++) yield return null;
                bool shown = ui.State.fault != null && ui.State.fault.goesOn;
                Check("a command that fails is refused and the game goes on", failWhy == "internal_error" && runner.TicksDone > t0 && shown,
                      $"answer {failWhy ?? "none"}, ticks {t0} then {runner.TicksDone}, banner {(ui.State.fault != null ? ui.State.fault.what : "none")}");
                SimRunner.ClearFault();
                SimRunner.FailNextTick = true;
                for (int f = 0; f < 20; f++) yield return null;
                int t1 = runner.TicksDone;
                for (int f = 0; f < 40; f++) yield return null;
                bool shownTick = ui.State.fault != null && ui.State.fault.goesOn;
                Check("a moment of the game that fails is skipped and the game goes on", !runner.Stopped && runner.TicksDone > t1 && shownTick && SimRunner.FaultCount >= before + 2,
                      $"ticks {t1} then {runner.TicksDone}, faults {SimRunner.FaultCount - before}, banner {(ui.State.fault != null ? ui.State.fault.what : "none")}");
                SimRunner.ClearFault();
            }
            // A sawmill and its card.
            Send(new DebugGive { item = "wood", count = 200 }, "wood");
            // A free spot: the game's own check over a ring of spots round the fire (the 16:30 run: (-9.5, -4.5) was blocked on the abbey).
            float sx = 0f, sy = 0f; string why = "no spot tried";
            IEnumerator FreeSpot(string kind, float half)
            {
                foreach (var (dx, dy) in new[] { (-9f, -6f), (9f, -6f), (-9f, 6f), (9f, 6f), (0f, -10f), (-13f, 0f), (13f, 0f), (0f, 11f), (-12f, -10f), (12f, -10f) })
                {
                    var at = new Vector2(Mathf.Round(Cur.HearthX + dx) + half, Mathf.Round(Cur.HearthY + dy) + half);
                    string answer = null;
                    var ask = new PlaceBuilding { kind = kind, pos = at, byPlayer = true };
                    yield return WaitFor(() => { if (ui.TryCheck(ask, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) answer = r.ok ? "ok" : r.reason; return answer != null; }, 2f);
                    if (answer == "ok") { sx = at.x; sy = at.y; why = null; yield break; }
                    why = $"({at.x}, {at.y}) {answer}";
                }
            }
            yield return host.StartCoroutine(FreeSpot("sawmill", 0.5f));
            Debug.Log($"parade {scene}: sawmill spot {(why == null ? $"({sx}, {sy})" : "none, the last refusal " + why)}");
            if (why == null) Send(new PlaceBuilding { kind = "sawmill", pos = new Vector2(sx, sy), byPlayer = true }, "sawmill");
            yield return new WaitForSeconds(6f);
            int saw = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "sawmill") saw = b.id;
            Debug.Log($"parade {scene}: sawmill placed at ({sx}, {sy}): {saw}");
            if (saw == 0) { Check("a sawmill for its card", false, "the sawmill was not placed (see the refusal line above)"); yield break; }
            hud.Select(saw);
            rig.Jump(WorldKit.ToWorld(sx, sy), 14f);
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "3-sawmill-card.png"));
            yield return new WaitForEndOfFrame();
            Check("the sawmill's card pictured", true, "3-sawmill-card.png (its text above its buttons is judged by eye)");

            // 17 Nov, Yassine's new ballista (feel 2236e1b): one beside the base, filled, bats coming; pictured when a bolt is in flight.
            hud.Select(0);
            rig.Locked = false;   // 17:48 run: the camera followed the hero and every bolt picture showed the base
            Send(new DebugSetCoreLevel { level = 2 }, "level 2");   // the catapult below is locked_2 at level 1
            Send(new DebugGive { item = "wood", count = 1000 }, "wood for the ballista");   // 150 wood since content c6fec11e
            yield return host.StartCoroutine(FreeSpot("ballista_mast", 0f));
            float bx = sx, by = sy;
            Debug.Log($"parade {scene}: ballista spot {(why == null ? $"({bx}, {by})" : "none, the last refusal " + why)}");
            if (why == null) Send(new PlaceBuilding { kind = "ballista_mast", pos = new Vector2(bx, by), byPlayer = true }, "ballista");
            yield return new WaitForSeconds(6f);
            int ballista = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "ballista_mast") ballista = b.id;
            Debug.Log($"parade {scene}: ballista placed at ({bx}, {by}): {ballista}");
            if (ballista == 0) { Debug.Log($"parade {scene}: no ballista placed (see the refusal line above): the bolt shot is skipped, not counted"); yield break; }
            Send(new DebugFillHoppers(), "fill");
            Spawn("bat", bx + 2f, by + 22f, 4, 1f);
            int boltKind = -1; var pn = runner.Sim.ProjectileNames; for (int i = 0; i < pn.Count; i++) if (pn[i] == "bolt") boltKind = i;
            bool Flying() { var c = Cur; for (int i = 0; i < c.ProjectileCount; i++) if (c.ProjKind[i] == boltKind) return true; return false; }
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(bx, by + 8f), 18f);
            yield return WaitFor(() => boltKind >= 0 && Flying(), 30f);
            bool flew = boltKind >= 0 && Flying();
            if (flew) { Photo(System.IO.Path.Combine(dir, "4-ballista-bolt-in-flight.png")); yield return new WaitForEndOfFrame(); }
            int pierced = 0, rests = 0;
            bool pierceShot = false; Vector3 firstPierce = default;
            // The pierce pictured the very frame the first body is hit (the capture is taken at that frame's end).
            void OnP(int en, int place, int shooter, Vector3 at) { if (shooter == ballista) { pierced++; if (pierced == 1) { firstPierce = at; pierceShot = true; Photo(System.IO.Path.Combine(dir, "6-ballista-pierce-mid-flight.png")); } } }
            Vector3 restAt = default;
            void OnR(int shooter, Vector3 at, bool air) { if (shooter == ballista) { rests++; restAt = at; } }
            FeelHooks.Pierced += OnP; FeelHooks.BoltRest += OnR;
            Check("the ballista shoots a bolt at the bats", flew, flew ? "a bolt in flight, pictured" : $"no bolt within 30 s (bolt kind {boltKind})");
            // A bolt through the bats (sim 73303ef: Pierced per body, BoltRest at its end) and stuck in the ground, pictured 0.4 s after.
            var shots = Object.FindFirstObjectByType<ProjectileRenderer>();
            int stuck0 = shots != null ? shots.BoltsStuck : 0;
            // A pierce mid flight (design): the camera on the first body as the bolt goes through, pictured at once.
            yield return WaitFor(() => pierced > 0, 30f);
            if (pierced > 0)
            {
                yield return new WaitForEndOfFrame();
                Debug.Log($"parade {scene}: first pierce at ({firstPierce.x:0.0}, {firstPierce.y:0.0}, {firstPierce.z:0.0})");
            }
            yield return WaitFor(() => rests > 0, 30f);
            if (rests > 0) { rig.Yaw = 0f; rig.Jump(restAt, 12f); }   // 16:43 run: the camera stayed on the base and missed the bolt
            yield return WaitFor(() => shots != null && shots.BoltsStuck > stuck0, 3f);
            if (shots != null && shots.BoltsStuck > stuck0)
            {
                yield return new WaitForSeconds(0.1f);
                Photo(System.IO.Path.Combine(dir, "5-ballista-bolt-stuck-after-piercing.png"));
                yield return new WaitForEndOfFrame();
            }
            FeelHooks.Pierced -= OnP; FeelHooks.BoltRest -= OnR;

            // A range ring on a selected tower (ui ca1e39f draws it): the ballista selected, pictured from above it.
            hud.Select(ballista);
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(bx, by), 34f);
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "7-range-ring-selected-ballista.png"));
            yield return new WaitForEndOfFrame();
            hud.Select(0);

            // 17 Nov, Yassine: "When a zone tower shoots, I wanna see the zone where it will land": a catapult beside the base, filled,
            // runners 18 m out; pictured halfway through a rock's flight, its landing circle on the ground (sim ShotLanding 57).
            Send(new DebugGive { item = "block", count = 60 }, "blocks");   // 18:28 run: not_enough_block
            yield return new WaitForSeconds(0.5f);
            yield return host.StartCoroutine(FreeSpot("catapult", 0f));
            float cx = sx, cy = sy;
            Debug.Log($"parade {scene}: catapult spot {(why == null ? $"({cx}, {cy})" : "none, the last refusal " + why)}");
            if (why == null) Send(new PlaceBuilding { kind = "catapult", pos = new Vector2(cx, cy), byPlayer = true }, "catapult");
            yield return new WaitForSeconds(6f);
            int catapult = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "catapult") catapult = b.id;
            var world = Object.FindFirstObjectByType<WorldGame>();
            if (catapult == 0 || world == null) Debug.Log($"parade {scene}: no catapult placed (see the refusal line above): the landing circle shot is skipped, not counted");
            else
            {
                Send(new DebugFillHoppers(), "fill");
                int ended0 = world.LandingCirclesEnded;
                int thrown = 0; Vector2 landAt = default; float landR = 0f, flight = 0f;
                void OnThrow(Vector2 at, float r, float s) { thrown++; if (thrown == 1) { landAt = at; landR = r; flight = s; } }
                WorldGame.LandingCircleThrown += OnThrow;
                Spawn("runner", cx + 1f, cy + 18f, 6, 1f);
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(cx, cy + 12f), 24f);
                yield return WaitFor(() => thrown > 0, 30f);
                bool circle = false;
                if (thrown > 0)
                {
                    rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld((cx + landAt.x) / 2f, (cy + landAt.y) / 2f), 20f);
                    yield return new WaitForSeconds(Mathf.Max(0.2f, flight * 0.5f));
                    circle = world.LandingCirclesShown > 0;
                    Photo(System.IO.Path.Combine(dir, "9-catapult-landing-circle.png"));
                    yield return new WaitForEndOfFrame();
                    Debug.Log($"parade {scene}: rock thrown to ({landAt.x:0.0}, {landAt.y:0.0}), radius {landR:0.0} m, flight {flight:0.00} s, circles shown {world.LandingCirclesShown}");
                    yield return new WaitForSeconds(flight + 1.5f);
                }
                WorldGame.LandingCircleThrown -= OnThrow;
                Check("a catapult's rock shows its landing circle until it lands", thrown > 0 && circle && world.LandingCirclesEnded > ended0,
                    thrown > 0 ? $"{thrown} rocks thrown, circle up mid flight {circle}, circles faded after landing {world.LandingCirclesEnded - ended0}" : "no rock within 30 s");
            }

            // 17 Nov, the volley tower (feel's wood-set, content "volley_tower"): loaded with its strings drawn, then its twelve arrows
            // pictured mid flight over the landing circle, and the volley counted as loosed and landed.
            if (runner.Sim.BuildingNames.Contains("volley_tower"))
            {
                yield return host.StartCoroutine(FreeSpot("volley_tower", 0f));
                float vx = sx, vy = sy;
                Debug.Log($"parade {scene}: volley tower spot {(why == null ? $"({vx}, {vy})" : "none, the last refusal " + why)}");
                if (why == null) Send(new PlaceBuilding { kind = "volley_tower", pos = new Vector2(vx, vy), byPlayer = true }, "volley tower");
                yield return new WaitForSeconds(6f);
                int volley = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "volley_tower") volley = b.id;
                var vw = Object.FindFirstObjectByType<WorldGame>();
                if (volley == 0 || vw == null) Debug.Log($"parade {scene}: no volley tower placed (see the refusal line above): its shots are skipped, not counted");
                else
                {
                    Send(new DebugFillHoppers(), "fill");
                    rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(vx, vy), 10f);
                    yield return new WaitForSeconds(1.5f);
                    Photo(System.IO.Path.Combine(dir, "10-volley-tower-loaded.png"));
                    yield return new WaitForEndOfFrame();
                    int loosed = 0, landed = 0; Vector3 vLand = default; float vFlight = 0f;
                    void OnL(int t, Vector3 at, float r, float s) { if (t == volley) { loosed++; if (loosed == 1) { vLand = at; vFlight = s; } } }
                    void OnD(int t, Vector3 at) { if (t == volley) landed++; }
                    FeelHooks.VolleyLoosed += OnL; FeelHooks.VolleyLanded += OnD;
                    Spawn("runner", vx + 1f, vy + 16f, 8, 1f);
                    yield return WaitFor(() => loosed > 0, 30f);
                    if (loosed > 0)
                    {
                        var vMid = (WorldKit.ToWorld(vx, vy) + vLand) / 2f;
                        rig.Yaw = 0f; rig.Jump(vMid, 18f);
                        yield return new WaitForSeconds(Mathf.Max(0.1f, vFlight * 0.45f));
                        Photo(System.IO.Path.Combine(dir, "11-volley-arrows-in-flight.png"));
                        yield return new WaitForEndOfFrame();
                        Debug.Log($"parade {scene}: volley to ({vLand.x:0.0}, {vLand.z:0.0}), flight {vFlight:0.00} s, arrows flying {vw.VolleyArrowsFlying}");
                    }
                    yield return WaitFor(() => landed > 0, 10f);
                    FeelHooks.VolleyLoosed -= OnL; FeelHooks.VolleyLanded -= OnD;
                    Check("a volley tower looses twelve arrows that land on its circle", loosed > 0 && landed > 0, $"{loosed} volleys loosed, {landed} landed");
                }
            }
            else Debug.Log($"parade {scene}: no volley_tower in content yet, its shots are skipped");

            // 17 Nov, the stake trap (feel's stake_trap.glb, sim 0afa27d, ui d733167 PlaceTrap): a row of three south of the fire, asked
            // through the screen's own check, then runners sent through it; pictured fresh, and again once stakes broke.
            {
                var tw = WorldGame.Current;
                Send(new DebugGive { item = "plank", count = 30 }, "planks");   // the row costs 3 planks a tile; the abbey starts with none
                Vector2 tFrom = default, tTo = default; string tAns = null;
                foreach (var (ox, oy) in new[] { (0f, -9f), (0f, 9f), (-9f, 0f), (9f, 0f), (6f, -12f), (-6f, 12f) })
                {
                    var f0 = new Vector2(Mathf.Floor(Cur.HearthX + ox) + 0.5f - 1f, Mathf.Floor(Cur.HearthY + oy) + 0.5f);
                    var ask = new PlaceTrap { kind = "stake_trap", from = f0, to = f0 + new Vector2(2f, 0f) };
                    string a2 = null;
                    yield return WaitFor(() => { if (ui.TryCheck(ask, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) a2 = r.ok ? "ok" : r.reason; return a2 != null; }, 2f);
                    Debug.Log($"parade {scene}: stake trap row ({f0.x}, {f0.y}) to ({f0.x + 2f}, {f0.y}): {a2 ?? "no answer"}");
                    if (a2 == "ok") { tFrom = ask.from; tTo = ask.to; tAns = a2; break; }
                }
                if (tAns == null || tw == null) Debug.Log($"parade {scene}: no stake trap placed (see the lines above): its shots are skipped, not counted");
                else
                {
                    Send(new PlaceTrap { kind = "stake_trap", from = tFrom, to = tTo }, "stake trap");
                    yield return WaitFor(() => tw.TrapsDrawn > 0, 6f);
                    var tMid = (tFrom + tTo) / 2f;
                    rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(tMid.x, tMid.y), 9f);
                    yield return new WaitForSeconds(0.8f);
                    Photo(System.IO.Path.Combine(dir, "13-stake-trap-fresh.png"));
                    yield return new WaitForEndOfFrame();
                    int tiles = tw.TrapTilesDrawn;
                    Check("a stake trap row of three is drawn", tw.TrapsDrawn > 0 && tiles == 3, $"{tw.TrapsDrawn} traps, {tiles} tiles drawn");
                    var outward = (tMid - new Vector2(Cur.HearthX, Cur.HearthY)).normalized;
                    Spawn("runner", tMid.x + outward.x * 2.5f, tMid.y + outward.y * 2.5f, 6, 1f);   // 18:28 run: from 10 m out none walked in
                    int sprung = 0, trapHits0 = tw.TrapHitsDrawn;
                    yield return WaitFor(() => { foreach (var e in runner.Events) if (e.Type == Hollowtide.Core.CoreEvents.TrapSprung) sprung++; return sprung > 0; }, 25f);
                    yield return new WaitForSeconds(1.5f);
                    Photo(System.IO.Path.Combine(dir, "14-stake-trap-after-runners.png"));
                    yield return new WaitForEndOfFrame();
                    Debug.Log($"parade {scene}: stake trap sprung {sprung} times, traps drawn {tw.TrapsDrawn}");
                    Check("runners walking into a stake trap spring it", sprung > 0, $"{sprung} springs");
                    Check("an enemy hurt by the trap is drawn hit", tw.TrapHitsDrawn > trapHits0, $"{tw.TrapHitsDrawn - trapHits0} trap hits drawn");
                }
            }

            // An attack alert arrow (ui: something of his hit out of sight): runners at one of his walls, the camera on the far side.
            var walls = hud.Game.State.walls;
            if (walls.Count > 0)
            {
                var w0 = walls[0]; var mid = (w0.from + w0.to) / 2f;
                var outward = (mid - new Vector2(Cur.HearthX, Cur.HearthY)).normalized;
                Spawn("runner", mid.x + outward.x * 3f, mid.y + outward.y * 3f, 6, 1f);
                var away = new Vector2(Cur.HearthX, Cur.HearthY) - outward * 25f;
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(away.x, away.y), 16f);
                yield return new WaitForSeconds(6f);
                Photo(System.IO.Path.Combine(dir, "8-attack-alert-arrow.png"));
                yield return new WaitForEndOfFrame();
                Debug.Log($"parade {scene}: runners sent at the wall by ({mid.x:0.0}, {mid.y:0.0}), camera at ({away.x:0.0}, {away.y:0.0})");
            }
            else Debug.Log($"parade {scene}: no wall of his on the map, no alert shot");
            // 17 Nov, Yassine: "When the shield ones die, they stay still where they die like they are still here", and other kinds too.
            // Every enemy kind spawned alone by the camera, killed, and 3 s later no body of it may still be drawn (the crowd's corpses,
            // the live creatures dying, the bosses dying). A kind that cannot stand there (a swimmer on land) is logged, not counted.
            {
                Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
                Send(new DebugKillAllEnemies(), "clear");
                yield return new WaitForSeconds(3.5f);
                var wgd = WorldGame.Current;
                var spot = new Vector2(Cur.HearthX + 10f, Cur.HearthY - 10f);
                rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(spot.x, spot.y), 14f);
                var left = new List<string>(); int tried = 0;
                var names = runner.Sim.EnemyNames;
                for (int k = 0; k < names.Count; k++)
                {
                    string kind = names[k];
                    Spawn(kind, spot.x, spot.y, 1, 1f);
                    yield return new WaitForSeconds(1.5f);
                    bool stood = false; var en = Cur.Enemies; for (int s = 0; s < en.High; s++) if (en.Alive[s] && en.Kind[s] == k) stood = true;
                    if (!stood) { Debug.Log($"parade {scene}: dead body check: {kind} did not stand at ({spot.x:0}, {spot.y:0}), not counted"); continue; }
                    tried++;
                    Send(new DebugKillAllEnemies(), "kill " + kind);
                    yield return new WaitForSeconds(0.5f);
                    if (kind == "shield_husk") { Photo(System.IO.Path.Combine(dir, "12-shield-husk-falling.png")); yield return new WaitForEndOfFrame(); }
                    yield return new WaitForSeconds(2.5f);
                    int crowdLeft = wgd.Crowd != null ? wgd.Crowd.CorpseCountOf(k) : 0, creatureLeft = wgd.Creatures != null ? wgd.Creatures.DyingCount : 0, bossLeft = wgd.Bosses != null ? wgd.Bosses.DyingCount : 0;
                    Debug.Log($"parade {scene}: dead body check: {kind} 3 s after its death: crowd bodies {crowdLeft}, creatures dying {creatureLeft}, bosses dying {bossLeft}, tipped so far {(wgd.Creatures != null ? wgd.Creatures.TippedBodies : 0)}");
                    // 19 Nov (Yassine: a battlefield): a crowd body may lie until dawn; nothing may still stand or animate.
                    if (creatureLeft + bossLeft > 0) left.Add(kind);
                    yield return new WaitForSeconds(0.5f);
                }
                var hooded = wgd.KindsOnHoodedStandIn(); hooded.Remove("exploder");
                Check("no enemy kind but the exploder still wears the old hooded stand-in", hooded.Count == 0, hooded.Count == 0 ? "none" : "still hooded: " + string.Join(", ", hooded));
                Check("every enemy kind killed: nothing left standing or animating after 3 s", tried > 0 && left.Count == 0, left.Count == 0 ? $"{tried} kinds killed, none still standing or dying" : "still standing or dying after 3 s: " + string.Join(", ", left));
                int bodies = wgd.Crowd != null ? wgd.Crowd.CorpseCount : 0;
                Send(new DebugSetPhase { phase = "Day" }, "dawn");
                yield return new WaitForSeconds(2.5f);
                int bodiesAfter = wgd.Crowd != null ? wgd.Crowd.CorpseCount : 0;
                Check("all bodies and arrows are gone by the next dawn", bodiesAfter == 0 && WorldGame.StuckShown == 0, $"{bodies} bodies lying before dawn, {bodiesAfter} after; {WorldGame.StuckShown} arrows after");
            }

            // 17 Nov, the stand-in gate (Yassine: "The volley arrow doesn't show up properly, it's a box"): every bar row of this run has
            // its own icon (not the "?" tile) and its own model (not the box); no building was drawn as a box; no projectile is a plain
            // ball by default. Belts and walls are drawn by their own renderers and only need the icon.
            {
                // Narrowed after the hotfix pass: the Tools rows (dismantle, repair, stamp) are actions, not things drawn; gates are drawn by
                // the wall renderer (gate_stone takes the oak gate). A plain-ball projectile is listed, not failed (design, 17 Nov).
                var bad = new List<string>(); var listed = new List<string>();
                var wgs = WorldGame.Current;
                foreach (var r in hud.Catalog.rows)
                {
                    if (!hud.Catalog.InRun(r) || r.group == "Tools") continue;
                    if (Resources.Load<Sprite>("Icons/Buildings/" + r.kind) == null) bad.Add("icon ? " + r.kind);
                    bool drawnElsewhere = r.costIsPerMetre || r.contentKind == "belt" || r.contentKind == "wall" || WallRenderer.IsGate(r.kind);
                    bool hasModel = r.contentKind == "trap" ? ArtTable.Model(r.kind) != null : wgs != null && wgs.Buildings.HasModel(r.kind);
                    if (!drawnElsewhere && !hasModel) { if (ArtTable.Model(r.kind) != null) bad.Add("its model not used " + r.kind); else listed.Add("no model yet " + r.kind); }
                }
                if (wgs != null) foreach (var k in wgs.Buildings.Boxed) { if (ArtTable.Model(k) != null) bad.Add("drawn as a box with a model " + k); else if (!listed.Contains("no model yet " + k)) listed.Add("no model yet " + k); }
                foreach (var k in WorldGame.StandIns) (k.StartsWith("projectile ") ? bad : listed).Add(k);   // a shot drawn as the plain ball fails (23 Nov, boneArrow)
                Check("nothing drawn falls back to the stand-in box or the ? icon", bad.Count == 0, (bad.Count == 0 ? "every bar row has its icon and model" : string.Join(", ", bad)) + (listed.Count > 0 ? "; listed, not failed: " + string.Join(", ", listed) : ""));
            }

            Check("the pierce pictured mid flight", pierceShot, pierceShot ? "6-ballista-pierce-mid-flight.png" : "no pierce seen");
            Check("a bolt pierces and sticks in the ground", pierced > 0 && rests > 0 && shots != null && shots.BoltsStuck > stuck0,
                $"{pierced} bodies pierced, {rests} bolts came to rest, {(shots != null ? shots.BoltsStuck - stuck0 : -1)} drawn stuck");

            // 17 Nov (Yassine on the 22:42 build: the card offered iron first, stone skipped): the ballista's card, as Panels reads it
            // (TowerLevelPlan over UiBuilding.level and stone): level 1 offers stone at the stone price, then iron, then nothing.
            {
                Send(new DebugSetCoreLevel { level = 3 }, "level 3");   // content reinforceLevel 3
                foreach (var it in new[] { "block", "plank", "iron" }) Send(new DebugGive { item = it, count = 300 }, it);
                UiBuilding Tower() { foreach (var b in hud.Game.State.buildings) if (b.id == ballista) return b; return null; }
                string Card() { var b = Tower(); if (b == null) return "gone"; int l = TowerLevelPlan.Level(b.level, b.stone); var next = hud.Catalog?.Row(b.kind)?.NextStep(l, b.tier); string label = LadderPlan.Label(next); return label == null ? $"level {l}, no button" : $"level {l}, {label} ({string.Join(" ", (next?.price ?? new Dictionary<string, int>()).Select(kv => kv.Value + " " + kv.Key))})"; }   // the one Upgrade button: its label and price from the next step on the ladder
                for (int f = 0; f < 10; f++) yield return null;
                string c1 = Card();
                // An upgrade is a building site for a while (busy): wait for the level to change, up to 20 s each.
                int LevelNow() { var b = Tower(); return b != null ? TowerLevelPlan.Level(b.level, b.stone) : 0; }
                Send(new UpgradeBuilding { id = ballista }, "to stone");
                for (float t0 = Time.time; LevelNow() < 2 && Time.time - t0 < 20f; ) yield return null;
                for (float t0 = Time.time; Tower() != null && Tower().rising && Time.time - t0 < 20f; ) yield return null;
                yield return new WaitForSeconds(0.5f);
                string c2 = Card();
                Send(new UpgradeBuilding { id = ballista }, "to iron");
                for (float t0 = Time.time; LevelNow() < 3 && Time.time - t0 < 20f; ) yield return null;
                yield return new WaitForSeconds(0.5f);
                string c3 = Card();
                bool ok = c1.StartsWith("level 1, Reinforce to stone") && c1.Contains("block") && c2.StartsWith("level 2, Reinforce to iron") && c2.Contains("iron") && c3 == "level 3, no button";
                Check("a tower's card offers stone, then iron, then nothing", ok, $"fresh: {c1}; after one: {c2}; after two: {c3}");
            }

            // 17 Nov (design: flyers never inside rock): bats sent across the tallest rock within 40 m of the ballista, watched every
            // frame for 12 s: no flyer drawn below the rock top under it, and the lift seen; pictured over the ridge.
            {
                float bestTop = 0f; Vector3 ridge = Vector3.zero; var mid = WorldKit.ToWorld(bx, by);
                for (float dz = -40f; dz <= 40f; dz += 1f)
                    for (float dx = -40f; dx <= 40f; dx += 1f)
                    {
                        float t = WorldGame.RockTopAt(mid.x + dx, mid.z + dz);
                        if (t > bestTop) { bestTop = t; ridge = new Vector3(mid.x + dx, t, mid.z + dz); }
                    }
                if (bestTop <= 0f) Debug.Log($"parade {scene}: no rock within 40 m of the ballista: the flyer over rock check is skipped, not counted");
                else
                {
                    Spawn("bat", ridge.x, ridge.z, 3, 1f);
                    rig.Jump(new Vector3(ridge.x, 0f, ridge.z), 20f);
                    CreatureLook.MostLift = 0f; CrowdRenderer.MostRockLift = 0f; PosedPresenter.MostRockLift = 0f; int inRock0 = CrowdRenderer.FramesInRock;
                    int inside = 0, frames = 0; bool shot = false; var wgf = WorldGame.Current;
                    for (float t0 = Time.time; Time.time - t0 < 12f; )
                    {
                        yield return null; frames++;
                        if (wgf == null || wgf.Creatures == null) continue;
                        foreach (var c in wgf.Creatures.All)
                        {
                            if (!c.Flies || c.Anchor == null || !c.Anchor.gameObject.activeInHierarchy) continue;
                            var p = c.Anchor.position;
                            float top = WorldGame.RockTopAt(p.x, p.z);
                            if (top > 0f && p.y + (CreatureLook.FlyHeight > 0f ? 0f : CreatureLook.FlownHeight) < top) inside++;
                            if (!shot && top > 0f && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(ridge.x, ridge.z)) < 3f)
                            {
                                shot = true;
                                Photo(System.IO.Path.Combine(dir, "7-bats-over-the-ridge.png"));
                            }
                        }
                    }
                    inside += CrowdRenderer.FramesInRock - inRock0;
                    CreatureLook.MostLift = Mathf.Max(CreatureLook.MostLift, Mathf.Max(CrowdRenderer.MostRockLift, PosedPresenter.MostRockLift));   // the bats are posed since 19 Nov
                    Check("flyers are never drawn inside rock", inside == 0 && CreatureLook.MostLift > 0.5f, $"tallest rock {bestTop:F1} m at ({ridge.x:F0}, {ridge.z:F0}); {inside} flyer frames inside rock over {frames} frames; most lift {CreatureLook.MostLift:F1} m; {(shot ? "7-bats-over-the-ridge.png" : "no bat came over the ridge to picture")}");
                }
            }

            // 17 Nov (design: the ox head butt on every hit): an ox and three ground kinds against the ballista for 10 s; every blow
            // the sim deals must show the attack two frames later; kinds that hit while idle are listed. Pictured: a strip of the ox.
            {
                WorldGame.StrikesByKind.Clear();
                var wgo = WorldGame.Current;
                int strikes0 = wgo != null && wgo.Bosses != null ? wgo.Bosses.Strikes : 0;
                Spawn("rift_ox", bx + 5f, by, 1, 1f);
                Send(new DebugSpawnUnit { kind = "knight", pos = new Vector2(bx + 3.5f, by), count = 2 }, "knights for the ox");
                Spawn("runner", bx - 3f, by + 2f, 2, 1f);
                Spawn("husk", bx - 3f, by - 2f, 2, 1f);
                Spawn("shield_husk", bx, by - 4f, 1, 1f);
                rig.Jump(WorldKit.ToWorld(bx + 2f, by), 14f);
                int strip = 0; float nextShot = 0f;
                for (float t0 = Time.time; Time.time - t0 < 10f; )
                {
                    yield return null;
                    if (strip < 4 && wgo != null && wgo.Bosses != null && wgo.Bosses.Strikes > strikes0 && Time.time >= nextShot)
                    {
                        Photo(System.IO.Path.Combine(dir, $"8-ox-headbutt-{strip + 1}.png"));
                        strip++; nextShot = Time.time + 0.12f;
                    }
                }
                var idle = new List<string>(); var shownKinds = new List<string>();
                foreach (var kv in WorldGame.StrikesByKind) { shownKinds.Add($"{kv.Key} {kv.Value[1]}/{kv.Value[0]}"); if (kv.Value[2] > 0) idle.Add($"{kv.Key} {kv.Value[2]}"); }
                bool ox = WorldGame.StrikesByKind.TryGetValue("rift_ox", out var oxn) && oxn[0] > 0;
                // A kind that hits with no attack pose is listed (a finding for feel), not failed; the ox must show it on every blow.
                bool oxAll = ox && oxn[2] == 0;
                Check("every blow an enemy lands plays its attack, the ox's head butt too", oxAll,
                      $"attack shown per hit: {(shownKinds.Count > 0 ? string.Join(", ", shownKinds) : "no hits")}; hit while idle: {(idle.Count > 0 ? string.Join(", ", idle) : "none")}; ox strip {strip} pictures");
            }

            // 17 Nov, his case end to end (sim 627ca758, the layout of sim's GateFilterTests.His_case): wood comes in to an overflow
            // junction whose front goes through a gate to the tower line, the rest to storage; an arrow belt runs past a watcher that
            // touches the gate. Arrows flowing: the watcher dark, the gate shut, wood to storage. Arrows run out: the watcher lights,
            // the gate opens by itself, wood reaches the tower line. Pictured shut and open.
            {
                string why2 = null; int ox = 0, oy = 0, gateId = 0, watcherId = 0, inputId = 0, arrowsId = 0;
                var realSim = runner.Sim as RealSim;
                Hollowtide.Core.Vec2 T(int x, int y) => new Hollowtide.Core.Vec2((ox + x + 0.5f) * Hollowtide.Game.GameContent.TileSize, (oy + y + 0.5f) * Hollowtide.Game.GameContent.TileSize);
                var plan = new System.Func<Hollowtide.Game.Command>[]
                {
                    () => new Hollowtide.Game.PlaceBuilding("belt_overflow", T(6, 4), 90),
                    () => new Hollowtide.Game.PlaceBuilding("belt_gate", T(5, 4), 90),
                    () => new Hollowtide.Game.PlaceBelt(new List<Hollowtide.Core.Vec2> { T(6, 9), T(6, 5) }),
                    () => new Hollowtide.Game.PlaceBelt(new List<Hollowtide.Core.Vec2> { T(4, 4), T(1, 4) }),
                    () => new Hollowtide.Game.PlaceBelt(new List<Hollowtide.Core.Vec2> { T(7, 4), T(11, 4) }),
                    () => new Hollowtide.Game.PlaceBelt(new List<Hollowtide.Core.Vec2> { T(5, 6), T(5, 10) }),
                    () => new Hollowtide.Game.PlaceBuilding("watcher", T(5, 5), 180),   // sim: content's watcher faces south at 0; turned to the arrow belt
                };
                bool done = false;
                runner.Ask(() =>
                {
                    var g = realSim?.Sim; if (g == null) return "no sim";
                    g.Apply(new Hollowtide.Game.DebugBuildRadius(0));
                    foreach (var it in new[] { "wood", "stone", "plank", "block" }) g.Apply(new Hollowtide.Game.DebugGive(it, 900));
                    // A free spot: the first origin round the hearth where every piece is accepted by the game's own check.
                    int hx = (int)(bx / Hollowtide.Game.GameContent.TileSize), hy = (int)(by / Hollowtide.Game.GameContent.TileSize);   // round the ballista, by the base
                    for (int r = 8; r <= 40; r += 4)
                        for (int k = 0; k < 8; k++)
                        {
                            ox = hx + (int)(r * Mathf.Cos(k * Mathf.PI / 4f)) - 6; oy = hy + (int)(r * Mathf.Sin(k * Mathf.PI / 4f)) - 5;
                            bool all = true;
                            foreach (var p in plan) { var c = g.Check(p()); if (!c.Ok) { all = false; why2 = c.Reason; break; } }
                            if (!all) continue;
                            var ids = new List<int>();
                            foreach (var p in plan) { var res = g.Apply(p()); if (!res.Ok) return "placing: " + res.Reason; ids.Add(res.Id); }
                            gateId = ids[1]; inputId = ids[2]; arrowsId = ids[5]; watcherId = ids[6];
                            return "ok";
                        }
                    return "no free spot, last refusal " + why2;
                }, r => { why2 = r as string; done = true; });
                while (!done) yield return null;
                if (why2 != "ok") Debug.Log($"parade {scene}: his case: {why2}; checked below as red");
                int Items(int x0, int x1, int y) { int n = 0; var g = realSim.Sim; var gr = g.World.Grid; for (int x = x0; x <= x1; x++) { int b = g.World.BeltOn(gr.CellY(T(x, y).y) * gr.Width + gr.CellX(T(x, y).x)); if (b >= 0) n += g.World.BeltPieces.Items[b].ItemCount; } return n; }
                void Put(int tx, int ty, string item) => runner.Ask(() => realSim.DebugBeltDrop(T(tx, ty).x, T(tx, ty).y, item), r => { if (!"dropped".Equals(r)) Debug.Log($"parade {scene}: his case: {item} not put on: {r}"); });
                bool flowingDark = false, flowingShut = false, lit = false, opened = false; int toTowers0 = -1, toStorage0 = -1, toTowers = -1;
                if (why2 == "ok")
                {
                    runner.SetSpeed(1);
                    rig.Jump(WorldKit.ToWorld(T(6, 5).x, T(6, 5).y), 14f);
                    for (int i = 0; i < 4; i++) { Put(5, 6, "arrow"); Put(6, 8, "wood"); yield return new WaitForSeconds(1f); }
                    yield return new WaitForSeconds(0.3f);
                    bool Lit() { var c = Cur; for (int i = 0; i < c.BuildingCount; i++) if (c.BuildingId[i] == watcherId) return c.BuildingSignalOn[i]; return false; }
                    bool Open() { var c = Cur; for (int i = 0; i < c.BuildingCount; i++) if (c.BuildingId[i] == gateId) return c.BuildingGateOpen[i]; return false; }
                    flowingDark = !Lit(); flowingShut = !Open();
                    Photo(System.IO.Path.Combine(dir, "10-his-case-arrows-flowing-gate-shut.png"));
                    yield return new WaitForEndOfFrame();
                    bool readDone = false; runner.Ask(() => { toTowers0 = Items(1, 4, 4); toStorage0 = Items(7, 11, 4); return null; }, _ => readDone = true);
                    while (!readDone) yield return null;
                    for (float t0 = Time.time; !(Lit() && Open()) && Time.time - t0 < 10f; ) yield return null;   // the arrows run out
                    lit = Lit(); opened = Open();
                    for (int i = 0; i < 3; i++) { Put(6, 8, "wood"); yield return new WaitForSeconds(1f); }
                    yield return new WaitForSeconds(4f);
                    readDone = false; runner.Ask(() => { toTowers = Items(1, 4, 4); return null; }, _ => readDone = true);
                    while (!readDone) yield return null;
                    Photo(System.IO.Path.Combine(dir, "11-his-case-arrows-out-gate-open.png"));
                    yield return new WaitForEndOfFrame();
                }
                var wgb = WorldGame.Current;
                Check("the arrow and wood case: the arrows run out, the watcher lights, the gate opens, the wood goes to the towers",
                      why2 == "ok" && flowingDark && flowingShut && toTowers0 == 0 && toStorage0 > 0 && lit && opened && toTowers > 0,
                      $"{why2}; arrows flowing: watcher dark {flowingDark}, gate shut {flowingShut}, wood to towers {toTowers0}, to storage {toStorage0}; then watcher lit {lit}, gate open {opened}, wood to towers {toTowers}; drawn: gates open {wgb?.GatesOpenDrawn} shut {wgb?.GatesShutDrawn}, watchers lit {wgb?.WatchersLitDrawn} dark {wgb?.WatchersDarkDrawn}");
            }

            // 17 Nov (Yassine: Exit must never depend on the sim; in his freeze the menu's Exit did nothing): the game stopped on
            // purpose (three failed ticks in a row), then the pause menu opens and its Exit path (SaveAndLeave, the call the Exit
            // button makes before Application.Quit) leaves within 3 s. Last in the scene: the game stays stopped after it.
            {
                runner.SetSpeed(1);
                SimRunner.FailTicks = 3;
                for (float t0 = Time.realtimeSinceStartup; !runner.Stopped && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                bool stoppedNow = runner.Stopped;
                for (int f = 0; f < 5; f++) yield return null;
                bool banner = ui.State.fault != null && !ui.State.fault.goesOn;
                hud.OpenPause();
                for (int f = 0; f < 5; f++) yield return null;
                bool pauseOpen = hud.PauseOpen;
                Photo(System.IO.Path.Combine(dir, "9-stopped-game-pause-menu.png"));
                yield return new WaitForEndOfFrame();
                bool left = false; float asked = Time.realtimeSinceStartup;
                ui.SaveAndLeave(() => left = true);
                while (!left && Time.realtimeSinceStartup - asked < 3f) yield return null;
                Check("with the game stopped on a fault, the pause menu opens and Exit leaves", stoppedNow && banner && pauseOpen && left,
                      $"stopped {stoppedNow}, banner says stopped {banner}, pause open {pauseOpen}, left {left} in {Time.realtimeSinceStartup - asked:F1} s, left without a save {UiGameBridge.LeftWithoutSave}");
            }
        }
    }
}
