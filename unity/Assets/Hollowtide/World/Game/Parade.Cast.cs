using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "cast" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_cast = Scene("cast", "maps/test-flat-arena", "proof", "front", "1200", p => p.CastScene());

        // cast -map maps/test-flat-arena (16 Nov, Yassine: "I never saw the armored husk or the bats", then "all the character so I can
        // see"): every enemy kind in content, every unit kind and the hero with the bow and with the sword, one at a time on flat ground,
        // the camera always 16 m away so sizes compare: <kind>-stand, -walk and -attack pictures in unity/Logs/cast, then all-together.png
        // (everyone in one row at true size beside a wooden wall), and cast.json saying for each one how the screen draws it, whether its
        // animation is its own, what looked off (never attacked, gone, body height) and which playable maps send it.
        IEnumerator CastScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/cast" : "../../../../Logs/cast");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir)) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null || runner.Sim == null) { Check("camera and sim", false, "missing"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            const float Distance = 16f;
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day light");
            // design, 16 Nov: the pictures with no HUD, no banner, no "Tonight" line: every canvas off for the scene, back on at its end.
            var hidden = new List<Canvas>();
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.enabled) { cv.enabled = false; hidden.Add(cv); }
            float hx = Cur.HearthX, hy = Cur.HearthY;
            var rows = new List<Newtonsoft.Json.Linq.JObject>();
            var content = ContentSource.LoadAll();
            // The playable maps that name a kind anywhere in their nights (test maps left out).
            string Sends(string kind)
            {
                var l = new List<string>();
                foreach (var kv in content) if (kv.Key.StartsWith("maps/") && !kv.Key.StartsWith("maps/test") && !kv.Key.EndsWith("-design") && kv.Value.Contains("\"" + kind + "\"")) l.Add(kv.Key.Substring(5));
                return l.Count > 0 ? string.Join(", ", l) : "none";
            }
            // A crowd kind is drawn in one batch with no object of its own to measure: its height is content's size times the skeleton's
            // 1.5 m (the stand-in bodies are the pack's skeletons, 1.5 m tall at size 1).
            string CrowdBody(string kind) { float sz = 1f; try { var e = Newtonsoft.Json.Linq.JObject.Parse(content["enemies"])[kind]; if (e?["size"] != null) sz = (float)e["size"]; } catch { } return $"drawn in the crowd batch: about {1.5f * sz:0.0} m tall (content size {sz:0.0} times the skeleton's 1.5 m)"; }
            string Body(Vector3 where, float reach)
            {
                float top = 0f, bottom = 99f;
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var b = r.bounds; if (b.size.y > 20f || Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(where.x, where.z)) > reach) continue;
                    top = Mathf.Max(top, b.max.y - where.y); bottom = Mathf.Min(bottom, b.min.y - where.y);
                }
                return bottom > 98f ? "nothing drawn there" : $"{bottom:0.0} to {top:0.0} m above the ground";
            }
            // A flyer from closer in: the rig's tilt drops as it nears (68 degrees far, 34 close), so its height off the ground reads.
            // Where the body sits in each picture, in pixels from the top left (sound cuts its card around it).
            var centres = new Dictionary<string, int[]>();
            // The body's own model, when it has one (a creature's "<kind>_body" part or a boss model named for its kind), nearest the
            // sim's spot: its bounds, for the picture's centre and height. Null for a crowd kind (one batch, no object of its own).
            Bounds? Model(string kind, Vector3 where)
            {
                Transform best = null; float bd = 8f;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (t.name != kind + "_body" && t.name != kind) continue;
                    if (!t.gameObject.activeInHierarchy) continue;
                    float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(where.x, where.z));
                    if (d < bd) { bd = d; best = t; }
                }
                if (best == null) return null;
                var rs = best.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return null;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            // Pictures look from the side away from the wall (yaw 210: the enemy walks toward the camera, the wall behind it), so a
            // small body is never hidden behind the fence (16 Nov, sound: the eel and the runner were). The centre is the drawn body's.
            string lastSeen = null;   // after Picture: "in the picture", "not in the picture" or null for a crowd kind
            IEnumerator Picture(string name, Vector3 where, bool low = false, string kind = null)
            {
                var cam = rig.Cam != null ? rig.Cam : Camera.main;
                var body = kind != null ? Model(kind, where) : null;
                var aim = body.HasValue ? new Vector3(body.Value.center.x, where.y, body.Value.center.z) : where;
                rig.Yaw = kind != null ? 210f : 30f; rig.Jump(aim, low ? 10f : Distance);
                Pause();
                for (int f = 0; f < 20; f++) yield return null;
                body = kind != null ? Model(kind, where) : null;
                var point = body.HasValue ? body.Value.center : where + Vector3.up * 0.8f;
                var pc = cam.WorldToScreenPoint(point);
                centres[name] = new[] { Mathf.RoundToInt(pc.x), Mathf.RoundToInt(Screen.height - pc.y) };
                lastSeen = kind == null ? null : !body.HasValue ? "not in the picture" : pc.z > 0f && pc.x > 0 && pc.x < Screen.width && pc.y > 0 && pc.y < Screen.height ? "in the picture" : "not in the picture";
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
            }
            void Go() { ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1); }
            void AddCentres(Newtonsoft.Json.Linq.JObject row)
            {
                var c = new Newtonsoft.Json.Linq.JObject();
                foreach (var w in new[] { "stand", "walk", "attack" }) if (centres.TryGetValue((string)row["kind"] + "-" + w, out var xy)) c[w] = new Newtonsoft.Json.Linq.JArray(xy[0], xy[1]);
                row["centre"] = c;
            }
            void Clear() { Send(new DebugKillAllEnemies(), "clear"); }
            void Wall() { Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 8f, hy + 10f), to = new Vector2(hx + 8f, hy + 10f) }, "wall"); }

            // ---- the enemies ----
            var enemyNames = new List<string>(runner.Sim.EnemyNames);
            foreach (var kind in enemyNames)
            {
                Clear(); Wall(); Go();
                yield return new WaitForSeconds(1f);
                int k = IndexOfName(runner.Sim.EnemyNames, kind), at = -1;
                Spawn(kind, hx, hy + 22f, 1, 1f);
                yield return WaitFor(() => { var c = Cur; for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i] && c.Enemies.Kind[i] == k) { at = i; return true; } return false; }, 5f);
                var row = new Newtonsoft.Json.Linq.JObject { ["kind"] = kind, ["side"] = "enemy", ["sentBy"] = Sends(kind) };
                bool boss = BossLookKinds.Contains(kind), creature = System.Array.IndexOf(CreatureLook.Names, kind) >= 0;
                row["drawn"] = boss ? (kind == "ember_drake" ? "the bone dragon's boss model at 0.6, tinted ember" : "its own boss model") : creature ? "its own creature model" : "a stand-in: " + (StandIn.TryGetValue(kind, out var si) ? si : "Skeleton_Minion, the runner's body");
                row["animation"] = boss || creature ? (kind == "ember_drake" ? "borrowed from the bone dragon" : "its own") : "borrowed skeleton clips";
                var off = new List<string>();
                if (at < 0) { off.Add("did not appear when spawned"); row["off"] = new Newtonsoft.Json.Linq.JArray(off); rows.Add(row); Check($"{kind} came in", false, "not spawned"); continue; }
                bool Here() { var c = Cur; return at < c.Enemies.High && c.Enemies.Alive[at] && c.Enemies.Kind[at] == k; }
                Vector3 Where() { var c = Cur; return WorldKit.ToWorld(c.Enemies.X[at], c.Enemies.Y[at]); }
                float reach = boss ? 5f : 1.6f;
                // The bone archer and the necromancer have their own models but are baked into the crowd batch (CreatureLook.Baked):
                // no object of their own to find or measure, so they count as crowd for the pictures (16 Nov: they read "not in the picture").
                bool crowd = !boss && (!creature || CreatureLook.Baked(kind));
                // The hit lands windupSeconds after the swing starts (content): the attack picture waits that long, not the idle before it.
                float windup = 0.6f; bool flies = false;
                try { var e = Newtonsoft.Json.Linq.JObject.Parse(content["enemies"])[kind]; if (e?["windupSeconds"] != null) windup = (float)e["windupSeconds"]; flies = (bool?)e?["flies"] == true; } catch { }
                yield return Picture(kind + "-stand", Where(), false, crowd ? null : kind); row["stand"] = crowd ? CrowdBody(kind) : Body(Where(), reach); if (lastSeen == "not in the picture") off.Add("stand: not in the picture"); Go();
                yield return new WaitForSeconds(2.5f);
                if (Here()) { yield return Picture(kind + "-walk", Where(), flies, crowd ? null : kind); row["walk"] = crowd ? CrowdBody(kind) : Body(Where(), reach); if (lastSeen == "not in the picture") off.Add("walk: not in the picture"); Go(); } else off.Add("gone before walking");
                bool attacking = false;
                yield return WaitFor(() => { attacking = Here() && Cur.Enemies.State[at] == (byte)Hollowtide.Core.EnemyState.Attacking; return attacking || !Here(); }, 25f);
                if (attacking) yield return new WaitForSeconds(windup * 0.95f);
                if (Here()) { yield return Picture(kind + "-attack", Where(), flies, crowd ? null : kind); row["attack"] = crowd ? CrowdBody(kind) : Body(Where(), reach); if (lastSeen == "not in the picture") off.Add("attack: not in the picture"); Go(); }
                if (!attacking) off.Add("never attacked within 25 s");
                if (flies && !crowd)
                    foreach (var w in new[] { "stand", "walk", "attack" })
                    {
                        if (row[w] == null) continue;
                        var m = System.Text.RegularExpressions.Regex.Match((string)row[w], @"to (-?[0-9.]+) m");
                        if (m.Success && float.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var topY) && topY < 0.6f)
                            off.Add($"{w}: a flyer lying on the ground (body top {topY:0.0} m)");
                    }
                row["off"] = new Newtonsoft.Json.Linq.JArray(off);
                AddCentres(row);
                rows.Add(row);
                Debug.Log($"parade {scene}: {row.ToString(Newtonsoft.Json.Formatting.None)}");
            }
            Clear();

            // ---- our units: stand, walk to a point, fight a sturdy husk ----
            var unitNames = new List<string>(runner.Sim.UnitNames);
            unitNames.Remove("hero");   // the sim lists the hero among its unit kinds; he has his own two rows below
            foreach (var kind in unitNames)
            {
                Go();
                int uk = IndexOfName(runner.Sim.UnitNames, kind), at = -1;
                var known = new HashSet<int>(); { var c = Cur; for (int i = 0; i < c.Units.High; i++) if (c.Units.Alive[i]) known.Add(i); }
                Send(new DebugSpawnUnit { kind = kind, pos = new Vector2(hx + 4f, hy + 4f), count = 1 }, "unit");
                yield return WaitFor(() => { var c = Cur; for (int i = 0; i < c.Units.High; i++) if (c.Units.Alive[i] && c.Units.Kind[i] == uk && !known.Contains(i)) { at = i; return true; } return false; }, 5f);
                var row = new Newtonsoft.Json.Linq.JObject { ["kind"] = kind, ["side"] = "ours", ["drawn"] = "its own pack model (UnitLook)", ["animation"] = "the pack's own clips" };
                var off = new List<string>();
                if (at < 0) { off.Add("did not appear when spawned"); row["off"] = new Newtonsoft.Json.Linq.JArray(off); rows.Add(row); continue; }
                bool Here() { var c = Cur; return at < c.Units.High && c.Units.Alive[at]; }
                Vector3 Where() { var c = Cur; return WorldKit.ToWorld(c.Units.X[at], c.Units.Y[at]); }
                yield return Picture(kind + "-stand", Where()); row["stand"] = Body(Where(), 1.6f); Go();
                Send(new MoveUnits { ids = new List<int> { SimIds.Unit(at, Cur.Units.Generation[at]) }, pos = new Vector2(hx + 4f, hy + 12f) }, "walk");
                yield return new WaitForSeconds(1.2f);
                if (Here()) { yield return Picture(kind + "-walk", Where()); row["walk"] = Body(Where(), 1.6f); Go(); }
                yield return new WaitForSeconds(2f);
                Spawn("husk", hx + 4f, hy + 16f, 1, 1f);
                bool attacking = false;
                yield return WaitFor(() => { attacking = Here() && Cur.Units.State[at] == (byte)Hollowtide.Core.UnitState.Attacking; return attacking || !Here(); }, 20f);
                if (attacking) yield return new WaitForSeconds(0.4f);
                if (Here()) { yield return Picture(kind + "-attack", Where()); row["attack"] = Body(Where(), 1.6f); Go(); }
                if (!attacking) off.Add("never attacked within 20 s");
                row["off"] = new Newtonsoft.Json.Linq.JArray(off);
                AddCentres(row);
                rows.Add(row);
                Debug.Log($"parade {scene}: {row.ToString(Newtonsoft.Json.Formatting.None)}");
                Clear();
                yield return new WaitForSeconds(0.5f);
            }

            // ---- the hero, with the bow (weapon 0) and with the sword (1) ----
            foreach (var (weapon, label) in new[] { (0, "hero-bow"), (1, "hero-sword") })
            {
                Go();
                for (int t = 0; t < 3 && Cur.HeroWeapon != weapon; t++) { Send(new HeroToggleWeapon(), "weapon"); yield return new WaitForSeconds(0.6f); }
                var row = new Newtonsoft.Json.Linq.JObject { ["kind"] = label, ["side"] = "ours", ["drawn"] = "his own model, the look table's hero row (HeroLook)", ["animation"] = "the pack's own clips" };
                var off = new List<string>();
                if (Cur.HeroWeapon != weapon) off.Add($"the weapon did not switch (still {Cur.HeroWeapon})");
                Vector3 Where() => WorldKit.ToWorld(Cur.HeroX, Cur.HeroY);
                yield return Picture(label + "-stand", Where()); row["stand"] = Body(Where(), 1.6f); Go();
                Send(new HeroMove { pos = new Vector2(hx - 4f, hy + 6f) }, "hero walk");
                yield return new WaitForSeconds(1f);
                yield return Picture(label + "-walk", Where()); row["walk"] = Body(Where(), 1.6f); Go();
                yield return new WaitForSeconds(2f);
                Spawn("husk", hx - 4f, hy + (weapon == 0 ? 13f : 8f), 1, 1f);
                yield return new WaitForSeconds(weapon == 0 ? 1.5f : 2.5f);
                yield return Picture(label + "-attack", Where()); row["attack"] = Body(Where(), 1.6f); Go();
                row["off"] = new Newtonsoft.Json.Linq.JArray(off);
                AddCentres(row);
                rows.Add(row);
                Debug.Log($"parade {scene}: {row.ToString(Newtonsoft.Json.Formatting.None)}");
                Clear();
                yield return new WaitForSeconds(0.5f);
            }

            // ---- everyone together (design, 16 Nov): rows at true size in day light, no HUD, a name under each. Sorted small to big and
            // cut into groups so the smallest of each group fills about a tenth of the picture height (one row of all 25 at true size
            // would make the bat a speck beside the colossus): together-1.png, together-2.png ... each with a runner at its end for scale
            // except the group holding the runner, and all-together.png with everyone in one row from far for the overall sizes.
            Clear(); Go();
            yield return new WaitForSeconds(1f);
            var cam = rig.Cam != null ? rig.Cam : Camera.main;
            var sizes = new List<(string kind, bool ours, float size)>();
            var enemiesJson = Newtonsoft.Json.Linq.JObject.Parse(content["enemies"]);
            foreach (var kind in enemyNames) { float sz = 1f; if (enemiesJson[kind]?["size"] != null) sz = (float)enemiesJson[kind]["size"]; sizes.Add((kind, false, sz)); }
            foreach (var kind in unitNames) sizes.Add((kind, true, 1f));
            sizes.Add(("hero", true, 1f));
            sizes.Sort((p, q) => p.size.CompareTo(q.size));
            // A name tag under each: our own overlay canvas (the game's are off), a plain white word on a dark plate.
            var tagCanvasGo = new GameObject("cast name tags");
            var tagCanvas = tagCanvasGo.AddComponent<Canvas>(); tagCanvas.renderMode = RenderMode.ScreenSpaceOverlay; tagCanvas.sortingOrder = 999;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            void Tag(string text, Vector3 world)
            {
                var sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0f) return;
                var go = new GameObject("tag " + text); go.transform.SetParent(tagCanvasGo.transform, false);
                var img = go.AddComponent<UnityEngine.UI.Image>(); img.color = new Color(0f, 0f, 0f, 0.6f);
                var rt = go.GetComponent<RectTransform>(); rt.sizeDelta = new Vector2(text.Length * 11f + 16f, 26f); rt.position = new Vector3(sp.x, sp.y - 16f, 0f);
                var t = new GameObject("text").AddComponent<UnityEngine.UI.Text>(); t.transform.SetParent(go.transform, false);
                t.font = font; t.fontSize = 18; t.color = Color.white; t.alignment = TextAnchor.MiddleCenter; t.text = text;
                var trt = t.GetComponent<RectTransform>(); trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            }
            void ClearTags() { for (int i = tagCanvasGo.transform.childCount - 1; i >= 0; i--) Object.Destroy(tagCanvasGo.transform.GetChild(i).gameObject); }
            // gap: metres between bodies (the all-together row packs tighter: at 1.2 m it ran past the 60 m test map's edge, and the sim
            // refuses a spawn outside the map as "blocked").
            IEnumerator Row(string file, List<(string kind, bool ours, float size)> group, bool tags, float gap = 1.2f)
            {
                Clear(); Go();
                yield return new WaitForSeconds(0.5f);
                float width = 0f; foreach (var g in group) width += g.size + gap;
                float tallest = 0f, smallest = 99f; foreach (var g in group) { tallest = Mathf.Max(tallest, g.size); smallest = Mathf.Min(smallest, g.size); }
                // South of the fire (16 Nov: the single shots leave units and the wall north of it; rows there stood among them).
                float x = hx - width / 2f, y = hy - 16f;
                var placed = new List<(string kind, float x)>();
                foreach (var g in group) { x += g.size * 0.5f + gap * 0.5f; placed.Add((g.kind, x)); x += g.size * 0.5f + gap * 0.5f; }
                // The hero walks to his place first (nothing else is out yet); then the others come in where they stand, and everything stops.
                if (placed.Exists(p => p.kind == "hero"))
                {
                    float heroX = placed.Find(p => p.kind == "hero").x;
                    Send(new HeroMove { pos = new Vector2(heroX, y) }, "row hero");
                    yield return WaitFor(() => Vector2.Distance(new Vector2(Cur.HeroX, Cur.HeroY), new Vector2(heroX, y)) < 0.6f, 15f);
                }
                for (int j = 0; j < group.Count; j++)
                {
                    var g = group[j];
                    if (g.kind == "hero") continue;
                    if (g.ours) Send(new DebugSpawnUnit { kind = g.kind, pos = new Vector2(placed[j].x, y), count = 1 }, "row unit");
                    else Spawn(g.kind, placed[j].x, y, 1, 1f);
                }
                yield return new WaitForSeconds(0.25f);
                Pause();
                // Close enough that the smallest is a tenth of the height, far enough that the row and the tallest fit.
                float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float viewH = Mathf.Max(10f * 1.5f * smallest, width / (cam.aspect * 0.9f), tallest * 1.5f * 1.6f);
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, y), viewH / (2f * half));
                for (int f = 0; f < 30; f++) yield return null;
                ClearTags();
                if (tags) foreach (var (kind, px) in placed) Tag(kind.Replace('_', ' '), WorldKit.ToWorld(px, y - 0.6f));
                yield return null; yield return null;
                Photo(System.IO.Path.Combine(dir, file));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                ClearTags();
                Debug.Log($"parade {scene}: {file}: {string.Join(", ", placed.ConvertAll(p => p.kind))}");
            }
            int n = 0;
            for (int i = 0; i < sizes.Count;)
            {
                var group = new List<(string kind, bool ours, float size)>();
                float limit = 16f * sizes[i].size, w = 0f;
                while (i < sizes.Count && (group.Count == 0 || w + sizes[i].size * 1.2f + 1.2f <= limit) && group.Count < 7) { group.Add(sizes[i]); w += sizes[i].size * 1.2f + 1.2f; i++; }
                if (!group.Exists(g => g.kind == "runner")) group.Add(("runner", false, 1f));   // a runner for scale
                yield return Row($"together-{++n}.png", group, true);
            }
            yield return Row("all-together.png", sizes, true, 0.4f);
            Object.Destroy(tagCanvasGo);
            foreach (var cv in hidden) if (cv != null) cv.enabled = true;

            var doc = new Newtonsoft.Json.Linq.JObject { ["version"] = 1, ["written"] = System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"), ["build"] = BuildStamp.BuiltAt + " " + BuildStamp.Kind, ["sim"] = BuildStamp.Sim, ["cameraMetres"] = Distance, ["kinds"] = new Newtonsoft.Json.Linq.JArray(rows) };
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "cast.json"), doc.ToString());
            Check("everyone pictured", rows.Count == enemyNames.Count + unitNames.Count + 2, $"{rows.Count} rows: {enemyNames.Count} enemy kinds, {unitNames.Count} unit kinds, the hero twice");
        }
    }
}
