using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "walkbuild" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_walkbuild = Scene("walkbuild", "maps/abbey", "proof", "front", "360", p => p.WalkBuildScene());

        // walkbuild -map maps/abbey (17 Nov, sim 338ab6d rules 25, ui c0b10c4): a tower ordered far from the hero is queued and he walks to
        // it (its ghost and his path pictured), then it is built once he is there; a far wall piece, dented by runners, ordered repaired and
        // mended when he reaches it; the level goal bars at the top right pictured. Each step logs what it sent and what came back.
        IEnumerator WalkBuildScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/walkbuild" : "../../../../Logs/walkbuild");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (hud == null || rig == null) { Check("HUD and camera", false, $"hud {hud != null}, rig {rig != null}"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugGive { item = "wood", count = 300 }, "wood");
            // 17:48 run: the day's range reached 24 m and the far tower was built on the spot; a 10 m range puts 20 m out of reach.
            Send(new DebugBuildRadius { tiles = 10f }, "range 10");
            yield return new WaitForSeconds(1f);
            IEnumerator Shot(string name)
            {
                for (int f = 0; f < 20; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
            }
            // The level goal bars, top right, at the start.
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 30f);
            yield return Shot("1-level-goal-bars");
            // 1. A far tower: the first spot round the fire the game answers "walk_to_build" for (or plain ok), 20 to 28 m out.
            Vector2 far = default; string answerAt = null;
            foreach (var (dx, dy) in new[] { (22f, 6f), (-22f, 6f), (6f, 22f), (6f, -22f), (24f, -10f), (-24f, -10f), (18f, 18f), (-18f, 18f) })
            {
                var at = new Vector2(Mathf.Round(Cur.HearthX + dx), Mathf.Round(Cur.HearthY + dy));
                var ask = new PlaceBuilding { kind = "arrow_tower", pos = at, byPlayer = true };
                string ans = null;
                yield return WaitFor(() => { if (ui.TryCheck(ask, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) ans = r.ok ? "ok " + (r.reason ?? "") : r.reason; return ans != null; }, 2f);
                Debug.Log($"parade {scene}: far tower at ({at.x}, {at.y}): {ans ?? "no answer"}");
                if (ans != null && ans.StartsWith("ok")) { far = at; answerAt = ans; break; }
            }
            if (answerAt == null) { Check("a far spot for a tower", false, "every spot refused (see the lines above)"); yield break; }
            string sent = null;
            ui.Send(new PlaceBuilding { kind = "arrow_tower", pos = far, byPlayer = true }, r => sent = r.ok ? "ok " + (r.reason ?? "") : "refused " + r.reason);
            yield return WaitFor(() => sent != null, 3f);
            yield return new WaitForSeconds(1f);
            var st = hud.Game.State;
            Debug.Log($"parade {scene}: far tower sent: {sent}; queue {st.buildQueue.Count}, walking {st.walkingToBuild}");
            var heroAt = new Vector2(Cur.HeroX, Cur.HeroY);
            rig.Jump(WorldKit.ToWorld((heroAt.x + far.x) / 2f, (heroAt.y + far.y) / 2f), 34f);
            yield return Shot("2-far-tower-ghost-and-path");
            Check("a far tower is queued and the hero walks to it", sent != null && sent.StartsWith("ok") && (st.buildQueue.Count > 0 || st.walkingToBuild), $"{sent}; queue {st.buildQueue.Count}, walking {st.walkingToBuild}");
            int tower = 0;
            yield return WaitFor(() => { foreach (var b in hud.Game.State.buildings) if (b.kind == "arrow_tower" && Vector2.Distance(b.pos, far) < 1.6f) { tower = b.id; return true; } return false; }, 90f);
            rig.Jump(WorldKit.ToWorld(far.x, far.y), 18f);
            yield return Shot("3-far-tower-built");
            Check("the far tower is built once he is there", tower != 0, tower != 0 ? $"tower {tower}, hero at ({Cur.HeroX:0.0}, {Cur.HeroY:0.0})" : "not built within 90 s");
            // 2. A far wall piece dented by runners, then repaired from afar.
            var walls = hud.Game.State.walls;
            UiWall wall = null; float wd = 0f;
            foreach (var w in walls) { float d = Vector2.Distance((w.from + w.to) / 2f, new Vector2(Cur.HeroX, Cur.HeroY)); if (d > wd) { wd = d; wall = w; } }
            if (wall == null) { Debug.Log($"parade {scene}: no wall on the map, the repair is skipped, not counted"); yield break; }
            var wm = (wall.from + wall.to) / 2f; var outw = (wm - new Vector2(Cur.HearthX, Cur.HearthY)).normalized;
            Spawn("runner", wm.x + outw.x * 2f, wm.y + outw.y * 2f, 6, 1f);
            yield return WaitFor(() => { foreach (var w in hud.Game.State.walls) if (w.id == wall.id) return w.hp < w.maxHp * 0.8f; return false; }, 25f);
            Send(new DebugKillAllEnemies(), "clear");
            yield return new WaitForSeconds(1f);
            float hp0 = 0f; foreach (var w in hud.Game.State.walls) if (w.id == wall.id) hp0 = w.hp;
            string rep = null;
            ui.Send(new RepairWall { id = wall.id }, r => rep = r.ok ? "ok " + (r.reason ?? "") : "refused " + r.reason);
            yield return WaitFor(() => rep != null, 3f);
            Debug.Log($"parade {scene}: repair of wall {wall.id} at ({wm.x:0.0}, {wm.y:0.0}), {wd:0} m from the hero, hp {hp0:0} of {wall.maxHp:0}: {rep}");
            float hp1 = hp0;
            yield return WaitFor(() => { foreach (var w in hud.Game.State.walls) if (w.id == wall.id) { hp1 = w.hp; return w.hp >= w.maxHp - 0.5f; } return false; }, 90f);
            rig.Jump(WorldKit.ToWorld(wm.x, wm.y), 16f);
            yield return Shot("4-far-wall-repaired");
            Check("a far wall piece is repaired once he reaches it", rep != null && rep.StartsWith("ok") && hp1 > hp0, $"{rep}; hp {hp0:0} then {hp1:0} of {wall.maxHp:0}");
        }
    }
}
