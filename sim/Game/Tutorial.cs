using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>A named spot of tutorial.json in world units: a point with a radius, or a line (From to To) with a radius.</summary>
    public sealed class TutorialPlace
    {
        public Vec2 Pos, From, To;
        public float Radius;
        public bool IsLine;
        public bool Holds(Vec2 p) => (IsLine ? World.DistPointSegment(p, From, To) : Vec2.Dist(p, Pos)) <= Radius;
    }

    /// <summary>The pointer of one step, for the screen.</summary>
    public sealed class TutorialHelper
    {
        public string Kind, Text, TouchText, Place, Building, GhostAt, GhostLine, From, To;
        /// <summary>12 Nov: a belt step's suggested line, tile centres from giver to taker, for the world to draw as a hint; never enforced. Null none.</summary>
        public List<Vec2> Path;
        /// <summary>16 Nov, the hero tutorial: the key a "keycap" helper shows ("Tab", "Shift+H", "C", "V") and the control an "arrowToUi" points at ("focus"); null none.</summary>
        [SaveAdded(6)] public string Key, Ui;
        /// <summary>16 Nov: an "arrowToUnit" helper's unit kind (the mage); an "arrowToBuilding" uses Building (a building or wall kind: the gate).</summary>
        [SaveAdded(8)] public string Unit;
    }

    public sealed class TutorialStep
    {
        public string Id, Icon, Text, TouchText;
        public float Seconds;
        /// <summary>The kinds the build bar shows on this step.</summary>
        public string[] Bar = new string[0];
        // What passes it.
        public string Trigger, Item, Kind, Place, Button;
        public int Count;
        // What follows: next, night, dawn or openRealGame.
        public string Do, ThenEnemy, ThenFrom, ThenText;
        public int ThenCount, ThenGroups = 1, WallBreakPercent, WallBreakGroup;
        public float SecondsApart;
        public TutorialHelper Helper;
        /// <summary>
        /// 12 Nov, the guided start: the only controls this step shows and accepts (ui's tokens: bar:kind, place:kind, belt, select:id,
        /// card:pause|reinforce|target, core:grow, hero:gather|unload|load|move, none). Null: the step gates nothing (the old First Night).
        /// </summary>
        public string[] Allow;
        /// <summary>A watch step: the building kind whose standing one the world lights (TutorialView.LookAt).</summary>
        public string Look;
        /// <summary>pass.stall for buildingStalled: output_full, no_input, node_empty and the other StallReason words.</summary>
        public string Stall;
        /// <summary>pass.light for selected: green, amber or red; null any.</summary>
        public string Light;
        /// <summary>16 Nov, the hero tutorial: pass.weapon for heroWeapon (bow or sword) and pass.focus for focusSet (Sim.FocusWords: nearest, boss, flyers, ranged, lowest_hp); null any.</summary>
        [SaveAdded(6)] public string Weapon, Focus;
        /// <summary>19 Nov night (the guided opening): a "pileReached" step's items, {"items": {"wood": 160, "plank": 20}}, each at least that many in the pile.</summary>
        [SaveAdded(25)] public List<(string item, int count)> Need;
        /// <summary>19 Nov night (content: the repair lesson): the line shown instead of Text when the step passes on its first look (the night did no damage). Null: Text.</summary>
        [SaveAdded(25)] public string SkippedText;
        /// <summary>19 Nov night (the opening): a building kind whose good spots the step proposes (TutorialView.Spots, up to 3), null none.</summary>
        [SaveAdded(26)] public string Spots;
        /// <summary>1 Dec (his words: "the first lumberjack should be more to the right, not so close from the main ... closer to the cluster of
        /// trees so that the belt we build is long and nice"): a place the step's gold spots are picked nearest to instead of the fire; null the fire.</summary>
        public string SpotsNear;
        /// <summary>19 Nov night (ui: a gold ghost draws the belt being laid): a demonstration the step shows, "belt" (later "place", "wall"); null none.</summary>
        [SaveAdded(26)] public string Demo;
        /// <summary>19 Nov night: where a belt demo goes: a building kind (its first standing one) or a building id; null the base.</summary>
        [SaveAdded(26)] public string DemoTo;
        /// <summary>12 Nov, the quest log: the mission's title (steps next to each other with the same title are one mission); null: a mission of its own.</summary>
        public string Mission;
        /// <summary>This step counts toward its mission's count ("Build 3 towers": towerA, towerB, towerC).</summary>
        public bool MissionCounts;
        /// <summary>
        /// 12 Nov, the guided start: pass.built names a step; the pass then only counts buildings the player placed while that step was on
        /// ("the second camp's wood": itemsOut of a lumber_camp built on camp2). Null: any building of the kind.
        /// </summary>
        public string Built;
        /// <summary>Seconds the step stays on screen, ticked, after it passes and before the next shows (doneSeconds); -1: the game's.</summary>
        public float DoneSeconds = -1;
    }

    /// <summary>
    /// 12 Nov, the quest log ("Build 3 towers 1/3"): a run of steps under one title. Its count is the steps of the run already passed, or, with a
    /// "count" condition (same fields as a step's pass: towerHolding, buildingPlaced, towerFed, coreLevel, wallEdges), that number now, out of total.
    /// </summary>
    public sealed class TutorialMission
    {
        public string Id, Title;
        public int Total;
        /// <summary>The counted condition, or null to count the passed steps.</summary>
        public TutorialStep Count;
    }

    /// <summary>content/tutorial.json, lengths turned into world units.</summary>
    public sealed class TutorialPlan
    {
        public string Name;
        /// <summary>The game's id in tutorial.json's "games" (guided-wood).</summary>
        public string Id;
        /// <summary>The map this game is played on ("first"), for the screen to load.</summary>
        public string Map;
        /// <summary>Tokens every step of this game accepts besides its own (hero:move).</summary>
        public string[] AlwaysAllow = new string[0];
        public int Ring;
        public float SightRadius, NightMaxSeconds, DawnSeconds, HeroRespawnSeconds, StallSeconds;
        /// <summary>
        /// 12 Nov: a guided game's night ends this many seconds after its last enemy is dead and none is still to come (clock.dawnWhenClearSeconds;
        /// 3 by default in a game whose steps have allow lists, 0 off, as in First Night, whose own steps call the dawn).
        /// </summary>
        public float DawnWhenClearSeconds = -1;
        /// <summary>12 Nov: seconds a passed step stays ticked on screen before the next (clock.doneSeconds; 3 in a guided game, 1 in First Night).</summary>
        public float DoneSeconds = -1;
        /// <summary>1 Dec (his words: "always have a button next ... sometimes I pass the thing but the game don't notice"): the label of a button every
        /// step without one of its own shows; it skips the step. "skipButton" in the game's file, null none.</summary>
        public string SkipButton;
        /// <summary>1 Dec (his words: "let the nights go ... don't check if they are ready. Let the tutorial go"): an opening holds day 1 until its
        /// steps are done ("holdsDay", true by default); false, the day runs its clock under the steps.</summary>
        public bool HoldsDay = true;
        /// <summary>1 Dec (his words: "once the night land, say it's too late to build, you have to defend with the hero and show him the walls"):
        /// the id of the step an opening jumps to when its first night falls ("nightStep"); the steps before it are left. Null none.</summary>
        public string NightStep;
        public bool CoreCanDie = true;
        public Dictionary<string, int> StartPile = new Dictionary<string, int>();
        /// <summary>
        /// 12 Nov: "pileFloor", item to count: while the game runs, the pile never stays below these (topped up each tick), so a step's own
        /// action is always paid for whatever layout the player chose. Empty: no floor.
        /// </summary>
        public Dictionary<string, int> PileFloor = new Dictionary<string, int>();
        public Prebuilt Prebuilt = new Prebuilt();
        /// <summary>12 Nov: the file names its own pieces and pile; without them the map's own stand (a guided game's base drawn on its map).</summary>
        public bool HasPrebuilt, HasStartPile;
        public readonly Dictionary<string, TutorialPlace> Places = new Dictionary<string, TutorialPlace>();
        public readonly List<TutorialStep> Steps = new List<TutorialStep>();
        public readonly Dictionary<string, TutorialMission> Missions = new Dictionary<string, TutorialMission>();
        /// <summary>Per step: its mission's number in the game (runs of one mission, or a lone step, counted from 0).</summary>
        public int[] MissionOf = new int[0];

        static Vec2 P(JToken t) => new Vec2((float)t[0] * GameContent.TileSize, (float)t[1] * GameContent.TileSize);

        public static TutorialPlan Read(JObject j)
        {
            var t = new TutorialPlan { Name = J.S(j, "name"), Id = J.S(j, "id"), Map = J.S(j, "map"), Ring = J.I(j, "ring", 0), SightRadius = J.F(j, "sightTiles", 10) * GameContent.TileSize };
            t.AlwaysAllow = Strings(j["alwaysAllow"]) ?? t.AlwaysAllow;
            t.DoneSeconds = J.F(j, "stepShowSeconds", -1);                                      // content's name for it; clock.doneSeconds also works
            t.SkipButton = J.S(j, "skipButton");
            t.HoldsDay = J.B(j, "holdsDay", true);
            t.NightStep = J.S(j, "nightStep");
            if (j["startPile"] is JObject pile) { t.StartPile = J.ItemMap(pile); t.HasStartPile = true; }
            if (j["pileFloor"] is JObject floor) t.PileFloor = J.ItemMap(floor);
            if (j["clock"] is JObject clock) { t.NightMaxSeconds = J.F(clock, "nightMaxSeconds", 45); t.DawnSeconds = J.F(clock, "dawnSeconds", 3); t.DawnWhenClearSeconds = J.F(clock, "dawnWhenClearSeconds", -1); if (clock["doneSeconds"] != null) t.DoneSeconds = J.F(clock, "doneSeconds", -1); }
            if (j["rules"] is JObject rules)
            {
                t.CoreCanDie = J.B(rules, "coreCanDie", true);
                t.HeroRespawnSeconds = J.F(rules, "heroRespawnSeconds", 3);
                t.StallSeconds = J.F(rules, "stallSeconds", 20);
            }
            // The map's own reader (1 Dec): a guided game's start set holds all a map's can (walls, levels, focus, cleared trees).
            if (j["prebuilt"] is JObject pb) { t.HasPrebuilt = true; t.Prebuilt = MapData.ReadPrebuilt(pb, GameContent.TileSize); }
            if (j["places"] is JObject places)
                foreach (var kv in places.Properties())
                {
                    var o = (JObject)kv.Value;
                    var place = new TutorialPlace { Radius = J.F(o, "radius", 1) * GameContent.TileSize };
                    if (o["from"] != null) { place.IsLine = true; place.From = P(o["from"]); place.To = P(o["to"]); place.Pos = (place.From + place.To) * 0.5f; }
                    else place.Pos = P(o["pos"]);
                    t.Places[kv.Name] = place;
                }
            if (j["steps"] is JArray steps)
                foreach (JObject s in steps)
                {
                    var step = new TutorialStep { Id = J.S(s, "id"), Icon = J.S(s, "icon"), Text = J.S(s, "text"), TouchText = J.S(s, "touchText"), Seconds = J.F(s, "seconds", 0) };
                    if (s["bar"] is JArray bar) { step.Bar = new string[bar.Count]; for (int i = 0; i < bar.Count; i++) step.Bar[i] = (string)bar[i]; }
                    step.Allow = Strings(s["allow"]);
                    step.Mission = J.S(s, "mission");
                    step.MissionCounts = J.B(s, "missionCounts", false);
                    step.Look = J.S(s, "look");
                    step.DoneSeconds = J.F(s, "doneSeconds", -1);
                    step.SkippedText = J.S(s, "skippedText");
                    step.Spots = J.S(s, "spots");
                    step.SpotsNear = J.S(s, "spotsNear");
                    step.Demo = J.S(s, "demo");
                    step.DemoTo = s["demoTo"]?.ToString() ?? s["demo to"]?.ToString();
                    if (s["pass"] is JObject pass)
                    {
                        step.Trigger = J.S(pass, "trigger"); step.Item = J.S(pass, "item"); step.Kind = J.S(pass, "kind");
                        step.Weapon = J.S(pass, "weapon"); step.Focus = J.S(pass, "focus");
                        ReadPass(step, pass);
                    }
                    if (s["then"] is JObject then)
                    {
                        step.Do = J.S(then, "do"); step.ThenEnemy = J.S(then, "enemy"); step.ThenFrom = J.S(then, "from"); step.ThenText = J.S(then, "text");
                        step.ThenCount = J.I(then, "count", 0); step.ThenGroups = J.I(then, "groups", 1); step.SecondsApart = J.F(then, "secondsApart", 0);
                        if (then["wallBreaks"] is JObject wb) { step.WallBreakPercent = J.I(wb, "percent", 50); step.WallBreakGroup = J.I(wb, "byGroup", 1); }
                    }
                    if (s["helper"] is JObject h)
                        step.Helper = new TutorialHelper
                        {
                            Kind = J.S(h, "kind"), Text = J.S(h, "text"), TouchText = J.S(h, "touchText"), Place = J.S(h, "place"), Building = J.S(h, "building"),
                            GhostAt = J.S(h, "ghostAt"), GhostLine = J.S(h, "ghostLine"), From = J.S(h, "from"), To = J.S(h, "to"),
                            Key = J.S(h, "key"), Ui = J.S(h, "ui"), Unit = J.S(h, "unit"),
                        };
                    if (s["helper"] is JObject hp && hp["path"] is JArray path) { step.Helper.Path = new List<Vec2>(); foreach (var pt in path) step.Helper.Path.Add(P(pt)); }
                    t.Steps.Add(step);
                }
            t.ReadMissions(j);
            bool guided = t.Steps.Exists(x => x.Allow != null);
            if (t.DawnWhenClearSeconds < 0) t.DawnWhenClearSeconds = guided ? 3 : 0;
            if (t.DoneSeconds < 0) t.DoneSeconds = guided ? 3 : 1;
            return t;
        }

        static void ReadPass(TutorialStep step, JObject pass)
        {
            step.Trigger = J.S(pass, "trigger"); step.Item = J.S(pass, "item"); step.Kind = J.S(pass, "kind");
            step.Place = J.S(pass, "place"); step.Button = J.S(pass, "button"); step.Count = J.I(pass, "count", 1); step.Stall = J.S(pass, "stall");
            step.Light = J.S(pass, "light"); step.Built = J.S(pass, "built");
            if (pass["items"] is JObject need) { step.Need = new List<(string, int)>(); foreach (var p in need.Properties()) step.Need.Add((p.Name, (int)p.Value)); }
        }

        /// <summary>The missions block and each step's mission number.</summary>
        void ReadMissions(JObject j)
        {
            if (j["missions"] is JObject ms)
                foreach (var kv in ms.Properties())
                {
                    var o = (JObject)kv.Value;
                    var m = new TutorialMission { Id = kv.Name, Title = J.S(o, "title"), Total = J.I(o, "total", 0) };
                    if (o["count"] is JObject c) { m.Count = new TutorialStep(); ReadPass(m.Count, c); }
                    Missions[kv.Name] = m;
                }
            MissionOf = new int[Steps.Count];
            int n = -1;
            for (int i = 0; i < Steps.Count; i++)
            {
                if (i == 0 || Steps[i].Mission == null || Steps[i].Mission != Steps[i - 1].Mission) n++;
                MissionOf[i] = n;
            }
        }

        static string[] Strings(JToken t)
        {
            if (!(t is JArray a)) return null;
            var r = new string[a.Count];
            for (int i = 0; i < a.Count; i++) r[i] = (string)a[i];
            return r;
        }

        /// <summary>12 Nov: tutorial.json as a list of guided games ("games": [...]); a file without "games" is one game.</summary>
        public static List<TutorialPlan> ReadAll(JObject j)
        {
            var list = new List<TutorialPlan>();
            if (j["games"] is JArray games) foreach (JObject g in games) list.Add(Read(g));
            else list.Add(Read(j));
            return list;
        }

        /// <summary>
        /// Which game to play: by id when one is given, else by number, else the file's "start" game (its first when it names none). 0 for a
        /// file without "games". Throws ContentException for an id or number the file does not have.
        /// </summary>
        public static int Resolve(JObject j, int game, string id)
        {
            if (!(j["games"] is JArray games)) return 0;
            if (id == null && game >= 0) { if (game >= games.Count) throw new ContentException($"tutorial.json has no guided game {game}"); return game; }
            id = id ?? (string)j["start"];
            if (id == null) return 0;
            for (int i = 0; i < games.Count; i++) if ((string)games[i]["id"] == id) return i;
            throw new ContentException($"tutorial.json has no guided game {id}");
        }

        /// <summary>The ring a guided game is played at, from the raw file (before the content is built), or -1 when the file has none.</summary>
        public static int RingOf(JObject j, int game)
        {
            var g = j["games"] is JArray games ? (game >= 0 && game < games.Count ? games[game] as JObject : null) : j;
            return g?["ring"] != null ? (int)g["ring"] : -1;
        }
    }

    /// <summary>What the screen shows of the tutorial. Active false outside it.</summary>
    public sealed partial class TutorialView
    {
        public bool Active;
        /// <summary>Step index and how many there are.</summary>
        public int Step, Steps;
        public string Id, Text, Icon;
        /// <summary>The touch words for Text and HelperText. Empty when the content has none: the screen falls back to the plain ones.</summary>
        public string TouchText = "", TouchHelperText = "";
        /// <summary>The step just passed: true for about a second, for the tick mark, before the next one shows.</summary>
        public bool Done;
        /// <summary>No pass for stallSeconds: show the helper's text and pointer.</summary>
        public bool Stalled;
        /// <summary>The last action's words ("Night! ..."), until the next step passes.</summary>
        public string Say;
        /// <summary>The kinds the bar shows on this step.</summary>
        public string[] Bar = new string[0];
        /// <summary>The pointer: helper kind and text, the kind on the bar it points at, and the spot on the map (HasSpot), with Line for a wall.</summary>
        public string HelperKind, HelperText, BarKind;
        /// <summary>16 Nov: the helper's key (a keycap) and the control it points at (arrowToUi); null none.</summary>
        [SaveAdded(6)] public string HelperKey, HelperUi;
        public bool HasSpot, IsLine;
        /// <summary>16 Nov (ui, the fire mage step): the helper's "place" as a point too, where the unit pointed at must go (HasPlace false: none).</summary>
        [SaveAdded(8)] public bool HasPlace;
        [SaveAdded(8)] public Vec2 Place;
        public Vec2 Spot, From, To;
        /// <summary>All done or skipped. WantsRealGame: the screen starts the first map at level 1 with the ladder.</summary>
        public bool Finished, WantsRealGame;
        /// <summary>12 Nov, the guided start: the only controls this step shows and accepts (TutorialStep.Allow plus the game's alwaysAllow); empty: no gating.</summary>
        public string[] Allow = new string[0];
        /// <summary>A watch step: the building to light (its id), 0 none.</summary>
        public int LookAt;
        /// <summary>This guided game (0 the first) and how many there are.</summary>
        public int Game, Games;
        /// <summary>Set when a game ends on nextGame: start a new Sim with SimOptions { Tutorial = true, GuidedGame = NextGame } on NextMap. -1 otherwise.</summary>
        public int NextGame = -1;
        public string NextMap;
        /// <summary>The game's id (guided-wood) and the next one's, for the screen.</summary>
        public string GameId, NextGameId;
        /// <summary>
        /// 12 Nov, the quest log: the mission's number in this game (from 0; a new number, a new mission), its title (the step's Text when it has
        /// none), done so far out of total (total 0: no count shown), and true for the second after its last step passed (the tick).
        /// </summary>
        public int Mission;
        public string MissionText;
        public int MissionCount, MissionTotal;
        public bool MissionDone;
        /// <summary>16 Nov: the step under way passed on its first look, before the player did anything (a content mistake: its count was already met).</summary>
        [SaveAdded(6)] public bool MetAtStart;
        /// <summary>12 Nov: a belt step's suggested line (helper.path), tile centres from giver to taker, a hint the world may draw; never enforced. Empty none.</summary>
        public Vec2[] BeltLine = new Vec2[0];
        /// <summary>A buttonPressed step: the button's label ("Got it"); "" none. The button sends TutorialButton(label).</summary>
        public string Button = "";
        /// <summary>1 Dec: Button is the game's skip button (TutorialPlan.SkipButton), not the step's own: a player who did the step his own way presses it.</summary>
        [NotSaved] public bool ButtonSkips;
        /// <summary>19 Nov night (the guided opening): why the step's check is not met yet, for the hint: "too_far_from_road" (a tower of the kind stands but its reach covers no road cell and no wall piece); "" none.</summary>
        [SaveAdded(25)] public string Why = "";
        /// <summary>19 Nov night (the opening): up to 3 places the step proposes for its "spots" kind, best first (SpotsKind names it). Reused: copy to keep.</summary>
        [NotSaved] public List<Vec2> Spots = new List<Vec2>(3);   // refilled every refresh (a restored view gets it back there)
        [SaveAdded(26)] public string SpotsKind = "";
        /// <summary>19 Nov night: this guided view is a plain game's opening (no gates, no guided nights).</summary>
        [SaveAdded(26)] public bool Opening;
        /// <summary>19 Nov night: the step's demonstration (DemoKind "belt", null none) and, for a belt, the tile centres the belt tool itself would lay from the step's camp (the one it looks at, else the nearest) to the base; empty when no route.</summary>
        [SaveAdded(26)] public string DemoKind;
        [NotSaved] public List<Vec2> DemoLine = new List<Vec2>();
    }

    // The tutorial: steps from content, each passed by something the player really does, each followed by an action. There are no waves
    // and no clock: the day waits for the player, and a step starts the night.
    public sealed partial class Sim
    {
        internal TutorialPlan tutorial;
        int tutStep, tutHanded, tutStallTicks, tutDoneTicks, tutWaitTicks, tutNightTicks;
        string tutSay;
        bool tutHurtWall;
        bool tutFinished, tutWantsGame, tutButton;
        /// <summary>19 Nov night: some tile of the belt line from this piece on (up to 40 tiles, following each tile's way out) holds an item.</summary>
        bool LineCarries(int slot)
        {
            for (int hop = 0; hop < 40 && slot >= 0 && World.BeltPieces.IsAlive(slot); hop++)
            {
                ref readonly BeltPiece p = ref World.BeltPieces.items[slot];
                if (p.ItemCount > 0) return true;
                int n = World.Neighbour(p.Cell, p.Out);
                int next = n >= 0 ? World.BeltOn(n) : -1;
                if (next < 0 || World.BeltPieces.items[next].In != World.Opposite(p.Out)) return false;
                slot = next;
            }
            return false;
        }

        /// <summary>19 Nov night: each tower's ammo when the ammoChanged step began (cleared at every step).</summary>
        [SaveAdded(26)] Dictionary<int, int> tutAmmoAtStart;
        [NotSaved] string tutWhy;

        /// <summary>
        /// 19 Nov night (design's guided opening, "a tower of this kind covers the defence"): its reach takes in a wall piece, or a point of the
        /// monsters' road from where they come to the fire (the road the state draws).
        /// </summary>
        bool CoversDefence(in Building t)
        {
            float reach = World.TowerReach(t);
            var w = World.Walls;
            for (int i = 0; i < w.High; i++)
                if (w.IsAlive(i) && Vec2.Dist(t.Pos, World.ClosestOnSegment(t.Pos, w.items[i].From, w.items[i].To)) <= reach) return true;
            foreach (var road in State.EnemyRoad)
                foreach (var p in road.Points)
                    if (Vec2.Dist(t.Pos, p) <= reach) return true;
            return false;
        }
        /// <summary>12 Nov, the guided start: this game's number, the next one asked for (-1 none), items counted for this step, a night seen since it began.</summary>
        internal int tutGame;
        int tutNext = -1, tutCounted, tutClearTicks;
        bool tutSelected;
        /// <summary>16 Nov, the hero tutorial: what the player did since the step began (heroWeapon, heroRecalled, unitsCalled, unitsReleased, focusSet).</summary>
        [SaveAdded(6)] bool tutToggled, tutRecalled, tutCalled, tutReleased;
        [SaveAdded(6)] string tutFocus;
        /// <summary>16 Nov: the step under way passed on its first look, before the player did anything (content's check fails such a step).</summary>
        [SaveAdded(6)] internal bool tutMetAtStart;
        [SaveAdded(6)] int tutLooks;
        /// <summary>12 Nov: per step id, the buildings the player placed while it was on (pass.built).</summary>
        Dictionary<string, List<int>> tutBuilt = new Dictionary<string, List<int>>();
        bool tutNightSeen;

        TutorialStep TutStep => tutStep < tutorial.Steps.Count ? tutorial.Steps[tutStep] : null;

        /// <summary>Runs in place of the calendar.</summary>
        void TutorialAfterStep()
        {
            if (opening) { OpeningStep(); return; }
            if (phase == Phase.Night && ++tutNightTicks > tutorial.NightMaxSeconds * SimTime.TicksPerSecond) SetPhase(Phase.Day); // dawn burns whoever is left
            // 12 Nov: in a guided game the night ends soon after its last enemy is dead, not at the night's longest.
            if (phase == Phase.Night && tutorial.DawnWhenClearSeconds > 0)
            {
                if (World.PendingSpawns == 0 && WalkingEnemies() == 0) { if (++tutClearTicks > tutorial.DawnWhenClearSeconds * SimTime.TicksPerSecond) { SetPhase(Phase.Day); tutClearTicks = 0; } }
                else tutClearTicks = 0;
            }
            if (World.MarchTag != 0) WatchTheWall();
            if (tutFinished) return;
            foreach (var kv in tutorial.PileFloor)                                              // the floor: what a step asks is always paid for
            {
                int item = Content.Tables.Items.Find(kv.Key);
                if (item >= 0 && World.PileOf(item) < kv.Value) World.AddToPile(item, kv.Value - World.PileOf(item), hearthfireId, Map.Hearthfire);
            }
            var step = TutStep;
            if (step == null) { FinishTutorial(); return; }
            if (tutWaitTicks > 0)
            {
                // 17 Nov (ui's bench, guided wood): the step shows during the dawn wait and the player may act in it. Not met when it is shown:
                // whatever passes it later was the player's doing, not met at start.
                if (tutLooks == 0 && !Passed(step)) tutLooks = 1;
                tutWaitTicks--;
                return;
            }
            if (tutDoneTicks > 0)
            {
                if (--tutDoneTicks == 0) { Act(step); tutStep++; tutHanded = 0; tutStallTicks = 0; tutButton = false; tutCounted = 0; tutSelected = false; tutToggled = tutRecalled = tutCalled = tutReleased = false; tutFocus = null; tutLooks = 0; tutMetAtStart = false; tutAmmoAtStart?.Clear(); }
                return;
            }
            tutStallTicks++;
            CountForStep(step);
            if (phase == Phase.Night) tutNightSeen = true;
            bool passed = Passed(step);
            if (tutLooks++ == 0 && passed && step.Trigger != "buttonPressed" && step.Trigger != "enemiesDead")
            {
                tutMetAtStart = true;   // 16 Nov: met before the player did anything; said so, so a content check can fail the step
                events.Add((int)EventType.TutorialStepMetAtStart, tutStep, 0, 0, 0, Map.Hearthfire);
            }
            if (passed || AlreadyAhead(step)) tutDoneTicks = Math.Max(1, (int)((step.DoneSeconds >= 0 ? step.DoneSeconds : tutorial.DoneSeconds) * SimTime.TicksPerSecond));
        }

        int HeroSlotOrMinus() => World.Units.TryResolve(heroUnitId, out int hs) ? hs : -1;

        /// <summary>16 Nov, the hero tutorial: a command that went through, seen by the step under way.</summary>
        internal void TutorialSaw(Command c)
        {
            if (tutorial == null) return;
            switch (c)
            {
                case HeroToggleWeapon _: tutToggled = true; break;
                case RecallHero _: tutRecalled = true; break;
                case HeroCallUnits _: case CallUnits _: tutCalled = true; break;
                case HeroReleaseUnits _: tutReleased = true; break;
                case SetFocus f: tutFocus = f.Rule != null && f.Rule.StartsWith("kind:") ? f.Rule.Substring(5) : f.Rule ?? "nearest"; break;
            }
        }

        /// <summary>19 Nov night, DebugTutorialStep: the guided game goes on from this step, its counters fresh.</summary>
        void JumpToStep(int at)
        {
            tutStep = at; tutHanded = 0; tutStallTicks = 0; tutDoneTicks = 0; tutWaitTicks = 0; tutButton = false; tutCounted = 0; tutSelected = false;
            tutToggled = tutRecalled = tutCalled = tutReleased = false; tutFocus = null; tutLooks = 0; tutMetAtStart = false; tutAmmoAtStart?.Clear();
        }

        /// <summary>The hero's unload landed. A step that waits for his wood at the core counts it here: events are for the screen and may drop.</summary>
        void TutorialHeardUnload(int item, int targetId)
        {
            if (tutorial == null || tutFinished || targetId != hearthfireId) return;
            var step = TutStep;
            if (step != null && step.Trigger == "handedToCore" && Content.Tables.Items[item] == step.Item) tutHanded++;
        }

        /// <summary>A building the player just placed: the current step's (pass.built).</summary>
        void TutorialHeardBuilt(int id)
        {
            if (tutorial == null || tutFinished || TutStep?.Id == null || id == 0) return;
            if (!tutBuilt.TryGetValue(TutStep.Id, out var list)) tutBuilt[TutStep.Id] = list = new List<int>();
            list.Add(id);
        }

        /// <summary>The building is one pass.built asks for (any, when the step names none).</summary>
        bool BuiltOn(TutorialStep s, int id) => s.Built == null || (tutBuilt.TryGetValue(s.Built, out var list) && list.Contains(id));

        /// <summary>A walk step is only the way to the trees: a player who chopped other trees first is past it, not stuck on it.</summary>
        bool AlreadyAhead(TutorialStep s)
        {
            if (s.Trigger != "heroNear" || tutStep + 1 >= tutorial.Steps.Count) return false;
            var next = tutorial.Steps[tutStep + 1];
            return next.Trigger == "heroCarrying" && Passed(next);
        }

        bool Passed(TutorialStep s)
        {
            var place = s.Place != null && tutorial.Places.TryGetValue(s.Place, out var found) ? found : null;
            if (tutButton && s.Trigger != "buttonPressed") return true;   // 19 Nov night: skipped by its button (1 Dec: or the game's skip button)
            switch (s.Trigger)
            {
                case "heroNear": return place != null && place.Holds(heroPos);
                case "heroCarrying": return PassedHeroCarrying(s, place);
                case "handedToCore": return tutHanded >= s.Count;
                case "buildingPlaced": return PassedBuildingPlaced(s, place);   // pass.count of the kind standing (12 Nov: camp2 is count 2)
                case "towerFed": return PassedTowerFed(s, place);
                case "enemiesDead": return World.PendingSpawns == 0 && WalkingEnemies() == 0;
                case "wallEdges": return PassedWallEdges(s, place);
                case "wallMended": return PassedWallMended(s, place);
                case "buttonPressed": return tutButton;
                // 16 Nov, the hero tutorial: each after the player's own command since the step began.
                case "heroWeapon": return tutToggled && (s.Weapon == null || string.Equals(s.Weapon, weapon == Weapon.Sword ? "sword" : "bow", StringComparison.OrdinalIgnoreCase));
                case "heroRecalled": return tutRecalled;
                case "unitNear": return PassedUnitNear(s, place);   // 16 Nov (the mage step): a unit of that kind stands in the place
                case "unitsCalled": return tutCalled;
                case "unitsReleased": return tutReleased;
                case "focusSet": return tutFocus != null && (s.Focus == null || string.Equals(s.Focus, tutFocus, StringComparison.OrdinalIgnoreCase));
                // 12 Nov, the guided start.
                case "buildingStalled": return PassedBuildingStalled(s, place);
                case "itemsArrived":
                case "itemsMade":
                case "itemsOut": return tutCounted >= s.Count;
                case "towerHolding": return PassedTowerHolding(s, place);
                case "coreLevel": return hearthfireLevel >= s.Count;
                // 19 Nov night (design's guided opening): the pile holds these items; a tower of the kind covers the defence; one is fed by a belt.
                case "nothingHurt": return !SomethingHurt();   // 19 Nov night: every wall, gate, tower and building whole, no ruin
                case "junctionSplit": return PassedJunctionSplit(s, place);   // 19 Nov night (the tutorial): a junction giving onto two belts, each carrying now
                case "ammoChanged": return PassedAmmoChanged(s, place);   // 19 Nov night (the tutorial): a tower of the kind now shoots another ammo than when the step began
                case "beltBridge": return PassedBeltBridge(s, place);   // 19 Nov night (the opening: belts crossing): this many bridge tiles, one belt over another
                case "pileReached": return PassedPileReached(s, place);
                case "towerCovers": { tutWhy = null; int n = CountNow(s); if (n > 0) tutWhy = null; return n >= Math.Max(1, s.Count); }
                case "towerLinked": return CountNow(s) >= Math.Max(1, s.Count);
                case "selected": return tutSelected;
                case "buildingLight": return PassedBuildingLight(s, place);
                case "nightOver": return tutNightSeen && phase == Phase.Day;
                default: return false;
            }
        }

        /// <summary>The "heroCarrying" case of Passed.</summary>
        bool PassedHeroCarrying(TutorialStep s, TutorialPlace place)
        {
            int item = Content.Tables.Items.Find(s.Item), slot = SlotHolding(item);
            return slot >= 0 && slotCount[slot] >= s.Count;
        }

        /// <summary>The "buildingPlaced" case of Passed. pass.count of the kind standing (12 Nov: camp2 is count 2)</summary>
        bool PassedBuildingPlaced(TutorialStep s, TutorialPlace place)
        {
            var b = World.Buildings;
            int n = 0;
            for (int i = 0; i < b.High; i++)
                if (b.IsAlive(i) && Content.Tables.Buildings[b.items[i].Kind].Name == s.Kind && (place == null || place.Holds(b.items[i].Pos)) && BuiltOn(s, b.items[i].Id)) n++;
            return n >= Math.Max(1, s.Count);
        }

        /// <summary>The "towerFed" case of Passed.</summary>
        bool PassedTowerFed(TutorialStep s, TutorialPlace place)
        {
            int fed = 0;
            var b = World.Buildings;
            for (int i = 0; i < b.High; i++)
                if (b.IsAlive(i) && Content.Tables.Buildings[b.items[i].Kind].Name == s.Kind && b.items[i].Ammo >= 0) fed++;
            return fed >= s.Count;
        }

        /// <summary>The "wallEdges" case of Passed.</summary>
        bool PassedWallEdges(TutorialStep s, TutorialPlace place)
        {
            int edges = 0;
            var w = World.Walls;
            for (int i = 0; i < w.High; i++)
                if (w.IsAlive(i) && Content.Tables.Walls[w.items[i].Kind].Name == s.Kind && (place == null || place.Holds((w.items[i].From + w.items[i].To) * 0.5f))) edges++;
            return edges >= s.Count;
        }

        /// <summary>The "wallMended" case of Passed.</summary>
        bool PassedWallMended(TutorialStep s, TutorialPlace place)
        {
            var w = World.Walls;
            for (int i = 0; i < w.High; i++)
                if (w.IsAlive(i) && w.items[i].Hp < w.items[i].MaxHp && (place == null || place.Holds((w.items[i].From + w.items[i].To) * 0.5f))) return false;
            return true;
        }

        /// <summary>The "unitNear" case of Passed. 16 Nov (the mage step): a unit of that kind stands in the place</summary>
        bool PassedUnitNear(TutorialStep s, TutorialPlace place)
        {
            var u = World.Units;
            for (int i = 0; i < u.High; i++)
                if (u.IsAlive(i) && i != HeroSlotOrMinus() && Content.Tables.Units[u.Kind[i]].Name == s.Kind && (place == null || place.Holds(new Vec2(u.x[i], u.y[i])))) return true;
            return false;
        }

        /// <summary>The "buildingStalled" case of Passed.</summary>
        bool PassedBuildingStalled(TutorialStep s, TutorialPlace place)
        {
            var b = World.Buildings;
            for (int i = 0; i < b.High; i++)
                if (World.Working(i) && Content.Tables.Buildings[b.items[i].Kind].Name == s.Kind && StallWord(b.items[i].Stall) == s.Stall && (place == null || place.Holds(b.items[i].Pos)) && BuiltOn(s, b.items[i].Id)) return true;
            return false;
        }

        /// <summary>The "towerHolding" case of Passed.</summary>
        bool PassedTowerHolding(TutorialStep s, TutorialPlace place) => CountNow(s) >= s.Count;   // one count for the step and for its mission line

        /// <summary>
        /// The "junctionSplit" case of Passed (19 Nov night, the tutorial): a junction of the step's kind with two ways out that lead
        /// somewhere. 20 Nov (Yassine via design, after the guided play bot stood stuck here): the step passes when what it asks is BUILT
        /// and connected, not when goods have flowed: a way out counts when it gives straight into a building, or onto a belt that runs
        /// into a building or a junction, or that carries an item now.
        /// </summary>
        bool PassedJunctionSplit(TutorialStep s, TutorialPlace place)
        {
            var b = World.Buildings;
            for (int i = 0; i < b.High; i++)
            {
                if (!World.Working(i) || Content.Tables.Buildings[b.items[i].Kind].Role != BuildingRole.Merge || b.items[i].OutWays == null) continue;
                if (s.Kind != null && Content.Tables.Buildings[b.items[i].Kind].Name != s.Kind) continue;   // "kind": only that kind (a start set's overflow already splits)
                int ways = 0;
                for (int o = 0; o < b.items[i].OutWayCount; o++)
                {
                    var way = b.items[i].OutWays[o];
                    if (way.Kind == OutWayKind.Building || (way.Kind == OutWayKind.BeltStart && (LineArrives(way.Slot) || LineCarries(way.Slot)))) ways++;
                }
                if (ways >= 2) return true;
            }
            return false;
        }

        /// <summary>A belt's last tile or a junction gives into this building: it is connected, whatever has come yet.</summary>
        bool GivenInto(int buildingSlot)
        {
            var pieces = World.BeltPieces;
            for (int p = 0; p < pieces.High; p++)
                if (pieces.IsAlive(p) && pieces.items[p].NextType == BeltNext.Building && pieces.items[p].NextSlot == buildingSlot) return true;
            var b = World.Buildings;
            for (int j = 0; j < b.High; j++)
            {
                if (!World.Working(j) || b.items[j].OutWays == null) continue;
                for (int o = 0; o < b.items[j].OutWayCount; o++)
                    if (b.items[j].OutWays[o].Kind == OutWayKind.Building && b.items[j].OutWays[o].Slot == buildingSlot) return true;
            }
            return false;
        }

        /// <summary>The belt line that starts on this piece runs into a building or a junction (it is connected, whatever is on it).</summary>
        bool LineArrives(int slot)
        {
            for (int hop = 0; hop < 400 && slot >= 0 && World.BeltPieces.IsAlive(slot); hop++)
            {
                ref readonly BeltPiece p = ref World.BeltPieces.items[slot];
                if (p.NextType == BeltNext.Building || p.NextType == BeltNext.Splitter) return true;
                int n = World.Neighbour(p.Cell, p.Out);
                int next = n >= 0 ? World.BeltOn(n) : -1;
                if (next < 0 || World.BeltPieces.items[next].In != World.Opposite(p.Out)) return false;
                slot = next;
            }
            return false;
        }

        /// <summary>The "ammoChanged" case of Passed. 19 Nov night (the tutorial): a tower of the kind now shoots another ammo than when the step began</summary>
        bool PassedAmmoChanged(TutorialStep s, TutorialPlace place)
        {
            var b = World.Buildings;
            tutAmmoAtStart ??= new Dictionary<int, int>();
            bool first = tutAmmoAtStart.Count == 0 && tutLooks <= 1;
            bool changed = false;
            for (int i = 0; i < b.High; i++)
            {
                if (!World.Working(i) || Content.Tables.Buildings[b.items[i].Kind].Name != s.Kind) continue;
                int id = b.items[i].Id, ammo = b.items[i].Ammo;
                if (!tutAmmoAtStart.TryGetValue(id, out int was)) { tutAmmoAtStart[id] = ammo; continue; }
                if (ammo >= 0 && ammo != was) changed = true;
            }
            return !first && changed;
        }

        /// <summary>The "beltBridge" case of Passed. 19 Nov night (the opening: belts crossing): this many bridge tiles, one belt over another</summary>
        bool PassedBeltBridge(TutorialStep s, TutorialPlace place)
        {
            int n = 0;
            for (int i = 0; i < World.BeltPieces.High; i++) if (World.BeltPieces.IsAlive(i) && World.BeltPieces.items[i].Bridge) n++;
            return n >= Math.Max(1, s.Count);
        }

        /// <summary>The "pileReached" case of Passed.</summary>
        bool PassedPileReached(TutorialStep s, TutorialPlace place)
        {
            if (s.Need == null) return false;
            foreach (var (item, count) in s.Need) { int i = Content.Tables.Items.Find(item); if (i < 0 || World.PileOf(i) < count) return false; }
            return true;
        }

        /// <summary>The "buildingLight" case of Passed.</summary>
        bool PassedBuildingLight(TutorialStep s, TutorialPlace place)
        {
            var b = World.Buildings;
            for (int i = 0; i < b.High; i++)
                if (World.Working(i) && Content.Tables.Buildings[b.items[i].Kind].Name == s.Kind && string.Equals(b.items[i].Light.ToString(), s.Light, StringComparison.OrdinalIgnoreCase)
                    && (place == null || place.Holds(b.items[i].Pos)) && BuiltOn(s, b.items[i].Id)) return true;
            return false;
        }

        /// <summary>The words content uses for a stall: output_full, no_input, node_empty, frozen, no_recipe, nothing_picked, pile_empty, unit_cap, paused.</summary>
        static string StallWord(StallReason r)
        {
            switch (r)
            {
                case StallReason.NodeEmpty: return "node_empty";
                case StallReason.NoInput: return "no_input";
                case StallReason.OutputFull: return "output_full";
                case StallReason.Frozen: return "frozen";
                case StallReason.NoRecipe: return "no_recipe";
                case StallReason.NothingPicked: return "nothing_picked";
                case StallReason.PileEmpty: return "pile_empty";
                case StallReason.UnitCap: return "unit_cap";
                case StallReason.Paused: return "paused";
                default: return "none";
            }
        }

        /// <summary>
        /// itemsArrived, itemsMade and itemsOut: this tick's arrivals in, items made by, or items that left (onto a belt, a junction or a building) a
        /// building of the step's kind (and item, when named), standing in pass.place when the step names one (12 Nov: "camp B's belt carries").
        /// </summary>
        void CountForStep(TutorialStep s)
        {
            int type = s.Trigger == "itemsArrived" ? CoreEvents.ItemArrived : s.Trigger == "itemsMade" ? CoreEvents.ItemProduced : s.Trigger == "itemsOut" ? CoreEvents.ItemOut : 0;
            if (type == 0) return;
            int item = s.Item != null ? Content.Tables.Items.Find(s.Item) : -1;
            var place = s.Place != null && tutorial.Places.TryGetValue(s.Place, out var found) ? found : null;
            foreach (var e in events.Span)
            {
                if (e.Type != type || (item >= 0 && e.Kind != item) || (type == CoreEvents.ItemArrived && e.Other == 1) || !World.Buildings.TryResolve(e.Id, out int bs)) continue;   // rules 154: a thing riding through did not arrive
                ref readonly Building b = ref World.Buildings.items[bs];
                if ((s.Kind == null || Content.Tables.Buildings[b.Kind].Name == s.Kind) && (place == null || place.Holds(b.Pos)) && BuiltOn(s, b.Id)) tutCounted++;
            }
        }

        void Act(TutorialStep s)
        {
            tutSay = s.ThenText;
            switch (s.Do)
            {
                case "wave":                                                                    // 12 Nov: a second group, the night and clock as they are
                    {
                        int enemy = Content.Tables.FindEnemy(s.ThenEnemy);
                        if (enemy < 0 || !tutorial.Places.TryGetValue(s.ThenFrom, out var from)) break;
                        World.AddSpawnGroups(from.Pos, enemy, s.ThenCount, s.ThenGroups, s.SecondsApart, 1);
                        events.Add((int)EventType.WaveStarted, 0, -1, s.ThenCount, 0, from.Pos);
                        if (World.Rules >= GameRules.RulesDayWaveWalks && phase == Phase.Day) World.DawnBurns = false;   // walks by day as in the real game; the next "night" turns the dawn burn back on
                        break;
                    }
                case "nextGame":
                    FinishTutorial();
                    tutNext = tutGame + 1 < Content.Guided.Count ? tutGame + 1 : -1;
                    if (tutNext < 0) tutWantsGame = true;                                       // no game after it: the real one
                    break;
                case "night":
                    {
                        int enemy = Content.Tables.FindEnemy(s.ThenEnemy);
                        if (enemy < 0 || !tutorial.Places.TryGetValue(s.ThenFrom, out var from)) break;
                        tutNightTicks = 0;
                        if (World.Rules >= GameRules.RulesDayWaveWalks) World.DawnBurns = true;   // a tutorial night still ends on a dawn that clears what is left
                        tutHurtWall = s.WallBreakPercent > 0;
                        tutBreakPercent = s.WallBreakPercent;
                        SetPhase(Phase.Night);
                        int edge = tutHurtWall ? TargetEdge() : -1;
                        if (edge >= 0) { World.MarchTag = BreakerTag; World.MarchPoint = (World.Walls.items[edge].From + World.Walls.items[edge].To) * 0.5f; }
                        World.AddSpawnGroups(from.Pos, enemy, s.ThenCount, s.ThenGroups, s.SecondsApart, 1, s.WallBreakGroup - 1, BreakerTag);
                        events.Add((int)EventType.WaveStarted, 0, -1, s.ThenCount, 0, from.Pos);
                        break;
                    }
                case "dawn":
                    if (phase != Phase.Day) SetPhase(Phase.Day);
                    day++;
                    tutWaitTicks = (int)(tutorial.DawnSeconds * SimTime.TicksPerSecond);
                    World.MarchTag = 0;
                    if (tutHurtWall) HurtOneWall();                                            // the group fell before it got there
                    HealOtherEdges();
                    GiveMendingWood();
                    break;
                case "openRealGame":
                    FinishTutorial();
                    tutWantsGame = true;
                    break;
                case "freePlay":
                    // 30 Nov (FTT-520, his words: "After that, the normal night picks up. Start from normal game night 2"): the same base plays
                    // on as a plain game. The steps end, nothing is locked any more, the clock runs from the morning of the night named by
                    // "count", and that night and the ones after come from the map's own waves.
                    FinishTutorial();
                    opening = true;   // the plain game's clock and waves run (Guided is off), as after a first-day opening
                    day = Math.Max(1, s.ThenCount);
                    if (phase != Phase.Day) SetPhase(Phase.Day);
                    phaseTicksLeft = PhaseTicks(Phase.Day);
                    fireImmortal = options.FireCannotGoOut || Map.FireCannotGoOut;
                    break;
            }
        }

        int tutBreakPercent, tutHurtEdge = -1;
        const int BreakerTag = 2;

        /// <summary>The edge of the wall line nearest its middle, or -1.</summary>
        int TargetEdge()
        {
            var mended = tutorial.Steps.Find(x => x.Trigger == "wallMended") ?? tutorial.Steps.Find(x => x.Trigger == "nothingHurt");   // 19 Nov night: the repair lesson's new check takes the break too
            if (mended == null) return -1;
            // 17 Nov (content's repair step): a wallMended with no place takes any wall, the edge nearest the fire.
            var place = mended.Place != null && tutorial.Places.TryGetValue(mended.Place, out var pl) ? pl : null;
            var w = World.Walls;
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < w.High; i++)
            {
                if (!w.IsAlive(i)) continue;
                var mid = (w.items[i].From + w.items[i].To) * 0.5f;
                if (place != null && !place.Holds(mid)) continue;
                float d = Vec2.Dist(mid, place != null ? place.Pos : Map.Hearthfire);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>The marked group reached the wall: it takes the hit now and they go on down the road.</summary>
        void WatchTheWall()
        {
            var e = World.Enemies;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && e.tag[s] == BreakerTag && Vec2.Dist(new Vec2(e.x[s], e.y[s]), World.MarchPoint) <= 2f)
                {
                    HurtOneWall();
                    World.MarchTag = 0;
                    return;
                }
        }

        void HurtOneWall()
        {
            tutHurtWall = false;
            int edge = TargetEdge();
            if (edge < 0) return;
            ref Wall wall = ref World.Walls.items[edge];
            wall.Hp = Math.Min(wall.Hp, wall.MaxHp * tutBreakPercent / 100f);
            tutHurtEdge = edge;
        }

        /// <summary>Dawn: the night's walkers break what stands on their road, so other edges may be hit too. The lesson is one edge to mend.</summary>
        void HealOtherEdges()
        {
            if (tutHurtEdge < 0) return;
            var w = World.Walls;
            for (int i = 0; i < w.High; i++) if (w.IsAlive(i) && i != tutHurtEdge) w.items[i].Hp = w.items[i].MaxHp;
        }

        /// <summary>Dawn: the hero gets the wood the wall takes, so the lesson is the mending and not the fetching.</summary>
        void GiveMendingWood()
        {
            if (tutHurtEdge < 0 || !World.Walls.IsAlive(tutHurtEdge)) return;
            ref Wall wall = ref World.Walls.items[tutHurtEdge];
            var kind = Content.Tables.Walls[wall.Kind];
            int need = (int)Math.Ceiling((wall.MaxHp - wall.Hp) / Math.Max(1f, kind.RepairPerItem));
            int slot = SlotFor(kind.RepairItem);
            if (slot >= 0) { slotItem[slot] = kind.RepairItem; slotCount[slot] = Math.Min(HeroStackMax, slotCount[slot] + need); }
            tutHurtEdge = -1;
        }

        void FinishTutorial()
        {
            if (tutFinished) return;
            tutFinished = true;
            events.Add((int)EventType.TutorialFinished, 0, 0, 0, 0, Map.Hearthfire);
        }

        /// <summary>A step a button may skip. 1 Dec (his screenshot: "Dawn. You held the night" with 65 monsters left): never the night's own
        /// step, which only the dawn passes; a Next pressed on the step before as night fell had skipped it.</summary>
        static bool Skippable(TutorialStep s) => s != null && s.Trigger != "buttonPressed" && s.Trigger != "nightOver";

        /// <summary>The step's button (12 Nov): passes a buttonPressed step whose label it is. Refused off such a step.</summary>
        Result DoTutorialButton(TutorialButton c, bool apply)
        {
            var s = tutorial == null || tutFinished ? null : TutStep;
            // 19 Nov night (design: the ballista as a suggested step): any step with a "button" passes on its own check or on that button, a skip.
            bool skip = Skippable(s) && c.Label == (s.Button ?? tutorial.SkipButton);
            if (s == null || (!skip && (s.Trigger != "buttonPressed" || (s.Button != null && c.Label != s.Button)))) return Result.Fail(Reasons.GuidedStep);
            if (apply) tutButton = true;
            return Result.Success;
        }

        /// <summary>
        /// The player opened a building's card (12 Nov): passes a "selected" step when it is of the step's kind (in its place) and its light is the
        /// one asked. Always accepted, also outside a tutorial (it changes nothing else).
        /// </summary>
        Result DoSelectBuilding(SelectBuilding c, bool apply)
        {
            if (!apply) return Result.Success;
            var s = tutorial == null || tutFinished ? null : TutStep;
            if (s == null || s.Trigger != "selected" || !World.Buildings.TryResolve(c.Id, out int bs)) return Result.Success;
            ref readonly Building b = ref World.Buildings.items[bs];
            var place = s.Place != null && tutorial.Places.TryGetValue(s.Place, out var p) ? p : null;
            if (s.Kind != null && Content.Tables.Buildings[b.Kind].Name != s.Kind) return Result.Success;
            if ((place != null && !place.Holds(b.Pos)) || !BuiltOn(s, b.Id)) return Result.Success;
            if (s.Light != null && !string.Equals(b.Light.ToString(), s.Light, StringComparison.OrdinalIgnoreCase)) return Result.Success;
            tutSelected = true;
            return Result.Success;
        }

        /// <summary>How far a step's own counted pass is now, or -1 when its pass is not a count.</summary>
        int StepCountNow(TutorialStep s)
        {
            switch (s.Trigger)
            {
                case "itemsArrived": case "itemsMade": case "itemsOut": return tutCounted;
                case "handedToCore": return tutHanded;
                case "heroCarrying": { int item = Content.Tables.Items.Find(s.Item), slot = SlotHolding(item); return slot >= 0 ? slotCount[slot] : 0; }
                case "coreLevel": case "wallEdges": case "buildingPlaced": case "towerFed": case "towerHolding": case "towerCovers": case "towerLinked": return CountNow(s);
                default: return -1;
            }
        }

        /// <summary>How far a counted condition is now (a mission's count): buildings placed, towers fed or holding, wall edges, the core's level.</summary>
        int CountNow(TutorialStep s)
        {
            var place = s.Place != null && tutorial.Places.TryGetValue(s.Place, out var found) ? found : null;
            int item = s.Item != null ? Content.Tables.Items.Find(s.Item) : -1, n = 0;
            var b = World.Buildings;
            switch (s.Trigger)
            {
                case "coreLevel": return hearthfireLevel;
                case "wallEdges":
                    {
                        var w = World.Walls;
                        for (int i = 0; i < w.High; i++)
                            if (w.IsAlive(i) && Content.Tables.Walls[w.items[i].Kind].Name == s.Kind && (place == null || place.Holds((w.items[i].From + w.items[i].To) * 0.5f))) n++;
                        return n;
                    }
            }
            for (int i = 0; i < b.High; i++)
            {
                if (!b.IsAlive(i) || Content.Tables.Buildings[b.items[i].Kind].Name != s.Kind || (place != null && !place.Holds(b.items[i].Pos)) || !BuiltOn(s, b.items[i].Id)) continue;
                ref readonly Building t = ref b.items[i];
                switch (s.Trigger)
                {
                    case "buildingPlaced": n++; break;
                    case "towerFed": if (t.Ammo >= 0) n++; break;
                    // 20 Nov (Yassine via design: a step passes when what it asks is built and connected, not when goods have flowed): a
                    // tower counts when it holds the item, or as soon as a belt or a junction gives into it.
                    case "towerHolding": if (World.Working(i) && (GivenInto(i) || (item < 0 ? t.Ammo >= 0 : (t.Stock != null && t.Stock[item] > 0) || (t.Shots != null && t.Shots[item] > 0)))) n++; break;
                    case "towerCovers": if (World.Working(i)) { if (CoversDefence(t)) n++; else tutWhy = "too_far_from_road"; } break;
                    case "towerLinked": if (World.Working(i) && t.InFromCount > 0) n++; break;
                }
            }
            return n;
        }

        void FillMission(TutorialView v, TutorialStep s)
        {
            var plan = tutorial;
            int i = Math.Min(tutStep, plan.Steps.Count - 1);
            if (i < 0 || s == null) { v.MissionText = null; v.MissionCount = v.MissionTotal = 0; v.MissionItem = null; v.MissionDone = false; return; }
            v.Mission = plan.MissionOf[i];
            // The title is the step's "mission"; a "missions" block may give a key a longer title and a counted condition.
            var m = s.Mission != null && plan.Missions.TryGetValue(s.Mission, out var def) ? def : null;
            v.MissionText = m?.Title ?? s.Mission ?? s.Text;
            bool last = i + 1 >= plan.Steps.Count || plan.MissionOf[i + 1] != v.Mission;
            v.MissionDone = tutDoneTicks > 0 && last;
            v.MissionCount = v.MissionTotal = 0; v.MissionItem = null;
            if (s.Mission == null) return;
            int first = i;
            while (first > 0 && plan.MissionOf[first - 1] == v.Mission) first--;
            if (m?.Count != null) { v.MissionTotal = m.Total > 0 ? m.Total : m.Count.Count; v.MissionCount = Math.Min(v.MissionTotal, CountNow(m.Count)); v.MissionItem = m.Count.Item; }
            else
            {
                // The marked steps ("missionCounts"): how many there are, how many have passed (the current one once it is done).
                for (int k = first; k < plan.Steps.Count && plan.MissionOf[k] == v.Mission; k++)
                    if (plan.Steps[k].MissionCounts) { v.MissionTotal++; if (k < i || (k == i && tutDoneTicks > 0)) v.MissionCount++; }
            }
            // 16 Nov (Yassine: "we should see progress 0 / 3 wood in the base, 1 / 3"): with no count of its own, the mission shows the current
            // step's pass when that asks for a number (3 wood arrived, 2 camps, 6 wall edges), live.
            if (v.MissionTotal == 0 && s.Count >= 2 && StepCountNow(s) is int now && now >= 0) { v.MissionTotal = s.Count; v.MissionCount = Math.Min(s.Count, now); v.MissionItem = s.Item; }
            if (v.MissionDone) v.MissionCount = v.MissionTotal;
        }

        Result DoTutorialEnd(bool apply)
        {
            if (tutorial == null) return Result.Fail("no_tutorial");
            if (!apply) return Result.Success;
            FinishTutorial();
            tutWantsGame = true;
            return Result.Success;
        }

        internal void FillTutorialView(TutorialView v)
        {
            v.Active = tutorial != null && !(opening && tutFinished) && !WaitsForNight;   // an opening leaves the screen once done, and while its night step waits for the night
            if (tutorial == null) return;
            var s = TutStep;
            FillStepView(v, s);
            var h = s?.Helper;
            v.HelperKind = h?.Kind; v.HelperText = h?.Text; v.TouchHelperText = h?.TouchText ?? ""; v.BarKind = h?.Building; v.HelperKey = h?.Key; v.HelperUi = h?.Ui;
            FillHelperSpot(v, h);
        }

        /// <summary>The step itself for the screen: its words, its buttons, what it shows and allows.</summary>
        void FillStepView(TutorialView v, TutorialStep s)
        {
            v.Finished = tutFinished;
            v.WantsRealGame = tutWantsGame;
            v.Steps = tutorial.Steps.Count;
            v.Step = tutStep;
            v.Done = tutDoneTicks > 0;
            v.Say = tutSay;
            v.Stalled = tutStallTicks > tutorial.StallSeconds * SimTime.TicksPerSecond;
            v.Id = s?.Id; v.Text = tutMetAtStart && s?.SkippedText != null ? s.SkippedText : s?.Text; v.Icon = s?.Icon; v.TouchText = s?.TouchText ?? "";
            v.Bar = s?.Bar ?? v.Bar;
            v.Game = tutGame; v.Games = Math.Max(1, Content.Guided.Count);
            v.NextGame = tutNext; v.NextMap = tutNext >= 0 ? Content.Guided[tutNext].Map : null;
            v.GameId = tutorial.Id; v.NextGameId = tutNext >= 0 ? Content.Guided[tutNext].Id : null;
            v.ButtonSkips = Skippable(s) && s.Button == null && tutorial.SkipButton != null;
            v.Button = v.ButtonSkips ? tutorial.SkipButton : s?.Trigger == "buttonPressed" || s?.Button != null ? s.Button ?? "" : "";
            v.Why = s?.Trigger == "towerCovers" ? tutWhy ?? "" : "";
            v.Opening = opening;
            v.SpotsKind = s?.Spots ?? "";
            v.DemoKind = s?.Demo;
            v.DemoLine ??= new List<Vec2>();
            v.DemoLine.Clear();
            if (s?.Demo == "belt") DemoBelt(s, v.DemoLine);
            v.Spots ??= new List<Vec2>(3);
            v.Spots.Clear();
            if (s?.Spots != null) v.Spots.AddRange(SpotsFor(s.Spots, s.SpotsNear != null && tutorial.Places.TryGetValue(s.SpotsNear, out var near) ? near.Pos : Map.Hearthfire));   // 19 Nov night: a skip button on any step that names one
            FillMission(v, s);
            v.MetAtStart = tutMetAtStart;
            v.BeltLine = s?.Helper?.Path != null ? s.Helper.Path.ToArray() : new Vec2[0];
            v.Allow = s?.Allow == null ? new string[0] : Concat(s.Allow, tutorial.AlwaysAllow);
            v.LookAt = s?.Look != null ? LookAtId(s.Look) : 0;
        }

        /// <summary>Where the step's helper points: a line between two places, a place, one of ours, an enemy, or a ghost's spot.</summary>
        void FillHelperSpot(TutorialView v, TutorialHelper h)
        {
            if (h?.From != null && h.To != null && tutorial.Places.ContainsKey(h.From) && tutorial.Places.ContainsKey(h.To))
            {
                v.HasSpot = v.IsLine = true;
                v.From = PlacePos(h.From); v.To = PlacePos(h.To);
                v.Spot = (v.From + v.To) * 0.5f;
                return;
            }
            v.HasPlace = h?.Place != null && tutorial.Places.ContainsKey(h.Place);
            if (v.HasPlace) v.Place = PlacePos(h.Place);
            if (h?.Kind == "arrowToUnit" || h?.Kind == "arrowToBuilding") { HelperSpotOnOurs(v, h); return; }
            if (h?.Kind == "arrowToEnemy") { HelperSpotOnEnemy(v); return; }
            string name = h?.GhostLine ?? h?.GhostAt ?? h?.Place ?? h?.To;
            v.HasSpot = name != null && tutorial.Places.ContainsKey(name);
            if (!v.HasSpot) return;
            var p = tutorial.Places[name];
            v.Spot = PlacePos(name); v.IsLine = p.IsLine; v.From = p.From; v.To = p.To;
        }

        void HelperSpotOnOurs(TutorialView v, TutorialHelper h)
        {
            // 16 Nov (ui: the mage, the gate): the spot is the nearest unit of the helper's "unit" kind, or building or wall of its "building" kind.
            v.HasSpot = v.IsLine = false;
            float best = float.MaxValue;
            void Take(Vec2 at) { float d = Vec2.DistSq(at, Map.Hearthfire); if (d < best) { best = d; v.Spot = at; v.HasSpot = true; } }
            if (h.Kind == "arrowToUnit")
            {
                var u = World.Units;
                for (int i = 0; i < u.High; i++) if (u.IsAlive(i) && Content.Tables.Units[u.Kind[i]].Name == h.Unit) Take(new Vec2(u.x[i], u.y[i]));
            }
            else
            {
                var b = World.Buildings;
                for (int i = 0; i < b.High; i++) if (World.Working(i) && Content.Tables.Buildings[b.items[i].Kind].Name == h.Building) Take(b.items[i].Pos);
                var w = World.Walls;
                for (int i = 0; i < w.High; i++) if (w.IsAlive(i) && Content.Tables.Walls[w.items[i].Kind].Name == h.Building) Take((w.items[i].From + w.items[i].To) * 0.5f);
            }
        }

        void HelperSpotOnEnemy(TutorialView v)
        {
            // 16 Nov (ui, the hero tutorial's "clump" step): the spot is the live enemy nearest the hero, kept fresh; none while none is out.
            var e = World.Enemies;
            float best = float.MaxValue;
            v.HasSpot = v.IsLine = false;
            for (int i = 0; i < e.High; i++)
            {
                if (!e.IsAlive(i) || e.hp[i] <= 0) continue;
                var at = new Vec2(e.x[i], e.y[i]);
                float d = Vec2.DistSq(at, heroPos);
                if (d < best) { best = d; v.Spot = at; v.HasSpot = true; }
            }
        }

        static string[] Concat(string[] a, string[] b)
        {
            var r = new string[a.Length + b.Length];
            a.CopyTo(r, 0); b.CopyTo(r, a.Length);
            return r;
        }

        /// <summary>19 Nov night: this move keeps the building on its own spot (a turn), and it is of this kind (null: any).</summary>
        bool TurnsInPlace(MoveBuilding m, string kind)
        {
            if (!World.Buildings.TryResolve(m.Id, out int s)) return false;
            ref readonly Building b = ref World.Buildings.items[s];
            if (kind != null && Content.Tables.Buildings[b.Kind].Name != kind) return false;
            return Vec2.Dist(b.Pos, m.Pos) < 0.01f;
        }

        /// <summary>
        /// 19 Nov night (ui's demonstration): the line the belt drag lays (RouteBelt, the drag's own) from the step's camp, the one it looks at,
        /// else the camp nearest the fire, to the fire. Nothing when there is no camp or no route.
        /// </summary>
        void DemoBelt(TutorialStep s, List<Vec2> into)
        {
            int camp = s.Look != null ? NewestOf(s.Look) : 0;   // the one just placed (a junction the step asked for), else below: the nearest camp
            if (camp == 0)
            {
                int kind = Content.Tables.FindBuilding("lumber_camp");
                float best = float.MaxValue;
                for (int i = 0; i < World.Buildings.High; i++)
                {
                    if (!World.Working(i) || World.Buildings.items[i].Kind != kind) continue;
                    float d = Vec2.Dist(World.Buildings.items[i].Pos, Map.Hearthfire);
                    if (d < best) { best = d; camp = World.Buildings.items[i].Id; }
                }
            }
            if (camp == 0) return;
            int to = hearthfireId;
            if (s.DemoTo != null) to = int.TryParse(s.DemoTo, out int id) ? id : LookAtId(s.DemoTo);   // 19 Nov night: a kind or a building id
            if (to == 0 || to == camp) return;
            var r = RouteBelt(camp, to);
            if (r.Ok) into.AddRange(r.Points);
        }

        /// <summary>19 Nov night: the standing building of this kind placed last (the highest id), or 0.</summary>
        int NewestOf(string kind)
        {
            var b = World.Buildings;
            int best = 0;
            for (int i = 0; i < b.High; i++)
                if (b.IsAlive(i) && !b.items[i].Wrecked && Content.Tables.Buildings[b.items[i].Kind].Name == kind && b.items[i].Id > best) best = b.items[i].Id;
            return best;
        }

        /// <summary>The first standing building of this kind, by id, or 0.</summary>
        int LookAtId(string kind)
        {
            var b = World.Buildings;
            for (int i = 0; i < b.High; i++) if (b.IsAlive(i) && !b.items[i].Wrecked && Content.Tables.Buildings[b.items[i].Kind].Name == kind) return b.items[i].Id;
            return 0;
        }

        /// <summary>
        /// 12 Nov, the guided start: why this command is refused on the current step (guided_step), or null. A step names kinds of action, never a
        /// spot: place:kind takes that kind wherever the normal game does, belt takes any belt by any route. A step with no allow list gates nothing;
        /// SetSpeed, the tutorial's own commands and every Debug command always pass.
        /// </summary>
        string GuidedRefuses(Command c)
        {
            if (tutorial == null || tutFinished || opening) return null;   // 19 Nov night: an opening gates nothing
            var s = TutStep;
            if (s?.Allow == null) return null;
            string type = c.GetType().Name;
            if (type.StartsWith("Debug") || c is SetSpeed || c is SkipTutorial || c is StartRealGame || c is EndlessPile || c is BeltRuleTwo || c is RulesUp || c is TutorialButton || c is SelectBuilding) return null;
            foreach (var list in new[] { s.Allow, tutorial.AlwaysAllow })
                foreach (var token in list)
                {
                    int colon = token.IndexOf(':');
                    string head = colon < 0 ? token : token.Substring(0, colon), arg = colon < 0 ? null : token.Substring(colon + 1);
                    if (GuidedAllows(c, head, arg) || GuidedAllowsOrder(c, head, arg)) return null;
                }
            return Reasons.GuidedStep;
        }

        /// <summary>One token of a step's allow list against a command: placing, belts, the fire, the hero, a card's buttons.</summary>
        bool GuidedAllows(Command c, string head, string arg)
        {
            switch (head)
            {
                case "place":
                    if (c is PlaceBuilding pb && pb.Kind == arg) return true;
                    if (c is MoveBuilding tm && TurnsInPlace(tm, arg)) return true;   // 19 Nov night (rules 78): what may be placed may be turned where it stands
                    break;
                case "belt": if (c is PlaceBelt || c is PlaceBeltPiece) return true; break;
                case "core": if (arg == "grow" && c is GrowHearthfire) return true; break;
                case "hero":
                    if ((arg == "gather" && c is HeroGather) || (arg == "unload" && c is HeroUnload) || (arg == "load" && c is HeroLoad)
                        || (arg == "move" && (c is HeroMove || c is HeroSteer)) || (arg == "weapon" && c is HeroToggleWeapon) || (arg == "recall" && c is RecallHero)) return true;
                    break;
                case "card":
                    if ((arg == "pause" && c is SetPaused) || (arg == "reinforce" && c is UpgradeBuilding) || (arg == "target" && c is SetTargetRule)) return true;
                    if (arg == "makegate" && c is MakeGate) return true;   // 19 Nov night: the card's Make gate button (ui's token)
                    if (arg == "repair" && c is RepairBuilding) return true;   // the repair step's card:repair: a hurt tower or building is mended by R like a wall (a78a0a2a wrote the token, nothing ever let the command through)
                    if (arg == "turn" && c is MoveBuilding mt && TurnsInPlace(mt, null)) return true;   // 19 Nov night: the card's turn (rules 78)
                    if (arg == "unload" && c is SetUnloaderItem) return true;   // 30 Nov (FTT-521, the tutorial bot): the unloader card's pick
                    break;
            }
            return false;
        }

        /// <summary>The same for walls, gates and orders to units.</summary>
        static bool GuidedAllowsOrder(Command c, string head, string arg)
        {
            switch (head)
            {
                // 16 Nov, the hero tutorial (T0, T1): walls by kind, the hero's weapon and recall, calling and releasing units, focus.
                case "wall": if ((c is PlaceWall pw && pw.Kind == arg) || (arg == "repair" && c is RepairWall) || (arg != null && arg.StartsWith("gate") && c is MakeGate)) return true; break;   // 17 Nov: "wall:repair", the Y tool; 19 Nov night: "wall:gate" now makes a gate from a wall (rules 62)
                case "gate": if (c is MakeGate || c is GateToWall) return true; break;   // 19 Nov night: "gate", make a gate of a wall part (or back)
                case "units": if ((arg == "call" && (c is HeroCallUnits || c is CallUnits)) || (arg == "release" && c is HeroReleaseUnits)) return true; break;
                case "unit": if (arg == "move" && (c is MoveUnits || c is AttackMove)) return true; break;   // 16 Nov: select a unit, then click where it goes
                case "focus": if (c is SetFocus) return true; break;
            }
            return false;
        }

        const string TowerPlace = "towerSpot", TowerKind = "arrow_tower";

        /// <summary>Where a named place is now: towerSpot follows the arrow tower once one stands (the nearest to it), wherever the player put it.</summary>
        internal Vec2 PlacePos(string name)
        {
            var at = tutorial.Places[name].Pos;
            if (name != TowerPlace) return at;
            var b = World.Buildings;
            Vec2 best = at;
            float bd = float.MaxValue;
            for (int i = 0; i < b.High; i++)
            {
                if (!World.Working(i) || Content.Tables.Buildings[b.items[i].Kind].Name != TowerKind) continue;
                float d = Vec2.DistSq(b.items[i].Pos, at);
                if (d < bd) { bd = d; best = b.items[i].Pos; }
            }
            return best;
        }

        /// <summary>In a tutorial with a night: where its enemies come from and their kind, the road the player must see. False otherwise.</summary>
        internal bool TutorialRoad(out Vec2 start, out int kind)
        {
            start = default; kind = -1;
            if (tutorial == null) return false;
            for (int i = 0; i < tutorial.Steps.Count; i++)
            {
                var s = tutorial.Steps[i];
                if (s.Do != "night" || s.ThenFrom == null || !tutorial.Places.TryGetValue(s.ThenFrom, out var from)) continue;
                start = from.Pos;
                kind = Content.Tables.FindEnemy(s.ThenEnemy);
                return true;
            }
            return false;
        }
    }
}
