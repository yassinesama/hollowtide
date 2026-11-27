using System;
using System.Collections.Generic;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // UiGameBridge, part: the once a frame refresh that fills the screens state from the snapshot, and the small lookups it uses.
    public sealed partial class UiGameBridge
    {
        // The ground height at a map point, set by the world (Ground.At), so a thing on a hill is boxed where it is drawn.
        public static Func<float, float, float> GroundAt;
        // Set by the world at boot: which half of a storehouse a ground point is on (FTT-169 for the screens' cursor).
        public static Func<int, Vector2, UiStoreHalf> StoreHalfOf;
        public UiStoreHalf StoreHalfAt(int buildingId, Vector2 ground) => StoreHalfOf?.Invoke(buildingId, ground) ?? UiStoreHalf.None;

        // The sim's IdleReason name ("NoAmmo", "WrongAmmo"...), null when working (11 Nov night, ui's words). Names cached, no string per frame.
        static readonly string[] idleNames = BuildIdleNames();
        static string[] BuildIdleNames() { var n = new string[256]; foreach (Hollowtide.Core.IdleReason r in Enum.GetValues(typeof(Hollowtide.Core.IdleReason))) if (r != Hollowtide.Core.IdleReason.None) n[(byte)r] = r.ToString(); return n; }
        static string IdleName(byte v) => idleNames[v];

        static bool OnScreenIn(Camera cam, Rect box, Vector2 at, float above)
        {
            var p = cam.WorldToScreenPoint(new Vector3(at.x, (GroundAt != null ? GroundAt(at.x, at.y) : 0f) + above, at.y));
            return p.z > 0f && box.Contains(new Vector2(p.x, p.y));
        }

        // Set only while the UI handles a command's answer: a wall line that turned weaker pieces into this
        // material ("plank" or "stone"), and a building spliced onto a belt line (sim f17f0da) that took the place of
        // belt pieces (their refund).
        public static string PlacedUpgrade;
        public static bool PlacedOverBelts;
        // Content's wall kinds are palisade, plank, stone and gate, gate_plank, gate_stone.
        // A wall kind's material from the sim (State.WallMaterial, sim a08df40: "wood", "plank" or "stone"), not from its name's
        // suffix (the sweep of 12 Nov).
        string MaterialOf(string kind) => kind == null ? null : ContentSim?.State.WallMaterial(kind);

        // The UI's node list follows the live nodes: a tree cleared or sprouted changes the set.
        int nodeSig;
        // FTT-311: the picture's card of this building into its garrison fields (GarrisonFill); false for every building without a garrison.
        readonly Dictionary<int, Hollowtide.Game.BuildingCard> cardById = new Dictionary<int, Hollowtide.Game.BuildingCard>();
        int cardsIndexedAt = -1, cardsIndexedCount = -1;
        bool GarrisonOfCard(RenderSnapshot s, int id, int kind, UiBuilding b)
        {
            // The picture's cards are refreshed once a second (CardsTick), so the id index is rebuilt only when they were.
            if (cardsIndexedAt != s.CardsTick || cardsIndexedCount != s.BuildingCards.Count)
            {
                cardById.Clear(); foreach (var c in s.BuildingCards) cardById[c.Id] = c;
                cardsIndexedAt = s.CardsTick; cardsIndexedCount = s.BuildingCards.Count;
            }
            var tables = ContentSim?.Content?.Tables;   // FTT-366: the item this barracks's row says it is fed (its card has none), by its kind
            b.garrisonFedItem = tables != null && kind >= 0 && kind < tables.Buildings.Count ? GarrisonFill.FedItemName(runner.Sim.ItemNames, tables.Buildings[kind].FedItem) : null;
            if (cardById.TryGetValue(id, out var card)) return GarrisonFill.Fill(card, runner.Sim.UnitNames, runner.Sim.ItemNames, b.garrisonLines, b.garrisonToCome, out b.fishLastMinute, out b.fishFeeds, out b.garrisonAlive);
            b.garrisonLines.Clear(); b.garrisonToCome.Clear();
            return false;
        }

        void FillNodes(RenderSnapshot s)
        {
            nodeSig = s.NodeSig; nodeLevel = s.HearthLevel;
            State.nodes.Clear();
            // The core level its ore opens at (content's item level, 11 Nov), 0 once open: refilled when the fire levels up.
            var content = ContentSim?.Content;
            for (int i = 0; i < s.NodeCount; i++)
            {
                int open = 0;
                if (content != null && s.NodeKind[i] != null && content.NodeItem.TryGetValue(s.NodeKind[i], out int item) && item >= 0 && item < content.Tables.ItemLevel.Length)
                {
                    int level = content.Tables.ItemLevel[item];
                    if (level > s.HearthLevel) open = level;
                }
                State.nodes.Add(new UiNode { id = s.NodeId[i], kind = s.NodeKind[i], pos = new Vector2(s.NodeX[i], s.NodeY[i]), radius = s.NodeRadius[i], remaining = s.NodeAmount[i], openLevel = open,
                    // The resource card (sim df9d383): the most it holds, a deposit that never runs out, and the mines digging it of the
                    // most allowed (a tree takes no mine: 0, as State.NodeInfo says).
                    maxRemaining = Mathf.RoundToInt(s.NodeMaxAmount[i]), unlimited = s.NodeUnlimited[i], mines = s.NodeMines[i],
                    mineCap = content != null && s.NodeKind[i] != null && content.NodeCutSeconds.ContainsKey(s.NodeKind[i]) ? 0 : s.NodeMineCap });   // trees: cut down, never mined
            }
        }
        int nodeLevel = -1;

        // 21 Nov (check B1g): which refined item pays for which raw one is the rules' (World.RawItems, RefinedItems); the screens'
        // price words get the pairs once a run, by item name.
        int standInRun = -1;
        void FillRunFacts()
        {
            var cs = ContentSim;
            if (standInRun == runner.RunNumber || cs == null) return;
            standInRun = runner.RunNumber;
            var w = cs.World; var names = cs.State;
            var pairs = new List<(string, string)>();
            for (int i = 0; i < w.RawItems.Length && i < w.RefinedItems.Length; i++) pairs.Add((names.ItemName(w.RawItems[i]), names.ItemName(w.RefinedItems[i])));
            Hollowtide.UI.WoodPay.StandIns(pairs);
            // The node facts the screens ask (trees or not, the item a node gives), from the rules' one reading of nodes.json.
            var c = cs.Content;
            var gives = new List<KeyValuePair<string, string>>();
            foreach (var kv in c.NodeItem) gives.Add(new KeyValuePair<string, string>(kv.Key, c.Tables.Items[kv.Value]));
            Hollowtide.UI.NodePlan.Hand(c.NodeCutSeconds.Keys, gives);
            // 21 Nov (check B1h): what each wall or gate becomes when reinforced: the first kind up its chain (the rules' UpgradeTo) made of
            // stone (the rules' WallMaterial); none for a kind already of stone or whose chain never reaches it.
            var walls = c.Tables.Walls;
            var steps = new List<(string, string)>();
            for (int k = 0; k < walls.Count; k++)
            {
                if (names.WallMaterial(walls[k].Name) == Hollowtide.UI.ContentWords.MaterialStone) continue;
                for (int cur = walls[k].UpgradeTo, guard = 0; cur >= 0 && cur < walls.Count && guard < 16; cur = walls[cur].UpgradeTo, guard++)
                    if (names.WallMaterial(walls[cur].Name) == Hollowtide.UI.ContentWords.MaterialStone) { steps.Add((walls[k].Name, walls[cur].Name)); break; }
            }
            Hollowtide.UI.GroupPlan.StoneSteps(steps);
        }

        // Id to row of the snapshot's site rows, this frame.
        readonly Dictionary<int, int> siteRow = new Dictionary<int, int>();
        bool nodesOnSite;

        void FillSites(RenderSnapshot s)
        {
            var st = State;
            siteRow.Clear();
            st.sites.Clear();
            for (int i = 0; i < s.SiteCount; i++)
            {
                siteRow[s.SiteId[i]] = i;
                st.sites.Add(new UiSite { id = s.SiteId[i], down = s.SiteDown[i], progress = s.SiteProgress[i] });
            }
            // The hero walking changes what is in reach, so an old Too far answer must not stand.
            if (s.BuildRadius > 0f)
            {
                var tile = new Vector2Int(Mathf.FloorToInt(s.HeroX), Mathf.FloorToInt(s.HeroY));
                if (tile != heroSpot) { heroSpot = tile; checks.Stale(); }   // asked again at once, the old answer shown meanwhile (never blanked)
            }
            // The nodes stay put between changes, so they are walked only while a tree is coming down, and once after.
            bool nodes = false;
            for (int i = 0; i < s.SiteCount && !nodes; i++) nodes = s.SiteTree[i];
            if (nodes || nodesOnSite)
                foreach (var n in st.nodes) { Site(n.id, out bool rising, out float up, out float down); n.rising = rising; n.buildProgress = up; n.takeDownProgress = down; }
            nodesOnSite = nodes;
        }
        Vector2Int heroSpot = new Vector2Int(int.MinValue, int.MinValue);

        void Site(int id, out bool rising, out float up, out float down)
        {
            rising = false; up = 1f; down = 0f;
            if (!siteRow.TryGetValue(id, out int i)) return;
            var s = runner.Cur;
            if (s.SiteDown[i]) down = s.SiteProgress[i];
            else if (!s.SiteMend[i]) { rising = true; up = s.SiteProgress[i]; }   // rules 101: a night repair stands; it is not a new frame
        }

        // The hero's build circle, or the Hearthfire's while he is dead, then each outpost that has risen. Empty when the circle is off.
        void FillBuildCircles(RenderSnapshot s)
        {
            var st = State;
            st.buildRadiusTiles = s.BuildRadius;
            st.buildCircles.Clear();
            if (s.BuildRadius <= 0f) return;
            bool dead = s.HeroState == RenderSnapshot.HeroDead;
            st.buildCircles.Add(new UiBuildCircle { pos = new Vector2(s.BuildCentreX, s.BuildCentreY), radius = s.BuildRadius * Hollowtide.Game.GameContent.TileSize });   // the sim's own centre and radius now (sim 84e85c0: the hero, or the Hearthfire while he is dead; 9 tiles at night, 40 by day)
            for (int i = 0; i < s.BuildingCount; i++)
                if (s.BuildingKind[i] == outpostKind && !s.BuildingWrecked[i] && !s.BuildingRising[i])
                    st.buildCircles.Add(new UiBuildCircle { pos = new Vector2(s.BuildingX[i], s.BuildingY[i]), radius = s.OutpostReveal });
        }

        // What finished coming down since the last frame, each with what it gave back: the sim sends one
        // PileAdded per item with the thing's id just before TakeDownDone. Walking back stops at the
        // previous TakeDownDone, because several things can finish in one tick.
        void FillTakenDown(ISimSource sim)
        {
            var list = State.takenDown;
            list.Clear();
            var events = runner.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Type != EventTypes.TakeDownDone) continue;
                var done = new UiTakenDown { id = ev.Id, pos = new Vector2(ev.X, ev.Y), refund = new Dictionary<string, int>() };
                for (int k = i - 1; k >= 0 && events[k].Type != EventTypes.TakeDownDone; k--)
                {
                    var row = events[k];
                    if (row.Type != EventTypes.PileAdded || row.Id != ev.Id) continue;
                    string item = Name(sim.ItemNames, row.Kind);
                    if (item == null) continue;
                    done.refund.TryGetValue(item, out int have);
                    done.refund[item] = have + row.Other;
                }
                list.Add(done);
            }
        }

        // Called once per frame by the Main scene, after the runner took its snapshot for the frame.
        // The UI's per-frame refresh, timed for PerfLog's "ui_bridge" part (14 Nov).
        public void Refresh()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try { RefreshNow(); FillPerf(); }
            finally { PerfLog.Add(PerfLog.Part.UiBridge, System.Diagnostics.Stopwatch.GetTimestamp() - t0); }
        }

        // ui's perf panel (ui 1be819b): PerfLog's latest 5 s sample.
        void FillPerf()
        {
            var l = PerfLog.Latest; var p = State.perf;
            if (p == null) return;
            p.frameMs = l.FrameMs; p.frameP95Ms = l.FrameP95Ms; p.frameWorstMs = l.FrameWorstMs; p.fps = l.Fps;
            p.simStepMs = l.SimStepMs; p.simWorstMs = l.SimWorstMs; p.behindTicks = l.BehindTicks;
            p.monoHeapMb = l.MonoHeapMb; p.rssMb = l.RssMb; p.cpuPercent = l.CpuPercent;
            p.beltItems = l.BeltItems; p.enemies = l.Enemies; p.instances = l.Instances; p.slowest = l.Slowest;
        }

        // 17 Nov, the fault banner (ui b943ccdc): the runner's last fault in the UI's words; the same UiFault while it is the same fault.
        SimRunner.Fault faultShown; UiFault faultUi;
        void FillFault()
        {
            var f = SimRunner.Last;
            if (f == null) { State.fault = null; faultShown = null; return; }
            if (f != faultShown) { faultShown = f; faultUi = new UiFault { what = f.What, goesOn = f.GoesOn, reported = f.Reported, tick = f.Tick, at = f.At }; }
            State.fault = faultUi;
        }

        // "Back to the last dusk": the newest kept dusk of this game, gone to like the live link's goto_night, then the sim ticks again.
        public void RestoreLastDusk(Action<UiResult> done = null)
        {
            var kept = NightTrialsView.Now.KeptDusks;
            if (kept == null || kept.Count == 0) { done?.Invoke(UiResult.No("no_dusk_kept")); return; }
            int n = kept[0]; foreach (var k in kept) if (k > n) n = k;
            if (runner.Stopped) runner.Resume();
            runner.Ask(() => runner.Sim is RealSim real && real.Sim != null ? (object)real.Sim.Apply(new Hollowtide.Game.GotoNight(n, null, 0)) : null,
                res =>
                {
                    if (res is Hollowtide.Game.Result x && x.Ok) { SimRunner.ClearFault(); runner.SetSpeed(Mathf.Max(1, runner.Speed)); done?.Invoke(new UiResult { ok = true }); }
                    else done?.Invoke(UiResult.No(res is Hollowtide.Game.Result y ? y.Reason : "no_game"));
                });
        }

        void RefreshNow()
        {
            if (leaveDue != null && Time.realtimeSinceStartup >= leaveBy) leaveDue();
            PollContinue();
            PollReveal();
            FillFault();
            CountPlay();
            if (Catalog != null && runner.Cur != null) Catalog.heroBoostRadius = runner.Cur.HeroAuraRadius;
            FillLaid();
            FillAdvice();
            FillRunFacts();
            var s = runner.Cur;
            if (s != null && TutorialRun && s.TutWantsRealGame) StartGame("play");
            if (s != null && s.NodeSig != 0 && (s.NodeSig != nodeSig || s.HearthLevel != nodeLevel)) FillNodes(s);
            var sim = runner.Sim;
            var st = State;
            FillTakenDown(sim);
            FillSites(s);
            if (s != null) FillAlerts(s, sim);
            FillArrived(sim);
            FillClock(s, st);
            FillFireAndTutorial(s, sim, st);
            FillHero(s, sim, st);
            FillNextNight(s, sim, st);
            FillMinimap(s, sim);
            FillRange(s, sim);
            st.mapName = mapLabel ??= sim.Map.Name + BuildStamp() + (LastMapError != null ? " (" + LastMapError + ")" : "");
            FillHeroAndFireNow(s, st);
            FillBuildings(s, sim, st);
            FillRifts(s, sim, st);
            FillBelts(s, st);
            FillEnemies(s, sim, st);
            FillWalls(s, sim, st);
            FillUnits(s, sim, st);
            // The ember tree: embers to spend and what is bought, as the sim last copied them.
            st.embers = s.Embers;
            if (st.researched.Count != s.Researched.Count) { st.researched.Clear(); st.researched.AddRange(s.Researched); }
        }

        // The parts of the once a frame refresh, each one thing the screens read, in the order RefreshNow calls them.
        void FillLaid()
        {
            // sim 842ef9e6 (ui's door marks while laying a belt): the base's door tiles, the middle of each door's outer edge.
            if (runner.Cur != null && State.doors != null)
            {
                var dc = runner.Cur;
                if (State.doors.Count != dc.DoorCount) { State.doors.Clear(); for (int d = 0; d < dc.DoorCount; d++) State.doors.Add(new UiDoor()); }
                for (int d = 0; d < dc.DoorCount; d++) { State.doors[d].pos = new Vector2(dc.DoorX[d], dc.DoorY[d]); State.doors[d].side = dc.DoorSide[d]; State.doors[d].building = dc.DoorBuilding[d]; }
            }
            // 18 Nov (ui 12010e84): the laid trap rows, for their facing arrows while a trap is in hand. Facing and turning wait on sim's
            // trap facing (-1 and false until then).
            if (runner.Cur != null && State.traps != null)
            {
                var tc = runner.Cur;
                var trapKinds = SimTables?.Traps;
                while (State.traps.Count > tc.TrapCount) State.traps.RemoveAt(State.traps.Count - 1);
                while (State.traps.Count < tc.TrapCount) State.traps.Add(new UiTrap());
                for (int i = 0; i < tc.TrapCount; i++)
                {
                    var tr = State.traps[i]; int k = tc.TrapKind[i];
                    tr.id = tc.TrapId[i];
                    tr.kind = trapKinds != null && k >= 0 && k < trapKinds.Count ? trapKinds[k].Name : null;
                    tr.from = new Vector2(tc.TrapFromX[i], tc.TrapFromY[i]); tr.to = new Vector2(tc.TrapToX[i], tc.TrapToY[i]);
                    tr.charges = tc.TrapCharges[i]; tr.maxCharges = tc.TrapChargesMax[i];
                    tr.facing = tc.TrapFacing[i]; tr.canTurn = false;   // sim e56ecf30; no turn command yet
                }
            }
            // 18 Nov (sim 7783134f, ui 4c0df269): the wall ruins, clickable to restore or take away.
            if (runner.Cur != null && State.wallRuins != null)
            {
                var rc = runner.Cur;
                while (State.wallRuins.Count > rc.RuinCount) State.wallRuins.RemoveAt(State.wallRuins.Count - 1);
                while (State.wallRuins.Count < rc.RuinCount) State.wallRuins.Add(new UiWallRuin());
                var ruinKinds = runner.Sim.WallNames;
                for (int i = 0; i < rc.RuinCount; i++)
                {
                    var wr = State.wallRuins[i]; int k = rc.RuinKind[i];
                    wr.id = rc.RuinId[i];
                    wr.kind = ruinKinds != null && k >= 0 && k < ruinKinds.Count ? ruinKinds[k] : null;
                    wr.from = new Vector2(rc.RuinFromX[i], rc.RuinFromY[i]); wr.to = new Vector2(rc.RuinToX[i], rc.RuinToY[i]);
                }
            }
        }

        void FillAdvice()
        {
            // 18 Nov (sim 1936d193): advice the sim fired this frame (AdviceFired), the last one shown.
            foreach (var ev in runner.Events)
            {
                if (ev.Type == (int)Hollowtide.Game.EventType.RiftWoke)
                {
                    // ui 3c899471: the rift that woke, on the red warning plate, Find on the rift. The line from advice.json's
                    // "rift_woke" row when content writes one ({side} filled by the UI), else plain words.
                    string wside = ev.Kind == 0 ? "north" : ev.Kind == 1 ? "east" : ev.Kind == 2 ? "south" : ev.Kind == 3 ? "west" : null;
                    ShowAdvice("rift_woke", wside, runner.Cur != null ? runner.Cur.Tick : 0, new Vector2(ev.X, ev.Y));
                    if (State.advice != null) { State.advice.warning = true; if (State.advice.line == "rift_woke") State.advice.line = "The {side} rift has woken. Monsters will come from it tonight."; }
                    continue;
                }
                if (ev.Type != (int)Hollowtide.Game.EventType.AdviceFired) continue;
                // sim 779b2307, rules 57: the Id indexes the running sim's own list (advice.json's ids), not the fixed one.
                var ids = runner.Sim is RealSim rsim && rsim.Sim != null ? rsim.Sim.AdviceIdList : null;
                string aid = ids != null && ev.Id >= 0 && ev.Id < ids.Count ? ids[ev.Id] : null;
                string side = ev.Kind == 0 ? "north" : ev.Kind == 1 ? "east" : ev.Kind == 2 ? "south" : ev.Kind == 3 ? "west" : null;
                var hearthAt = runner.Cur != null ? new Vector2(runner.Cur.HearthX, runner.Cur.HearthY) : new Vector2(float.NaN, float.NaN);
                var place = new Vector2(ev.X, ev.Y);
                ShowAdvice(aid, side, runner.Cur != null ? runner.Cur.Tick : 0, Vector2.Distance(place, hearthAt) > 0.5f ? place : (Vector2?)null);
            }
        }

        void FillArrived(ISimSource sim)
        {
            // What came in by belt lately, per building (storehouses show it; items, each once).
            foreach (var ev in runner.Events)
                if (ev.Type == EventTypes.ItemArrived)
                {
                    if (!arrived.TryGetValue(ev.Id, out var list)) arrived[ev.Id] = list = new List<(string, float)>();
                    list.RemoveAll(x => Time.time - x.Item2 > ArrivingSeconds);
                    var item = Name(sim.ItemNames, ev.Kind);
                    if (item != null) list.Add((item, Time.time));
                }
        }

        void FillClock(RenderSnapshot s, UiState st)
        {
            st.clock.day = s.Day;
            st.clock.dayHeld = s.DayHeld;   // sim 2eda74b2: day 1 held by the opening, no clock (ui ffc59fbb)
            st.clock.phase = (UiPhase)s.Phase;
            st.clock.secondsLeftInPhase = s.SecondsLeftInPhase;
            st.endlessPile = s.EndlessPile;
            // 16 Nov, night trials (sim da11eec, ui 0b0c61e): copied twice a second off the sim's thread (NightTrialsView); a new result
            // is a new object, since ui's end of night panel opens on that change.
            var nt = NightTrialsView.Now;
            st.attempt = nt.Attempt; st.nightTrialsOn = nt.On; st.canRetryNight = nt.CanRetry; st.waitingRetry = nt.Waiting;
            // The abbey without end (sim a6de28c): nights survived, and the run's score for the end screen (a new object when it changes).
            st.nightsSurvived = nt.NightsSurvived;
            // Sim f0ec112 (ui 97fafc5): the night strip's live numbers.
            st.nightEnemiesLeft = nt.EnemiesLeft; st.dayAttackLeft = nt.DayAttackLeft; st.nightCapSecondsLeft = nt.CapSecondsLeft;
            st.daySize = nt.DaySize; st.nightSize = nt.NightSize;
            st.walkingToBuild = nt.WalkingToBuild; st.buildQueue = nt.BuildQueue;   // sim 338ab6d, ui c0b10c4: the copy is a new list each poll
            // ui's list is rebuilt only when the jobs change (counts or count of jobs), so the strip does not churn every half second.
            if (st.toCome.Count != nt.ToCome.Count) { st.toCome.Clear(); foreach (var _ in nt.ToCome) st.toCome.Add(new UiComing()); }
            for (int i = 0; i < nt.ToCome.Count; i++) { var j = nt.ToCome[i]; var cm = st.toCome[i]; cm.rift = j.rift; cm.kind = j.kind; cm.count = j.count; cm.seconds = j.seconds; }
            if (!nt.HasScore) st.score = null;
            else if (st.score == null || st.score.nightsSurvived != nt.ScoreNights || st.score.won != nt.ScoreWon)
                st.score = new UiRunScore { nightsSurvived = nt.ScoreNights, secondsInLastNight = nt.ScoreSeconds, fireHpAtLastDawn = nt.ScoreFireHp, won = nt.ScoreWon,
                    cause = nt.ScoreCause, killed = nt.ScoreKilled, built = nt.ScoreBuilt, secondsPlayed = nt.ScorePlayed };
            if (nt.ResultNight < 0) st.nightResult = null;
            else if (st.nightResult == null || st.nightResult.night != nt.ResultNight || st.nightResult.attempt != nt.ResultAttempt || st.nightResult.lost != nt.ResultLost)
                st.nightResult = new UiNightResult
                {
                    night = nt.ResultNight, attempt = nt.ResultAttempt, lost = nt.ResultLost, seconds = nt.Seconds, fireHpLost = nt.FireHpLost, fireHpMax = nt.FireHpMax,
                    killsBy = new Dictionary<string, int>(nt.KillsBy), through = new Dictionary<string, int>(nt.Through),
                    heroDeaths = nt.HeroDeaths, wallsLost = nt.WallsLost, buildingsLost = nt.BuildingsLost,
                    damageBy = new Dictionary<string, int>(nt.DamageBy), damageTotal = nt.DamageTotal, hitsBlocked = nt.HitsBlocked,   // sim 2ebb3e5
                    endedBy = nt.EndedBy, leftAtEnd = new Dictionary<string, int>(nt.LeftAtEnd),   // sim f0ec112
                    damageTakenFire = nt.DamageTakenFire, damageTakenWalls = nt.DamageTakenWalls, damageTakenBuildings = nt.DamageTakenBuildings, damageTakenUnits = nt.DamageTakenUnits,
                };
            st.clock.seasonName = s.SeasonName; st.clock.seasonCount = s.SeasonCount; st.clock.nightCount = s.NightsInRun;
            // The runner's pace, not the snapshot's: a pause stops the ticks, so the sim's own speed would
            // keep saying 1x for the whole pause (the 8 Nov "stall"). So Space after a pause sends play.
            st.clock.speed = runner.Speed;
            st.result = (UiRunResult)s.Outcome;
        }

        void FillFireAndTutorial(RenderSnapshot s, ISimSource sim, UiState st)
        {
            var names = sim.ItemNames;
            for (int i = 0; i < names.Count && i < s.Pile.Length; i++) if (!RetiredItems.Contains(names[i])) st.pile[names[i]] = s.Pile[i];   // 15 Nov: a retired item (plank) never reaches the pile strip or menu

            st.hearthfire.id = s.HearthId;
            st.hearthfire.unitCap = s.HearthUnitCap;
            FillBuildCaps(st);
            st.hearthfire.lightRadius = s.HearthReveal;
            st.spawnBatchSeconds = Mathf.RoundToInt(s.SpawnBatchSeconds);
            var tut = st.tutorial;
            tut.active = s.TutActive; tut.done = s.TutDone; tut.stalled = s.TutStalled; tut.finished = s.TutFinished; tut.wantsRealGame = s.TutWantsRealGame; tut.hasSpot = s.TutHasSpot; tut.isLine = s.TutIsLine;
            tut.step = s.TutStep; tut.steps = s.TutSteps; tut.text = s.TutText; tut.say = s.TutSay; tut.helperText = s.TutHelperText; tut.touchText = s.TutTouchText; tut.helperTouchText = s.TutTouchHelperText; tut.barKind = s.TutBarKind; tut.helperKind = s.TutHelperKind; tut.helperKey = s.TutHelperKey; tut.helperUi = s.TutHelperUi; tut.hasPlace = NightTrialsView.Now.TutHasPlace; tut.place = new Vector2(NightTrialsView.Now.TutPlaceX, NightTrialsView.Now.TutPlaceY);   // sim 19c584d   // 16 Nov, the hero tutorial's keycaps and arrows (sim bacb9c1)
            tut.bar.Clear();
            if (s.TutBar != null) tut.bar.AddRange(s.TutBar);
            tut.spot = new Vector2(s.TutSpotX, s.TutSpotY); tut.from = new Vector2(s.TutFromX, s.TutFromY); tut.to = new Vector2(s.TutToX, s.TutToY);
            // The guided start (sim 425fc3f).
            tut.allow.Clear();
            if (s.TutAllow != null) tut.allow.AddRange(s.TutAllow);
            tut.lookAt = s.TutLookAt; tut.tiles = s.TutTiles; tut.button = s.TutButton ?? ""; tut.why = s.TutWhy ?? "";   // sim 6dcccc89: "too_far_from_road" on a towerCovers step (ui dc9f0709)
            tut.spots.Clear(); foreach (var sp in s.TutSpots) tut.spots.Add(new Vector2(sp.x, sp.y));
            tut.spotsKind = string.IsNullOrEmpty(s.TutSpotsKind) ? null : s.TutSpotsKind; tut.opening = s.TutOpening;
            tut.demoKind = string.IsNullOrEmpty(s.TutDemoKind) ? null : s.TutDemoKind;   // sim a1f329fe: the step's demonstration (ui 92eed6ef)
            tut.demoLine.Clear(); foreach (var dp in s.TutDemoLine) tut.demoLine.Add(new Vector2(dp.x, dp.y));   // sim 2eda74b2: up to 3 places the step suggests (ui cf9f6373)
            tut.game = s.TutGame; tut.games = s.TutGames; tut.nextGame = s.TutNextGame;
            tut.gameId = s.TutGameId; tut.nextGameId = s.TutNextGameId; tut.nextMap = s.TutNextMap;
            tut.beltLine.Clear(); foreach (var p in s.TutBeltLine) tut.beltLine.Add(new Vector2(p.x, p.y));
            tut.mission = s.TutMission; tut.missionText = s.TutMissionText; tut.missionCount = s.TutMissionCount; tut.missionTotal = s.TutMissionTotal; tut.missionDone = s.TutMissionDone;
            // The sim holds each step on screen for stepShowSeconds itself (sim ffb616d): the screen adds no hold of its own.
            tut.missionMinShow = 0f;
            st.hearthfire.bill.Clear();
            for (int i = 0; i < s.BillCount; i++) st.hearthfire.bill.Add(new UiBillLine { item = Name(sim.ItemNames, s.BillItem[i]), count = s.BillAsked[i], delivered = s.BillDelivered[i] });   // 15 Nov: planks retired, fromPlanks no longer set
            st.hearthfire.nextUnitCap = 0;
            var growing = ContentSim;
            if (growing != null)
                foreach (var level in growing.Content.HearthfireLevels)
                    if (level.Level == s.HearthLevel + 1) st.hearthfire.nextUnitCap = level.UnitCap;
            st.hearthfire.pos = new Vector2(s.HearthX, s.HearthY);
            st.hearthfire.hp = s.HearthHp; st.hearthfire.maxHp = s.HearthMaxHp;
        }

        void FillHero(RenderSnapshot s, ISimSource sim, UiState st)
        {
            var names = sim.ItemNames;
            var h = st.hero;
            h.pos = new Vector2(s.HeroX, s.HeroY);
            h.id = s.HeroId;   // his unit id, for MoveUnits, AttackTarget and AttackMove
            st.waveMultiplier = s.WaveMultiplier;
            h.hasMoveTo = s.HeroHasMoveTo; h.moveTo = new Vector2(s.HeroMoveToX, s.HeroMoveToY);
            // 19 Nov night (ui: "1 / 1" on his card): points, not a share; his max from content (sim State.Hero.MaxHp = content's hero hp).
            float heroMax = ContentSim?.Content.Hero.Hp ?? 0f;
            if (heroMax > 0f) { h.maxHp = heroMax; h.hp = s.HeroHp01 * heroMax; } else { h.hp = s.HeroHp01; h.maxHp = 1; }
            h.range = s.HeroRange;   // sim 1fe0c79: his reach with the weapon in hand (ui's ring)
            // A recall counting down (sim bd7170c), and "lost" when he cannot be shown: a position that is no number or off the map.
            h.recallIn = s.HeroRecallIn; h.healing = s.HeroHealing; h.focus = s.HeroFocus;
            h.lost = float.IsNaN(s.HeroX) || float.IsNaN(s.HeroY) || float.IsInfinity(s.HeroX) || float.IsInfinity(s.HeroY)
                || (runner.Sim != null && runner.Sim.Map.Width > 0 && (Mathf.Abs(s.HeroX) > runner.Sim.Map.Width / 2f + 1f || Mathf.Abs(s.HeroY) > runner.Sim.Map.Height / 2f + 1f));
            h.weapon = (UiWeapon)s.HeroWeapon;
            h.stackItem = s.HeroStackCount > 0 ? Name(names, s.HeroStackItem) : null;
            h.stackCount = s.HeroStackCount;
            h.stackMax = s.HeroStackMax;
            h.stackItem = s.HeroStackCountA > 0 ? Name(names, s.HeroStackItemA) : null; h.stackCount = s.HeroStackCountA;
            h.stackItem2 = s.HeroStackCountB > 0 ? Name(names, s.HeroStackItemB) : null; h.stackCount2 = s.HeroStackCountB;
        }

        void FillNextNight(RenderSnapshot s, ISimSource sim, UiState st)
        {
            st.spawnRates.Clear();
            for (int i = 0; i < sim.EnemyNames.Count && i < s.SpawnRates.Length; i++) st.spawnRates[sim.EnemyNames[i]] = s.SpawnRates[i];
            st.endlessPerMinute = s.EndlessPerMinute;
            st.mapId = runner.MapName.StartsWith("maps/") ? runner.MapName.Substring(5) : runner.MapName;
            st.resumedOld = SaveSlot.ResumeDiffers;
            while (st.nextNight.Count > s.NightCount) st.nextNight.RemoveAt(st.nextNight.Count - 1);
            while (st.nextNight.Count < s.NightCount) st.nextNight.Add(new UiNightGroup());
            for (int i = 0; i < s.NightCount; i++)
            {
                var g = st.nextNight[i];
                int swarms = Math.Max(1, s.NightGroups[i]);
                g.enemy = s.NightKind[i]; g.swarms = swarms; g.count = s.NightTotal[i] / swarms; g.secondsApart = s.NightSecondsApart[i];
            }
        }

        void FillHeroAndFireNow(RenderSnapshot s, UiState st)
        {
            var h = st.hero;
            h.dead = s.HeroState == RenderSnapshot.HeroDead;
            h.idle = RenderSnapshot.HeroIdleName(s.HeroIdle);   // why he stopped gathering, "" while he works (sim bd47290)
            h.respawnIn = s.HeroRespawnIn;
            h.leadingUnits = s.HeroLeading;
            st.hearthfire.level = s.HearthLevel;
            st.hearthfire.lit = s.HearthLit;
            st.hearthfire.light = (UiLight)s.HearthLight; st.hearthfire.lightReason = LightReasonName(s.HearthLightReason);
        }

        void FillBuildings(RenderSnapshot s, ISimSource sim, UiState st)
        {
            var names = sim.ItemNames;
            // Buildings. Forks are gone (7 Nov): the junction is a building like any other.
            int total = s.BuildingCount;
            while (st.buildings.Count < total) st.buildings.Add(new UiBuilding());
            if (st.buildings.Count > total) st.buildings.RemoveRange(total, st.buildings.Count - total);
            for (int i = 0; i < s.BuildingCount; i++)
            {
                var b = st.buildings[i];
                b.id = s.BuildingId[i];
                b.kind = Name(sim.BuildingNames, s.BuildingKind[i]);
                b.pos = new Vector2(s.BuildingX[i], s.BuildingY[i]);
                b.reach = s.BuildingReach[i];   // sim 1fe0c79, ui 6546629
                b.rotation = s.BuildingRotation[i];
                b.maxHp = s.BuildingMaxHp[i] > 0 ? s.BuildingMaxHp[i] : 1f; b.hp = s.BuildingHp01[i] * b.maxHp;
                b.targetRule = RuleOf(s.BuildingRule[i]);
                // A tower with no shot left in any ammo line (design, 10 Nov: towers starving). Same rule as the
                // world's TowerDry hook: a wreck or a frame still rising is never dry.
                b.dry = s.BuildingShowsAmmo[i] && !s.BuildingWrecked[i] && !s.BuildingRising[i] && s.BuildingAmmoFraction[i] <= 0f;   // sim's AmmoFraction (639358a)
                b.hasRally = s.BuildingRallyX[i] != 0f || s.BuildingRallyY[i] != 0f;
                b.rally = new Vector2(s.BuildingRallyX[i], s.BuildingRallyY[i]);
                b.hasHopper = s.BuildingHopperMax[i] > 0;
                b.hopper.count = s.BuildingHopper[i];
                b.hopper.item = s.BuildingHopper[i] > 0 ? Name(names, s.BuildingHopperItem[i]) : null;
                b.fedPercent = s.BuildingFed[i];
                b.wrecked = s.BuildingWrecked[i];
                b.garrison = GarrisonOfCard(s, b.id, s.BuildingKind[i], b);   // FTT-311: a garrison barracks's lines, fish and what is still to come, from the picture's card
                b.stall = RenderSnapshot.StallName(s.BuildingStall[i]);
                b.holdFire = s.BuildingHoldFire[i] == 1 ? "OnlyImmune" : s.BuildingHoldFire[i] == 2 ? "TooClose" : null;   // ui's words (11 Nov)
                b.idle = IdleName(s.BuildingIdle[i]);
                b.focus = s.BuildingFocus[i];
                b.paused = s.BuildingPaused[i];   // the card's Pause or Resume (sim bd7170c)
                b.light = (UiLight)s.BuildingLight[i]; b.lightReason = LightReasonName(s.BuildingLightReason[i]);
                b.pickedItem = Name(names, s.BuildingUnloaderItem[i]);
                b.lastAmmo = Name(names, s.BuildingLastShot[i]);
                int hn = s.HopperN[i], hb = i * RenderSnapshot.MaxHoppers;
                while (b.moreHoppers.Count < Math.Max(0, hn - 1)) b.moreHoppers.Add(new UiHopper());
                if (b.moreHoppers.Count > Math.Max(0, hn - 1)) b.moreHoppers.RemoveRange(Math.Max(0, hn - 1), b.moreHoppers.Count - Math.Max(0, hn - 1));
                for (int hi = 1; hi < hn; hi++)
                {
                    var mh = b.moreHoppers[hi - 1];
                    mh.item = Name(names, s.HopperItem[hb + hi]); mh.count = s.HopperCount[hb + hi]; mh.max = s.BuildingHopperMax[i] > 0 ? s.BuildingHopperMax[i] : 10;
                }
                if (hn > 0) { b.hasHopper = true; b.hopper.item = Name(names, s.HopperItem[hb]); b.hopper.count = s.HopperCount[hb]; }
                b.accepts.Clear();
                if (b.kind != null) AddFeeds(b.kind, b.accepts);
                b.arriving.Clear();
                if (arrived.TryGetValue(b.id, out var came))
                    foreach (var (item, at) in came) if (Time.time - at < ArrivingSeconds && !b.arriving.Contains(item)) b.arriving.Add(item);
                b.hopper.max = s.BuildingHopperMax[i];
                b.stone = s.BuildingStone[i];
                b.showsAmmo = ShowsAmmo(b.kind, s.BuildingShowsAmmo[i]);   // towers only (AmmoRule, 13 Nov: the kiln said "nothing to fire")
                b.ammo.Clear();
                for (int k = 0; k < s.BuildingAmmoCount[i]; k++)
                {
                    int at = i * RenderSnapshot.MaxAmmo + k;
                    b.ammo.Add(new UiAmmoLine { item = Name(sim.ItemNames, s.BuildingAmmoItem[at]), shots = s.BuildingAmmoShots[at], maxShots = s.BuildingAmmoMaxShots[at] });
                }
                // 17 Nov (sim 2a5a84f5, ui c345db98): the tower's level, 1 wood, 2 stone, 3 iron; the next level's price, none at 3.
                b.level = Mathf.Max(1, s.BuildingLevel[i]);
                b.tier = s.BuildingTier[i]; b.tierMax = s.BuildingTierMax[i];
                b.chosenAmmo = Name(runner.Sim.ItemNames, s.BuildingChosenAmmo[i]);   // the Range's ammo picker (sim 33b4812a)   // 19 Nov (ui e773f118): the tower's tiers and what the next one gives
                b.nextRateScale = s.BuildingNextRateScale[i]; b.nextDamageScale = s.BuildingNextDamageScale[i]; b.nextHp = s.BuildingNextHp[i];
                if (s.BuildingLevel[i] >= 1) b.stone = b.level >= 2;
                // The belt blocks (sim 627ca758, ui eea03fd3).
                b.gateOpen = s.BuildingGateOpen[i];
                int fi = s.BuildingFilterItem[i];
                b.filterItem = fi >= 0 ? Name(sim.ItemNames, fi) : null;
                b.filterSide = s.BuildingFilterSide[i];   // -1 for a block that is no filter: the snapshot reads the kind's own flag
                b.signalOn = s.BuildingSignalOn[i];
                b.outLinked = s.BuildingOutLinked[i];     // 18 Nov (sim 16425442, ui dd44877e): a gate or filter whose front leads nowhere
                b.watchesBelt = s.BuildingWatchesBelt[i]; // a watcher with no belt in front of it
                b.endBeside = s.BuildingEndBeside[i];      // sim 07c32a9d: an open belt end beside it runs along it, feeding nothing
                b.heroBoosted = s.BuildingHeroBoosted[i];   // ui d397b602, sim 7bdecaac: inside the hero's ring, firing faster
                if (b.heroBoosted && Catalog != null) Catalog.heroBoostPct = s.BuildingHeroBoost[i] * 100f;   // the level decides; the old stone flag must not make a fresh tower read as stone (22:42 build: iron offered first)

                b.progress = s.BuildingProgress[i];
                Site(b.id, out b.rising, out b.buildProgress, out b.takeDownProgress);
            }
        }

        void FillRifts(RenderSnapshot s, ISimSource sim, UiState st)
        {
            // Rifts: open, seen and tonight's wave, live; every rift closed is the other way to win.
            int closed = 0;
            for (int r = 0; r < st.rifts.Count && r < s.RiftCount; r++)
            {
                var rift = st.rifts[r];
                rift.open = s.RiftOpen[r] && !s.RiftDormant[r]; rift.visible = s.RiftVisible[r];   // ui 3c899471: a sleeping rift draws dim on the minimap
                rift.side = r < s.RiftSide.Length ? s.RiftSide[r] : -1;   // sim e56ecf30: the side it attacks (0 n, 1 e, 2 s, 3 w, -1 unknown)
                rift.nextWave.Clear();
                foreach (var (enemy, count) in s.RiftWave[r]) rift.nextWave.Add(new UiWaveEntry { enemyKind = Name(sim.EnemyNames, enemy), count = count });
                if (!rift.open) closed++;
            }
            st.allRiftsClosed = s.RiftCount > 0 && closed == s.RiftCount;
            // The rifts that attack tonight (ui's ids, index plus 1): the sim's chosen one when it says, else every open
            // rift with a wave written for tonight (two on a boss night). The world's rift glow reads the same rule.
            st.wakingRifts.Clear();
            for (int r = 0; r < st.rifts.Count && r < s.RiftCount; r++)
                if (s.RiftChosen >= 0 ? r == s.RiftChosen : s.RiftOpen[r] && s.RiftWave[r].Count > 0) st.wakingRifts.Add(r + 1);
            // Outposts: the buildings of that kind, with how far they see.
            st.outposts.Clear();
            for (int i = 0; i < s.BuildingCount; i++)
                if (s.BuildingKind[i] == outpostKind && !s.BuildingWrecked[i])
                    st.outposts.Add(new UiOutpost { id = s.BuildingId[i], pos = new Vector2(s.BuildingX[i], s.BuildingY[i]), radius = s.OutpostSees });
            FillBuildCircles(s);
        }

        void FillBelts(RenderSnapshot s, UiState st)
        {
            while (st.belts.Count < s.BeltCount) st.belts.Add(new UiBelt());
            if (st.belts.Count > s.BeltCount) st.belts.RemoveRange(s.BeltCount, st.belts.Count - s.BeltCount);
            for (int i = 0; i < s.BeltCount; i++)
            {
                st.belts[i].id = s.BeltId[i];   // the sim's id: Take down sends Remove with it
                st.belts[i].from = new Vector2(s.BeltFromX[i], s.BeltFromY[i]);
                st.belts[i].to = new Vector2(s.BeltToX[i], s.BeltToY[i]);
                st.belts[i].deadEnd = s.BeltDeadEnd[i]; st.belts[i].endRefused = s.BeltEndRefused[i];   // sim d0aa6af: its end touches a building that does not take what comes (ui 8af25f0)
                st.belts[i].bridge = s.BeltBridge[i];
                st.belts[i].tier = s.BeltTier[i];   // the step it has taken up the belt's ladder (rules 131, sim d8715948)
                Site(st.belts[i].id, out st.belts[i].rising, out st.belts[i].buildProgress, out st.belts[i].takeDownProgress);
            }
        }

        void FillEnemies(RenderSnapshot s, ISimSource sim, UiState st)
        {
            // Only what the fog shows reaches the UI, so no health bar, alarm or name can appear over a
            // body the world does not draw (the same fog bytes the world renderers test).
            int n = 0;
            var e = s.Enemies;
            for (int i = 0; i < e.High && n < st.enemies.Length; i++)
            {
                if (!e.Alive[i] || !s.Visible(e.X[i], e.Y[i])) continue;
                st.enemies[n].id = (e.Generation[i] << 20) | (1 << 16) | i;   // the sim's id layout: generation, kind 1 (enemy), slot
                st.enemies[n].kind = Name(sim.EnemyNames, e.Kind[i]);
                st.enemies[n].pos = new Vector2(e.X[i], e.Y[i]);
                st.enemies[n].range = e.Range[i];
                st.enemies[n].maxHp = e.MaxHp[i] > 0 ? e.MaxHp[i] : 1f;
                st.enemies[n].hp = e.Hp01[i] * st.enemies[n].maxHp;
                n++;
            }
            st.enemyCount = n;

            // The necromancer holding the night (sim b789bea): set while he lives, fog or not, so the bar can lead the
            // player to him; nightHeld once the night's time is up and dawn waits on him. His next summons from sim f7ec370.
            st.nightHeld = s.NightHeld;
            int hs = s.HolderSlot;
            if (hs >= 0 && hs < e.High && e.Alive[hs])
            {
                var ho = st.holder ?? (holderKept ??= new UiNightHolder());
                ho.enemyId = (e.Generation[hs] << 20) | (1 << 16) | hs;
                ho.kind = Name(sim.EnemyNames, e.Kind[hs]);
                ho.pos = new Vector2(e.X[hs], e.Y[hs]);
                ho.maxHp = e.MaxHp[hs] > 0 ? e.MaxHp[hs] : 1f;
                ho.hp = e.Hp01[hs] * ho.maxHp;
                ho.nextSummonIn = s.HolderSummonIn; ho.nextSummonKind = s.HolderSummonIn >= 0f ? Name(sim.EnemyNames, s.HolderSummonKind) : null;   // -1 and null once his list is done
                st.holder = ho;
            }
            else st.holder = null;
        }

        void FillWalls(RenderSnapshot s, ISimSource sim, UiState st)
        {
            // Walls: health, how they mend (content walls.<kind>.repairItem and repairPerItem), and
            // whether they can fall at all.
            var wallNames = sim.WallNames;
            while (st.walls.Count < s.WallCount) st.walls.Add(new UiWall());
            if (st.walls.Count > s.WallCount) st.walls.RemoveRange(s.WallCount, st.walls.Count - s.WallCount);
            for (int i = 0; i < s.WallCount; i++)
            {
                var w = st.walls[i];
                w.id = s.WallId[i];
                w.from = new Vector2(s.WallFromX[i], s.WallFromY[i]); w.to = new Vector2(s.WallToX[i], s.WallToY[i]);
                w.kind = Name(wallNames, s.WallKind[i]);
                Site(w.id, out w.rising, out w.buildProgress, out w.takeDownProgress);
                w.maxHp = s.WallMaxHp[i]; w.hp = s.WallHp01[i] * s.WallMaxHp[i];
                WallStep(s.WallKind[i], out w.level, out w.maxLevel);   // ui da9b9778: "Level 2 of 4"
                if (w.kind != null) FillRepair(w);
            }
            st.stats.Clear(); foreach (var kv in s.Stats) st.stats[kv.Key] = kv.Value;
        }

        void FillUnits(RenderSnapshot s, ISimSource sim, UiState st)
        {
            while (st.beltGaps.Count < s.GapCount) st.beltGaps.Add(new UiBelt());
            if (st.beltGaps.Count > s.GapCount) st.beltGaps.RemoveRange(s.GapCount, st.beltGaps.Count - s.GapCount);
            for (int i = 0; i < s.GapCount; i++) { st.beltGaps[i].from = new Vector2(s.GapFromX[i], s.GapFromY[i]); st.beltGaps[i].to = new Vector2(s.GapToX[i], s.GapToY[i]); st.beltGaps[i].id = s.GapId[i]; st.beltGaps[i].tier = s.GapTier[i]; st.beltGaps[i].bridge = s.GapBridge[i]; }
            st.wallGaps.Clear();
            for (int i = 0; i < s.WallGapCount; i++) st.wallGaps.Add(new Vector2(s.WallGapX[i], s.WallGapY[i]));
            int n = 0;
            var u = s.Units;
            for (int i = 0; i < u.High && n < st.units.Length; i++)
            {
                if (!u.Alive[i]) continue;
                st.units[n].id = (u.Generation[i] << 20) | (3 << 16) | i;   // kind 3 (unit)
                st.units[n].kind = Name(sim.UnitNames, u.Kind[i]);
                st.units[n].pos = new Vector2(u.X[i], u.Y[i]);
                st.units[n].range = u.Range[i];
                st.units[n].maxHp = u.MaxHp[i] > 0 ? u.MaxHp[i] : 1f;
                st.units[n].hp = u.Hp01[i] * st.units[n].maxHp;
                st.units[n].idle = IdleName(u.Idle[i]);
                st.units[n].targetRule = RuleOf(u.Rule[i]);
                st.units[n].focus = u.Focus[i];
                st.units[n].homeId = u.Home[i];   // the barracks that made it, 0 when none
                n++;
            }
            st.unitCount = n;
        }

        // "First light, build Nov 4 00:31": the map name with the build's date, read once per run.
        string mapLabel;
        static string BuildStamp()
        {
            var t = Resources.Load<TextAsset>("Content/build-stamp");
            return t != null ? ", build " + t.text.Trim() : "";
        }

        // The minimap's grid: the sim's fog grid, its fog bytes (0 dark, 1 seen) when the fog changes,
        // and the ground on the same grid (0 ground, 1 water, 2 frozen water, 3 rock, 4 forest, 5 plateau,
        // 6 ramp) once per run and again when the lakes freeze or thaw. Water, rock and forest come from
        // the sim's blocking grid, plateaus and ramps from the map's polygons.
        const float MinimapRampReach = 4f;   // world units from a ramp's edge that the minimap paints as ramp
        int minimapFog = -1, minimapRun = -1;
        bool minimapFrozen;
        int minimapFogRun = -1;
        void FillMinimap(RenderSnapshot s, ISimSource sim)
        {
            var m = State.map;
            if (s.FogWidth == 0) return;
            int w = s.FogWidth, h = s.FogHeight, n = w * h;
            m.cellSize = s.FogCell; m.width = w; m.height = h;
            m.bounds = new Rect(s.FogOriginX, s.FogOriginY, w * s.FogCell, h * s.FogCell);
            if (m.fog == null || m.fog.Length != n) { m.fog = new byte[n]; m.explored = new byte[n]; minimapFog = -1; }
            // A new run restarts the sim's fog count, so the same number can come back with other cells: copy again then
            // (11 Nov, so the minimap never keeps the last run's fog on a map of the same size).
            if (minimapFogRun != runner.RunNumber) { minimapFogRun = runner.RunNumber; minimapFog = -1; }
            if (s.FogVersion != minimapFog)
            {
                // fog: in sight now (1) or not (0); explored: seen at least once (1) or never (0).
                minimapFog = s.FogVersion;
                for (int i = 0; i < n && i < s.Fog.Length; i++) { m.fog[i] = s.Fog[i] >= 2 ? (byte)1 : (byte)0; m.explored[i] = s.Fog[i] > 0 ? (byte)1 : (byte)0; }
            }
            if (m.terrain != null && m.terrain.Length == n && minimapRun == runner.RunNumber && minimapFrozen == s.LakesFrozen) return;
            minimapRun = runner.RunNumber; minimapFrozen = s.LakesFrozen;
            if (m.terrain == null || m.terrain.Length != n) m.terrain = new byte[n];
            var map = sim.Map;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = s.FogOriginX + (x + 0.5f) * s.FogCell, py = s.FogOriginY + (y + 0.5f) * s.FogCell;
                    byte t = 0;
                    byte g = map.TerrainAt(px, py);
                    if (g == 3 || g == 4) t = g;
                    if (t == 0)
                        foreach (var (poly, ramps) in map.Plateaus)
                        {
                            if (MapView.Inside(poly, px, py)) { t = 5; break; }
                            foreach (var (ax, ay, bx, by) in ramps)
                                if (SegmentDistance(px, py, ax, ay, bx, by) < MinimapRampReach) { t = 6; break; }
                            if (t != 0) break;
                        }
                    if (t == 0 && g == 1) t = 1;
                    if (t == 0 && g == 2) t = s.LakesFrozen ? (byte)2 : (byte)1;
                    m.terrain[y * w + x] = t;
                }
            m.terrainVersion++;
        }

        static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
            float t = l2 > 0 ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2) : 0f;
            float qx = ax + dx * t - px, qy = ay + dy * t - py;
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        const float ArrivingSeconds = 5f;
        readonly Dictionary<int, List<(string, float)>> arrived = new Dictionary<int, List<(string, float)>>();

        // The sim's own tables, ring patches applied; null on a sim with none.
        Hollowtide.Core.Tables SimTables => ContentSim?.Content.Tables;
        // What is read from content alone comes from the rules the picture was made with: the live game's sim, or a film's own
        // never-ticked copy of its content (23 Nov, replay-click: a film's hero showed "1 of 1"). Null on neither.
        Hollowtide.Game.Sim ContentSim => runner.Sim is RealSim real ? real.Sim : runner.Sim is FilmSource film ? film.ContentSim : null;

        // The build buttons' "have/cap" (rules 109, State.BuildCap): only the kinds with a cap now, asked four times a second.
        float capsAskedAt = -1f;
        void FillBuildCaps(UiState st)
        {
            if (Time.unscaledTime - capsAskedAt < 0.25f && capsAskedAt >= 0f) return;
            capsAskedAt = Time.unscaledTime;
            st.buildCaps.Clear();
            if (!(runner.Sim is RealSim real) || real.Sim == null) return;
            foreach (var k in real.Sim.Content.Tables.Buildings)
            {
                var (have, cap, next) = real.Sim.State.BuildCap(k.Name);
                if (cap >= 0) st.buildCaps[k.Name] = new UiBuildCap { have = have, cap = cap, next = next };
            }
        }

        // The items a kind of tower eats.
        void AddFeeds(string kind, List<string> into)
        {
            var tables = SimTables;
            int k = tables != null ? tables.FindBuilding(kind) : -1;
            if (k < 0 || tables.Buildings[k].FeedByItem == null) return;
            var feeds = tables.Buildings[k].FeedByItem;
            for (int item = 0; item < feeds.Length; item++) if (feeds[item] != null) into.Add(tables.Items[item]);
        }

        // How a wall kind mends.
        // A wall kind's step on its upgradeTo chain (sim rules 40 and 41: wooden 1, plank 2, stone 3, ironbound 4; the gates the same):
        // 1 plus the kinds that step up to it, and the chain's length. 0 and 0 when the tables are not there.
        int[] wallLevel, wallMaxLevel;
        void WallStep(int kind, out int level, out int maxLevel)
        {
            level = maxLevel = 0;
            if (wallLevel == null)
            {
                var rs = ContentSim;
                if (rs == null) return;
                var walls = rs.Content.Tables.Walls;
                wallLevel = new int[walls.Count]; wallMaxLevel = new int[walls.Count];
                for (int k = 0; k < walls.Count; k++)
                {
                    int back = 0, cur = k;
                    for (int guard = 0; guard < 16; guard++) { int prev = -1; for (int j = 0; j < walls.Count; j++) if (walls[j].UpgradeTo == cur) { prev = j; break; } if (prev < 0) break; back++; cur = prev; }
                    int ahead = 0; cur = k;
                    for (int guard = 0; guard < 16 && walls[cur].UpgradeTo >= 0; guard++) { cur = walls[cur].UpgradeTo; ahead++; }
                    wallLevel[k] = back + 1; wallMaxLevel[k] = back + 1 + ahead;
                }
            }
            if (kind >= 0 && kind < wallLevel.Length) { level = wallLevel[kind]; maxLevel = wallMaxLevel[kind]; }
        }

        void FillRepair(UiWall wall)
        {
            var tables = SimTables;
            int k = tables != null ? tables.FindWall(wall.kind) : -1;
            if (k < 0 || tables.Walls[k].RepairItem < 0) return;
            wall.repairItem = tables.Items[tables.Walls[k].RepairItem];
            wall.hpPerItem = tables.Walls[k].RepairPerItem;
        }

        // The sim's target rule (0 closest to the goal, 1 strongest, 2 weakest) in the UI's words.
        static UiTargetRule RuleOf(byte r) => r == 1 ? UiTargetRule.Strongest : r == 2 ? UiTargetRule.Weakest : r == 3 ? UiTargetRule.FlyersFirst : r == 4 ? UiTargetRule.Nearest : UiTargetRule.ClosestToHearthfire;

        // The Range (19 Nov, sim 80d85382, ui 34d2e258): the map's flags, its lanes (once per map) and the counters every tick.
        MapView rangeLanesOf;
        void FillRange(RenderSnapshot s, ISimSource sim)
        {
            var st = State; var map = sim.Map;
            st.rangeMap = map.TowerCounters; st.dayOnly = map.DayOnly; st.endlessAmmo = map.EndlessAmmo;
            if (rangeLanesOf != map)
            {
                rangeLanesOf = map; st.lanes.Clear();
                foreach (var l in map.Lanes) st.lanes.Add(new UiLane { id = l.id, kind = Name(sim.EnemyNames, l.kind), from = new Vector2(l.fromX, l.fromY), to = new Vector2(l.toX, l.toY), width = l.width });
            }
            // His 17:26 Range run: the counts lists changed while read (the sim thread fills them); read by index, a missing one skipped.
            st.towerCounts.Clear();
            var tc = s.TowerCounts; for (int i = 0; i < tc.Count; i++) { Hollowtide.Game.TowerCount c; try { c = tc[i]; } catch (System.ArgumentOutOfRangeException) { break; } if (c == null) continue; st.towerCounts.Add(new UiTowerCount { tower = c.Tower, kind = c.EnemyKind < 0 ? null : Name(sim.EnemyNames, c.EnemyKind), damage = c.Damage, damage20 = c.Damage20, kills = c.Kills, kills20 = c.Kills20, shots = c.Shots, shots20 = c.Shots20 }); }
            st.laneCounts.Clear();
            var lc = s.LaneCounts; for (int i = 0; i < lc.Count; i++) { Hollowtide.Game.LaneCount c; try { c = lc[i]; } catch (System.ArgumentOutOfRangeException) { break; } if (c == null) continue; st.laneCounts.Add(new UiLaneCount { lane = c.Lane, id = c.Id, damage = c.Damage, damage20 = c.Damage20, kills = c.Kills, kills20 = c.Kills20, left = c.Left }); }
        }
        // ui's lane tag click and Shift+1 to 9: the camera over lane i, its middle (world's CameraRig through MainBoot).
        public static System.Action<Vector2> LookAt;
        public void FocusLane(int i)
        {
            var st = State;
            if (i < 0 || i >= st.lanes.Count) return;
            var l = st.lanes[i];
            LookAt?.Invoke((l.from + l.to) * 0.5f);
        }

        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;

        // The sim's light reason in words for the UI ("BackingUp"), null for None (a green light). The
        // names are made once, so a frame allocates nothing.
        static string[] reasonNames;
        static string LightReasonName(byte reason)
        {
            if (reasonNames == null)
            {
                var values = (Hollowtide.Core.LightReason[])Enum.GetValues(typeof(Hollowtide.Core.LightReason));
                int top = 0;
                foreach (var v in values) top = Math.Max(top, (int)v);
                reasonNames = new string[top + 1];
                foreach (var v in values) reasonNames[(int)v] = v == Hollowtide.Core.LightReason.None ? null : v.ToString();
            }
            return reason < reasonNames.Length ? reasonNames[reason] : null;
        }
    }
}
