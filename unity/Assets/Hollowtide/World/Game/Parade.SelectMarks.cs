using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "selectmarks" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_selectmarks = Scene("selectmarks", "maps/test-flat-arena", "proof", "front", "300", p => p.SelectMarksScene());

        // selectmarks -map maps/test-flat-arena (17 Nov, Yassine: the main base's green square was far smaller than the building, "why
        // doesn't it automatically use the size of the building?"): the main base selected at each of its 5 drawn levels, then an arrow
        // tower and a router (one tile), each pictured with the HUD and logged with its catalog size against its drawn footprint
        // (BuildingRenderer.Footprint). Checks the square is at least as wide as the drawing (ui uses the drawn size through DrawnSize),
        // and that a click on the drawn base's outer part, outside the catalog square, still selects it.
        IEnumerator SelectMarksScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/selectmarks" : "../../../../Logs/selectmarks");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (rig == null || hud == null) { Check("camera and HUD", false, $"rig {rig != null}, hud {hud != null}"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            float hx = Cur.HearthX, hy = Cur.HearthY;
            Send(new PlaceBuilding { kind = "arrow_tower", pos = new Vector2(hx + 9f, hy), byPlayer = true }, "tower");
            Send(new PlaceBuilding { kind = Hollowtide.Game.CommandLog.Junction, pos = new Vector2(hx - 7.5f, hy + 0.5f), byPlayer = true }, "router");
            yield return new WaitForSeconds(6f);
            var B = WorldGame.Current.Buildings;
            IEnumerator Shot(string name, int id, Vector3 at, float distance)
            {
                hud.Select(id);
                rig.Yaw = 0f; rig.Jump(at, distance);
                for (int f = 0; f < 30; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
            }
            float Row(string kind) { var r = hud.Catalog.Row(kind); return r != null ? r.size : -1f; }
            int hearthId = Cur.HearthId;
            var hearth = WorldKit.ToWorld(hx, hy);
            // 17 Nov, design: the top strip by day (ui 8af25f0's fixes from his shot), nothing selected.
            hud.Select(0); rig.Yaw = 0f; rig.Jump(hearth, 30f);
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "0-top-strip-by-day.png"));
            yield return new WaitForEndOfFrame();
            for (int f = 0; f < 5; f++) yield return null;
            float smallestRoom = 99f;
            for (int lv = 1; lv <= 5; lv++)
            {
                WorldGame.CoreStage = lv;
                for (int f = 0; f < 10; f++) yield return null;
                float drawn = B.Footprint(hearthId, out var mid);
                var marked = hud.DrawnSize != null ? hud.DrawnSize(hearthId).size : 0f;
                Debug.Log($"parade {scene}: main base level {lv}: catalog {Row("hearthfire"):0.0} m, drawn {drawn:0.0} m centred ({mid.x:0.0}, {mid.z:0.0}), DrawnSize says {marked:0.0} m");
                smallestRoom = Mathf.Min(smallestRoom, Mathf.Max(Row("hearthfire"), marked) - drawn);
                yield return Shot($"{lv}-main-base-level-{lv}-selected", hearthId, hearth, 26f);
            }
            WorldGame.CoreStage = 0;
            Check("the main base's square covers its drawing at every level", smallestRoom >= -0.3f, $"square minus drawing, the tightest of 5 levels: {smallestRoom:0.0} m");
            int tower = 0, router = 0;
            foreach (var b in hud.Game.State.buildings) { if (b.kind == "arrow_tower") tower = b.id; else if (b.kind == Hollowtide.Game.CommandLog.Junction) router = b.id; }
            foreach (var (id, kind, name, x, y) in new[] { (tower, "arrow_tower", "6-arrow-tower-selected", hx + 9f, hy), (router, Hollowtide.Game.CommandLog.Junction, "7-router-one-tile-selected", hx - 7.5f, hy + 0.5f) })
            {
                if (id == 0) { Check(kind + " placed", false, "not found"); continue; }
                float drawn = B.Footprint(id, out _);
                var marked = hud.DrawnSize != null ? hud.DrawnSize(id).size : 0f;
                Debug.Log($"parade {scene}: {kind}: catalog {Row(kind):0.0} m, drawn {drawn:0.0} m, DrawnSize says {marked:0.0} m");
                Check(kind + "'s square covers its drawing", Mathf.Max(Row(kind), marked) >= drawn - 0.3f, $"catalog {Row(kind):0.0}, drawn {drawn:0.0}, DrawnSize {marked:0.0}");
                yield return Shot(name, id, WorldKit.ToWorld(x, y), 14f);
            }
            // A click on the drawn base outside the catalog square: halfway between the two edges, east of the fire.
            hud.Select(0);
            float drawn5 = B.Footprint(hearthId, out var mid5);
            float px = mid5.x + (Row("hearthfire") / 2f + drawn5 / 2f) / 2f, py = mid5.z;
            var cam = Camera.main;
            rig.Jump(hearth, 26f);
            for (int f = 0; f < 20; f++) yield return null;
            var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(px, py, 1f));
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftDown = true, leftHeld = true };
            yield return null;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftUp = true };
            yield return null;
            hud.ScriptedInput = null;
            for (int f = 0; f < 10; f++) yield return null;
            var selField = typeof(HollowtideUI).GetField("selection", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int picked = selField?.GetValue(hud) is SelectionPanel sel ? sel.SelectedId : -1;   // test only: ui's own field, read not written
            Check("a click on the drawn base selects it", picked == hearthId, $"clicked ({px:0.0}, {py:0.0}), drawn {drawn5:0.0} m, catalog {Row("hearthfire"):0.0} m; selected {picked}, the base is {hearthId}");

            // 17 Nov, sim 017ee9e (rules 24): a plank no longer pays for wood. 20 planks in the pile, an arrow tower built (a wood cost):
            // the planks stay as they were and the wood pays.
            {
                int P(string k) => hud.Game.State.pile.TryGetValue(k, out int n) ? n : 0;
                Send(new DebugGive { item = "plank", count = 20 }, "planks");
                yield return new WaitForSeconds(1f);
                int plank0 = P("plank"), wood0 = P("wood");
                Send(new PlaceBuilding { kind = "arrow_tower", pos = new Vector2(hx - 9f, hy + 6f), byPlayer = true }, "tower paid with wood");
                yield return new WaitForSeconds(5f);
                int plank1 = P("plank"), wood1 = P("wood");
                bool stood = false; foreach (var b in hud.Game.State.buildings) if (b.kind == "arrow_tower" && Vector2.Distance(b.pos, new Vector2(hx - 9f, hy + 6f)) < 1.6f) stood = true;
                Debug.Log($"parade {scene}: tower with planks in the pile: planks {plank0} then {plank1}, wood {wood0} then {wood1}, tower stands {stood}");
                Check("a tower built with planks in the pile leaves the planks untouched", stood && plank0 >= 20 && plank1 == plank0 && wood1 < wood0,
                    $"planks {plank0} then {plank1}, wood {wood0} then {wood1}, tower stands {stood}");
            }

            // 17 Nov, Yassine's live game (run 2026-11-17-115356-abbey): a belt beside the main base could not be taken down, since a
            // click inside the base's drawn square picked the base. A belt along the base's north edge, inside its drawn square and
            // outside its footprint; Take down clicked on its tile nearest the base must take that tile, not the base.
            hud.Select(0);
            float edgeY = hy + 2.5f;
            Send(new PlaceBelt { points = new List<Vector2> { new Vector2(hx + 9.5f, edgeY), new Vector2(hx + 2.5f, edgeY) } }, "belt along the base");
            yield return new WaitForSeconds(1.5f);
            int BeltOn(float x, float y) { var t = PlacementTool.SnapPoint(new Vector2(x, y)); foreach (var b in hud.Game.State.belts) if (PlacementTool.OnTile(b, t)) return b.id; return 0; }
            { var near = new List<string>(); foreach (var b in hud.Game.State.belts) if (Vector2.Distance(b.from, new Vector2(hx + 5f, edgeY)) < 8f) near.Add($"{b.id} ({b.from.x},{b.from.y})-({b.to.x},{b.to.y})"); Debug.Log($"parade {scene}: belts near the base's north edge: {(near.Count == 0 ? "none" : string.Join(", ", near))}"); }
            // The belt's tile nearest the base (17 Nov, sim d0aa6af: the base's footprint is 6 tiles now, its drawn size, so the line stops
            // at its edge); clicked on its middle.
            float tx = hx + 2.5f; int target = 0; float bestD = 99f;
            foreach (var b in hud.Game.State.belts)
            {
                var m = (b.from + b.to) / 2f;
                if (Mathf.Abs(m.y - edgeY) > 0.3f) continue;
                float d = Vector2.Distance(m, new Vector2(hx, hy));
                if (d < bestD) { bestD = d; target = b.id; tx = m.x; }
            }
            var drop = hud.Catalog.rows.Find(r => r.mode == PlaceMode.Dismantle);
            Check("a belt tile under the base's drawn edge", target != 0 && drop != null, $"belt at ({tx}, {edgeY}): {target}, take down tool {(drop != null ? drop.kind : "none")}");
            if (target != 0 && drop != null)
            {
                rig.Yaw = 0f; rig.Jump(hearth, 16f);
                hud.PickTool(drop.kind);
                for (int f = 0; f < 20; f++) yield return null;
                var bp = cam.WorldToScreenPoint(WorldKit.ToWorld(tx, edgeY));
                hud.ScriptedInput = new UiInput { mouse = new Vector2(bp.x, bp.y) };
                for (int f = 0; f < 10; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, "8-take-down-a-belt-under-the-base-edge-before.png"));
                yield return new WaitForEndOfFrame();
                hud.ScriptedInput = new UiInput { mouse = new Vector2(bp.x, bp.y), leftDown = true, leftHeld = true };
                yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(bp.x, bp.y), leftUp = true };
                yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(bp.x, bp.y), cancel = true };
                yield return null;
                hud.ScriptedInput = null;
                yield return new WaitForSeconds(1.5f);
                for (int f = 0; f < 10; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, "9-take-down-a-belt-under-the-base-edge-after.png"));
                yield return new WaitForEndOfFrame();
                bool baseStands = false; foreach (var b in hud.Game.State.buildings) if (b.id == hearthId) baseStands = true;
                Check("Take down on a belt under the base's drawn edge takes the belt", BeltOn(tx, edgeY) == 0 && (baseStands || hud.Game.State.hearthfire.id == hearthId),
                    $"belt tile at ({tx}, {edgeY}) now {BeltOn(tx, edgeY)} (was {target}); the base still stands {baseStands || hud.Game.State.hearthfire.id == hearthId}");
            }

            // 17 Nov, design: a belt ending against the base's visible side, carrying wood in (Yassine's 115356 game: his line released on
            // the base did not deliver). An unloader set to wood south east of the base, routed by the sim into the base, then watched.
            // An unloader draws from a storehouse beside it (17 Nov run: "no_store" without one); the belt lab's own layout, 3 m apart.
            Send(new PlaceBuilding { kind = "storehouse", pos = new Vector2(hx + 9f, hy - 11f), byPlayer = true }, "storehouse");
            yield return new WaitForSeconds(4f);
            Send(new PlaceBuilding { kind = "unloader", pos = new Vector2(hx + 9f, hy - 8f), byPlayer = true }, "unloader");
            yield return new WaitForSeconds(5f);
            int intoBase = 0;
            void Into(int from, string item, int n) { if (from == hearthId && item == "wood") intoBase += n; }
            FeelHooks.PileAddedFrom += Into;
            // Whichever way the sim takes it in (a store's pile, or the building's own stock with ItemArrived), counted once each.
            void Arrived(int id, string item, Vector3 at) { if (id == hearthId && item == "wood") intoBase++; }
            FeelHooks.BeltItemArrived += Arrived;
            {
                int store = 0, un = 0;
                foreach (var b in hud.Game.State.buildings) { if (b.kind == "storehouse") store = b.id; if (b.kind == "unloader") un = b.id; }
                Debug.Log($"parade {scene}: placed for the base line: storehouse {store}, unloader {un}");
                if (store == 0 || un == 0) Check("the base line's storehouse and unloader stand", false, $"storehouse {store}, unloader {un}: nothing below can run");
            }
            string laid = null; int unl = 0; var routePts = new List<Vector2>();
            yield return host.StartCoroutine(AskSim(sim =>
            {
                unl = BuildingAt(sim, hx + 9f, hy - 8f);
                if (unl == 0) return "no unloader";
                var r = sim.RouteBelt(unl, hearthId);
                if (!r.Ok) return "no route: " + r.Reason;
                foreach (var q in r.Points) routePts.Add(new Vector2(q.x, q.y));
                var apply = sim.Apply(new Hollowtide.Game.PlaceBelt(new List<Hollowtide.Core.Vec2>(r.Points)) { PressedOn = unl, ReleasedOn = hearthId });
                return (apply.Ok ? "laid" : "refused " + apply.Reason) + " " + string.Join(" ", new List<Hollowtide.Core.Vec2>(r.Points).ConvertAll(q => $"({q.x},{q.y})"));
            }, a2 => laid = a2));
            Send(new SetUnloaderItem { id = unl, item = "wood" }, "unloader wood");
            Check("a belt into the base's side", laid != null && laid.StartsWith("laid"), laid ?? "no answer");
            // 17 Nov, sim 2eae625 (rules 23): a tower takes from a belt running past its side what it has room for, the rest goes on. Two
            // arrow towers beside the line's longest leg, at a third and two thirds of it, 1.5 m off its side.
            int hops = 0; bool hopShot = false; float firstHop = -1f;
            void OnHop(int k, Vector3 f, Vector3 t2) { hops++; if (firstHop < 0f) firstHop = Time.realtimeSinceStartup; }
            FeelHooks.ItemHop += OnHop;
            var towersBy = new List<Vector2>();
            if (routePts.Count >= 2)
            {
                int leg = 0; for (int i = 1; i + 1 < routePts.Count; i++) if ((routePts[i + 1] - routePts[i]).magnitude > (routePts[leg + 1] - routePts[leg]).magnitude) leg = i;
                var la = routePts[leg]; var lb = routePts[leg + 1]; var legDir = (lb - la).normalized; var perp = new Vector2(-legDir.y, legDir.x);
                foreach (float f3 in new[] { 0.34f, 0.67f })
                {
                    var t = la + (lb - la) * f3;
                    // A 2 tile tower sits on whole metres: along the leg on a whole metre, 1.5 m off the belt tile's middle across it
                    // (the 13:14 run put them on half metres and found none there).
                    var at = t + perp * 1.5f;
                    if (Mathf.Abs(legDir.x) > 0.5f) at = new Vector2(Mathf.Round(t.x), Mathf.Floor(la.y) + 0.5f + perp.y * 1.5f);
                    else at = new Vector2(Mathf.Floor(la.x) + 0.5f + perp.x * 1.5f, Mathf.Round(t.y));
                    towersBy.Add(at);
                    Send(new PlaceBuilding { kind = "arrow_tower", pos = at, byPlayer = true }, "tower beside the line");
                }
                Debug.Log($"parade {scene}: towers beside the line's leg ({la.x},{la.y})-({lb.x},{lb.y}) at {string.Join(", ", towersBy.ConvertAll(v => $"({v.x},{v.y})"))}");
                yield return new WaitForSeconds(4f);
                var found = new List<string>();
                foreach (var t in towersBy) { int got = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "arrow_tower" && Vector2.Distance(b.pos, t) < 1.6f) got = b.id; found.Add($"({t.x},{t.y}) {(got != 0 ? got.ToString() : "MISSING")}"); }
                Debug.Log($"parade {scene}: towers beside the line found: {string.Join(", ", found)}");
                if (found.Exists(x => x.EndsWith("MISSING"))) Check("both towers beside the line stand", false, string.Join(", ", found));
            }
            yield return new WaitForSeconds(12f);
            UiBelt end = null; float endD = 99f;
            foreach (var b in hud.Game.State.belts) { float d = Vector2.Distance(b.to, new Vector2(hx, hy)); if (d < endD && Vector2.Distance(b.from, new Vector2(hx + 9f, hy - 8f)) > 1.5f) { endD = d; end = b; } }
            // Items seen on the last tile over 4 s (one frame can fall between two items on a thin line).
            int itemsAtEnd = 0;
            for (float until2 = Time.realtimeSinceStartup + 4f; Time.realtimeSinceStartup < until2 && end != null; )
            {
                var cs = Cur;
                for (int i = 0; i < cs.BeltItemCount; i++) if (Vector2.Distance(new Vector2(cs.ItemX[i], cs.ItemY[i]), (end.from + end.to) / 2f) < 1f) itemsAtEnd++;
                yield return null;
            }
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(end != null ? end.to.x : hx, end != null ? end.to.y : hy), 14f);
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "10-belt-into-the-base-side-wood.png"));
            yield return new WaitForEndOfFrame();
            Debug.Log($"parade {scene}: wood the base put into the pile from its belt so far: {intoBase}");
            Check("the belt into the base delivers", end != null && !end.endRefused && !end.deadEnd && intoBase > 0,
                end == null ? "no belt end found" : $"last tile ({end.from.x},{end.from.y})-({end.to.x},{end.to.y}), {endD:0.0} m from the base's middle, refused {end.endRefused}, dead end {end.deadEnd}, items seen on it {itemsAtEnd}, wood into the base {intoBase}");
            if (towersBy.Count == 2)
            {
                // The upstream tower fills first and only then lets wood on to the next (rules 23: what it has room for), so both are
                // asked every 2 s for up to 40 s (13:36 run: 96 and 0 at a single look).
                string loaded = null;
                for (float until3 = Time.realtimeSinceStartup + 40f; Time.realtimeSinceStartup < until3; )
                {
                yield return host.StartCoroutine(AskSim(sim =>
                {
                    var parts = new List<string>(); bool all = true;
                    foreach (var t in towersBy)
                    {
                        int id = 0; float bd = 1.6f;
                        for (int k = 0; k < sim.World.Buildings.High; k++) { if (!sim.World.Buildings.IsAlive(k)) continue; var bb = sim.World.Buildings.Items[k]; float dd = (float)System.Math.Sqrt((bb.Pos.x - t.x) * (bb.Pos.x - t.x) + (bb.Pos.y - t.y) * (bb.Pos.y - t.y)); if (dd < bd) { bd = dd; id = bb.Id; } }
                        int shots = id != 0 && sim.World.Buildings.TryResolve(id, out int sl) ? sim.State.Arrows(sim.World.Buildings.Items[sl]) : -1;
                        if (shots <= 0) all = false;
                        parts.Add($"({t.x},{t.y}) {shots}");
                    }
                    return (all ? "yes" : "no") + ": shots " + string.Join(", ", parts);
                }, a3 => loaded = a3));
                if (loaded != null && loaded.StartsWith("yes")) break;
                yield return new WaitForSeconds(2f);
                }
                // An item hopping in (sim 017ee9e): the camera on the towers, the picture 0.15 s after the next hop starts.
                var mid2 = (towersBy[0] + towersBy[1]) / 2f;
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(mid2.x, mid2.y), 12f);
                int hops0 = hops;
                yield return WaitFor(() => hops > hops0, 15f);
                if (hops > hops0)
                {
                    yield return new WaitForSeconds(0.15f);
                    Photo(System.IO.Path.Combine(dir, "15-item-hopping-into-a-tower.png"));
                    yield return new WaitForEndOfFrame();
                    hopShot = true;
                }
                FeelHooks.ItemHop -= OnHop;
                Check("items hop from the belt into the towers", hops > 0 && hopShot, $"{hops} hops seen, pictured {hopShot}");
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(mid2.x, mid2.y), 18f);
                for (int f = 0; f < 30; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, "12-belt-past-two-towers-into-the-base.png"));
                yield return new WaitForEndOfFrame();
                Check("two towers beside the line are loaded, and the line still reaches the base", loaded != null && loaded.StartsWith("yes") && intoBase > 0, $"{loaded ?? "no answer"}; wood into the base {intoBase}");
                FeelHooks.PileAddedFrom -= Into; FeelHooks.BeltItemArrived -= Arrived;
            }

            // 17 Nov, content 77b3db4: planks are back, and the sawmill (3 tiles, in north, out south) with them. One placed west of the
            // base by day, pictured with its square, its drawn size logged.
            Send(new PlaceBuilding { kind = "sawmill", pos = new Vector2(hx - 12.5f, hy - 6.5f), byPlayer = true }, "sawmill");
            yield return new WaitForSeconds(5f);
            int saw = 0; foreach (var b in hud.Game.State.buildings) if (b.kind == "sawmill") saw = b.id;
            float sawDrawn = saw != 0 ? B.Footprint(saw, out _) : 0f;
            Check("a sawmill stands, drawn", saw != 0 && sawDrawn > 0.5f && WorldGame.Current.Buildings.HasModel("sawmill"), $"sawmill {saw}, catalog {Row("sawmill"):0.0} m, drawn {sawDrawn:0.0} m");
            if (saw != 0) yield return Shot("14-sawmill", saw, WorldKit.ToWorld(hx - 12.5f, hy - 6.5f), 14f);

            // 17 Nov, sim fe1a79f (rules 21): bone archers shoot walls from range. A palisade north of the base, three archers beyond it at
            // night; every EnemyShot whose target is that wall counted, pictured while they shoot.
            int wallShots = 0;
            void Shot2(int id, string kind, int other, Vector3 from, Vector3 to, float amount) { foreach (var w in hud.Game.State.walls) if (w.id == other) { wallShots++; break; } }
            FeelHooks.EnemyShot += Shot2;
            Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 6f, hy + 10f), to = new Vector2(hx + 6f, hy + 10f) }, "wall");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return WaitFor(() => Cur.Phase == 2, 10f);
            // 17 Nov, Yassine: "I don't see their projectile": ten archers (the 17:48 run had three), pictured the frame at least four drawn
            // arrows are in the air (WorldGame.EnemyArrows), and every shot counted as a drawn arrow.
            var wg = WorldGame.Current;
            int loosed0 = wg != null ? wg.EnemyArrowsLoosed : 0;
            rig.Locked = false;
            Spawn("bone_archer", hx, hy + 24f, 10, 1f);
            yield return WaitFor(() => wallShots >= 2, 30f);
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 15f), 22f);
            int mostFlying = 0;
            yield return WaitFor(() => { int n = wg != null ? wg.EnemyArrowsFlying : 0; if (n > mostFlying) mostFlying = n; return n >= 1; }, 15f);
            Photo(System.IO.Path.Combine(dir, "11-archers-shooting-a-wall-at-night.png"));
            yield return new WaitForEndOfFrame();
            FeelHooks.EnemyShot -= Shot2;
            int drawnArrows = wg != null ? wg.EnemyArrowsLoosed - loosed0 : 0;
            Check("bone archers shoot the wall at night", wallShots >= 2, $"{wallShots} shots at the wall");
            Check("the archers' arrows are drawn in flight", wallShots > 0 && drawnArrows * 10 >= wallShots * 9 && mostFlying >= 1, $"{drawnArrows} arrows drawn for {wallShots} shots at the wall, one pictured in flight ({mostFlying} in the air then)");

            // 17 Nov, sim 2eae625 (rules 22): an ox's charge throws aside and hurts the enemies in its way. Runners at the palisade, an ox
            // beyond them; when it starts its run at the wall, every runner's place is noted, and again 1 s later.
            Vector3 chargeFrom = default, chargeTo = default; bool charged = false;
            void OnCharge(int id, Vector3 from, Vector3 to, float secs) { if (!charged) { charged = true; chargeFrom = from; chargeTo = to; } }
            FeelHooks.ChargeStarted += OnCharge;
            Spawn("runner", hx, hy + 13f, 8, 1f);
            yield return new WaitForSeconds(2f);
            Spawn("rift_ox", hx + 3f, hy + 24f, 1, 1f);   // 13:14 run: (0, 32) was blocked on the arena
            yield return new WaitForSeconds(1f);
            { int oxen = 0, runners = 0; var e2 = Cur.Enemies; for (int i = 0; i < e2.High; i++) if (e2.Alive[i]) { var k = runner.Sim.EnemyNames; string n = e2.Kind[i] < k.Count ? k[e2.Kind[i]] : "?"; if (n == "rift_ox") oxen++; else if (n == "runner") runners++; }
              Debug.Log($"parade {scene}: out for the charge: {oxen} ox, {runners} runners");
              if (oxen == 0) Check("an ox is out for the charge", false, "the ox spawn was refused or it died at once: no charge can be seen"); }
            yield return WaitFor(() => charged, 40f);
            var before = new Dictionary<int, (Vector2 p, float hp)>();
            { var e0 = Cur.Enemies; for (int i = 0; i < e0.High; i++) if (e0.Alive[i]) before[i] = (new Vector2(e0.X[i], e0.Y[i]), e0.Hp01[i]); }
            if (charged) { rig.Yaw = 0f; rig.Jump((chargeFrom + chargeTo) / 2f, 18f); }
            yield return new WaitForSeconds(0.6f);
            Photo(System.IO.Path.Combine(dir, "13-ox-charge-throws-runners-aside.png"));
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(0.5f);
            int thrown = 0, hurt = 0; var e1 = Cur.Enemies;
            foreach (var kv in before)
            {
                int i = kv.Key; if (i >= e1.High) continue;
                if (!e1.Alive[i]) { hurt++; continue; }
                if (Vector2.Distance(kv.Value.p, new Vector2(e1.X[i], e1.Y[i])) > 2f) thrown++;
                if (e1.Hp01[i] < kv.Value.hp - 0.01f) hurt++;
            }
            FeelHooks.ChargeStarted -= OnCharge;
            Check("an ox's charge throws runners aside", charged && (thrown > 0 || hurt > 0), charged ? $"{thrown} thrown more than 2 m in 1 s, {hurt} hurt or killed, of {before.Count} enemies out" : "no charge within 40 s");
        }
    }
}
