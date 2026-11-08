using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The -uishot run: sets a scene on the real game, takes one screenshot and quits. Started by
    // Bind when the command line asks; a player never reaches it.
    public partial class HollowtideUI
    {
        System.Collections.IEnumerator OneShot(string path, float wait, System.Collections.Generic.List<string> steps)
        {
            // Let the game run a moment first, then set the scene, then wait and shoot.
            yield return new WaitForSecondsRealtime(Mathf.Min(2f, wait / 2f));
            Vector2 at = new Vector2(0.62f, 0.5f);
            bool keepHeld = false;
            var mapStep = steps.Find(x => x.StartsWith("map="));
            if (mapStep != null)
            {
                bool ready = false;
                Game.RestartOnMap(mapStep.Substring(4), () => ready = true);
                float until = Time.realtimeSinceStartup + 20f;
                while (!ready && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(2f);
            }
            var ringStep = steps.Find(x => x.StartsWith("ring="));
            if (ringStep != null)
            {
                // ring=1: restart this map with everything up to that ring open (ring 0 has no forge).
                bool ready = false;
                Game.RestartOnMapAtRing(Game.State.mapId, int.Parse(ringStep.Substring(5)), () => ready = true);
                float until = Time.realtimeSinceStartup + 20f;
                while (!ready && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(2f);
            }
            foreach (var st in steps)
            {
                var kv = st.Split('=');
                string key = kv[0], val = kv.Length > 1 ? kv[1] : null;
                if (key == "admin") admin.Toggle();
                else if (key == "fire") selection.Select(Game.State.hearthfire.id, false);
                else if (key == "phase") Send(new DebugSetPhase { phase = val });
                else if (key == "tool") PickTool(val);
                else if (key == "tip") ForceTooltip(val);
                else if (key == "carry")
                {
                    Send(new DebugGive { item = val, count = 20 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    Send(new HeroLoad { storehouseId = Game.State.hearthfire.id, item = val });
                    yield return new WaitForSecondsRealtime(1.5f);
                }
                else if (key == "laybelt")
                {
                    // A lumber camp on the woods nearest the fire and a belt from it to the fire.
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var ls = Game.State; UiNode wood = null;
                    foreach (var n in ls.nodes) if (n.kind == "woods" && (wood == null || (n.pos - ls.hearthfire.pos).sqrMagnitude < (wood.pos - ls.hearthfire.pos).sqrMagnitude)) wood = n;
                    if (wood != null)
                    {
                        var camp = PlacementTool.SnapBuilding(wood.pos, 2f);
                        Game.Send(new PlaceBuilding { kind = "lumber_camp", pos = camp, rotation = 0 }, r => Debug.Log("ui shot: lumber camp at " + camp + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(0.5f);
                        var fire = ls.hearthfire.pos;
                        var a = PlacementTool.SnapPoint(camp + new Vector2(camp.x < fire.x ? 1.5f : -1.5f, 0));
                        var corner = PlacementTool.SnapPoint(new Vector2(fire.x, a.y));
                        var end = PlacementTool.SnapPoint(new Vector2(fire.x, fire.y + (a.y > fire.y ? 2f : -2f)));
                        var cmd = new PlaceBelt(); cmd.points.Add(a); cmd.points.Add(corner); cmd.points.Add(end);
                        Game.Send(cmd, r => Debug.Log("ui shot: belt " + a + " " + corner + " " + end + " -> ok " + r.ok + " " + r.reason));
                    }
                }
                else if (key == "routebelt")
                {
                    // A lumber camp on the woods nearest the fire, then the belt tool: click the camp,
                    // click the fire, and the game's route waits for Enter (the picture shows it).
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var rs = Game.State; UiNode near = null;
                    foreach (var n in rs.nodes) if (n.kind == "woods" && (near == null || (n.pos - rs.hearthfire.pos).sqrMagnitude < (near.pos - rs.hearthfire.pos).sqrMagnitude)) near = n;
                    if (near != null)
                    {
                        var spot = PlacementTool.SnapBuilding(near.pos, 2f);
                        Game.Send(new PlaceBuilding { kind = "lumber_camp", pos = spot, rotation = 0 }, r => Debug.Log("ui shot: lumber camp at " + spot + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(1f);
                        PickTool("belt");
                        foreach (var target in new[] { spot, rs.hearthfire.pos })
                        {
                            var sp = Cam.WorldToScreenPoint(Ghost.Ground(target));
                            var m = new Vector2(sp.x, sp.y);
                            ScriptedInput = new UiInput { mouse = m, leftDown = true, leftHeld = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m, leftUp = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m }; yield return new WaitForSecondsRealtime(0.8f);
                        }
                        Debug.Log("ui shot: route proposed " + Placement.Proposed + ", label: " + Placement.CursorText);
                    }
                }
                else if (key == "placerot")
                {
                    // Rotation through the real R key path: pick the arrow tower, press R once (scripted
                    // input, as the keyboard would), click to place, and log what the command carried.
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    PickTool(val ?? "arrow_tower");
                    var spot = Game.State.hearthfire.pos + new Vector2(6, 0);
                    var sp = Cam.WorldToScreenPoint(Ghost.Ground(spot));
                    var m = new Vector2(sp.x, sp.y);
                    ScriptedInput = new UiInput { mouse = m }; yield return null;
                    Debug.Log("ui shot: rotation before R " + Placement.Rotation);
                    ScriptedInput = new UiInput { mouse = m, rotate = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = m }; yield return null;
                    Debug.Log("ui shot: rotation after R " + Placement.Rotation + ", hint: " + Placement.CursorText);
                    var cmd = new PlaceBuilding { kind = Placement.Row.kind, pos = PlacementTool.SnapBuilding(spot, Placement.Row.size), rotation = Placement.Rotation };
                    Debug.Log("ui shot: PlaceBuilding would carry rotation " + cmd.rotation);
                    ScriptedInput = new UiInput { mouse = m, leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = m, leftUp = true }; yield return null;
                    yield return new WaitForSecondsRealtime(1f);
                    foreach (var b in Game.State.buildings)
                        if ((b.pos - spot).sqrMagnitude < 4f) Debug.Log("ui shot: placed " + b.kind + " id " + b.id + " rotation in state " + b.rotation);
                }
                else if (key == "drawwall")
                {
                    // An arrow tower east of the fire, then a palisade dragged across it and on: the
                    // picture shows the plan (a gap round the tower). The log has every piece.
                    Send(new DebugGive { item = "wood", count = 200 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    var towerAt = PlacementTool.SnapBuilding(fire + new Vector2(6, 4), 2f);
                    Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = towerAt, rotation = 0 }, r => Debug.Log("ui shot: tower -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1f);
                    PickTool("palisade");
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var a0 = towerAt + new Vector2(-6, 0); var b0 = towerAt + new Vector2(6, 0);
                    ScriptedInput = new UiInput { mouse = Scr(a0), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(a0 + new Vector2(1, 0)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(b0), leftHeld = true }; yield return new WaitForSecondsRealtime(1f);
                    var wcmd = new PlaceWall { from = PlacementTool.SnapPoint(a0), to = PlacementTool.SnapPoint(b0), kind = "palisade" };
                    if (Game.TryCheck(wcmd, out var wr) && wr.plan != null)
                        foreach (var wp in wr.plan) Debug.Log("ui shot: wall piece " + wp.from + " to " + wp.to + " " + wp.status + (wp.gate ? " gate" : "") + " " + wp.reason);
                    Debug.Log("ui shot: wall hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "lwall")
                {
                    // An L wall through the real UI path (the palisade tool dragged with a corner), then
                    // the plan per leg in the log; a second L too long for the pile, which must lay nothing.
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    PickTool("palisade");
                    var a0 = PlacementTool.SnapPoint(fire + new Vector2(-8, 5)); var b0 = PlacementTool.SnapPoint(fire + new Vector2(4, 9));
                    ScriptedInput = new UiInput { mouse = Scr(a0), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(a0 + new Vector2(1, 0)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(b0), leftHeld = true }; yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: L wall hint before release: " + Placement.CursorText);
                    int woodBefore = Game.State.Pile("wood");
                    ScriptedInput = new UiInput { mouse = Scr(b0), leftUp = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(b0) }; yield return new WaitForSecondsRealtime(1.5f);
                    Debug.Log("ui shot: walls in state " + Game.State.walls.Count + ", wood " + woodBefore + " -> " + Game.State.Pile("wood"));
                    var big = new PlaceWall { kind = "palisade" };
                    big.points.Add(PlacementTool.SnapPoint(fire + new Vector2(-30, -12))); big.points.Add(PlacementTool.SnapPoint(fire + new Vector2(30, -12))); big.points.Add(PlacementTool.SnapPoint(fire + new Vector2(30, -30)));
                    int wallsBefore = Game.State.walls.Count;
                    Game.Send(big, r =>
                    {
                        int blockedN = 0; if (r.plan != null) foreach (var wp in r.plan) if (wp.status == "blocked") blockedN++;
                        Debug.Log("ui shot: long L -> ok " + r.ok + " reason " + r.reason + ", plan pieces " + (r.plan?.Count ?? 0) + ", blocked " + blockedN + ", walls before " + wallsBefore);
                    });
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: walls after the long L " + Game.State.walls.Count);
                    keepHeld = true;
                }
                else if (key == "hover" && val != null)
                {
                    // The mouse on the first building of that kind: the hover card and its arrows.
                    Placement.Cancel();
                    var hb = Game.State.buildings.Find(x => x.kind == val);
                    if (hb != null) { var q = Cam.WorldToScreenPoint(Ghost.Ground(hb.pos)); ScriptedInput = new UiInput { mouse = new Vector2(q.x, q.y) }; keepHeld = true; }
                    Debug.Log("ui shot: hover " + val + " -> " + (hb != null ? hb.id.ToString() : "none"));
                }
                else if (key == "edit" && val != null)
                {
                    // Select the first building of that kind, press E, move the ghost 4 m east, turn it once.
                    Placement.Cancel();
                    var eb = Game.State.buildings.Find(x => x.kind == val);
                    if (eb != null)
                    {
                        selection.Select(eb.id, false);
                        var q0 = Cam.WorldToScreenPoint(Ghost.Ground(eb.pos + new Vector2(4, 0)));
                        ScriptedInput = new UiInput { mouse = new Vector2(q0.x, q0.y), edit = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = new Vector2(q0.x, q0.y), rotate = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = new Vector2(q0.x, q0.y) }; yield return new WaitForSecondsRealtime(0.5f);
                        Debug.Log("ui shot: edit " + val + " id " + eb.id + ", in hand " + Placement.MovingId + ", rotation " + Placement.Rotation + ", hint: " + Placement.CursorText);
                        keepHeld = true;
                    }
                }
                else if (key == "neartower")
                {
                    // An arrow tower 3 m east of the hero, for the hero panel's "10 wood = 100 arrows".
                    var at3 = PlacementTool.SnapBuilding(Game.State.hero.pos + new Vector2(3, 0), Catalog.Row("arrow_tower")?.size ?? PlacementTool.Tile);
                    Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = at3, rotation = 0 }, r => Debug.Log("ui shot: tower by the hero -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: hero columns: " + Game.State.hero.stackCount + " " + Game.State.hero.stackItem);
                }
                else if (key == "walk" && val != null)
                {
                    // A right click at that screen spot (fractions), as the mouse would: a walk order.
                    var xy = val.Split(',');
                    var m = new Vector2(Screen.width * float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), Screen.height * float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
                    ScriptedInput = new UiInput { mouse = m, rightDown = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = m }; yield return new WaitForSecondsRealtime(1f);
                    var h = Game.State.hero;
                    Debug.Log("ui shot: walk order, hero at " + h.pos + ", will stop at " + (h.hasMoveTo ? h.moveTo.ToString() : "unknown") + ", marker at " + hero.MoveMarker);
                    keepHeld = true;
                }
                else if (key == "beltpath")
                {
                    // Belts piece by piece through the real UI path, the last one held for the picture:
                    //   beltpath=s      a drag shaped like an S          beltpath=u      a U turn
                    //   beltpath=round  a drag round an arrow tower      beltpath=comb   into a combiner from north and south
                    //   beltpath=clicks five single clicks: east, east, a quarter turn north, north, east
                    Send(new DebugGive { item = "wood", count = 300 }); Send(new DebugGive { item = "stone", count = 200 }); Send(new DebugGive { item = "iron", count = 50 });
                    Send(new DebugRevealAll { on = true });   // the test spot may be in the fog
                    yield return new WaitForSecondsRealtime(0.5f);
                    var O = PlacementTool.SnapPoint(Game.State.hearthfire.pos + new Vector2(-6, -24));
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    System.Collections.IEnumerator Drag(Vector2[] way, bool release)
                    {
                        ScriptedInput = new UiInput { mouse = Scr(O + way[0]), leftDown = true, leftHeld = true }; yield return null;
                        for (int w = 1; w < way.Length; w++)
                        {
                            var a = O + way[w - 1]; var b = O + way[w];
                            int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.4f));
                            for (int k = 1; k <= n; k++) { ScriptedInput = new UiInput { mouse = Scr(Vector2.Lerp(a, b, k / (float)n)), leftHeld = true }; yield return null; }
                        }
                        for (int k = 0; k < 10; k++) { ScriptedInput = new UiInput { mouse = Scr(O + way[way.Length - 1]), leftHeld = true }; yield return new WaitForSecondsRealtime(0.1f); }
                        Debug.Log("ui shot: belt path " + val + ": " + Placement.LineInfo + "; hint: " + Placement.CursorText);
                        if (release)
                        {
                            ScriptedInput = new UiInput { mouse = Scr(O + way[way.Length - 1]), leftUp = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = Scr(O + way[way.Length - 1]) }; yield return new WaitForSecondsRealtime(1f);
                        }
                    }
                    if (val == "round" || val == "comb")
                    {
                        string kind = val == "round" ? "arrow_tower" : "combiner";
                        var bAt = PlacementTool.SnapBuilding(O + new Vector2(4, 0), Catalog.Row(kind)?.size ?? PlacementTool.Tile);
                        Game.Send(new PlaceBuilding { kind = kind, pos = bAt, rotation = 0 }, r => Debug.Log("ui shot: " + kind + " at " + bAt + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(1f);
                    }
                    // Bring the spot to the middle of the screen: the game's camera through its hook,
                    // the test scene's camera moved by hand.
                    var look = O + new Vector2(2, 0);
                    if (OnMinimapGo != null) { OnMinimapGo(look); yield return new WaitForSecondsRealtime(1.5f); }
                    else
                    {
                        var ray = Cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));
                        if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float dist))
                        {
                            var mid = ray.GetPoint(dist);
                            Cam.transform.position += new Vector3(look.x - mid.x, 0, look.y - mid.z);
                        }
                        yield return null;
                    }
                    PickTool("belt");
                    yield return null;
                    if (val == "s") yield return Drag(new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 4), new Vector2(8, 4) }, false);
                    else if (val == "detour")
                    {
                        // Start, a right click at a waypoint north of the line, then the end east: start, waypoint, end.
                        ScriptedInput = new UiInput { mouse = Scr(O), leftDown = true, leftHeld = true }; yield return null;
                        for (int k = 1; k <= 10; k++) { ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(0.4f * k, 0.5f * k)), leftHeld = true }; yield return null; }
                        ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(4, 5)), leftHeld = true, rightDown = true }; yield return null;
                        for (int k = 0; k < 10; k++) { ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(9, 0)), leftHeld = true }; yield return new WaitForSecondsRealtime(0.1f); }
                        Debug.Log("ui shot: belt path detour: " + Placement.LineInfo + "; hint: " + Placement.CursorText);
                    }
                    else if (val == "retreat")
                    {
                        // Out 5 tiles east and back to 2, still held: the road is 2 tiles and nothing is laid yet.
                        int before = Game.State.belts.Count;
                        yield return Drag(new[] { new Vector2(0, 0), new Vector2(10, 0), new Vector2(4, 0) }, false);
                        Debug.Log("ui shot: retreat, belts before " + before + ", while held " + Game.State.belts.Count);
                    }
                    else if (val == "u") yield return Drag(new[] { new Vector2(0, 0), new Vector2(6, 0), new Vector2(6, 4), new Vector2(0, 4) }, false);
                    else if (val == "round") yield return Drag(new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 3), new Vector2(6, 3), new Vector2(6, 0), new Vector2(9, 0) }, false);
                    else if (val == "comb")
                    {
                        yield return Drag(new[] { new Vector2(0, 4), new Vector2(4, 4), new Vector2(4, 1.4f) }, true);
                        Debug.Log("ui shot: belts after the first " + Game.State.belts.Count);
                        yield return Drag(new[] { new Vector2(0, -4), new Vector2(4, -4), new Vector2(4, -1.4f) }, false);
                    }
                    else if (val == "clicks")
                    {
                        ScriptedInput = new UiInput { mouse = Scr(O), rotate = true }; yield return null;
                        foreach (var c in new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 2), new Vector2(2, 4), new Vector2(4, 4) })
                        {
                            var m = Scr(O + c);
                            ScriptedInput = new UiInput { mouse = m, leftDown = true, leftHeld = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m, leftUp = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m }; yield return new WaitForSecondsRealtime(0.8f);
                            Debug.Log("ui shot: click at " + (O + c) + ": " + Placement.LineInfo + "; belts now " + Game.State.belts.Count);
                        }
                        ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(4, 2)) };
                    }
                    keepHeld = true;
                }
                else if (key == "beltend")
                {
                    // The belt tool dragged by the real UI path and held, for the picture:
                    //   beltend=tower  end on the tile west of a tower: the last tile must feed it
                    //   beltend=forka  two forks side by side, the cursor on the first (forkb: the second): the end glues to that one
                    //   beltend=round  a wall between a camp and a tower: the game's road round it, green
                    Send(new DebugGive { item = "wood", count = 300 }); Send(new DebugGive { item = "stone", count = 200 }); Send(new DebugGive { item = "iron", count = 50 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var bs = Game.State; var fire = bs.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    float tSize = Catalog.Row("arrow_tower")?.size ?? PlacementTool.Tile;
                    Vector2 from, to;
                    if (val == "forka" || val == "forkb")
                    {
                        var f0 = PlacementTool.SnapPoint(fire + new Vector2(-12, -7));
                        var bc = new PlaceBelt(); bc.points.Add(f0); bc.points.Add(f0 + new Vector2(8, 0));
                        Game.Send(bc, r => Debug.Log("ui shot: belt for the forks -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(0.8f);
                        foreach (var dx in new[] { 2f, 4f })
                        {
                            var at2 = PlacementTool.SnapPoint(f0 + new Vector2(dx, 0));
                            Game.Send(new PlaceBuilding { kind = "belt_junction", pos = at2, rotation = 0 }, r => Debug.Log("ui shot: fork at " + at2 + " -> ok " + r.ok + " " + r.reason));
                            yield return new WaitForSecondsRealtime(0.8f);
                        }
                        var forks = bs.buildings.FindAll(b => b.kind == "belt_junction");
                        forks.Sort((x, y) => x.pos.x.CompareTo(y.pos.x));
                        foreach (var b in forks) Debug.Log("ui shot: fork id " + b.id + " at " + b.pos);
                        var aim = forks.Count == 0 ? f0 : forks[val == "forka" ? 0 : forks.Count - 1].pos;
                        from = PlacementTool.SnapPoint(aim + new Vector2(0, 6)); to = aim + new Vector2(0.2f, 0.3f);
                    }
                    else
                    {
                        var towerAt = PlacementTool.SnapBuilding(fire + new Vector2(9, 5), tSize);
                        Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = towerAt, rotation = 0 }, r => Debug.Log("ui shot: tower at " + towerAt + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(0.8f);
                        var westSocket = towerAt + new Vector2(-tSize / 2f, 0);
                        to = westSocket + new Vector2(-0.8f, 0.3f);
                        from = PlacementTool.SnapPoint(towerAt + new Vector2(-8, 4));
                        if (val == "round")
                        {
                            // A forge west of the tower gives out east and west; a wall in between.
                            var forgeAt = PlacementTool.SnapBuilding(towerAt + new Vector2(-9, 0), Catalog.Row("forge")?.size ?? PlacementTool.Tile);
                            Game.Send(new PlaceBuilding { kind = "forge", pos = forgeAt, rotation = 0 }, r => Debug.Log("ui shot: forge at " + forgeAt + " -> ok " + r.ok + " " + r.reason));
                            var wall = new PlaceWall { kind = "palisade" };
                            wall.points.Add(PlacementTool.SnapPoint(towerAt + new Vector2(-4, -3))); wall.points.Add(PlacementTool.SnapPoint(towerAt + new Vector2(-4, 3)));
                            wall.from = wall.points[0]; wall.to = wall.points[1];
                            Game.Send(wall, r => Debug.Log("ui shot: wall between -> ok " + r.ok + " " + r.reason));
                            yield return new WaitForSecondsRealtime(1f);
                            var fg = bs.buildings.Find(x => x.kind == "forge" && (x.pos - forgeAt).sqrMagnitude < 1f);
                            from = fg != null ? fg.pos + new Vector2((Catalog.Row("forge")?.size ?? PlacementTool.Tile) / 2f + 0.3f, 0) : forgeAt;
                        }
                    }
                    PickTool("belt");
                    ScriptedInput = new UiInput { mouse = Scr(from), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(from + (to - from).normalized * 1.5f), leftHeld = true }; yield return null;
                    for (int k = 0; k < 30; k++) { ScriptedInput = new UiInput { mouse = Scr(to), leftHeld = true }; yield return new WaitForSecondsRealtime(0.1f); }
                    Debug.Log("ui shot: belt line " + Placement.LineInfo + "; hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "stampbox" && val != null)
                {
                    // stampbox=box: the Copy box held over a belt and a tower. stampbox=ghost: let go and
                    // carry the stamp to fresh ground, held for the picture, every piece green or red.
                    Send(new DebugGive { item = "wood", count = 300 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var boxAt = PlacementTool.SnapPoint(fire + new Vector2(-10, -6));
                    var line = new PlaceBelt(); line.points.Add(boxAt + new Vector2(-4, 0)); line.points.Add(boxAt + new Vector2(4, 0));
                    Game.Send(line, r => Debug.Log("ui shot: belt -> ok " + r.ok + " " + r.reason));
                    Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = boxAt + new Vector2(0, 2), rotation = 0 }, r => Debug.Log("ui shot: tower -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1.5f);
                    PickTool("stamp");
                    var boxTo = boxAt + new Vector2(6, 6);
                    ScriptedInput = new UiInput { mouse = Scr(boxAt + new Vector2(-6, -2)), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(boxTo), leftHeld = true }; yield return new WaitForSecondsRealtime(0.5f);
                    if (val == "ghost" || val == "lay")
                    {
                        ScriptedInput = new UiInput { mouse = Scr(boxTo), leftUp = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = Scr(boxAt + new Vector2(0, 12)) }; yield return new WaitForSecondsRealtime(1f);
                    }
                    if (val == "lay")
                    {
                        // A real click lays it, then the mouse moves away so the laid pieces show.
                        int beltsBefore = Game.State.belts.Count, towersBefore = Game.State.buildings.Count;
                        var drop = Scr(boxAt + new Vector2(0, 12));
                        ScriptedInput = new UiInput { mouse = drop, leftDown = true, leftHeld = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = drop, leftUp = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = Scr(boxAt + new Vector2(10, 20)) }; yield return new WaitForSecondsRealtime(1.5f);
                        Debug.Log("ui shot: stamp laid, belts " + beltsBefore + " -> " + Game.State.belts.Count + ", buildings " + towersBefore + " -> " + Game.State.buildings.Count);
                    }
                    Debug.Log("ui shot: stamp " + val + ", hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "wallshort")
                {
                    // A wall line longer than the wood: the green edges are laid, the red skipped.
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    Send(new DebugGive { item = "wood", count = 12 - Game.State.Pile("wood") });
                    yield return new WaitForSecondsRealtime(0.5f);
                    PickTool("palisade");
                    var wa = fire + new Vector2(-8, 8); var wb = fire + new Vector2(8, 8);
                    ScriptedInput = new UiInput { mouse = Scr(wa), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(wa + new Vector2(2, 0)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(wb), leftHeld = true }; yield return new WaitForSecondsRealtime(1.5f);
                    Debug.Log("ui shot: wall short of wood, hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "beltflank")
                {
                    // A belt dragged to end against the side of a running belt: the ghost says it stops there.
                    Send(new DebugGive { item = "wood", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var mid = PlacementTool.SnapPoint(fire + new Vector2(-10, -6));
                    var running = new PlaceBelt(); running.points.Add(mid + new Vector2(-4, 0)); running.points.Add(mid + new Vector2(4, 0));
                    Game.Send(running, r => Debug.Log("ui shot: belt -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1f);
                    PickTool("belt");
                    var top = mid + new Vector2(0, 8); var end = mid + new Vector2(0, 2);
                    ScriptedInput = new UiInput { mouse = Scr(top), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(top + new Vector2(0, -2)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(end), leftHeld = true }; yield return new WaitForSecondsRealtime(1.5f);
                    Debug.Log("ui shot: belt against a belt, hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "gateghost")
                {
                    // gateghost=plain or turned: the gate ghost held off centre: one tile edge, corner to corner.
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var spot = PlacementTool.SnapPoint(fire + new Vector2(6, 6)) + new Vector2(0.4f, 0.8f);
                    PickTool("gate");
                    ScriptedInput = new UiInput { mouse = Scr(spot) }; yield return null;
                    if (val == "turned") { ScriptedInput = new UiInput { mouse = Scr(spot), rotate = true }; yield return null; ScriptedInput = new UiInput { mouse = Scr(spot) }; }
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: gate ghost, hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "forkghost" && val != null)
                {
                    // forkghost=belt, entrance, exit or row: the fork ghost held there for the picture.
                    Send(new DebugGive { item = "wood", count = 1000 }); Send(new DebugGive { item = "iron", count = 1000 }); Send(new DebugGive { item = "stone", count = 1000 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var spot = PlacementTool.SnapPoint(fire + new Vector2(-10, -6));
                    string ghostKind = "belt_junction";
                    if (val == "belt" || val == "row")
                    {
                        var bc = new PlaceBelt(); bc.points.Add(spot + new Vector2(-4, 0)); bc.points.Add(spot + new Vector2(4, 0));
                        Game.Send(bc, r => Debug.Log("ui shot: belt -> ok " + r.ok + " " + r.reason));
                    }
                    else
                    {
                        string kind = val == "entrance" ? "arrow_tower" : "forge";   // a forge gives on its west side, level 2 or more
                        var bAt = PlacementTool.SnapBuilding(fire + new Vector2(9, 5), Catalog.Row(kind)?.size ?? PlacementTool.Tile);
                        // The first spot with its tile and the one west of it empty: equilibrium is crowded.
                        for (int tries = 0; tries < 40; tries++)
                        {
                            var free = Game.State;
                            if (Picked.At(free, bAt, Catalog, false).kind == Picked.Kind.None && Picked.At(free, bAt + new Vector2(-2, 0), Catalog, false).kind == Picked.Kind.None) break;
                            bAt += new Vector2(0, tries % 2 == 0 ? 2 : -2) * (tries + 1);
                        }
                        Game.Send(new PlaceBuilding { kind = kind, pos = bAt, rotation = 0 }, r => Debug.Log("ui shot: building -> ok " + r.ok + " " + r.reason));
                        // Where a player would hover: the tile touching its west side, off centre.
                        spot = bAt + new Vector2(-(Catalog.Row(kind)?.size ?? PlacementTool.Tile) / 2f - 0.9f, 0);
                    }
                    yield return new WaitForSecondsRealtime(1.5f);
                    PickTool(ghostKind);
                    ScriptedInput = new UiInput { mouse = Scr(spot) }; yield return null;
                    if (val == "row")
                    {
                        ScriptedInput = new UiInput { mouse = Scr(spot), leftDown = true, leftHeld = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = Scr(spot + new Vector2(0, 8)), leftHeld = true };
                    }
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: fork ghost at " + spot + ", hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "fork")
                {
                    // A belt fork dropped in the middle of a fresh belt, then taken down by its own id.
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "iron", count = 20 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var f0 = PlacementTool.SnapPoint(Game.State.hearthfire.pos + new Vector2(-10, -6));
                    var bc = new PlaceBelt(); bc.points.Add(f0); bc.points.Add(f0 + new Vector2(8, 0));
                    Game.Send(bc, r => Debug.Log("ui shot: belt for the fork -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(0.8f);
                    var forkAt = PlacementTool.SnapPoint(f0 + new Vector2(4, 0));
                    Game.Send(new PlaceBuilding { kind = "belt_junction", pos = forkAt, rotation = 0 }, r => Debug.Log("ui shot: fork at " + forkAt + " -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(0.8f);
                    var fk = Game.State.buildings.Find(x => x.kind == "belt_junction");
                    var under = Picked.At(Game.State, forkAt, Catalog, false);
                    Debug.Log("ui shot: fork in state " + (fk != null ? fk.id.ToString() : "none") + "; picked under it: " + under.kind + " id " + under.id);
                    if (fk != null) Game.Send(new Remove { id = fk.id }, r => Debug.Log("ui shot: Remove fork " + fk.id + " -> ok " + r.ok + " " + r.reason + " belts now " + Game.State.belts.Count));
                }
                else if (key == "wave" && val != null)
                {
                    // wave=3: every night's waves three times as big, through the same command as the admin slider.
                    Send(new DebugWaveMultiplier { multiplier = float.Parse(val, System.Globalization.CultureInfo.InvariantCulture) });
                    yield return new WaitForSecondsRealtime(0.5f);
                    Debug.Log("ui shot: wave size now " + Game.State.waveMultiplier);
                }
                else if (key == "rate" && val != null)
                {
                    var kr = val.Split(',');
                    Send(new DebugSetSpawnRate { kind = kr[0], perMinute = float.Parse(kr[1], System.Globalization.CultureInfo.InvariantCulture) });
                }
                else if (key == "select") { var b = Game.State.buildings.Find(x => x.kind == val); if (b != null) selection.Select(b.id, false); }
                else if (key == "at" && val != null)
                {
                    var xy = val.Split(',');
                    at = new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            if (!keepHeld && steps.Exists(x => x.StartsWith("tool=") || x.StartsWith("at=")))
                ScriptedInput = new UiInput { mouse = new Vector2(Screen.width * at.x, Screen.height * at.y) };
            float rest = Mathf.Max(0.5f, wait - Mathf.Min(2f, wait / 2f));
            if (steps.Contains("takebelt"))
            {
                // Reproduce "a full belt cannot be taken down": the dismantle tool on a middle piece of
                // the busiest-looking run, with the id sent and the game's exact answers in the log.
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, rest - 3f));
                rest = 3f;
                var bs = Game.State.belts;
                Debug.Log("ui shot: belts in state " + bs.Count);
                if (bs.Count > 0)
                {
                    var piece = bs[bs.Count / 2];
                    var mid = (piece.from + piece.to) / 2f;
                    PickTool("dismantle");
                    var sp = Cam.WorldToScreenPoint(Ghost.Ground(mid));
                    ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
                    yield return null; yield return null;
                    var hit = Picked.At(Game.State, mid, Catalog, false);
                    Debug.Log("ui shot: belt piece id " + piece.id + " from " + piece.from + " to " + piece.to + "; picked under it: " + hit.kind + " id " + hit.id);
                    bool known = Game.TryCheck(new Remove { id = piece.id }, out var chk);
                    Debug.Log("ui shot: check Remove " + piece.id + " -> known " + known + " ok " + chk.ok + " reason " + chk.reason);
                    if (steps.Contains("wholerun"))
                    {
                        int before = bs.Count;
                        Game.Send(new RemoveBeltRun { id = piece.id }, r =>
                        {
                            var refund = new System.Text.StringBuilder();
                            if (r.refund != null) foreach (var kv in r.refund) refund.Append(kv.Value).Append(' ').Append(kv.Key).Append(' ');
                            Debug.Log("ui shot: RemoveBeltRun " + piece.id + " answered ok " + r.ok + " reason " + r.reason + " refund " + refund + "; belts before " + before);
                        });
                    }
                    else
                        Game.Send(new Remove { id = piece.id }, r => Debug.Log("ui shot: Remove " + piece.id + " answered ok " + r.ok + " reason " + r.reason));
                }
            }
            if (steps.Contains("worstwall"))
            {
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, rest - 2f));
                rest = 2f;
                UiWall worst = null;
                foreach (var w in Game.State.walls)
                    if (w.maxHp > 0 && (worst == null || w.hp / w.maxHp < worst.hp / worst.maxHp)) worst = w;
                if (worst != null)
                {
                    selection.Select(worst.id, false);
                    var mid = (worst.from + worst.to) / 2f;
                    var sp = Cam.WorldToScreenPoint(Ghost.Ground(mid));
                    ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
                    Debug.Log("ui shot: worst wall " + worst.id + " " + worst.kind + " hp " + worst.hp + " of " + worst.maxHp);
                    if (steps.Contains("mendworst")) Send(new HeroUnload { targetId = worst.id }, mid);
                }
            }
            yield return new WaitForSecondsRealtime(rest);
            if (steps.Contains("takebelt")) Debug.Log("ui shot: belts in state at the picture " + Game.State.belts.Count);
            if (steps.Contains("findhero")) { FindHero(); yield return new WaitForSecondsRealtime(1.5f); }
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("ui screenshot saved: " + path);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }
    }
}
