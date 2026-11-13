using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // make parade (12 Nov, Yassine: pictures are slow and cost tokens; prove by numbers instead). The Mac app started with
    // -batchmode -nographics -parade <scene> -map maps/test-... plays one scripted scene on a small test map and checks facts in
    // code: where bodies, bars and weapons are, which clip and baked pose plays, what the sim did. One line per check
    // ("parade <scene> <check>: ok ..." or "parade <scene> <check>: FAIL ..."), a last line with the count, and the app quits
    // with exit 1 on any failure. Nobody looks at a picture. unity/tools/parade.sh runs every scene.
    //
    // Scenes: hero (valley: the hand table, what he holds in each state), legs (arena: the leg clip by the target's angle),
    // bodies (arena: every enemy kind's body box on its floor and its bar just over it), fire (walled ring: the fire arrow drawn
    // and held 3 s on live and baked archers), lake (frozen lake: enemies cross the ice through the gap in the fence only).
    public sealed class Parade
    {
        readonly SimRunner runner;
        readonly UiGameBridge ui;
        readonly MonoBehaviour host;
        readonly string scene;
        int checks, failed;

        public static string SceneArg()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-parade") return a[i + 1];
            return null;
        }

        public Parade(SimRunner runner, UiGameBridge ui, MonoBehaviour host, string scene)
        {
            this.runner = runner; this.ui = ui; this.host = host; this.scene = scene;
            host.StartCoroutine(Run());
        }

        void Check(string name, bool ok, string detail)
        {
            checks++;
            if (!ok) failed++;
            string line = $"parade {scene} {name}: {(ok ? "ok" : "FAIL")} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        IEnumerator Run()
        {
            // The world and the sim up first.
            float until = Time.realtimeSinceStartup + 30f;
            while ((WorldGame.Current == null || runner.Cur == null || runner.Sim == null) && Time.realtimeSinceStartup < until) yield return null;
            if (WorldGame.Current == null) { Check("start", false, "the world never came up"); Finish(); yield break; }
            yield return new WaitForSeconds(1f);
            var throws = 0;
            Application.logMessageReceived += (text, stack, type) => { if (type == LogType.Exception || text.Contains(" threw, the other steps still draw")) throws++; };
            IEnumerator body = scene switch
            {
                "hero" => Hero(),
                "legs" => Legs(),
                "bodies" => Bodies(),
                "fire" => Fire(),
                "lake" => Lake(),
                "feel" => Feel(),
                "picks" => Picks(),
                "shots" => Shots(),
                "cliffmelee" => CliffMelee(),
                "idle" => IdleWords(),
                "units" => UnitHands(),
                "guided" => Guided(),
                "play" => PlayFromMenu(),
                "replay" => ReplayScene(),
                "nightframe" => NightFrame(),
                "film" => FilmScene(),
                "record" => RecordScene(),
                "screen" => ScreenScene(),
                "music" => MusicScene(),
                _ => null,
            };
            if (body == null) Check("scene", false, "no scene called " + scene);
            else yield return host.StartCoroutine(body);
            Check("no exceptions", throws == 0, $"{throws} exceptions or draw steps that threw");
            Finish();
        }

        void Finish()
        {
            Debug.Log($"parade {scene}: {checks} checks, {failed} failed");
            Application.Quit(failed > 0 ? 1 : 0);
        }

        void Send(UiCommand c, string what) => ui.Send(c, r => { if (!r.ok) Debug.Log($"parade {scene} {what}: refused, {r.reason}"); });
        void Spawn(string kind, float x, float y, int n, float hp) =>
            runner.Ask(() => runner.Sim is RealSim real ? real.DebugSpawnAt(kind, x, y, n, hp) : "no sim", r => { if (!"ok".Equals(r)) Debug.Log($"parade {scene} spawn {kind}: {r}"); });

        static RenderSnapshot Cur => WorldGame.Current != null ? SimRunner.Instance.Cur : null;

        // ---------- the hand table: what the hero holds in each state ----------

        // Every enabled, visible renderer under one of his hand bones (a bone whose name has "hand"), by name.
        static List<string> Held(Transform model)
        {
            var held = new List<string>();
            if (model == null) return held;
            foreach (var r in model.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r is SkinnedMeshRenderer) continue;
                for (var p = r.transform.parent; p != null && p != model; p = p.parent)
                    if (p.name.ToLowerInvariant().Contains("hand")) { held.Add(Top(r.transform, p)); break; }
            }
            return held;
        }

        // The node right under the hand bone (the tool's own name, not its mesh part).
        static string Top(Transform t, Transform hand) { while (t.parent != null && t.parent != hand) t = t.parent; return t.name; }

        IEnumerator WaitFor(System.Func<bool> ok, float seconds)
        {
            float end = Time.time + seconds;
            while (!ok() && Time.time < end) yield return null;
        }

        void HandCheck(string state, string want, bool reached)
        {
            var hero = WorldGame.Current.Hero;
            var held = Held(hero.Model);
            string list = held.Count == 0 ? "nothing" : string.Join(", ", held);
            if (!reached) { Check("hand " + state, false, $"never reached the state (clip {hero.Playing}), holds {list}"); return; }
            // The whole set and nothing more (12 Nov, the hand table): a tool in the hand never shows beside another.
            var distinct = new HashSet<string>(held);
            bool ok = want == null ? held.Count == 0 : distinct.Count == 1 && held.Exists(h => h.Contains(want));
            Check("hand " + state, ok, $"clip {hero.Playing}, holds {list}, wants {want ?? "nothing"}");
        }

        IEnumerator Hero()
        {
            var hero = WorldGame.Current.Hero;
            Send(new DebugSetCoreLevel { level = 3 }, "core");   // the quarry opens at level 2 (first run: locked_2)
            Send(new SetSpeed { speed = 2 }, "speed");
            yield return new WaitForSeconds(1f);
            HandCheck("standing", "2H_Crossbow", hero.Playing == Clips.Idle);

            var st = ui.State;
            Send(new HeroMove { pos = st.hero.pos + new Vector2(6f, 0f) }, "walk");
            yield return WaitFor(() => Cur.HeroState == RenderSnapshot.HeroWalking && hero.Playing != Clips.Idle, 5f);
            HandCheck("walking", "2H_Crossbow", Cur.HeroState == RenderSnapshot.HeroWalking);

            if (Nearest("woods", out var wood))
            {
                Send(new HeroGather { nodeId = wood }, "gather wood");
                yield return WaitFor(() => hero.Playing == Clips.Chop2H, 30f);
                HandCheck("chopping", "2H_Axe", hero.Playing == Clips.Chop2H);
                yield return WaitFor(() => Cur.HeroStackCountA + Cur.HeroStackCountB > 0 && Cur.HeroState == RenderSnapshot.HeroWalking, 30f);
                var loaded = Held(hero.Model);
                // The carrying rule (hand table, 12 Nov): the load goes on his back, the crossbow stays in his hand.
                Check("hand carrying", new HashSet<string>(loaded).SetEquals(new[] { "2H_Crossbow" }), $"clip {hero.Playing}, holds {(loaded.Count == 0 ? "nothing" : string.Join(", ", loaded))}, wants 2H_Crossbow");
            }
            else Check("hand chopping", false, "no woods node on the map");

            string rock = null;
            foreach (var n in ui.State.nodes) if (n.kind != "woods") { rock = n.kind; break; }
            if (rock != null && Nearest(rock, out var stone))
            {
                Send(new HeroGather { nodeId = stone }, "gather " + rock);
                yield return WaitFor(() => hero.Playing == Clips.Chop1H, 60f);
                if (hero.Playing != Clips.Chop1H) Debug.Log($"parade {scene} mining: hero at ({Cur.HeroX:F1}, {Cur.HeroY:F1}) state {Cur.HeroState}, node {stone} of {rock}");
                HandCheck("mining", "pick", hero.Playing == Clips.Chop1H);
            }
            else Check("hand mining", false, "no rock node on the map");

            var at = ui.State.hero.pos;
            Send(new HeroMove { pos = at }, "stop");
            // 4 m off and two of them (fifth run: one runner 7 m off never drew him into a fight).
            Spawn("runner", at.x + 4f, at.y, 2, 1f);
            yield return WaitFor(() => Cur.HeroState == 5 && Cur.HeroWeapon != 1, 15f);
            // The look follows the state a frame later (fourth run: read on the frame the state turned, still the mining clip).
            yield return new WaitForSeconds(0.3f);
            HandCheck("bow", "2H_Crossbow", Cur.HeroState == 5);

            Send(new HeroToggleWeapon(), "sword");
            Spawn("runner", at.x - 2f, at.y, 1, 1f);
            yield return WaitFor(() => Cur.HeroWeapon == 1 && (hero.Playing == Clips.SliceAcross || hero.Playing == Clips.SliceDown), 10f);
            HandCheck("sword", "1H_Axe", Cur.HeroWeapon == 1 && (hero.Playing == Clips.SliceAcross || hero.Playing == Clips.SliceDown));
        }

        bool Nearest(string kind, out int id)
        {
            id = 0; float bd = float.MaxValue; var st = ui.State;
            foreach (var n in st.nodes) { if (n.kind != kind) continue; float d = (n.pos - st.hero.pos).sqrMagnitude; if (d < bd) { bd = d; id = n.id; } }
            return id != 0;
        }

        // ---------- legs by the target's angle ----------

        IEnumerator Legs()
        {
            var hero = WorldGame.Current.Hero;
            var home = ui.State.hero.pos;
            // A target beside him while he walks: a strafe. Then one behind him while he walks away: the backward walk. The strafe
            // first (first run: done second, he still aimed at the husk behind him, so no frame was ever beside).
            yield return LegCase("strafe", null, home + new Vector2(9f, 0f), home + new Vector2(0f, 14f), 90f, 115f, hero);
            Send(new HeroMove { pos = home }, "back");
            yield return WaitFor(() => Cur.HeroState != RenderSnapshot.HeroWalking, 15f);
            yield return LegCase("backward", AimLegs.WalkBackward, home + new Vector2(0f, -7f), home + new Vector2(0f, 14f), 150f, 180f, hero);
        }

        IEnumerator LegCase(string name, string want, Vector2 enemyAt, Vector2 walkTo, float fromDeg, float toDeg, HeroLook hero)
        {
            Spawn("husk", enemyAt.x, enemyAt.y, 1, 1f);   // slow and sturdy: it stays a target the whole walk
            yield return new WaitForSeconds(1.5f);
            Send(new HeroMove { pos = walkTo }, "walk " + name);
            int seen = 0, right = 0; string wrong = "";
            float end = Time.time + 8f;
            while (Time.time < end)
            {
                yield return null;
                var c = Cur;
                if (c.HeroState != RenderSnapshot.HeroWalking || c.HeroAimId == 0) continue;
                if (!FeelHooks.EnemyPoint(c, c.HeroAimId, out var aim)) continue;
                var me = WorldKit.ToWorld(c.HeroX, c.HeroY);
                float moveYaw = AimLegs.YawOf(new Vector3(c.HeroMoveX, 0f, c.HeroMoveY)), aimYaw = AimLegs.YawOf(aim - me);
                float off = Mathf.Abs(Mathf.DeltaAngle(moveYaw, aimYaw));
                if (off < fromDeg || off > toDeg) continue;
                seen++;
                bool ok = want != null ? hero.Playing == want : hero.Playing == AimLegs.StrafeLeftClip || hero.Playing == AimLegs.StrafeRightClip;
                if (ok) right++; else if (wrong.Length == 0) wrong = $", wrong clip {hero.Playing} at {off:F0} degrees";
            }
            Check("legs " + name, seen >= 5 && right >= seen * 0.8f, $"{right} of {seen} frames with the target {fromDeg:F0} to {toDeg:F0} degrees off the walk play {want ?? "a strafe"}{wrong}");
        }

        // ---------- every enemy kind: body box on its floor, bar just over it ----------

        IEnumerator Bodies()
        {
            // Every building kind the sim knows has a model of its own, never the plain box (the sweep of 12 Nov: a check that
            // covers every kind, not only those a test map happens to build).
            var bnames = runner.Sim.BuildingNames; var boxed = new List<string>();
            for (int i = 0; i < bnames.Count; i++) if (!WorldGame.Current.Buildings.HasModel(bnames[i])) boxed.Add(bnames[i]);
            Check("building models", boxed.Count == 0, $"{bnames.Count - boxed.Count} of {bnames.Count} building kinds have a model{(boxed.Count > 0 ? ", a box for: " + string.Join(", ", boxed) : "")}");
            var names = runner.Sim.EnemyNames;
            for (int i = 0; i < names.Count; i++) Spawn(names[i], -20f + (i % 6) * 8f, 6f + (i / 6) * 8f, 1, 0.5f);
            // Then the game stops, so none is shot dead before it is measured (first run: the hero killed the fire elemental).
            yield return new WaitForSeconds(0.4f);
            Send(new SetSpeed { speed = 0 }, "pause");
            yield return new WaitForSeconds(2f);
            var c = Cur; var e = c.Enemies;
            var done = new HashSet<int>();
            for (int s = 0; s < e.High; s++)
            {
                if (!e.Alive[s] || e.Kind[s] >= names.Count || !done.Add(e.Kind[s])) continue;
                string kind = names[e.Kind[s]];
                var box = BodyPicks.EnemyBox(s);
                if (!box.HasValue) { Check("body " + kind, false, "no body box (not drawn, cannot be picked, bar at a guess)"); continue; }
                var b = box.Value;
                float floor = Ground.At(e.X[s], e.Y[s]);
                bool flies = b.min.y - floor > 0.6f;
                var bar = new BarLayer.KindBar { Top = 2.4f, Width = 1f };
                var at = BarLayer.BarPoint(s, e.X[s], e.Y[s], ref bar);
                float gap = at.y - b.max.y;
                bool tall = b.size.y > 0.3f && b.size.y < 12f;
                // The colossus dips on each stomp (BossLook.StompSink 0.45 m, its walk animation, design 12 Nov): allowed below the
                // floor by that much more; a real bug only past it.
                float sink = kind == "skull_colossus" ? 0.45f : 0f;
                bool feet = flies || (b.min.y - floor < 0.35f && b.min.y - floor > -0.35f - sink);
                bool barOk = gap >= 0.2f && gap <= 0.6f;
                Check("body " + kind, tall && feet && barOk,
                    $"box {b.size.y:F2} m tall, feet {b.min.y - floor:+0.00;-0.00} m off the floor{(flies ? " (flies)" : "")}, bar {gap:F2} m over the top");
            }
            for (int i = 0; i < names.Count; i++) if (!done.Contains(i)) Check("body " + names[i], false, "none alive 2.5 s after the spawn");
        }

        // ---------- the fire arrow: drawn, held 3 s, then let go, on live and baked archers ----------

        IEnumerator Fire()
        {
            foreach (var item in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = item, count = 200 }, "give");
            Send(new PlaceBuilding { kind = "sawmill", pos = new Vector2(0f, 6f) }, "sawmill");
            yield return new WaitForSeconds(0.5f);
            Spawn("bone_archer", 0f, 16f, 10, 1f);   // 6 stay live (the near set), the rest are baked
            var drawAt = new Dictionary<int, float>(); var holds = new List<float>();
            int liveDraws = 0, bakedDraws = 0, bakedHeld = 0, bakedWrong = 0;
            System.Action<int, int, float> seen = (type, id, amount) =>
            {
                if (!SimIds.IsEnemy(id)) return;
                int slot = SimIds.Slot(id);
                if (type == EventTypes.FireArrowDraw) drawAt[slot] = Time.time;
                if (type == EventTypes.FireArrow && drawAt.TryGetValue(slot, out var t0)) { holds.Add(Time.time - t0); drawAt.Remove(slot); }
            };
            WorldGame.EventSeen += seen;
            var crowd = WorldGame.Current.Crowd; var creatures = WorldGame.Current.Creatures;
            float end = Time.time + 14f;
            var counted = new HashSet<int>();
            while (Time.time < end)
            {
                yield return null;
                foreach (var kv in drawAt)
                {
                    bool live = creatures != null && creatures.IsNear(kv.Key);
                    if (counted.Add(kv.Key * 1000 + (int)kv.Value)) { if (live) liveDraws++; else bakedDraws++; }
                    // The first frames are skipped: the world reads the events after the crowd has drawn that frame, so the frame
                    // the draw starts on still shows the pose before it (first run: 4 frames of 660).
                    if (live || Time.time - kv.Value > 2.8f || Time.time - kv.Value < 0.1f) continue;
                    int shown = crowd.ShownState(kv.Key);
                    if (shown == CrowdRenderer.FireDraw) bakedHeld++; else if (shown >= 0) bakedWrong++;
                }
            }
            WorldGame.EventSeen -= seen;
            Check("fire draws", liveDraws > 0 && bakedDraws > 0, $"{liveDraws} live and {bakedDraws} baked archers drew a fire arrow");
            bool held = holds.Count > 0 && holds.TrueForAll(h => Mathf.Abs(h - 3f) < 0.25f);
            Check("fire hold", held, holds.Count == 0 ? "no arrow was let go after a draw" : $"{holds.Count} holds, {Mathf.Min(holds.ToArray()):F2} to {Mathf.Max(holds.ToArray()):F2} s (want 3.0)");
            Check("fire baked pose", bakedHeld > 0 && bakedWrong == 0, $"baked bodies in the fire draw pose for {bakedHeld} frames, another pose for {bakedWrong} frames during a hold");
        }

        // ---------- feel's own number checks (aim, legs table, torso, bow cycle order, fire draw hold, joint limits) ----------

        IEnumerator Feel()
        {
            yield return null;
            bool all = FeelChecks.Log();
            var results = FeelChecks.All();
            int bad = 0; foreach (var r in results) if (!r.Pass) bad++;
            Check("feel", all, $"{results.Count} feel checks, {bad} failed (lines starting \"feel check\")");
        }

        // ---------- picks: a click on a body's drawn middle returns that body ----------

        IEnumerator Picks()
        {
            var home = ui.State.hero.pos;
            Spawn("golem", home.x + 8f, home.y + 8f, 1, 1f);
            Spawn("bat", home.x - 8f, home.y + 8f, 1, 1f);
            Spawn("runner", home.x, home.y + 12f, 1, 1f);
            yield return new WaitForSeconds(0.5f);
            Send(new SetSpeed { speed = 0 }, "pause");   // they stand still while they are clicked
            var names = runner.Sim.EnemyNames;
            foreach (var kind in new[] { "golem", "bat", "runner" })
            {
                int slot = FirstOf(kind);
                if (slot < 0) { Check("pick " + kind, false, "none alive"); continue; }
                var e = Cur.Enemies;
                WorldGame.LookAt = new Vector2(e.X[slot], e.Y[slot]); WorldGame.LookDistance = 16f;
                yield return null; yield return null;
                var box = BodyPicks.EnemyBox(slot);
                var cam = WorldGame.Current.Rig.Cam;
                if (!box.HasValue || cam == null) { Check("pick " + kind, false, "no body box or no camera"); continue; }
                var p = cam.WorldToScreenPoint(box.Value.center);
                bool got = ui.TryPickEnemy(new Vector2(p.x, p.y), out int id);
                int want = SimIds.Enemy(slot, e.Generation[slot]);
                Check("pick " + kind, got && id == want, $"click at its middle ({p.x:F0}, {p.y:F0}) picked {(got ? id.ToString() : "nothing")}, wants {want}");
            }
            {
                var c = Cur;
                WorldGame.LookAt = new Vector2(c.HeroX, c.HeroY); WorldGame.LookDistance = 12f;
                yield return null; yield return null;
                var box = BodyPicks.Hero?.Invoke();
                var cam = WorldGame.Current.Rig.Cam;
                bool over = box.HasValue && cam != null && ui.IsOverHero((Vector2)cam.WorldToScreenPoint(box.Value.center));
                Check("pick hero", over, box.HasValue ? "a click at his middle is over him" : "no hero body box");
            }
            Send(new SetSpeed { speed = 1 }, "resume");
        }

        int FirstOf(string kind)
        {
            var e = Cur.Enemies; var names = runner.Sim.EnemyNames;
            for (int s = 0; s < e.High; s++) if (e.Alive[s] && e.Kind[s] < names.Count && names[e.Kind[s]] == kind) return s;
            return -1;
        }


        // ---------- shots on the cliff map, both ways: each leaves from its shooter's weapon and ends in its target ----------
        // Up: the hero at the cliff foot shoots bone archers on top. Down: our archer unit on top shoots a husk at the foot (fifth run:
        // the enemy archers walked off before they shot back; a unit holds its spot). Each shot's first drawn frame must sit within its
        // flown metres (plus 0.3) of the weapon point the world found for it (ProjectileRenderer.Launched), and the shot must be seen
        // ending inside its target's box (plus 1 m).

        sealed class Flight { public int Source; public bool Muzzle; public Vector3 Tip, First, Last; public float Done, LastT = -1f; }

        IEnumerator Shots()
        {
            Send(new DebugRevealAll { on = true }, "reveal");
            WorldGame.LookAt = new Vector2(10f, -1f); WorldGame.LookDistance = 16f;
            Send(new HeroMove { pos = new Vector2(10f, -4f) }, "hero to the foot");
            yield return WaitFor(() => Mathf.Abs(Cur.HeroY + 4f) < 1f && Mathf.Abs(Cur.HeroX - 10f) < 1f, 25f);
            Send(new DebugSpawnUnit { kind = "archer", pos = new Vector2(16f, 3f), count = 1 }, "archer on top");
            Spawn("bone_archer", 10f, 2f, 3, 1f);
            Spawn("husk", 16f, -4f, 1, 1f);
            var launches = new List<Flight>();
            System.Action<int, bool, Vector3, Vector3, float> launch = (source, has, tip, pos, done) => launches.Add(new Flight { Source = source, Muzzle = has, Tip = tip, First = pos, Done = done });
            // Each shot's last drawn point, and whether it sat inside some enemy's body (plus 1 m) on that frame. Seventh run: the hero
            // shot the husk beside him and the unit the bone archers beside it, not the targets the scene had in mind; a shot is right
            // when it ends in what it was shot at, whichever enemy that is.
            var lasts = new Dictionary<(int, Vector2), (Vector3 pos, float t, bool inBody)>();
            System.Action<int, Vector2, Vector3, float> drawn = (source, start, pos, t) =>
            {
                if (lasts.TryGetValue((source, start), out var l) && t <= l.t) return;
                lasts[(source, start)] = (pos, t, InSomeEnemy(pos));
            };
            ProjectileRenderer.Launched += launch;
            ProjectileRenderer.Drawn += drawn;
            Bounds? heroBox = null, huskBox = null; var archerBoxes = new List<Bounds>();
            float end = Time.time + 12f;
            while (Time.time < end)
            {
                yield return null;
                heroBox = BodyPicks.Hero?.Invoke() ?? heroBox;
                int h = FirstOf("husk"); if (h >= 0) huskBox = BodyPicks.EnemyBox(h) ?? huskBox;
                int a = FirstOf("bone_archer"); if (a >= 0 && BodyPicks.EnemyBox(a).HasValue) archerBoxes.Add(BodyPicks.EnemyBox(a).Value);
            }
            ProjectileRenderer.Launched -= launch;
            ProjectileRenderer.Drawn -= drawn;
            int heroId = Cur.HeroId;
            int upAt = 0, upN = 0, downAt = 0, downN = 0; string upWhy = "", downWhy = "";
            foreach (var f in launches)
            {
                bool fromHero = f.Source == heroId, fromUnit = SimIds.IsUnit(f.Source) && f.Source != heroId;
                if (!fromHero && !fromUnit) continue;
                float off = f.Muzzle ? Vector3.Distance(f.First, f.Tip) : 99f;
                bool ok = f.Muzzle && off <= f.Done + 0.3f;
                string why = f.Muzzle ? $" (first drawn {off:F2} m from the tip after {f.Done:F2} m flown)" : " (no weapon point found)";
                if (fromHero) { upN++; if (ok) upAt++; else if (upWhy.Length == 0) upWhy = why; }
                else { downN++; if (ok) downAt++; else if (downWhy.Length == 0) downWhy = why; }
            }
            int upEnd = 0, upSeen = 0, downEnd = 0, downSeen = 0; string upEndWhy = "", downEndWhy = "";
            foreach (var kv in lasts)
            {
                if (kv.Value.t < 0.75f) continue;
                bool fromHero = kv.Key.Item1 == heroId;
                if (!fromHero && !SimIds.IsUnit(kv.Key.Item1)) continue;
                string why = $" (last seen {kv.Value.pos} at {kv.Value.t:F2} of its flight, in no enemy body)";
                if (fromHero) { upSeen++; if (kv.Value.inBody) upEnd++; else if (upEndWhy.Length == 0) upEndWhy = why; }
                else { downSeen++; if (kv.Value.inBody) downEnd++; else if (downEndWhy.Length == 0) downEndWhy = why; }
            }
            Check("shot up from the weapon", upN > 0 && upAt == upN, $"{upAt} of {upN} hero shots leave his crossbow tip{upWhy}");
            Check("shot down from the weapon", downN > 0 && downAt == downN, $"{downAt} of {downN} archer unit shots leave its crossbow tip{downWhy}");
            Check("hero shot ends in an enemy", upSeen > 0 && upEnd == upSeen, $"{upEnd} of {upSeen} hero shots seen ending inside an enemy body{upEndWhy}");
            Check("unit shot ends in an enemy", downSeen > 0 && downEnd == downSeen, $"{downEnd} of {downSeen} unit shots seen ending inside an enemy body{downEndWhy}");
        }

        // Inside the body box (plus 1 m) of any live enemy on this frame.
        bool InSomeEnemy(Vector3 p)
        {
            var e = Cur.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.Alive[s]) continue;
                var box = BodyPicks.EnemyBox(s);
                if (!box.HasValue) continue;
                var b = box.Value; b.Expand(1f);
                if (b.Contains(p)) return true;
            }
            return false;
        }

        // ---------- melee across a cliff: a golem below never hits a tower on top ----------

        IEnumerator CliffMelee()
        {
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = item, count = 300 }, "give");
            Send(new PlaceBuilding { kind = "arrow_tower", pos = new Vector2(8f, 2f) }, "tower on top");
            yield return new WaitForSeconds(1f);
            int tower = -1; var c = Cur;
            for (int i = 0; i < c.BuildingCount; i++) if (Mathf.Abs(c.BuildingX[i] - 8f) < 2f && Mathf.Abs(c.BuildingY[i] - 2f) < 2f) tower = c.BuildingId[i];
            if (tower == 0 || tower == -1) { Check("cliff melee", false, "the tower was not placed on top"); yield break; }
            Spawn("golem", 8f, -2.5f, 1, 1f);
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(20f / 3f);
            float hp = 1f; c = Cur;
            for (int i = 0; i < c.BuildingCount; i++) if (c.BuildingId[i] == tower) hp = c.BuildingHp01[i];
            Check("cliff melee", hp >= 0.999f, $"tower on top at {hp * 100f:F0} % after 20 game seconds with a golem at the cliff foot");
        }

        // ---------- idle words: everything that stands idle says why ----------

        IEnumerator IdleWords()
        {
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = item, count = 300 }, "give");
            // A camp with no trees, a tower with no ammo, a sawmill with no wood, and units with nothing to do.
            Send(new PlaceBuilding { kind = "lumber_camp", pos = new Vector2(8f, 0f) }, "camp");
            Send(new PlaceBuilding { kind = "arrow_tower", pos = new Vector2(-8f, 0f) }, "tower");
            Send(new PlaceBuilding { kind = "sawmill", pos = new Vector2(0f, 8f) }, "sawmill");
            Send(new DebugSpawnUnit { kind = "archer", pos = new Vector2(4f, -6f), count = 1 }, "unit");
            yield return new WaitForSeconds(4f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("idle words", false, "no HollowtideUI in the scene"); yield break; }
            // The UI's state can lag the sim by a refresh (second run: the tower was idle in the sim and silent in the UI): asked
            // again each frame for up to 3 s before it counts as silent.
            float askUntil = Time.time + 3f;
            while (Time.time < askUntil && !AllSay(hud)) yield return null;
            var c = Cur; int idle = 0, said = 0; string silent = "";
            var names = runner.Sim.BuildingNames;
            for (int i = 0; i < c.BuildingCount; i++)
            {
                if (c.BuildingIdle[i] == 0) continue;
                idle++;
                var words = hud.WhyIdle(c.BuildingId[i]);
                string kind = c.BuildingKind[i] >= 0 && c.BuildingKind[i] < names.Count ? names[c.BuildingKind[i]] : "?";
                if (!string.IsNullOrEmpty(words)) { said++; Debug.Log($"parade {scene} idle {kind}: \"{words}\""); }
                else if (silent.Length == 0) silent = $", {kind} says nothing";
            }
            var u = c.Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.Alive[s] || u.Idle[s] == 0) continue;
                idle++;
                int id = SimIds.Unit(s, u.Generation[s]);
                var words = hud.WhyIdle(id);
                if (!string.IsNullOrEmpty(words)) { said++; Debug.Log($"parade {scene} idle unit {s}: \"{words}\""); }
                else if (silent.Length == 0) silent = $", unit {s} says nothing";
            }
            Check("idle words", idle > 0 && said == idle, $"{said} of {idle} idle things say why{silent}");
        }

        bool AllSay(HollowtideUI hud)
        {
            var c = Cur;
            for (int i = 0; i < c.BuildingCount; i++) if (c.BuildingIdle[i] != 0 && string.IsNullOrEmpty(hud.WhyIdle(c.BuildingId[i]))) return false;
            var u = c.Units;
            for (int s = 0; s < u.High; s++) if (u.Alive[s] && u.Idle[s] != 0 && string.IsNullOrEmpty(hud.WhyIdle(SimIds.Unit(s, u.Generation[s])))) return false;
            return true;
        }

        // ---------- every unit kind: a weapon in its hand, standing and fighting ----------

        IEnumerator UnitHands()
        {
            var unitNames = new[] { "archer", "knight", "pyromancer" };
            for (int i = 0; i < unitNames.Length; i++) Send(new DebugSpawnUnit { kind = unitNames[i], pos = new Vector2(-6f + i * 6f, -6f), count = 1 }, "unit " + unitNames[i]);
            yield return new WaitForSeconds(2f);
            UnitHandsNow("standing", false);
            // Fighting (the ninth run judged the clip name a bad signal): the sim's own unit state says when a unit attacks
            // (Hollowtide.Core.UnitState.Attacking); at that moment the screen must play its attack and hold its set. A husk beside each unit, 20 s.
            for (int i = 0; i < unitNames.Length; i++) Spawn("husk", -6f + i * 6f, -3f, 1, 1f);
            // The knight is melee: the archer and the pyromancer shot its husk dead before it got there (tenth run). Two shield
            // husks (200 health each) right at it, so it has something to swing at.
            Spawn("shield_husk", 0f, -4.5f, 2, 1f);   // the knight stands at (0, -6)
            fought.Clear(); attackSince.Clear();
            for (float t = 0f; t < 20f && fought.Count < unitNames.Length; t += Time.deltaTime) { UnitHandsNow("fighting", true); yield return null; }
            foreach (var n in unitNames) if (!fought.Contains(n)) Check($"hand {n} fighting", false, "the sim never put it in its attack state within 20 s");
            // Burning (13 Nov): a unit set burning by the sim (DebugBurnUnit, sim c317db1; a dragon's breath missed them twice), and
            // flames must show on it while the sim says it burns.
            int burnId = 0; var bu = Cur.Units;
            for (int s = 0; s < bu.High && burnId == 0; s++) if (bu.Alive[s]) burnId = SimIds.Unit(s, bu.Generation[s]);
            runner.Ask(() => runner.Sim is RealSim real ? real.DebugBurnUnit(burnId, 6f) : "no sim", r => { if (!"ok".Equals(r)) Debug.Log($"parade {scene} burn: {r}"); });
            bool burning = false, flames = false;
            for (float t = 0f; t < 5f && !flames; t += Time.deltaTime)
            {
                var uu = Cur.Units; burning = false;
                for (int s = 0; s < uu.High; s++) if (uu.Alive[s] && (uu.Effects[s] & 1) != 0) burning = true;
                yield return null;
                if (burning && UnitLook.BurningShown > 0) flames = true;
            }
            Check("burning unit flames", flames, flames ? $"{UnitLook.BurningShown} burning units drawn with flames" : burning ? $"the sim says a unit burns, no flames drawn (hidden by fog {UnitLook.BurningHidden}, no marks {UnitLook.BurningNoMarks}, no body box {UnitLook.BurningNoBox})" : "no unit burning within 5 s of DebugBurnUnit");
        }

        // The hand table for units (12 Nov): what each kind holds, the whole set and nothing more.
        static string[] UnitWants(string name) => name switch
        {
            "archer" => new[] { "2H_Crossbow" },
            "pyromancer" => new[] { "2H_Staff" },
            _ => new[] { "1H_Sword", "Round_Shield" },
        };
        readonly HashSet<string> fought = new HashSet<string>();
        readonly Dictionary<string, float> attackSince = new Dictionary<string, float>();

        void UnitHandsNow(string state, bool attacking)
        {
            var looks = WorldGame.Current.Units; var u = Cur.Units;
            var seen = new HashSet<int>();
            for (int s = 0; s < u.High; s++)
            {
                if (!u.Alive[s]) continue;
                var unit = looks.At(s);
                if (unit == null || !seen.Add(unit.Kind)) continue;
                if (attacking && (fought.Contains(unit.Name) || u.State[s] != UnitLook.Attacking)) { if (attacking && u.State[s] != UnitLook.Attacking) attackSince.Remove(unit.Name); continue; }
                // Read 0.15 s into the attack state, so the draw has had its frames whichever runs first.
                if (attacking) { if (!attackSince.TryGetValue(unit.Name, out var since)) { attackSince[unit.Name] = Time.time; continue; } if (Time.time - since < 0.15f) continue; }
                var held = new SortedSet<string>(Held(unit.Model));
                var want = new SortedSet<string>(UnitWants(unit.Name));
                if (attacking)
                {
                    fought.Add(unit.Name);
                    // One frame after the sim says attack, the screen plays an attack (the archer: shoot, reload, aim, or "" right
                    // at a shot), never idle or walk.
                    bool attackClip = unit.Playing != Clips.Idle && unit.Playing != Clips.WalkA;
                    Check($"attack {unit.Name} fighting", attackClip, $"sim state attack, screen plays {(unit.Playing == "" ? "a shot" : unit.Playing)}");
                }
                Check($"hand {unit.Name} {state}", held.SetEquals(want), $"clip {unit.Playing}, holds {(held.Count == 0 ? "nothing" : string.Join(", ", held))}, wants {string.Join(", ", want)}");
            }
            if (!attacking && seen.Count == 0) Check("hand units " + state, false, "no unit is drawn");
        }

        // ---------- the guided start: the step's place is marked, its thing pointed at, and only that place accepted ----------

        IEnumerator Guided()
        {
            bool started = false;
            // Started the way the start menu's "Guided start" entry does (12 Nov): "guided:" with no id, which must land on the
            // first guided game, guided-wood, at its first step (Step is an index, 0 is the first).
            ui.StartGame("guided:", () => started = true);
            yield return WaitFor(() => started, 10f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.TutActive, 10f);
            Check("guided start", Cur != null && Cur.TutActive && Cur.TutGameId == "guided-wood" && Cur.TutStep == 0, $"menu \"guided:\" gave guided game {Cur?.TutGameId}, step {Cur?.TutStep} of {Cur?.TutSteps} (wants guided-wood, step 0)");
            // The steps are free (12 Nov): holding a lumber camp beside trees, the trees in its reach blink, and a camp at any
            // trees is not refused for the guided game's sake (guided_spot is gone).
            UiNode wood = null;
            foreach (var n in ui.State.nodes) if (n.kind == "woods" && n.remaining > 0 && (wood == null || (n.pos - ui.State.hearthfire.pos).sqrMagnitude < (wood.pos - ui.State.hearthfire.pos).sqrMagnitude)) wood = n;
            if (wood == null) { Check("guided blink", false, "no trees on the map"); yield break; }
            var at = wood.pos + new Vector2(3f, 0f);
            Send(new DebugRevealAll { on = true }, "reveal");
            WorldGame.LookAt = wood.pos; WorldGame.LookDistance = 16f;
            yield return new WaitForSeconds(0.5f);
            for (int f = 0; f < 4; f++) { WorkReach.Hold(at, 8f, true); yield return null; }
            int lit = WorldGame.TreesBlinking;
            WorkReach.Drop(); yield return null; yield return null;
            Check("guided blink", lit > 0 && WorldGame.TreesBlinking == 0, $"{lit} trees blinking while a camp is held 3 m from trees, {WorldGame.TreesBlinking} after it is put down");
            foreach (var item in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = item, count = 200 }, "give");
            string reason = null; bool answered = false;
            ui.Send(new PlaceBuilding { kind = "lumber_camp", pos = at }, r => { answered = true; reason = r.ok ? "accepted" : r.reason; });
            yield return WaitFor(() => answered, 3f);
            Check("guided free", reason != "guided_spot", $"a lumber camp at trees of his choosing: {reason ?? "no answer"} (anything but guided_spot)");
            if (Cur.TutLookAt != 0) Check("guided arrow", GuideMarks.ArrowOn == Cur.TutLookAt, $"arrow on {GuideMarks.ArrowOn}, the step looks at {Cur.TutLookAt}");
        }

        // ---------- the player's path: the start menu's Play to a running game (the sweep of 13 Nov: only guided went through the menu) ----------

        IEnumerator PlayFromMenu()
        {
            // A check run never touches his saved game (SaveSlot is off for -mute and -map launches); said, not assumed.
            Check("save off", !SaveSlot.Enabled, $"save slot {(SaveSlot.Enabled ? "ON: this run could clear his game" : "off for this run")}");
            if (SaveSlot.Enabled) yield break;
            bool started = false;
            ui.StartGame("play", () => started = true);
            yield return WaitFor(() => started, 15f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.Tick > 0, 15f);
            string want = GameMaps.Play;   // "maps/mountain-hold", as RestartOnMap writes it
            Check("play start", started && runner.MapName == want && !UiGameBridge.MenuUp && Cur != null && !Cur.TutActive,
                $"menu \"play\" gave map {runner.MapName} (wants {want}), menu {(UiGameBridge.MenuUp ? "still up" : "down")}, guided {(Cur != null && Cur.TutActive ? "on" : "off")}");
            // A few seconds of the real game on the real map: the hero drawn, the clock running, nothing thrown.
            int t0 = Cur.Tick;
            yield return new WaitForSeconds(4f);
            Check("play runs", Cur.Tick > t0 && WorldGame.Current.Hero != null && WorldGame.Current.Hero.Model != null, $"ticks {t0} to {Cur.Tick}, hero {(WorldGame.Current.Hero?.Model != null ? "drawn" : "missing")}");
        }

        // ---------- the replay viewer: a recorded bot game, played, jumped back and forward, the same game at the end (13 Nov) ----------

        IEnumerator ReplayScene()
        {
            Check("save off", !SaveSlot.Enabled, $"save slot {(SaveSlot.Enabled ? "ON" : "off for this run")}");
            var games = ReplayStore.All();
            var pick = games.Find(g => ReplayStore.NotPlayable(g.meta) == null);
            Check("replay found", pick.meta != null, $"{games.Count} recorded games, {(pick.meta != null ? "playing " + pick.meta.id : "none playable on sim " + ReplayStore.SimCommit)}");
            if (pick.meta == null) yield break;
            var m = pick.meta;
            bool started = false;
            ui.StartReplay(m.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            Check("replay start", ui.ReplayOn && Cur.Tick <= 1 && runner.MapName == m.map, $"on {runner.MapName} at tick {Cur?.Tick}, replay {(ui.ReplayOn ? "on" : "off")}");
            // Plays at 10 for 2 s: the clock moves fast.
            int t0 = Cur.Tick;
            ui.ReplayControl(new UiReplayCommand { play = true, speed = 10 });
            yield return new WaitForSeconds(2f);
            Check("replay plays", Cur.Tick - t0 > 200, $"ticks {t0} to {Cur.Tick} in 2 s at speed 10");
            // Forward to the middle, back to a quarter, then to the end: each lands on its tick.
            foreach (int target in new[] { m.ticks / 2, m.ticks / 4, m.ticks })
            {
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = target });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 60f);
                yield return null; yield return null;
                Check($"replay seek {target}", Mathf.Abs(Cur.Tick - target) <= 1, $"asked tick {target}, at {Cur.Tick}");
            }
            // The same game: the state at the end is the recorded one.
            string hash = null; bool asked = false;
            runner.Ask(() => runner.Sim is RealSim real ? real.StateHash() : "no sim", r => { hash = r as string; asked = true; });
            yield return WaitFor(() => asked, 5f);
            Check("replay exact", hash == m.hash, $"end hash {hash}, recorded {m.hash}, after jumps forward and back");
            bool left = false;
            ui.LeaveReplay(() => left = true);
            yield return WaitFor(() => left, 5f);
            Check("replay leave", !ui.ReplayOn && UiGameBridge.MenuUp, $"replay {(ui.ReplayOn ? "still on" : "off")}, menu {(UiGameBridge.MenuUp ? "up" : "down")}");
        }

        // ---------- a tournament record (event sourced) played from its commands: only on an exact build, ends on the record's hash ----------

        // Day music in turns (13 Nov, Yassine: more day music of the same kind): the day music row plays one of its tracks; when
        // that track ends a different one starts. The end is forced (SoundPlayer.EndTrack) so the check does not wait minutes.
        IEnumerator MusicScene()
        {
            var sounds = WorldGame.Sounds;
            if (sounds == null) { Check("music", false, "no sound player"); yield break; }
            string row = null, first = null; int played = 0, tracks = 0;
            yield return WaitFor(() => (row = sounds.MusicNow(out first, out played, out tracks)) != null, 20f);
            if (row == null) { Check("music plays", false, "no music row playing within 20 s of the day"); yield break; }
            Check("music plays", true, $"{row} plays {first}, {tracks} tracks in the row");
            if (tracks < 2) { Check("second track", false, $"{row} has {tracks} clip; the row needs a list of clips"); yield break; }
            int before = played;
            sounds.EndTrack();
            string next = null;
            yield return WaitFor(() => sounds.MusicNow(out next, out played, out _) != null && played > before, 3f);
            Check("second track", played > before && next != null && next != first, $"after {first} ended: {next ?? "nothing"} (track {played})");
        }

        // The screen guard (13 Nov, Yassine: "at each resize it should check the resolution and fix it"). parade.sh opens this scene
        // with graphics, in a 960 x 540 window behind the others (never fullscreen: it would cover his screen). Checks: the first
        // frame drew at the size asked; then, guard on and told the display is only 800 x 450 (FrameCap.TestDisplay; macOS is
        // never asked for a size the display does not have), the 960 x 540 window is fixed to fit within 3 s with a fix logged;
        // then a window that fits is left alone.
        IEnumerator ScreenScene()
        {
            int askW = ArgInt("-screen-width"), askH = ArgInt("-screen-height");
            Check("first frame size", FrameCap.FirstW == askW && FrameCap.FirstH == askH && !FrameCap.FirstFull,
                $"first frame {FrameCap.FirstW} x {FrameCap.FirstH} fullscreen {FrameCap.FirstFull}, asked {askW} x {askH} window");
            const int tw = 800, th = 450;
            FrameCap.TestDisplay = new Vector2Int(tw, th);
            FrameCap.GuardInScripted = true;
            int fixesBefore = FrameCap.Fixes;
            yield return WaitFor(() => FrameCap.Fixes > fixesBefore && Screen.width <= tw && Screen.height <= th, 3f);
            Check("too big window fixed", Screen.width <= tw && Screen.height <= th && !Screen.fullScreen && FrameCap.Fixes > fixesBefore,
                $"window {askW} x {askH} on a stand-in display {tw} x {th}: now {Screen.width} x {Screen.height} fullscreen {Screen.fullScreen}, {FrameCap.Fixes - fixesBefore} fixes");
            int fixesAfter = FrameCap.Fixes;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null;
            Check("right size left alone", FrameCap.Fixes == fixesAfter, $"{FrameCap.Fixes - fixesAfter} more fixes on a window that fits");
            FrameCap.GuardInScripted = false;
            FrameCap.TestDisplay = null;
        }

        static int ArgInt(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name && int.TryParse(args[i + 1], out var v)) return v;
            return -1;
        }

        IEnumerator RecordScene()
        {
            var records = ReplayStore.Records();
            Check("records found", records.Count > 0, $"{records.Count} records installed, exact build {ReplayStore.ExactBuild}");
            if (records.Count == 0) yield break;
            if (!ReplayStore.ExactBuild)
            {
                // Mono: every record greyed with its reason, none playable.
                int greyed = 0; foreach (var e in ui.Replays) if (e.id.StartsWith("rec:") && !e.playable) greyed++;
                Check("records greyed on Mono", greyed == records.Count, $"{greyed} of {records.Count} greyed: {ReplayStore.RecordNotPlayable(records[0])}");
                yield break;
            }
            // The shortest record, so the check plays a whole game quickly.
            var r = records.OrderBy(x => x.ticks).First();
            Check("record playable", ReplayStore.RecordNotPlayable(r) == null, $"{r.id}: {ReplayStore.RecordNotPlayable(r) ?? "playable"}, {r.ticks} ticks, sim {r.sim}, end hash {r.hash ?? "not in the index"}");
            bool started = false;
            ui.StartReplay("rec:" + r.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 30f);
            int end = ui.Replay.ticks;
            // Through the checkpoints: jump to the middle, back to a quarter, then to the end.
            foreach (int target in new[] { end / 2, end / 4, end })
            {
                float asked = Time.realtimeSinceStartup;
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = target });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 120f);
                yield return null; yield return null;
                Check($"record seek {target}", Mathf.Abs(Cur.Tick - target) <= 1, $"asked tick {target}, at {Cur.Tick}, in {(Time.realtimeSinceStartup - asked):F1} s");
            }
            string hash = null; bool asked2 = false;
            runner.Ask(() => runner.Sim is RealSim real ? real.StateHash() : "no sim", h => { hash = h as string; asked2 = true; });
            yield return WaitFor(() => asked2, 5f);
            Check("record exact", r.hash == null ? hash != null : hash == r.hash, $"end hash {hash}, the record's {r.hash ?? "(not given: only logged)"}, at tick {Cur.Tick}");
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }

        // ---------- a tournament film played like a video (13 Nov): start, 10 times, jumps land at once, the world drawn, leave ----------

        IEnumerator FilmScene()
        {
            Check("save off", !SaveSlot.Enabled, $"save slot {(SaveSlot.Enabled ? "ON" : "off for this run")}");
            var films = ReplayStore.Films();
            var pick = films.Find(f => ReplayStore.FilmNotPlayable(f) == null);
            Check("film found", pick != null, $"{films.Count} films, {(pick != null ? "playing " + pick.id : films.Count > 0 ? "none playable: " + ReplayStore.FilmNotPlayable(films[0]) : "none installed")}");
            if (pick == null) yield break;
            bool started = false;
            ui.StartReplay("film:" + pick.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            var rp = ui.Replay;
            Check("film start", ui.ReplayOn && runner.Sim is FilmSource && rp != null && rp.ticks > 0, $"on {runner.MapName}, {rp?.ticks} ticks, source {runner.Sim?.GetType().Name}");
            int t0 = Cur.Tick;
            ui.ReplayControl(new UiReplayCommand { play = true, speed = 10 });
            yield return new WaitForSeconds(2f);
            Check("film plays", Cur.Tick - t0 > 200, $"ticks {t0} to {Cur.Tick} in 2 s at speed 10");
            foreach (int target in new[] { rp.ticks / 2, rp.ticks / 4, rp.ticks - 1 })
            {
                float asked = Time.realtimeSinceStartup;
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = target });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 10f);
                yield return null; yield return null;
                // A film frame every few ticks: the shown tick is the frame at or before the one asked.
                Check($"film seek {target}", Cur.Tick <= target && target - Cur.Tick <= 8, $"asked tick {target}, at {Cur.Tick}, in {(Time.realtimeSinceStartup - asked) * 1000f:F0} ms");
            }
            int alive = 0; var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i]) alive++;
            Check("film drawn", Cur.BuildingCount > 0, $"{Cur.BuildingCount} buildings, {alive} enemies, hero at ({Cur.HeroX:F0}, {Cur.HeroY:F0}) at tick {Cur.Tick}");
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
            Check("film leave", !ui.ReplayOn && UiGameBridge.MenuUp, $"replay {(ui.ReplayOn ? "still on" : "off")}, menu {(UiGameBridge.MenuUp ? "up" : "down")}");
        }

        // ---------- what a frame costs on a big night base at 3 times speed (13 Nov, design): the last night of a recorded game ----------

        IEnumerator NightFrame()
        {
            var games = ReplayStore.All();
            var pick = games.Find(g => ReplayStore.NotPlayable(g.meta) == null && g.meta.map == "maps/valley");
            if (pick.meta == null) pick = games.Find(g => ReplayStore.NotPlayable(g.meta) == null);
            Check("night base found", pick.meta != null, $"{games.Count} recorded games, {(pick.meta != null ? pick.meta.id : "none playable")}");
            if (pick.meta == null) yield break;
            bool started = false;
            ui.StartReplay(pick.meta.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            // The start of its last night.
            int night = 0;
            foreach (var mk in ui.Replay.marks) if (mk.kind == "night") night = mk.tick;
            ui.ReplayControl(new UiReplayCommand { play = false, seekTick = night });
            yield return null;
            yield return WaitFor(() => !ui.Replay.seeking, 90f);
            ui.ReplayControl(new UiReplayCommand { play = true, speed = 3 });
            yield return new WaitForSeconds(2f);   // settle
            var frames = new List<float>(); int t0 = Cur.Tick;
            float tick = 0f, fill = 0f, refresh = 0f; int n = 0;
            for (float t = 0f; t < 10f; t += Time.unscaledDeltaTime)
            {
                frames.Add(Time.unscaledDeltaTime * 1000f);
                tick += runner.AvgTickMs; fill += runner.AvgFillMs; refresh += MainBoot.AvgRefreshMs; n++;
                yield return null;
            }
            frames.Sort();
            float avg = 0f; foreach (var f in frames) avg += f; avg /= Mathf.Max(1, frames.Count);
            int ticks = Cur.Tick - t0;
            Check("night frame", true, $"{pick.meta.id} night from tick {night}, 3x, {Cur.Units.High} unit slots: frame avg {avg:F1} ms, 95% {frames[(int)(frames.Count * 0.95f)]:F1} ms; per tick: sim {tick / n:F2} ms, snapshot fill {fill / n:F2} ms; UI state {refresh / n:F2} ms a frame; {ticks / 10f:F0} ticks a second (wants 60)");
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }

        // ---------- the frozen lake: across the ice through the gap only ----------

        IEnumerator Lake()
        {
            Send(new DebugSetSeason { season = "Winter" }, "winter");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank" }) Send(new DebugGive { item = item, count = 400 }, "give");
            // The fence across the lake along y = 0, a gap from x 11 to 13.
            Send(new PlaceWall { kind = "palisade", from = new Vector2(4f, 0f), to = new Vector2(11f, 0f) }, "fence west");
            Send(new PlaceWall { kind = "palisade", from = new Vector2(13f, 0f), to = new Vector2(20f, 0f) }, "fence east");
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(1f);
            Spawn("runner", 12f, 18f, 12, 1f);
            var lastY = new Dictionary<int, float>(); var crossings = new List<float>();
            float end = Time.time + 25f;
            while (Time.time < end)
            {
                yield return null;
                var e = Cur.Enemies;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.Alive[s]) continue;
                    int key = s * 100000 + e.Generation[s];
                    if (lastY.TryGetValue(key, out var y0) && y0 >= 0f && e.Y[s] < 0f) crossings.Add(e.X[s]);
                    lastY[key] = e.Y[s];
                }
            }
            int onIce = crossings.FindAll(x => x >= 4f && x <= 20f).Count;
            int throughGap = crossings.FindAll(x => x >= 10.5f && x <= 13.5f).Count;
            int throughFence = crossings.FindAll(x => (x >= 4f && x < 10.5f) || (x > 13.5f && x <= 20f)).Count;
            Check("lake crossing", onIce > 0, $"{crossings.Count} crossings of y 0, {onIce} over the lake");
            Check("lake fence", throughFence == 0 && throughGap == onIce, $"{throughGap} through the gap, {throughFence} through the fence");
        }
    }
}
