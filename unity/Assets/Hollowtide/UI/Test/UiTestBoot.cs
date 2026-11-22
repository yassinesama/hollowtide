using System.Collections;
using UnityEngine;

namespace Hollowtide.UI.Test
{
    // Starts the UI test scene: a high far camera, a sun, the fake game, coloured blocks for the
    // world, and the HollowtideUI prefab bound to the fake game.
    // Arrow keys pan, the wheel zooms, T skips to the next phase (day, dusk, night).
    // Start the built app with -uishots to take the review screenshots and quit.
    public class UiTestBoot : MonoBehaviour
    {
        public HollowtideUI ui;
        FakeGame game;
        Camera cam;
        Vector3 focus = new Vector3(0, 0, 6);
        float distance = 52f;

        // Stand-in content for the shot run (21 Nov, check B5c): in the game the bridge hands the screens items, words, node facts and
        // tips from the rules' one reading of content; this scene has no bridge, so it hands in a small fixed set of its own.
        static void HandTestContent(UiCatalog catalog)
        {
            foreach (var (id, name, hex, raw, fed) in new[]
            {
                ("wood", "wood", "#8b5a2b", true, false), ("stone", "stone", "#9a9a9a", true, false), ("iron_ore", "iron ore", "#7a5a4a", true, false),
                ("coal", "coal", "#2b2b2b", true, false), ("copper", "copper", "#c87533", true, false), ("plank", "planks", "#c8a165", false, false),
                ("block", "blocks", "#b0b0b0", false, false), ("iron", "iron", "#8c9aa8", false, false), ("arrow", "arrows", "#d8c27a", false, true),
                ("stone_arrow", "stone arrows", "#a8a8a8", false, true), ("iron_arrow", "iron arrows", "#7f8fa0", false, true),
                ("sharp_arrow", "sharp arrows", "#e0d090", false, true), ("fire_arrow", "fire arrows", "#e05020", false, true),
            })
                catalog.AddItem(id, name, hex, raw, false, fed);
            ContentData.HandWords(new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>
            {
                ["game"] = new System.Collections.Generic.Dictionary<string, string> { ["title"] = "Feed the Towers" },
            }, new[] { "game" });
            NodePlan.Hand(new[] { "woods" }, new[] { new System.Collections.Generic.KeyValuePair<string, string>("woods", "wood"), new System.Collections.Generic.KeyValuePair<string, string>("quarry", "stone") });
            WoodPay.StandIns(new[] { ("stone", "block") });
            LoadingCover.HandTips(new[] { "Towers eat what the belt brings them." });
            catalog.towerVs["arrow_tower"] = new System.Collections.Generic.Dictionary<string, double> { ["swarm"] = 1.5, ["flyer"] = 2, ["armoured"] = 0.25, ["caster"] = 1 };
            catalog.towerVs["ballista_mast"] = new System.Collections.Generic.Dictionary<string, double> { ["swarm"] = 0.5, ["flyer"] = 1, ["armoured"] = 2, ["caster"] = 1 };
            catalog.piercesDome.Add("ballista_mast");
            catalog.feedVs["arrow_tower"] = new System.Collections.Generic.List<(string, System.Collections.Generic.Dictionary<string, double>)>
            {
                ("arrow", null), ("stone_arrow", new System.Collections.Generic.Dictionary<string, double> { ["swarm"] = 1.5, ["flyer"] = 2, ["armoured"] = 1.5, ["caster"] = 1 }),
            };
            // The kind traits, as the bridge builds them from the rules' Catalog, with each monster's and building's words from its row.
            KindTraits T(string role = null, string shape = null, string placement = null, bool front = false, bool gate = false, bool overflow = false, bool makesUnits = false, string node = null)
                => KindTraits.Of(role, shape, placement, front, gate, false, overflow, false, makesUnits, node != null ? new[] { node } : null);
            KindTraits W(KindTraits t, string name, string plural = null, string colour = null, string counter = null, string special = null)
            {
                t.displayName = name; t.plural = plural; t.colour = colour; t.counter = counter; t.specialName = special;
                return t;
            }
            var palisade = T();
            palisade.passives.Add(("Controls/climb", "Runners cannot climb it"));
            var traits = new System.Collections.Generic.Dictionary<string, KindTraits>
            {
                ["runner"] = W(T(), "Runner", "runners", "#b04040"), ["bone_archer"] = W(T(), "Bone archer", "bone archers", "#d0c8a0"),
                ["golem"] = W(T(), "Golem", "golems", "#707a80", "Slow and hard: stone arrows"), ["carrion_kite"] = W(T(), "Carrion kite", "carrion kites", "#5a4a6a"),
                ["necromancer"] = W(T(), "Necromancer", "necromancers", "#402a50"), ["dragon"] = W(T(), "Dragon", "dragons", "#c04020", special: "Fire breath"),
                ["palisade"] = palisade,
                ["belt"] = T(shape: "belt"), ["belt_water"] = T(shape: "belt", placement: "water"), ["belt_junction"] = T(role: "merge", shape: "junction"),
                ["belt_overflow"] = T(role: "merge", shape: "junction", front: true, overflow: true), ["unloader"] = T(role: "unloader"),
                ["storehouse"] = T(role: "storehouse"), ["barracks"] = T(role: "barracks", makesUnits: true),
                ["lumber_camp"] = T(role: "extractor", node: "woods"), ["mine"] = T(role: "extractor", node: "quarry"),
                ["arrow_tower"] = W(T(role: "tower"), "Arrow tower", counter: "Fast arrows for swarms and flyers"), ["ballista_mast"] = W(T(role: "tower"), "Ballista mast"), ["catapult"] = T(role: "tower"), ["tesla_tower"] = T(role: "tower"),
                ["sawmill"] = T(role: "refiner"), ["mason"] = T(role: "refiner"), ["forge"] = T(role: "refiner"), ["combiner"] = T(role: "refiner"),
                ["stake_trap"] = T(role: "trap", shape: "trap"),
            };
            ContentData.HandTraits(traits);
            // Monsters: their class and flying (as the rules' Catalog), after their words are in (AddEnemy reads the plural and colour).
            foreach (var (id, cls, flies) in new[] { ("runner", "swarm", false), ("bone_archer", "swarm", false), ("golem", "armoured", false), ("carrion_kite", "flyer", true), ("necromancer", "caster", false), ("dragon", "flyer", true) })
            {
                catalog.AddEnemy(id, cls);
                catalog.bookEnemies[id] = new UiBookEnemy { kind = id, name = id, flies = flies, boss = id == "dragon" };
                if (id == "dragon") catalog.bosses.Add(id);
            }
        }

        void Awake()
        {
            var catalog = HollowtideCatalog.Create();
            catalog.LoadBar(TestBar.Entries(), TestBar.Groups());   // the game's bar comes from content through the bridge (17 Nov)
            catalog.techs = TestTech.Rows();   // the game's techs come from content/tech.json through the bridge
            HandTestContent(catalog);
            // The fake rows carry no price or words: give each a small one, so the hover card shows its real shape (19 Nov).
            foreach (var r in catalog.rows)
            {
                if (r.mode == PlaceMode.Dismantle || r.mode == PlaceMode.Repair || r.mode == PlaceMode.Stamp) continue;
                if (r.cost.Count == 0) { r.cost["wood"] = 10 * Mathf.Max(1, r.level); if (r.level >= 2) r.cost["stone"] = 5 * r.level; }
                if (string.IsNullOrEmpty(r.hint)) r.hint = r.label + ": what it does, in one line from content.";
            }
            // UI_MAX_RING=0 shows the bar as the first playable has it.
            if (int.TryParse(System.Environment.GetEnvironmentVariable("UI_MAX_RING"), out int ring)) catalog.maxRing = ring;
            game = new FakeGame(catalog);

            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 40f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.08f);
            PlaceCamera();

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, 35f, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

            // One "is this spot seen" test for the bodies and the signs, as the real game does with
            // the shared test in World/Core. Here: everything south of y 32 is seen.
            System.Func<Vector2, bool> seen = p => p.y < 32f;
            var world = new GameObject("TestWorld").AddComponent<TestWorldView>();
            world.game = game; world.catalog = catalog; world.IsSeen = seen;

            if (ui == null) ui = FindAnyObjectByType<HollowtideUI>();
            if (ui == null) ui = new GameObject("HollowtideUI").AddComponent<HollowtideUI>();
            ui.worldCamera = cam;
            ui.IsSeen = seen;
            ui.EnemyHealthBars = true;
            ui.Bind(game, catalog);
            ui.OnPlayAgain = () => Debug.Log("[fake game] play again pressed");
            ui.OnMinimapGo = p => focus = new Vector3(p.x, 0, p.y);   // a minimap tap (or a shot step) moves the camera
            ui.MakeWallLook = FakeWallLook;   // the real game hands WorldGame.MakeWallLook

            bool touchRun = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-touch") >= 0;
            foreach (var arg in System.Environment.GetCommandLineArgs())
                if (arg == "-uishots") StartCoroutine(touchRun ? TouchShots() : Shots());
        }

