using System;
using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The switches for hidden runs and look checks, in one place: page address settings on the web
    // (?speed=3&opening=1), the same as -switch speed=3 -switch opening=1 on the Mac, and the older
    // command line forms. None of them does anything in a plain launch. New switches go here.
    public sealed class LookChecks
    {
        readonly SimRunner runner;
        readonly UiGameBridge ui;
        readonly MonoBehaviour host;   // runs the timed steps

        Opening opening;
        string spawnKind, shotPath;
        bool parade, paraded;
        int spawnCount;
        float shotAt;
        string fireKind; float fireAfter; bool fireSeen;
        readonly List<(string kind, Vector2 pos)> toPlaceLate = new List<(string, Vector2)>();
        readonly List<Vector2> toPlank = new List<Vector2>();
        bool lateDone, plankDone;
        bool spawned, shot, pair, shot2;   // -pair: a second picture 0.3 s after the first, nothing paused
        int tickShot = -1;               // -tickshot <tick>: the picture once the sim reaches that tick (9 Nov, sim's barracks question)
        float pairAfter = 0.3f;
        // Live units by kind from the snapshot, with where each kind stands ("archer 1 at 0.5,6.5; ..."), so a picture
        // where units stand on one spot can still be counted.
        // Every tower's ammo share and whether the world counts it dry (the droop), e.g. "1048580 ammo 0.00 dry".
        static string TowerAmmo()
        {
            var parts = new List<string>();
            foreach (var id in FeelHooks.TowerIds) parts.Add($"{id} ammo {FeelHooks.AmmoFraction(id):F2}{(FeelHooks.IsDry(id) ? " dry" : "")}");
            return parts.Count == 0 ? "none" : string.Join("; ", parts);
        }

        string UnitCounts()
        {
            var u = runner.Cur.Units; var names = runner.Sim.UnitNames;
            var count = new SortedDictionary<string, int>(); var where = new Dictionary<string, Vector2>();
            for (int i = 0; i < u.High; i++)
            {
                if (!u.Alive[i]) continue;
                int k = u.Kind[i]; string nm = names != null && k >= 0 && k < names.Count ? names[k] : "kind" + k;
                count[nm] = count.TryGetValue(nm, out var c) ? c + 1 : 1; where[nm] = new Vector2(u.X[i], u.Y[i]);
            }
            if (count.Count == 0) return "none";
            var parts = new List<string>();
            foreach (var kv in count) parts.Add($"{kv.Key} {kv.Value} at {where[kv.Key].x:F1},{where[kv.Key].y:F1}");
            return string.Join("; ", parts);
        }            // -pairafter <s>: that second picture later, e.g. when a rock lands
        bool feelBoss;   // -feelboss: the spawn is one boss from the rift nearest the hero, the camera on it
        bool sideView, pausedForShot;   // side=1: the -feelboss camera looks at the boss's flank

        string gatherKind, followKind;
        Vector2? pickAt; bool pickLogged;   // pickcheck=x_y: is the ground picked under that map point where it is drawn (plateaus)
        Vector2? spawnAt;          // spawnat=x_y: the -spawn enemies stand there (sim DebugSpawnEnemyAt), not at a rift
        float spawnHp = 1f;        // hp=0.3: with spawnat=, they start at that share of their health
        Vector2? unitAt;
        readonly List<(string kind, int count)> toUnits = new List<(string, int)>();   // unit=archer_2, repeatable
        bool fillHoppers, looksDone, fxLog, heroLog;
        float fxLogAt, heroLogAt;
        readonly List<(string kind, string item)> toFeed = new List<(string, string)>();
        float feedAt = -1f;
        readonly List<(string kind, Vector2 pos, int turn)> toPlace = new List<(string, Vector2, int)>();
        readonly List<(string item, int count)> toStock = new List<(string, int)>();
        readonly List<UiCommand> toLay = new List<UiCommand>();
        int coreLevel;
        bool giveForPlace = true;

        readonly List<PlaceWall> wallsToLay = new List<PlaceWall>();
        float wallAt = 6f;
        // stone=3_20: the building standing there is upgraded to stone at five seconds. Repeatable.
        readonly List<Vector2> toStone = new List<Vector2>();
        bool stoneDone;
        int stoneTries;
        float stoneNext = 5f;
        // herogo=-14_17_3: the hero walks to (-14, 17) at three seconds. Repeatable, each at its own time.
        readonly List<(Vector2 to, float at)> heroGoes = new List<(Vector2, float)>();
        // beltfeed=-3_14_lapis: one lapis put on the belt tile at (-3, 14) every 1.5 s from four seconds in, so a
        // maker's back side gets real belt items with no source in reach. Repeatable (a second kind, a second belt).
        readonly List<(Vector2 at, string item, string last)> beltFeeds = new List<(Vector2, string, string)>();
        float beltFeedTo = -1f;   // beltfeedto=20: no more beltfeed drops once the sim's clock passes 20 s
        float beltFeedNext = 4f;

        public LookChecks(SimRunner runner, UiGameBridge ui, MonoBehaviour host)
        {
            this.runner = runner;
            this.ui = ui;
            this.host = host;
        }

        // The web address's ?a=1&b=2, and on the Mac app the same switches as -switch a=1 -switch b=2.
        public static IEnumerable<(string, string)> Address()
        {
            var url = Application.absoluteURL;
            int q = url.IndexOf('?');
            if (q >= 0)
                foreach (var pair in url.Substring(q + 1).Split('&'))
                {
                    var kv = pair.Split('=');
                    if (kv.Length == 2) yield return (kv[0], kv[1]);
                }
            var cmd = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < cmd.Length; i++)
                if (cmd[i] == "-switch")
                {
                    var kv = cmd[i + 1].Split('=');
                    if (kv.Length == 2) yield return (kv[0], kv[1]);
                }
        }

        // Reads every switch, once, when the game has started.
        public void Read()
        {
            foreach (var (k, v) in Address())
            {
                // speed=3 runs the game three times faster; opening=1 sends a short real opening (lumber
                // camps, belts, a storehouse, two arrow towers, the hero carrying wood to the fire) through
                // the same door the UI uses.
                if (k == "speed" && int.TryParse(v, out var sp)) ui.Send(new SetSpeed { speed = sp }, null);
                if (k == "opening" && v == "1") opening = new Opening(runner);
                if (k == "night" && v == "1") ui.Send(new DebugSetPhase { phase = "Night" }, r => Debug.Log("night: " + (r.ok ? "ok" : r.reason)));
                // phase=dusk (or day, night): the sim's phase forced at once, for a dusk picture of the canyon (11 Nov).
                if (k == "phase" && v.Length > 0) { string ph = char.ToUpperInvariant(v[0]) + v.Substring(1).ToLowerInvariant(); ui.Send(new DebugSetPhase { phase = ph }, r => Debug.Log("phase " + ph + ": " + (r.ok ? "ok" : r.reason))); }
                // season=winter (or autumn, summer...): the season set at start, for snow and leaf pictures (feel, 10 Nov).
                if (k == "season") ui.Send(new DebugSetSeason { season = char.ToUpperInvariant(v[0]) + v.Substring(1) }, r => Debug.Log("season " + v + ": " + (r.ok ? "ok" : r.reason)));
                // splitter=-26_17: give wood and place a junction there (forks are gone), for a look at one.
                if (k == "splitter") { var xy = v.Split('_'); if (xy.Length == 2 && float.TryParse(xy[0], out var sx) && float.TryParse(xy[1], out var sy)) { ui.Send(new DebugGive { item = "wood", count = 50 }, null); ui.Send(new PlaceBuilding { kind = "belt_junction", pos = new Vector2(sx, sy), rotation = 0 }, r => Debug.Log("splitter: " + (r.ok ? "ok" : r.reason))); } }
                // wall=palisade_-11_8_-5_8: a wall from (-11, 8) to (-5, 8) six seconds in, for a look at a gate.
                if (k == "wallat" && float.TryParse(v, out var wat)) wallAt = wat;
                // Repeatable: every wall= line is laid at wallat.
                if (k == "wall") { var w = v.Split('_'); if (w.Length == 5 && float.TryParse(w[1], out var x1) && float.TryParse(w[2], out var y1) && float.TryParse(w[3], out var x2) && float.TryParse(w[4], out var y2)) wallsToLay.Add(new PlaceWall { kind = w[0], from = new Vector2(x1, y1), to = new Vector2(x2, y2) }); }
                // placelate=lumber_camp_4_10: placed at 4 s, a second after belt= lays its belts and after stock= arrives
                // (a building on a belt is refused: belt_in_the_way). plank=3_16: the wall piece nearest that spot gets a plank wall laid over it, 2 s after
                // wall= (BuildingUpgraded.plank). Both play the screen's place sound, as a real placement does.
                if (k == "placelate") { int l1 = v.LastIndexOf('_'), l2 = l1 > 0 ? v.LastIndexOf('_', l1 - 1) : -1; if (l2 > 0 && float.TryParse(v.Substring(l2 + 1, l1 - l2 - 1), out var lx) && float.TryParse(v.Substring(l1 + 1), out var ly)) toPlaceLate.Add((v.Substring(0, l2), new Vector2(lx, ly))); }
                if (k == "plank") { var pk = v.Split('_'); if (pk.Length == 2 && float.TryParse(pk[0], out var px2) && float.TryParse(pk[1], out var py2)) toPlank.Add(new Vector2(px2, py2)); }
                if (k == "stone") { var sp2 = v.Split('_'); if (sp2.Length == 2 && float.TryParse(sp2[0], out var sx2) && float.TryParse(sp2[1], out var sy2)) toStone.Add(new Vector2(sx2, sy2)); }
                if (k == "beltfeedto" && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var bft)) beltFeedTo = bft;
                if (k == "beltfeed") { var bf = v.Split(new[] { '_' }, 3); if (bf.Length == 3 && float.TryParse(bf[0], out var fx2) && float.TryParse(bf[1], out var fy2)) beltFeeds.Add((new Vector2(fx2, fy2), bf[2], null)); }
                if (k == "herogo") { var hg = v.Split('_'); if (hg.Length == 3 && float.TryParse(hg[0], out var hx) && float.TryParse(hg[1], out var hy) && float.TryParse(hg[2], out var ht)) heroGoes.Add((new Vector2(hx, hy), ht)); }
                // lightshow=1: a picture-only override, the lit buildings take green, amber, red in turn
                // (the banner's look, not the sim's judgement). Test runs only.
                if (k == "lightshow" && v == "1") BuildingLights.Cycle = true;
                // Look checks: gather=1 sends the hero to the nearest node of woods (or gather=stone);
                // unit=knight_4 drops units beside the fire; place=flame_tower_8_-6 gives what it costs and
                // places it; fill=1 fills every tower; reveal=1 lifts the fog. All at three seconds.
                if (k == "gather") gatherKind = v == "1" ? System.Array.Find(LookTable.KindsOf("nodes"), n => LookTable.NodeIs(n, "trees")) : v;
                if (k == "unit") { var u = v.Split('_'); if (u.Length == 2 && int.TryParse(u[1], out var uc)) toUnits.Add((u[0], uc)); }
                // unitat=-1_12: the unit= units stand there instead of beside the fire (a boss's path, say).
                if (k == "unitat") { var ua = v.Split('_'); if (ua.Length == 2 && float.TryParse(ua[0], out var ux) && float.TryParse(ua[1], out var uy)) unitAt = new Vector2(ux, uy); }
                // spawnat=40_-60 with -spawn kind n: they stand on open ground there, any phase; hp=0.3 starts them hurt.
                if (k == "spawnat") { var sa = v.Split('_'); if (sa.Length == 2 && float.TryParse(sa[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sx) && float.TryParse(sa[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sy)) spawnAt = new Vector2(sx, sy); }
                // pickcheck=-60_-100: once at 4 s, the drawn spot of that map point is turned back into a map point through the
                // screen, by the height-aware pick and by the old flat plane, and both errors are logged (11 Nov, high ground).
                if (k == "pickcheck") { var pc = v.Split('_'); if (pc.Length == 2 && float.TryParse(pc[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pcx) && float.TryParse(pc[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pcy)) pickAt = new Vector2(pcx, pcy); }
                if (k == "hp" && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var shp)) spawnHp = Mathf.Clamp(shp, 0.01f, 1f);
                if (k == "place") { int c1 = v.LastIndexOf('_'), c2 = v.LastIndexOf('_', c1 - 1); if (c2 > 0 && float.TryParse(v.Substring(c2 + 1, c1 - c2 - 1), out var px) && float.TryParse(v.Substring(c1 + 1), out var py)) toPlace.Add((v.Substring(0, c2), new Vector2(px, py), 0)); }
                // placeturn=sawmill_4_-6_2: as place=, turned r quarter turns (0 to 3), to picture a maker at each turn.
                if (k == "placeturn")
                {
                    int c0 = v.LastIndexOf('_'), c1 = c0 > 0 ? v.LastIndexOf('_', c0 - 1) : -1, c2 = c1 > 0 ? v.LastIndexOf('_', c1 - 1) : -1;
                    if (c2 > 0 && float.TryParse(v.Substring(c2 + 1, c1 - c2 - 1), out var tx) && float.TryParse(v.Substring(c1 + 1, c0 - c1 - 1), out var ty) && int.TryParse(v.Substring(c0 + 1), out var tr))
                        toPlace.Add((v.Substring(0, c2), new Vector2(tx, ty), ((tr % 4) + 4) % 4 * 90));   // the sim's rotation is in degrees
                }
                if (k == "fill" && v == "1") fillHoppers = true;
                // give=0: place= spends the real pile instead of being given 200 of everything.
                if (k == "give" && v == "0") giveForPlace = false;
                // stock=stone_arrow_25: that many of that item into the pile at three seconds. Repeatable;
                // split at the last underscore, since item names hold underscores.
                if (k == "stock") { int cut = v.LastIndexOf('_'); if (cut > 0 && int.TryParse(v.Substring(cut + 1), out var sc)) toStock.Add((v.Substring(0, cut), sc)); }
                // core=2: the core at that level, before place= runs, so higher buildings can be placed.
                if (k == "core" && int.TryParse(v, out var cl)) coreLevel = cl;
                // press=menu+Leave: from four seconds in, press these UI buttons by name, one a second, for a look.
                if (k == "press") host.StartCoroutine(Press(v.Split('+')));
                // belt=-3_7_-3_1_-1_1: a belt through those points, laid after the place= buildings. Repeatable.
                // beltwater=-5.5_-4.5_-9.5_-4.5: the same, as the water belt on piles (from the shore out over the water).
                if (k == "belt" || k == "beltwater")
                {
                    var bp = v.Split('_');
                    var line = new PlaceBelt { kind = k == "beltwater" ? "belt_water" : null };
                    for (int i = 0; i + 1 < bp.Length; i += 2) if (float.TryParse(bp[i], out var bx) && float.TryParse(bp[i + 1], out var by)) line.points.Add(new Vector2(bx, by));
                    toLay.Add(line);
                }
                // fork=7_11: a junction there (forks are gone), in turn with the belt= switches, so it can sit on a belt laid before it.
                if (k == "fork") { var fp = v.Split('_'); if (fp.Length == 2 && float.TryParse(fp[0], out var fx) && float.TryParse(fp[1], out var fy)) toLay.Add(new PlaceBuilding { kind = "belt_junction", pos = new Vector2(fx, fy), rotation = 0 }); }
                // yaw=45: a look check's camera turn.
                if (k == "yaw" && float.TryParse(v, out var yw)) WorldGame.LookYaw = yw;
                if (k == "follow") followKind = v;
                // side=1: with -feelboss, the camera turns to look at the boss from its side.
                if (k == "side" && v == "1") sideView = true;
                // camera=x_y_distance: a look check's camera, close in on a spot.
                if (k == "camera") { CameraRig.NoInput = true; var c3 = v.Split('_'); if (c3.Length == 3 && float.TryParse(c3[0], out var cx) && float.TryParse(c3[1], out var cy) && float.TryParse(c3[2], out var cd)) { WorldGame.LookAt = new Vector2(cx, cy); WorldGame.LookDistance = cd; } }
                // fxlog=1: once a second, how many enemies burn, are slowed, frozen, stunned.
                if (k == "fxlog" && v == "1") fxLog = true;
                if (k == "noseen" && v == "1") CrowdRenderer.NoSeen = true;
                if (k == "parade" && v == "1") parade = true;
                // buildradius=60: the build circle that wide (tiles), so a fence or tower can stand anywhere in a picture (12 Nov).
                if (k == "buildradius" && int.TryParse(v, out var brt)) ui.Send(new DebugBuildRadius { tiles = brt }, r => Debug.Log($"build radius {brt}: " + (r.ok ? "ok" : r.reason)));
                if (k == "plainbody" && v == "1") CrowdRenderer.PlainBodies = true;
                if (k == "perflog" && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pl)) perfFrom = pl;
                if (k == "clickenemy" && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ce)) clickEnemyAt = ce;
                // herolog=1: once a second, where the hero stands (the click check reads it).
                if (k == "herolog" && v == "1") heroLog = true;
                // feed=catapult.fire_pot: that tower kind loaded with that ammo (after the fill).
                if (k == "feed") { int cut = v.IndexOf('.'); if (cut < 0) cut = v.LastIndexOf('_'); if (cut > 0) toFeed.Add((v.Substring(0, cut), v.Substring(cut + 1))); }
                if (k == "reveal" && v == "1") ui.Send(new DebugRevealAll { on = true }, null);
                if (k == "spawn") { var kc = v.Split('_'); if (kc.Length == 2 && int.TryParse(kc[1], out var c)) { spawnKind = kc[0]; spawnCount = c; } }
            }
            // The same switches when the Mac app is started from the command line, for checks:
            //   -opening   -speed 3   -spawn runner 12   -night   -worldshot /path/file.png 20
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i], n1 = i + 1 < args.Length ? args[i + 1] : null, n2 = i + 2 < args.Length ? args[i + 2] : null;
                if (a == "-opening") opening = new Opening(runner);
                if (a == "-speed" && int.TryParse(n1, out var sp)) ui.Send(new SetSpeed { speed = sp }, null);
                // -corestage 5: draw the core at that level, for a look at its stages. core= really sets it.
                if (a == "-corestage" && int.TryParse(n1, out var stage)) WorldGame.CoreStage = stage;
                if (a == "-night") ui.Send(new DebugSetPhase { phase = "Night" }, r => Debug.Log("night: " + (r.ok ? "ok" : r.reason)));
                if (a == "-spawn" && int.TryParse(n2, out var count)) { spawnKind = n1; spawnCount = count; }
                // -feelboss bone_hound: one boss at once from the rift nearest the hero, the camera there,
                // so feel can take its shot without waiting for night 3.
                if (a == "-feelboss" && n1 != null) { spawnKind = n1; spawnCount = 1; feelBoss = true; }
                if (a == "-worldshot") { shotPath = n1; shotAt = float.TryParse(n2, out var t) ? t : 15f; }
                // -pair: with -worldshot, a second picture 0.3 s later (<name>-b.png), to see what moves between them.
                if (a == "-pair") pair = true;
                if (a == "-pairafter" && n1 != null && float.TryParse(n1, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pa)) { pair = true; pairAfter = pa; }
                // -noshotlight: the shots light nothing, so a picture shows a tower's own fire (the flame breath) alone.
                if (a == "-noshotlight") ProjectileRenderer.LightsOff = true;
                if (a == "-tickshot" && int.TryParse(n1, out var tk)) { tickShot = tk; if (shotAt < 99999f) shotAt = 99999f; }
                // -shotonfire flame 20: the picture waits for the first shot of that projectile kind after 20 s and is
                // taken 0.1 s after it (with -pair, the second 0.3 s later), so a tower is caught firing. Map towers that
                // shoot something else do not set it off.
                if (a == "-shotonfire" && n1 != null && float.TryParse(n2, out var after)) { fireKind = n1; fireAfter = after; }
            }
            if (fireKind != null && shotPath != null)
            {
                shotAt = float.MaxValue;   // set by the shot
                FeelHooks.TowerFired += (id, projectile, left, target, at) =>
                {
                    if (fireSeen || projectile != fireKind || Time.time < fireAfter) return;
                    fireSeen = true;
                    shotAt = Time.time + 0.1f;
                    Debug.Log($"shot on fire: {projectile} from {id} at {Time.time:F2}, picture at {shotAt:F2}");
                };
            }
        }

        IEnumerator Press(string[] names)
        {
            yield return new WaitForSeconds(4f);
            foreach (var name in names)
            {
                bool pressed = false;
                foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                    if (b.gameObject.name == name) { b.onClick.Invoke(); pressed = true; break; }
                Debug.Log($"press {name}: {(pressed ? "ok" : "no such button")}");
                yield return new WaitForSeconds(1f);
            }
        }

        // What place=, belt=, fill=, unit= and gather= asked for, once, at three seconds.
        void AtThreeSeconds()
        {
            if (looksDone || Time.time < 3f) return;
            looksDone = true;
            var st = ui.State;
            if (coreLevel > 0) ui.Send(new DebugSetCoreLevel { level = coreLevel }, r => Debug.Log($"core level {coreLevel}: " + (r.ok ? "ok" : r.reason)));
            if (toPlace.Count > 0 && giveForPlace) foreach (var item in new[] { "wood", "stone", "iron", "copper", "lapis", "silver", "crystal", "frost_crystal", "plank", "block" }) ui.Send(new DebugGive { item = item, count = 200 }, null);
            foreach (var (kind, pos, turn) in toPlace) ui.Send(new PlaceBuilding { kind = kind, pos = pos, rotation = turn }, r => Debug.Log($"place {kind} turn {turn}: " + (r.ok ? "ok" : r.reason)));
            foreach (var (item, count) in toStock) ui.Send(new DebugGive { item = item, count = count }, r => Debug.Log($"stock {item} {count}: " + (r.ok ? "ok" : r.reason)));
            foreach (var line in toLay) ui.Send(line, r => Debug.Log($"lay {line.GetType().Name}: {(r.ok ? "ok" : r.reason)}, {r.bridges?.Count ?? 0} bridges"));
            if (fillHoppers) ui.Send(new DebugFillHoppers(), r => Debug.Log("fill: " + (r.ok ? "ok" : r.reason)));
            if (toFeed.Count > 0 || fillHoppers) feedAt = Time.time + 1f;
            // Each unit= kind side by side, 1.5 m apart along x from unitat (or beside the fire), so kinds can be told apart.
            for (int ui2 = 0; ui2 < toUnits.Count; ui2++)
            {
                var (uk, un) = toUnits[ui2];
                var upos = (unitAt ?? st.hearthfire.pos + new Vector2(3f, -3f)) + new Vector2(1.5f * ui2, 0f);
                ui.Send(new DebugSpawnUnit { kind = uk, pos = upos, count = un }, r => Debug.Log($"unit {uk} x{un}: " + (r.ok ? "ok" : r.reason)));
            }
            if (gatherKind != null)
            {
                UiNode best = null; float bd = float.MaxValue;
                foreach (var n in st.nodes) { if (n.kind != gatherKind) continue; float d = (n.pos - st.hero.pos).sqrMagnitude; if (d < bd) { bd = d; best = n; } }
                if (best != null) ui.Send(new HeroGather { nodeId = best.id }, r => Debug.Log($"gather {best.kind} at ({best.pos.x:F0}, {best.pos.y:F0}): " + (r.ok ? "ok" : r.reason)));
                else Debug.Log("gather: no " + gatherKind + " node");
            }
        }

        // clickenemy=<seconds> (11 Nov night): at that time, a click on the chest of the biggest enemy in view, where it is
        // drawn; logs what the pick returned against what was aimed at, then tells the hero to attack it (the target mark).
        float clickEnemyAt = -1f;
        void ClickEnemy()
        {
            var cam = Camera.main;
            var en = runner.Cur.Enemies;
            int aim = -1; Bounds aimBox = default; float biggest = 0f;
            for (int i = 0; i < en.High; i++)
            {
                if (!en.Alive[i]) continue;
                var b = BodyPicks.EnemyBox(i);
                if (!b.HasValue || b.Value.size.y <= biggest) continue;
                var onScreen = cam != null ? cam.WorldToScreenPoint(b.Value.center) : Vector3.zero;   // only one the player can see
                if (onScreen.z <= 0f || onScreen.x < 0f || onScreen.y < 0f || onScreen.x > Screen.width || onScreen.y > Screen.height) continue;
                biggest = b.Value.size.y; aim = i; aimBox = b.Value;
            }
            if (aim < 0 || cam == null) { Debug.Log("clickenemy: no enemy drawn"); return; }
            var chest = aimBox.center + Vector3.up * aimBox.extents.y * 0.3f;
            var sp = cam.WorldToScreenPoint(chest);
            int want = SimIds.Enemy(aim, en.Generation[aim]);
            bool hit = ui.TryPickEnemy(new Vector2(sp.x, sp.y), out int got);
            Debug.Log($"clickenemy: aimed at slot {aim} (box {aimBox.size.y:F1} m tall, its feet at {aimBox.min.y:F1} m) on screen ({sp.x:F0}, {sp.y:F0}): picked {(hit ? (got == want ? "it" : "another enemy " + got) : "nothing")}; hero over? {ui.IsOverHero(new Vector2(sp.x, sp.y))}");
            if (!hit) return;
            var cmd = new AttackTarget { enemyId = got };
            cmd.ids.Add(ui.State.hero.id);
            ui.Send(cmd, r => Debug.Log("clickenemy: hero attack order " + (r.ok ? "ok" : r.reason)));
        }

        // perflog=<seconds> (12 Nov, the skinned crowd cost): from that time, 10 s of frame times, then one line with the average,
        // the 95th percentile, the worst, draw calls and batches (Unity's counters, 0 when this player does not keep them) and how many
        // enemies live and how many skinned bodies are in the scene.
        float perfFrom = -1f;
        readonly List<float> perfFrames = new List<float>();
        Unity.Profiling.ProfilerRecorder drawCalls, batchesCount;
        long drawSum, batchSum;
        void PerfStep()
        {
            if (perfFrom < 0f || Time.time < perfFrom) return;
            if (!drawCalls.Valid) { drawCalls = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"); batchesCount = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count"); }
            perfFrames.Add(Time.unscaledDeltaTime * 1000f);
            drawSum += drawCalls.LastValue; batchSum += batchesCount.LastValue;
            if (Time.time < perfFrom + 10f) return;
            perfFrom = -1f;
            var sorted = new List<float>(perfFrames); sorted.Sort();
            float avg = 0f; foreach (var f in sorted) avg += f; avg /= Mathf.Max(1, sorted.Count);
            float p95 = sorted.Count > 0 ? sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.95f))] : 0f;
            float worst = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;
            int n = Mathf.Max(1, perfFrames.Count), alive = 0;
            var en = runner.Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i]) alive++;
            int skinned = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Length;
            Debug.Log($"perf: {perfFrames.Count} frames, average {avg:F2} ms ({1000f / Mathf.Max(0.01f, avg):F0} fps), 95th {p95:F2} ms, worst {worst:F2} ms, draw calls {drawSum / n}, batches {batchSum / n}, enemies alive {alive}, skinned bodies {skinned}");
            drawCalls.Dispose(); batchesCount.Dispose();
        }

        // Every frame.
        public void Step()
        {
            AtThreeSeconds();
            PerfStep();
            if (clickEnemyAt >= 0f && Time.time >= clickEnemyAt) { clickEnemyAt = -1f; ClickEnemy(); }
            if (fxLog && Time.time > fxLogAt)
            {
                fxLogAt = Time.time + 1f;
                var en = runner.Cur.Enemies; int burn = 0, slow = 0, frozen = 0, stun = 0, alive = 0; string frozenAt = "";
                for (int i = 0; i < en.High; i++) { if (!en.Alive[i]) continue; alive++; byte f = en.Effects[i]; if ((f & 1) != 0) burn++; if ((f & 2) != 0) slow++; if ((f & 4) != 0) { frozen++; if (frozen == 1) frozenAt = $" first frozen at ({en.X[i]:F0}, {en.Y[i]:F0})"; } if ((f & 8) != 0) stun++; }
                Debug.Log($"fx: {alive} enemies, burning {burn}, slowed {slow}, frozen {frozen}, stunned {stun}{frozenAt}");
            }
            if (heroLog && Time.time > heroLogAt)
            {
                heroLogAt = Time.time + 1f;
                Debug.Log($"hero: {runner.Cur.HeroX:F1} {runner.Cur.HeroY:F1}");
            }
            // Feeding waits a second so the placed towers exist; it runs on the sim's own thread.
            // Fill and feed again every 5 s, so the towers never run dry during a look check.
            if (feedAt > 0f && Time.time > feedAt)
            {
                feedAt = Time.time + 5f;
                if (fillHoppers) ui.Send(new DebugFillHoppers(), null);
                foreach (var (kind, item) in toFeed)
                {
                    var (fk, fi) = (kind, item);
                    runner.Ask(() => runner.Sim is RealSim real ? real.DebugFeed(fk, fi) : "no sim", r => Debug.Log($"feed {fk} {fi}: {r}"));
                }
            }
            // Tried at 5 s, then every 2 s up to six times, so a building still going up gets it once it stands.
            if (toStone.Count > 0 && stoneTries < 6 && Time.time > stoneNext)
            {
                stoneTries++; stoneNext = Time.time + 2f;
                if (!stoneDone) { stoneDone = true; ui.Send(new DebugGive { item = "stone", count = 300 }, null); ui.Send(new DebugGive { item = "block", count = 300 }, null); }   // most upgrades cost cut stone
                foreach (var at in toStone.ToArray())
                {
                    UiBuilding best = null; float bd = 4f;
                    foreach (var b in ui.State.buildings) { float d = (b.pos - at).sqrMagnitude; if (d < bd) { bd = d; best = b; } }
                    if (best == null) { Debug.Log($"stone at ({at.x:F0}, {at.y:F0}): no building yet"); continue; }
                    var target = best; var spot = at;
                    ui.Send(new UpgradeBuilding { id = target.id }, r =>
                    {
                        Debug.Log($"stone {target.kind} at ({spot.x:F0}, {spot.y:F0}): " + (r.ok ? "ok" : r.reason));
                        if (r.ok || r.reason == "already_stone") toStone.Remove(spot);
                    });
                }
            }
            if (beltFeedTo >= 0f && beltFeeds.Count > 0 && runner.Cur != null && runner.Cur.Tick * RenderSnapshot.TickSeconds >= beltFeedTo)
            {
                Debug.Log($"beltfeed stopped at sim tick {runner.Cur.Tick} ({runner.Cur.Tick * RenderSnapshot.TickSeconds:F1} s)");
                beltFeeds.Clear();
            }
            if (beltFeeds.Count > 0 && Time.time > beltFeedNext)
            {
                beltFeedNext = Time.time + 1.5f;
                for (int f = 0; f < beltFeeds.Count; f++)
                {
                    int n = f; var (at, item, _) = beltFeeds[f];
                    // Logged when the answer changes (dropped, then full when the maker backs up), not every drop.
                    runner.Ask(() => runner.Sim is RealSim real ? real.DebugBeltDrop(at.x, at.y, item) : "no sim", r =>
                    {
                        var said = r as string;
                        if (said != beltFeeds[n].last) { Debug.Log($"beltfeed {item} at ({at.x:F0}, {at.y:F0}): {said}"); beltFeeds[n] = (at, item, said); }
                    });
                }
            }
            for (int h = heroGoes.Count - 1; h >= 0; h--)
                if (Time.time > heroGoes[h].at)
                {
                    var to = heroGoes[h].to; heroGoes.RemoveAt(h);
                    ui.Send(new HeroMove { pos = to }, r => Debug.Log($"hero to ({to.x:F0}, {to.y:F0}): " + (r.ok ? "ok" : r.reason)));
                }
            if (wallsToLay.Count > 0 && Time.time > wallAt)
            {
                ui.Send(new DebugGive { item = "wood", count = 100 * wallsToLay.Count }, null);
                ui.Send(new DebugGive { item = "stone", count = 100 * wallsToLay.Count }, null);
                ui.Send(new DebugGive { item = "plank", count = 100 * wallsToLay.Count }, null);
                ui.Send(new DebugGive { item = "block", count = 100 * wallsToLay.Count }, null);
            }
            foreach (var w in wallsToLay)
            {
                if (Time.time <= wallAt) break;
                if (ui.TryCheck(w, out var check) && check.plan != null)
                    foreach (var piece in check.plan) Debug.Log($"wall plan: ({piece.from.x:F0}, {piece.from.y:F0}) to ({piece.to.x:F0}, {piece.to.y:F0}) {(piece.gate ? "gate " : "")}{piece.status} {piece.reason}");
                var kind = w.kind;
                ui.Send(w, r => Debug.Log($"wall {kind}: {(r.ok ? "ok" : r.reason)}, {r.plan?.Count ?? 0} pieces, gates {r.plan?.FindAll(x => x.gate).Count ?? 0}"));
            }
            if (Time.time > wallAt) wallsToLay.Clear();
            if (pickAt.HasValue && !pickLogged && Time.time > 4f && Camera.main != null)
            {
                pickLogged = true;
                var cam = Camera.main;
                var want = pickAt.Value;
                var screen = cam.WorldToScreenPoint(WorldKit.ToWorld(want.x, want.y));
                var ray = cam.ScreenPointToRay(screen);
                var picked = WorldKit.PickGround(ray);
                string flat = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float fd) ? $"({ray.GetPoint(fd).x:F2}, {ray.GetPoint(fd).z:F2}) off {Vector2.Distance(new Vector2(ray.GetPoint(fd).x, ray.GetPoint(fd).z), want):F2} m" : "none";
                Debug.Log($"pickcheck: ({want.x:F2}, {want.y:F2}) ground {Ground.At(want.x, want.y):F2} m high, screen ({screen.x:F0}, {screen.y:F0}); picked {(picked.HasValue ? $"({picked.Value.x:F2}, {picked.Value.y:F2}) off {Vector2.Distance(picked.Value, want):F2} m" : "none")}; flat plane {flat}");
            }
            // parade=1 (12 Nov, the seed of the parade check): at 3 s one of every enemy kind, half hurt so its bar shows, in rows of
            // eight 6 m apart from spawnat (or 14 m in front of the fire), so every look (baked, skinned, boss) draws at least once.
            if (parade && !paraded && Time.time > 3f && runner.Sim != null && runner.Cur != null)
            {
                paraded = true;
                var names = runner.Sim.EnemyNames;
                var from = spawnAt ?? new Vector2(runner.Cur.HearthX - 21f, runner.Cur.HearthY + 14f);
                for (int i = 0; i < names.Count; i++)
                {
                    string kind = names[i]; float px = from.x + (i % 8) * 6f, py = from.y + (i / 8) * 6f;
                    runner.Ask(() => runner.Sim is RealSim real ? real.DebugSpawnAt(kind, px, py, 1, 0.5f) : "no sim",
                        r => Debug.Log($"parade {kind} at ({px:F0}, {py:F0}): {r}"));
                }
            }
            if (spawnKind != null && !spawned && Time.time > 3f && spawnAt.HasValue)
            {
                spawned = true;
                string sk = spawnKind; int sn = spawnCount; float shp = spawnHp; var sp = spawnAt.Value;
                runner.Ask(() => runner.Sim is RealSim real ? real.DebugSpawnAt(sk, sp.x, sp.y, sn, shp) : "no sim",
                    r => Debug.Log($"spawn {sk} x{sn} at ({sp.x:F0}, {sp.y:F0}) hp {shp:F2}: {r}"));
            }
            if (spawnKind != null && !spawned && Time.time > 3f)
            {
                spawned = true;
                int rift = -1;
                if (feelBoss && runner.Sim != null)
                {
                    float best = float.MaxValue;
                    var hero = new Vector2(runner.Cur.HeroX, runner.Cur.HeroY);
                    int index = 0;
                    foreach (var (_, rx, ry) in runner.Sim.Map.Rifts)
                    {
                        float d = (new Vector2(rx, ry) - hero).sqrMagnitude;
                        if (d < best) { best = d; rift = index; WorldGame.LookAt = new Vector2(rx, ry); WorldGame.LookDistance = 30f; }
                        index++;
                    }
                }
                ui.Send(new DebugSpawnEnemy { kind = spawnKind, riftIndex = rift, count = spawnCount }, r => Debug.Log($"spawn {spawnKind} x{spawnCount} at rift {rift}: " + (r.ok ? "ok" : r.reason)));
            }
            // follow=runner: the camera stays on the live enemy of that kind nearest the camera's spot (10 Nov, so a
            // picture keeps its subject); it keeps the camera= distance, else 14 m.
            // follow=hero: the camera stays on the hero (11 Nov, for the bow picture).
            // 12 Nov (design: framing kept costing passes): a scripted picture follows its subject by default, the spawned kind
            // or else the hero; follow=none keeps the camera= spot fixed (the speed measures, a wide map view).
            if (followKind == null && shotPath != null && !feelBoss) followKind = spawnKind ?? "hero";
            if (followKind == "hero" && runner.Cur != null)
            {
                WorldGame.LookAt = new Vector2(runner.Cur.HeroX, runner.Cur.HeroY);
                if (WorldGame.LookDistance <= 0f) WorldGame.LookDistance = 10f;
                CameraRig.NoInput = true;
            }
            else if (followKind != null && runner.Sim != null && runner.Cur != null)
            {
                var e = runner.Cur.Enemies;
                var names = runner.Sim.EnemyNames;
                var from = WorldGame.LookAt ?? new Vector2(runner.Cur.HeroX, runner.Cur.HeroY);
                int best = -1; float bd = float.MaxValue;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.Alive[s] || e.Kind[s] >= names.Count || names[e.Kind[s]] != followKind) continue;
                    float d = (new Vector2(e.X[s], e.Y[s]) - from).sqrMagnitude;
                    if (d < bd) { bd = d; best = s; }
                }
                if (best >= 0)
                {
                    WorldGame.LookAt = new Vector2(e.X[best], e.Y[best]);
                    if (WorldGame.LookDistance <= 0f) WorldGame.LookDistance = 14f;
                    CameraRig.NoInput = true;
                }
            }
            // -feelboss: the camera follows the boss once it is out, so it stays in every picture.
            if (feelBoss && spawned && runner.Sim != null && runner.Cur != null)
            {
                var e = runner.Cur.Enemies;
                var names = runner.Sim.EnemyNames;
                for (int s = 0; s < e.High; s++)
                    if (e.Alive[s] && e.Kind[s] < names.Count && names[e.Kind[s]] == spawnKind)
                    {
                        WorldGame.LookAt = new Vector2(e.X[s], e.Y[s]);
                        WorldGame.LookDistance = BossLook.WantDistance > 0f ? BossLook.WantDistance : 18f;
                        if (sideView) WorldGame.LookYaw = WorldKit.Facing(e.Facing[s]).eulerAngles.y + 90f;
                        break;
                    }
                // A second before the picture the game stops, so no new hit flashes the boss white in it.
                if (shotPath != null && !pair && !pausedForShot && Time.time > shotAt - 1f)
                {
                    pausedForShot = true;
                    ui.Send(new SetSpeed { speed = 0 }, null);
                    Debug.Log("paused for the shot");
                }
            }
            if (!lateDone && toPlaceLate.Count > 0 && Time.time > 4f)
            {
                lateDone = true;
                foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) ui.Send(new DebugGive { item = item, count = 200 }, null);
                foreach (var (kind, pos) in toPlaceLate)
                {
                    var (k2, at2) = (kind, pos);
                    ui.Send(new PlaceBuilding { kind = k2, pos = at2 }, r => { Debug.Log($"place late {k2}: " + (r.ok ? "ok" : r.reason) + $", {r.replaced} belt pieces under it"); if (r.ok) WorldGame.Sounds?.PlayUi("place", at2); });
                }
            }
            if (!plankDone && toPlank.Count > 0 && Time.time > wallAt + 2f)
            {
                plankDone = true;
                ui.Send(new DebugGive { item = "plank", count = 200 }, null);
                foreach (var spot in toPlank)
                {
                    UiWall best = null; float bd = 2.25f;
                    foreach (var w in ui.State.walls) { float d = ((w.from + w.to) * 0.5f - spot).sqrMagnitude; if (d < bd) { bd = d; best = w; } }
                    if (best == null) { Debug.Log($"plank at ({spot.x:F0}, {spot.y:F0}): no wall piece there"); continue; }
                    var mid = (best.from + best.to) * 0.5f;
                    ui.Send(new PlaceWall { kind = "plank", from = best.from, to = best.to }, r => { Debug.Log($"plank at ({mid.x:F0}, {mid.y:F0}): " + (r.ok ? "ok" : r.reason) + $", {r.upgraded} upgraded"); if (r.ok) WorldGame.Sounds?.PlayUi("place", mid); });
                }
            }
            // -shotonfire with no such shot 40 s after it began waiting: the picture anyway, and the log says so.
            if (fireKind != null && !fireSeen && Time.time > fireAfter + 40f) { fireSeen = true; shotAt = Time.time; Debug.Log("shot on fire: no " + fireKind + " shot came, picture taken anyway"); }
            if (tickShot >= 0 && !shot && runner.Cur != null && runner.Cur.Tick >= tickShot)
            {
                shotAt = Time.time;
                Debug.Log($"tick shot: sim tick {runner.Cur.Tick}, day {runner.Cur.Day}, phase {runner.Cur.Phase}, {runner.Cur.SecondsLeftInPhase:F1} s left in it, app clock {Time.time:F1} s since start");
                tickShot = -1;
            }
            if (shotPath != null && !shot && Time.time > shotAt)
            {
                shot = true;
                CheckSubject();
                ScreenCapture.CaptureScreenshot(shotPath);
                Debug.Log("worldshot saved: " + shotPath);
                if (runner.Cur != null && runner.Sim != null) Debug.Log($"worldshot units at tick {runner.Cur.Tick}: " + UnitCounts());
                Debug.Log("worldshot towers: " + TowerAmmo());
                if (!pair) host.StartCoroutine(QuitSoon());
            }
            if (pair && shot && !shot2 && Time.time > shotAt + pairAfter)
            {
                shot2 = true;
                CheckSubject();
                string second = shotPath.EndsWith(".png") ? shotPath.Substring(0, shotPath.Length - 4) + "-b.png" : shotPath + "-b.png";
                ScreenCapture.CaptureScreenshot(second);
                Debug.Log("worldshot saved: " + second);
                host.StartCoroutine(QuitSoon());
            }
        }

        // Before each picture (12 Nov): is the subject (the follow kind, the spawned kind or the hero) on screen? One line either
        // way, with its body box size; "subject off screen" fails the pass (unity/tools/feel_run.sh counts it).
        void CheckSubject()
        {
            var cam = Camera.main;
            if (cam == null || runner.Cur == null || runner.Sim == null) return;
            string subject = followKind == "none" ? (spawnKind ?? "hero") : followKind ?? spawnKind ?? "hero";
            Vector3 at; Bounds? box = null;
            if (subject == "hero") { at = WorldKit.ToWorld(runner.Cur.HeroX, runner.Cur.HeroY, 1f); box = BodyPicks.Hero?.Invoke(); }
            else
            {
                var e = runner.Cur.Enemies; var names = runner.Sim.EnemyNames;
                var mid = new Vector2(cam.transform.position.x, cam.transform.position.z);
                int best = -1; float bd = float.MaxValue;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.Alive[s] || e.Kind[s] >= names.Count || names[e.Kind[s]] != subject) continue;
                    float d = (new Vector2(e.X[s], e.Y[s]) - mid).sqrMagnitude;
                    if (d < bd) { bd = d; best = s; }
                }
                if (best < 0) { Debug.LogError($"worldshot: subject {subject} off screen (none alive)"); return; }
                at = WorldKit.ToWorld(e.X[best], e.Y[best], 1f);
                box = BodyPicks.EnemyBox(best);
            }
            if (box.HasValue) at = box.Value.center;
            var v = cam.WorldToViewportPoint(at);
            bool on = v.z > 0f && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f;
            string size = box.HasValue ? $", body box {box.Value.size.x:F1} x {box.Value.size.y:F1} x {box.Value.size.z:F1} m, top {box.Value.max.y:F1} m" : ", no body box";
            if (on) Debug.Log($"worldshot: subject {subject} on screen at ({v.x:F2}, {v.y:F2}){size}");
            else Debug.LogError($"worldshot: subject {subject} off screen at ({v.x:F2}, {v.y:F2}, depth {v.z:F1}){size}");
        }

        // Every frame, after the UI has been refreshed.
        public void LateStep() => opening?.Step();

        IEnumerator QuitSoon()
        {
            yield return new WaitForSeconds(1.5f);
            Application.Quit();
        }
    }
}
