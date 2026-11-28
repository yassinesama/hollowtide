using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "southgate" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_southgate = Scene("southgate", "maps/abbey", "proof", "-", "-", p => p.SouthGateScene());

        // 18 Nov (Yassine: "the south wall is weird", his 22:13 shot: the abbey's south gate drawn as two gates side by side): the
        // abbey's own south gate from the play camera, closed (nobody near), open (one of ours at it), hurt (runners at it) and burning
        // (bone archers' fire arrows at night). Checked: one bar, so one gate model, for that gate.
        IEnumerator SouthGateScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/southgate" : "../../../../Logs/southgate");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            UiWall gate = null; float lowest = float.MaxValue;
            foreach (var w in ui.State.walls) if (w.kind != null && WallRenderer.IsGate(w.kind)) { float y = (w.from.y + w.to.y) * 0.5f - Cur.HearthY; if (y < lowest) { lowest = y; gate = w; } }
            if (gate == null) { Check("the abbey's south gate pictured", false, "no gate on the map"); yield break; }
            var mid = (gate.from + gate.to) * 0.5f;
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(mid.x, mid.y + 3f), 24f); }
            yield return new WaitForSeconds(2f);
            int bars = 0; var midW = WorldKit.ToWorld(mid.x, mid.y);
            foreach (var (bar, at, _) in WorldGame.Current.GateBarsForChecks) if (new Vector2(at.x - midW.x, at.z - midW.z).magnitude < 2.5f) bars++;   // the gate's pieces are 1 m; its whole span is about 3 m
            IEnumerator Shot(string name) { Photo(System.IO.Path.Combine(dir, name)); yield return new WaitForEndOfFrame(); yield return null; }
            WorldGame.GatesShutForPicture = true;   // the abbey's own unit stands in the gate (22:25 run): shut for this one shot
            yield return new WaitForSeconds(1f);
            yield return Shot("1-closed.png");
            WorldGame.GatesShutForPicture = false;
            Send(new DebugSpawnUnit { kind = "archer", pos = mid + new Vector2(0f, 1f), count = 1 }, "one of ours at the gate");
            yield return new WaitForSeconds(2f);
            yield return Shot("2-open.png");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            // 18 Nov (design: make the scene hurt it itself): golems at the gate until it is below 60 %, then gone.
            Spawn("husk", mid.x, mid.y - 3f, 8, 1f);
            float hp = 1f;
            for (float t0 = Time.time; hp > 0.6f && Time.time - t0 < 30f; )
            { foreach (var w in ui.State.walls) if (w.id == gate.id && w.maxHp > 0f) hp = w.hp / w.maxHp; yield return null; }
            Send(new DebugKillAllEnemies(), "golems gone");
            yield return new WaitForSeconds(1f);
            yield return Shot("3-hurt.png");
            // ui 5429675e, sim 0edd38ca: the most hurt building the runners left (the abbey's tower by the gate), selected: its card offers
            // Repair; R mends it.
            {
                Send(new DebugKillAllEnemies(), "runners gone");
                Send(new DebugGive { item = "wood", count = 600 }, "wood");
                Send(new DebugGive { item = "stone", count = 300 }, "stone");
                yield return new WaitForSeconds(1f);
                // No building hurt yet: golems beside the nearest one to the gate until it is below 80 %.
                {
                    // 18 Nov 23:22 run: husks at the nearest building went for the walls instead. A lone arrow tower outside the gate, with
                    // nothing else to strike near it.
                    // 18 Nov 23:41 run: the one spot was rock. The first free spot around it, asked for real (PlaceFirst).
                    Vector2? spot = null;
                    yield return PlaceFirst("arrow_tower", Around(new Vector2(Mathf.Round(mid.x) + 6f, Mathf.Round(mid.y) - 6f)), v => spot = v);
                    var towerAt = spot ?? Vector2.zero;
                    string placed = spot != null ? "ok" : "every spot refused";
                    yield return new WaitForSeconds(4f);
                    UiBuilding near = null; float best = 3f;
                    foreach (var b in ui.State.buildings) if (b.kind == "arrow_tower" && Vector2.Distance(b.pos, towerAt) < best) { best = Vector2.Distance(b.pos, towerAt); near = b; }
                    Debug.Log($"parade {scene}: a lone arrow tower outside the gate: {placed ?? "no answer"}, found {near != null}");
                    if (near != null)
                    {
                        Spawn("husk", near.pos.x, near.pos.y - 3f, 6, 1f);
                        float bh = 1f;
                        for (float t0 = Time.time; bh > 0.8f && Time.time - t0 < 25f; )
                        { foreach (var b in ui.State.buildings) if (b.id == near.id && b.maxHp > 0f) bh = b.hp / b.maxHp; yield return null; }
                        Send(new DebugKillAllEnemies(), "golems gone");
                        yield return new WaitForSeconds(1f);
                    }
                }
                UiBuilding hurtB = null; float least = 0.99f;
                foreach (var b in ui.State.buildings) if (b.kind != "hearthfire" && b.maxHp > 0f && b.hp / b.maxHp < least) { least = b.hp / b.maxHp; hurtB = b; }
                float after = -1f;
                var hudG = Object.FindFirstObjectByType<HollowtideUI>();
                if (hurtB != null && hudG != null)
                {
                    if (rig != null) rig.Jump(WorldKit.ToWorld(hurtB.pos.x, hurtB.pos.y), 16f);
                    hudG.Select(hurtB.id);
                    yield return new WaitForSecondsRealtime(1.5f);
                    yield return Shot("5-hurt-building-card.png");
                    hudG.ScriptedInput = new UiInput { mouse = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) };
                    UiKeys.Press(KeyCode.R);
                    for (int f = 0; f < 3; f++) yield return null;
                    hudG.ScriptedInput = null;
                    yield return new WaitForSeconds(3f);
                    foreach (var b in ui.State.buildings) if (b.id == hurtB.id && b.maxHp > 0f) after = b.hp / b.maxHp;
                    yield return Shot("6-after-r.png");
                    hudG.Select(0);
                }
                // design: a setup that did not happen fails loudly (it was "not seen" four runs in a row).
                Check("a hurt building's card offers Repair and R mends it", hurtB != null && after >= 0.99f,
                      hurtB == null ? "SETUP FAILED: no building got hurt, so Repair was never shown" : $"{hurtB.kind} {hurtB.id} at {least:P0}, after R {after:P0}");
            }
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Spawn("fire_elemental", mid.x, mid.y - 3f, 2, 1f);   // ignites what it touches
            bool burning = false;
            for (float t0 = Time.time; !burning && Time.time - t0 < 30f; )
            {
                var c = Cur; for (int i = 0; c != null && i < c.BurnCount; i++) if (c.BurnThing[i] == 0 && c.BurnId[i] == gate.id) burning = true;
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            yield return Shot("4-burning.png");
            Check("the abbey's south gate is one gate (one bar), pictured closed, open, hurt and burning", bars == 1,
                  $"gate {gate.kind} {Vector2.Distance(gate.from, gate.to):F1} m long, bars drawn {bars}, hp after the runners {hp:P0}, burning {burning}");
        }
    }
}