        // A stand in for the world's wall pieces: one post a metre, brown for wood, grey for stone, a
        // dark arch for a gate, so the shots show the ghost laying real pieces under its tint.
        static GameObject FakeWallLook(string kind, Vector3 a, Vector3 b, Transform parent)
        {
            var holder = new GameObject("fake wall " + kind).transform;
            holder.SetParent(parent, false);
            bool gate = kind.StartsWith("gate");
            var col = kind.Contains("stone") ? new Color(0.6f, 0.6f, 0.62f) : gate ? new Color(0.3f, 0.2f, 0.12f) : new Color(0.55f, 0.36f, 0.2f);
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len));
            for (int i = 0; i < n; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.transform.SetParent(holder, false);
                p.transform.position = Vector3.Lerp(a, b, (i + 0.5f) / n) + Vector3.up * 0.5f;
                p.transform.localScale = new Vector3(0.6f, gate ? 1.4f : 1f, 0.6f);
                // The cube's default material is stripped from the build (it shows magenta): the ghost's own shader.
                var sh = Shader.Find("Hollowtide/Glow");
                var m = sh != null ? new Material(sh) : p.GetComponent<Renderer>().material;
                m.SetColor("_BaseColor", col); m.color = col;
                p.GetComponent<Renderer>().sharedMaterial = m;
            }
            return holder.gameObject;
        }

        void PlaceCamera()
        {
            cam.transform.position = focus + new Vector3(0, Mathf.Sin(58f * Mathf.Deg2Rad), -Mathf.Cos(58f * Mathf.Deg2Rad)) * distance;
            cam.transform.LookAt(focus);
        }

        void Update()
        {
            var move = new Vector3((Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0), 0,
                                   (Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) ? 1 : 0));
            focus += move * Time.deltaTime * distance * 0.6f;
            distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * 2f, 15f, 90f);
            if (Input.GetKeyDown(KeyCode.T)) game.State.clock.secondsLeftInPhase = 0.01f;
            PlaceCamera();
            game.Tick(Time.deltaTime);
        }

        // ----- the scripted screenshot run -----

        Vector2 ToScreen(Vector2 sim) { var p = cam.WorldToScreenPoint(Ghost.Ground(sim)); return new Vector2(p.x, p.y); }

        void Mouse(Vector2 sim, bool down = false, bool held = false, bool up = false, bool right = false)
            => ui.ScriptedInput = new UiInput { mouse = ToScreen(sim), leftDown = down, leftHeld = held, leftUp = up, rightDown = right };

        IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
                // A click lasts one frame, like a real one; the button stays held.
                if (ui.ScriptedInput.HasValue) { var inp = ui.ScriptedInput.Value; inp.leftDown = false; inp.rightDown = false; inp.leftUp = false; inp.attackKey = false; inp.numberKey = 0; inp.cancel = false; inp.home = false; inp.recall = false; inp.findHero = false; ui.ScriptedInput = inp; }
            }
        }

        // 20d to 20j. Units you can command (10 Nov): hero and units together, double click, saved
        // groups, a sword over an enemy, attack-move with A. The log says every command sent.
        IEnumerator UnitOrderShots(string dir)
        {
            var s = game.State;
            var heroStart = s.hero.pos;
            var u0 = s.units[0];
            // Shift click on a unit with nothing selected: the hero and that unit.
            ui.ScriptedInput = new UiInput { mouse = ToScreen(u0.pos), leftDown = true, shift = true };
            yield return Frames(3);
            Debug.Log("ui shot: shift click, selected " + ui.SelectionWords);
            yield return Shot(dir, "ui-20d-hero-and-unit.png");
            var to = u0.pos + new Vector2(-4f, 3f);
            Mouse(to, right: true);
            yield return Frames(2);
            Mouse(to);
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: group move, unit at " + s.units[0].pos + ", hero heads to " + (s.hero.hasMoveTo ? s.hero.moveTo.ToString() : "nowhere") + " (asked " + to + ")");
            yield return Shot(dir, "ui-20e-group-moved.png");

            // Ctrl 1 keeps it, Escape lets go, 1 takes it back: a chip "1  2" at the bottom.
            ui.ScriptedInput = new UiInput { mouse = ToScreen(to), numberKey = 1, groupSave = true };
            yield return Frames(2);
            ui.ClearGroup();
            ui.Select(0);
            Mouse(to);
            yield return Frames(2);
            ui.ScriptedInput = new UiInput { mouse = ToScreen(to), numberKey = 1 };
            yield return Frames(3);
            Debug.Log("ui shot: group 1 holds " + ui.SavedCount(1) + ", after 1 selected " + ui.SelectionWords + ", speed " + s.clock.speed);
            yield return Shot(dir, "ui-20f-group-chip.png");

            // Double click on a unit: every one of its kind on the screen.
            ui.ClearGroup();
            ui.Select(0);
            var kind = s.units[0].kind;
            Mouse(s.units[0].pos, down: true);
            yield return Frames(2);
            Mouse(s.units[0].pos, down: true);
            yield return Frames(3);
            int same = 0;
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].kind == kind) same++;
            Debug.Log("ui shot: double click on a " + kind + ", " + same + " of that kind, selected " + ui.SelectionWords);
            yield return Shot(dir, "ui-20g-double-click.png");

            // An enemy near them: a sword over it, a click attacks it.
            var foe = s.units[0].pos + new Vector2(5f, 0f);
            game.AddEnemy("runner", foe, 30, 30);
            Mouse(foe);
            yield return Frames(3);
            Debug.Log("ui shot: over the enemy, sword " + ui.SwordKind);
            yield return Shot(dir, "ui-20h-attack-sword.png");
            Mouse(foe, down: true);
            yield return Frames(1);
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: after the attack click, selected " + ui.SelectionWords);

            // 20h2. The hero driven the way Yassine plays (13 Nov): nothing selected, a right click on the enemy attacks it
            // with the hero (AttackTarget with his id), never a HeroMove to the ground under it; the sword shows first and
            // the enemy gets a ring. Then the same with the hero clicked on (selected).
            {
                int foeId = 0;
                for (int i = 0; i < s.enemyCount; i++) if ((s.enemies[i].pos - foe).sqrMagnitude < 0.01f) foeId = s.enemies[i].id;
                var heroWrong = new System.Text.StringBuilder();
                for (int pass = 0; pass < 2; pass++)
                {
                    string name = pass == 0 ? "nothing selected" : "hero selected";
                    ui.ClearGroup(); ui.Select(0);
                    if (pass == 1) { Mouse(s.hero.pos, down: true); yield return Frames(2); }
                    Mouse(foe); yield return Frames(3);
                    int swordBefore = ui.SwordKind;
                    int sentBefore = game.Sent.Count;
                    Mouse(foe, right: true); yield return Frames(2);
                    Mouse(foe); yield return Frames(1);
                    bool attacked = false, walked = false;
                    for (int i = sentBefore; i < game.Sent.Count; i++)
                    {
                        if (game.Sent[i] is AttackTarget at && at.enemyId == foeId && at.ids.Contains(FakeGame.HeroId)) attacked = true;
                        if (game.Sent[i] is HeroMove) walked = true;
                    }
                    Debug.Log("ui shot: hero right click on the enemy, " + name + ": sword " + swordBefore + ", attack " + attacked + ", walk " + walked + ", selected " + ui.SelectionWords);
                    if (pass == 0) yield return Shot(dir, "ui-20h2-hero-attacks.png");
                    if (swordBefore != 1) heroWrong.Append("ui-20h2 (" + name + "): no sword over the enemy before the right click\n");
                    if (!attacked) heroWrong.Append("ui-20h2 (" + name + "): the right click on the enemy sent no AttackTarget with the hero's id\n");
                    if (walked) heroWrong.Append("ui-20h2 (" + name + "): the right click on the enemy sent a HeroMove\n");
                }
                if (heroWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), heroWrong.ToString());
            }

            // A arms the attack-move: crossed swords. Escape lets go and keeps the selection.
            var far = s.units[0].pos + new Vector2(0f, 8f);
            ui.ScriptedInput = new UiInput { mouse = ToScreen(far), attackKey = true };
            yield return Frames(3);
            Debug.Log("ui shot: A pressed, armed " + ui.AttackMoveArmed + ", sword " + ui.SwordKind);
            yield return Shot(dir, "ui-20i-attack-move-armed.png");
            ui.ScriptedInput = new UiInput { mouse = ToScreen(far), cancel = true };
            yield return Frames(2);
            Debug.Log("ui shot: Escape, armed " + ui.AttackMoveArmed + ", selected " + ui.SelectionWords);
            ui.ScriptedInput = new UiInput { mouse = ToScreen(far), attackKey = true };
            yield return Frames(2);
            Mouse(far, down: true);
            yield return Frames(1);
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: attack-move sent, armed " + ui.AttackMoveArmed + ", unit at " + s.units[0].pos + " (asked " + far + ")");
            yield return Shot(dir, "ui-20j-attack-moved.png");

            // 20l. Dismiss on a unit's card: the first click arms ("Click again"), the second sends it.
            ui.ClearGroup();
            ui.Select(s.units[0].id, true);
            yield return Frames(2);
            Press("dismantle");
            yield return Frames(2);
            yield return Shot(dir, "ui-20l-dismiss-armed.png");
            int before20l = s.unitCount;
            Press("dismantle");
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: dismissed, units " + before20l + " to " + s.unitCount);

            // 20m. Recall: Shift+H counts down on the hero panel; H with the hero off the map says to recall him.
            ui.Select(0);
            ui.ScriptedInput = new UiInput { mouse = ToScreen(heroStart), recall = true };
            yield return Frames(1);
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: recall in " + s.hero.recallIn);
            yield return Shot(dir, "ui-20m-recall.png");
            s.hero.recallIn = 0f;
            s.hero.lost = true;
            ui.ScriptedInput = new UiInput { mouse = ToScreen(heroStart), findHero = true };
            yield return Frames(3);
            yield return Shot(dir, "ui-20n-hero-lost.png");
            s.hero.lost = false;

            // 20o. Focus first: one unit picked, Boss clicked, the row lights Boss.
            ui.Select(s.units[0].id, true);
            yield return Frames(2);
            Press("focus boss");
            yield return Frames(1);
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: focus lit " + ui.FocusLit + ", unit focus " + s.units[0].focus);
            yield return Shot(dir, "ui-20o-focus-first.png");

            // 20o1. The base's card opened first (19 Nov bug: it read 0 / 300 while the top right bar read 300 / 300): its level up
            // have and need per item equal the top bar's rule over the same pile.
            {
                var hf = game.State.hearthfire;
                var billWas = new System.Collections.Generic.List<UiBillLine>(hf.bill);
                hf.bill.Clear();
                hf.bill.Add(new UiBillLine { item = "wood", count = 300 }); hf.bill.Add(new UiBillLine { item = "planks", count = 150 });
                ui.ClearPicks();
                yield return Frames(2);
                ui.Select(hf.id);
                yield return Frames(4);
                string cardWords = ui.CardPriceWords;
                var want = new System.Text.StringBuilder();
                foreach (var l in hf.bill) want.Append(want.Length > 0 ? ", " : "").Append(l.item + " " + LevelGoalPlan.Words(game.State.Pile(l.item), l.count));
                Debug.Log("ui shot: base card level up '" + cardWords + "', top bar rule '" + want + "'");
                yield return Shot(dir, "ui-20o1-base-level-up.png");
                if (hf.bill.Count > 0 && cardWords != want.ToString())
                    System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-20o1 base card: level up reads '" + cardWords + "', the top bar's '" + want + "'\n");
                hf.bill.Clear(); hf.bill.AddRange(billWas);
                ui.ClearPicks();
                yield return Frames(2);
            }

            // 20o2. ONE focus row (19 Nov, Yassine, "again"): one arrow tower's card, a box of 3 towers, a mixed box and the hero
            // all show the same slots in the same order with the same pictures.
            {
                var focusWrong = new System.Text.StringBuilder();
                var towers = s.buildings.FindAll(b => !b.wrecked && ui.Catalog.Row(b.kind) != null && ui.Catalog.Row(b.kind).isTower);
                string cardKeys = null;
                if (towers.Count > 0)
                {
                    ui.ClearPicks(); ui.Select(towers[0].id);
                    yield return Frames(3);
                    cardKeys = ui.CardFocusPictures;
                    yield return Shot(dir, "ui-20o2-focus-one-tower.png");
                }
                void Same(string what, string keys) { if (cardKeys != null && keys != cardKeys) focusWrong.Append("ui-20o2 focus: " + what + " shows other focus pictures than one tower's card\n"); }
                if (towers.Count >= 3)
                {
                    ui.ClearPicks(); ui.GroupOf(towers.GetRange(0, 3).ConvertAll(b => b.id));
                    yield return Frames(3);
                    Same("a box of 3 towers", ui.FocusRowPictures);
                    yield return Shot(dir, "ui-20o3-focus-three-towers.png");
                }
                var mixedIds = towers.ConvertAll(b => b.id);
                foreach (var b in s.buildings) if (!b.wrecked && !mixedIds.Contains(b.id) && mixedIds.Count < 6) mixedIds.Add(b.id);
                ui.ClearPicks(); ui.GroupOf(mixedIds);
                yield return Frames(3);
                Same("a mixed box", ui.FocusRowPictures);
                yield return Shot(dir, "ui-20o4-focus-mixed-box.png");
                ui.ClearPicks();
                yield return Frames(3);
                Same("the hero", ui.FocusRowPictures);
                yield return Shot(dir, "ui-20o5-focus-hero.png");
                Debug.Log("ui shot: focus pictures, card '" + cardKeys + "', hero row '" + ui.FocusRowPictures + "'");
                if (focusWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), focusWrong.ToString());
            }

            // 20p. A click on an enemy with nothing selected opens its card.
            ui.Select(0);
            ui.ClearPicks();   // the hero picked by 20h2 lets go (Escape would open the pause menu)
            var dragonAt = s.hero.pos + new Vector2(6f, 2f);
            game.AddEnemy("dragon", dragonAt, 600, 900);
            yield return Frames(2);
            Mouse(dragonAt, down: true);
            yield return Frames(1);
            yield return new WaitForSeconds(0.5f);
            Debug.Log("ui shot: enemy card for " + ui.EnemyCardId + ", selected " + ui.SelectionWords);
            yield return Shot(dir, "ui-20p-enemy-card.png");
            // 20p0. Monsters as a group (19 Nov, Yassine): every one on screen, a tile each with its life, lowest first.
            {
                var all = new System.Collections.Generic.List<int>();
                for (int i = 0; i < game.State.enemyCount; i++) all.Add(game.State.enemies[i].id);
                ui.SelectEnemies(all);
                yield return Frames(3);
                Debug.Log("ui shot: monster group '" + ui.EnemyGroupWords + "'");
                yield return Shot(dir, "ui-20p0-monster-group.png");
                if (all.Count > 0 && ui.EnemyGroupWords.Length == 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-20p0: the monster group did not show\n");
                ui.SelectEnemies(new System.Collections.Generic.List<int>());
                yield return Frames(2);
            }
            ui.ScriptedInput = new UiInput { mouse = ToScreen(dragonAt), cancel = true };
            yield return Frames(1);
            // One Escape only: a second frame of it opened the pause menu, which then sat over 19b (12 Nov).
            Mouse(dragonAt);
            yield return Frames(1);
            if (ui.PauseOpen) { Press("resume"); yield return Frames(2); }
            Debug.Log("ui shot: Escape, enemy card " + ui.EnemyCardId + ", pause open " + ui.PauseOpen);

            // 20d. The strip's day label (19 Nov, Yassine's shot "The first nightNight"): the longest words it can show fit before
            // the phase word.
            {
                int n = Mathf.Max(12, game.State.clock.nightCount);
                var longest = new[] { SeasonWords.NightName(0), SeasonWords.Nights(n, n), SeasonWords.StripLabel(false, n, n) };
                foreach (var w in longest)
                {
                    string shown = w.Contains(" of ") ? w.Replace(" of ", "<size=14> of ") + "</size>" : w;
                    bool fits = ui.StripDayFits(shown);
                    Debug.Log("ui shot: strip day label '" + w + "' " + (fits ? "fits" : "runs into the phase word"));
                    if (!fits) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-20d strip: '" + w + "' runs into the phase word at " + Screen.width + "x" + Screen.height + "\n");
                }
            }

            // 20p. The performance numbers (14 Nov, Yassine): on, top right under the strip, covering nothing (ui-overlaps checks
            // the panel against the strip); then off. What he had before comes back.
            {
                var perfWrong = new System.Text.StringBuilder();
                bool was = ui.Perf.On;
                ui.Perf.Set(true);
                yield return new WaitForSecondsRealtime(PerfPlan.Refresh + 0.2f);
                yield return Shot(dir, "ui-20p-perf-on.png");
                string first = ui.Perf.FirstLine;
                Debug.Log("ui shot: performance numbers on, first line '" + first + "'");
                if (first == null || !first.Contains("frames a second")) perfWrong.Append("ui-20p-perf-on.png: no 'frames a second' line, saw '" + first + "'\n");
                if (ui.Perf.Shown.Exists(l => l.Contains("waiting"))) perfWrong.Append("ui-20p-perf-on.png: the game's numbers say 'waiting' though a sample is there\n");
                // 20p2. The Drawing block (15 Nov): before world fills LookHooks its lists show greyed; with a stand-in world
                // (all switches on, the normal view), a click on Black outlines turns it off, a click on the depth view shows it,
                // and the plain line explains that view.
                {
                    var keepSw = LookHooks.Switches; var keepSet = LookHooks.Set; var keepViews = LookHooks.Views; var keepShow = LookHooks.Show; var keepShowing = LookHooks.Showing; var keepMs = LookHooks.FrameMs; var keepChoices = LookHooks.Choices; var keepChoose = LookHooks.Choose; var keepCalls = LookHooks.DrawCalls;
                    // The built app carries world's look code, which fills the hooks at start: take them away to see the greyed lists.
                    LookHooks.Switches = null; LookHooks.Set = null; LookHooks.Views = null; LookHooks.Show = null; LookHooks.Showing = null; LookHooks.Choices = null; LookHooks.Choose = null;
                    yield return new WaitForSecondsRealtime(PerfPlan.Refresh + 0.1f);
                    int greyedNone = ui.Perf.GreyedButtons, shownNone = ui.Perf.DrawButtons;
                    var standOn = new System.Collections.Generic.HashSet<string>();
                    foreach (var (id, _) in DrawPlan.DefaultSwitches) standOn.Add(id);
                    string standView = DrawPlan.Normal;
                    LookHooks.Switches = () => { var l = new System.Collections.Generic.List<(string, string, bool)>(); foreach (var (id, label) in DrawPlan.DefaultSwitches) l.Add((id, label, standOn.Contains(id))); return l; };
                    LookHooks.Set = (k, v) => { if (v) standOn.Add(k); else standOn.Remove(k); };
                    LookHooks.Views = () => new System.Collections.Generic.List<(string, string)>(DrawPlan.DefaultViews);
                    LookHooks.Show = k => standView = k;
                    LookHooks.Showing = () => standView;
                    LookHooks.FrameMs = () => 12.5f;
                    LookHooks.DrawCalls = () => 312;
                    string reach = "30";
                    LookHooks.Choices = () => new System.Collections.Generic.List<(string, string, System.Collections.Generic.List<(string, string)>, string)>
                        { (DrawPlan.ShadowReach, "Shadow reach", new System.Collections.Generic.List<(string, string)> { ("30", "30 m"), ("50", "50 m"), ("70", "70 m") }, reach) };
                    LookHooks.Choose = (k, v) => { if (k == DrawPlan.ShadowReach) reach = v; };
                    yield return new WaitForSecondsRealtime(PerfPlan.Refresh + 0.1f);
                    ui.Perf.DrawClick("outlines", true);
                    ui.Perf.DrawChoose(DrawPlan.ShadowReach, "50");
                    string reachWords = ui.Perf.DrawWords;
                    ui.Perf.DrawClick("depth", false);
                    yield return Frames(2);
                    Debug.Log("ui shot: drawing block, greyed with no hooks " + greyedNone + " of " + shownNone + ", greyed now " + ui.Perf.GreyedButtons + ", outlines " + (standOn.Contains("outlines") ? "on" : "off") + ", showing " + standView + ", numbers '" + ui.Perf.DrawNumbers + "', words '" + ui.Perf.DrawWords + "'");
                    yield return Shot(dir, "ui-20p2-drawing-block.png");
                    int all = DrawPlan.DefaultSwitches.Length + DrawPlan.DefaultViews.Length;
                    if (greyedNone != all || shownNone != all) perfWrong.Append("ui-20p2-drawing-block.png: with no hooks from world " + greyedNone + " of " + shownNone + " buttons greyed, wanted all " + all + "\n");
                    if (ui.Perf.GreyedButtons != 0) perfWrong.Append("ui-20p2-drawing-block.png: " + ui.Perf.GreyedButtons + " buttons still greyed with the hooks filled\n");
                    if (standOn.Contains("outlines") || standView != "depth") perfWrong.Append("ui-20p2-drawing-block.png: the clicks did not switch the outlines off and show the depth view\n");
                    if (ui.Perf.DrawWords == null || !ui.Perf.DrawWords.StartsWith("How far (near is white): ")) perfWrong.Append("ui-20p2-drawing-block.png: the line says '" + ui.Perf.DrawWords + "', wanted the depth view's words\n");
                    if (reach != "50" || reachWords == null || !reachWords.StartsWith("How far from the camera shadows are drawn")) perfWrong.Append("ui-20p2-drawing-block.png: shadow reach 50 m gave '" + reach + "', line '" + reachWords + "'\n");
                    if (ui.Perf.DrawNumbers != "12.5 ms a picture, 312 draw calls") perfWrong.Append("ui-20p2-drawing-block.png: the big line says '" + ui.Perf.DrawNumbers + "'\n");
                    LookHooks.Switches = keepSw; LookHooks.Set = keepSet; LookHooks.Views = keepViews; LookHooks.Show = keepShow; LookHooks.Showing = keepShowing; LookHooks.FrameMs = keepMs; LookHooks.Choices = keepChoices; LookHooks.Choose = keepChoose; LookHooks.DrawCalls = keepCalls;
                }
                ui.Perf.Set(false);
                yield return Frames(2);
                yield return Shot(dir, "ui-20p-perf-off.png");
                if (ui.Perf.On) perfWrong.Append("ui-20p-perf-off.png: the panel is still on\n");
                ui.Perf.Set(was);
                if (perfWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), perfWrong.ToString());
            }

            // 20q. The golem's card (14 Nov, Yassine): what it resists and what hurts it as chips, "immune", "x0.25", "x2"; then
            // a shot it shrugs off pops "immune" over it.
            {
                var golemWrong = new System.Text.StringBuilder();
                // In the middle of the view, right of the card, so the "immune" mark is in the picture.
                var golemRay = cam.ScreenPointToRay(new Vector3(Screen.width * 0.78f, Screen.height * 0.68f, 0f));   // open grass, clear of the wall
                var golemHit = golemRay.origin + golemRay.direction * (-golemRay.origin.y / golemRay.direction.y);
                var golemAt = new Vector2(golemHit.x, golemHit.z);
                game.AddEnemy("golem", golemAt, 800, 900);
                yield return Frames(2);
                Mouse(golemAt, down: true);
                yield return Frames(1);
                yield return new WaitForSeconds(0.5f);
                string chipWords = ui.EnemyChipWords;
                Debug.Log("ui shot: golem card chips '" + chipWords + "'");
                ui.HitShrugged(-77, golemAt, true);
                yield return Frames(2);
                yield return Shot(dir, "ui-20q-golem-card.png");
                foreach (var want in new[] { "physical immune", "pierce x0.25", "lightning x2" })
                    if (!chipWords.Contains(want)) golemWrong.Append("ui-20q-golem-card.png: the card's chips say '" + chipWords + "', missing '" + want + "'\n");
                if (ui.LastShrugWords != "immune") golemWrong.Append("ui-20q-golem-card.png: no 'immune' mark over the golem\n");
                ui.ScriptedInput = new UiInput { mouse = ToScreen(golemAt), cancel = true };
                yield return Frames(1);
                Mouse(golemAt);
                yield return Frames(1);
                if (ui.PauseOpen) { Press("resume"); yield return Frames(2); }
                if (golemWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), golemWrong.ToString());
            }

            // Back as it was for the shots after: the hero home, nothing selected, no groups.
            game.Send(new HeroMove { pos = heroStart }, null);
            ui.ClearGroup();
            ui.Select(0);
            ui.ClearSavedGroups();
            Mouse(heroStart);
            yield return Frames(2);
        }

        IEnumerator Shot(string dir, string name)
        {
            yield return Frames(3);
            var path = System.IO.Path.Combine(dir, name);
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("screenshot saved: " + path);
            CheckOverlaps(dir, name);
            yield return Frames(3);
        }

        // The card rule (12 Nov): no button may sit on a line of text of its own panel. Every shot is checked;
        // each overlap goes to ui-overlaps.txt beside the pictures, and the file is empty when all is well.
        bool overlapsStarted;
        // A run starts with an empty overlap file, so a stale one from an old run never fails make ui-shots.
        void StartOverlaps(string dir)
        {
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "");
            overlapsStarted = true;
        }
        void CheckOverlaps(string dir, string shot)
        {
            var file = System.IO.Path.Combine(dir, "ui-overlaps.txt");
            if (!overlapsStarted) { overlapsStarted = true; System.IO.File.WriteAllText(file, ""); }
            var buttons = ui.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            var texts = ui.GetComponentsInChildren<UnityEngine.UI.Text>(false);
            var found = new System.Text.StringBuilder();
            // 16 Nov, Yassine: "the hero left top is overlapping on the quest stuff": the hero box and the quest box never touch.
            var heroBox = ui.Portrait?.ScreenRect; var questBox = ui.Quests?.ScreenRect;
            if (heroBox != null && questBox != null && heroBox.Value.Overlaps(questBox.Value))
                found.Append(shot + ": the hero box " + heroBox.Value + " overlaps the quest box " + questBox.Value + " at " + Screen.width + "x" + Screen.height + "\n");
            foreach (var b in buttons)
            {
                if (!b.gameObject.activeInHierarchy) continue;
                var panel = PanelOf(b.transform);
                var br = ScreenRect((RectTransform)b.transform);
                foreach (var t in texts)
                {
                    if (!t.enabled || string.IsNullOrEmpty(t.text) || t.color.a < 0.1f) continue;
                    if (t.GetComponentInParent<UnityEngine.UI.Button>() != null) continue;   // a button's own words
                    if (PanelOf(t.transform) != panel) continue;   // another panel drawn over or under it
                    // A click area over its own little sign (the red badge's 'hit' over its count): one piece.
                    var own = b.transform.parent;
                    if (own != null && own != panel && t.transform.IsChildOf(own)) continue;
                    var tr = GlyphRect(t);
                    float w = Mathf.Min(br.xMax, tr.xMax) - Mathf.Max(br.xMin, tr.xMin);
                    float h = Mathf.Min(br.yMax, tr.yMax) - Mathf.Max(br.yMin, tr.yMin);
                    if (w > 2f && h > 2f)
                        found.Append(shot).Append(": button '").Append(b.name).Append("' over text '")
                             .Append(t.text.Length > 40 ? t.text.Substring(0, 40) : t.text).Append("'\n");
                }
            }
            // The strip rule (12 Nov): no world sign shows under the top strip, its band or its lines.
            float coverBottom = Screen.height - ui.TopCoverPx;
            foreach (var t in texts)
            {
                if (!t.enabled || string.IsNullOrEmpty(t.text) || !t.gameObject.activeInHierarchy) continue;
                var layer = t.transform;
                while (layer != null && layer.name != "WorldOverlay") layer = layer.parent;
                if (layer == null) continue;
                if (GlyphRect(t).yMax > coverBottom + 2f)
                    found.Append(shot).Append(": world sign '").Append(t.text.Length > 40 ? t.text.Substring(0, 40) : t.text).Append("' under the top strip\n");
            }
            // The panel rule (12 Nov): no panel lies over the strip's words (the Dusk banner hid the resource row).
            var panels = new System.Collections.Generic.List<RectTransform>();
            foreach (var img in ui.GetComponentsInChildren<UnityEngine.UI.Image>(false))
            {
                var root = PanelOf(img.transform) as RectTransform;
                if (root == null || root != img.transform || !img.enabled || img.color.a < 0.3f) continue;
                if (root.name == "TopStrip" || root.name == "WorldOverlay") continue;
                var r = ScreenRect(root);
                if (r.width * r.height > 0.8f * Screen.width * Screen.height) continue;   // a whole screen dim (pause, end)
                panels.Add(root);
            }
            foreach (var t in texts)
            {
                if (!t.enabled || string.IsNullOrEmpty(t.text) || !t.gameObject.activeInHierarchy) continue;
                if (t.GetComponentInParent<UnityEngine.UI.Button>() != null) continue;
                var home = PanelOf(t.transform);
                if (home.name != "TopStrip" && t.name != "tonight") continue;
                var tr = GlyphRect(t);
                foreach (var p in panels)
                {
                    if (p == home || t.transform.IsChildOf(p)) continue;
                    var pr = ScreenRect(p);
                    float w = Mathf.Min(pr.xMax, tr.xMax) - Mathf.Max(pr.xMin, tr.xMin);
                    float h = Mathf.Min(pr.yMax, tr.yMax) - Mathf.Max(pr.yMin, tr.yMin);
                    if (w > 2f && h > 2f)
                        found.Append(shot).Append(": panel '").Append(p.name).Append("' over strip text '")
                             .Append(t.text.Length > 40 ? t.text.Substring(0, 40) : t.text).Append("'\n");
                }
            }
            if (found.Length == 0) return;
            System.IO.File.AppendAllText(file, found.ToString());
            Debug.LogWarning("ui overlap:\n" + found);
        }

        // The panel a piece belongs to: its ancestor straight under the UI root or its safe area.
        Transform PanelOf(Transform t)
        {
            while (t.parent != null && t.parent != ui.transform && t.parent.name != "Safe" && t.parent.GetComponent<Canvas>() == null) t = t.parent;
            return t;
        }

        static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        // Where the words really are inside a Text's box: its preferred size, placed by its alignment.
        static Rect GlyphRect(UnityEngine.UI.Text t)
        {
            var box = ScreenRect(t.rectTransform);
            float sx = box.width / Mathf.Max(1f, t.rectTransform.rect.width), sy = box.height / Mathf.Max(1f, t.rectTransform.rect.height);
            float w = Mathf.Min(box.width, t.preferredWidth * sx), h = Mathf.Min(box.height, t.preferredHeight * sy);
            var a = t.alignment;
            float x = a == TextAnchor.UpperLeft || a == TextAnchor.MiddleLeft || a == TextAnchor.LowerLeft ? box.xMin
                : a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight ? box.xMax - w : box.center.x - w / 2f;
            float y = a == TextAnchor.UpperLeft || a == TextAnchor.UpperCenter || a == TextAnchor.UpperRight ? box.yMax - h
                : a == TextAnchor.LowerLeft || a == TextAnchor.LowerCenter || a == TextAnchor.LowerRight ? box.yMin : box.center.y - h / 2f;
            return new Rect(x, y, w, h);
        }

        // The buttons a player can see and click now: active, under no CanvasGroup that hides them (the spotlight's).
        System.Collections.Generic.List<string> VisibleButtons()
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var b in ui.GetComponentsInChildren<UnityEngine.UI.Button>(false))
            {
                if (!b.gameObject.activeInHierarchy) continue;
                bool seen = true;
                foreach (var cg in b.GetComponentsInParent<CanvasGroup>()) if (cg.alpha < 0.05f || !cg.blocksRaycasts) { seen = false; break; }
                if (seen) list.Add(PanelOf(b.transform).name + "/" + b.name);
            }
            return list;
        }

        // The guided rule (12 Nov): a step shows only what it allows. A visible button with a token the step does not
        // list, or any button on a panel the spotlight hides whole, goes to the overlap file, so make ui-shots fails.
        static string[] GuidedHidden => Spotlight.Never;
        void GuidedCheck(string dir, string shot, UiTutorial t)
        {
            var seen = VisibleButtons();
            Debug.Log("ui shot: " + shot + " visible buttons: " + string.Join(", ", seen));
            var found = new System.Text.StringBuilder();
            foreach (var s in seen)
            {
                int cut = s.IndexOf('/');
                string panel = s.Substring(0, cut), name = s.Substring(cut + 1);
                string token = Spotlight.TokenOf(name);
                bool wrongPanel = System.Array.IndexOf(GuidedHidden, panel) >= 0 || (panel == "HeroPanel" && !Spotlight.HeroShown(t));
                bool wrongToken = token != null && (token == "never" || !t.allow.Contains(token));
                if (wrongPanel || wrongToken) found.Append(shot).Append(": guided step shows '").Append(s).Append("' it does not allow\n");
            }
            if (found.Length == 0) return;
            System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), found.ToString());
            Debug.LogWarning("ui guided:\n" + found);
        }

        // Presses a UI button by its name, as a click would.
        void Press(string name)
        {
            // The one card's buttons carry "card " before the selection card's names (19 Nov).
            foreach (var n in new[] { name, "card " + name })
                foreach (var b in ui.GetComponentsInChildren<UnityEngine.UI.Button>())
                    if (b.name == n && b.interactable) { b.onClick.Invoke(); return; }
            Debug.LogWarning("no button named " + name);
        }

        // The phone layout: start with "-touch -uishots" at an iPhone landscape size, "-safeinset 0.05" fakes the notch.
        IEnumerator TouchShots()
        {
            var dir = System.Environment.GetEnvironmentVariable("UI_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "UiShots"));
            System.IO.Directory.CreateDirectory(dir);
            StartOverlaps(dir);
            game.Frozen = true; game.AnswerDelay = 0f;
            game.State.hero.pos = new Vector2(1.5f, -2.5f);   // next to the Hearthfire, so Act has a target
            yield return new WaitForSeconds(1.5f);
            yield return Shot(dir, "touch-01-layout.png");

            Press("build");
            yield return Frames(2);
            yield return Shot(dir, "touch-02-drawer.png");

            ui.ShowBarList("arrow_tower");
            yield return Frames(2);
            yield return Shot(dir, "touch-02b-group-list.png");
            ui.CloseBarList();

            // Grey groups in the drawer: Walls a level away with its list, Refine further with nothing to show.
            var farWalls = ui.Catalog.rows.FindAll(r => r.group == "Walls");
            var farRefine = ui.Catalog.rows.FindAll(r => r.group == "Refine");
            farWalls.ForEach(r => r.level = 3);
            farRefine.ForEach(r => r.level = 9);
            ui.Catalog.loadedVersion++;
            yield return Frames(2);
            ui.ShowBarList("stone");
            yield return Frames(2);
            yield return Shot(dir, "touch-02c-grey-groups.png");
            ui.CloseBarList();
            farWalls.ForEach(r => r.level = 1);
            farRefine.ForEach(r => r.level = 1);
            ui.Catalog.loadedVersion++;
            yield return Frames(2);

            ui.PickTool("arrow_tower");
            ui.ScriptedInput = new UiInput { mouse = new Vector2(Screen.width / 2f, Screen.height / 2f) };
            yield return Frames(3);
            yield return Shot(dir, "touch-03-ghost.png");
            ui.Placement.Cancel();

            // A belt: Place fixes the start at the middle, the map slides, the line waits for its end.
            ui.PickTool("belt");
            ui.ScriptedInput = new UiInput { mouse = new Vector2(Screen.width / 2f, Screen.height / 2f) };
            yield return Frames(2);
            ui.Placement.Confirm();
            yield return Frames(2);
            focus += new Vector3(-8, 0, 6);
            yield return Frames(3);
            yield return Shot(dir, "touch-04-belt-waits.png");
            ui.Placement.Cancel();

            ui.ScriptedInput = null;
            game.State.hero.stackItem = "wood"; game.State.hero.stackCount = 6;
            yield return Frames(3);
            yield return Shot(dir, "touch-05-act-carrying.png");
            yield return new WaitForSeconds(0.3f);
            Application.Quit();
        }

        // Two words that sit on each other inside these panels (the bar, its list, the hover card) go to ui-overlaps.txt.
        void TextsTouch(string dir, string shot, params string[] roots)
        {
            var found = new System.Text.StringBuilder();
            var texts = new System.Collections.Generic.List<UnityEngine.UI.Text>();
            foreach (var t in ui.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                if (!t.enabled || string.IsNullOrEmpty(t.text) || t.color.a < 0.1f) continue;
                var p = t.transform;
                while (p != null && System.Array.IndexOf(roots, p.name) < 0) p = p.parent;
                if (p != null) texts.Add(t);
            }
            for (int i = 0; i < texts.Count; i++)
                for (int j = i + 1; j < texts.Count; j++)
                {
                    var a = GlyphRect(texts[i]); var b = GlyphRect(texts[j]);
                    float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (w > 2f && h > 2f)
                        found.Append(shot).Append(": text '").Append(Short(texts[i].text)).Append("' over text '").Append(Short(texts[j].text)).Append("'\n");
                }
            if (found.Length == 0) return;
            System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), found.ToString());
            Debug.LogWarning("ui overlap:\n" + found);
        }
        static string Short(string s) => s.Length > 40 ? s.Substring(0, 40) : s;

        IEnumerator Shots()
        {
            var dir = System.Environment.GetEnvironmentVariable("UI_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "UiShots"));
            System.IO.Directory.CreateDirectory(dir);
            StartOverlaps(dir);
            game.Frozen = true;
            game.AnswerDelay = 0f;
            yield return new WaitForSeconds(1.5f);

            // 1. Day, the bar, a tower the pile cannot pay for.
            Mouse(new Vector2(-20, -14));
            ui.ForceTooltip("tesla_tower");
            yield return Shot(dir, "ui-01-day-bar.png");
            ui.ForceTooltip(null);

            // 1a. The map's name in its box under the season chip, as when the pointer is on the chip (9 Nov).
            game.State.mapName = "Mountain hold, bunkers and a long name";
            ui.ShowMapTip(true);
            yield return Frames(2);
            yield return Shot(dir, "ui-01a-map-tip.png");
            ui.ShowMapTip(false);

            // 1a2. The admin's endless pile on: the purple "endless" tag before the pile (9 Nov).
            game.Send(new DebugEndlessPile { on = true }, null);
            yield return Frames(3);
            yield return Shot(dir, "ui-01a2-endless-pile.png");
            game.Send(new DebugEndlessPile { on = false }, null);
            yield return Frames(2);

            // 1b. The towers' list going up from their button: the catapult one level away and grey,
            // the light tower further and absent, the pile short for some.
            ui.Catalog.Row("catapult").level = 3;
            ui.Catalog.Row("tesla_tower").level = 4;
            yield return Frames(2);   // the button leaves the locked catapult first
            ui.ShowBarList("arrow_tower");
            yield return Frames(2);
            yield return Shot(dir, "ui-01b-group-list.png");
            ui.CloseBarList();
            Debug.Log("ui shot: the list holds only what is unlocked: " + (!ui.Catalog.MemberKinds("Towers").Contains("catapult") && !ui.Catalog.MemberKinds("Towers").Contains("tesla_tower")));
            if (ui.Catalog.MemberKinds("Towers").Contains("catapult")) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-01b: a level 3 catapult shows in the level 1 list\n");
            ui.Catalog.Row("catapult").level = 1;
            ui.Catalog.Row("tesla_tower").level = 1;

            // 1b2. Groups with nothing unlocked are not on the bar at all (19 Nov, Yassine).
            var farWalls = ui.Catalog.rows.FindAll(r => r.group == "Walls");
            var farRefine = ui.Catalog.rows.FindAll(r => r.group == "Refine");
            farWalls.ForEach(r => r.level = 3);
            farRefine.ForEach(r => r.level = 9);
            ui.Catalog.loadedVersion++;   // the bar is built again, as on a level change
            yield return Frames(2);
            ui.PressBarGroup("Refine");
            ui.PressBarGroup("Walls");
            yield return Frames(2);
            Debug.Log("ui shot: locked groups hidden: Walls " + (ui.BarShows("Walls") ?? "none") + ", Refine " + (ui.BarShows("Refine") ?? "none"));
            yield return Shot(dir, "ui-01b2-locked-groups-hidden.png");
            if (ui.BarShows("Walls") != null || ui.BarShows("Refine") != null) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-01b2: a group with nothing unlocked is on the bar\n");
            ui.CloseBarList();
            farWalls.ForEach(r => r.level = 1);
            farRefine.ForEach(r => r.level = 1);
            ui.Catalog.loadedVersion++;
            yield return Frames(2);

            // 1b3. Prices gate the start by material (19 Nov, Yassine: "the rest will be greyed because no planks yet"): at 0 planks the
            // Store members cost planks, greyed with the plank on their corner and the group greyed; at the first planks they light up.
            {
                var gateWrong = new System.Text.StringBuilder();
                var stores = ui.Catalog.rows.FindAll(r => r.group == "Store" && !r.costIsPerMetre);
                var costsWas = stores.ConvertAll(r => new System.Collections.Generic.Dictionary<string, int>(r.cost));
                foreach (var r in stores) { r.cost.Clear(); r.cost["plank"] = 6; }
                int planksWas = game.State.pile.TryGetValue("plank", out var pw) ? pw : 0;
                game.State.pile["plank"] = 0;
                if (stores.Count > 0) ui.ShowBarList(stores[0].kind);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(dir, "ui-01b3-no-planks.png");
                Debug.Log("ui shot: at 0 planks Store greyed " + ui.BarGroupGreyed("Store") + ", corner " + ui.BarNeedOn("Store"));
                if (stores.Count > 0 && !ui.BarGroupGreyed("Store")) gateWrong.Append("ui-01b3 no planks: the Store group is not greyed\n");
                game.State.pile["plank"] = 6;
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(dir, "ui-01b4-first-planks.png");
                if (ui.BarGroupGreyed("Store")) gateWrong.Append("ui-01b4 first planks: the Store group is still greyed\n");
                ui.CloseBarList();
                game.State.pile["plank"] = planksWas;
                for (int i = 0; i < stores.Count; i++) { stores[i].cost.Clear(); foreach (var kv in costsWas[i]) stores[i].cost[kv.Key] = kv.Value; }
                if (gateWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), gateWrong.ToString());
            }

            // 1b5. Right after reaching level 2: what it brought glows on the bar (19 Nov).
            {
                var lvl2 = ui.Catalog.rows.FindAll(r => r.group == "Walls");
                lvl2.ForEach(r => r.level = 2);
                int levelWas = game.State.hearthfire.level;
                game.State.hearthfire.level = 1;
                ui.Catalog.loadedVersion++;
                yield return Frames(3);
                game.State.hearthfire.level = 2;
                yield return Frames(4);
                yield return Shot(dir, "ui-01b5-level-two-new.png");
                if (!ui.BarNewShown) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-01b5: no glow on what level 2 brought\n");
                lvl2.ForEach(r => r.level = 1);
                game.State.hearthfire.level = levelWas;
                ui.Catalog.loadedVersion++;
                yield return Frames(2);
            }

            // 1c. The Tools list: their marks, drawn, not pictures.
            ui.ShowBarList("repair");
            yield return Frames(2);
            yield return Shot(dir, "ui-01c-tools-list.png");
            ui.CloseBarList();

            // 1g. Every group's list with its first member's hover card (19 Nov, Yassine: "too much text overlaps"): pictures and
            // names only, the price only on the card. Any two words of the bar, the list or the card that touch are written down.
            foreach (var g in ui.Catalog.groups)
            {
                var kinds = ui.Catalog.MemberKinds(g);
                if (kinds.Count == 0) continue;
                ui.ShowBarList(kinds[0]);
                ui.ForceTooltip(kinds[0]);
                yield return Frames(2);
                TextsTouch(dir, "ui-01g-bar-" + g.ToLowerInvariant() + ".png", "BuildBar", "GroupList", "Tooltip");
                yield return Shot(dir, "ui-01g-bar-" + g.ToLowerInvariant() + ".png");
                ui.ForceTooltip(null);
                ui.CloseBarList();
            }
            yield return Frames(2);

            // 1i. The Book (19 Nov): a tower's Strong and Weak against from content, then a monster's Beats and Answer with.
            ui.ShowBookPage("arrow_tower");
            yield return Shot(dir, "ui-01i-book-tower.png");
            ui.ShowBookPage("husk");
            yield return Shot(dir, "ui-01i2-book-monster.png");
            ui.ShowBookPage(null);
            yield return Frames(2);

            // 1j. The hero card shows his real health points (19 Nov, his game read "1 / 1"): the fake hero's numbers, not a share.
            {
                string want = Mathf.CeilToInt(game.State.hero.hp) + "/" + Mathf.CeilToInt(game.State.hero.maxHp);
                Debug.Log("ui shot: hero card health '" + ui.HeroHealthWords + "', hero " + want);
                if (ui.HeroHealthWords != want) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-01j hero health: the card reads '" + ui.HeroHealthWords + "', the hero has " + want + "\n");
            }

            // 1h. The loading screen as Continue shows it (19 Nov): the bar, then the turning ring, then lifted with no trace.
            ui.ShowLoading(0.4f);
            yield return Shot(dir, "ui-01h-loading-bar.png");
            for (int f = 0; f < 6; f++) { ui.ShowLoading(-1f); yield return null; }
            yield return Shot(dir, "ui-01h2-loading-ring.png");
            ui.HideLoading();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("ui shot: loading screen gone after hide: " + !ui.LoadingShown);
            if (ui.LoadingShown) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-01h: the loading screen still shows 0.5 s after HideLoading\n");

            // 1e. The Belts list (Belt and Junction only) and the junction ghost on the belt at x 13: the
            // one unit square, in from upstream, out downstream, dim on the two free sides.
            ui.PickTool("belt_junction");
            ui.ShowBarList("belt_junction");
            Mouse(new Vector2(13, -3));
            yield return Frames(3);
            Debug.Log("ui shot: junction ghost hint: " + ui.Placement.CursorText + "; Belts list: " + string.Join(", ", ui.Catalog.MemberKinds("Belts")));
            yield return Shot(dir, "ui-01e-junction.png");
            // 1e2. The overflow junction on the same spot, turned once: its gold front from south to west.
            ui.CloseBarList();
            ui.PickTool("belt_overflow");
            Mouse(new Vector2(13, -3));
            ui.Placement.Rotate();
            yield return Frames(3);
            Debug.Log("ui shot: overflow ghost hint: " + ui.Placement.CursorText + ", rotation " + ui.Placement.Rotation);
            yield return Shot(dir, "ui-01e2-overflow.png");
            ui.Placement.Cancel();
            ui.PickTool("belt_junction");
            ui.ShowBarList("belt_junction");
            Mouse(new Vector2(13, -3));
            yield return Frames(2);
            ui.Placement.Cancel();
            ui.CloseBarList();
            yield return Frames(2);

            // 1f. The halved grid: a 2 by 2 tower on a tile corner, a 3 by 3 forge on a tile centre, a
            // 4 by 4 storehouse on a corner, each ghost on open ground south east of the core.
            foreach (var (kind, shot) in new[] { ("arrow_tower", "ui-01f-ghost-2x2.png"), ("forge", "ui-01g-ghost-3x3.png"), ("storehouse", "ui-01h-ghost-4x4.png") })
            {
                ui.PickTool(kind);
                Mouse(new Vector2(6.3f, -8.4f));
                yield return Frames(3);
                var row = ui.Catalog.Row(kind);
                Debug.Log("ui shot: " + kind + " ghost " + row.tiles + " tiles, " + row.size + " m, at " + PlacementTool.SnapBuilding(new Vector2(6.3f, -8.4f), row.size) + ": " + ui.Placement.CursorText);
                yield return Shot(dir, shot);
                ui.Placement.Cancel();
                yield return Frames(2);
            }

            // 1d. The Towers key twice: the shown member, then the next unlocked, the list open.
            ui.PressBarGroup("Towers");
            yield return Frames(2);
            ui.PressBarGroup("Towers");
            yield return Frames(2);
            yield return Shot(dir, "ui-01d-group-key.png");
            ui.Placement.Cancel();
            ui.CloseBarList();
            yield return Frames(2);
            Debug.Log("ui shot: after a tool put down, Towers shows " + ui.BarShows("Towers"));

            // A building in hand for a move changes no group's button.
            foreach (var b in game.State.buildings)
                if (b.kind == "arrow_tower") { ui.Placement.PickUp(b); break; }
            yield return Frames(2);
            Debug.Log("ui shot: during a move, Towers shows " + ui.BarShows("Towers"));
            ui.Placement.Cancel();
            yield return Frames(2);

            // 2. A tower ghost where it fits.
            ui.PickTool("arrow_tower");
            Mouse(new Vector2(-2, 6));
            yield return Shot(dir, "ui-02-ghost-green.png");

            // 3. The same ghost on top of the quarry: red with the reason.
            Mouse(new Vector2(9, 9));
            yield return Shot(dir, "ui-03-ghost-red.png");

            // 4. Place it, then draw a belt with a corner from the storehouse to it.
            Mouse(new Vector2(-2, 6), down: true, held: true);
            yield return Frames(2);
            Mouse(new Vector2(-2, 6));
            yield return Frames(3);
            ui.PickTool("belt");
            // On open ground west of the storehouse (its 4 by 4 now reaches (-2.5, -5.5), which refused the drag).
            Mouse(new Vector2(-6.5f, -5.5f), down: true, held: true);
            yield return Frames(2);
            for (int i = 1; i <= 8; i++) { Mouse(Vector2.Lerp(new Vector2(-6.5f, -5.5f), new Vector2(-12.5f, 4.5f), i / 8f), held: true); yield return null; }
            yield return Shot(dir, "ui-04-belt-drag.png");

            // 4b. The faint build circle, and the same belt stopping at it.
            game.State.buildCircles.Add(new UiBuildCircle { pos = new Vector2(-6.5f, -5.5f), radius = 8f });
            yield return Frames(2);
            yield return Shot(dir, "ui-04b-belt-cut.png");
            game.State.buildCircles.Clear();

            // 4c. The same belt crossing another: its tile shows as a bridge, the price in the hint.
            game.BridgesOnLine = new System.Collections.Generic.List<Vector2> { new Vector2(-6.5f, -1.5f) };
            yield return Frames(2);
            Debug.Log("ui shot: bridge hint: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-04c-bridge.png");
            game.BridgesOnLine = null;

            // 4d. A crossing the game refuses: its words and the red tile.
            game.CrossRefused = new Vector2(-6.5f, -1.5f);
            yield return Frames(2);
            Debug.Log("ui shot: refused crossing hint: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-04d-no-cross.png");
            game.CrossRefused = null;
            Mouse(new Vector2(-12.5f, 4.5f), up: true);
            yield return Frames(2);
            Mouse(new Vector2(-12.5f, 4.5f));
            yield return Frames(2);

            // 4e and 4f. The water belt: red with its words over land, blue over the lake.
            ui.PickTool("belt_water");
            Mouse(new Vector2(-6.5f, -5.5f), down: true, held: true);
            yield return Frames(2);
            for (int i = 1; i <= 6; i++) { Mouse(Vector2.Lerp(new Vector2(-6.5f, -5.5f), new Vector2(-12.5f, -5.5f), i / 6f), held: true); yield return null; }
            yield return Frames(2);
            Debug.Log("ui shot: water belt on land: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-04e-water-belt-land.png");
            ui.Placement.Cancel();
            ui.PickTool("belt_water");
            Mouse(new Vector2(-22f, 4.5f), down: true, held: true);
            yield return Frames(2);
            for (int i = 1; i <= 6; i++) { Mouse(Vector2.Lerp(new Vector2(-22f, 4.5f), new Vector2(-22f, 11.5f), i / 6f), held: true); yield return null; }
            yield return Frames(2);
            Debug.Log("ui shot: water belt on the lake: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-04f-water-belt-lake.png");
            ui.Placement.Cancel();
            Mouse(new Vector2(-12.5f, 4.5f));
            yield return Frames(2);

            // 5. A palisade dragged round the arrow tower at (2, 12), across two belts: gates where it
            //    crosses them, a gap round the tower, the start hugging the frost tower's edge.
            ui.PickTool("palisade");
            Mouse(new Vector2(-3, 10), down: true, held: true);
            yield return Frames(1);
            Mouse(new Vector2(-2, 10), held: true);
            yield return Frames(2);
            Mouse(new Vector2(10, 10), held: true);
            yield return Frames(2);
            yield return Shot(dir, "ui-05-wall-drag.png");
            Mouse(new Vector2(16, 22), up: true);
            yield return Frames(2);

            // 5b. The gate on its own: three tile edges long, centred on the edge under the cursor.
            ui.PickTool("gate");
            Mouse(new Vector2(8.2f, -4.4f));   // open ground in view, east of the hero
            yield return Frames(3);
            Debug.Log("ui shot: gate ghost " + ui.Catalog.Row("gate").size + " m: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-05b-gate.png");
            ui.Placement.Cancel();
            yield return Frames(2);

            // 5c. A belt dragged west from the middle of the 4 by 4 storehouse: the line starts on its
            //     west edge tile, not across it.
            ui.PickTool("belt");
            Mouse(new Vector2(-4.2f, -7.2f), down: true, held: true);
            yield return Frames(2);
            for (int i = 1; i <= 6; i++) { Mouse(Vector2.Lerp(new Vector2(-4.2f, -7.2f), new Vector2(-12.2f, -7.2f), i / 6f), held: true); yield return null; }
            yield return Frames(2);
            Debug.Log("ui shot: drag from inside the storehouse: " + ui.Placement.LineInfo + "; " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-05c-drag-from-inside.png");
            ui.Placement.Cancel();
            yield return Frames(2);

            // 5d. A forge over the belt to the frost tower: "Splices into the belt", with the amber warning that the belt carries stone (9 Nov, 11:00 rule).
            ui.PickTool("forge");
            Mouse(new Vector2(-5.4f, 9.6f));
            yield return Frames(3);
            Debug.Log("ui shot: forge over belts: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-05d-over-belts.png");
            ui.Placement.Cancel();

            // 5d2. A mason ghost over a belt running east to west, left at rotation 0: it turns itself so
            // the belt enters an in side and leaves by its out side (9 Nov, after the 11:00 game).
            {
                var line = new System.Collections.Generic.List<UiBelt>();
                for (int i = 0; i < 9; i++)
                {
                    var c = new Vector2(13.5f - i, -8.5f);
                    line.Add(new UiBelt { id = 9100 + i, from = c + new Vector2(0.5f, 0f), to = c - new Vector2(0.5f, 0f) });
                }
                game.State.belts.AddRange(line);
                ui.PickTool("mason");
                Mouse(new Vector2(9.5f, -8.5f));
                yield return Frames(4);
                Debug.Log("ui shot: mason snapped onto an east to west belt: " + ui.Placement.CursorText);
                yield return Shot(dir, "ui-05d2-splice-turn.png");
                ui.Placement.Cancel();
                foreach (var bl in line) game.State.belts.Remove(bl);
                yield return Frames(2);
            }
            yield return Frames(2);

            // 5e. A stone wall dragged along the wooden wall at y 18: "Upgrades 8 pieces", green over it.
            ui.PickTool("stone");
            Mouse(new Vector2(-6, 18), down: true, held: true);
            yield return Frames(1);
            Mouse(new Vector2(-5, 18), held: true);
            yield return Frames(2);
            Mouse(new Vector2(2, 18), held: true);
            yield return Frames(2);
            Debug.Log("ui shot: stone over the wooden wall: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-05e-wall-upgrade.png");
            ui.Placement.Cancel();
            yield return Frames(2);

            // 5f. A mason alone on open ground, turned once with R: its axis, a big red in arrow at the
            //     back (now east) and a blue out arrow at the front (west), and the words for them.
            ui.PickTool("mason");
            ui.Placement.Rotate();
            Mouse(new Vector2(8.2f, -4.4f));
            yield return Frames(3);
            Debug.Log("ui shot: maker axis: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-05f-maker-axis.png");
            for (int i = 0; i < 3; i++) ui.Placement.Rotate();   // back to 0 for the shots after
            ui.Placement.Cancel();
            yield return Frames(2);

            // 6. Dismantle the forge: the refund floats up.
            ui.PickTool("dismantle");
            Mouse(new Vector2(13, -1));
            yield return Frames(2);
            Mouse(new Vector2(13, -1), down: true, held: true);
            yield return Frames(2);
            Mouse(new Vector2(13, -1));
            yield return new WaitForSeconds(0.4f);
            yield return Shot(dir, "ui-06-dismantle.png");

            // 6a. A thing coming down: its words, a sweep passes over it, and its refund floats when it ends.
            var going = game.State.buildings.Find(x => x.kind == "arrow_tower");
            game.State.sites.Add(new UiSite { id = going.id, down = true, progress = 0.4f });
            Mouse(going.pos + new Vector2(0, -6), down: true, held: true);
            yield return Frames(2);
            Mouse(going.pos, held: true);
            yield return Frames(3);
            Debug.Log("ui shot: sweep left the one coming down: " + game.State.buildings.Contains(going));
            Mouse(going.pos);
            game.State.takenDown.Add(new UiTakenDown { id = going.id, pos = going.pos, refund = new System.Collections.Generic.Dictionary<string, int> { { "wood", 5 } } });
            yield return null;
            game.State.takenDown.Clear();
            yield return Frames(2);
            yield return Shot(dir, "ui-06a-coming-down.png");

            // 6a2. Its card: the greyed "Coming down 40%" and Keep it beside it; Keep it calls the take down off.
            ui.Placement.Cancel();
            going.takeDownProgress = 0.4f;
            ui.Select(going.id);
            yield return Frames(3);
            yield return Shot(dir, "ui-06a2-keep-it.png");
            Press("keep");
            yield return Frames(3);
            Debug.Log("ui shot: Keep it, still coming down " + (going.takeDownProgress > 0f));
            ui.Select(0);
            going.takeDownProgress = 0f;
            game.State.sites.Clear();

            // 6b. A crossed tile: two belts at one place, Take down names the bridge first.
            var crossing = new Vector2(9f, 1f);   // a tile centre on open ground; belts run edge to edge of a tile, as the sim's do
            var underBelt = new UiBelt { id = 9900, from = crossing + Vector2.left, to = crossing + Vector2.right };
            var overBelt = new UiBelt { id = 9901, from = crossing + Vector2.down, to = crossing + Vector2.up, bridge = true };
            game.State.belts.Add(underBelt);
            game.State.belts.Add(overBelt);
            Mouse(crossing);
            yield return Frames(3);
            Debug.Log("ui shot: crossed tile hint: " + ui.Placement.CursorText);
            yield return Shot(dir, "ui-06b-bridge-first.png");
            game.State.belts.Remove(overBelt);
            game.State.belts.Remove(underBelt);

            // 6b. Take down on a tree says it gives no wood.
            var woods = game.State.nodes.Find(x => x.kind == "woods");
            Mouse(woods.pos);
            yield return Frames(2);
            yield return Shot(dir, "ui-06b-dismantle-tree.png");
            ui.Placement.Cancel();

            // 6c. Repair on the damaged wall names the price; 6d. a click mends it.
            var hurt = game.State.walls.Find(x => x.hp < x.maxHp);
            var hurtAt = (hurt.from + hurt.to) / 2f;
            float hurtHp = hurt.hp;
            ui.PickTool("repair");
            Mouse(hurtAt);
            yield return Frames(2);
            yield return Shot(dir, "ui-06c-repair.png");
            Mouse(hurtAt, down: true, held: true);
            yield return Frames(2);
            Mouse(hurtAt);
            yield return new WaitForSeconds(0.4f);
            yield return Shot(dir, "ui-06d-mended.png");
            hurt.hp = hurtHp;   // 8f still wants it damaged
            ui.Placement.Cancel();

            // 6e, 6f, 6g. A box over the wall line: the drag, the grouped panel with the summed
            // Repair bill, then Repair all mends every piece.
            {
                var walls = game.State.walls;
                var hpBefore = new System.Collections.Generic.Dictionary<int, float>();
                foreach (var w in walls) { hpBefore[w.id] = w.hp; w.hp = w.maxHp * 0.6f; }
                game.State.pile["wood"] = 600;
                Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
                foreach (var w in walls) { var m = (w.from + w.to) / 2f; lo = Vector2.Min(lo, m); hi = Vector2.Max(hi, m); }
                lo -= new Vector2(1.5f, 1.5f); hi += new Vector2(1.5f, 1.5f);
                var a = new Vector2(lo.x, hi.y); var b = new Vector2(hi.x, lo.y);
                Mouse(a);
                yield return Frames(1);
                Mouse(a, down: true, held: true);
                yield return Frames(2);
                Mouse(b, held: true);
                yield return Frames(3);
                yield return Shot(dir, "ui-06e-box-drag.png");
                Mouse(b, up: true);
                yield return Frames(2);
                Mouse(b + new Vector2(30, 30));
                yield return new WaitForSeconds(0.4f);
                Debug.Log("ui shot: box took " + ui.GroupCount + " things, walls hurt " + walls.FindAll(w => w.hp < w.maxHp).Count);
                yield return Shot(dir, "ui-06f-group-panel.png");
                Press("group restore");
                yield return new WaitForSeconds(0.6f);
                Debug.Log("ui shot: after Repair all, walls hurt " + walls.FindAll(w => w.hp < w.maxHp).Count + ", wood " + game.State.Pile("wood"));
                yield return Shot(dir, "ui-06g-repaired.png");
                ui.ClearGroup();
                foreach (var w in walls) if (hpBefore.TryGetValue(w.id, out var hp)) w.hp = hp;
            }

            // 6n, 6o. Group copy and move (14 Nov, Yassine): the storehouse and the unloader beside it in a group. Cmd/Ctrl C
            // puts them in hand as a stamp; E (Move buildings) picks them up and a click sends one MoveGroup.
            {
                var grpWrong = new System.Text.StringBuilder();
                var pair = game.State.buildings.FindAll(x => !x.wrecked && (x.kind == "storehouse" || x.kind == "unloader"));
                if (pair.Count < 2) grpWrong.Append("ui-06n: no storehouse and unloader in the fake game\n");
                else
                {
                    float t = PlacementTool.Tile;
                    var mid = (pair[0].pos + pair[1].pos) / 2f;
                    ui.GroupOf(pair.ConvertAll(x => x.id)); yield return Frames(2);
                    bool copied = ui.CopyGroup(); yield return Frames(1);
                    var spot = mid + new Vector2(0, -8 * t);
                    Mouse(spot); yield return Frames(3);
                    int pieces = ui.Placement.Stamp != null ? ui.Placement.Stamp.pieces.Count : 0;
                    Debug.Log("ui shot: group copy: " + (copied ? "in hand, " + pieces + " pieces" : "nothing in hand") + ", words '" + ui.Placement.CursorText + "'");
                    yield return Shot(dir, "ui-06n-group-copy.png");
                    if (!copied || pieces < 2) grpWrong.Append("ui-06n-group-copy.png: Cmd/Ctrl C on a group of 2 buildings held " + pieces + " pieces\n");
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);

                    var keepPos = pair.ConvertAll(x => x.pos);
                    var keepBelts = new System.Collections.Generic.List<(UiBelt b, Vector2 from, Vector2 to)>();
                    foreach (var b in game.State.belts) keepBelts.Add((b, b.from, b.to));
                    ui.GroupOf(pair.ConvertAll(x => x.id)); yield return Frames(2);
                    bool picked = ui.MoveGroupNow(); yield return Frames(1);
                    Mouse(spot, held: false); yield return Frames(3);
                    Debug.Log("ui shot: group move: " + (picked ? "in hand" : "nothing in hand") + ", words '" + ui.Placement.CursorText + "'");
                    yield return Shot(dir, "ui-06o-group-move-ghost.png");
                    int sentBefore = game.Sent.Count;
                    Mouse(spot, down: true); yield return Frames(1);
                    Mouse(spot, up: true); yield return new WaitForSeconds(0.4f);
                    MoveGroup sent = null;
                    for (int i = sentBefore; i < game.Sent.Count; i++) if (game.Sent[i] is MoveGroup m) sent = m;
                    Debug.Log("ui shot: group move sent " + (sent == null ? "nothing" : sent.buildingIds.Count + " buildings, " + sent.beltIds.Count + " belt tiles, by " + sent.dx + ", " + sent.dy + ", turns " + sent.turns) + "; storehouse now at " + pair[0].pos);
                    yield return Shot(dir, "ui-06o-group-moved.png");
                    if (!picked) grpWrong.Append("ui-06o-group-move-ghost.png: E on a group of 2 buildings picked nothing up\n");
                    else if (sent == null || sent.buildingIds.Count != 2) grpWrong.Append("ui-06o-group-moved.png: the click sent " + (sent == null ? "no MoveGroup" : "a MoveGroup with " + sent.buildingIds.Count + " buildings") + "\n");
                    else if ((pair[0].pos - keepPos[0] - new Vector2(sent.dx, sent.dy) * t).sqrMagnitude > 0.01f) grpWrong.Append("ui-06o-group-moved.png: the storehouse went from " + keepPos[0] + " to " + pair[0].pos + ", wanted a shift of " + sent.dx + ", " + sent.dy + " tiles\n");
                    // Back where they were for the shots after this one.
                    for (int i = 0; i < pair.Count; i++) pair[i].pos = keepPos[i];
                    foreach (var (b, from, to) in keepBelts) { b.from = from; b.to = to; }
                    ui.Placement.Cancel(); ui.ScriptedInput = null; ui.ClearGroup(); yield return Frames(1);
                }
                if (grpWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), grpWrong.ToString());
            }

            // 6j, 6k. A box over a wrecked forward base (9 Nov): every tower and junction a ruin, so the
            // first button is "Rebuild N (cost)", no Reinforce; pressed, one RebuildAll puts them back.
            {
                var wrecks = game.State.buildings.FindAll(x => x.kind == "arrow_tower" || x.kind == "belt_junction");
                var wasWrecked = new System.Collections.Generic.Dictionary<int, bool>();
                foreach (var w in wrecks) { wasWrecked[w.id] = w.wrecked; w.wrecked = true; }
                game.State.pile["wood"] = 600; game.State.pile["stone"] = 200;
                ui.GroupOf(wrecks.ConvertAll(x => x.id));
                yield return new WaitForSeconds(0.4f);
                Debug.Log("ui shot: ruins in the box " + ui.GroupCount);
                yield return Shot(dir, "ui-06j-ruins-group.png");
                Press("group restore");
                yield return new WaitForSeconds(0.6f);
                Debug.Log("ui shot: after Rebuild all, ruins left " + wrecks.FindAll(x => x.wrecked).Count);
                yield return Shot(dir, "ui-06k-rebuilt.png");
                ui.ClearGroup();
                foreach (var w in wrecks) w.wrecked = wasWrecked[w.id];
            }

            // 6l, 6m. The same ruins out of the hero's reach (13 Nov, Yassine: the walk distance flickered at every step):
            // the button is greyed with no number in it; pressed, the middle of the screen says "The hero needs to be
            // closer" with a line to the hero, and the hero walks there to do it (14 Nov). Checked into ui-overlaps.txt.
            {
                var wrecks = game.State.buildings.FindAll(x => x.kind == "arrow_tower");
                var heroWas = game.State.hero.pos;
                var ruinBefore = new System.Collections.Generic.Dictionary<int, bool>();
                foreach (var w in wrecks) { ruinBefore[w.id] = w.wrecked; w.wrecked = true; }
                game.State.pile["wood"] = 600; game.State.pile["stone"] = 200;
                game.FarReach = 6f;
                game.State.buildCircles.Clear();
                game.State.buildCircles.Add(new UiBuildCircle { pos = heroWas, radius = 6f });
                ui.GroupOf(wrecks.ConvertAll(x => x.id));
                yield return new WaitForSeconds(0.4f);
                yield return Shot(dir, "ui-06l-rebuild-greyed.png");
                var farWrong = new System.Text.StringBuilder();
                var rebuildBtn = System.Array.Find(ui.GetComponentsInChildren<UnityEngine.UI.Button>(), x => x.name == "group restore");
                var rebuildWords = rebuildBtn != null ? rebuildBtn.GetComponentInChildren<UnityEngine.UI.Text>() : null;
                string label = rebuildWords != null ? rebuildWords.text : "";
                // The count of ruins stays ("Rebuild 4"); no distance ("m", "walk") and no other number.
                string labelNoCount = System.Text.RegularExpressions.Regex.Replace(label, "^(Rebuild|Restore) \\d+", "$1");
                if (label.Contains("walk") || label.Contains(" m") || System.Text.RegularExpressions.Regex.IsMatch(labelNoCount, "\\d")) farWrong.Append("ui-06l-rebuild-greyed.png: the button still shows a distance: '" + label + "'\n");
                if (rebuildWords != null && rebuildWords.color != UiKit.TextDim) farWrong.Append("ui-06l-rebuild-greyed.png: the too far button is not grey\n");
                int sentBefore = game.Sent.Count;
                Press("group restore");
                yield return Frames(3);
                string message = ui.FarMessageShown;
                Debug.Log("ui shot: too far, label '" + label + "', message '" + message + "', sent " + (game.Sent.Count - sentBefore));
                yield return Shot(dir, "ui-06m-hero-closer.png");
                if (message != HollowtideUI.HeroCloserWords) farWrong.Append("ui-06m-hero-closer.png: the click said '" + message + "', wanted '" + HollowtideUI.HeroCloserWords + "'\n");
                // 14 Nov, Yassine: the message AND the walk: the first thing sent is the hero walking there.
                if (game.Sent.Count == sentBefore || !(game.Sent[sentBefore] is HeroMove)) farWrong.Append("ui-06m-hero-closer.png: the too far click did not walk the hero (sent " + (game.Sent.Count - sentBefore) + " command(s))\n");
                if (farWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), farWrong.ToString());
                ui.ClearGroup();
                ui.DropErrand();
                game.FarReach = 0f;
                game.State.buildCircles.Clear();
                foreach (var w in wrecks) w.wrecked = ruinBefore[w.id];
                game.Send(new HeroMove { pos = heroWas }, null);
                yield return new WaitForSeconds(2f);
            }

            // 6p. A box of 5 buildings while the hero walks to them (15 Nov, Yassine: "I still get the things trembling until
            // he arrives"). Each member out of reach says too_far, which used to drop its price from the line above the
            // buttons, so the panel changed size at every step. Now the panel's box, every part's place and size, and the
            // number of objects stay the same every frame of a 3 s walk; it may change once, when all five are in reach.
            {
                var shakeWrong = new System.Text.StringBuilder();
                var hf = game.State.hearthfire.id;
                var five = game.State.buildings.FindAll(x => !x.wrecked && x.id != hf);
                var centre = Vector2.zero;
                foreach (var b in five) centre += b.pos;
                if (five.Count > 0) centre /= five.Count;
                five.Sort((a, b) => (a.pos - centre).sqrMagnitude.CompareTo((b.pos - centre).sqrMagnitude));
                if (five.Count > 5) five.RemoveRange(5, five.Count - 5);
                if (five.Count < 5) shakeWrong.Append("ui-06p: fewer than 5 buildings in the fake game\n");
                else
                {
                    centre = Vector2.zero;
                    foreach (var b in five) centre += b.pos;
                    centre /= 5f;
                    var heroWas = game.State.hero.pos;
                    var hpWas = five.ConvertAll(x => x.hp);
                    five[0].hp = five[0].maxHp * 0.5f; five[1].hp = five[1].maxHp * 0.5f;
                    // Two ruins: Rebuild says too_far with its price while the hero is far (sim 73b2c7b), so its line is whole at once.
                    var wreckedWas = five.ConvertAll(x => x.wrecked);
                    five[3].wrecked = true; five[4].wrecked = true;
                    game.State.pile["wood"] = 600; game.State.pile["stone"] = 200;
                    const float reach = 6f;
                    game.FarReach = reach;
                    var start = centre + new Vector2(30f, 0f);
                    game.State.hero.pos = start;
                    ui.GroupOf(five.ConvertAll(x => x.id));
                    yield return new WaitForSeconds(0.4f);
                    int allBefore = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                    string firstKey = null, lastKey = null; int changes = 0, frames = 0, worstParts = 0, partsAtStart = ui.Group.ShownParts();
                    string firstDiff = null;
                    float t0 = Time.unscaledTime;
                    yield return Shot(dir, "ui-06p-group-hero-far.png");
                    // 15 Nov, design: a price does not depend on where the hero stands, so it shows from the first frame.
                    var rebuildBill = ui.Group.Bill(GroupPanel.Act.Rebuild, game.State);
                    Debug.Log("ui shot: 06p answers at the start: " + ui.Group.Answers());
                    bool priceAtStart = ui.Group.ShowsPrice;
                    if (rebuildBill.far == 0) shakeWrong.Append("ui-06p-group-hero-far.png: the two ruins did not answer too_far at the start, the step proves nothing\n");
                    else if (!priceAtStart || !rebuildBill.WholePrice) shakeWrong.Append("ui-06p-group-hero-far.png: the hero is far and the Rebuild price is not shown; it should show from the first frame\n");
                    while (Time.unscaledTime - t0 < 3f)
                    {
                        float k = (Time.unscaledTime - t0) / 3f;
                        game.State.hero.pos = Vector2.Lerp(start, centre, k);
                        yield return null;
                        frames++;
                        bool allNear = five.TrueForAll(x => (x.pos - game.State.hero.pos).magnitude <= reach);
                        string key = ui.Group.LayoutKey();
                        int parts = ui.Group.ShownParts();
                        if (parts != partsAtStart) worstParts = parts;
                        if (firstKey == null) firstKey = key;
                        if (lastKey != null && key != lastKey)
                        {
                            changes++;
                            if (!allNear && firstDiff == null) firstDiff = "at " + (Time.unscaledTime - t0).ToString("0.00") + " s, hero " + (centre - game.State.hero.pos).magnitude.ToString("0.0") + " m from the middle";
                        }
                        lastKey = key;
                    }
                    int allAfter = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                    Debug.Log("ui shot: group of 5 while the hero walks: " + frames + " frames, panel changed " + changes + " time(s), objects " + allBefore + " to " + allAfter + ", box " + ui.Group.ScreenBox);
                    yield return Shot(dir, "ui-06p-group-hero-near.png");
                    if (firstDiff != null) shakeWrong.Append("ui-06p-group-hero-far.png: the group panel moved while the hero walked to it, first " + firstDiff + "\n");
                    if (changes > (priceAtStart ? 0 : 1)) shakeWrong.Append("ui-06p-group-hero-near.png: the group panel changed " + changes + " times in a 3 s walk, wanted " + (priceAtStart ? "none (the price was there from the start)" : "at most once (all in reach)") + "\n");
                    if (worstParts != 0) shakeWrong.Append("ui-06p-group-hero-far.png: the group panel showed " + partsAtStart + " parts, then " + worstParts + " while the hero walked\n");
                    if (allAfter != allBefore) shakeWrong.Append("ui-06p-group-hero-near.png: " + (allAfter - allBefore) + " objects made while the hero walked to the group\n");
                    ui.ClearGroup();
                    game.FarReach = 0f;
                    for (int i = 0; i < five.Count; i++) { five[i].hp = hpWas[i]; five[i].wrecked = wreckedWas[i]; }
                    game.State.hero.pos = heroWas;
                    yield return Frames(2);
                }
                if (shakeWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), shakeWrong.ToString());
                game.Frozen = true;
            }

            // 6h, 6i. A wood gate from the palisade drag, selected: Reinforce to the stone gate at
            // its price, then pressed (8 Nov).
            {
                var g = game.State.walls.Find(w => w.kind == "gate");
                if (g == null) Debug.Log("ui shot: no gate on the map for 6h");
                else
                {
                    game.State.pile["block"] = 10;
                    ui.Select(g.id);
                    Mouse((g.from + g.to) / 2f + new Vector2(30, 30));
                    yield return new WaitForSeconds(0.4f);
                    yield return Shot(dir, "ui-06h-gate-reinforce.png");
                    Press("upgrade");
                    yield return new WaitForSeconds(0.4f);
                    Debug.Log("ui shot: gate is now " + g.kind + ", blocks " + game.State.Pile("block"));
                    yield return Shot(dir, "ui-06i-gate-stone.png");
                    ui.Select(0);
                }
            }

            // 7. The hero: the load menu over the storehouse.
            var store = game.State.buildings.Find(x => x.kind == "storehouse");
            // Stone arrows in the pile (9 Nov), plus a kind the catalog does not list: both on the
            // strip with their icons and both in the picker; iron arrows at zero are not shown.
            game.State.pile["stone_arrow"] = 25;
            game.State.pile["sharp_arrow"] = 4;
            game.State.pile["iron_arrow"] = 0;
            ui.OpenLoadMenu(store.id, store.pos);
            Mouse(new Vector2(-20, -14));
            yield return Frames(2);
            yield return Shot(dir, "ui-07-hero-load.png");
            game.State.pile.Remove("sharp_arrow");

            // 7b. The unloader selected with nothing picked and its list open, Clear at the end.
            ui.CloseLoadMenu();
            var unloader = game.State.buildings.Find(x => x.kind == "unloader");
            ui.Select(unloader.id);
            ui.OpenPickMenu(unloader.id, unloader.pos);
            yield return Shot(dir, "ui-07b-unloader-pick.png");

            // 7c. Stone picked: the Gives row shows it, the quiet line is gone.
            game.Send(new SetUnloaderItem { id = unloader.id, item = "stone" }, null);
            game.Answer(true);
            ui.CloseLoadMenu();
            yield return Frames(2);
            yield return Shot(dir, "ui-07c-unloader-picked.png");
            ui.Select(0);

            // 8. Carrying 10 coal, the mouse over the empty catapult says what a right click does.
            game.Send(new HeroLoad { storehouseId = store.id, item = "coal" }, null);
            game.Answer(true);
            game.Send(new HeroMove { pos = new Vector2(7, 11) }, null);
            game.Answer(true);
            game.State.hero.pos = new Vector2(7, 11);
            game.State.hero.stackItem2 = "arrow"; game.State.hero.stackCount2 = 3;   // a second column
            Mouse(new Vector2(9, 14));
            yield return Shot(dir, "ui-08-hero-carry.png");

            // 8b. Unload the coal into the Hearthfire: "+10 coal" under the pile, then the fire panel.
            game.Send(new HeroUnload { targetId = game.State.hearthfire.id }, null);
            game.Answer(true);
            yield return Frames(2);
            ui.Select(game.State.hearthfire.id);
            yield return Shot(dir, "ui-08b-fire-panel.png");
            ui.Select(0);

            // 8d is below. 8c. A ruined arrow tower selected: Rebuild and Clear.
            ui.Select(game.State.buildings.Find(x => x.wrecked).id);
            yield return Shot(dir, "ui-08c-ruin.png");
            ui.Select(0);

            // 8f: the damaged palisade selected, with how to mend it. 8e is the mine hover below. 8d. The mouse on a broken belt piece: dashed red and the repair hint.
            Mouse(new Vector2(-6, 4.5f));
            yield return Shot(dir, "ui-08d-belt-gap.png");

            // 8e. The mouse on the mine: why it is quiet; and the dead end belt post beside it.
            Mouse(new Vector2(13, -7));
            yield return Shot(dir, "ui-08e-quiet.png");
            ui.Select(game.State.walls.Find(w => w.hp < w.maxHp).id);
            yield return Shot(dir, "ui-08f-wall.png");
            ui.Select(0);

            // 8g. A forge ghost turned a quarter: its green input and orange output sockets.
            ui.PickTool("forge");
            ui.Placement.Rotate();
            Mouse(new Vector2(-14, -2));
            yield return Shot(dir, "ui-08g-sockets.png");
            ui.Placement.Cancel();

            // 8h. Belt auto-connect: click the mine, then the arrow tower; the proposed belt waits.
            ui.PickTool("belt");
            Mouse(new Vector2(13, -7), down: true, held: true); yield return Frames(1);
            Mouse(new Vector2(13, -7), up: true); yield return Frames(2);
            Mouse(new Vector2(13, -7)); yield return Frames(1);
            yield return Shot(dir, "ui-08h-route-from.png");
            // Click then click (13 Nov): the first building stays green after its click, the same green as a press and drag.
            int litAfterClick = ui.Placement.StartLit;
            Debug.Log("ui shot: route start lit " + litAfterClick);
            if (litAfterClick == 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-08h-route-from.png: the clicked building is not lit green as the route's start\n");
            Mouse(new Vector2(2, 12), down: true, held: true); yield return Frames(1);
            Mouse(new Vector2(2, 12), up: true); yield return Frames(2);
            Mouse(new Vector2(6, 4)); yield return Frames(1);
            yield return Shot(dir, "ui-08h-route.png");
            ui.Placement.Cancel();

            // 8j. Belt out of a building (13 Nov, Yassine): pressing ON the mine lights it green as the start; dragging
            // draws the game's belt out of it to the drag's tile. Pressing beside it lights nothing (a plain belt). Nothing
            // is laid: Cancel before the button lifts, so later shots see the same world.
            {
                var mine = game.State.buildings.Find(x => (x.pos - new Vector2(13, -7)).sqrMagnitude < 4f);
                var startWrong = new System.Text.StringBuilder();
                if (mine == null) startWrong.Append("ui-08j: no building near (13,-7) to start a belt from\n");
                else
                {
                    float half = (ui.Catalog.Row(mine.kind)?.size ?? 1f) / 2f;
                    ui.PickTool("belt");
                    Mouse(mine.pos, down: true, held: true); yield return Frames(1);
                    Mouse(mine.pos, held: true); yield return Frames(2);
                    int litOnPress = ui.Placement.StartLit;
                    yield return Shot(dir, "ui-08j-belt-start-lit.png");
                    var dragEnd = mine.pos + new Vector2(-7f, -5f);
                    Mouse(dragEnd, held: true); yield return Frames(3);
                    int litOnDrag = ui.Placement.StartLit;
                    string dragWords = ui.Placement.CursorText;
                    Debug.Log("ui shot: belt out of the " + mine.kind + ": lit on press " + litOnPress + ", on drag " + litOnDrag + ", words '" + dragWords + "'");
                    yield return Shot(dir, "ui-08j-belt-out-route.png");
                    // The far end lights too (13 Nov, "true for output"): the pointer on another building, the belt goes into it.
                    var target = game.State.buildings.Find(x => x.id != mine.id && x.kind != "belt_junction" && (x.pos - mine.pos).magnitude < 30f);
                    int litEnd = 0;
                    if (target != null)
                    {
                        Mouse(target.pos, held: true); yield return Frames(3);
                        litEnd = ui.Placement.EndLit;
                        Debug.Log("ui shot: belt into the " + target.kind + ": end lit " + litEnd + ", start lit " + ui.Placement.StartLit + ", words '" + ui.Placement.CursorText + "'");
                        yield return Shot(dir, "ui-08j-belt-into.png");
                        if (litEnd != target.id) startWrong.Append("ui-08j-belt-into.png: the pointer on the " + target.kind + " lit " + litEnd + ", wanted " + target.id + "\n");
                        if (ui.Placement.StartLit != mine.id) startWrong.Append("ui-08j-belt-into.png: the start went dark at the far end\n");
                    }
                    else startWrong.Append("ui-08j-belt-into.png: no second building within 30 m of the " + mine.kind + "\n");
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                    if (litOnPress != mine.id) startWrong.Append("ui-08j-belt-start-lit.png: pressing on the " + mine.kind + " lit " + litOnPress + ", wanted " + mine.id + "\n");
                    if (litOnDrag != mine.id) startWrong.Append("ui-08j-belt-out-route.png: the start went dark while dragging (" + litOnDrag + ")\n");

                    ui.PickTool("belt");
                    var beside = PlacementTool.SnapPoint(mine.pos + new Vector2(half + 0.5f, 0f));
                    Mouse(beside, down: true, held: true); yield return Frames(1);
                    Mouse(beside, held: true); yield return Frames(2);
                    int litBeside = ui.Placement.StartLit;
                    yield return Shot(dir, "ui-08j-belt-beside.png");
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                    if (litBeside != 0) startWrong.Append("ui-08j-belt-beside.png: pressing beside the " + mine.kind + " lit " + litBeside + ", wanted nothing\n");
                }
                if (startWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), startWrong.ToString());
            }

            // 8n. A belt drag bends (13 Nov, Yassine: "still can't bend", every PlaceBelt of his 23:09 game had two points).
            // At the level of the mouse: press, move one tile a frame 4 tiles east then 3 north, release; the command sent
            // must carry the corner. Once from the mine (pressed on a building), once from open ground. The log line shows
            // every point sent, and each step's sketch, so a failure says where the corner was lost.
            {
                var bendWrong = new System.Text.StringBuilder();
                var mine = game.State.buildings.Find(x => (x.pos - new Vector2(13, -7)).sqrMagnitude < 4f);
                var starts = new System.Collections.Generic.List<(string name, Vector2 at)>();
                if (mine != null) starts.Add(("from the mine", PlacementTool.SnapPoint(mine.pos)));
                starts.Add(("from open ground", PlacementTool.SnapPoint(new Vector2(-14, -2))));
                foreach (var (name, at) in starts)
                {
                    ui.PickTool("belt");
                    int sentBefore = game.Sent.Count;
                    float t = PlacementTool.Tile;
                    Mouse(at, down: true, held: true); yield return Frames(1);
                    var steps = new System.Text.StringBuilder();
                    for (int i = 1; i <= 4; i++) { Mouse(at + new Vector2(i * t, 0), held: true); yield return Frames(1); steps.Append(ui.Placement.CrossedCount).Append(' '); }
                    for (int j = 1; j <= 3; j++) { Mouse(at + new Vector2(4 * t, j * t), held: true); yield return Frames(1); steps.Append(ui.Placement.CrossedCount).Append(' '); }
                    if (name == "from open ground") yield return Shot(dir, "ui-08n-belt-bend.png");
                    Mouse(at + new Vector2(4 * t, 3 * t), up: true); yield return Frames(2);
                    PlaceBelt sent = null;
                    for (int i = sentBefore; i < game.Sent.Count; i++) if (game.Sent[i] is PlaceBelt pb) sent = pb;
                    string pts = sent == null ? "nothing sent" : string.Join(" ", sent.points.ConvertAll(q => "(" + q.x + "," + q.y + ")"));
                    Debug.Log("ui shot: belt drag " + name + ": tiles per step " + steps + "| sent " + pts);
                    var corner = at + new Vector2(4 * t, 0);
                    bool bends = sent != null && sent.points.Count >= 3 && sent.points.Exists(q => (q - corner).sqrMagnitude < 0.01f);
                    if (!bends) bendWrong.Append("ui-08o restore key: a belt drag " + name + " east 4 then north 3 sent " + pts + ", wanted a corner at " + corner + "\n");
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                }
                if (bendWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), bendWrong.ToString());
            }

            // 8n2. Pressed on a building, out one tile past its edge, then released on a belt one tile to the side (14 Nov,
            // his lumber camp: a 2 point stub beside the belt, the one tile turn taken for a wobble). The line sent must go
            // on into the belt tile. Checked into ui-overlaps.txt; no picture.
            {
                var mine = game.State.buildings.Find(x => (x.pos - new Vector2(13, -7)).sqrMagnitude < 4f);
                if (mine != null)
                {
                    float t = PlacementTool.Tile;
                    var at = PlacementTool.SnapPoint(mine.pos);
                    var row = ui.Catalog.Row(mine.kind);
                    float half = (row != null ? row.size : t) / 2f;
                    int k = 1;
                    while (Mathf.Abs(at.x - k * t - mine.pos.x) <= half) k++;
                    var outside = at + new Vector2(-k * t, 0);
                    var beltTile = outside + new Vector2(0, -t);
                    var temp = new UiBelt { id = 99001, from = beltTile + new Vector2(0, t / 2f), to = beltTile - new Vector2(0, t / 2f) };
                    game.State.belts.Add(temp);
                    ui.PickTool("belt");
                    int sentBefore = game.Sent.Count;
                    Mouse(at, down: true, held: true); yield return Frames(1);
                    for (int i = 1; i <= k; i++) { Mouse(at + new Vector2(-i * t, 0), held: true); yield return Frames(1); }
                    Mouse(beltTile, held: true); yield return Frames(1);
                    Mouse(beltTile, up: true); yield return Frames(2);
                    PlaceBelt sent = null;
                    for (int i = sentBefore; i < game.Sent.Count; i++) if (game.Sent[i] is PlaceBelt pb) sent = pb;
                    string pts = sent == null ? "nothing sent" : string.Join(" ", sent.points.ConvertAll(q => "(" + q.x + "," + q.y + ")"));
                    Debug.Log("ui shot: belt from the mine onto a belt one tile to the side: sent " + pts + (sent != null ? ", pressedOn " + sent.pressedOn : ""));
                    bool reaches = sent != null && sent.pressedOn == mine.id && (sent.points[sent.points.Count - 1] - beltTile).sqrMagnitude < 0.01f;
                    if (!reaches) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-08n2: pressed on the mine, released on a belt one tile to the side, sent " + pts + ", wanted the last point on " + beltTile + "\n");
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                    game.State.belts.Remove(temp);
                }
            }

            // 8n3. HisBuilds 9, 10, 18 through the real belt tool (14 Nov): the mouse moves one tile a frame, the command sent
            // must hold the expected corners. 9: out of the mine one tile, then west. 10: the same onto a line of his that
            // starts on that very tile. 18: a stair of 1 tile steps beside the mine. Checked into ui-overlaps.txt.
            {
                var mine = game.State.buildings.Find(x => (x.pos - new Vector2(13, -7)).sqrMagnitude < 4f);
                if (mine != null)
                {
                    float t = PlacementTool.Tile;
                    var row = ui.Catalog.Row(mine.kind);
                    float half = (row != null ? row.size : t) / 2f;
                    var inside = PlacementTool.SnapPoint(mine.pos + new Vector2(0, -half + t / 2f));   // its bottom row
                    var outTile = inside + new Vector2(0, -t);
                    var cases = new System.Collections.Generic.List<(string name, Vector2[] path, Vector2[] want, bool lineBelow)>
                    {
                        ("9 unloader: one tile out then west", new[] { outTile, outTile + new Vector2(-t, 0), outTile + new Vector2(-2 * t, 0), outTile + new Vector2(-3 * t, 0) },
                            new[] { inside, outTile, outTile + new Vector2(-3 * t, 0) }, false),
                        ("10 mine onto his line starting under it", new[] { outTile, outTile + new Vector2(-t, 0), outTile + new Vector2(-2 * t, 0) },
                            new[] { inside, outTile, outTile + new Vector2(-2 * t, 0) }, true),
                        ("18 stair beside the mine", new[] { outTile, outTile + new Vector2(t, 0), outTile + new Vector2(t, -t), outTile + new Vector2(2 * t, -t), outTile + new Vector2(2 * t, -2 * t) },
                            new[] { inside, outTile, outTile + new Vector2(t, 0), outTile + new Vector2(t, -t), outTile + new Vector2(2 * t, -t), outTile + new Vector2(2 * t, -2 * t) }, false),
                    };
                    var hisWrong = new System.Text.StringBuilder();
                    foreach (var (name, path, want, lineBelow) in cases)
                    {
                        var temp = new System.Collections.Generic.List<UiBelt>();
                        if (lineBelow)
                            for (int k = 0; k < 4; k++)
                            {
                                var c0 = outTile + new Vector2(-k * t, 0);
                                temp.Add(new UiBelt { id = 99100 + k, from = c0 + new Vector2(t / 2f, 0), to = c0 - new Vector2(t / 2f, 0) });
                            }
                        game.State.belts.AddRange(temp);
                        ui.PickTool("belt");
                        int sentBefore = game.Sent.Count;
                        Mouse(inside, down: true, held: true); yield return Frames(1);
                        foreach (var q in path) { Mouse(q, held: true); yield return Frames(1); }
                        Mouse(path[path.Length - 1], up: true); yield return Frames(2);
                        PlaceBelt sent = null;
                        for (int i = sentBefore; i < game.Sent.Count; i++) if (game.Sent[i] is PlaceBelt pb) sent = pb;
                        string pts = sent == null ? "nothing sent" : string.Join(" ", sent.points.ConvertAll(q => "(" + q.x + "," + q.y + ")"));
                        Debug.Log("ui shot: HisBuilds " + name + ": sent " + pts);
                        bool same = sent != null && sent.points.Count == want.Length;
                        for (int i = 0; same && i < want.Length; i++) same = (sent.points[i] - want[i]).sqrMagnitude < 0.01f;
                        if (!same) hisWrong.Append("ui-08n3 HisBuilds " + name + ": sent " + pts + ", wanted " + string.Join(" ", System.Array.ConvertAll(want, q => "(" + q.x + "," + q.y + ")")) + "\n");
                        ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                        foreach (var b in temp) game.State.belts.Remove(b);
                    }
                    if (hisWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), hisWrong.ToString());
                }
            }

            // 8n4. HisBuilds 5, the entry chosen by the pointer (14 Nov, the 18:35 build kept port 8 W while the pointer was on
            // port 12 N). Two drags into the storehouse with the fake game answering ports like world: released by the north
            // edge, the belt ends on the north port above the pointer; released by the south edge, on the south port below it.
            // 8n5. HisBuilds 26, the ghost is what gets laid: a zigzag drag, the last ghost shown before the release must be
            // the line the game lays, tile for tile. Both checked into ui-overlaps.txt, one picture each.
            {
                var portWrong = new System.Text.StringBuilder();
                var entryStore = game.State.buildings.Find(x => x.kind == "storehouse" && !x.wrecked);
                var storeRow = entryStore != null ? ui.Catalog.Row(entryStore.kind) : null;
                if (storeRow == null) portWrong.Append("ui-08n4: no storehouse in the fake game\n");
                else
                {
                    float t = PlacementTool.Tile, half = storeRow.size / 2f;
                    var sc = entryStore.pos;
                    game.PortsOn = true;
                    var drags = new System.Collections.Generic.List<(string name, Vector2 start, Vector2 step, int steps, Vector2 release, Vector2 want, string shot)>
                    {
                        ("north edge from the west", sc + new Vector2(-half - 4.5f * t, half + 0.5f * t), new Vector2(t, 0), 4,
                            sc + new Vector2(-half + 0.5f * t, half - 0.1f * t), sc + new Vector2(-half + 0.5f * t, half + 0.5f * t), "ui-08n4-entry-north.png"),
                        ("south edge from below", sc + new Vector2(-half + 0.5f * t, -half - 4.5f * t), new Vector2(0, t), 4,
                            sc + new Vector2(-half + 0.5f * t, -half + 0.1f * t), sc + new Vector2(-half + 0.5f * t, -half - 0.5f * t), "ui-08n4-entry-south.png"),
                    };
                    foreach (var (name, start, step, steps, release, want, shot) in drags)
                    {
                        ui.PickTool("belt");
                        int sentBefore = game.Sent.Count;
                        Mouse(start, down: true, held: true); yield return Frames(1);
                        for (int i = 1; i <= steps; i++) { Mouse(start + step * i, held: true); yield return Frames(1); }
                        Mouse(release, held: true); yield return Frames(3);
                        yield return Shot(dir, shot);
                        Mouse(release, up: true); yield return Frames(2);
                        PlaceBelt sent = null;
                        for (int i = sentBefore; i < game.Sent.Count; i++) if (game.Sent[i] is PlaceBelt pb) sent = pb;
                        string pts = sent == null ? "nothing sent" : string.Join(" ", sent.points.ConvertAll(q => "(" + q.x + "," + q.y + ")"));
                        Debug.Log("ui shot: HisBuilds 5, released by the " + name + ": sent " + pts + ", wanted the end on (" + want.x + "," + want.y + ")");
                        bool ends = sent != null && sent.points.Count >= 2 && (sent.points[sent.points.Count - 1] - want).sqrMagnitude < 0.01f;
                        if (!ends) portWrong.Append(shot + ": released by the " + name + ", sent " + pts + ", wanted the last point on the port at (" + want.x + "," + want.y + ")\n");
                        ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                    }
                    game.PortsOn = false;
                }

                // 8n5: right 3, up 1, right 3, up 1, right 2 on open ground west of the Hearthfire.
                {
                    float t = PlacementTool.Tile;
                    var start = PlacementTool.SnapPoint(game.State.hearthfire.pos + new Vector2(-14 * t, 6 * t));
                    var moves = new[] { new Vector2(t, 0), new Vector2(t, 0), new Vector2(t, 0), new Vector2(0, t), new Vector2(t, 0), new Vector2(t, 0), new Vector2(t, 0), new Vector2(0, t), new Vector2(t, 0), new Vector2(t, 0) };
                    ui.PickTool("belt");
                    int sentBefore = game.Sent.Count, beltsBefore = game.State.belts.Count;
                    var at = start;
                    Mouse(at, down: true, held: true); yield return Frames(1);
                    foreach (var m in moves) { at += m; Mouse(at, held: true); yield return Frames(1); }
                    yield return Frames(3);
                    var ghost = new System.Collections.Generic.List<Vector2>(ui.Placement.LastGhost);
                    yield return Shot(dir, "ui-08n5-ghost-before-release.png");
                    Mouse(at, up: true); yield return new WaitForSeconds(0.4f);
                    PlaceBelt sent = null;
                    for (int i = sentBefore; i < game.Sent.Count; i++) if (game.Sent[i] is PlaceBelt pb) sent = pb;
                    // What the fake game laid: the tile centres of the new belt pieces, against the ghost's tiles.
                    var laidTiles = new System.Collections.Generic.HashSet<Vector2>();
                    for (int i = beltsBefore; i < game.State.belts.Count; i++) { var b = game.State.belts[i]; laidTiles.Add(PlacementTool.SnapPoint((b.from + b.to) / 2f)); }
                    var ghostTiles = new System.Collections.Generic.HashSet<Vector2>();
                    for (int i = 0; i + 1 < ghost.Count; i++)
                    {
                        var a = ghost[i]; var b = ghost[i + 1];
                        int n = Mathf.RoundToInt(Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)) / t);
                        for (int k = 0; k <= n; k++) ghostTiles.Add(PlacementTool.SnapPoint(Vector2.Lerp(a, b, n == 0 ? 0 : (float)k / n)));
                    }
                    string W(System.Collections.Generic.IEnumerable<Vector2> ps) { var l = new System.Collections.Generic.List<string>(); foreach (var q in ps) l.Add("(" + q.x + "," + q.y + ")"); return string.Join(" ", l); }
                    bool sameSent = sent != null && sent.points.Count == ghost.Count;
                    for (int i = 0; sameSent && i < ghost.Count; i++) sameSent = (sent.points[i] - ghost[i]).sqrMagnitude < 0.01f;
                    bool sameLaid = laidTiles.Count == 0 || laidTiles.SetEquals(ghostTiles);   // pieces as tiles when the fake lays per tile
                    Debug.Log("ui shot: HisBuilds 26 zigzag: ghost " + W(ghost) + " | sent " + (sent == null ? "nothing" : W(sent.points)) + " | laid " + laidTiles.Count + " tiles, ghost " + ghostTiles.Count + " tiles");
                    yield return Shot(dir, "ui-08n5-laid.png");
                    if (ghost.Count < 2) portWrong.Append("ui-08n5-ghost-before-release.png: no ghost shown for the zigzag drag\n");
                    else if (!sameSent) portWrong.Append("ui-08n5-laid.png: the ghost " + W(ghost) + " but sent " + (sent == null ? "nothing" : W(sent.points)) + "\n");
                    else if (!sameLaid) portWrong.Append("ui-08n5-laid.png: the ghost covers " + ghostTiles.Count + " tiles, the game laid " + laidTiles.Count + " others\n");
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                }

                // 8n6. A router stuck with an item none of its exits takes (sim NoTaker): the "Stuck: <item>" tag over it.
                {
                    // One the camera sees, so its tag can show.
                    var cam = Camera.main;
                    bool OnScreen(Vector2 p) { if (cam == null) return true; var q = cam.WorldToViewportPoint(Ghost.Ground(p)); return q.z > 0 && q.x > 0.1f && q.x < 0.9f && q.y > 0.15f && q.y < 0.85f; }
                    var stuckOn = game.State.buildings.Find(x => !x.wrecked && x.hasHopper && !string.IsNullOrEmpty(x.hopper.item) && OnScreen(x.pos))
                        ?? game.State.buildings.Find(x => !x.wrecked && x.hasHopper && !string.IsNullOrEmpty(x.hopper.item));
                    if (stuckOn == null) portWrong.Append("ui-08n6: no building with a hopper to mark stuck\n");
                    else
                    {
                        var keepIdle = stuckOn.idle;
                        stuckOn.idle = "NoTaker";
                        ui.Select(0); yield return Frames(3);
                        var tags = ui.Overlay.StuckTags();
                        Debug.Log("ui shot: stuck tag on " + stuckOn.kind + ": " + (tags.Count == 0 ? "none" : string.Join(", ", tags)));
                        yield return Shot(dir, "ui-08n6-stuck-tag.png");
                        if (tags.Count == 0) portWrong.Append("ui-08n6-stuck-tag.png: a " + stuckOn.kind + " with idle NoTaker shows no 'Stuck' tag\n");
                        else if (!tags.Exists(x => x.StartsWith("Stuck: "))) portWrong.Append("ui-08n6-stuck-tag.png: the tag says '" + tags[0] + "', wanted 'Stuck: <item>'\n");
                        stuckOn.idle = keepIdle;
                    }
                }
                if (portWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), portWrong.ToString());
            }

            // 8o. A drawn belt laid only up to a blocking tile (13 Nov evening, his row through a mine: 2 of 7 tiles, silently).
            // The ghost: green up to the mine, the mine's tile red, the rest dim and crossed, "Stops here: N of M tiles. The mine
            // is in the way". After the release a toast "Laid N of M tiles: the mine is in the way".
            {
                var cutWrong = new System.Text.StringBuilder();
                var mine = game.State.buildings.Find(x => (x.pos - new Vector2(13, -7)).sqrMagnitude < 4f);
                if (mine == null) cutWrong.Append("ui-08o: no mine near (13,-7)\n");
                else
                {
                    float t = PlacementTool.Tile;
                    var from = PlacementTool.SnapPoint(mine.pos + new Vector2(-4 * t, 0));
                    game.CutBeltOnBuilding = mine.id;
                    ui.PickTool("belt");
                    Mouse(from, down: true, held: true); yield return Frames(1);
                    for (int i = 1; i <= 8; i++) { Mouse(from + new Vector2(i * t, 0), held: true); yield return Frames(1); }
                    yield return Frames(3);
                    string ghostWords = ui.Placement.CursorText ?? "";
                    Debug.Log("ui shot: belt through the mine: words '" + ghostWords + "'");
                    yield return Shot(dir, "ui-08o-belt-cut-at-mine.png");
                    if (!ghostWords.Contains("Stops here:") || !ghostWords.Contains("mine is in the way")) cutWrong.Append("ui-08o-belt-cut-at-mine.png: the ghost says '" + ghostWords + "', wanted 'Stops here: N of M tiles. The mine is in the way'\n");
                    ui.Placement.lastCutWords = null;
                    Mouse(from + new Vector2(8 * t, 0), up: true); yield return Frames(3);
                    Debug.Log("ui shot: belt through the mine: toast '" + ui.Placement.lastCutWords + "'");
                    yield return Shot(dir, "ui-08o-belt-cut-toast.png");
                    if (ui.Placement.lastCutWords == null || !ui.Placement.lastCutWords.StartsWith("Laid ")) cutWrong.Append("ui-08o-belt-cut-toast.png: no 'Laid N of M tiles' toast after the release\n");
                    game.CutBeltOnBuilding = 0;
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                }
                if (cutWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), cutWrong.ToString());
            }

            // 8p. The build circle at dusk and dawn (14 Nov, sim 84e85c0: 40 tiles by day, 9 at night): the ring slides down over a
            // second with "At night you can only build near the hero", and back up at dawn. With no tool in hand.
            {
                var reachWrong = new System.Text.StringBuilder();
                float t = PlacementTool.Tile;
                bool added = game.State.buildCircles.Count == 0;
                if (added) game.State.buildCircles.Add(new UiBuildCircle { pos = game.State.hero.pos, radius = 40 * t });
                var keep = game.State.buildCircles[0];
                game.State.buildCircles[0] = new UiBuildCircle { pos = keep.pos, radius = 40 * t };
                ui.Placement.Cancel(); yield return Frames(3);
                ui.Placement.LastReachWords = null;
                game.State.buildCircles[0] = new UiBuildCircle { pos = keep.pos, radius = 9 * t };
                yield return new WaitForSecondsRealtime(0.4f);
                float mid = ui.Placement.ShownReach;
                yield return Shot(dir, "ui-08p-night-circle-shrinking.png");
                yield return new WaitForSecondsRealtime(0.9f);
                float end = ui.Placement.ShownReach;
                yield return Shot(dir, "ui-08p-night-circle.png");
                Debug.Log("ui shot: night circle: mid slide " + mid + ", after " + end + ", words '" + ui.Placement.LastReachWords + "'");
                if (!(mid < 40 * t - 0.5f && mid > 9 * t + 0.5f)) reachWrong.Append("ui-08p-night-circle-shrinking.png: 0.4 s into the shrink the ring is " + mid + " m, wanted between " + 9 * t + " and " + 40 * t + "\n");
                if (Mathf.Abs(end - 9 * t) > 0.05f) reachWrong.Append("ui-08p-night-circle.png: after the shrink the ring is " + end + " m, wanted " + 9 * t + "\n");
                if (ui.Placement.LastReachWords != PlacementTool.NightReachWords) reachWrong.Append("ui-08p-night-circle.png: no '" + PlacementTool.NightReachWords + "' line at dusk\n");
                game.State.buildCircles[0] = new UiBuildCircle { pos = keep.pos, radius = 40 * t };
                yield return new WaitForSecondsRealtime(1.3f);
                if (ui.Placement.LastReachWords != PlacementTool.DayReachWords || Mathf.Abs(ui.Placement.ShownReach - 40 * t) > 0.05f) reachWrong.Append("ui-08p: at dawn the ring is " + ui.Placement.ShownReach + " m with '" + ui.Placement.LastReachWords + "', wanted " + 40 * t + " m and the day line\n");
                if (added) game.State.buildCircles.RemoveAt(0); else game.State.buildCircles[0] = keep;
                yield return new WaitForSecondsRealtime(PlacementTool.ReachShowFor);
                if (reachWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), reachWrong.ToString());
            }

            // 8k. The "Tonight:" line with 7 and 10 kinds (13 Nov, night 5 ran off the screen): short words, at most two
            // lines, inside the screen. The night that was set comes back after.
            {
                var keepNight = new System.Collections.Generic.List<UiNightGroup>(game.State.nextNight);
                string[] kinds = { "runner", "bone_archer", "mire_eel", "carrion_kite", "drowned", "shield_husk", "rift_ox", "brute", "wisp", "dragon" };
                foreach (int many in new[] { 7, 10 })
                {
                    game.State.nextNight.Clear();
                    for (int k = 0; k < many; k++) game.State.nextNight.Add(new UiNightGroup { enemy = kinds[k], swarms = k == 0 ? 5 : 1, count = k == 0 ? 159 : 16 - k, secondsApart = 15f });
                    yield return Frames(35);   // the line refreshes every 30 frames
                    var label = ui.NightLabel;
                    string shot = "ui-08k-tonight-" + many + ".png";
                    yield return Shot(dir, shot);
                    var nightWrong = new System.Text.StringBuilder();
                    if (label == null || !label.gameObject.activeInHierarchy) Debug.Log("ui shot: " + shot + ": the Tonight line is hidden now (night or guided), not checked");
                    else
                    {
                        int lines = label.cachedTextGenerator.lineCount;
                        var corners = new Vector3[4]; label.rectTransform.GetWorldCorners(corners);
                        float wide = label.preferredWidth * label.canvas.scaleFactor;
                        Debug.Log("ui shot: " + shot + ": " + lines + " line(s), '" + label.text + "'");
                        if (lines > 2) nightWrong.Append(shot + ": the Tonight line takes " + lines + " lines, wanted 2 at most\n");
                        if (corners[0].x < 0f || corners[2].x > Screen.width) nightWrong.Append(shot + ": the Tonight line's box leaves the screen\n");
                        if (lines == 1 && wide > Screen.width) nightWrong.Append(shot + ": the Tonight line is wider than the screen\n");
                    }
                    if (nightWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), nightWrong.ToString());
                }
                game.State.nextNight.Clear(); game.State.nextNight.AddRange(keepNight);
                yield return Frames(35);
            }

            // 8l. A click on a tree clump opens its card: what is left as a bar (13 Nov, deposits and mines). Then a deposit
            // that never runs out, with its mines. The fake numbers stand in until sim and world send them.
            {
                ui.Placement.Cancel();
                var nodeWrong = new System.Text.StringBuilder();
                var trees = game.State.nodes.Find(n => n.kind == "woods");
                var rock = game.State.nodes.Find(n => n.kind != "woods");
                if (trees != null)
                {
                    trees.maxRemaining = Mathf.Max(trees.remaining, 1) * 2;
                    Mouse(trees.pos, down: true); yield return Frames(2);
                    Mouse(trees.pos); yield return Frames(2);
                    string words = ui.NodeCardWords;
                    Debug.Log("ui shot: tree card '" + words + "'");
                    yield return Shot(dir, "ui-08l-node-trees.png");
                    if (!words.StartsWith("Trees") || !words.Contains(" left")) nodeWrong.Append("ui-08l-node-trees.png: the tree card reads '" + words + "'\n");
                    trees.maxRemaining = 0;
                }
                else nodeWrong.Append("ui-08l: no tree clump on the shot map\n");
                if (rock != null)
                {
                    rock.unlimited = true; rock.mines = 2; rock.mineCap = 4;
                    Mouse(rock.pos, down: true); yield return Frames(2);
                    Mouse(rock.pos); yield return Frames(2);
                    string words = ui.NodeCardWords;
                    Debug.Log("ui shot: deposit card '" + words + "'");
                    yield return Shot(dir, "ui-08l-node-deposit.png");
                    if (!words.Contains("Unlimited") || !words.Contains("Mines here: 2 of 4")) nodeWrong.Append("ui-08l-node-deposit.png: the deposit card reads '" + words + "'\n");
                    rock.unlimited = false; rock.mines = 0; rock.mineCap = 0;
                }
                ui.HideNodeCard();
                yield return Frames(2);
                if (nodeWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), nodeWrong.ToString());
            }

            // 8m. Several units of three kinds selected (13 Nov, Yassine: "mostly their image"): one picture tile a kind
            // with "xN" on it, the name small under it and a thin health bar; no text list.
            {
                var ids = new System.Collections.Generic.List<int>();
                var kindsSeen = new System.Collections.Generic.HashSet<string>();
                var st = game.State;
                // The fake map has only archers: two knights and a pyromancer join for this shot and leave after it.
                int unitsBefore = st.unitCount;
                var near = st.unitCount > 0 ? st.units[0].pos : st.hero.pos;
                st.units[st.unitCount++] = new UiActor { id = 990001, kind = "knight", pos = near + new Vector2(1.5f, 0), hp = 40, maxHp = 60 };
                st.units[st.unitCount++] = new UiActor { id = 990002, kind = "knight", pos = near + new Vector2(2.5f, 0), hp = 60, maxHp = 60 };
                st.units[st.unitCount++] = new UiActor { id = 990003, kind = "pyromancer", pos = near + new Vector2(1.5f, 1), hp = 10, maxHp = 35 };
                for (int i = 0; i < st.unitCount; i++)
                    if (st.units[i].kind == "archer" || st.units[i].kind == "knight" || st.units[i].kind == "pyromancer") { ids.Add(st.units[i].id); kindsSeen.Add(st.units[i].kind); }
                ui.SelectUnits(ids);
                yield return Frames(3);
                string tiles = ui.GroupTileWords;
                Debug.Log("ui shot: group tiles '" + tiles + "' from " + ids.Count + " units, " + kindsSeen.Count + " kinds");
                yield return Shot(dir, "ui-08m-group-pictures.png");
                var groupWrong = new System.Text.StringBuilder();
                if (kindsSeen.Count < 3) groupWrong.Append("ui-08m-group-pictures.png: the shot map has " + kindsSeen.Count + " of the 3 unit kinds, the shot shows fewer tiles\n");
                foreach (var k in kindsSeen) if (!tiles.ToLowerInvariant().Contains(k)) groupWrong.Append("ui-08m-group-pictures.png: no tile for " + k + " in '" + tiles + "'\n");
                if (groupWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), groupWrong.ToString());
                ui.ClearGroup();
                st.unitCount = unitsBefore;
                yield return Frames(2);
            }

            // 8h2. A blocked click (13 Nov, the refused side file): a belt tap on the Hearthfire, which gives
            // nothing out, sends nothing and is noted once, with the words the screen shows, however many frames pass.
            {
                ui.PickTool("belt");
                int blockedBefore = game.Blocked.Count;
                var fire = game.State.hearthfire.pos;
                Mouse(fire, down: true, held: true); yield return Frames(1);
                Mouse(fire, up: true); yield return Frames(2);
                Mouse(fire); yield return Frames(6);
                int notes = game.Blocked.Count - blockedBefore;
                string seen = ui.Placement.CursorText;
                var last = notes > 0 ? game.Blocked[game.Blocked.Count - 1] : default;
                Debug.Log("ui shot: blocked click noted " + notes + " time(s): " + last.tried + ", " + last.reason + ", '" + last.words + "', cursor '" + seen + "'");
                var blockedWrong = new System.Text.StringBuilder();
                if (notes != 1) blockedWrong.Append("blocked click: noted " + notes + " times, wanted once\n");
                else if (last.tried != "PlaceBelt" || last.reason != "gives_nothing" || string.IsNullOrEmpty(last.words) || seen == null || !seen.Contains(last.words))
                    blockedWrong.Append("blocked click: noted '" + last.words + "' (" + last.reason + "), the screen shows '" + seen + "'\n");
                if (blockedWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), blockedWrong.ToString());
                ui.Placement.Cancel();
            }

            // 8i. A lumber camp in hand (11 Nov): its reach ring, the tree patches lit green inside, red
            // just outside, so "No trees in reach" shows before the click.
            var reachWoods = game.State.nodes.Find(n => n.kind == "woods");
            if (reachWoods != null)
            {
                ui.PickTool("lumber_camp");
                Mouse(reachWoods.pos + new Vector2(reachWoods.radius + 4f, 0));
                yield return Frames(3);
                Debug.Log("ui shot: camp near the woods: " + ui.Placement.CursorText);
                yield return Shot(dir, "ui-08i-camp-reach.png");
                Mouse(reachWoods.pos + new Vector2(reachWoods.radius + 9f, 0));
                yield return Frames(3);
                Debug.Log("ui shot: camp too far: " + ui.Placement.CursorText);
                yield return Shot(dir, "ui-08j-camp-too-far.png");
                ui.Placement.Cancel();
                // The game has not answered yet (the real game, a frame or two on a new spot): the words are
                // "Checking..." and never the UI's own count or verdict (12 Nov sweep).
                game.LateChecks = true;
                ui.PickTool("lumber_camp");
                Mouse(reachWoods.pos + new Vector2(reachWoods.radius + 6.5f, 1.5f));   // a spot not asked before: its answer is not known
                yield return Frames(3);
                string waiting = ui.Placement.CursorText;
                Debug.Log("ui shot: camp before the game answers: '" + waiting + "'");
                if (waiting != "Checking...") System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-08i-camp-reach.png: before the game answered the ghost said '" + waiting + "', not Checking...\n");
                game.LateChecks = false;
                ui.Placement.Cancel();
            }

            // 9a. The glowing side (10 Nov): one rift wakes, the banner says which with an arrow, the
            // minimap pulses it; a dry tower blinks red on the minimap.
            game.SetPhase(UiPhase.Dusk, 30f);
            game.State.wakingRifts.Clear();
            game.State.wakingRifts.Add(game.State.rifts[0].id);
            var dryTower = game.State.buildings.Find(b => !b.wrecked && ui.Catalog.Row(b.kind) != null && ui.Catalog.Row(b.kind).isTower);
            if (dryTower != null) dryTower.dry = true;
            focus = new Vector3(0, 0, 22);
            Mouse(new Vector2(-20, -14));
            yield return new WaitForSeconds(0.6f);
            Debug.Log("ui shot: dusk wakes '" + ui.BannerWakes + "', dry tower " + (dryTower != null ? dryTower.kind : "none") + ", rifts " + game.State.rifts.Count);
            yield return Shot(dir, "ui-09a-rift-wakes.png");

            // 9. Dusk: the banner and tonight's wave over the outpost. A boss night: every rift wakes.
            game.SetPhase(UiPhase.Dusk, 30f);
            foreach (var wr in game.State.rifts) if (!game.State.wakingRifts.Contains(wr.id)) game.State.wakingRifts.Add(wr.id);
            game.State.rifts[0].nextWave.Add(new UiWaveEntry { enemyKind = "rift_mother", count = 1 });   // a boss night
            focus = new Vector3(0, 0, 22);
            // Two hurt runners: one in sight (body and bar), one in the fog north of y 32 (neither).
            game.AddEnemy("runner", new Vector2(-8, 29), 12, 30);
            game.AddEnemy("runner", new Vector2(8, 36), 12, 30);
            Mouse(new Vector2(-20, -14));
            yield return new WaitForSeconds(0.6f);
            Debug.Log("ui shot: boss dusk wakes '" + ui.BannerWakes + "'");
            yield return Shot(dir, "ui-09-dusk.png");

            // 10. Night: enemies, the empty catapult alarm, a selected tower with its target rule,
            //    the mouse over the arrow tower saying how well it is fed.
            focus = new Vector3(0, 0, 6);
            game.SetPhase(UiPhase.Night, 95f);
            for (int i = 0; i < 8; i++) game.AddEnemy(i % 4 == 0 ? "bone_archer" : "runner", new Vector2(-6 + i * 2.2f, 24 + (i % 3)), 10 + i * 2.5f, 30);
            ui.Select(game.State.buildings.Find(b => b.kind == "ballista_mast").id);
            yield return Frames(2); // let the camera come back before aiming the mouse
            Mouse(new Vector2(2, 12));
            yield return new WaitForSeconds(3.8f);
            yield return Shot(dir, "ui-10-night.png");

            // 10a. Under attack and enemy spotted (10 Nov): rings on the minimap, two chips above it;
            // Home jumps to the newest alert.
            game.State.attackPings.Add(new UiPing { pos = new Vector2(-6, 20), age = 0.4f, kind = UiPing.Wall });
            game.State.spottedPings.Add(new UiPing { pos = new Vector2(14, 30), age = 1.2f, kind = "runner" });
            yield return Frames(4);
            var jumpTo = ui.LastAlert(game.State);
            ui.ScriptedInput = new UiInput { mouse = ToScreen(new Vector2(2, 12)), home = true };
            yield return Frames(2);
            Debug.Log("ui shot: alerts '" + ui.AlertWords + "', Home jumps to " + jumpTo);
            yield return Shot(dir, "ui-10a-alerts.png");
            game.State.attackPings.Clear(); game.State.spottedPings.Clear();

            // 10a2. Flyers coming, bats or kites (19 Nov, Yassine: "Aerial attack spotted", no need to say where): the chip,
            // an amber ring on the minimap, a click on the chip jumps the camera there.
            {
                var at = new Vector2(16, 18);
                game.AirAt = at;
                yield return Frames(4);
                string airWords = ui.AlertWords;
                Press("alert 0");
                yield return Frames(3);
                Debug.Log("ui shot: air alert '" + airWords + "' at " + at);
                yield return Shot(dir, "ui-10a2-air-alert.png");
                if (!airWords.Contains("Aerial attack spotted"))
                    System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-10a2 air alert: chip reads '" + airWords + "'\n");
                game.AirAt = null;
                yield return Frames(2);
            }

            // 10a3. A boss coming (19 Nov, Yassine: "an alert of which boss, and tell the player to be ready"): a strong chip with its
            // picture and name, the wave panel says it too; again when it appears.
            {
                string bossKind = ui.Catalog.enemyOrder.Find(k => ui.Catalog.IsBoss(k));
                var bossWrong = new System.Text.StringBuilder();
                if (bossKind == null) bossWrong.Append("ui-10a3 boss alert: no boss kind in content\n");
                else
                {
                    game.BossComing = bossKind; game.BossAt = new Vector2(12, 30); game.BossHere = false;
                    yield return Frames(4);
                    string coming = ui.AlertWords, waveLine = ui.WaveBossLine;
                    Debug.Log("ui shot: boss coming '" + coming + "', wave '" + waveLine + "'");
                    yield return Shot(dir, "ui-10a3-boss-coming.png");
                    string name = ContentData.Traits(bossKind).displayName ?? ui.Catalog.EnemyName(bossKind);
                    if (!coming.Contains(name + " is coming")) bossWrong.Append("ui-10a3 boss alert: chip reads '" + coming + "'\n");
                    if (waveLine == null || !waveLine.Contains(name)) bossWrong.Append("ui-10a3 boss alert: wave panel reads '" + waveLine + "'\n");
                    game.BossHere = true;
                    yield return Frames(4);
                    Debug.Log("ui shot: boss here '" + ui.AlertWords + "'");
                    yield return Shot(dir, "ui-10a4-boss-here.png");
                    if (!ui.AlertWords.Contains(name)) bossWrong.Append("ui-10a4 boss alert: chip reads '" + ui.AlertWords + "'\n");
                    game.BossComing = null; game.BossHere = false;
                    yield return Frames(2);
                }
                if (bossWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), bossWrong.ToString());
            }

            // 10a5. A refiner's fixed sides (19 Nov): its card has Turn, which turns it a quarter where it stands.
            {
                var mill = new UiBuilding { id = 9100, kind = "sawmill", pos = PlacementTool.SnapPoint(game.State.hearthfire.pos + new Vector2(8, -6)), rotation = 0, hp = 150, maxHp = 150 };
                game.State.buildings.Add(mill);
                ui.ClearPicks(); ui.Select(mill.id);
                yield return Frames(3);
                yield return Shot(dir, "ui-10a5-refiner-turn.png");
                Press("card turn");
                yield return Frames(3);
                Debug.Log("ui shot: refiner turned to " + mill.rotation);
                if (mill.rotation != 90) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "ui-10a5 refiner turn: rotation " + mill.rotation + ", wanted 90\n");
                ui.ClearPicks();
                game.State.buildings.Remove(mill);
                yield return Frames(2);
            }

            // 10a6. The step card is the Tutorial's alone (19 Nov, Yassine: the tutorial is separate from the game): a plain game with a
            // checklist shows none. Then the Tutorial's steps one at a time with an icon in the line, Done, the next step sliding in,
            // three gold spots on the ground and the gold belt demonstration.
            {
                var listWrong = new System.Text.StringBuilder();
                game.DayChecks = new System.Collections.Generic.List<UiCheck>
                {
                    new UiCheck { id = "camps", done = true },
                    new UiCheck { id = "towers", why = "too_far_from_road" },
                    new UiCheck { id = "link" },
                    new UiCheck { id = "tonight", ticks = false },
                };
                yield return Frames(4);
                Debug.Log("ui shot: plain game step card '" + ui.QuestLogWords + "'");
                yield return Shot(dir, "ui-10a6-plain-no-step-card.png");
                if (ui.QuestLogWords.Length > 0) listWrong.Append("ui-10a6 plain game: a step card shows '" + ui.QuestLogWords + "'\n");
                game.DayChecks = null;
                var ft = game.State.tutorial;
                ft.active = true; ft.done = false; ft.finished = false; ft.gameId = "first_day"; ft.games = 0; ft.mission = -1;
                ft.step = 0; ft.steps = 6; ft.text = "The turret needs {wood} to shoot."; ft.why = ""; ft.button = ""; ft.allow.Clear();
                game.State.clock.phase = UiPhase.Day;
                yield return new WaitForSecondsRealtime(0.8f);   // the card's pace: a new step settles 0.5 s before it shows
                Debug.Log("ui shot: first day steps '" + ui.QuestLogWords + "', clock " + (ui.StripClockShown ? "shown" : "hidden"));
                yield return Shot(dir, "ui-10a7-first-day-icon.png");
                if (!ui.QuestLogWords.Contains("Step 1 of 6") || ui.QuestLogWords.Contains("{")) listWrong.Append("ui-10a7 first day: the card reads '" + ui.QuestLogWords + "'\n");
                if (game.State.clock.day <= 1 && ui.StripClockShown) listWrong.Append("ui-10a7 first day: the day clock still shows\n");
                ft.step = 2; ft.text = "We need more {wood} to grow the base."; ft.barKind = "lumber_camp";
                var hp = game.State.hearthfire.pos;
                ft.spots.Clear(); ft.spots.Add(hp + new Vector2(8, 4)); ft.spots.Add(hp + new Vector2(-8, 5)); ft.spots.Add(hp + new Vector2(2, 9));
                yield return new WaitForSecondsRealtime(4.6f);   // step 1 stays its 4 s, then Done
                yield return Shot(dir, "ui-10a7c-first-day-done.png");
                if (!ui.QuestLogWords.StartsWith("Done")) listWrong.Append("ui-10a7c first day: no Done after a step passed, reads '" + ui.QuestLogWords + "'\n");
                yield return new WaitForSecondsRealtime(1.8f);   // Done 1.5 s, then the next step slides in
                yield return Shot(dir, "ui-10a7b-first-day-spots.png");
                if (!ui.QuestLogWords.Contains("Step 3 of 6")) listWrong.Append("ui-10a7b first day: the next step did not come in, reads '" + ui.QuestLogWords + "'\n");
                // 10a7d-f. The gold belt demonstration (19 Nov): the mark presses, pieces one by one, the mark lets go at the base.
                ft.spots.Clear(); ft.demoKind = "belt"; ft.demoLine.Clear();
                for (int i = 0; i < 8; i++) ft.demoLine.Add(hp + new Vector2(16 - 2 * i, 4));
                yield return new WaitForSecondsRealtime(0.45f);
                yield return Shot(dir, "ui-10a7d-demo-press.png");
                if (!ui.DemoShowing) listWrong.Append("ui-10a7d demo: not playing\n");
                yield return new WaitForSecondsRealtime(0.75f);
                yield return Shot(dir, "ui-10a7e-demo-laying.png");
                yield return new WaitForSecondsRealtime(0.9f);
                yield return Shot(dir, "ui-10a7f-demo-let-go.png");
                ft.demoKind = null; ft.demoLine.Clear();
                ft.active = false; ft.gameId = null; ft.spots.Clear(); ft.text = null; ft.barKind = null; ft.steps = 0;
                // 10a9. The advice bar on the card look, an icon in its words (19 Nov).
                game.State.advice = new UiAdvice { id = "shot_advice", tick = 1, line = "Build many {lumber_camp}, about one for every 4 trees.", icon = "Buildings/lumber_camp" };
                yield return Frames(4);
                yield return Shot(dir, "ui-10a9-advice.png");
                // 10a10. A blood moon night: the season's disc is a red moon tile (19 Nov, design).
                game.Moon = 3;
                yield return Frames(3);
                yield return Shot(dir, "ui-10a10-blood-moon-tile.png");
                if (!ui.StripMoonShown) listWrong.Append("ui-10a10 blood moon: no moon tile in the strip\n");
                game.Moon = 0;
                game.State.advice = null;
                yield return Frames(2);
                if (listWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), listWrong.ToString());
            }

            // 10b. The necromancer holds the night: the bar, its countdown, Home jumps to him.
            game.State.nightHeld = true;
            game.State.holder = new UiNightHolder { enemyId = 999, kind = "necromancer", pos = new Vector2(10, 26), hp = 700, maxHp = 1000, nextSummonIn = 42f, nextSummonKind = "rift_mother" };
            yield return Frames(4);
            Debug.Log("ui shot: holder '" + ui.HolderWords + "', Home goes to " + ui.LastAlert(game.State));
            yield return Shot(dir, "ui-10b-night-held.png");
            game.State.nightHeld = false; game.State.holder = null;

            // 11. and 12. The end screens.
            game.State.stats["enemiesKilled"] = 212; game.State.stats["itemsProduced"] = 1840; game.State.stats["towersLost"] = 3;
            game.State.clock.day = 5;
            game.State.result = UiRunResult.Lost;
            game.State.hearthfire.lit = false;
            yield return Shot(dir, "ui-11-lost.png");
            game.State.clock.day = 6;
            game.State.result = UiRunResult.Won;
            game.State.hearthfire.lit = true;
            yield return Shot(dir, "ui-12-won.png");

            // 15 comes after the restart below; 13. and 14. Play again: the button waits, then a fresh run comes back.
            ui.PressPlayAgain();
            yield return Shot(dir, "ui-13-restarting.png");
            yield return new WaitForSeconds(1.2f);
            game.Frozen = true;
            yield return Shot(dir, "ui-14-after-restart.png");

            // 16 is the endless map, after 15. 15. The admin panel: give wood, spawn two runners at every rift, fire immortal on.
            ui.ToggleAdmin();
            yield return Frames(2);
            game.AnswerDelay = 0f;
            Press("100 wood"); Press("Spawn 1 runner"); Press("Spawn 1 runner"); Press("Fire cannot go out");
            yield return new WaitForSeconds(0.3f);
            yield return Shot(dir, "ui-15-admin.png");
            ui.ToggleAdmin();

            // 16. Restart on the endless map: map name on the strip, "Endless" at dusk.
            ui.RestartWith("equilibrium");
            yield return new WaitForSeconds(1.2f);
            game.Frozen = true;
            game.SetPhase(UiPhase.Dusk, 30f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot(dir, "ui-16-endless.png");

            // 16b. The pause menu: Escape or the Menu button. The world stops on SetSpeed 0, the sliders
            // move the fake's volumes, Resume brings the speed back.
            ui.OpenPause();
            yield return new WaitForSeconds(0.3f);
            ui.SetPauseSliders(0.4f, 0.85f);
            yield return Frames(2);
            Debug.Log("ui shot: paused speed " + game.State.clock.speed + ", music " + game.MusicVolume.ToString("0.00") + ", effects " + game.EffectsVolume.ToString("0.00"));
            yield return Shot(dir, "ui-16b-pause.png");
            Press("resume");
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: after Resume speed " + game.State.clock.speed + ", pause open " + ui.PauseOpen);

            // 17. Menu, Yes, Credits: the licence lines; Back, then No carries on. The game's "Test: his builds" hook stands in
            // here (world sets it in the real game), so the entry shows in the tests row; and the Menu shows the
            // performance switch (14 Nov).
            StartMenu.StartWatch = () => Debug.Log("ui shot: Test: his builds pressed");
            ui.OpenMenu();
            yield return Frames(2);
            yield return Shot(dir, "ui-17-menu-perf-switch.png");
            var menuWrong = new System.Text.StringBuilder();
            var perfSwitch = System.Array.Find(ui.GetComponentsInChildren<UnityEngine.UI.Button>(), x => x.name == "perf switch");
            string switchWords = perfSwitch != null ? perfSwitch.GetComponentInChildren<UnityEngine.UI.Text>().text : null;
            Debug.Log("ui shot: menu performance switch '" + switchWords + "'");
            if (switchWords == null || !switchWords.StartsWith("Show performance numbers")) menuWrong.Append("ui-17-menu-perf-switch.png: no 'Show performance numbers' switch in the Menu\n");
            PlayerPrefs.SetInt(StartMenu.TutorialAskedKey, 1);   // the first launch offer has its own shot (17a0)
            Press("Yes");
            yield return Frames(2);
            Debug.Log("ui shot: start menu " + ui.MenuWords + ", version '" + ui.MenuVersion + "', strip '" + ui.StripVersion + "'");
            yield return Shot(dir, "ui-17a-menu-credits-button.png");
            // 17a0. The first launch offer (19 Nov, Yassine): "Play the tutorial first?" Yes / No, just play.
            ui.MenuAskTutorial();
            yield return Frames(3);
            yield return Shot(dir, "ui-17a0-first-launch-offer.png");
            if (!ui.MenuFirstAskShown) menuWrong.Append("ui-17a0: the first launch offer did not show\n");
            ui.MenuShowStart();
            yield return Frames(2);
            var hisBuilds = System.Array.Find(ui.GetComponentsInChildren<UnityEngine.UI.Button>(), x => x.name == "test his builds");
            if (hisBuilds == null) menuWrong.Append("ui-17a-menu-credits-button.png: no 'Test: his builds' entry in the tests row\n");
            // 17a2. A save this build cannot load (19 Nov, design): Continue greyed with the plain line, before any press, and a press
            // of 1 loads nothing.
            game.SaveCannotLoad = "Saved game, night 10: made by an older version, cannot be continued in this one";
            yield return Frames(2);
            UiKeys.Press(KeyCode.Alpha1);
            yield return Frames(3);
            Debug.Log("ui shot: start menu with a save that cannot load: " + ui.MenuWords + ", loading " + ui.MenuLoadingSave);
            yield return Shot(dir, "ui-17a2-menu-save-cannot-load.png");
            if (!ui.MenuWords.Contains("cannot be continued") || ui.MenuLoadingSave) menuWrong.Append("ui-17a2: the save that cannot load: '" + ui.MenuWords + "', loading " + ui.MenuLoadingSave + "\n");
            game.SaveCannotLoad = null;
            yield return Frames(2);
            if (menuWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), menuWrong.ToString());
            // Which build (13 Nov): the menu's line and the strip's stamp, from the fake game's build time.
            {
                var versionWrong = new System.Text.StringBuilder();
                if (ui.MenuVersion != "Build 13 Nov 23:09 · quick / sim e26fa93") versionWrong.Append("ui-17a: the menu's version line reads '" + ui.MenuVersion + "'\n");
                if (ui.StripVersion != "13 Nov 23:09 quick") versionWrong.Append("ui-17a: the top strip's stamp reads '" + ui.StripVersion + "'\n");
                if (versionWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), versionWrong.ToString());
            }
            Press("credits");
            yield return Frames(2);
            yield return Shot(dir, "ui-17b-credits.png");
            Press("back");
            yield return Frames(2);
            // 17c. Replays: each game names its seed, the night reached and why it was kept; playable
            // games grouped by bot and map, the older build's game greyed at the bottom.
            Press("replays");
            yield return Frames(2);
            yield return Shot(dir, "ui-17c-replay-list.png");
            Press("back");
            yield return Frames(2);
            // 17d. Continue on an old save that replays (13 Nov, Yassine: no way out): the panel says what it does with a
            // bar, and Cancel (the same call as Escape) asks the game to stop and brings the start menu back.
            {
                game.HoldLoad = true; game.LoadWay = "replay"; game.LoadWhyReplay = "sim_hash_mismatch"; game.LoadTickReached = 3000; game.LoadTickTarget = 7000;
                Press("continue");
                yield return Frames(3);
                string loadWords = ui.MenuLoadWords;
                bool loadingShown = ui.MenuLoadingSave;
                Debug.Log("ui shot: save loading '" + loadWords + "', panel " + loadingShown);
                yield return Shot(dir, "ui-17d-save-loading.png");
                Press("cancel load");
                yield return Frames(3);
                var loadWrong = new System.Text.StringBuilder();
                if (!loadingShown) loadWrong.Append("ui-17d-save-loading.png: no loading panel after Continue\n");
                if (!loadWords.Contains("replaying the game, 43%")) loadWrong.Append("ui-17d-save-loading.png: the panel reads '" + loadWords + "'\n");
                if (!game.CancelAsked) loadWrong.Append("ui-17d: Cancel did not ask the game to stop the load\n");
                if (ui.MenuLoadingSave || !ui.MenuWords.Contains("Continue")) loadWrong.Append("ui-17d: after Cancel the start menu is not back ('" + ui.MenuWords + "')\n");
                if (loadWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), loadWrong.ToString());
                game.HoldLoad = false; game.LoadWay = null; game.LoadWhyReplay = null; game.LoadTickReached = 0; game.LoadTickTarget = 0;
            }
            ui.OpenMenu();
            yield return Frames(2);
            Press("No");
            yield return Frames(2);

            // 17e. A film plays (22 Nov, Yassine: "in the replay I cannot see the resources", it "lacks information"): every panel the
            // live game shows a moment before shows too, read from the film's state, with the film's pile in the top strip; the build bar
            // and the strip's buttons hidden, every other control greyed; the transport bar at the bottom. Back to the list gives the
            // controls back.
            {
                yield return Frames(2);
                var livePanels = ui.ShownPanels;
                int woodBefore = game.State.Pile("wood");
                game.State.pile["wood"] = 120;   // the film's pile
                ui.OpenMenu();
                yield return Frames(2);
                Press("Yes");
                yield return Frames(2);
                Press("replays");
                yield return Frames(2);
                Press("replay yassine-valley-14");
                yield return Frames(3);
                string filmPile = ui.StripPileWords;
                bool buttonsHidden = ui.StripButtonsHidden, locked = ui.ControlsLocked;
                string filmHint = ui.HintWords;
                var filmPanels = ui.ShownPanels;
                var missing = livePanels.FindAll(n => !filmPanels.Contains(n));
                Debug.Log("ui shot: film pile '" + filmPile + "', strip buttons hidden " + buttonsHidden + ", live panels " + string.Join(", ", livePanels) + ", missing in the film: " + string.Join(", ", missing));
                yield return Shot(dir, "ui-17e-replay-resources.png");
                Press("back to list");
                yield return Frames(2);
                if (game.ReplayOn) game.LeaveReplay(null);   // never hand a playing film on to the later shots
                var filmWrong = new System.Text.StringBuilder();
                if (!filmPile.Contains("wood 120")) filmWrong.Append("ui-17e-replay-resources.png: a playing film shows no resources at the top, the pile row reads '" + filmPile + "'\n");
                if (missing.Count > 0) filmWrong.Append("ui-17e-replay-resources.png: panels the live game shows are missing while a film plays: " + string.Join(", ", missing) + "\n");
                if (filmHint.Length > 0) filmWrong.Append("ui-17e-replay-resources.png: the player's hint line shows while a film plays: '" + filmHint + "'\n");
                if (!buttonsHidden || !locked) filmWrong.Append("ui-17e-replay-resources.png: the game's controls are not hidden or greyed while a film plays\n");
                if (ui.StripButtonsHidden || ui.ControlsLocked) filmWrong.Append("ui-17e: the game's controls stay hidden or greyed after Back to list\n");
                if (filmWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), filmWrong.ToString());
                Press("back");
                yield return Frames(2);
                game.State.pile["wood"] = woodBefore;
                ui.OpenMenu();
                yield return Frames(2);
                Press("No");
                yield return Frames(2);
            }

            // 18. The ember tree: two learnt (gold), the next of each lit, the rest grey; the
            // badge on Tech says 2. Then a click buys Long sight: one ember left.
            game.State.researched.Clear();
            game.State.researched.Add("sharp_arrows"); game.State.researched.Add("big_pack");
            game.State.embers = 2;
            game.AnswerDelay = 0f;
            yield return Frames(2);
            yield return Shot(dir, "ui-18a-tech-button.png");
            ui.OpenTech();
            yield return Frames(2);
            yield return Shot(dir, "ui-18b-tech-tree.png");
            Press("tech long_sight");
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: after buying, embers " + game.State.embers + ", learnt " + string.Join(",", game.State.researched));
            yield return Shot(dir, "ui-18c-tech-bought.png");
            ui.CloseTech();
            yield return Frames(2);

            // 19. The building card beside the selected building: a maker (eats, makes, rates a minute)
            // and a tower (range, shots, damage per ammo, the target picture buttons).
            {
                var maker = game.State.buildings.Find(x => !x.wrecked && ui.Catalog.Row(x.kind) != null && ui.Catalog.Row(x.kind).recipes.Count > 0);
                if (maker != null)
                {
                    ui.Select(maker.id);
                    yield return Frames(3);
                    Debug.Log("ui shot: card for " + maker.kind + ", open " + ui.CardOpen);
                    yield return Shot(dir, "ui-19a-card-maker.png");
                }
                var barracks = game.State.buildings.Find(x => !x.wrecked && x.kind == "barracks");
                if (barracks != null)
                {
                    game.State.hearthfire.unitCap = 8; game.State.hearthfire.nextUnitCap = 10;
                    ui.Select(barracks.id);
                    yield return Frames(3);
                    yield return Shot(dir, "ui-19c-card-barracks.png");

                    // 20b. Its panel says how many units are out; Find pans the camera to the rally flag (9 Nov).
                    Press("find");
                    yield return Frames(4);
                    Debug.Log("ui shot: barracks find, units out " + SelectionPanel.UnitsOut(game.State, barracks.id) + ", rally " + barracks.rally);
                    yield return Shot(dir, "ui-20b-barracks-find.png");

                    // 20k. At the cap the barracks says it waits, and what lifts the cap (10 Nov).
                    game.State.hearthfire.unitCap = game.State.unitCount;
                    yield return Frames(3);
                    Debug.Log("ui shot: barracks at the cap, " + game.State.unitCount + " of " + game.State.hearthfire.unitCap);
                    yield return Shot(dir, "ui-20k-barracks-cap.png");
                    game.State.hearthfire.unitCap = 8;
                }

                // 20a. A unit clicked: its small panel. A right click on the ground then moves it, and the hero
                // stays where he is (9 Nov, 13:27 game: 48 hero walks, no unit moves).
                if (game.State.unitCount > 0)
                {
                    var pickedUnit = game.State.units[0];
                    var heroBeforeUnitMove = game.State.hero.pos;
                    ui.Select(pickedUnit.id, true);
                    yield return Frames(3);
                    yield return Shot(dir, "ui-20a-unit-selected.png");
                    var unitTarget = pickedUnit.pos + new Vector2(3f, -2f);
                    Mouse(unitTarget, right: true);
                    yield return Frames(2);
                    Mouse(unitTarget);
                    yield return new WaitForSeconds(0.3f);
                    Debug.Log("ui shot: unit moved to " + game.State.units[0].pos + " (asked " + unitTarget + "), hero moved " + (game.State.hero.pos - heroBeforeUnitMove).magnitude.ToString("0.00") + " m");
                    yield return Shot(dir, "ui-20c-unit-moved.png");
                    ui.Select(0);
                    yield return Frames(2);
                    yield return UnitOrderShots(dir);
                }
                var tower = game.State.buildings.Find(x => !x.wrecked && x.kind == "arrow_tower");
                if (tower != null)
                {
                    if (ui.PauseOpen) { Press("resume"); yield return Frames(2); }
                    ui.Select(tower.id);
                    yield return Frames(3);
                    Press("rule pic 2");
                    yield return new WaitForSeconds(0.3f);
                    Debug.Log("ui shot: card for the arrow tower, rule now " + tower.targetRule);
                    yield return Shot(dir, "ui-19b-card-tower.png");

                    // 21a to 21c. Every idle thing names its reason (12 Nov): the tower with no ammo, the tower
                    // holding fire, and the amber light that says the feed is too slow.
                    var lightWas = tower.light; var reasonWas = tower.lightReason;
                    tower.idle = "NoAmmo";
                    yield return Frames(3);
                    Debug.Log("ui shot: tower idle " + tower.idle);
                    yield return Shot(dir, "ui-21a-tower-no-ammo.png");
                    tower.idle = "HoldingFire";
                    yield return Frames(3);
                    Debug.Log("ui shot: tower idle " + tower.idle);
                    yield return Shot(dir, "ui-21b-tower-holding-fire.png");
                    tower.idle = null;
                    tower.light = UiLight.Amber; tower.lightReason = "FeedSlow";
                    yield return Frames(3);
                    Debug.Log("ui shot: tower light " + tower.light + " " + tower.lightReason);
                    yield return Shot(dir, "ui-21c-feed-slow.png");
                    tower.light = lightWas; tower.lightReason = reasonWas;
                }
                // 21d. A unit that cannot reach where it was sent says so on its panel.
                if (game.State.unitCount > 0)
                {
                    game.State.units[0].idle = "NoPath";
                    ui.Select(game.State.units[0].id, true);
                    yield return Frames(3);
                    Debug.Log("ui shot: unit idle " + game.State.units[0].idle);
                    yield return Shot(dir, "ui-21d-unit-no-path.png");
                    game.State.units[0].idle = null;
                }
                ui.Select(0);
                yield return Frames(2);
            }

            // 22. The guided start's spotlight (12 Nov): only the step's control shows, lit. Number checks: each
            // shot logs the buttons still visible, and a visible one the step does not allow goes to the overlap file.
            {
                var tut = game.State.tutorial;
                void Guided(string text, string button, params string[] allow)
                {
                    tut.active = true; tut.finished = false; tut.nextGame = -1; tut.nextGameId = null;
                    tut.text = text; tut.button = button ?? ""; tut.step = 0; tut.steps = 9; tut.game = 0; tut.games = 2; tut.gameId = "guided-wood";
                    tut.allow.Clear(); tut.allow.AddRange(allow); tut.bar.Clear();
                    // Each shot its own mission, so the quest log carries its sentence and button (12 Nov).
                    tut.mission++; tut.missionText = text; tut.missionCount = 0; tut.missionTotal = 0; tut.missionDone = false;
                }
                var camp = game.State.buildings.Find(x => x.kind == "lumber_camp") ?? game.State.buildings[0];

                ui.Select(0);
                // 22z. The guided opening (19 Nov): "arrowToPlace" points at the step's place all step long with a ring on the ground;
                // "coverRoad" lights the road cells the tower in hand reaches.
                {
                    var tutWrong = new System.Text.StringBuilder();
                    Guided("Build a lumber camp on the marked trees.", null, "bar:lumber_camp", "place:lumber_camp");
                    tut.helperKind = "arrowToPlace"; tut.hasSpot = true; tut.spot = game.State.hearthfire.pos + new Vector2(6, 4); tut.stalled = false;   // on screen
                    yield return new WaitForSecondsRealtime(3.5f);   // the mission's big words dock into the quest log first
                    Debug.Log("ui shot: arrowToPlace pointer " + (ui.WorldPointerShown ? "shown" : "not shown"));
                    yield return Shot(dir, "ui-22z1-arrow-to-place.png");
                    if (!ui.WorldPointerShown) tutWrong.Append("ui-22z1 arrowToPlace: no arrow over the step's place\n");
                    var reachRow = ui.Catalog.rows.Find(r => r.isTower && r.range > 0f) ?? ui.Catalog.Row("ballista_mast");
                    float rangeWas = reachRow.range;
                    if (reachRow.range <= 0f) reachRow.range = 10f;   // the stand-in catalog has no ranges (the bridge fills them from sim)
                    Guided("Build a tower that covers the monsters' road.", null, "bar:" + reachRow.kind, "place:" + reachRow.kind);
                    tut.helperKind = "coverRoad"; tut.hasSpot = false;
                    game.RoadCellList = new System.Collections.Generic.List<Vector2>();
                    for (int i = -12; i <= 12; i++) game.RoadCellList.Add(new Vector2(i * PlacementTool.Tile, 28f));
                    ui.PickTool(reachRow.kind);
                    Mouse(new Vector2(2, 20));
                    yield return new WaitForSecondsRealtime(3.5f);
                    Debug.Log("ui shot: cover road, " + ui.Placement.RoadCovered + " cells, cursor '" + ui.Placement.CursorText + "'");
                    yield return Shot(dir, "ui-22z2-cover-road.png");
                    ui.Placement.Cancel();
                    tut.why = "too_far_from_road";
                    yield return new WaitForSecondsRealtime(3.5f);
                    Debug.Log("ui shot: too far words in the quest log: " + ui.QuestLogWords);
                    yield return Shot(dir, "ui-22z3-too-far-from-road.png");
                    if (!ui.QuestLogWords.Contains("reaches neither")) tutWrong.Append("ui-22z3 too far: the quest log reads '" + ui.QuestLogWords + "'\n");
                    tut.why = "";
                    if (ui.Placement.RoadCovered <= 0) tutWrong.Append("ui-22z2 cover road: the tower in hand lit " + ui.Placement.RoadCovered + " road cells\n");
                    ui.Placement.Cancel();
                    tut.helperKind = null; game.RoadCellList = null; reachRow.range = rangeWas;
                    yield return Frames(2);
                    if (tutWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), tutWrong.ToString());
                }
                Guided("Build a lumber camp on the marked trees. More trees around is better: they have time to grow back.", null, "bar:lumber_camp", "place:lumber_camp", "hero:move");
                tut.hasSpot = true; tut.spot = camp.pos + new Vector2(4, 0); tut.tiles = 2;
                yield return Frames(4);
                GuidedCheck(dir, "ui-22a-guided-camp.png", tut);
                yield return Shot(dir, "ui-22a-guided-camp.png");
                // The gold frame against its button at three canvas scales (1, 1.5, 2: a retina screen is 2):
                // every frame within 2 px of the button it lights, or a line in the overlap file.
                {
                    var scaler = ui.GetComponent<UnityEngine.UI.CanvasScaler>();
                    var keepRes = scaler.referenceResolution;
                    var frameWrong = new System.Text.StringBuilder();
                    foreach (float scale in new[] { 1f, 1.5f, 2f })
                    {
                        scaler.referenceResolution = new Vector2(Screen.width / scale, Screen.height / scale);
                        yield return Frames(3);
                        var targets = ui.SpotTargets; var drawn = ui.SpotFrames;
                        float worst = targets.Count == drawn.Count && targets.Count > 0 ? 0f : 999f;
                        for (int i = 0; i < Mathf.Min(targets.Count, drawn.Count); i++)
                        {
                            var x = targets[i]; var y = drawn[i];
                            worst = Mathf.Max(worst, Mathf.Max(Mathf.Max(Mathf.Abs(x.xMin - y.xMin), Mathf.Abs(x.xMax - y.xMax)), Mathf.Max(Mathf.Abs(x.yMin - y.yMin), Mathf.Abs(x.yMax - y.yMax))));
                        }
                        Debug.Log("ui shot: spotlight frame at canvas scale " + scale.ToString("0.0") + ": " + drawn.Count + " frames for " + targets.Count + " buttons, worst gap " + worst.ToString("0.0") + " px"
                            + (targets.Count > 0 ? ", button " + targets[0] + (drawn.Count > 0 ? ", frame " + drawn[0] : "") : ""));
                        if (worst > 2f) frameWrong.Append("ui-22a-guided-camp.png: at canvas scale " + scale.ToString("0.0") + " the gold frame is " + worst.ToString("0.0") + " px off its button\n");
                    }
                    scaler.referenceResolution = keepRes;
                    yield return Frames(3);
                    if (frameWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), frameWrong.ToString());
                }
                tut.hasSpot = false;

                Guided("Read the lights: green works, amber is slow, red is stopped. Click a building and its card says why.", "Got it", "select:" + camp.kind, "hero:move");
                ui.Select(camp.id);
                yield return Frames(4);
                GuidedCheck(dir, "ui-22b-guided-lights.png", tut);
                yield return Shot(dir, "ui-22b-guided-lights.png");

                Guided("Feed the Hearthfire to raise its level: levels unlock buildings.", null, "core:grow", "select:hearthfire", "select:" + game.State.hearthfire.id, "hero:move");
                ui.Select(game.State.hearthfire.id);
                yield return Frames(4);
                GuidedCheck(dir, "ui-22c-guided-grow.png", tut);
                yield return Shot(dir, "ui-22c-guided-grow.png");

                ui.Select(0);
                Guided("Well done. Next: stone and better arrows.", null, "hero:move");
                tut.finished = true; tut.nextGame = 1; tut.nextGameId = "guided-stone"; tut.nextMap = "guided-stone";
                yield return Frames(4);
                GuidedCheck(dir, "ui-22d-guided-next.png", tut);
                yield return Shot(dir, "ui-22d-guided-next.png");
                tut.finished = false; tut.nextGame = -1; tut.nextGameId = null;

                // 22e. The quest log (12 Nov, Yassine): a mission big for 1.5 s, then docked under the strip with its
                // count. Number checks, written to the overlap file when wrong: big for its time, the log under the
                // strip, the count the same as the game's.
                // Missions take turns (one popup at a time): let the earlier shots' missions finish first (6 s at most).
                float waitFrom = Time.unscaledTime;
                while ((ui.Quests.Plan.HoldsOthers || ui.Quests.Plan.Now == MissionPlan.Phase.Waiting || ui.Quests.Plan.Now == MissionPlan.Phase.Ticked) && Time.unscaledTime - waitFrom < 12f) yield return null;
                Guided("Build 3 towers on the marked spots: they will hold the left.", null, "bar:arrow_tower", "place:arrow_tower", "hero:move");
                tut.missionText = "Build 3 towers"; tut.missionCount = 0; tut.missionTotal = 3;
                // Time it from the frame it really turns big (the last mission's 2.5 s tick first, 6 s at most).
                waitFrom = Time.unscaledTime;
                while (ui.Quests.Plan.Now != MissionPlan.Phase.Big && Time.unscaledTime - waitFrom < 6f) yield return null;
                float started = Time.unscaledTime;
                yield return Frames(2);
                bool bigAtStart = ui.Quests.BigShown;
                while (Time.unscaledTime - started < 1.3f) yield return null;
                bool bigAt13 = ui.Quests.BigShown;
                yield return Shot(dir, "ui-22e-quest-big.png");
                while (Time.unscaledTime - started < 2.6f) yield return null;
                tut.missionCount = 1;
                yield return Frames(3);
                var logRect = ui.Quests.LogRect;
                float coverBottom = Screen.height - ui.TopCoverPx;
                string questLine = ui.Quests.Plan.LogLine;
                Debug.Log("ui shot: quest log big at start " + bigAtStart + ", big at 1.3 s " + bigAt13 + ", big shown " + ui.Quests.Plan.BigShown.ToString("0.00")
                    + " s, log shown " + ui.Quests.LogShown + ", log top " + logRect.yMax.ToString("0") + " under strip bottom " + coverBottom.ToString("0") + ", line '" + questLine + "'");
                var questWrong = new System.Text.StringBuilder();
                if (!bigAtStart || !bigAt13) questWrong.Append("ui-22f-quest-log.png: the mission was not big for its 1.5 s\n");
                if (!ui.Quests.LogShown) questWrong.Append("ui-22f-quest-log.png: the quest log is not shown after the glide\n");
                if (logRect.yMax > coverBottom + 1f) questWrong.Append("ui-22f-quest-log.png: the quest log reaches under the top strip\n");
                if (questLine != "Build 3 towers 1/3") questWrong.Append("ui-22f-quest-log.png: the count reads '" + questLine + "', the game says 1/3\n");
                if (questWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), questWrong.ToString());
                GuidedCheck(dir, "ui-22f-quest-log.png", tut);
                yield return Shot(dir, "ui-22f-quest-log.png");
                tut.mission = -1; tut.missionText = null; tut.missionTotal = 0;

                tut.active = false; tut.finished = false; tut.allow.Clear(); tut.nextGame = -1;
                yield return Frames(3);
                Debug.Log("ui shot: guided over, visible buttons " + VisibleButtons().Count);
            }

            // Take down on a belt (14 Nov, Yassine): a short click sends Remove for that tile, a press held still for
            // HoldForRun sends RemoveBeltRun for the joined line. Checked into ui-overlaps.txt.
            {
                var holdWrong = new System.Text.StringBuilder();
                var pieces = game.State.belts.FindAll(b => game.State.belts.Exists(o => o != b && (o.from - b.to).sqrMagnitude < 0.01f));
                if (pieces.Count >= 2)
                {
                    ui.PickTool("dismantle");
                    var mid = (pieces[0].from + pieces[0].to) / 2f;
                    int sent0 = game.Sent.Count;
                    Mouse(mid); yield return Frames(2);
                    Mouse(mid, down: true, held: true); yield return Frames(1);
                    Mouse(mid, up: true); yield return Frames(2);
                    if (!(game.Sent.Count > sent0 && game.Sent[game.Sent.Count - 1] is Remove)) holdWrong.Append("take down: a short click on a belt did not send Remove\n");
                    var mid2 = (pieces[1].from + pieces[1].to) / 2f;
                    int sent1 = game.Sent.Count;
                    Mouse(mid2); yield return Frames(2);
                    Mouse(mid2, down: true, held: true); yield return Frames(1);
                    float t0 = Time.unscaledTime;
                    while (Time.unscaledTime - t0 < PlacementTool.HoldForRun + 0.2f) { Mouse(mid2, held: true); yield return Frames(1); }
                    Mouse(mid2, up: true); yield return Frames(2);
                    bool run = false;
                    for (int i = sent1; i < game.Sent.Count; i++) if (game.Sent[i] is RemoveBeltRun) run = true;
                    if (!run) holdWrong.Append("take down: a press held still on a belt did not send RemoveBeltRun\n");
                    ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(1);
                }
                else holdWrong.Append("take down: no two joined belt pieces to hold on\n");
                if (holdWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), holdWrong.ToString());
            }

            // Leaks (14 Nov, Yassine: "we MUST reuse objects always and not create / remove"): the belt tool opened and closed
            // 200 times over buildings; renderers and materials must not grow. Checked into ui-overlaps.txt.
            {
                int Renderers() => Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
                int Materials() => Resources.FindObjectsOfTypeAll<Material>().Length;
                var over = game.State.buildings.FindAll(x => !x.wrecked);
                ui.PickTool("belt"); Mouse(over[0].pos); yield return Frames(3); ui.Placement.Cancel(); yield return Frames(3);
                int r0 = Renderers(), m0 = Materials(), g0 = Ghost.MaterialCount;
                for (int i = 0; i < 200; i++)
                {
                    ui.PickTool("belt");
                    Mouse(over[i % over.Count].pos);
                    yield return Frames(1);
                    ui.Placement.Cancel();
                    yield return Frames(1);
                }
                yield return Frames(3);
                int r1 = Renderers(), m1 = Materials(), g1 = Ghost.MaterialCount;
                Debug.Log("ui shot: leaks, 200 belt tools: renderers " + r0 + " to " + r1 + ", materials " + m0 + " to " + m1 + ", ghost materials " + g0 + " to " + g1);
                // Ghost materials: at most one per shader and draw band, 34 in all.
                if (r1 > r0 || m1 - m0 > g1 - g0 || g1 > 40) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "leaks: 200 belt tools over buildings grew renderers " + r0 + " to " + r1 + ", materials " + m0 + " to " + m1 + ", ghost materials " + g0 + " to " + g1 + "\n");
                ui.ScriptedInput = null;
            }

            // The hero portrait and the camera (14 Nov, Yassine: "something annoying which always brings me back to the hero").
            // The UI asks the camera to find the hero (OnFindHero) only when he asks: the portrait's double click or H twice.
            // Placing, a refused click, a selection, Recall: none of them ask. One click selects him.
            {
                var camWrong = new System.Text.StringBuilder();
                int asked = 0;
                var keepFind = ui.OnFindHero;
                ui.OnFindHero = () => asked++;
                ui.SelectHero(); ui.Select(0); yield return Frames(2);
                var anyB = game.State.buildings.Find(x => !x.wrecked);
                ui.Select(anyB.id); yield return Frames(2); ui.Select(0);
                ui.PickTool("arrow_tower"); Mouse(game.State.hero.pos + new Vector2(5, 5), down: true); yield return Frames(3);
                Mouse(game.State.hearthfire.pos, down: true); yield return Frames(3);   // a refused click on the fire
                ui.Placement.Cancel(); ui.ScriptedInput = null; yield return Frames(2);
                game.Send(new RecallHero(), null); yield return new WaitForSeconds(0.3f);
                if (asked != 0) camWrong.Append("camera: the UI asked to find the hero " + asked + " time(s) on its own (select, place, refused click, recall)\n");
                ui.Portrait.Click(); yield return Frames(2);
                if (!ui.HeroPicked) camWrong.Append("ui-20s-hero-portrait.png: one click on the portrait did not select the hero\n");
                if (asked != 0) camWrong.Append("ui-20s-hero-portrait.png: one click on the portrait moved the camera\n");
                ui.Portrait.Click(); yield return Frames(2);
                if (asked != 1) camWrong.Append("ui-20s-hero-portrait.png: a double click on the portrait did not centre the camera (asked " + asked + ")\n");
                yield return Shot(dir, "ui-20s-hero-portrait.png");
                Debug.Log("ui shot: hero portrait, asked the camera " + asked + " time(s), words '" + ui.Portrait.Words + "'");
                // The 14 Nov run: "Endless: about 40 a minute" peeked out under the Dusk box. No tag may show under it.
                if (ui.BannerScreenRect is Rect banner)
                {
                    int under = ui.Overlay.ShownUnder(banner);
                    Debug.Log("ui shot: tags showing under the phase banner: " + under);
                    if (under > 0) camWrong.Append("ui-20s-hero-portrait.png: " + under + " building tag(s) show under the phase banner\n");
                }
                ui.OnFindHero = keepFind;
                if (camWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), camWrong.ToString());
            }

            // Leaks, the building card (14 Nov): every building selected in turn, twice. The second round must create nothing:
            // one card body per layout, reused.
            {
                int Graphics() => Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                var all = game.State.buildings.FindAll(x => !x.wrecked);
                for (int round = 0; round < 2; round++)
                {
                    int g0 = Graphics();
                    foreach (var bb in all) { ui.Select(bb.id); yield return Frames(1); }
                    ui.Select(0); yield return Frames(1);
                    int g1 = Graphics();
                    Debug.Log("ui shot: leaks, card round " + (round + 1) + " over " + all.Count + " buildings: graphics " + g0 + " to " + g1 + ", bodies " + ui.CardBodies);
                    if (round == 1 && g1 > g0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), "leaks: selecting the same " + all.Count + " buildings again grew UI graphics " + g0 + " to " + g1 + "\n");
                }
            }

            // A hold swept over two buildings takes both, a press alone takes one: the log says.
            var swept = game.State.buildings.FindAll(x => !x.wrecked && x.kind != "storehouse");
            int before = game.State.buildings.Count;
            ui.PickTool("dismantle");
            Mouse(swept[0].pos);
            yield return Frames(2);
            Mouse(swept[0].pos, down: true, held: true);
            yield return Frames(2);
            Mouse(swept[1].pos, held: true);
            yield return Frames(3);
            Mouse(swept[1].pos, held: true);
            yield return Frames(3);
            Mouse(swept[1].pos);
            yield return new WaitForSeconds(0.3f);
            Debug.Log("ui shot: sweep took " + (before - game.State.buildings.Count) + " buildings");
            ui.Placement.Cancel();

            // 8m. Friendly doors (18 Nov, sim no_door): the fire gets doors on south tiles 0, 2 and 4; a belt dragged from the south
            // onto south tile 1 (a wall) and released must be sent ending on a door tile. Writes ui-08m-belt-to-door.png and a line in
            // ui-overlaps.txt when it does not.
            {
                var doorWrong = new System.Text.StringBuilder();
                float t = PlacementTool.Tile;
                var hf = game.State.hearthfire;
                bool OnFire(Vector2 q) { var h = Picked.At(game.State, q, ui.Catalog, false); return h.kind == Picked.Kind.Hearthfire || h.id == hf.id; }
                // The fire's south row and west column, found by walking out from its middle a tile at a time.
                var mid = PlacementTool.SnapPoint(hf.pos);
                float south = mid.y, west = mid.x;
                while (OnFire(new Vector2(mid.x, south - t)) && south > mid.y - 20 * t) south -= t;
                while (OnFire(new Vector2(west - t, mid.y)) && west > mid.x - 20 * t) west -= t;
                game.State.doors.Clear();
                foreach (int i in new[] { 0, 2, 4 }) game.State.doors.Add(new UiDoor { building = hf.id, side = 2, pos = new Vector2(west + i * t, south - t / 2f) });
                var wall = new Vector2(west + t, south);
                var from = new Vector2(west + t, south - 6 * t);
                game.State.buildings.RemoveAll(x => x.id != hf.id && (x.pos - from).sqrMagnitude < 4f * t * t);   // free ground under the press
                int sentBefore = game.Sent.Count;
                ui.PickTool("belt");
                Mouse(from, down: true, held: true); yield return Frames(1);
                for (int i = 1; i <= 6; i++) { Mouse(Vector2.Lerp(from, wall, i / 6f), held: true); yield return null; }
                yield return Frames(3);
                yield return Shot(dir, "ui-08m-belt-to-door.png");
                Mouse(wall, up: true); yield return Frames(3);
                PlaceBelt sent = null;
                for (int i = sentBefore; i < game.Sent.Count; i++) if (game.Sent[i] is PlaceBelt pb) sent = pb;
                if (sent == null || sent.points.Count == 0) doorWrong.Append("ui-08m-belt-to-door.png: releasing on south tile 1 sent no belt\n");
                else
                {
                    var end = sent.points[sent.points.Count - 1];
                    bool onDoor = game.State.doors.Exists(d => (new Vector2(d.pos.x, d.pos.y + t / 2f) - end).sqrMagnitude < 0.01f);
                    Debug.Log("ui shot: belt to the fire's wall ended at " + end + (onDoor ? " (a door)" : " (not a door)"));
                    if (!onDoor) doorWrong.Append("ui-08m-belt-to-door.png: the belt dragged onto south tile 1 ends at " + end + ", not on a door tile\n");
                }
                ui.Placement.Cancel(); ui.ScriptedInput = null;
                game.State.doors.Clear();
                if (doorWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), doorWrong.ToString());
            }

            // 8p. A trap's way set with R holds (18 Nov evening, Yassine: it changed by itself on a long drag): R twice over a tile,
            // drag 6 tiles east, the PlaceTrap sent must face the way the ghost showed before the drag.
            {
                var trapWrong = new System.Text.StringBuilder();
                float tt = PlacementTool.Tile;
                // A free row of seven tiles near the fire, on screen (a tile is 2 m: 24 m off was out of view and nothing ran).
                var start = PlacementTool.SnapPoint(game.State.hearthfire.pos + new Vector2(-4 * tt, -5 * tt));
                foreach (var off in new[] { new Vector2(-4, -5), new Vector2(-4, 4), new Vector2(-8, -3), new Vector2(1, -6), new Vector2(-8, 3) })
                {
                    var s0 = PlacementTool.SnapPoint(game.State.hearthfire.pos + off * tt);
                    bool free = true;
                    for (int k = 0; k <= 6 && free; k++) free = Picked.At(game.State, s0 + new Vector2(k * tt, 0), ui.Catalog, false).kind == Picked.Kind.None;
                    if (free) { start = s0; break; }
                }
                ui.PickTool("stake_trap");
                if (ui.Placement.Row == null || ui.Placement.Row.mode != PlaceMode.Trap) trapWrong.Append("ui-08p trap facing: no stake trap tool\n");
                else
                {
                    Mouse(start); yield return Frames(2);
                    ui.Placement.Rotate(); yield return Frames(1);
                    ui.Placement.Rotate(); yield return Frames(2);
                    int shownBefore = ui.Placement.TrapFacingShown;
                    int sentFrom = game.Sent.Count;
                    Mouse(start, down: true, held: true); yield return Frames(1);
                    for (int i = 1; i <= 6; i++) { Mouse(start + new Vector2(i * tt, 0), held: true); yield return null; }
                    int shownEnd = ui.Placement.TrapFacingShown;
                    Mouse(start + new Vector2(6 * tt, 0), up: true); yield return Frames(3);
                    PlaceTrap sentTrap = null;
                    for (int i = sentFrom; i < game.Sent.Count; i++) if (game.Sent[i] is PlaceTrap ptr) sentTrap = ptr;
                    Debug.Log("ui check: trap facing shown " + shownBefore + " before the drag, " + shownEnd + " at its end, sent " + (sentTrap != null ? sentTrap.facing.ToString() : "nothing"));
                    if (sentTrap == null) trapWrong.Append("ui-08p trap facing: the drag sent no PlaceTrap\n");
                    else if (sentTrap.facing != shownBefore || shownEnd != shownBefore) trapWrong.Append("ui-08p trap facing: shown " + shownBefore + " before the drag, " + shownEnd + " at its end, sent " + sentTrap.facing + "\n");
                }
                ui.Placement.Cancel(); ui.ScriptedInput = null;
                if (trapWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), trapWrong.ToString());
            }

            // 8o. R restores (18 Nov evening, Yassine: the button worked, the key did nothing): a hurt wall selected alone, then a
            // box of walls, R pressed the way a real key is read, a RepairWall must go out.
            {
                var restoreWrong = new System.Text.StringBuilder();
                var hurtWall = game.State.walls.Find(w => w.hp < w.maxHp);
                if (hurtWall == null) restoreWrong.Append("ui-08o restore key: no hurt wall in the fake game\n");
                else
                {
                    ui.ScriptedInput = new UiInput { mouse = ToScreen((hurtWall.from + hurtWall.to) / 2f) };
                    foreach (bool asGroup in new[] { false, true })
                    {
                        hurtWall.hp = hurtWall.maxHp * 0.5f;   // the first pass mended it whole: hurt it again for the box
                        if (asGroup) { ui.Select(0); ui.GroupOfWalls(new System.Collections.Generic.List<int> { hurtWall.id }); } else ui.Select(hurtWall.id);
                        yield return Frames(3);
                        int sentAt = game.Sent.Count;
                        UiKeys.Press(KeyCode.R);
                        yield return Frames(3);
                        bool sentIt = false;
                        for (int i = sentAt; i < game.Sent.Count; i++) if (game.Sent[i] is RepairWall rw && rw.id == hurtWall.id) sentIt = true;
                        string how = asGroup ? "a box of walls" : "one hurt wall";
                        Debug.Log("ui check: R with " + how + " selected " + (sentIt ? "sent a repair" : "sent nothing"));
                        if (!sentIt) restoreWrong.Append("ui-08o restore key: R with " + how + " selected sent no RepairWall\n");
                    }
                    ui.ClearGroup(); ui.Select(0); ui.ScriptedInput = null;
                }
                if (restoreWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), restoreWrong.ToString());
            }

            // 8q. Make gate (19 Nov, Yassine: a gate is made from a wall, not placed): a wall piece selected, its card's Make gate
            // hovered, the piece that would become the gate lit gold on the ground.
            {
                var gateWrong = new System.Text.StringBuilder();
                // A straight wooden wall of four pieces, and a lone piece for the refusal, on free ground near the fire.
                float t = PlacementTool.Tile;
                var o = PlacementTool.SnapPoint(game.State.hearthfire.pos + new Vector2(-7 * t, 5 * t));
                var four = new System.Collections.Generic.List<UiWall>();
                for (int i = 0; i < 4; i++)
                {
                    var piece = new UiWall { id = 9000 + i, kind = "palisade", from = o + new Vector2(i * t, 0), to = o + new Vector2((i + 1) * t, 0), hp = 100, maxHp = 100, level = 1, maxLevel = 4 };
                    game.State.walls.Add(piece); four.Add(piece);
                }
                var lone = new UiWall { id = 9010, kind = "palisade", from = o + new Vector2(0, 3 * t), to = o + new Vector2(t, 3 * t), hp = 100, maxHp = 100, level = 1, maxLevel = 4 };
                game.State.walls.Add(lone);
                ui.Select(four[1].id);
                yield return new WaitForSeconds(0.3f);
                yield return Shot(dir, "ui-08q-make-gate.png");
                var gateBtn = System.Array.Find(ui.GetComponentsInChildren<UnityEngine.UI.Button>(), x => x.name == "card gate");
                if (gateBtn == null) gateWrong.Append("ui-08q make gate: no Make gate on a wall piece's card\n");
                ui.HoverGate(true);
                yield return new WaitForSeconds(0.3f);
                Debug.Log("ui shot: make gate preview " + ui.GatePreviewShown);
                yield return Shot(dir, "ui-08q2-gate-preview.png");
                if (!ui.GatePreviewShown) gateWrong.Append("ui-08q2 make gate: hovering Make gate lit nothing on the ground\n");
                ui.HoverGate(false);
                Press("card gate");
                yield return new WaitForSeconds(0.4f);
                int gates = four.FindAll(w => ui.Catalog.Row(w.kind) != null && ui.Catalog.Row(w.kind).mode == PlaceMode.Gate).Count;
                Debug.Log("ui shot: gate made from " + gates + " pieces");
                yield return Shot(dir, "ui-08q3-gate-made.png");
                if (gates != 3) gateWrong.Append("ui-08q3 make gate: " + gates + " pieces became the gate, wanted 3\n");
                ui.Select(lone.id);
                yield return new WaitForSeconds(0.3f);
                gateBtn = System.Array.Find(ui.GetComponentsInChildren<UnityEngine.UI.Button>(), x => x.name == "card gate");
                string refused = gateBtn != null ? gateBtn.GetComponentInChildren<UnityEngine.UI.Text>().text : "";
                Debug.Log("ui shot: make gate on a lone piece: '" + refused + "'");
                yield return Shot(dir, "ui-08q4-gate-refused.png");
                if (!refused.Contains("straight run") || (gateBtn != null && gateBtn.interactable)) gateWrong.Append("ui-08q4 make gate: a lone piece's button reads '" + refused + "'\n");
                ui.Select(0);
                foreach (var w in four) game.State.walls.Remove(w);
                game.State.walls.Remove(lone);
                yield return Frames(2);
                if (gateWrong.Length > 0) System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ui-overlaps.txt"), gateWrong.ToString());
            }

            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
