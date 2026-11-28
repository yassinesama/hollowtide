using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "oxcharge" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_oxcharge = Scene("oxcharge", "maps/abbey", "proof", "-", "-", p => p.OxChargeScene());

        // 18 Nov (sim 7bc05388, rules 38: an ox with its charge ready charges any wall within reach, its road only picks which): an ox
        // walking at a short palisade with an open end beside it. Pictured mid charge; its charges (ChargeStarted) and plain blows (its
        // strikes) counted from the game's events.
        IEnumerator OxChargeScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/oxcharge" : "../../../../Logs/oxcharge");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            Send(new DebugGive { item = "wood", count = 600 }, "wood");
            float hx = Cur.HearthX, hy = Cur.HearthY;
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 4f, hy + 12f), to = new Vector2(hx + 2f, hy + 12f) }, r => wallWhy = r.ok ? "ok" : r.reason);   // open from x + 2 east
            yield return new WaitForSeconds(4f);
            int charges = 0, chargeHits = 0; bool shot = false; Vector3 cFrom = default, cTo = default;
            void OnCharge(int id, Vector3 from, Vector3 to, float secs) { charges++; if (!shot) { cFrom = from; cTo = to; } }
            void OnChargeHit(int id, Vector3 at, bool wall) { chargeHits++; }
            FeelHooks.ChargeStarted += OnCharge; FeelHooks.ChargeHit += OnChargeHit;
            WorldGame.StrikesByKind.Remove("rift_ox");
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 16f), 24f); }
            WorldGame.EnemyBlowLog.Clear(); WorldGame.LogEnemyBlows = true;
            float oxT0 = Time.time;
            Spawn("rift_ox", hx, hy + 28f, 1, 1f);
            // sim asks where the ox stands through the scene (its missed charge): every 0.5 s its spot, state, facing and target.
            IEnumerator OxTrack()
            {
                while (WorldGame.LogEnemyBlows)
                {
                    var en = Cur.Enemies;
                    for (int s = 0; s < en.High; s++)
                        if (en.Alive[s])
                            Debug.Log($"parade {scene}: ox at {Time.time - oxT0:F1} s tick {Cur.Tick}: ({en.X[s]:F1}, {en.Y[s]:F1}) state {en.State[s]} facing {en.Facing[s]:F0} target {en.Target[s]}");
                    yield return new WaitForSeconds(0.5f);
                }
            }
            host.StartCoroutine(OxTrack());
            yield return WaitFor(() => charges > 0, 40f);
            if (charges > 0)
            {
                if (rig != null) rig.Jump((cFrom + cTo) / 2f, 18f);
                yield return new WaitForSeconds(0.4f);
                Photo(System.IO.Path.Combine(dir, "1-ox-mid-charge.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                shot = true;
            }
            yield return new WaitForSeconds(15f);   // the rest of its work at the wall: more charges, or plain blows
            Photo(System.IO.Path.Combine(dir, "2-after-15-s.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            FeelHooks.ChargeStarted -= OnCharge; FeelHooks.ChargeHit -= OnChargeHit;
            int blows = WorldGame.StrikesByKind.TryGetValue("rift_ox", out var n) ? n[0] : 0;
            WorldGame.LogEnemyBlows = false;
            int wallBlows = 0;
            foreach (var b in WorldGame.EnemyBlowLog)
            {
                if (!b.charge && b.wall) wallBlows++;
                Debug.Log($"parade {scene}: {(b.charge ? "ChargeStarted" : "EnemyStruck")} at {b.time - oxT0:F1} s tick {b.tick}: enemy {b.id} other {b.other} {(b.wall ? "WALL" : "not a wall")} at ({b.x:F1}, {b.y:F1})");
            }
            Debug.Log($"parade {scene}: ox blows on wall or gate pieces (EnemyStruck, Other a wall): {wallBlows}");
            Debug.Log($"parade {scene}: wall states drawn after the ox: {WorldGame.Current.WallsHurtShown} hurt or broken, {WorldGame.Current.WallRuinsShown} ruins");
            // ui ebabb251: R mends a box of walls. The ox killed, the palisade's walls it hurt taken as a group, R pressed once, and
            // the sim's WallRepaired events counted.
            Send(new DebugKillAllEnemies(), "kill the ox");
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var hurtWalls = new List<int>(); foreach (var w in ui.State.walls) if (w.kind == "palisade") hurtWalls.Add(w.id);
            foreach (var r in ui.State.wallRuins) hurtWalls.Add(r.id);   // the box takes its ruins along (ui 4c0df269): Restore builds them back
            int repaired = 0;
            yield return new WaitForSeconds(1f);
            // ui da9b9778: the one card on a hurt wooden wall (its level, Repair R, the plank step's price above Reinforce) and on a
            // wall ruin (Restore's price, Restore R, Take away X), each 1.5 s after the click.
            if (hud != null)
            {
                int hurtOne = 0; float least = 1f;
                foreach (var w in ui.State.walls) if (w.kind == "palisade" && w.maxHp > 0f && w.hp / w.maxHp < least) { least = w.hp / w.maxHp; hurtOne = w.id; }
                if (hurtOne != 0 && least < 0.99f)
                {
                    hud.Select(hurtOne);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Photo(System.IO.Path.Combine(dir, "5-hurt-wall-card.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
                int ruinId = ui.State.wallRuins.Count > 0 ? ui.State.wallRuins[0].id : 0;
                if (ruinId != 0)
                {
                    hud.Select(ruinId);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Photo(System.IO.Path.Combine(dir, "6-wall-ruin-card.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
                hud.Select(0);
                Debug.Log($"parade {scene}: wall cards: hurt wall {(hurtOne != 0 && least < 0.99f ? $"{hurtOne} at {least:P0}" : "none hurt")}, ruin {(ruinId != 0 ? ruinId.ToString() : "none")}");
            }
            if (hud != null && hurtWalls.Count > 0)
            {
                hud.GroupOfWalls(hurtWalls);
                yield return new WaitForSecondsRealtime(1f);   // ui: as a player would, the group card drawn first
                // ui: the card keys read UiKeys.Down, the path a real key takes; a neutral pointer held meanwhile.
                hud.ScriptedInput = new UiInput { mouse = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) };
                UiKeys.Press(KeyCode.R);
                for (int f = 0; f < 3; f++) yield return null;
                hud.ScriptedInput = null;
                bool dustShot = false;
                for (float t0 = Time.time; Time.time - t0 < 3f; )
                {
                    bool restoredNow = false;
                    foreach (var ev in runner.Events) if (ev.Type == EventTypes.WallRepaired || ev.Type == Hollowtide.Core.CoreEvents.RuinRestored) { repaired++; if (ev.Type == Hollowtide.Core.CoreEvents.RuinRestored) restoredNow = true; }   // a box takes its ruins along: Restore builds them back
                    yield return null;
                    // feel's rebuild dust (RuinRebuild): pictured a quarter second after the first ruin is built back.
                    if (restoredNow && !dustShot)
                    {
                        dustShot = true;
                        yield return new WaitForSeconds(0.25f);
                        Photo(System.IO.Path.Combine(dir, "3b-ruin-rebuilt-dust.png"));
                        yield return new WaitForEndOfFrame();
                    }
                }
                Photo(System.IO.Path.Combine(dir, "3-walls-boxed-r-pressed.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                hud.ClearGroup();
            }
            Check("a box of hurt walls, R pressed: a repair goes out", repaired > 0, $"{hurtWalls.Count} palisade walls boxed, {repaired} repairs or restores in 3 s");
            // 18 Nov (design, Yassine: the shoving in a big crowd at a wall): 60 runners at the palisade, some packing against it, some
            // flowing round its open end. For 10 s, the sim's back and forth steps (what was drawn before) against the drawn ones now.
            if (rig != null) { rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 13f), 22f); }
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Spawn("runner", hx - 1f, hy + 22f, 60, 1f);
            yield return new WaitForSeconds(5f);
            CrowdRenderer.SimFlips = CrowdRenderer.DrawnFlips = 0;
            for (int k = 0; k < 3; k++)
            {
                yield return new WaitForSeconds(3f);
                Photo(System.IO.Path.Combine(dir, $"4-crowd-at-the-wall-{k + 1}.png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }
            int simFlips = CrowdRenderer.SimFlips, drawnFlips = CrowdRenderer.DrawnFlips;
            Check("a packed crowd at a wall jostles less on screen than in the sim", simFlips > 0 && drawnFlips * 4 <= simFlips,
                  $"in 9 s: the sim's steps reversed {simFlips} times (drawn as is before), the drawn steps now {drawnFlips}");
            // Sim rules 50 (6fa0a793): here the run to the wall goes through the woods, so the ox must NOT charge; it walks round.
            Check("case B: with woods between it and the wall, the ox does not charge", wallWhy == "ok" && charges == 0,
                  $"wall {wallWhy ?? "no answer"}; {charges} charges started, {chargeHits} charge hits, {blows} plain blows by the ox");
        }
    }
}
