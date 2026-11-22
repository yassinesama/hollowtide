using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Hollowtide.UI.Test
{
    // A stand in for the real sim, so the UI can be built and tried before the sim exists.
    // It fills a UiState with an example base, says yes or no to commands with the same reason
    // strings the sim uses, prints every command it gets, and runs a toy clock with a toy night.
    // None of these rules are the game's rules: they only exist to make the UI testable.
    public class FakeGame : IUiGame
    {
        public UiState State { get; private set; } = new UiState();
        public float RevealRadius = 45f;
        readonly UiCatalog catalog;
        int nextId = 100;
        public const int HeroId = 7;   // the fake hero's id for orders (MoveUnits, AttackTarget, AttackMove)
        Vector2 heroTarget = new Vector2(3, -3);
        UiNode gatherNode;
        float gatherTimer;
        float spawnTimer, shootTimer, refillTimer;
        public bool Frozen;   // the screenshot run stops the toy world so pictures are repeatable

        public const float DaySeconds = 120f, DuskSeconds = 30f, NightSeconds = 120f;

        public FakeGame(UiCatalog catalog)
        {
            this.catalog = catalog;
            // The halved grid (DESIGN.md "The grid is halved"): one metre tiles, buildings on 2, 3 or
            // 4 tiles a side, the storehouse big and dear, a belt tile half the old price.
            PlacementTool.Tile = 1f;
            foreach (var row in catalog.rows) if (TilesOf.TryGetValue(row.kind, out int n)) row.tiles = n;
            var store = catalog.Row("storehouse");
            if (store != null) store.cost["wood"] = 80;
            var belt = catalog.Row("belt");
            if (belt != null) belt.perMetre["wood"] = 0.25f;
            // Damage a shot per ammo, as the bridge fills it from content's feed rows.
            var arrows = catalog.Row("arrow_tower");
            if (arrows != null) { arrows.damage["wood"] = 10; arrows.damage["stone"] = 20; }
            Fill();
        }

        static readonly Dictionary<string, int> TilesOf = new Dictionary<string, int>
        {
            ["lumber_camp"] = 2, ["mine"] = 2, ["unloader"] = 2,
            ["arrow_tower"] = 2, ["tesla_tower"] = 2,
            ["mason"] = 3, ["forge"] = 3, ["combiner"] = 3, ["barracks"] = 3, ["catapult"] = 3,
            ["storehouse"] = 4,
        };

        float restartDue = -1f;
        System.Action restartDone;

        // Like the real bridge, a restart takes a moment: a new state, then done.
        string map = "first";

        public void RestartOnMap(string mapId, System.Action done) { map = mapId; Restart(done); }
        public void RestartOnMapAtRing(string mapId, int ring, System.Action done) { map = mapId; catalog.maxRing = ring; Restart(done); }

        // The pause menu's sliders: kept here like the real game keeps them, logged when they move.
        public float MusicVolume { get; private set; } = 0.7f;
        public float EffectsVolume { get; private set; } = 1f;
        public void SetMusicVolume(float v) { MusicVolume = v; Debug.Log("[fake game] music volume " + v.ToString("0.00")); }
        public void SetEffectsVolume(float v) { EffectsVolume = v; Debug.Log("[fake game] effects volume " + v.ToString("0.00")); }

        // The building card's numbers, made up but steady: each item a maker eats 4 a minute, each it
        // makes 6; a tower fires 30 of 60 a minute at its catalog range, 10 a shot.
        // The start menu (11 Nov): a save to continue and the test maps.
        public bool HasSave => true;
        public string BuildTime => "2026-11-13T23:09";   // the version stamp shots (13 Nov)
        public string BuildKind => "quick";
        public string SimCommit => "e26fa93";
        // A save that replays slowly (13 Nov, the loading panel shot): HoldLoad keeps Continue loading until cancelled.
        public bool HoldLoad;
        public int LoadTickReached { get; set; }
        public int LoadTickTarget { get; set; }
        public string LoadWay { get; set; }
        public string LoadWhyReplay { get; set; }
        public bool LoadCancelled { get; private set; }
        public bool CancelAsked { get; private set; }
        public void CancelLoad() { CancelAsked = true; LoadCancelled = true; }
        public void ContinueSave(System.Action done)
        {
            LoadCancelled = false; CancelAsked = false;
            if (!HoldLoad) done?.Invoke();
        }
        // The attack alert stays on while any attack ping is listed (the shots add one, then clear them).
        public bool AttackAlertOn => State.attackPings.Count > 0;
        // The march alert stays on while any sighting ping is listed.
        public bool MarchAlertOn => State.spottedPings.Count > 0;
        // Shots: flyers coming at this place (19 Nov). Null: no list, the screen reads the two flags.
        public Vector2? AirAt;
        // Shots: a boss coming (its kind), where, and whether it has appeared (19 Nov).
        public string BossComing { get; set; }
        // Shots: the monsters' road for the coverRoad helper (19 Nov).
        public List<Vector2> RoadCellList;
        public IReadOnlyList<Vector2> RoadCells => RoadCellList;
        // Shots: the first day's checklist (19 Nov).
        public List<UiCheck> DayChecks;
        public IReadOnlyList<UiCheck> DayChecklist => DayChecks;
        public int Moon;   // shots: 2 full moon, 3 blood moon
        public int MoonTonight => Moon;
        public Vector2 BossAt;
        public bool BossHere;
        readonly List<(string kind, Vector2 at)> alertList = new List<(string, Vector2)>();
        public IReadOnlyList<(string kind, Vector2 at)> ActiveAlerts
        {
            get
            {
                if (AirAt == null && BossComing == null) return null;
                alertList.Clear();
                if (AttackAlertOn) alertList.Add(("attack", State.attackPings[State.attackPings.Count - 1].pos));
                if (MarchAlertOn) alertList.Add(("march", State.spottedPings[State.spottedPings.Count - 1].pos));
                if (AirAt != null) alertList.Add(("air", AirAt.Value));
                if (BossComing != null) alertList.Add((BossHere ? "boss_here" : "boss_coming", BossAt));
                return alertList;
            }
        }
        public string SaveSummary => "Night 3, Mountain hold";
        public string SaveCannotLoad { get; set; }   // shots: a save this build cannot load
        public float LoadProgress => 0.4f;
        // Every blocked click, for the shot run's check: one per click, with the words shown (13 Nov).
        public readonly List<(string tried, string kind, Vector2? at, string reason, string words)> Blocked = new List<(string, string, Vector2?, string, string)>();
        public void NoteBlocked(string tried, string kind, Vector2? at, string reason, string words = null) => Blocked.Add((tried, kind, at, reason, words));
        // The replay list shot (13 Nov): two bots, two maps, seeds out of order, one game from an older build.
        public List<UiReplayEntry> Replays => new List<UiReplayEntry>
        {
            new UiReplayEntry { id = "yassine-valley-14", personality = "yassine", map = "valley", reached = "night 4, Hearthfire lost", why = "best 1 of 20 for yassine on valley" },
            new UiReplayEntry { id = "newcomer-mountain-hold-1", personality = "newcomer", map = "mountain-hold", reached = "night 6, Hearthfire lost", why = "longest game for newcomer on mountain-hold" },
            new UiReplayEntry { id = "yassine-valley-old-3", personality = "yassine", map = "valley", reached = "night 2, Hearthfire lost", why = "", playable = false, notPlayable = "made on an older build" },
            new UiReplayEntry { id = "yassine-valley-1", personality = "yassine", map = "valley", reached = "night 9, won", why = "worst 1 of 20 for yassine on valley" },
        };
        // A film playing (22 Nov, the replay resources check): a row of the list starts it at once, Back leaves it.
        public bool ReplayOn { get; set; }
        public UiReplay Replay { get; set; }
        public void StartReplay(string id, System.Action done)
        {
            ReplayOn = true;
            Replay = new UiReplay { tick = 2400, ticks = 24000, night = 2, hearthHp = 80, hearthMax = 100, playing = true };
            Replay.marks.Add(new UiReplayMark { tick = 6000, kind = "night", label = "Night 1" });
            done?.Invoke();
        }
        public void LeaveReplay(System.Action done) { ReplayOn = false; Replay = null; done?.Invoke(); }
        public List<UiMenuMap> TestMaps => new List<UiMenuMap>
        {
            new UiMenuMap { id = "mountain", name = "Mountain hold" }, new UiMenuMap { id = "first", name = "First light" },
            new UiMenuMap { id = "barracks", name = "Barracks" }, new UiMenuMap { id = "testbed", name = "Testbed" },
            new UiMenuMap { id = "equilibrium", name = "Equilibrium" },
        };

        // The enemy card (11 Nov): example numbers by kind, a dragon breathes every 8 seconds.
        public bool TryEnemyCard(int enemyId, UiEnemyCard into)
        {
            for (int i = 0; i < State.enemyCount; i++)
                if (State.enemies[i].id == enemyId)
                {
                    var e = State.enemies[i];
                    if (!TryEnemyKindCard(e.kind, into)) return false;
                    into.id = e.id; into.hp = e.hp; into.maxHp = e.maxHp;
                    if (into.special != null) into.specialIn = Mathf.Repeat(8f - Time.time, 8f);
                    return true;
                }
            return false;
        }

        public bool TryEnemyKindCard(string kind, UiEnemyCard into)
        {
            if (kind == null) return false;
            into.kind = kind; into.name = null; into.id = 0;
            into.boss = kind == "dragon" || kind == "golem" || kind == "necromancer";
            into.flies = kind == "dragon" || kind == "carrion_kite";
            into.onlyTowersHurt = false;
            into.hp = into.maxHp = into.boss ? 900f : 60f;
            into.damage = into.boss ? 40f : 8f; into.attacksPerSecond = into.boss ? 0.5f : 1f;
            into.speed = into.flies ? 3.5f : 2f; into.armor = into.boss ? 4f : 0f; into.attackRange = kind == "bone_archer" ? 9f : 1.2f;
            into.special = kind == "dragon" ? "breath" : kind == "bone_archer" ? "fire_arrow" : null;
            into.specialEverySeconds = into.special != null ? 8f : 0f; into.specialIn = -1f;
            into.resists.Clear(); into.weakTo.Clear();
            if (kind == "dragon") { into.resists["fire"] = 0f; into.weakTo["frost"] = 1.5f; }
            else if (kind == "golem") { into.resists["physical"] = 0f; into.resists["pierce"] = 0.25f; into.weakTo["lightning"] = 2f; }
            else { into.resists["pierce"] = 0.75f; into.weakTo["fire"] = 1.5f; }
            return true;
        }

        public bool TryBuildingStats(int buildingId, UiBuildingStats into)
        {
            var b = State.buildings.Find(x => x.id == buildingId);
            if (b == null) return false;
            var row = catalog.Row(b.kind);
            into.rates.Clear();
            if (row != null)
            {
                foreach (var k in CardPlan.Eats(row.eats, row.recipes.ConvertAll(r => (IDictionary<string, int>)r.input), null)) into.rates.Add(new UiItemRate { item = k, neededPerMinute = 4f });
                foreach (var k in CardPlan.Makes(row.makes, row.recipes.ConvertAll(r => (IDictionary<string, int>)r.output))) into.rates.Add(new UiItemRate { item = k, madePerMinute = 6f });
            }
            into.isTower = row != null && row.isTower;
            into.shotsPerMinute = into.isTower ? 30f : 0f;
            into.maxShotsPerMinute = into.isTower ? 60f : 0f;
            into.range = row != null ? row.range : 0f;
            into.damagePerShot = into.isTower ? 10f : 0f;
            // Tech boosts (11 Nov): the tower techs bought so far show on every tower's card.
            into.boosts.Clear(); into.plainRange = -1f; into.plainShotsPerMinute = -1f;
            if (into.isTower)
            {
                foreach (var t in new[] { "sharp_arrows", "long_sight", "fast_cranks" }) if (State.researched.Contains(t)) into.boosts.Add(t);
                if (State.researched.Contains("long_sight")) { into.plainRange = into.range; into.range += 2f; }
                if (State.researched.Contains("fast_cranks")) { into.plainShotsPerMinute = into.shotsPerMinute; into.shotsPerMinute *= 1.2f; }
            }
            // Cooking: the barracks waits for 5 iron, any other maker is 60 percent through its first output.
            into.cookingItem = into.cookingUnit = null; into.progress = 0f; into.secondsLeft = 0f; into.missing.Clear();
            if (b.kind == "barracks") into.missing["iron"] = 5;
            else if (row != null)
            {
                var makes = CardPlan.Makes(row.makes, row.recipes.ConvertAll(r => (IDictionary<string, int>)r.output));
                if (makes.Count > 0) { into.cookingItem = makes[0]; into.progress = 0.6f; into.secondsLeft = 4f; }
            }
            // Makers that make sense: the first recipe 60 percent made, a second one stopped with its
            // output full; the barracks waits for iron.
            into.making.Clear(); into.stocksIn.Clear(); into.stocksOut.Clear(); into.queue.Clear(); into.queueMax = 0;
            if (row != null)
            {
                int k = 0;
                foreach (var r in row.recipes)
                {
                    var slot = new UiMakeSlot { unit = string.IsNullOrEmpty(r.unit) ? null : r.unit };
                    if (slot.unit == null) foreach (var kv in r.output) { slot.item = kv.Key; break; }
                    if (b.kind == "barracks") { if (k == 0) { slot.running = true; slot.progress = 0.4f; slot.queued = 3; } else { slot.stall = "no_input"; slot.missing["iron"] = 5; } }
                    else if (k == 0) { slot.running = true; slot.progress = 0.6f; }
                    else slot.stall = "output_full";
                    into.making.Add(slot);
                    if (slot.item != null) into.stocksOut.Add(new UiStock { item = slot.item, count = k == 0 ? 3 : 10, cap = 10 });
                    foreach (var kv in r.input) if (!into.stocksIn.Exists(x => x.item == kv.Key)) into.stocksIn.Add(new UiStock { item = kv.Key, count = into.stocksIn.Count == 0 ? 7 : 10, cap = 10 });
                    k++;
                }
            }
            return true;
        }

        public void Restart(System.Action done)
        {
            Debug.Log("[fake game] restart");
            restartDue = Time.unscaledTime + 0.8f;
            restartDone = done;
        }

        void Fill()
        {
            State = new UiState();
            // A performance sample like world's PerfLog sends (14 Nov), so shot 20p shows every line.
            State.perf = new UiPerf { simStepMs = 2.4f, simWorstMs = 6.1f, behindTicks = 0f, beltItems = 236, enemies = 18, instances = 2550, slowest = "belts 3.1 ms", rssMb = 812f, monoHeapMb = 96f };
            queue.Clear();
            heroTarget = new Vector2(3, -3); gatherNode = null;
            var s = State;
            s.embers = 2;   // two embers to spend, so the tree shows a choice
            s.clock.day = 2; s.clock.phase = UiPhase.Day; s.clock.secondsLeftInPhase = 74f; s.clock.speed = 1;
            s.clock.seasonName = "summer"; s.clock.seasonCount = 4; s.clock.nightCount = 12;
            foreach (var (k, n) in new[] { ("wood", 120), ("stone", 18), ("iron", 30), ("iron_ore", 6), ("coal", 12), ("copper", 9), ("arrow", 40) }) s.pile[k] = n;
            s.hearthfire = new UiHearthfire { id = nextId++, pos = Vector2.zero, level = 2, lit = true, hp = 100, maxHp = 100 };
            FireNumbers();
            // A map for the minimap: 120 m square, a lake in the west, rock in the south east,
            // revealed within the reveal radius.
            var m = s.map; m.bounds = new Rect(-60, -60, 120, 120); m.cellSize = 1f; m.width = 120; m.height = 120;
            m.terrain = new byte[120 * 120]; m.fog = new byte[120 * 120]; m.explored = new byte[120 * 120];
            for (int y = 0; y < 120; y++)
                for (int x = 0; x < 120; x++)
                {
                    var p = new Vector2(x - 60 + 0.5f, y - 60 + 0.5f);
                    if ((p - new Vector2(-30, 8)).magnitude < 9f) m.terrain[y * 120 + x] = 1;
                    else if (p.x > 22 && p.x < 34 && p.y > -26 && p.y < -14) m.terrain[y * 120 + x] = 3;
                    m.fog[y * 120 + x] = (byte)(p.magnitude < RevealRadius ? 1 : 0);
                    // Seen once but out of sight now: a ring past the sight, and the north west corner.
                    m.explored[y * 120 + x] = (byte)(p.magnitude < RevealRadius + 10f || (p.x < -35 && p.y > 30) ? 1 : 0);
                }
            m.terrainVersion++;
            s.mapName = map == "equilibrium" ? "Equilibrium world" : "First light";
            s.mapId = map;
            s.endlessPerMinute = map == "equilibrium" ? 40 : 0;
            s.hero = new UiHero { id = HeroId, pos = new Vector2(3, -3), hp = 80, maxHp = 100, stackMax = 10 };
            s.spawnRates["runner"] = 30;

            Node("woods", -11, 5, 3f); Node("quarry", 9, 9, 2.5f); Node("iron", 13, -7, 2f); Node("coal", -8, -11, 2f); Node("copper", -17, -4, 2f);

            // On one metre tiles: a 2 or 4 tile building centres on a tile corner (whole numbers), a 3
            // tile one and a belt on a tile centre (halves).
            var mine = Building("mine", 13, -7);
            var forge = Building("forge", 13.5f, 0.5f);
            var tower = Building("arrow_tower", 2, 12); Hopper(tower, "arrow", 7); tower.fedPercent = 64;
            tower.moreHoppers.Add(new UiHopper { item = "iron_arrow", count = 4, max = 10 });
            tower.moreHoppers.Add(new UiHopper { item = "stone_arrow", count = 6, max = 10 });
            tower.lastAmmo = "iron_arrow";   // it just shot a husk
            var flame = Building("catapult", 9, 14); Hopper(flame, "stone", 0); flame.fedPercent = 0; flame.accepts.Add("stone");   // the empty tower
            flame.light = UiLight.Red; flame.lightReason = "EmptyShots";
            var frost = Building("ballista_mast", -6, 13); Hopper(frost, "iron_arrow", 10); frost.fedPercent = 100; frost.targetRule = UiTargetRule.Strongest;
            var store = Building("storehouse", -4, -7);
            store.arriving.Add("stone");   // a stone belt ends here while the catapult is empty
            var unloader = Building("unloader", -1, -7); unloader.stall = "nothing_picked";
            unloader.light = UiLight.Red; unloader.lightReason = "NothingPicked";
            var ruin = Building("arrow_tower", -12, 0); ruin.wrecked = true; ruin.hp = 0; Hopper(ruin, null, 0);
            var barracks = Building("barracks", -12.5f, 11.5f); Hopper(barracks, "iron", 4); barracks.moreHoppers.Add(new UiHopper { item = "wood", count = 9, max = 10 }); barracks.hasRally = true; barracks.rally = new Vector2(-6, 18);
            frost.hp = 90; // damaged, shows a health bar
            Belt(new Vector2(13.5f, -5.5f), new Vector2(13.5f, -1.5f));
            mine.stall = "output_full"; mine.light = UiLight.Amber; mine.lightReason = "BackingUp";
            // A belt that runs out into the grass.
            Belt(new Vector2(16.5f, -6.5f), new Vector2(20.5f, -6.5f));
            State.belts[State.belts.Count - 1].deadEnd = true;
            Belt(new Vector2(13.5f, 2.5f), new Vector2(13.5f, 6.5f), new Vector2(2.5f, 6.5f), new Vector2(2.5f, 10.5f));
            Belt(new Vector2(-3.5f, -4.5f), new Vector2(-3.5f, 2.5f), new Vector2(-5.5f, 2.5f));
            // A broken piece between (-5.5, 2.5) and (-5.5, 7.5), then the rest to the frost tower.
            State.beltGaps.Add(new UiBelt { id = nextId++, from = new Vector2(-5.5f, 2.5f), to = new Vector2(-5.5f, 7.5f) });
            Belt(new Vector2(-5.5f, 7.5f), new Vector2(-5.5f, 11.5f));
            Wall("palisade", new Vector2(-10, 18), new Vector2(12, 18), 60, 100);
            Wall("stone", new Vector2(12, 18), new Vector2(12, 12), 400, 400);

            s.outposts.Add(new UiOutpost { id = nextId++, pos = new Vector2(0, 28), radius = 20 });
            var north = new UiRift { id = nextId++, pos = new Vector2(2, 44), visible = true };
            north.nextWave.Add(new UiWaveEntry { enemyKind = "runner", count = 14 });
            north.nextWave.Add(new UiWaveEntry { enemyKind = "bone_archer", count = 3 });
            s.rifts.Add(north);
            s.rifts.Add(new UiRift { id = nextId++, pos = new Vector2(-6, -52), visible = false });

            AddUnit("archer", new Vector2(4, 15), 30, 30);
            AddUnit("archer", new Vector2(-2, 15.5f), 18, 30);
            s.stats["enemiesKilled"] = 0; s.stats["itemsProduced"] = 0; s.stats["towersLost"] = 0;
        }

        // ----- example data helpers -----

        // Toy numbers: 5 units and 4 m of light per level, 40 wood a level more each time, top at 6.
        void FireNumbers()
        {
            var hf = State.hearthfire;
            hf.unitCap = hf.level * 5; hf.lightRadius = 10 + hf.level * 4;
            hf.growWood = hf.level >= 6 ? 0 : hf.level * 40;
            hf.nextUnitCap = (hf.level + 1) * 5; hf.nextLightRadius = 10 + (hf.level + 1) * 4;
        }

        void Node(string kind, float x, float y, float r) => State.nodes.Add(new UiNode { id = nextId++, kind = kind, pos = new Vector2(x, y), radius = r, remaining = 200 });

        UiBuilding Building(string kind, float x, float y, int rot = 0)
        {
            var b = new UiBuilding { id = nextId++, kind = kind, pos = new Vector2(x, y), rotation = rot, hp = 200, maxHp = 200 };
            State.buildings.Add(b);
            return b;
        }

        static void Hopper(UiBuilding b, string item, int count) { b.hasHopper = true; b.hopper.item = item; b.hopper.count = count; b.hopper.max = 10; }

        // Like the sim, one piece per tile, edge to edge through its centre (a corner tile turns in it),
        // so the tools find a belt on a tile the way they do in the real game. pts are tile centres.
        void Belt(params Vector2[] pts)
        {
            float tile = PlacementTool.Tile, half = tile / 2f;
            var tiles = new List<Vector2>();
            for (int i = 0; i < pts.Length; i++)
            {
                if (i == 0) { tiles.Add(pts[0]); continue; }
                var d = pts[i] - pts[i - 1];
                int n = Mathf.RoundToInt(d.magnitude / tile);
                for (int k = 1; k <= n; k++) tiles.Add(pts[i - 1] + d * ((float)k / n));
            }
            if (tiles.Count < 2) return;
            for (int k = 0; k < tiles.Count; k++)
            {
                var dIn = (k > 0 ? tiles[k] - tiles[k - 1] : tiles[1] - tiles[0]).normalized;
                var dOut = k < tiles.Count - 1 ? (tiles[k + 1] - tiles[k]).normalized : dIn;
                State.belts.Add(new UiBelt { id = nextId++, from = tiles[k] - dIn * half, to = tiles[k] + dOut * half });
            }
            // Like the sim: an end that touches no other piece and no building is open.
            foreach (var bl in State.belts)
                bl.deadEnd = !State.belts.Exists(o => (o.from - bl.to).sqrMagnitude < 0.01f)
                    && !InsideBuilding(bl.to, 0.6f, out _);   // the end tile beside its footprint
        }

        void Wall(string kind, Vector2 a, Vector2 b, float hp, float max) => State.walls.Add(new UiWall { id = nextId++, kind = kind, from = a, to = b, hp = hp, maxHp = max, repairItem = kind == "stone" ? "stone" : "wood", hpPerItem = 10 });

        void AddUnit(string kind, Vector2 p, float hp, float max)
        {
            State.units[State.unitCount++] = new UiActor { id = nextId++, kind = kind, pos = p, hp = hp, maxHp = max, targetRule = UiTargetRule.ClosestToHearthfire };
        }

        public void AddEnemy(string kind, Vector2 p, float hp, float max)
        {
            if (State.enemyCount < State.enemies.Length)
                State.enemies[State.enemyCount++] = new UiActor { id = nextId++, kind = kind, pos = p, hp = hp, maxHp = max };
        }

        public void SetPhase(UiPhase phase, float secondsLeft)
        {
            State.clock.phase = phase; State.clock.secondsLeftInPhase = secondsLeft;
        }

        // Like the sim: a walk into the lake or off the map stops at the closest reachable point.
        Vector2 Reachable(Vector2 p)
        {
            p = new Vector2(Mathf.Clamp(p.x, -58f, 58f), Mathf.Clamp(p.y, -58f, 58f));
            var lake = new Vector2(-30, 8);
            if ((p - lake).magnitude < 9.5f) p = lake + (p - lake).normalized * 9.5f;
            return p;
        }

        // ----- the door -----

        // Set by the test run: the tiles a belt check says become bridges, and the tile it refuses.
        public List<Vector2> BridgesOnLine;
        public Vector2? CrossRefused;
        // Shots: a drawn belt crossing this building is laid only up to the tile before it, like the sim since 13 Nov evening (0: off).
        public int CutBeltOnBuilding;

        static readonly string[] FakeSeasons = { "summer", "autumn", "winter", "spring" };
        static readonly string[] AllSides ={ "north", "east", "south", "west" };

        // As the sim: makers and gatherers give on every side, makers, towers and stores take on every
        // side, a junction takes and gives on every side.
        static void SidesOf(BarRow row, out string[] ins, out string[] outs)
        {
            var none = new string[0];
            bool gatherer = row.kind == "lumber_camp" || row.kind == "mine" || row.kind == "unloader";
            bool maker = row.recipes.Count > 0 && row.kind != "barracks";
            bool taker = row.isTower || row.kind == "storehouse" || row.kind == "barracks";
            bool junction = row.kind == "belt_junction";
            ins = maker || taker || junction ? AllSides : none;
            outs = maker || gatherer || junction ? AllSides : none;
        }

        // The belts that meet a building: in where one ends beside it, out where one starts.
        public bool TryLinks(int id, List<UiPieceLink> into)
        {
            into.Clear();
            var b = State.buildings.Find(x => x.id == id);
            var row = b != null ? catalog.Row(b.kind) : null;
            if (row == null) return false;
            // A belt tile beside it: in when it runs toward the building, out when it runs away.
            foreach (var bl in State.belts)
            {
                var mid = PlacementTool.SnapPoint((bl.from + bl.to) / 2f);
                int side = SideBeside(b.pos, row.size, mid);
                if (side < 0) continue;
                bool toward = (bl.to - b.pos).sqrMagnitude < (bl.from - b.pos).sqrMagnitude;
                into.Add(new UiPieceLink { otherId = bl.id, otherKind = "belt", outFlow = !toward, side = side });
            }
            return true;
        }

        // The side (0 north, 1 east, 2 south, 3 west) whose row of tiles just outside the footprint
        // holds p, any edge tile of a 2, 3 or 4 tile building; -1 when p is not beside it.
        static int SideBeside(Vector2 centre, float size, Vector2 p)
        {
            var d = p - centre;
            float half = size / 2f, tile = PlacementTool.Tile;
            bool alongX = Mathf.Abs(d.x) < half, alongY = Mathf.Abs(d.y) < half;
            if (alongX && d.y > half && d.y < half + tile) return 0;
            if (alongY && d.x > half && d.x < half + tile) return 1;
            if (alongX && d.y < -half && d.y > -half - tile) return 2;
            if (alongY && d.x < -half && d.x > -half - tile) return 3;
            return -1;
        }

        // Every side the kind can use, turned by the building's rotation; all free here.
        public bool TrySockets(int id, List<UiSocket> into)
        {
            into.Clear();
            var b = State.buildings.Find(x => x.id == id);
            var row = b != null ? catalog.Row(b.kind) : null;
            if (row == null) return false;
            SidesOf(row, out var inSides, out var outSides);
            void Add(string side, bool input)
            {
                int a = SideMath.Turned(side, b.rotation);
                var d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                into.Add(new UiSocket { pos = b.pos + d * (row.size / 2f), angle = a, input = input, free = true });
            }
            foreach (var s in inSides) Add(s, true);
            foreach (var s in outSides) Add(s, false);
            return true;
        }

        // A toy router: out of the first output, an L to just outside the first input.
        public bool TryRouteBelt(int fromId, int toId, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = null;
            var outs = new List<UiSocket>(); var ins = new List<UiSocket>();
            TrySockets(fromId, outs); outs.RemoveAll(x => x.input);
            if (outs.Count == 0) { reason = "no_output"; return false; }
            Vector2 end; int endSide;
            if (toId == State.hearthfire.id) { end = State.hearthfire.pos + new Vector2(0, -2.5f); endSide = 270; }
            else
            {
                TrySockets(toId, ins); ins.RemoveAll(x => !x.input);
                if (ins.Count == 0) { reason = "no_input"; return false; }
                end = ins[0].pos; endSide = ins[0].angle;
            }
            Vector2 D(int a) => new Vector2(Mathf.Round(Mathf.Cos(a * Mathf.Deg2Rad)), Mathf.Round(Mathf.Sin(a * Mathf.Deg2Rad)));
            var a0 = outs[0].pos + D(outs[0].angle) * 0.5f;
            var b0 = end + D(endSide) * 0.5f;
            a0 = PlacementTool.SnapPoint(a0); b0 = PlacementTool.SnapPoint(b0);   // on tile centres
            into.Add(a0);
            if (Mathf.Abs(a0.x - b0.x) > 0.01f && Mathf.Abs(a0.y - b0.y) > 0.01f) into.Add(new Vector2(b0.x, a0.y));
            into.Add(b0);
            return true;
        }

        // Shots (case 5, 14 Nov): answer the port calls like world does. Off: the old route calls only, as before.
        public bool PortsOn;

        // One port per tile along each side the kind uses, on the tile just outside the footprint (sim BeltPorts).
        public bool TryPorts(int buildingId, bool inputs, List<UiPort> into)
        {
            into.Clear();
            if (!PortsOn) return false;
            var b = State.buildings.Find(x => x.id == buildingId);
            var row = b != null ? catalog.Row(b.kind) : null;
            if (row == null) return false;
            SidesOf(row, out var inSides, out var outSides);
            float t = PlacementTool.Tile, half = row.size / 2f;
            int n = Mathf.Max(1, Mathf.RoundToInt(row.size / t));
            foreach (var s in inputs ? inSides : outSides)
            {
                int a = ((SideMath.Turned(s, b.rotation) % 360) + 360) % 360;
                var d = new Vector2(Mathf.Round(Mathf.Cos(a * Mathf.Deg2Rad)), Mathf.Round(Mathf.Sin(a * Mathf.Deg2Rad)));
                var along = new Vector2(-d.y, d.x);
                int side = a == 90 ? 0 : a == 0 ? 1 : a == 270 ? 2 : 3;
                for (int k = 0; k < n; k++)
                    into.Add(new UiPort { tile = b.pos + d * (half + t / 2f) + along * (-half + t / 2f + k * t), side = side });
            }
            return true;
        }

        // Into one port: from the drag's tile, one bend on the side that does not cross the building, ending on the port's tile.
        public bool TryRouteInPort(Vector2 from, int toId, int port, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = null;
            var ports = new List<UiPort>();
            if (!TryPorts(toId, true, ports)) { reason = "not_mapped"; return false; }
            if (ports.Count == 0) { reason = "no_input"; return false; }
            var b = State.buildings.Find(x => x.id == toId);
            float half = catalog.Row(b.kind).size / 2f;
            bool Inside(Vector2 q) => Mathf.Abs(q.x - b.pos.x) < half && Mathf.Abs(q.y - b.pos.y) < half;
            var p = ports[port < 0 || port >= ports.Count ? 0 : port].tile;
            var a = PlacementTool.SnapPoint(from);
            into.Add(a);
            if (Mathf.Abs(a.x - p.x) > 0.01f && Mathf.Abs(a.y - p.y) > 0.01f)
            {
                var mid = new Vector2(p.x, a.y);
                into.Add(Inside(mid) ? new Vector2(a.x, p.y) : mid);
            }
            into.Add(p);   // also when the drag already stands on the port, like the test fake (the gesture drops repeats)
            return true;
        }

        // A toy out-of-a-building router (13 Nov): from the tile beside its first free output, an L to the drag's tile.
        public bool TryRouteOut(int fromId, Vector2 to, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = null;
            var outs = new List<UiSocket>();
            TrySockets(fromId, outs); outs.RemoveAll(x => x.input);
            if (outs.Count == 0) { reason = "no_output"; return false; }
            var d = new Vector2(Mathf.Round(Mathf.Cos(outs[0].angle * Mathf.Deg2Rad)), Mathf.Round(Mathf.Sin(outs[0].angle * Mathf.Deg2Rad)));
            var a = PlacementTool.SnapPoint(outs[0].pos + d * 0.5f); var b = PlacementTool.SnapPoint(to);
            into.Add(a);
            if (Mathf.Abs(a.x - b.x) > 0.01f && Mathf.Abs(a.y - b.y) > 0.01f) into.Add(new Vector2(b.x, a.y));
            if ((a - b).sqrMagnitude > 0.01f) into.Add(b);
            if (into.Count < 2) { reason = "bad_shape"; into.Clear(); return false; }
            return true;
        }

        // LateChecks: answer nothing, as the real game does for a frame or two on a new spot (12 Nov sweep), so
        // a shot sees what the screen shows while it waits.
        public bool LateChecks;
        public bool TryCheck(UiCommand c, out UiResult result) { if (LateChecks) { result = default; return false; } result = Judge(c, false); return true; }

        // A toy point router: one bend, longer side first, ends on tile centres.
        public bool TryRoutePoints(Vector2 from, Vector2 to, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = null;
            var a = PlacementTool.SnapPoint(from); var b = PlacementTool.SnapPoint(to);
            if ((a - b).sqrMagnitude < 0.01f) { reason = "bad_shape"; return false; }
            into.Add(a);
            if (Mathf.Abs(a.x - b.x) > 0.01f && Mathf.Abs(a.y - b.y) > 0.01f) into.Add(Mathf.Abs(b.x - a.x) >= Mathf.Abs(b.y - a.y) ? new Vector2(b.x, a.y) : new Vector2(a.x, b.y));
            into.Add(b);
            return true;
        }

        // Like the real bridge, the answer comes back a little later, not at once.
        public float AnswerDelay = 0.15f;
        readonly List<(float due, UiCommand cmd, System.Action<UiResult> done)> queue = new List<(float, UiCommand, System.Action<UiResult>)>();

        public readonly List<UiCommand> Sent = new List<UiCommand>();   // every command, for the shot run's click checks (13 Nov)

        public void Send(UiCommand c, System.Action<UiResult> done)
        {
            Sent.Add(c);
            Debug.Log("[fake game] sent " + Describe(c));
            queue.Add((Time.unscaledTime + AnswerDelay, c, done));
        }

        // Runs the commands whose time has come, in the order they were sent.
        public void Answer(bool all = false)
        {
            if (restartDue > 0 && Time.unscaledTime >= restartDue)
            {
                restartDue = -1f;
                Fill();
                Frozen = false;
                var d = restartDone; restartDone = null;
                d?.Invoke();
            }
            while (queue.Count > 0 && (all || queue[0].due <= Time.unscaledTime))
            {
                var (_, c, done) = queue[0];
                queue.RemoveAt(0);
                var r = Judge(c, true);
                Debug.Log("[fake game] " + Describe(c) + " -> " + (r.ok ? "ok" : r.reason));
                done?.Invoke(r);
            }
        }

        static string P(Vector2 v) => "(" + v.x.ToString("0.#") + ", " + v.y.ToString("0.#") + ")";

        public static string Describe(UiCommand c)
        {
            switch (c)
            {
                case PlaceBuilding b: return "PlaceBuilding " + b.kind + " at " + P(b.pos) + " rotation " + b.rotation;
                case PlaceBelt b: { var sb = new StringBuilder("PlaceBelt"); foreach (var p in b.points) sb.Append(' ').Append(P(p)); return sb.ToString(); }
                case PlaceBeltPiece bp: return "PlaceBeltPiece at " + P(bp.pos) + " to side " + bp.toSide;
                case PlaceWall w: return "PlaceWall " + w.kind + " " + P(w.from) + " to " + P(w.to);
                case Remove r: return "Remove " + r.id;
                case SetTargetRule t: return "SetTargetRule " + t.id + " " + t.rule;
                case SetRally r: return "SetRally " + r.barracksId + " " + P(r.pos);
                case SetUnloaderItem u: return "SetUnloaderItem " + u.id + " " + u.item;
                case RepairWall rw: return "RepairWall " + rw.id;
                case SetSpeed s: return "SetSpeed " + s.speed;
                case HeroMove m: return "HeroMove " + P(m.pos);
                case AttackTarget at: return "AttackTarget " + at.enemyId + " by " + string.Join(",", at.ids);
                case SetFocus sf: return "SetFocus " + (sf.rule ?? "none") + " by " + string.Join(",", sf.ids);
                case RecallHero _: return "RecallHero";
                case DismissUnit du: return "DismissUnit " + string.Join(",", du.ids);
                case AttackMove am: return "AttackMove " + P(am.pos) + " by " + string.Join(",", am.ids);
                case HeroGather g: return "HeroGather node " + g.nodeId;
                case HeroLoad l: return "HeroLoad " + l.item + " from " + l.storehouseId;
                case HeroUnload u: return "HeroUnload into " + u.targetId;
                case HeroCallUnits c2: return "HeroCallUnits radius " + c2.radius;
            }
            return c.GetType().Name;
        }

        UiResult Pay(Dictionary<string, int> cost, float times, bool commit)
        {
            foreach (var kv in cost)
                if (State.Pile(kv.Key) < Mathf.CeilToInt(kv.Value * times)) return UiResult.No("not_enough_" + kv.Key);
            if (commit) foreach (var kv in cost) State.pile[kv.Key] = State.Pile(kv.Key) - Mathf.CeilToInt(kv.Value * times);
            // The price rides on the answer, as the sim's does (06p: a far answer had no price, so the group's line never showed).
            var paid = new UiResult { ok = true, cost = new Dictionary<string, int>() };
            foreach (var kv in cost) paid.cost[kv.Key] = Mathf.CeilToInt(kv.Value * times);
            return paid;
        }

        bool InsideBuilding(Vector2 p, float margin, out UiBuilding hit)
        {
            foreach (var b in State.buildings)
            {
                float half = (catalog.Row(b.kind)?.size ?? PlacementTool.Tile) / 2f + margin;
                if (Mathf.Abs(p.x - b.pos.x) < half && Mathf.Abs(p.y - b.pos.y) < half) { hit = b; return true; }
            }
            hit = null;
            return false;
        }

        UiResult Footprint(Vector2 p, float size, bool onNodes)
        {
            if (p.magnitude > RevealRadius) return UiResult.No("out_of_fog");
            if (p.magnitude < 2.5f + size / 2f) return UiResult.No("blocked");
            UiNode onNode = null;
            foreach (var n in State.nodes)
            {
                float d = (n.pos - p).magnitude;
                if (onNodes && d <= n.radius) onNode = n;
                else if (d < n.radius + size / 2f) return UiResult.No("blocked");
            }
            if (onNodes && onNode == null) return UiResult.No("not_a_node");
            foreach (var b in State.buildings)
            {
                float other = catalog.Row(b.kind)?.size ?? PlacementTool.Tile;
                if (Mathf.Abs(p.x - b.pos.x) < (size + other) / 2f && Mathf.Abs(p.y - b.pos.y) < (size + other) / 2f)
                    return UiResult.No("blocked");
            }
            return UiResult.Ok;
        }

        UiResult Line(List<Vector2> pts, bool isBelt)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                if (Mathf.Abs(a.x - b.x) > 0.01f && Mathf.Abs(a.y - b.y) > 0.01f) return UiResult.No("bad_shape");
                float len = (b - a).magnitude;
                for (float t = 0; t <= len; t += 0.25f)
                {
                    var p = Vector2.Lerp(a, b, len > 0 ? t / len : 0);
                    if (p.magnitude > RevealRadius) return UiResult.No("out_of_fog");
                    bool nearEnd = (p - pts[0]).magnitude < 0.6f || (p - pts[pts.Count - 1]).magnitude < 0.6f;
                    if (InsideBuilding(p, -0.2f, out _) && !(isBelt && nearEnd)) return UiResult.No("blocked");
                    if (p.magnitude < 2.5f) return UiResult.No("blocked");
                }
            }
            return UiResult.Ok;
        }

        static float Length(List<Vector2> pts) { float l = 0; for (int i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).magnitude; return l; }

        // Shots: when set, rebuild and take down say too_far beyond this many metres from the hero, as the sim does with
        // its build circle (9 Nov). Reinforce and wall repair never do in the sim (73b2c7b): the hero walks there.
        public float FarReach;

        Vector2? TargetPos(UiCommand c)
        {
            int id = c is Remove rm ? rm.id : c is Rebuild rb ? rb.id : c is UpgradeBuilding ub ? ub.id : c is RepairWall rw ? rw.id : c is RepairBuilding rpb ? rpb.id : 0;
            if (id == 0) return null;
            var b = State.buildings.Find(x => x.id == id);
            if (b != null) return b.pos;
            var w = State.walls.Find(x => x.id == id);
            return w != null ? (w.from + w.to) / 2f : (Vector2?)null;
        }

        UiResult Judge(UiCommand c, bool commit)
        {
            if (FarReach > 0f && (c is Remove || c is Rebuild || c is RepairBuilding) && TargetPos(c) is Vector2 tp && (tp - State.hero.pos).magnitude > FarReach)
            {
                // The price rides on the too_far answer (asked of sim 15 Nov): it does not depend on where the hero stands.
                float keep = FarReach; FarReach = 0f;
                var inner = Judge(c, false);
                FarReach = keep;
                var far = UiResult.No("too_far");
                far.cost = inner.cost;
                return far;
            }
            switch (c)
            {
                case PlaceBuilding b:
                {
                    var row = catalog.Row(b.kind);
                    if (row == null) return UiResult.No("unknown_kind");
                    var r = Footprint(b.pos, row.size, b.kind == "mine" || b.kind == "lumber_camp");
                    if (!r.ok) return r;
                    // Over a belt (11:00 rule, 9 Nov): it splices in. The fake's belts carry stone, so a
                    // forge gets the sim's warning and is still allowed.
                    bool onBelt = b.kind != "belt_junction" && b.kind != "belt_overflow" && State.belts.Exists(x =>
                    {
                        var beltMid = (x.from + x.to) / 2f;
                        return Mathf.Abs(beltMid.x - b.pos.x) < row.size / 2f && Mathf.Abs(beltMid.y - b.pos.y) < row.size / 2f;
                    });
                    r = Pay(row.cost, 1, commit);
                    var under = b.kind == "belt_junction" ? new List<UiBelt>() : State.belts.FindAll(x =>
                    {
                        var mid = (x.from + x.to) / 2f;
                        return Mathf.Abs(mid.x - b.pos.x) < row.size / 2f && Mathf.Abs(mid.y - b.pos.y) < row.size / 2f;
                    });
                    if (r.ok && under.Count > 0)
                    {
                        var beltRow = catalog.Row("belt");
                        r.replaced = under.Count;
                        r.refund = new Dictionary<string, int>();
                        foreach (var kv in beltRow.cost) r.refund[kv.Key] = beltRow.LineCost(kv.Key, under.Count);
                        if (commit)
                        {
                            foreach (var x in under) State.belts.Remove(x);
                            foreach (var kv in r.refund) State.pile[kv.Key] = State.Pile(kv.Key) + kv.Value;
                        }
                    }
                    if (r.ok && onBelt && b.kind == "forge") r.warning = "belt_item_not_taken_stone";
                    if (!r.ok || !commit) return r;
                    var nb = Building(b.kind, b.pos.x, b.pos.y, b.rotation);
                    nb.hp = nb.maxHp = 200;
                    if (row.showsHopper) Hopper(nb, null, 0);
                    if (row.hasRally) { nb.hasRally = true; nb.rally = b.pos + new Vector2(0, 4); }
                    return r;
                }
                case PlaceBelt pb:
                {
                    if (pb.points.Count < 2) return UiResult.No("bad_shape");
                    // The water belt, like the sim: every stretch over the lake, the two ends may sit on its shore.
                    if (pb.kind == "belt_water")
                    {
                        var wLake = new Vector2(-30, 8);
                        float wLen = 0f;
                        for (int i = 1; i < pb.points.Count; i++)
                        {
                            var wa = pb.points[i - 1]; var wb = pb.points[i];
                            wLen += (wb - wa).magnitude;
                            for (float wt = 0.25f; wt <= 0.75f; wt += 0.25f) if ((Vector2.Lerp(wa, wb, wt) - wLake).magnitude > 9.5f) return UiResult.No("not_water");
                        }
                        int wTiles = Mathf.Max(1, Mathf.RoundToInt(wLen));
                        var waterCost = new Dictionary<string, int> { ["wood"] = 2 * wTiles, ["block"] = Mathf.CeilToInt(wTiles * 0.5f), ["iron"] = wTiles };
                        return new UiResult { ok = true, cost = waterCost, points = new List<Vector2>(pb.points) };
                    }
                    if (CutBeltOnBuilding != 0 && State.buildings.Find(x => x.id == CutBeltOnBuilding) is UiBuilding cutOn)
                    {
                        // Every tile of the line, "blocked" on the first one inside the building; laid up to the tile before.
                        float half = (catalog.Row(cutOn.kind)?.size ?? 2f) / 2f, t = PlacementTool.Tile;
                        var tilesOn = new List<UiLineTile>();
                        int stop = -1;
                        void Add(Vector2 q)
                        {
                            bool inside = Mathf.Abs(q.x - cutOn.pos.x) < half && Mathf.Abs(q.y - cutOn.pos.y) < half;
                            if (inside && stop < 0) stop = tilesOn.Count;
                            tilesOn.Add(new UiLineTile { pos = q, status = stop == tilesOn.Count ? "blocked" : "new" });
                        }
                        Add(pb.points[0]);
                        for (int i = 1; i < pb.points.Count; i++)
                        {
                            var a = pb.points[i - 1]; var d = pb.points[i] - a; int n = Mathf.RoundToInt(d.magnitude / t);
                            for (int k = 1; k <= n; k++) Add(a + d * (k / (float)n));
                        }
                        if (stop >= 2)
                        {
                            var laidPts = new List<Vector2>();
                            for (int i = 0; i < stop; i++) laidPts.Add(tilesOn[i].pos);
                            if (commit) Belt(laidPts.ToArray());
                            return new UiResult { ok = true, points = laidPts, lineTiles = tilesOn };
                        }
                    }
                    var r = Line(pb.points, true);
                    if (!r.ok) return r;
                    if (!commit && CrossRefused.HasValue) return new UiResult { reason = "no_cross", crossAt = CrossRefused };
                    if (!commit && BridgesOnLine != null) return new UiResult { ok = true, points = new List<Vector2>(pb.points), bridges = BridgesOnLine, bridgeCost = new Dictionary<string, int> { { "wood", 2 * BridgesOnLine.Count } } };
                    // Past the build circle only the stretch inside is laid, as the sim says for a check.
                    if (!commit && State.buildCircles.Count > 0)
                    {
                        var ring = State.buildCircles[0];
                        var inside = new List<Vector2>();
                        foreach (var q in pb.points) { if ((q - ring.pos).magnitude > ring.radius) break; inside.Add(q); }
                        if (inside.Count >= 2 && inside.Count < pb.points.Count) return new UiResult { ok = true, points = inside, cutAtCircle = true };
                    }
                    var beltRow = catalog.Row("belt");
                    float tiles = Length(pb.points) / PlacementTool.Tile + 1f;   // the price is per tile, both end tiles counted
                    foreach (var kv in beltRow.cost) if (State.Pile(kv.Key) < beltRow.LineCost(kv.Key, tiles)) return UiResult.No("not_enough_" + kv.Key);
                    if (commit)
                    {
                        foreach (var kv in beltRow.cost) State.pile[kv.Key] -= beltRow.LineCost(kv.Key, tiles);
                        Belt(pb.points.ToArray());
                        // Filling a gap removes it.
                        if (pb.points.Count == 2) State.beltGaps.RemoveAll(g => (g.from == pb.points[0] && g.to == pb.points[1]) || (g.from == pb.points[1] && g.to == pb.points[0]));
                    }
                    return r;
                }
                case PlaceWall w when w.kind.StartsWith("gate_") && GateAt((w.from + w.to) / 2f) is UiWall oldGate:
                {
                    // A gate stepped up in place: the next gate's price, once (8 Nov).
                    if (Strength(w.kind) <= Strength(oldGate.kind)) return UiResult.No("same_or_better");
                    var row = catalog.Row(w.kind);
                    if (row == null) return UiResult.No("unknown_kind");
                    var r = Pay(row.cost, 1, commit);
                    if (r.ok && commit) oldGate.kind = w.kind;
                    return r;
                }
                case PlaceWall w when w.kind != "gate":
                {
                    if (w.points.Count >= 2)
                    {
                        // A polyline: each leg planned in turn, all paid together.
                        var legs = new List<UiWallPiece>(); var sum = new Dictionary<string, int>(); string bad = null;
                        for (int l = 1; l < w.points.Count; l++)
                        {
                            var leg = Judge(new PlaceWall { from = w.points[l - 1], to = w.points[l], kind = w.kind }, false);
                            if (leg.plan != null) foreach (var pc in leg.plan) { var q = pc; q.leg = l - 1; legs.Add(q); }
                            if (leg.cost != null) foreach (var kv in leg.cost) sum[kv.Key] = (sum.TryGetValue(kv.Key, out var v0) ? v0 : 0) + kv.Value;
                            if (!leg.ok && bad == null && !(leg.reason ?? "").StartsWith("not_enough_")) bad = leg.reason;
                        }
                        if (bad == null) foreach (var kv in sum) if (State.Pile(kv.Key) < kv.Value) bad = "not_enough_" + kv.Key;
                        if (bad != null) return new UiResult { ok = false, reason = bad, plan = legs, cost = sum };
                        if (commit)
                        {
                            foreach (var kv in sum) State.pile[kv.Key] -= kv.Value;
                            foreach (var pc in legs) if (pc.status == "ok") Wall(pc.gate ? "gate" : w.kind, pc.from, pc.to, 100, 100);
                        }
                        return new UiResult { ok = true, plan = legs, cost = sum };
                    }
                    // Like the sim's plan: walk the line in 1 m steps; a building is skipped (a gap), a
                    // belt gets a gate, anything else blocks; cost only for the wall pieces.
                    var row = catalog.Row(w.kind);
                    if (row == null) return UiResult.No("unknown_kind");
                    if (Mathf.Abs(w.from.x - w.to.x) > 0.01f && Mathf.Abs(w.from.y - w.to.y) > 0.01f) return UiResult.No("bad_shape");
                    var plan = new List<UiWallPiece>();
                    float len = (w.to - w.from).magnitude; int steps = Mathf.Max(1, Mathf.RoundToInt(len));
                    int wallMetres = 0; string first = null;
                    for (int i = 0; i < steps; i++)
                    {
                        var a = Vector2.Lerp(w.from, w.to, i / (float)steps); var b2 = Vector2.Lerp(w.from, w.to, (i + 1) / (float)steps);
                        var mid = (a + b2) / 2f;
                        var piece = new UiWallPiece { from = a, to = b2, status = "ok" };
                        if (mid.magnitude > RevealRadius) { piece.status = "blocked"; piece.reason = "out_of_fog"; }
                        else if (InsideBuilding(mid, 0f, out var hb)) { piece.status = "skipped"; piece.buildingId = hb.id; }
                        else if (State.belts.Exists(bt => Picked.DistToSegment(mid, bt.from, bt.to) < 0.6f)) piece.gate = true;
                        else if (State.walls.Find(wl => Picked.DistToSegment(mid, wl.from, wl.to) < 0.3f) is UiWall under)
                        {
                            // A weaker wall turns into this one in place; as strong or stronger is skipped (8 Nov).
                            if (Strength(w.kind) > Strength(under.kind)) piece.status = "upgrade";
                            else { piece.status = "skipped"; piece.reason = "same_or_better"; }
                        }
                        if (piece.status == "blocked") first ??= piece.reason;
                        if ((piece.status == "ok" || piece.status == "upgrade") && !piece.gate) wallMetres++;
                        // merge with the previous piece when the same
                        if (plan.Count > 0 && plan[plan.Count - 1].status == piece.status && plan[plan.Count - 1].gate == piece.gate && piece.status != "blocked")
                        { var last = plan[plan.Count - 1]; last.to = b2; plan[plan.Count - 1] = last; }
                        else plan.Add(piece);
                    }
                    var costs = new Dictionary<string, int>();
                    foreach (var kv in row.cost) costs[kv.Key] = Mathf.CeilToInt(kv.Value * (float)wallMetres);
                    if (first != null) return new UiResult { ok = false, reason = first, plan = plan, cost = costs };
                    foreach (var kv in costs) if (State.Pile(kv.Key) < kv.Value) return new UiResult { ok = false, reason = "not_enough_" + kv.Key, plan = plan, cost = costs };
                    int upgraded = 0;
                    foreach (var pc in plan) if (pc.status == "upgrade") upgraded += Mathf.Max(1, Mathf.RoundToInt((pc.to - pc.from).magnitude));
                    if (commit)
                    {
                        foreach (var kv in costs) State.pile[kv.Key] -= kv.Value;
                        foreach (var pc in plan)
                        {
                            if (pc.status == "upgrade") CutWall(pc.from, pc.to);
                            if (pc.status == "ok" || pc.status == "upgrade") Wall(pc.gate ? "gate" : w.kind, pc.from, pc.to, 100, 100);
                        }
                    }
                    return new UiResult { ok = true, plan = plan, cost = costs, upgraded = upgraded };
                }
                case PlaceWall w:
                {
                    var row = catalog.Row(w.kind);
                    if (row == null) return UiResult.No("unknown_kind");
                    var r = Line(new List<Vector2> { w.from, w.to }, false);
                    if (!r.ok) return r;
                    r = Pay(row.cost, row.costIsPerMetre ? (w.to - w.from).magnitude : 1, commit);
                    if (r.ok && commit) Wall(w.kind, w.from, w.to, w.kind == "stone" ? 400 : 100, w.kind == "stone" ? 400 : 100);
                    return r;
                }
                case Remove rm: return RemoveThing(rm.id, commit);
                case CancelTakeDown ct:
                {
                    var down = State.buildings.Find(x => x.id == ct.id && x.takeDownProgress > 0f);
                    if (down == null) return UiResult.No("not_coming_down");
                    if (commit) down.takeDownProgress = 0f;
                    return new UiResult { ok = true };
                }
                case RemoveBeltRun rr: return RemoveThing(rr.id, commit);
                case SetTargetRule t:
                {
                    var b = State.buildings.Find(x => x.id == t.id);
                    if (b != null) { if (commit) b.targetRule = t.rule; return UiResult.Ok; }
                    for (int i = 0; i < State.unitCount; i++)
                        if (State.units[i].id == t.id) { if (commit) State.units[i].targetRule = t.rule; return UiResult.Ok; }
                    return UiResult.No("no_target");
                }
                case SetRally ra:
                {
                    var b = State.buildings.Find(x => x.id == ra.barracksId);
                    if (b == null) return UiResult.No("no_target");
                    if (commit) { b.hasRally = true; b.rally = ra.pos; }
                    return UiResult.Ok;
                }
                case SetUnloaderItem ul:
                {
                    var b = State.buildings.Find(x => x.id == ul.id && x.kind == "unloader");
                    if (b == null) return UiResult.No("no_target");
                    if (commit) { b.pickedItem = ul.item; b.stall = ul.item == null ? "nothing_picked" : null; b.light = ul.item == null ? UiLight.Red : UiLight.Green; b.lightReason = ul.item == null ? "NothingPicked" : null; }
                    return UiResult.Ok;
                }
                case RepairWall mend:
                {
                    var w = State.walls.Find(x => x.id == mend.id);
                    if (w == null) return UiResult.No("no_target");
                    if (w.hp >= w.maxHp) return UiResult.No("not_damaged");
                    int price = Mathf.CeilToInt((w.maxHp - w.hp) / w.hpPerItem), have = State.Pile(w.repairItem);
                    if (have < price) return new UiResult { ok = false, reason = "not_enough_item", missing = new Dictionary<string, int> { [w.repairItem] = price - have } };
                    if (commit) { State.pile[w.repairItem] -= price; w.hp = w.maxHp; }
                    return new UiResult { ok = true, cost = new Dictionary<string, int> { [w.repairItem] = price } };
                }
                case SetSpeed sp:
                    if (commit) State.clock.speed = Mathf.Clamp(sp.speed, 0, 3);
                    return UiResult.Ok;
                case HeroMove hm:
                    if (State.hero.dead) return UiResult.No("hero_dead");
                    if (commit) { heroTarget = Reachable(hm.pos); gatherNode = null; }
                    return UiResult.Ok;
                case HeroGather hg:
                {
                    if (State.hero.dead) return UiResult.No("hero_dead");
                    var n = State.nodes.Find(x => x.id == hg.nodeId);
                    if (n == null) return UiResult.No("not_a_node");
                    var item = n.kind == "woods" ? "wood" : n.kind == "quarry" ? "stone" : n.kind == "iron" ? "iron_ore" : n.kind;
                    var h = State.hero;
                    if (h.stackCount >= h.stackMax) return UiResult.No("stack_full");
                    if (h.stackCount > 0 && h.stackItem != item) return UiResult.No("wrong_item");
                    if (commit) { gatherNode = n; heroTarget = n.pos; }
                    return UiResult.Ok;
                }
                case HeroLoad hl:
                {
                    var h = State.hero;
                    if (h.dead) return UiResult.No("hero_dead");
                    var b = State.buildings.Find(x => x.id == hl.storehouseId);
                    if (b == null || b.kind != "storehouse") return UiResult.No("not_a_storehouse");
                    if (h.stackCount >= h.stackMax) return UiResult.No("stack_full");
                    if (h.stackCount > 0 && h.stackItem != hl.item) return UiResult.No("wrong_item");
                    int take = Mathf.Min(h.stackMax - h.stackCount, State.Pile(hl.item));
                    if (take <= 0) return UiResult.No("not_enough_" + hl.item);
                    if (commit) { State.pile[hl.item] -= take; h.stackItem = hl.item; h.stackCount += take; h.pos = b.pos + new Vector2(2, -2); heroTarget = h.pos; }
                    return UiResult.Ok;
                }
                case HeroUnload hu:
                {
                    var h = State.hero;
                    if (h.dead) return UiResult.No("hero_dead");
                    if (h.stackCount <= 0) return UiResult.No("stack_empty");
                    if (hu.targetId == State.hearthfire.id)
                    {
                        // The Hearthfire is the base storehouse: anything goes into the pile.
                        if (commit) { State.pile[h.stackItem] = State.Pile(h.stackItem) + h.stackCount; h.stackCount = 0; h.stackItem = null; }
                        return UiResult.Ok;
                    }
                    var wall = State.walls.Find(x => x.id == hu.targetId);
                    if (wall != null)
                    {
                        if (h.stackItem != wall.repairItem) return UiResult.No("wrong_item");
                        if (commit)
                        {
                            int need = Mathf.CeilToInt((wall.maxHp - wall.hp) / wall.hpPerItem);
                            int used = Mathf.Min(need, h.stackCount);
                            wall.hp = Mathf.Min(wall.maxHp, wall.hp + used * wall.hpPerItem);
                            h.stackCount -= used; if (h.stackCount == 0) h.stackItem = null;
                        }
                        return UiResult.Ok;
                    }
                    var b = State.buildings.Find(x => x.id == hu.targetId);
                    if (b == null) return UiResult.No("no_target");
                    if (b.kind == "storehouse") { if (commit) { State.pile[h.stackItem] = State.Pile(h.stackItem) + h.stackCount; h.stackCount = 0; h.stackItem = null; } return UiResult.Ok; }
                    if (!b.hasHopper) return UiResult.No("wrong_item");
                    if (b.hopper.count > 0 && b.hopper.item != null && b.hopper.item != h.stackItem) return UiResult.No("wrong_item");
                    if (commit)
                    {
                        int put = Mathf.Min(h.stackCount, b.hopper.max - b.hopper.count);
                        b.hopper.item = h.stackItem; b.hopper.count += put; h.stackCount -= put;
                        if (h.stackCount == 0) h.stackItem = null;
                        h.pos = b.pos + new Vector2(1.8f, -1.8f); heroTarget = h.pos;
                    }
                    return UiResult.Ok;
                }
                case DebugSpawnEnemy de:
                    if (commit)
                        for (int i = 0; i < State.rifts.Count; i++)
                            if (de.riftIndex < 0 || de.riftIndex == i)
                                for (int n = 0; n < de.count; n++) AddEnemy(de.kind, State.rifts[i].pos + new Vector2(Random.Range(-2f, 2f), Random.Range(-2f, 2f)), 30, 30);
                    return UiResult.Ok;
                case DebugSpawnUnit du:
                    if (commit && State.unitCount < State.units.Length) AddUnit(du.kind, du.pos + new Vector2(1, 1), 30, 30);
                    return UiResult.Ok;
                case DebugGive dg:
                    if (commit) State.pile[dg.item] = State.Pile(dg.item) + dg.count;
                    return UiResult.Ok;
                case DebugSetPhase dp:
                    if (commit) SetPhase(dp.phase == "Night" ? UiPhase.Night : dp.phase == "Dusk" ? UiPhase.Dusk : UiPhase.Day, dp.phase == "Dusk" ? DuskSeconds : DaySeconds);
                    return UiResult.Ok;
                case DebugSetSeason ds:
                    if (commit) State.clock.seasonName = (ds.season ?? "summer").ToLowerInvariant();
                    return UiResult.Ok;
                case DebugSkipNight _:
                    if (commit) { State.enemyCount = 0; State.clock.day++; SetPhase(UiPhase.Day, DaySeconds); }
                    return UiResult.Ok;
                case DebugKillAllEnemies _:
                    if (commit) State.enemyCount = 0;
                    return UiResult.Ok;
                case DebugFillHoppers _:
                    if (commit) foreach (var b in State.buildings) if (b.hasHopper) { b.hopper.count = b.hopper.max; if (b.hopper.item == null) b.hopper.item = "arrow"; }
                    return UiResult.Ok;
                case DebugSetSpawnRate dr:
                    if (commit) State.spawnRates[dr.kind] = dr.perMinute;
                    return UiResult.Ok;
                case PlaceBeltPiece bp:
                {
                    // As a 1 m belt, with the tiles a real Check gives: the start tile and the new open end.
                    var d = PlacementTool.SideVec(bp.toSide) * PlacementTool.Tile;
                    var pb2 = new PlaceBelt(); pb2.points.Add(bp.pos); pb2.points.Add(bp.pos + d);
                    var r2 = Judge(pb2, commit);
                    r2.tiles = new List<UiTile>
                    {
                        new UiTile { pos = bp.pos, fromSide = (bp.toSide + 2) % 4, toSide = bp.toSide, isNew = !State.belts.Exists(x => (x.to - bp.pos).sqrMagnitude < 0.01f) },
                        new UiTile { pos = bp.pos + d, fromSide = (bp.toSide + 2) % 4, toSide = bp.toSide, openEnd = true, isNew = true },
                    };
                    return r2;
                }
                case UpgradeBuilding ug:
                {
                    var u = State.buildings.Find(x => x.id == ug.id);
                    if (u == null) return UiResult.No("no_target");
                    if (u.stone) return UiResult.No("already_stone");
                    if (State.Pile("stone") < 12) return UiResult.No("no_stone");
                    if (commit) { State.pile["stone"] -= 12; u.stone = true; u.maxHp *= 2; u.hp *= 2; }
                    return new UiResult { ok = true, cost = new Dictionary<string, int> { ["stone"] = 12 } };
                }
                case MoveBuilding mv:
                {
                    var mb = State.buildings.Find(x => x.id == mv.id);
                    if (mb == null) return UiResult.No("no_target");
                    if (commit) { mb.pos = mv.pos; mb.rotation = mv.rotation; }
                    return UiResult.Ok;
                }
                case MoveGroup mg:
                {
                    // Like the sim: turned inside the box (tile (x, y) of a box w wide to (y, w - 1 - x)), then shifted.
                    if (mg.buildingIds.Count == 0) return UiResult.No("no_target");
                    float t = PlacementTool.Tile;
                    Vector2 Moved(Vector2 p, float n)
                    {
                        // p is a centre; n its side in tiles. Work on its lower left tile inside the box.
                        float lx = p.x / t - n / 2f - mg.boxX, ly = p.y / t - n / 2f - mg.boxY;
                        int w = mg.boxW, h = mg.boxH;
                        for (int k = 0; k < mg.turns; k++) { float nx = ly, ny = w - n - lx; lx = nx; ly = ny; int sw = w; w = h; h = sw; }
                        return new Vector2((mg.boxX + mg.dx + lx + n / 2f) * t, (mg.boxY + mg.dy + ly + n / 2f) * t);
                    }
                    if (commit)
                    {
                        foreach (var id in mg.buildingIds)
                        {
                            var b = State.buildings.Find(x => x.id == id);
                            if (b == null) continue;
                            var row = catalog.Row(b.kind);
                            b.pos = Moved(b.pos, row != null ? row.tiles : 1);
                            b.rotation = (b.rotation + 90 * mg.turns) % 360;
                        }
                        foreach (var id in mg.beltIds)
                        {
                            var bl = State.belts.Find(x => x.id == id);
                            if (bl == null) continue;
                            var mid = Moved((bl.from + bl.to) / 2f, 1);
                            var d = bl.to - bl.from;
                            for (int k = 0; k < mg.turns; k++) d = new Vector2(d.y, -d.x);   // a quarter clockwise
                            bl.from = mid - d / 2f; bl.to = mid + d / 2f;
                        }
                    }
                    return UiResult.Ok;
                }
                case NightTrials nt:
                    if (commit) State.nightTrialsOn = nt.on;
                    return UiResult.Ok;
                case RetryNight _:
                    // Like the sim should: back to this night's dusk, the next try; the shots set the result by hand.
                    if (commit) { State.attempt++; State.nightResult = null; State.result = UiRunResult.Playing; }
                    return UiResult.Ok;
                case DebugSetNextNight nn:
                {
                    // Like the sim should: the whole night's count of that kind, spread over its groups by their share.
                    if (State.clock.phase == UiPhase.Night) return UiResult.No("night_started");
                    var mine = State.nextNight.FindAll(g => g.enemy == nn.enemy);
                    if (mine.Count == 0) return UiResult.No("unknown_kind");
                    if (!commit) return UiResult.Ok;
                    int left = Mathf.Max(0, nn.count);
                    for (int i = 0; i < mine.Count; i++)
                    {
                        var g = mine[i];
                        int swarms = Mathf.Max(1, g.swarms), share = i == mine.Count - 1 ? left : left / (mine.Count - i);
                        g.count = Mathf.CeilToInt(share / (float)swarms);
                        left -= Mathf.Min(left, g.count * swarms);
                    }
                    return UiResult.Ok;
                }
                case DebugWaveMultiplier wm:
                    if (commit) State.waveMultiplier = Mathf.Max(0f, wm.multiplier);
                    return UiResult.Ok;
                case DebugFireImmortal _:
                case DebugRevealAll _:
                case DebugHeroGodMode _:
                    return UiResult.Ok;
                case DebugEndlessPile ep:
                    if (commit) State.endlessPile = ep.on;
                    return UiResult.Ok;
                case MakeGate mg:
                {
                    // As sim c1a1efcd: the picked piece and the next ones along the same straight wall of the same kind, then back the
                    // other way, 3 in all; a corner, an end or a ruin makes it too short. Its price once.
                    var w = State.walls.Find(x => x.id == mg.wallId);
                    if (w == null) return UiResult.No("no_target");
                    var wr = catalog.Row(w.kind);
                    if (wr != null && wr.mode == PlaceMode.Gate) return UiResult.No("already_a_gate");
                    var gateRow = catalog.rows.Find(r => r.mode == PlaceMode.Gate);
                    if (gateRow == null) return UiResult.No("no_gate_for_this_wall");
                    var run = new List<UiWall> { w };
                    var dir = (w.to - w.from).normalized;
                    UiWall Next(UiWall a, bool forward) => State.walls.Find(x => x != a && !run.Contains(x) && x.kind == w.kind
                        && Vector2.Dot((x.to - x.from).normalized, dir) > 0.99f && ((forward ? (x.from - a.to) : (x.to - a.from)).sqrMagnitude < 0.01f));
                    for (var n = Next(run[run.Count - 1], true); n != null && run.Count < 3; n = Next(n, true)) run.Add(n);
                    for (var n = Next(run[0], false); n != null && run.Count < 3; n = Next(n, false)) run.Insert(0, n);
                    if (run.Count < 3) return UiResult.No("too_short");
                    var r0 = Pay(gateRow.cost, 1f, commit);
                    if (!r0.ok) return r0;
                    r0.plan = run.ConvertAll(x => new UiWallPiece { from = x.from, to = x.to, gate = true, buildingId = x.id });
                    if (commit) foreach (var x in run) x.kind = gateRow.kind;
                    return r0;
                }
                case GateToWall gw:
                {
                    var w = State.walls.Find(x => x.id == gw.gateId);
                    if (w == null) return UiResult.No("no_target");
                    var gr = catalog.Row(w.kind);
                    if (gr == null || gr.mode != PlaceMode.Gate) return UiResult.No("not_a_gate");
                    if (commit) w.kind = "palisade";
                    return new UiResult { ok = true, plan = new List<UiWallPiece> { new UiWallPiece { from = w.from, to = w.to } } };
                }
                case PlaceTrap pt:
                {
                    // A row of stakes (sim rules): one price a tile, three uses a tile.
                    var row = catalog.Row(pt.kind);
                    if (row == null) return UiResult.No("unknown_kind");
                    int n = Mathf.Max(1, Mathf.RoundToInt((pt.to - pt.from).magnitude / PlacementTool.Tile) + 1);
                    var r = Pay(row.cost, n, commit);
                    if (r.ok && commit) State.traps.Add(new UiTrap { id = nextId++, kind = pt.kind, from = pt.from, to = pt.to, facing = pt.facing, charges = 3 * n, maxCharges = 3 * n });
                    return r;
                }
                case RepairBuilding rpb:
                {
                    var b = State.buildings.Find(x => x.id == rpb.id);
                    if (b == null) return UiResult.No("no_target");
                    if (b.wrecked) return UiResult.No("not_hurt");
                    if (b.hp >= b.maxHp) return UiResult.No("not_hurt");
                    var row = catalog.Row(b.kind);
                    float part = b.maxHp > 0 ? 0.5f * (1f - b.hp / b.maxHp) : 0f;   // half the price of what is missing
                    var r = Pay(row != null ? row.cost : new Dictionary<string, int>(), part, commit);
                    if (r.ok && commit) b.hp = b.maxHp;
                    return r;
                }
                case Rebuild rb:
                {
                    var b = State.buildings.Find(x => x.id == rb.id);
                    if (b == null) return UiResult.No("no_target");
                    if (!b.wrecked) return UiResult.No("not_a_ruin");
                    var r = Pay(catalog.Row(b.kind).cost, 0.5f, commit);   // a ruin rebuilds at half the cost
                    if (r.ok && commit) { b.wrecked = false; b.hp = b.maxHp; }
                    return r;
                }
                case RebuildAll ra:
                {
                    // Each ruin in turn, as the sim does: one answer per id, ok when at least one went up.
                    var res = new UiResult { perId = new List<UiIdAnswer>() };
                    foreach (var id in ra.ids)
                    {
                        var one = Judge(new Rebuild { id = id }, commit);
                        res.perId.Add(new UiIdAnswer { id = id, reason = one.ok ? null : one.reason });
                        if (one.ok) res.ok = true; else res.reason ??= one.reason;
                    }
                    if (res.ok) res.reason = null;
                    return res;
                }
                case GrowHearthfire _:
                {
                    var hf = State.hearthfire;
                    if (hf.growWood <= 0) return UiResult.No("not_removable");
                    if (State.Pile("wood") < hf.growWood) return UiResult.No("not_enough_wood");
                    if (commit) { State.pile["wood"] -= hf.growWood; hf.level++; FireNumbers(); }
                    return UiResult.Ok;
                }
                case HeroToggleWeapon _:
                    if (commit) State.hero.weapon = State.hero.weapon == UiWeapon.Bow ? UiWeapon.Sword : UiWeapon.Bow;
                    return UiResult.Ok;
                case HeroCallUnits _:
                    if (commit) State.hero.leadingUnits = true;
                    return UiResult.Ok;
                case HeroReleaseUnits _:
                    if (commit) State.hero.leadingUnits = false;
                    return UiResult.Ok;
                case Research rs:
                {
                    var t = catalog.techs.Find(x => x.id == rs.id);
                    if (t == null) return UiResult.No("unknown_kind");
                    var look = TechPlan.Look(t, catalog.techs, State.researched, State.embers);
                    if (look == TechLook.Bought) return UiResult.No("already");
                    if (look == TechLook.Locked) return UiResult.No("locked");
                    if (look == TechLook.NoEmber) return UiResult.No("no_ember");
                    if (commit) { State.researched.Add(t.id); State.embers--; }
                    return UiResult.Ok;
                }
                case CallUnits cu:
                    if (cu.ids.Count == 0) return UiResult.No("no_units");
                    if (commit) State.hero.leadingUnits = true;
                    return UiResult.Ok;
                case MoveUnits mu:
                    if (mu.ids.Count == 0) return UiResult.No("no_units");
                    if (commit) WalkUnits(mu.ids, mu.pos);
                    return UiResult.Ok;
                case RecallHero _:
                    if (State.hero.dead) return UiResult.No("hero_dead");
                    if (commit) State.hero.recallIn = 3f;
                    return UiResult.Ok;
                case DismissUnit dsm:
                    if (dsm.ids.Count == 0) return UiResult.No("no_units");
                    if (commit)
                        for (int i = State.unitCount - 1; i >= 0; i--)
                            if (dsm.ids.Contains(State.units[i].id)) State.units[i] = State.units[--State.unitCount];
                    return UiResult.Ok;
                case AttackMove amv:
                    if (amv.ids.Count == 0) return UiResult.No("no_units");
                    if (commit) WalkUnits(amv.ids, amv.pos);
                    return UiResult.Ok;
                case AttackTarget atk:
                {
                    if (atk.ids.Count == 0) return UiResult.No("no_units");
                    int e = -1;
                    for (int i = 0; i < State.enemyCount; i++) if (State.enemies[i].id == atk.enemyId) e = i;
                    if (e < 0) return UiResult.No("no_target");
                    if (commit) { WalkUnits(atk.ids, State.enemies[e].pos + new Vector2(1.2f, 0)); State.enemies[e].hp = Mathf.Max(1f, State.enemies[e].hp - State.enemies[e].maxHp * 0.4f); }
                    return UiResult.Ok;
                }
                case SetFocus sf:
                    if (sf.ids.Count == 0) return UiResult.No("no_units");
                    if (commit)
                        foreach (var id in sf.ids)
                        {
                            if (id == State.hero.id) State.hero.focus = sf.rule;
                            for (int i = 0; i < State.unitCount; i++) if (State.units[i].id == id) State.units[i].focus = sf.rule;
                            var tb = State.buildings.Find(x => x.id == id);
                            if (tb != null) tb.focus = sf.rule;
                        }
                    return UiResult.Ok;
            }
            return UiResult.No("unknown_kind");
        }

        // Units stand in rows of four at the spot; the hero's id walks the hero there.
        void WalkUnits(List<int> ids, Vector2 pos)
        {
            for (int i = 0, n = 0; i < State.unitCount; i++)
                if (ids.Contains(State.units[i].id)) { State.units[i].pos = pos + new Vector2((n % 4) * 0.9f, (n / 4) * 0.9f); n++; }
            if (ids.Contains(HeroId) && !State.hero.dead) { heroTarget = Reachable(pos + new Vector2(-1f, 0)); gatherNode = null; }
        }

        UiWall GateAt(Vector2 mid) => State.walls.Find(wl => wl.kind.StartsWith("gate") && ((wl.from + wl.to) / 2f - mid).magnitude < 0.3f);

        static int Strength(string kind) => kind == "stone" || kind == "gate_stone" ? 1 : 0;

        // Takes the stretch a to b out of the walls it lies on, keeping what is left either side.
        void CutWall(Vector2 a, Vector2 b)
        {
            var mid = (a + b) / 2f;
            var wl = State.walls.Find(x => Picked.DistToSegment(mid, x.from, x.to) < 0.3f);
            if (wl == null) return;
            State.walls.Remove(wl);
            var dir = (wl.to - wl.from).normalized;
            float ta = Vector2.Dot(a - wl.from, dir), tb = Vector2.Dot(b - wl.from, dir), len = (wl.to - wl.from).magnitude;
            float lo = Mathf.Min(ta, tb), hi = Mathf.Max(ta, tb);
            if (lo > 0.01f) Wall(wl.kind, wl.from, wl.from + dir * lo, wl.hp, wl.maxHp);
            if (hi < len - 0.01f) Wall(wl.kind, wl.from + dir * hi, wl.to, wl.hp, wl.maxHp);
        }

        UiResult RemoveThing(int id, bool commit)
        {
            var refund = new Dictionary<string, int>();
            var node = State.nodes.Find(x => x.id == id);
            if (node != null)
            {
                if (node.kind != "woods") return UiResult.No("not_removable");
                if (commit) State.nodes.Remove(node);
                return new UiResult { ok = true, refund = refund };
            }
            void Add(Dictionary<string, int> cost, float times) { foreach (var kv in cost) refund[kv.Key] = Mathf.FloorToInt(kv.Value * times); }
            int bi = State.buildings.FindIndex(x => x.id == id);
            if (bi >= 0)
            {
                var row = catalog.Row(State.buildings[bi].kind);
                if (row != null) Add(row.cost, State.buildings[bi].wrecked ? 0.5f : 1);   // clearing a ruin gives half back
                if (commit) State.buildings.RemoveAt(bi);
            }
            else
            {
                int li = State.belts.FindIndex(x => x.id == id);
                int wi = State.walls.FindIndex(x => x.id == id);
                if (li >= 0) { Add(catalog.Row("belt").cost, (State.belts[li].to - State.belts[li].from).magnitude); if (commit) State.belts.RemoveAt(li); }
                else if (wi >= 0)
                {
                    var w = State.walls[wi]; var row = catalog.Row(w.kind);
                    if (row != null) Add(row.cost, row.costIsPerMetre ? (w.to - w.from).magnitude : 1);
                    if (commit) State.walls.RemoveAt(wi);
                }
                else return UiResult.No("not_removable");
            }
            if (commit) foreach (var kv in refund) State.pile[kv.Key] = State.Pile(kv.Key) + kv.Value;
            return new UiResult { ok = true, refund = refund };
        }

        // ----- a toy world so the screen moves -----

        public void Tick(float dt)
        {
            Answer();
            var s = State;
            if (Frozen || s.result != UiRunResult.Playing) return;
            dt *= s.clock.speed;
            if (dt <= 0) return;
            var c = s.clock;
            c.secondsLeftInPhase -= dt;
            if (c.secondsLeftInPhase <= 0)
            {
                if (c.phase == UiPhase.Day) SetPhase(UiPhase.Dusk, DuskSeconds);
                else if (c.phase == UiPhase.Dusk) SetPhase(UiPhase.Night, NightSeconds);
                else
                {
                    c.day++;
                    if (c.day > 6) { s.result = UiRunResult.Won; return; }
                    c.seasonName = FakeSeasons[Mathf.Clamp((c.day - 1) / 3, 0, 3)];   // four seasons of three nights (8 Nov)
                    SetPhase(UiPhase.Day, DaySeconds);
                }
            }

            var hero = s.hero;
            hero.pos = Vector2.MoveTowards(hero.pos, heroTarget, 6f * dt);
            hero.hasMoveTo = (hero.pos - heroTarget).sqrMagnitude > 0.01f; hero.moveTo = heroTarget;
            if (gatherNode != null && (hero.pos - gatherNode.pos).magnitude <= gatherNode.radius + 0.5f)
            {
                gatherTimer -= dt;
                if (gatherTimer <= 0)
                {
                    gatherTimer = 1f;
                    var item = gatherNode.kind == "woods" ? "wood" : gatherNode.kind == "quarry" ? "stone" : gatherNode.kind == "iron" ? "iron_ore" : gatherNode.kind;
                    if (hero.stackCount < hero.stackMax) { hero.stackItem = item; hero.stackCount++; } else gatherNode = null;
                }
            }

            refillTimer -= dt;
            if (refillTimer <= 0)
            {
                refillTimer = 2f;
                foreach (var b in s.buildings)
                    if (b.hasHopper && b.kind != "catapult" && b.hopper.count < b.hopper.max) { b.hopper.count++; s.stats["itemsProduced"]++; }
            }

            if (c.phase != UiPhase.Night) return;
            spawnTimer -= dt;
            if (spawnTimer <= 0)
            {
                spawnTimer = 1.5f;
                var rift = s.rifts[0];
                AddEnemy(Random.value < 0.8f ? "runner" : "bone_archer", rift.pos + new Vector2(Random.Range(-3f, 3f), 0), 30, 30);
            }
            for (int i = 0; i < s.enemyCount; i++)
            {
                var e = s.enemies[i];
                e.pos = Vector2.MoveTowards(e.pos, s.hearthfire.pos, 2.5f * dt);
                s.enemies[i] = e;
            }
            shootTimer -= dt;
            if (shootTimer <= 0)
            {
                shootTimer = 0.7f;
                foreach (var b in s.buildings)
                {
                    var row = catalog.Row(b.kind);
                    if (row == null || !row.isTower || b.hopper.count <= 0) continue;
                    for (int i = 0; i < s.enemyCount; i++)
                        if ((s.enemies[i].pos - b.pos).magnitude < 10f) { s.enemies[i].hp -= 8; b.hopper.count--; break; }
                }
            }
            for (int i = s.enemyCount - 1; i >= 0; i--)
            {
                var e = s.enemies[i];
                bool atFire = e.pos.magnitude < 2.5f;
                if (atFire) { s.hearthfire.hp -= 10; }
                if (e.hp <= 0 || atFire)
                {
                    if (e.hp <= 0) s.stats["enemiesKilled"]++;
                    s.enemies[i] = s.enemies[--s.enemyCount];
                }
            }
            if (s.hearthfire.hp <= 0) { s.hearthfire.lit = false; s.result = UiRunResult.Lost; }
        }
    }
}
