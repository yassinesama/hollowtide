using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "range" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_range = Scene("range", "maps/abbey", "proof", "-", "-", p => p.RangeScene());

        // range -map maps/range (19 Nov, ordered by him: lanes of monsters walking west to east past his raised strips, new ones every
        // 20 s, gone at the east end): the map bare (no mountain, prop or forest drawn), lanes known to ui, monsters spawned and leaving,
        // an arrow tower on the first strip shooting and counted; the frame time with every lane walking; a picture.
        IEnumerator RangeScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/range" : "../../../../Logs/range");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            // As he reaches it (his 17:26 run: the abbey's rifts were still drawn after it): the scene starts on the abbey, then the
            // menu entry's "map:range".
            float abbeyStart = WorldGame.LastStartSeconds; long abbeyBuild = WorldGame.LastBuildMs;
            float rangeStart = -1f, worstLoadFrame = 0f; bool sawLoading = false;
            if (!runner.Map.Bare)
            {
                // 19 Nov (his starts froze for 9.6 s): from the pick to the first playable frame, the worst frame while the loading
                // picture is up, and whether the loading state showed at all.
                bool started = false; float picked = Time.realtimeSinceStartup;
                ui.StartGame("map:range", () => started = true);
                while ((!started || !(Cur != null && runner.Map.Bare && Cur.Tick > 5 && WorldGame.Current != null && !UiGameBridge.WorldLoading)) && Time.realtimeSinceStartup - picked < 40f)
                {
                    yield return null;
                    if (UiGameBridge.WorldLoading) sawLoading = true;
                    worstLoadFrame = Mathf.Max(worstLoadFrame, Time.unscaledDeltaTime * 1000f);
                }
                rangeStart = Time.realtimeSinceStartup - picked;
            }
            Check("starts: abbey from launch and the Range from its pick under 5 s each, no frame over 500 ms, the loading state shown",
                  abbeyStart > 0f && abbeyStart < 5f && rangeStart > 0f && rangeStart < 5f && worstLoadFrame < 500f && sawLoading,
                  $"abbey launch to playable {abbeyStart:0.00} s (world build {abbeyBuild} ms); Range pick to playable {rangeStart:0.00} s (world build {WorldGame.LastBuildMs} ms); worst frame while loading {worstLoadFrame:0} ms; loading shown {sawLoading}; stages in the log (world build:, sim start:)");
            var map = runner.Map; var hud = Object.FindFirstObjectByType<HollowtideUI>();
            int spawned = 0, left = 0;
            void OnSeen(int type, int id, float amount) { if (type == EventTypes.EnemySpawned) spawned++; else if (type == 82) left++; }
            WorldGame.EventSeen += OnSeen;
            int lanes = map.Lanes.Count, uiLanes = hud.Game.State.lanes.Count;
            bool bare = map.Bare && WorldGame.Bare;
            int rocksDrawn = WorldGame.Current.RocksLaid;   // 16:58: counting renderers by name caught 30 that were not rocks
            // An arrow tower on the first strip: from the lane's middle northward until a spot is accepted.
            var l0 = map.Lanes.Count > 0 ? map.Lanes[0] : default;
            var mid = new Vector2((l0.fromX + l0.toX) / 2f, (l0.fromY + l0.toY) / 2f);
            Vector2 spot = default; bool found = false;
            foreach (var it in new[] { "wood", "plank", "stone", "iron" }) Send(new DebugGive { item = it, count = 3000 }, it);
            Send(new DebugBuildRadius { tiles = 400f }, "radius");
            yield return new WaitForSeconds(0.3f);
            for (float dy = 4f; dy <= 16f && !found && lanes > 0; dy += 1f)
            {
                var at = RealSim.SnapTile(mid + new Vector2(0f, dy)); string ans = null; var ask = new PlaceBuilding { kind = "arrow_tower", pos = at, byPlayer = true };
                for (int f = 0; f < 30 && ans == null; f++) { if (ui.TryCheck(ask, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) ans = r.ok ? "ok" : r.reason; yield return null; }
                if (ans == "ok") { spot = at; found = true; }
            }
            if (found) Send(new PlaceBuilding { kind = "arrow_tower", pos = spot, byPlayer = true }, "arrow tower");
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { CameraRig.NoInput = true; rig.Locked = false; rig.Jump(WorldKit.ToWorld(mid.x, mid.y + 4f), 40f); }
            // 45 s: two waves of every lane at 20 s apart, long enough for the first to cross.
            float sum = 0f, worst = 0f; int n = 0; float w0 = Time.realtimeSinceStartup; bool shot = false;
            while (Time.realtimeSinceStartup - w0 < 45f)
            {
                yield return null; float ms = Time.unscaledDeltaTime * 1000f; sum += ms; worst = Mathf.Max(worst, ms); n++;
                if (!shot && Time.realtimeSinceStartup - w0 > 25f) { Photo(System.IO.Path.Combine(dir, "1-first-strip-and-lane.png")); shot = true; }
            }
            WorldGame.EventSeen -= OnSeen;
            var audit = WorldGame.Current.PosedAudit(Cur);
            Check("every posed body drawn is its own live monster (no giant over an archer)", audit.wrong == 0,
                  $"{audit.wrong} posed bodies on a slot of another kind or gone; {audit.drawn} posed bodies drawn, {audit.live} posed kind monsters alive");
            float dmg = 0f; int kills = 0; foreach (var c in hud.Game.State.towerCounts) { dmg += c.damage; kills += c.kills; }
            float laneDmg = 0f; foreach (var c in hud.Game.State.laneCounts) laneDmg += c.damage;
            // The ammo picker (endless ammo): the tower set to stone arrows, then read back.
            int towerId = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "arrow_tower" && Vector2.Distance(b.pos, spot) < 1.5f) towerId = b.id;
            string ammoBefore = null, ammoAfter = null, ammoWhy = null;
            foreach (var b in hud.Game.State.buildings) if (b.id == towerId) ammoBefore = b.chosenAmmo;
            if (towerId != 0) { ui.Send(new SetTowerAmmo { id = towerId, item = "stone_arrow" }, r => ammoWhy = r.ok ? "ok" : r.reason); yield return WaitFor(() => ammoWhy != null, 5f); yield return new WaitForSeconds(1f); }
            foreach (var b in hud.Game.State.buildings) if (b.id == towerId) ammoAfter = b.chosenAmmo;
            int walking = 0; for (int s = 0; s < Cur.Enemies.High; s++) if (Cur.Enemies.Alive[s]) walking++;
            Debug.Log($"parade {scene}: {lanes} lanes ({uiLanes} for ui), bare {bare}, {rocksDrawn} rock renderers, tower at {spot} ({found}), {spawned} spawned, {left} left at the east end, {walking} walking now, tower damage {dmg:0} kills {kills}; frames average {sum / Mathf.Max(1, n):0.0} ms, worst {worst:0.0} ms over {n}");
            Check("the Range loads bare: lanes known to ui, no mountain or rock drawn", lanes > 0 && uiLanes == lanes && bare && rocksDrawn == 0, $"{lanes} lanes, ui {uiLanes}, bare {bare}, rock renderers {rocksDrawn}");
            Check("every lane spawns and its monsters leave at the east end", spawned >= lanes && left > 0, $"{spawned} spawned for {lanes} lanes, {left} left");
            Check("a tower on the first strip shoots and is counted, and the lane totals move", found && dmg > 0f && laneDmg > 0f, $"tower {(found ? spot.ToString() : "not placed")}, damage {dmg:0}, kills {kills}, lanes' damage {laneDmg:0}");
            Check("the ammo picker changes what the tower fires", ammoWhy == "ok" && ammoAfter == "stone_arrow", $"before {ammoBefore ?? "auto"}, set stone_arrow: {ammoWhy}, after {ammoAfter ?? "auto"}");
            Check("endless ammo on the Range", hud.Game.State.endlessAmmo, $"endlessAmmo {hud.Game.State.endlessAmmo}");
            // Test runs are capped at 30 frames a second (33.3 ms): the cap itself, not a cost, so under 40 ms average holds.
            Check("every lane walking: frames hold (average under 40 ms at the test's 30 a second cap)", n > 0 && sum / n < 40f, $"average {sum / Mathf.Max(1, n):0.0} ms, worst {worst:0.0} ms, {walking} walking; 1-first-strip-and-lane.png");
        }
    }
}
