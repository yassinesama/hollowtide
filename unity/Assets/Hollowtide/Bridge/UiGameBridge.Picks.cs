using System;
using System.Collections.Generic;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // UiGameBridge, part: the hero stick, picking and box selection, and the alerts (spotted, under attack, the boss, the moon).
    public sealed partial class UiGameBridge
    {
        // The phone stick: walk this way (length 0 to 1) until it changes; zero stops.
        public void Steer(Vector2 direction) => runner.Send(new Hollowtide.Game.HeroSteer(new Hollowtide.Core.Vec2(direction.x, direction.y)));

        public void Send(UiCommand command, Action<UiResult> done)
        {
            // Anything sent can change what fits where: old answers go, so a ghost on the spot just
            // built is neutral until the sim answers again, never green from before.
            checks.Clear(); routes.Clear(); pointRoutes.Clear(); sideRoutes.Clear(); sockets.Clear();
            if (command is RestoreLastDusk) { RestoreLastDusk(done); return; }
            if (command is SetSpeed sp) runner.SetSpeed(sp.speed);
            runner.SendFull(command, r =>
            {
                // What the UI's "place" sound should say, read by the sound player while the UI handles the answer.
                PlacedUpgrade = r.ok && command is PlaceWall w && r.upgraded > 0 ? MaterialOf(w.kind) : null;
                PlacedOverBelts = r.ok && command is PlaceBuilding && r.replaced > 0;
                done?.Invoke(r);
                PlacedUpgrade = null;
                PlacedOverBelts = false;
            });
        }

        // Box selection: the building, wall piece and unit ids (the same ids as State) whose middle is inside a
        // screen rectangle, in pixels from the bottom left like Input.mousePosition. Any two corners do, in any
        // order. A wall piece's middle is halfway from from to to. Ruins are in (the UI can leave them out by
        // wrecked). False when there is no camera to look through.
        public bool TryPickInRect(Rect screen, List<int> buildingIds, List<int> wallIds, List<int> unitIds)
        {
            buildingIds.Clear(); wallIds.Clear(); unitIds.Clear();
            var cam = Camera.main;
            if (cam == null) return false;
            var box = Rect.MinMaxRect(Mathf.Min(screen.xMin, screen.xMax), Mathf.Min(screen.yMin, screen.yMax), Mathf.Max(screen.xMin, screen.xMax), Mathf.Max(screen.yMin, screen.yMax));
            var st = State;
            foreach (var b in st.buildings) if (OnScreenIn(cam, box, b.pos, 1f)) buildingIds.Add(b.id);
            foreach (var w in st.walls) if (OnScreenIn(cam, box, (w.from + w.to) * 0.5f, 1f)) wallIds.Add(w.id);
            for (int i = 0; i < st.unitCount; i++) if (OnScreenIn(cam, box, st.units[i].pos, 0.8f)) unitIds.Add(st.units[i].id);
            return true;
        }

        // A single click (design, 10 Nov: left click on an enemy makes the selection attack it): the id of what is
        // under the screen point, enemies first, then units, then buildings, the nearest body on screen within
        // radiusPx pixels of the point (its middle, about a metre up). what is "enemy", "unit" or "building".
        // Only what the fog shows can be picked (the enemy rows are already the visible ones). False when nothing
        // is there or there is no camera.
        public bool TryPickAt(Vector2 screen, out int id, out string what, float radiusPx = 28f)
        {
            id = 0; what = null;
            var cam = Camera.main;
            if (cam == null) return false;
            var st = State;
            if (TryPickEnemy(screen, out id)) { what = "enemy"; return true; }
            float best = radiusPx * radiusPx;
            // Our units by their drawn body too (11 Nov night, the one body box).
            float bestUnit = 1f;
            for (int i = 0; i < st.unitCount; i++)
            {
                var u = st.units[i];
                float score = BodyPicks.ScreenScore(cam, BodyPicks.UnitBox(SimIds.Slot(u.id)) ?? GroundBody(u.pos, 0.8f, 0.4f), screen, 16f);
                if (score < bestUnit) { bestUnit = score; id = u.id; what = "unit"; }
            }
            if (what != null) return true;
            best = Mathf.Max(best, 45f * 45f);   // a building is bigger on screen than a body
            foreach (var b in st.buildings) Nearer(cam, screen, b.pos, 1f, b.id, "building", ref best, ref id, ref what);
            return what != null;
        }

        // The seen enemy whose drawn body is under or near the screen point (Yassine, 11 Nov: the hero could not be
        // told to attack). Its body is the box the World draws (BodyPicks: a flyer high up, a golem's chest), else a
        // body about a metre up on its ground spot; slackPx pixels around the body count too. The nearest on screen
        // wins, as a share of its size, so a click on a small one in front of a big one still takes the small one.
        public bool TryPickEnemy(Vector2 screen, out int id, float slackPx = 16f)
        {
            id = 0;
            var cam = Camera.main;
            if (cam == null) return false;
            var st = State;
            float best = 1f;
            for (int i = 0; i < st.enemyCount; i++)
            {
                var e = st.enemies[i];
                var box = BodyPicks.EnemyBox(SimIds.Slot(e.id)) ?? GroundBody(e.pos, 0.9f, 0.45f);
                float score = BodyPicks.ScreenScore(cam, box, screen, slackPx);
                if (score < best) { best = score; id = e.id; }
            }
            return id != 0;
        }

        // True when the screen point is on or near the hero's drawn body (11 Nov: before, only within 0.9 m of his
        // ground spot). False when he is dead or there is no camera.
        public bool IsOverHero(Vector2 screen, float slackPx = 16f)
        {
            var cam = Camera.main;
            var st = State;
            if (cam == null || st.hero.dead) return false;
            var box = (BodyPicks.Hero != null ? BodyPicks.Hero() : null) ?? GroundBody(st.hero.pos, 0.9f, 0.4f);
            return BodyPicks.ScreenScore(cam, box, screen, slackPx) < 1f;
        }

        static Bounds GroundBody(Vector2 at, float halfHigh, float halfWide)
        {
            float ground = GroundAt != null ? GroundAt(at.x, at.y) : 0f;
            return new Bounds(new Vector3(at.x, ground + halfHigh, at.y), new Vector3(halfWide * 2f, halfHigh * 2f, halfWide * 2f));
        }

        static void Nearer(Camera cam, Vector2 screen, Vector2 at, float above, int candidate, string kind, ref float best, ref int id, ref string what)
        {
            var p = cam.WorldToScreenPoint(new Vector3(at.x, (GroundAt != null ? GroundAt(at.x, at.y) : 0f) + above, at.y));
            if (p.z <= 0f) return;
            float d = (new Vector2(p.x, p.y) - screen).sqrMagnitude;
            if (d < best) { best = d; id = candidate; what = kind; }
        }

        // A double click (design, 10 Nov): every unit, building or visible enemy of this kind whose middle is on
        // the screen now, by id. The kind is the content name ("archer", "knight", "tower_fire"). Units are looked
        // at first, then buildings, then enemies; a name used by both a unit and a building returns both.
        public bool VisibleActorsOfKind(string kind, List<int> into)
        {
            into.Clear();
            var cam = Camera.main;
            if (cam == null || string.IsNullOrEmpty(kind)) return false;
            var all = new Rect(0f, 0f, Screen.width, Screen.height);
            var st = State;
            for (int i = 0; i < st.unitCount; i++) if (st.units[i].kind == kind && OnScreenIn(cam, all, st.units[i].pos, 0.8f)) into.Add(st.units[i].id);
            foreach (var b in st.buildings) if (b.kind == kind && OnScreenIn(cam, all, b.pos, 1f)) into.Add(b.id);
            for (int i = 0; i < st.enemyCount; i++) if (st.enemies[i].kind == kind && OnScreenIn(cam, all, st.enemies[i].pos, 0.9f)) into.Add(st.enemies[i].id);
            return true;
        }

        // Alerts (Yassine, 10 Nov). "spotted": enemies first come into sight, once per group (20 s apart; a day
        // roamer only the first time it is seen). "attack": one of ours (building, wall, belt, unit or the hero) takes
        // damage, at most once per 20 m square every 15 s. Each adds a ping for the screen (UiState.attackPings 8 s,
        // spottedPings 5 s) and raises Alerted ("spotted" or "attack") for the sound player.
        public static event Action<string> Alerted;
        // 19 Nov (ui 0421cdb0): a Range map has no alerts, so none of their sounds either.
        void Alert(string key) { if (!State.rangeMap) Alerted?.Invoke(key); }
        const float SpottedEvery = 20f, AttackEvery = 15f, AttackCell = 20f, AttackPingSeconds = 8f, SpottedPingSeconds = 5f;
        readonly HashSet<int> seenEnemies = new HashSet<int>();
        readonly HashSet<int> seenNow = new HashSet<int>();
        readonly Dictionary<long, float> attackCellAt = new Dictionary<long, float>();
        readonly List<(Vector2 pos, float at, string kind)> attackPingsAt = new List<(Vector2, float, string)>(), spottedPingsAt = new List<(Vector2, float, string)>();
        UiNightHolder holderKept;   // one holder object reused, so the bar gets no new object a frame
        float spottedAt = -999f;
        // The voice (design, 11 Nov night: "they're coming" too often, one lone zombie set it off). The map pings above stay
        // as they are; the voice only speaks for a real attack. "spotted": a group of VoiceGroup or more starts marching on us
        // (their Gathering flags clear within GroupSeconds of each other, or a rift wave that big starts with nobody
        // gathering). "attack": VoiceAttackers or more enemies hit our things within AttackersSeconds. Each is a state, not a
        // timer (Yassine, 11 Nov night: "once the attack started, it should never repeat it until we are no longer attacked"):
        // "attack" speaks once, then waits for CalmSeconds with no hit on our things; "spotted" speaks once per march, then
        // waits until no enemy marches any more (every one dead, gone or gathering again).
        const int VoiceGroup = 8, VoiceAttackers = 3;
        const float GroupSeconds = 3f, AttackersSeconds = 5f, CalmSeconds = 20f;
        bool attackSaid, marchSaid;
        // For ui's chips above the minimap, if it wants them to follow the same state as the voice: true from the moment it spoke until it re-arms.
        public bool AttackAlertOn => attackSaid;
        public bool MarchAlertOn => marchSaid;
        // Every alert that is on now (design, 12 Nov: ui shows one chip per entry and keeps no timers of its own): its kind
        // ("attack", "march", any later one) and where it is on the map. Rebuilt each fill, the same list object.
        public IReadOnlyList<(string kind, Vector2 at)> ActiveAlerts => activeAlerts;
        readonly List<(string kind, Vector2 at)> activeAlerts = new List<(string, Vector2)>();
        Vector2 attackAtLast, marchAtLast;
        float lastHitOnUsAt = -999f;
        readonly HashSet<int> gatheringBefore = new HashSet<int>(), gatheringNow = new HashSet<int>();
        readonly List<float> releasedAt = new List<float>();
        readonly Dictionary<int, float> attackersAt = new Dictionary<int, float>();
        readonly List<int> attackersGone = new List<int>();

        void FillAlerts(RenderSnapshot s, ISimSource sim)
        {
            float now = Time.time;
            var e = s.Enemies;
            AlertMarch(e, now);
            AlertSpotted(s, sim, e, now);
            AlertUnderAttack(e, now);
            AlertAir(sim, e, now);
            AlertBossAndMoon(s, sim, e, out bool bossHere, out Vector2 bossAt);
            activeAlerts.Clear();
            if (bossComingOn) activeAlerts.Add(("boss_coming", bossComingAt));
            if (bloodMoonOn) activeAlerts.Add(("blood_moon", bloodMoonAt));
            if (bossHere) activeAlerts.Add(("boss_here", bossAt));
            if (airNow.Count > 0) activeAlerts.Add((Hollowtide.UI.AlertPlan.AirAlert, airAtLast));
            if (attackSaid) activeAlerts.Add((Hollowtide.UI.AlertPlan.AttackAlert, attackAtLast));
            if (marchSaid) activeAlerts.Add((Hollowtide.UI.AlertPlan.MarchAlert, marchAtLast));
            Ages(attackPingsAt, State.attackPings, AttackPingSeconds, now, attackSaid);   // the last one stays while the attack lasts (ui's Home jump)
            Ages(spottedPingsAt, State.spottedPings, SpottedPingSeconds, now);
        }

        // The parts of FillAlerts, one per alert, in the order it calls them.
        void AlertMarch(Movers e, float now)
        {
            // The voice: who stopped gathering since last frame (released to march), seen or not.
            gatheringNow.Clear();
            for (int i = 0; i < e.High; i++)
            {
                if (!e.Alive[i]) continue;
                int gid = (e.Generation[i] << 20) | (1 << 16) | i;
                if (e.Gathering[i]) gatheringNow.Add(gid);
                else if (gatheringBefore.Contains(gid)) releasedAt.Add(now);
            }
            gatheringBefore.Clear();
            foreach (var gid in gatheringNow) gatheringBefore.Add(gid);
            releasedAt.RemoveAll(at => now - at > GroupSeconds);
            int waveCount = 0;
            foreach (var ev in runner.Events) if (ev.Type == EventTypes.WaveStarted) waveCount = Mathf.Max(waveCount, (int)ev.Other);
            bool marching = releasedAt.Count >= VoiceGroup || (waveCount >= VoiceGroup && gatheringNow.Count == 0);
            if (marching && !marchSaid) { marchSaid = true; releasedAt.Clear(); marchAtLast = MarchCentre(e); Alert("spotted"); }
            if (marchSaid)
            {
                bool anyMarching = false;
                for (int i = 0; i < e.High && !anyMarching; i++) anyMarching = e.Alive[i] && !e.Gathering[i] && e.HomeRadius[i] <= 0f;
                if (!anyMarching) marchSaid = false;
            }
        }

        void AlertSpotted(RenderSnapshot s, ISimSource sim, Movers e, float now)
        {
            // Spotted (11 Nov, Yassine: on the open valley "Incoming" never stopped, the horde gathering on the dead soil
            // being in sight all day): only enemies coming at us count. Never one still gathering (it counts the moment it
            // is released to march), a day roamer only within RoamerNear metres of something of ours, and every marching
            // one once, in sight (on a fogged map that is when it is first seen).
            seenNow.Clear();
            Vector2 firstAt = default; string firstKind = null; bool fresh = false;
            for (int i = 0; i < e.High; i++)
            {
                if (!e.Alive[i] || !s.Visible(e.X[i], e.Y[i])) continue;
                if (e.Gathering[i]) continue;
                if (e.HomeRadius[i] > 0f && !NearOurs(s, e.X[i], e.Y[i], RoamerNear)) continue;
                int id = (e.Generation[i] << 20) | (1 << 16) | i;
                seenNow.Add(id);
                if (seenEnemies.Contains(id)) continue;
                if (!fresh) { fresh = true; firstAt = new Vector2(e.X[i], e.Y[i]); firstKind = Name(sim.EnemyNames, e.Kind[i]); }
            }
            // A night attacker leaving sight may be spotted again; a roamer stays known.
            seenEnemies.RemoveWhere(id => !seenNow.Contains(id) && !IsRoamer(s, id));
            foreach (var id in seenNow) seenEnemies.Add(id);
            if (fresh && now - spottedAt >= SpottedEvery)
            {
                spottedAt = now;
                spottedPingsAt.Add((firstAt, now, firstKind));
            }
        }

        void AlertUnderAttack(Movers e, float now)
        {
            // Under attack.
            foreach (var ev in runner.Events)
            {
                string what = null;
                if (ev.Type == EventTypes.BuildingDamaged) what = Hollowtide.UI.UiPing.Building;
                else if (ev.Type == EventTypes.Hit)
                {
                    int k = Hollowtide.Core.Ids.Kind(ev.Id);
                    what = k == Hollowtide.Core.Ids.KindUnit ? Hollowtide.UI.UiPing.Unit : k == Hollowtide.Core.Ids.KindWall ? Hollowtide.UI.UiPing.Wall : k == Hollowtide.Core.Ids.KindBelt ? Hollowtide.Game.Catalog.BeltId : k == Hollowtide.Core.Ids.KindBuilding ? Hollowtide.UI.UiPing.Building : null;
                }
                if (what == null) continue;
                lastHitOnUsAt = now;
                attackAtLast = new Vector2(ev.X, ev.Y);
                // Who hits: the attacker on a hit, every enemy aiming at the building on a building's damage.
                if (ev.Type == EventTypes.Hit) { if (SimIds.IsEnemy(ev.Other)) attackersAt[ev.Other] = now; }
                else for (int i = 0; i < e.High; i++) if (e.Alive[i] && e.Target[i] == ev.Id) attackersAt[(e.Generation[i] << 20) | (1 << 16) | i] = now;
                long cell = ((long)Mathf.FloorToInt(ev.X / AttackCell) << 32) ^ (uint)Mathf.FloorToInt(ev.Y / AttackCell);
                if (attackCellAt.TryGetValue(cell, out var last) && now - last < AttackEvery) continue;
                attackCellAt[cell] = now;
                attackPingsAt.Add((new Vector2(ev.X, ev.Y), now, what));
            }
            attackersGone.Clear();
            foreach (var kv in attackersAt) if (now - kv.Value > AttackersSeconds) attackersGone.Add(kv.Key);
            foreach (var id in attackersGone) attackersAt.Remove(id);
            if (attackSaid && now - lastHitOnUsAt >= CalmSeconds) attackSaid = false;
            if (attackersAt.Count >= VoiceAttackers && !attackSaid) { attackSaid = true; Alert(Hollowtide.UI.AlertPlan.AttackAlert); }
        }

        void AlertAir(ISimSource sim, Movers e, float now)
        {
            // Aerial attack (19 Nov, Yassine via design: "Aerial attack spotted", bats and kites alike): a flyer has picked a building
            // of ours (sim's Enemies.Chase, 0ea600bc). On while any does, at the middle of those flyers; the voice at most every 6 s,
            // and only when a flyer newly picks one.
            var fl = sim.EnemyFlying;
            airNow.Clear(); Vector2 airSum = default;
            if (fl != null)
                for (int i = 0; i < e.High; i++)
                {
                    if (!e.Alive[i] || e.Kind[i] < 0 || e.Kind[i] >= fl.Count || !fl[e.Kind[i]]) continue;
                    int c = e.Chase[i];
                    if (c == 0 || Hollowtide.Core.Ids.Kind(c) != Hollowtide.Core.Ids.KindBuilding) continue;
                    airNow.Add((e.Generation[i] << 20) | (1 << 16) | i);
                    airSum += new Vector2(e.X[i], e.Y[i]);
                }
            bool airFresh = false;
            foreach (var id in airNow) if (!airBefore.Contains(id)) airFresh = true;
            airBefore.Clear();
            foreach (var id in airNow) airBefore.Add(id);
            if (airNow.Count > 0) airAtLast = airSum / airNow.Count;
            if (airFresh && now - airSaidAt >= AirEvery) { airSaidAt = now; Alert(Hollowtide.UI.AlertPlan.AirAlert); }
        }

        void AlertBossAndMoon(RenderSnapshot s, ISimSource sim, Movers e, out bool bossHere, out Vector2 bossAt)
        {
            // Boss (19 Nov, Yassine via design: "<Boss name> is coming. Get ready"; sim 8de1285d rules 75): "boss_coming" from the dusk
            // before its night (BossComing 149, at the hearthfire: the sim gives no entry point) until it appears, then "boss_here" at
            // the boss while it lives (BossArrived 150). Each spoken once when it starts.
            bossComing = s.BossComing >= 0 && sim.EnemyNames != null && s.BossComing < sim.EnemyNames.Count ? sim.EnemyNames[s.BossComing] : null;   // its kind id (ui looks up the picture and words)
            foreach (var ev in runner.Events)
            {
                if (ev.Type == (int)Hollowtide.Game.EventType.BossComing) { bossComingAt = new Vector2(ev.X, ev.Y); bossComingOn = true; Alert("boss_coming"); }
                else if (ev.Type == (int)Hollowtide.Game.EventType.BossArrived) { bossHereId = ev.Id; bossComingOn = false; Alert("boss_here"); }
                // Blood moon (sim b140b71a rules 77, ui 0fa94b62): FullMoonRose with Kind 3 at dusk, on until the day comes.
                else if (ev.Type == (int)Hollowtide.Game.EventType.FullMoonRose && ev.Kind == 3) { bloodMoonOn = true; bloodMoonAt = new Vector2(s.HearthX, s.HearthY); moonTonight = 3; }
                else if (ev.Type == EventTypes.PhaseChanged && ev.Kind == 0) { bloodMoonOn = false; moonTonight = 0; }
                if (ev.Type == (int)Hollowtide.Game.EventType.FullMoonRose && ev.Kind == 2) moonTonight = 2;
            }
            if (bossComing == null) bossComingOn = false;
            bossHere = false; bossAt = default;
            if (bossHereId != 0)
            {
                int bs = SimIds.Slot(bossHereId);
                if (bs >= 0 && bs < e.High && e.Alive[bs] && ((e.Generation[bs] << 20) | (1 << 16) | bs) == bossHereId) { bossHere = true; bossAt = new Vector2(e.X[bs], e.Y[bs]); }
                else bossHereId = 0;
            }
        }

        const float RoamerNear = 25f, AirEvery = 6f;
        // 19 Nov (ui c23238dc, the guided opening's tower step): the centre of every tile enemies walk on toward the fire, from every rift,
        // from the snapshot's roads (sim's EnemyRoad polylines, made again only when the roads change): each one sampled every half metre
        // and snapped to its tile. Rebuilt when the snapshot hands a new road list.
        public IReadOnlyList<Vector2> RoadCells
        {
            get
            {
                var roads = runner.Cur?.Roads;
                if (roads == null) return null;
                if (!ReferenceEquals(roads, roadCellsFrom))
                {
                    roadCellsFrom = roads; roadCells.Clear();
                    var seen = new HashSet<Vector2>();
                    foreach (var road in roads)
                        for (int i = 1; i < road.Count; i++)
                        {
                            var a = new Vector2(road[i - 1].x, road[i - 1].y); var b = new Vector2(road[i].x, road[i].y);
                            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.5f));
                            for (int k = 0; k <= steps; k++) { var c = RealSim.SnapTile(Vector2.Lerp(a, b, k / (float)steps)); if (seen.Add(c)) roadCells.Add(c); }
                        }
                }
                return roadCells;
            }
        }
        object roadCellsFrom; readonly List<Vector2> roadCells = new List<Vector2>();

        // 19 Nov (ui 8669475f, sim db48cc5d): the plain game's day checklist, rows from the snapshot (camps, towers, link, tonight by the
        // first day; level_up after night 1 with the core's bill as its price). "tonight" is a note, not ticked. Null when there are none.
        public IReadOnlyList<UiCheck> DayChecklist
        {
            get
            {
                var s = runner.Cur;
                if (s == null || s.ChecklistCount <= 0) return null;
                if (s.Tick == dayChecksTick && dayChecks.Count > 0) return dayChecks;   // made once per tick, not per read (snapshots are reused objects)
                dayChecksTick = s.Tick;
                var sim = runner.Sim;
                dayChecks.Clear();
                for (int i = 0; i < s.ChecklistCount && i < RenderSnapshot.MaxChecklist; i++)
                {
                    var c = new UiCheck { id = s.ChecklistId[i], done = s.ChecklistDone[i], why = s.ChecklistWhy[i] ?? "", ticks = s.ChecklistId[i] != "tonight" };
                    if (c.id == "level_up" && s.BillCount > 0)
                    {
                        c.need = new Dictionary<string, int>();
                        for (int b = 0; b < s.BillCount; b++) { var item = Name(sim.ItemNames, s.BillItem[b]); if (item != null) c.need[item] = s.BillAsked[b]; }
                    }
                    dayChecks.Add(c);
                }
                return dayChecks;
            }
        }
        readonly List<UiCheck> dayChecks = new List<UiCheck>(); int dayChecksTick = -1;

        // The boss coming tonight (its enemy kind id) from the dusk before until dawn, null when none (sim's snapshot BossComingName).
        public string BossComing => bossComing;
        string bossComing; bool bossComingOn; Vector2 bossComingAt; int bossHereId;
        bool bloodMoonOn; Vector2 bloodMoonAt;
        // 19 Nov (ui: the moon tile in place of the screen disc): 2 full moon, 3 blood moon, from FullMoonRose at dusk until day; 0 otherwise.
        int moonTonight;
        // The snapshot's own Moon at dusk and night covers a resumed game (no event replayed); the event path stays for the dusk it rises.
        // 19 Nov (ui ee5ab6cf, for his F12 shots): the camera's pose as Jump takes it back: focus, yaw, distance.
        public static System.Func<string> Pose;
        public string CameraPose => Pose?.Invoke();
        public int MoonTonight { get { var s = runner?.Cur; return s != null && s.Phase >= 1 && s.Moon >= 2 ? s.Moon : moonTonight; } }
        readonly HashSet<int> airNow = new HashSet<int>(), airBefore = new HashSet<int>();
        Vector2 airAtLast; float airSaidAt = -999f;

        // Where a march is: the middle of the enemies walking at us (not gathering, not roamers).
        static Vector2 MarchCentre(Movers e)
        {
            Vector2 sum = default; int n = 0;
            for (int i = 0; i < e.High; i++) if (e.Alive[i] && !e.Gathering[i] && e.HomeRadius[i] <= 0f) { sum += new Vector2(e.X[i], e.Y[i]); n++; }
            return n > 0 ? sum / n : default;
        }

        // Something of ours within reach metres: the fire, the hero or a standing building.
        static bool NearOurs(RenderSnapshot s, float x, float y, float reach)
        {
            float r2 = reach * reach;
            if (Sq(x - s.HearthX, y - s.HearthY) < r2 || Sq(x - s.HeroX, y - s.HeroY) < r2) return true;
            for (int b = 0; b < s.BuildingCount; b++)
                if (!s.BuildingWrecked[b] && Sq(x - s.BuildingX[b], y - s.BuildingY[b]) < r2) return true;
            return false;
        }

        static float Sq(float dx, float dy) => dx * dx + dy * dy;

        static bool IsRoamer(RenderSnapshot s, int id)
        {
            int slot = id & 0xFFFF;
            return slot < s.Enemies.High && s.Enemies.Alive[slot] && s.Enemies.HomeRadius[slot] > 0f;
        }

        static void Ages(List<(Vector2 pos, float at, string kind)> from, List<UiPing> into, float keep, float now, bool keepLast = false)
        {
            var last = from.Count > 0 ? from[from.Count - 1] : default;
            from.RemoveAll(p => now - p.at > keep);
            if (keepLast && from.Count == 0 && last.kind != null) from.Add(last);
            into.Clear();
            foreach (var p in from) into.Add(new UiPing { pos = p.pos, age = now - p.at, kind = p.kind });
        }
    }
}
