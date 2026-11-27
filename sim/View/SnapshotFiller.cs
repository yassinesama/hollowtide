using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Bridge;
using Hollowtide.Game;
using G = Hollowtide.Game;

namespace Hollowtide.View
{
    // What the screen reads from the sim each tick, filled into a RenderSnapshot (moved out of RealSim on 13 Nov, shift-world
    // with shift-sim): the app calls it after every tick, the headless tournament calls it to record a film, so the film is
    // exactly what the screen reads. Read only on the sim (shift-sim's test plays a game with and without a filler and wants the
    // same final hash). Its caches (belt, building, wall and road versions, where each belt item stood last tick) are its own,
    // one filler per game, no static mutable state: several games fill at once on several threads.
    public sealed partial class SnapshotFiller
    {
        G.Sim sim;
        public SnapshotFiller(G.Sim sim) { this.sim = sim; outpostSees = sim.Content.OutpostSeesRiftWithin; }

        int wallSig = int.MinValue, wallVersion;
        int beltSig = int.MinValue, beltVersion, buildingSig = int.MinValue, buildingVersion;
        int roadVersion = -1;
        List<List<Vec2>> roads;
        float outpostSees;
        int[] minesOn = new int[0];   // per node slot, the mines on it (World.MinesPerNode)

        // Where each item stood one tick ago, so the world draws it between there and here and never
        // guesses ahead: a guess slides a blocked item forward, then the next tick snaps it back.
        // Belt items keep their slot from tile to tile. A fork or merge shifts its list when the lead leaves.
        const float SameItemGap = 0.5f;   // further than this in one tick is another item, or a jump
        float[] beltLastX = new float[0], beltLastY = new float[0];
        int[] beltLastFill = new int[0];
        int fillCount;

        sealed class CrossLast
        {
            public readonly float[] X, Y;
            public readonly int[] Item;
            public int Count;
            public CrossLast(int size) { X = new float[size]; Y = new float[size]; Item = new int[size]; }
        }
        readonly Dictionary<int, CrossLast> crossLast = new Dictionary<int, CrossLast>();

        static float MostInOneTick(float speed) => Math.Max(SameItemGap, speed * SimTime.Dt * 2f);

        // Row ic's position one tick ago. With nothing remembered the item has just come off another
        // belt, fork or building: it starts one step behind, in its own direction, so it does not pause there.
        static void SetPrev(RenderSnapshot s, int ic, bool known, float lastX, float lastY, float speed)
        {
            float x = s.ItemX[ic], y = s.ItemY[ic], dx = x - lastX, dy = y - lastY, most = MostInOneTick(speed);
            if (known && dx * dx + dy * dy <= most * most) { s.ItemPrevX[ic] = lastX; s.ItemPrevY[ic] = lastY; return; }
            float step = speed * SimTime.Dt;
            s.ItemPrevX[ic] = x - s.ItemDirX[ic] * step; s.ItemPrevY[ic] = y - s.ItemDirY[ic] * step;
        }

        // Every item crossing one fork or merge. Items leave at the front and join at the back, so the
        // old row of today's lead is the nearest old item of its kind; the rest follow from there.
        void AddCrossings(RenderSnapshot s, ref int ic, int id, Hollowtide.Core.ForkItem[] list, int count, Vec2 centre, float speed)
        {
            if (!crossLast.TryGetValue(id, out var last))
            {
                if (count == 0) return;
                crossLast[id] = last = new CrossLast(list.Length);
            }
            int shift = last.Count;
            if (count > 0)
            {
                var lead = Hollowtide.Core.World.CrossPoint(list[0], centre);
                float best = MostInOneTick(speed);
                best *= best;
                for (int k = 0; k < last.Count; k++)
                {
                    float dx = last.X[k] - lead.x, dy = last.Y[k] - lead.y, d = dx * dx + dy * dy;
                    if (last.Item[k] == list[0].Item && d <= best) { best = d; shift = k; }
                }
            }
            int kept = 0;
            for (int k = 0; k < count && ic < s.ItemX.Length; k++)
            {
                var pos = Hollowtide.Core.World.CrossPoint(list[k], centre);
                bool known = k + shift < last.Count;
                float lastX = known ? last.X[k + shift] : 0f, lastY = known ? last.Y[k + shift] : 0f;
                float moving = AddCrossing(s, ref ic, list[k], pos, centre, speed);
                SetPrev(s, ic - 1, known, lastX, lastY, moving);
                last.X[k] = pos.x; last.Y[k] = pos.y; last.Item[k] = list[k].Item;
                kept++;
            }
            last.Count = kept;
        }

        // One item crossing a tile: in by its side to the centre, then out; waiting at the end, it stays put.
        // Answers its speed.
        static float AddCrossing(RenderSnapshot s, ref int ic, in Hollowtide.Core.ForkItem f, Vec2 pos, Vec2 centre, float speed)
        {
            bool first = f.Dist < f.Leg1;
            bool done = f.Dist >= f.Leg1 + f.Leg2 - 0.001f;
            float dx = first ? centre.x - f.From.x : f.To.x - centre.x, dy = first ? centre.y - f.From.y : f.To.y - centre.y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            s.ItemX[ic] = pos.x; s.ItemY[ic] = pos.y; s.ItemDirX[ic] = len > 0 ? dx / len : 1; s.ItemDirY[ic] = len > 0 ? dy / len : 0;
            s.ItemKind[ic] = f.Item; s.ItemBridge[ic] = false;
            ic++;
            return done ? 0f : speed;
        }

        readonly List<G.TowerAmmoLine> ammoLines = new List<G.TowerAmmoLine>();

        /// <summary>19 Nov night (world: "Collection was modified" in his Range run): the counts copied into the snapshot's own objects, so a published snapshot never changes under its reader.</summary>
        void CopyCounts(RenderSnapshot s)
        {
            var tc = sim.Map.TowerCounters ? sim.TowerCounts() : null;
            int n = tc?.Count ?? 0;
            while (s.TowerCounts.Count < n) s.TowerCounts.Add(new Hollowtide.Game.TowerCount());
            if (s.TowerCounts.Count > n) s.TowerCounts.RemoveRange(n, s.TowerCounts.Count - n);
            for (int i = 0; i < n; i++)
            {
                var a = tc[i]; var b = s.TowerCounts[i];
                b.Tower = a.Tower; b.EnemyKind = a.EnemyKind; b.Damage = a.Damage; b.Damage20 = a.Damage20; b.Kills = a.Kills; b.Kills20 = a.Kills20; b.Shots = a.Shots; b.Shots20 = a.Shots20;
            }
            var lc = sim.Map.TowerCounters ? sim.LaneCounts() : null;
            n = lc?.Count ?? 0;
            while (s.LaneCounts.Count < n) s.LaneCounts.Add(new Hollowtide.Game.LaneCount());
            if (s.LaneCounts.Count > n) s.LaneCounts.RemoveRange(n, s.LaneCounts.Count - n);
            for (int i = 0; i < n; i++)
            {
                var a = lc[i]; var b = s.LaneCounts[i];
                b.Lane = a.Lane; b.Id = a.Id; b.Damage = a.Damage; b.Damage20 = a.Damage20; b.Kills = a.Kills; b.Kills20 = a.Kills20; b.Left = a.Left;
            }
        }

        public void Fill(RenderSnapshot s)
        {
            FillClock(s);
            s.Embers = sim.Embers;
            CopyCounts(s);
            if (s.ResearchedCount != sim.Researched.Count) { s.Researched.Clear(); foreach (var r in sim.Researched) s.Researched.Add(r); s.ResearchedCount = s.Researched.Count; }
            FillRifts(s);
            FillHero(s);
            FillMovers(s);
            FillProjectiles(s);
            FillBelts(s);
            FillPieces(s);
            FillWalls(s);
            FillTraps(s);
            s.HeroPullingLever = sim.State.PullingLever;
            FillBuildings(s); FillGarrison(s);   // FTT-331, SnapshotFiller.Garrison.cs: after the buildings and units it reads
            FillSites(s);
            FillFog(s);
            FillCards(s);
        }

        void FillClock(RenderSnapshot s)
        {
            var st = sim.State;
            var clock = st.Clock;
            s.Tick = clock.Tick; s.Day = clock.Day; s.Phase = (byte)clock.Phase; s.SecondsLeftInPhase = clock.SecondsLeftInPhase; s.Moon = clock.Moon;
            s.RiftChosen = clock.ActiveRift;   // the rift that sends tonight from dusk, -1 by day or when every rift sends (sim 0fee40f)
            s.NightHeld = clock.NightHeld;     // dawn waits on a living necromancer (sim b789bea)
            s.DayHeld = clock.DayHeld;         // 19 Nov night: day 1 held by the opening
            var rows = st.DayChecklist;   // 19 Nov night: the day checklist
            s.ChecklistCount = System.Math.Min(rows.Count, RenderSnapshot.MaxChecklist);
            for (int i = 0; i < s.ChecklistCount; i++) { s.ChecklistId[i] = rows[i].Id; s.ChecklistDone[i] = rows[i].Done; s.ChecklistWhy[i] = rows[i].Why; }
            s.BossComing = clock.BossComing; s.BossComingName = clock.BossComing >= 0 ? sim.Content.Tables.Enemies[clock.BossComing].Name : "";   // rules 75
            s.Season = (byte)clock.SeasonIndex; s.SeasonName = st.SeasonName(clock.SeasonIndex); s.SeasonCount = sim.Content.Calendar.Seasons.Count; s.SeasonProgress = sim.SeasonProgress; s.NightsInRun = sim.Map.Endless != null ? 0 : clock.TotalNights; s.Speed = clock.Speed; s.EndlessPile = sim.World.EndlessPile; s.LakesFrozen = st.LakesFrozen; s.Outcome = (byte)st.Outcome;

            var pile = st.PileByItem;
            for (int i = 0; i < s.Pile.Length; i++) s.Pile[i] = i < pile.Length ? pile[i] : 0;

            var h = st.Hearthfire;
            s.HearthUnitCap = h.UnitCap; s.HearthWoodToNext = h.WoodToNext; s.HearthReveal = h.RevealRadius;
            s.HearthId = h.Id; s.HearthX = h.Pos.x; s.HearthY = h.Pos.y; s.HearthLevel = h.Level; s.HearthLit = h.Lit;
            s.HearthHp = h.Hp; s.HearthMaxHp = h.MaxHp > 0 ? h.MaxHp : 1f;
            s.HearthLight = (byte)st.LightOfId(h.Id, out var hearthWhy); s.HearthLightReason = (byte)hearthWhy;
            s.SpawnBatchSeconds = st.SpawnBatchSeconds;
            var tut = st.Tutorial;
            s.TutActive = tut.Active; s.TutDone = tut.Done; s.TutStalled = tut.Stalled; s.TutFinished = tut.Finished; s.TutWantsRealGame = tut.WantsRealGame; s.TutHasSpot = tut.HasSpot; s.TutIsLine = tut.IsLine;
            s.TutStep = tut.Step; s.TutSteps = tut.Steps; s.TutText = tut.Text; s.TutSay = tut.Say; s.TutHelperText = tut.HelperText; s.TutTouchText = tut.TouchText; s.TutTouchHelperText = tut.TouchHelperText; s.TutBarKind = tut.BarKind; s.TutHelperKind = tut.HelperKind; s.TutHelperKey = tut.HelperKey; s.TutHelperUi = tut.HelperUi; s.TutBar = tut.Bar;
            s.TutSpotX = tut.Spot.x; s.TutSpotY = tut.Spot.y; s.TutFromX = tut.From.x; s.TutFromY = tut.From.y; s.TutToX = tut.To.x; s.TutToY = tut.To.y;
            // The guided start (sim 425fc3f): what the step allows, the thing it points at, which game of how many, what comes next,
            // its button; tiles: the size of the building the step wants placed (the first building in its allow list).
            s.TutAllow = tut.Allow; s.TutLookAt = tut.LookAt; s.TutGame = tut.Game; s.TutGames = tut.Games; s.TutNextGame = tut.NextGame;
            s.TutNextMap = tut.NextMap; s.TutGameId = tut.GameId; s.TutNextGameId = tut.NextGameId; s.TutButton = tut.Button ?? ""; s.TutWhy = tut.Why ?? "";
            s.TutSpots.Clear(); if (tut.Spots != null) s.TutSpots.AddRange(tut.Spots); s.TutSpotsKind = tut.SpotsKind ?? ""; s.TutOpening = tut.Opening;
            s.TutDemoKind = tut.DemoKind ?? ""; s.TutDemoLine.Clear(); if (tut.DemoLine != null) s.TutDemoLine.AddRange(tut.DemoLine);
            s.TutBeltLine.Clear(); if (tut.BeltLine != null) foreach (var p in tut.BeltLine) s.TutBeltLine.Add(p);   // the exact line a guided belt step lays (sim eca6d6c)
            s.TutMission = tut.Mission; s.TutMissionText = tut.MissionText; s.TutMissionCount = tut.MissionCount; s.TutMissionTotal = tut.MissionTotal; s.TutMissionDone = tut.MissionDone;   // the quest log (sim d4ac6a2)
            s.TutTiles = 0;
            if (tut.HasSpot && tut.Allow != null)
            {
                var tables = sim.Content.Tables;
                foreach (var a in tut.Allow) { if (a == null || !a.StartsWith("place:")) continue; int k = tables.FindBuilding(a.Substring(6)); if (k >= 0) { s.TutTiles = Math.Max(1, (int)Math.Round(tables.Buildings[k].Size / G.GameContent.TileSize, MidpointRounding.ToEven)); break; } }
            }
            s.BillCount = Math.Min(h.Bill.Count, RenderSnapshot.MaxBill);
            for (int i = 0; i < s.BillCount; i++) { var line = h.Bill[i]; s.BillItem[i] = line.Item; s.BillAsked[i] = line.Count; s.BillDelivered[i] = line.Delivered; }
        }

        void FillRifts(RenderSnapshot s)
        {
            var st = sim.State;
            // Rifts: open, seen, and tonight's wave (filled by the sim only while seen).
            if (st.EnemyRoadVersion != roadVersion)
            {
                roadVersion = st.EnemyRoadVersion;
                // Every road, known rift or not: it lies under the fog, which hides the part not seen yet.
                var all = new List<List<Vec2>>();
                foreach (var road in st.EnemyRoad)
                {
                    if (road.Points.Count < 2) continue;
                    var tiles = new List<Vec2>(road.Points.Count);
                    foreach (var p in road.Points) tiles.Add(p);
                    all.Add(tiles);
                }
                roads = all;
            }
            s.Roads = roads;
            s.NightCount = st.NextNightNumber == 0 ? 0 : Math.Min(st.NextNight.Count, RenderSnapshot.MaxNightGroups);
            for (int i = 0; i < s.NightCount; i++)
            {
                var g = st.NextNight[i];
                s.NightKind[i] = g.Kind; s.NightTotal[i] = g.Count; s.NightGroups[i] = g.Groups; s.NightSecondsApart[i] = g.SecondsApart;
            }
            var rifts = st.Rifts;
            int rc = Math.Min(rifts.Count, s.RiftOpen.Length);
            for (int r = 0; r < rc; r++)
            {
                var rf = rifts[r];
                s.RiftOpen[r] = rf.Open; s.RiftVisible[r] = rf.Visible; s.RiftDormant[r] = sim.Dormant(r); s.RiftSide[r] = sim.RiftSide(r);   // 18 Nov: asleep until its first night; the side they come in by
                s.RiftWave[r].Clear();
                foreach (var w in rf.NextWave) s.RiftWave[r].Add((w.Enemy, w.Count));
            }
            s.RiftCount = rc;
            s.OutpostSees = outpostSees;
        }

        void FillHero(RenderSnapshot s)
        {
            var st = sim.State;
            var hero = st.Hero;
            s.HeroHasMoveTo = hero.HasMoveTarget; s.HeroMoveToX = hero.MoveTarget.x; s.HeroMoveToY = hero.MoveTarget.y;
            s.HeroId = hero.Id;   // a unit id: unit orders take it (sim 63c6783)
            s.HeroTarget = st.Units.TryResolve(hero.Id, out int heroSlot) ? st.Units.Focus[heroSlot] : 0;   // the enemy he was told to attack, for its mark (11 Nov)
            s.HeroTaskNode = hero.TaskNode;   // the node he is sent to gather, from the order on (sim a08df40); 0 when not gathering
            s.HeroIdle = (byte)hero.Idle;   // why he stopped the gathering he was sent to (sim bd47290), 0 while he works
            bool heroIn = st.Units.TryResolve(hero.Id, out heroSlot);
            s.HeroAimId = heroIn ? st.Units.AimId[heroSlot] : 0;
            s.HeroMoveX = heroIn ? st.Units.MoveX[heroSlot] : 0f; s.HeroMoveY = heroIn ? st.Units.MoveY[heroSlot] : 0f;
            s.HeroRange = hero.Weapon == Weapon.Sword ? sim.Content.Hero.SwordRange : sim.BowRange;
            s.HeroAuraRadius = sim.AuraRadius; s.HeroBowRange = sim.BowRange;   // 18 Nov: the rings are the sim's numbers (Longbow grows both)
            s.HeroX = hero.Pos.x; s.HeroY = hero.Pos.y; s.HeroFacing = hero.Facing; s.HeroHp01 = hero.MaxHp > 0 ? hero.Hp / hero.MaxHp : 0; s.HeroRecallIn = hero.RecallIn; s.HeroHealing = hero.Healing; s.HeroFocus = sim.FocusOf(hero.Id);
            s.HeroWeapon = (byte)hero.Weapon; s.HeroStackItem = hero.StackItem; s.HeroStackCount = hero.StackCount; s.HeroStackMax = hero.StackMax;
            s.HeroStackItemA = hero.StackItems[0]; s.HeroStackCountA = hero.StackCounts[0];
            s.HeroStackItemB = hero.StackItems[1]; s.HeroStackCountB = hero.StackCounts[1];
            var rates = st.SpawnRates;
            float total = 0f;
            for (int i = 0; i < s.SpawnRates.Length; i++) { float r = i < rates.Length ? rates[i] : 0f; s.SpawnRates[i] = r; total += r; }
            s.EndlessPerMinute = total;
            s.BuildRadius = st.BuildRadius; s.BuildCentreX = st.BuildCentre.x; s.BuildCentreY = st.BuildCentre.y; s.OutpostReveal = sim.Content.OutpostReveal;
            s.WaveMultiplier = st.WaveMultiplier; s.HeroShooting = hero.Shooting; s.HeroState = (byte)hero.State; s.AuraRadius = hero.AuraRadius; s.HeroRespawnIn = hero.RespawnIn;
        }

        void FillMovers(RenderSnapshot s)
        {
            // The bodies on the ground (sim 23c2ac9).
            var bodies = sim.World.Corpses;
            int nb = Math.Min(bodies.Count, RenderSnapshot.MaxCorpses);
            for (int i = 0; i < nb; i++) { var b = bodies[i]; s.CorpseKind[i] = b.Kind; s.CorpseX[i] = b.Pos.x; s.CorpseY[i] = b.Pos.y; s.CorpseLeft[i] = b.SecondsLeft; }
            s.CorpseCount = nb; s.CorpseLifetime = sim.World.Tables.CorpseSeconds;
            var st = sim.State;
            // Enemies by slot
            var en = st.Enemies;
            var me = s.Enemies;
            int high = Math.Min(en.High, me.Capacity);
            me.High = high;
            var ek = en.Kind; var ex = en.X; var ey = en.Y; var ehp = en.Hp; var emax = en.MaxHp; var ef = en.Facing; var es = en.State; var eb = en.EffectBits;
            var ehx = en.HeadX; var ehy = en.HeadY;
            var ech = en.ChaseId; var et = en.TargetId; var ec = en.CarryItem; var ew = en.InWater; var esg = en.ShieldGone; var ehr = en.HomeRadius; var egt = en.Gathering;
            for (int i = 0; i < high; i++)
            {
                bool alive = en.IsAlive(i);
                me.Alive[i] = alive;
                if (!alive) continue;
                me.Generation[i] = Ids.Generation(en.IdOf(i)); me.Kind[i] = ek[i]; me.X[i] = ex[i]; me.Y[i] = ey[i]; me.Facing[i] = ef[i];
                me.Hp01[i] = emax[i] > 0 ? ehp[i] / emax[i] : 0; me.MaxHp[i] = emax[i]; me.State[i] = es[i] == (byte)Hollowtide.Core.EnemyState.Idle ? (byte)0 : es[i]; me.Standing[i] = es[i] == (byte)Hollowtide.Core.EnemyState.Idle; me.Effects[i] = eb[i]; me.ShockItem[i] = sim.World.ShockItem(en.IdOf(i));   // rules 136
                me.Target[i] = et[i]; me.Carry[i] = ec[i]; me.InWater[i] = ew[i]; me.ShieldGone[i] = esg[i]; me.ShelterOf[i] = sim.Hooks.ShelterOf(en.IdOf(i)); me.PileRow[i] = sim.World.PileRow(en.IdOf(i)); me.Climbing[i] = sim.World.Climbing(en.IdOf(i)); me.HomeRadius[i] = ehr[i]; me.Gathering[i] = egt[i]; me.Healing[i] = false; me.Focus[i] = null; me.HeadX[i] = ehx[i]; me.HeadY[i] = ehy[i]; me.Chase[i] = ech[i];
                { var k = sim.Content.Tables.Enemies[ek[i]]; me.Range[i] = k.AttackRange + k.Radius; me.Blast[i] = sim.World.BlastRadius(k); }
                me.Charge01[i] = sim.World.Charge01(i);
                me.Form[i] = sim.World.FormOf(i); me.Size[i] = sim.World.Rules >= Hollowtide.Core.World.RulesMoons ? sim.Content.Tables.FormValue(me.Form[i], 3) : 1f;
            }
            // The one holding the night (content "holdsNight", the necromancer), nearest the hearth when there are several.
            s.HolderSlot = -1;
            float holderD = float.MaxValue;
            var kinds = sim.Content.Tables.Enemies;
            for (int i = 0; i < high; i++)
            {
                if (!me.Alive[i] || ehp[i] <= 0 || ek[i] < 0 || ek[i] >= kinds.Count || !kinds[ek[i]].HoldsPhase) continue;
                float dx = ex[i] - s.HearthX, dy = ey[i] - s.HearthY, d = dx * dx + dy * dy;
                if (d < holderD) { holderD = d; s.HolderSlot = i; }
            }
            // His next summons (sim f7ec370): seconds to go and the boss kind, -1 and 0 once his list is done.
            s.HolderSummonIn = -1f; s.HolderSummonKind = -1;
            if (s.HolderSlot >= 0)
            {
                s.HolderSummonIn = en.SummonIn[s.HolderSlot];
                s.HolderSummonKind = s.HolderSummonIn >= 0f ? en.NextSummonKind[s.HolderSlot] : -1;
            }

            // Units by slot, the hero (a special unit) left out: he has his own look
            var un = st.Units;
            var mu = s.Units;
            high = Math.Min(un.High, mu.Capacity);
            mu.High = high;
            var special = un.Special;
            var heal = un.Healing;
            var uidle = un.Idle;
            var uaim = un.AimId; var umx = un.MoveX; var umy = un.MoveY;
            var uburn = un.BurnLeft; var utarget = un.TargetId;   // the sweep of 12 Nov: these were dropped as 0 (a burning unit read as not burning)
            bool leading = false;
            for (int i = 0; i < high; i++)
            {
                bool alive = un.IsAlive(i) && !special[i];
                mu.Alive[i] = alive;
                if (!alive) continue;
                mu.Generation[i] = Ids.Generation(un.IdOf(i)); mu.Kind[i] = un.Kind[i]; mu.X[i] = un.X[i]; mu.Y[i] = un.Y[i]; mu.Facing[i] = un.Facing[i];
                mu.Hp01[i] = un.MaxHp[i] > 0 ? un.Hp[i] / un.MaxHp[i] : 0; mu.State[i] = un.State[i]; mu.Effects[i] = uburn[i] > 0f ? (byte)Hollowtide.Core.Effects.Burning : (byte)0; mu.ShockItem[i] = -1;
                mu.MaxHp[i] = un.MaxHp[i]; mu.Rule[i] = un.Rule[i];
                mu.Range[i] = sim.Content.Tables.Units[un.Kind[i]].Range; mu.Charge01[i] = 0f; mu.Blast[i] = 0f;
                mu.Target[i] = utarget[i]; mu.Carry[i] = -1; mu.InWater[i] = false; mu.ShieldGone[i] = false; mu.ShelterOf[i] = 0; mu.PileRow[i] = -1; mu.Climbing[i] = false; mu.HomeRadius[i] = 0f; mu.Gathering[i] = false; mu.Healing[i] = heal[i]; mu.Focus[i] = sim.FocusOf(un.IdOf(i)); mu.Home[i] = un.MadeBy[i]; mu.Idle[i] = (byte)uidle[i]; mu.AimId[i] = uaim[i]; mu.MoveX[i] = umx[i]; mu.MoveY[i] = umy[i]; mu.Chase[i] = 0;
                if (un.Following[i]) leading = true;
            }
            s.HeroLeading = leading;
        }

        void FillProjectiles(RenderSnapshot s)
        {
            var st = sim.State;
            // Projectiles
            var pr = st.Projectiles;
            var psx = pr.StartX; var psy = pr.StartY; var ptx = pr.TargetX; var pty = pr.TargetY; var psrc = pr.SourceId;
            int pc = 0;
            for (int i = 0; i < pr.High && pc < s.ProjX.Length; i++)
            {
                if (!pr.IsAlive(i)) continue;
                float vx = pr.VX[i], vy = pr.VY[i], len = (float)Math.Sqrt(vx * vx + vy * vy);
                s.ProjX[pc] = pr.X[i]; s.ProjY[pc] = pr.Y[i]; s.ProjDirX[pc] = len > 0 ? vx / len : 1; s.ProjDirY[pc] = len > 0 ? vy / len : 0; s.ProjKind[pc] = pr.Kind[i];
                s.ProjSpeed[pc] = len; s.ProjSource[pc] = psrc[i];
                s.ProjStartX[pc] = psx[i]; s.ProjStartY[pc] = psy[i]; s.ProjTargetX[pc] = ptx[i]; s.ProjTargetY[pc] = pty[i];
                pc++;
            }
            s.ProjectileCount = pc;
        }

        void FillBelts(RenderSnapshot s)
        {
            var st = sim.State;
            // Belt pieces and the items on them
            var belts = st.Belts;
            int sig = belts.Count * 7919;
            for (int i = 0; i < belts.High; i++) if (belts.IsAlive(i)) { ref readonly var bp = ref belts.Get(i); sig = sig * 31 + bp.Id * 5 + (int)bp.NextType + bp.In * 64 + bp.Out * 256 + (bp.Bridge ? 4096 : 0) + (bp.Water ? 8192 : 0); }
            if (sig != beltSig) { beltSig = sig; beltVersion++; }
            if (s.BeltVersion != beltVersion)
            {
                int b = 0;
                for (int i = 0; i < belts.High && b < s.BeltFromX.Length; i++)
                {
                    if (!belts.IsAlive(i)) continue;
                    ref readonly var p = ref belts.Get(i);
                    // From its cell, never a stored point: a tile cannot be drawn off the grid.
                    var centre = st.Grid.CellCentre(p.Cell);
                    s.BeltPosX[b] = centre.x; s.BeltPosY[b] = centre.y; s.BeltIn[b] = p.In; s.BeltOut[b] = p.Out; s.BeltSideIn[b] = sim.World.FlankInputs(p.Cell);
                    s.BeltFromX[b] = p.From.x; s.BeltFromY[b] = p.From.y; s.BeltToX[b] = p.To.x; s.BeltToY[b] = p.To.y;
                    s.BeltId[b] = p.Id; s.BeltBridge[b] = p.Bridge; s.BeltWater[b] = p.Water;
                    s.BeltDeadEnd[b] = p.NextType == Hollowtide.Core.BeltNext.None;
                    int ahead = s.BeltDeadEnd[b] && !p.Bridge ? sim.World.Neighbour(p.Cell, p.Out) : -1;
                    s.BeltEndRefused[b] = ahead >= 0 && sim.World.BuildingOn(ahead) >= 0;
                    s.BeltFed[b] = sim.World.BeltFedAt(centre);   // something feeds its in side (sim a08df40); false: the belt starts here, its cap
                    b++;
                }
                s.BeltCount = b; s.BeltVersion = beltVersion;
            }
            // Which pieces stand still this tick (backed up or on fire), every tick: the stripes stop with them.
            {
                int b = 0;
                bool anySite = st.Sites.Length > 0;
                for (int i = 0; i < belts.High && b < s.BeltStopped.Length; i++)
                {
                    if (!belts.IsAlive(i)) continue;
                    ref readonly var p = ref belts.Get(i);
                    s.BeltGrey[b] = anySite && (p.Rising || st.TakeDownProgress(p.Id) > 0f);
                    s.BeltTier[b] = p.Tier;   // every tick: a step changes no belt shape, so the shape version above does not see it
                    s.BeltStopped[b++] = p.Stopped || p.BurnLeft > 0f;
                }
            }
            // Everything on fire, for the flames.
            {
                var burning = st.Burning;
                int n = 0;
                for (int i = 0; i < burning.Count && n < s.BurnId.Length; i++)
                {
                    var f = burning[i];
                    s.BurnId[n] = f.Id; s.BurnThing[n] = (byte)f.Thing;
                    s.BurnX[n] = f.Pos.x; s.BurnY[n] = f.Pos.y; s.BurnHalf[n] = f.HalfWidth; s.BurnLeft[n] = f.SecondsLeft;
                    n++;
                }
                s.BurnCount = n;
            }
            var bi = st.BeltItems;
            int ic = 0;
            var piece = bi.Piece; var item = bi.Item;
            fillCount++;
            if (beltLastFill.Length < bi.High)
            {
                int size = Math.Max(bi.High, beltLastFill.Length * 2);
                Array.Resize(ref beltLastX, size); Array.Resize(ref beltLastY, size); Array.Resize(ref beltLastFill, size);
            }
            for (int i = 0; i < bi.High && ic < s.ItemX.Length; i++)
            {
                if (!bi.IsAlive(i)) continue;
                var pos = st.BeltItemPosition(i);
                ref readonly var p = ref belts.Get(piece[i]);
                float dx = p.To.x - p.From.x, dy = p.To.y - p.From.y;
                if (p.In != (p.Out + 2) % 4)
                {
                    // On a turn the sim moves it along a curve from From past Pos to To: how far it has
                    // come out towards To is the square of how far along the curve it is.
                    float ox = p.To.x - p.Pos.x, oy = p.To.y - p.Pos.y;
                    float t = (float)Math.Sqrt(Math.Max(0f, Math.Min(1f, ((pos.x - p.Pos.x) * ox + (pos.y - p.Pos.y) * oy) / (ox * ox + oy * oy))));
                    dx = (1f - t) * (p.Pos.x - p.From.x) + t * ox; dy = (1f - t) * (p.Pos.y - p.From.y) + t * oy;
                }
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                s.ItemX[ic] = pos.x; s.ItemY[ic] = pos.y; s.ItemDirX[ic] = len > 0 ? dx / len : 1; s.ItemDirY[ic] = len > 0 ? dy / len : 0; s.ItemKind[ic] = item[i]; s.ItemBridge[ic] = p.Bridge;
                SetPrev(s, ic, beltLastFill[i] == fillCount - 1, beltLastX[i], beltLastY[i], p.Stopped || p.BurnLeft > 0f ? 0f : p.Speed * st.BeltSpeedScale);
                beltLastX[i] = pos.x; beltLastY[i] = pos.y; beltLastFill[i] = fillCount;
                ic++;
            }
            // Items sliding through forks and merges, drawn like the ones on belts. A tile can hold several.
            float crossSpeed = st.BeltSpeed * st.BeltSpeedScale;
            var forks = st.Splitters;
            for (int i = 0; i < forks.High; i++)
            {
                if (!forks.IsAlive(i)) continue;
                ref readonly var f = ref forks.Get(i);
                AddCrossings(s, ref ic, f.Id, f.Crossing, f.CrossCount, f.Pos, crossSpeed);
            }
            var hosts = st.Buildings;
            for (int i = 0; i < hosts.High; i++)
            {
                if (!hosts.IsAlive(i)) continue;
                ref readonly var m = ref hosts.Get(i);
                if (m.Crossing != null) AddCrossings(s, ref ic, m.Id, m.Crossing, m.CrossCount, m.Pos, crossSpeed);
            }
            s.BeltItemCount = ic;

            // Belt gaps
            var gaps = st.BeltGaps;
            int gc = Math.Min(gaps.Count, s.GapFromX.Length);
            for (int i = 0; i < gc; i++) { var g = gaps[i]; s.GapFromX[i] = g.From.x; s.GapFromY[i] = g.From.y; s.GapToX[i] = g.To.x; s.GapToY[i] = g.To.y; FillBeltRuin(s, i, g); }
            s.GapCount = gc;
        }

        int junctionKind = int.MinValue;
        int JunctionKind() => junctionKind != int.MinValue ? junctionKind : (junctionKind = sim.Content.Tables.FindBuilding(CommandLog.Junction));
        int overflowKind = int.MinValue;   // the overflow junction (sim e3f4fc3): sides shown like the junction's
        int OverflowKind() => overflowKind != int.MinValue ? overflowKind : (overflowKind = sim.Content.Tables.FindBuilding("belt_overflow"));

        void FillPieces(RenderSnapshot s)
        {
            var st = sim.State;
            var sp = st.Splitters;
            int sc = 0, ssig = sp.Count * 13;
            for (int i = 0; i < sp.High && sc < s.SplitterX.Length; i++)
            {
                if (!sp.IsAlive(i)) continue;
                ref readonly var x = ref sp.Get(i);
                ssig = ssig * 31 + x.Id;
                s.SplitterId[sc] = x.Id; s.SplitterX[sc] = x.Pos.x; s.SplitterY[sc] = x.Pos.y; s.SplitterRotation[sc] = x.Rotation; sc++;
            }
            s.SplitterCount = sc; s.SplitterVersion = ssig;
            var ns = st.Nodes;
            int nc = 0, nodeSig = 17;
            if (minesOn.Length < ns.High) minesOn = new int[Math.Max(ns.High, minesOn.Length * 2)];
            sim.World.MinesPerNode(minesOn);
            s.NodeMineCap = sim.Content.Tables.MinesPerDeposit;
            for (int slot = 0; slot < ns.High && nc < s.NodeLeft.Length; slot++)
            {
                if (!ns.IsAlive(slot)) continue;
                ref readonly var n = ref ns.Get(slot);
                if (n.Kind < 0) continue;
                s.NodeId[nc] = n.Id; s.NodeKind[nc] = st.NodeKindName(n.Kind); s.NodeX[nc] = n.Pos.x; s.NodeY[nc] = n.Pos.y;
                s.NodeRadius[nc] = n.Radius; s.NodePurity[nc] = n.Purity; s.NodeAmount[nc] = (int)n.Remaining;
                s.NodeMaxAmount[nc] = n.MaxAmount > 0 ? n.MaxAmount : n.Initial; s.NodeUnlimited[nc] = sim.World.Unlimited(n.Kind); s.NodeMines[nc] = minesOn[slot];
                nodeSig = unchecked(nodeSig * 31 + n.Id);
                s.NodeLeft[nc++] = n.Initial > 0 ? Math.Max(0f, n.Remaining / n.Initial) : 1f;
            }
            s.NodeCount = nc;
            s.NodeSig = nodeSig != 0 ? nodeSig : 1;
            s.Stats.Clear(); foreach (var kv in st.Stats) s.Stats[kv.Key] = kv.Value;
            s.BeltSpeedScale = st.BeltSpeedScale;
        }

        void FillTraps(RenderSnapshot s)
        {
            var ts = sim.State.Traps;
            int n = 0;
            for (int i = 0; i < ts.High && n < RenderSnapshot.MaxTraps; i++)
            {
                if (!ts.IsAlive(i)) continue;
                ref readonly var t = ref ts.Get(i);
                var k = sim.State.TrapKindOf(t.Kind);
                s.TrapId[n] = t.Id; s.TrapKind[n] = t.Kind; s.TrapTiles[n] = t.Tiles; s.TrapFacing[n] = sim.State.TrapFacing(t.Id);
                s.TrapFromX[n] = t.From.x; s.TrapFromY[n] = t.From.y; s.TrapToX[n] = t.To.x; s.TrapToY[n] = t.To.y;
                s.TrapCharges[n] = t.Charges; s.TrapChargesMax[n] = k != null ? sim.World.TrapCharges(k, t.Tiles) : t.Charges;   // 18 Nov, rules 42: per tile
                s.TrapBurn01[n] = t.BurnLeft > 0 && k != null && k.BurnSeconds > 0 ? Math.Min(1f, t.BurnLeft / k.BurnSeconds) : 0f;
                s.TrapPushedBy[n] = t.PushedBy;
                n++;
            }
            s.TrapCount = n;
            // 18 Nov: the doors.
            int d = 0;
            var bs = sim.World.Buildings;
            for (int i = 0; i < bs.High && d < Hollowtide.Bridge.RenderSnapshot.MaxDoors; i++)
            {
                if (!bs.IsAlive(i) || sim.Content.Tables.Buildings[bs.Get(i).Kind].DoorTiles == null) continue;
                sim.World.Doors(i, doorScratch);
                foreach (var (at, side) in doorScratch)
                {
                    if (d >= Hollowtide.Bridge.RenderSnapshot.MaxDoors) break;
                    s.DoorBuilding[d] = bs.Get(i).Id; s.DoorX[d] = at.x; s.DoorY[d] = at.y; s.DoorSide[d] = side; d++;
                }
            }
            s.DoorCount = d;
        }

        readonly System.Collections.Generic.List<(Hollowtide.Core.Vec2, int)> doorScratch = new System.Collections.Generic.List<(Hollowtide.Core.Vec2, int)>();

        void FillWalls(RenderSnapshot s)
        {
            var st = sim.State;
            // Walls
            var ws = st.Walls;
            int wc = 0, wsig = ws.Count * 7;
            for (int i = 0; i < ws.High && wc < s.WallFromX.Length; i++)
            {
                if (!ws.IsAlive(i)) continue;
                ref readonly var w = ref ws.Get(i);
                // The kind too: a piece upgraded in place keeps its id, and must still be drawn again.
                wsig = (wsig * 31 + w.Id) * 7 + w.Kind;
                s.WallFromX[wc] = w.From.x; s.WallFromY[wc] = w.From.y; s.WallToX[wc] = w.To.x; s.WallToY[wc] = w.To.y;
                s.WallKind[wc] = w.Kind; s.WallHp01[wc] = w.MaxHp > 0 ? w.Hp / w.MaxHp : 1;
                s.WallId[wc] = w.Id; s.WallMaxHp[wc] = w.MaxHp;
                wc++;
            }
            int rc = 0;
            foreach (var r in sim.World.Ruins)
            {
                if (rc >= RenderSnapshot.MaxRuins) break;
                wsig = (wsig * 31 + r.Id) * 7 + r.Kind + 3;
                s.RuinId[rc] = r.Id; s.RuinKind[rc] = r.Kind;
                s.RuinFromX[rc] = r.From.x; s.RuinFromY[rc] = r.From.y; s.RuinToX[rc] = r.To.x; s.RuinToY[rc] = r.To.y;
                rc++;
            }
            s.RuinCount = rc;
            if (wsig != wallSig) { wallSig = wsig; wallVersion++; }
            s.WallCount = wc; s.WallVersion = wallVersion; FillWallGaps(s);   // 26 Nov, FTT-293
        }

        System.Collections.Generic.HashSet<int> endsBeside;

        void FillBuildings(RenderSnapshot s)
        {
            var st = sim.State;
            // Buildings
            var bs = st.Buildings;
            sim.World.EndsBeside(endsBeside ??= new System.Collections.Generic.HashSet<int>());   // 18 Nov: a belt end beside it, not drawn into it
            int bc = 0, bsig = bs.Count * 104729;
            for (int i = 0; i < bs.High && bc < s.BuildingId.Length; i++)
            {
                if (!bs.IsAlive(i)) continue;
                ref readonly var b = ref bs.Get(i);
                bsig = bsig * 31 + b.Id + (b.Wrecked ? 7 : 0) + (int)(b.Pos.x * 8) * 17 + (int)(b.Pos.y * 8) * 131 + b.Rotation + b.Material * 977 + (b.Rising ? 3 : 0) + sim.World.PlainTiers(b, taken: true) * 7919;   // 19 Nov night (world): a tier up changes it too   // a move changes it too, a frame finishing too; its progress never does
                s.BuildingRising[bc] = b.Rising;
                s.BuildingWrecked[bc] = b.Wrecked;
                s.BuildingStone[bc] = b.Material >= 1;
                {
                    var tk = sim.Content.Tables.Buildings[b.Kind];   // 19 Nov night: the tower's tier
                    // One ladder, two faces: the steps that keep the material are its "tier" here, the material its level below.
                    int tierN = sim.World.PlainTiers(b, taken: true);
                    var now = sim.World.TierOf(b, tk);
                    var next = sim.World.NextTier(b);
                    if (next != null && next.Material > 0) next = null;
                    s.BuildingChosenAmmo[bc] = sim.Map.EndlessAmmo ? sim.TowerAmmoOf(b.Id) : -1;
                    s.BuildingTier[bc] = tierN; s.BuildingTierMax[bc] = sim.World.PlainTiers(b, taken: false); s.BuildingTierModel[bc] = now?.Model ?? "";
                    s.BuildingNextRateScale[bc] = next?.RateScale ?? 1f; s.BuildingNextDamageScale[bc] = next?.DamageScale ?? 1f; s.BuildingNextHp[bc] = next?.Hp ?? 0f;
                }
                s.BuildingLevel[bc] = b.Material + 1;   // 17 Nov: 1 wood, 2 stone, 3 iron
                s.BuildingReload[bc] = b.Reload; s.BuildingTarget[bc] = b.TargetId; s.BuildingAmmoFraction[bc] = sim.State.AmmoFraction(b);
                // What a tower can shoot, an entry per kind of ammo, in feed order.
                s.BuildingShowsAmmo[bc] = st.BuildingKindOf(b).Role == BuildingRole.Tower;   // 13 Nov evening (world): every kind gets a feed table at Seal, so only a tower shows ammo
                st.TowerAmmo(b, ammoLines);
                int ammo = Math.Min(ammoLines.Count, RenderSnapshot.MaxAmmo);
                s.BuildingAmmoCount[bc] = (byte)ammo;
                for (int k = 0; k < ammo; k++)
                {
                    var line = ammoLines[k];
                    int at = bc * RenderSnapshot.MaxAmmo + k;
                    s.BuildingAmmoItem[at] = line.Item; s.BuildingAmmoShots[at] = line.Shots; s.BuildingAmmoMaxShots[at] = line.MaxShots;
                }
                s.BuildingStall[bc] = (byte)b.Stall;
                s.BuildingHoldFire[bc] = (byte)b.HoldFire;
                s.BuildingIdle[bc] = (byte)b.Idle;
                s.BuildingPaused[bc] = b.Paused;
                s.BuildingFocus[bc] = sim.FocusOf(b.Id);
                s.BuildingLight[bc] = (byte)b.Light; s.BuildingLightReason[bc] = (byte)b.LightReason;
                // A junction's sides, from its links: where a belt brings items in, where one takes them away.
                byte ins = 0, outs = 0;
                if (b.Kind == JunctionKind() || b.Kind == OverflowKind())
                    foreach (var l in sim.BuildingLinks(b.Id)) { if (l.Out) outs |= (byte)(1 << l.Side); else ins |= (byte)(1 << l.Side); }
                s.BuildingInSides[bc] = ins; s.BuildingOutSides[bc] = outs;
                s.BuildingLastOut[bc] = (byte)b.LastOutSide;
                s.BuildingUnloaderItem[bc] = b.UnloaderItem;
                s.BuildingLeverId[bc] = sim.World.LeverOf(b.Id); s.BuildingPulled[bc] = sim.World.LeverPulled(b.Id);   // 17 Nov, the lever switch
                s.BuildingLiveSide[bc] = sim.Content.Tables.Buildings[b.Kind].Switch ? sim.World.SwitchLiveSide(b) : -1;
                s.BuildingGateOpen[bc] = sim.World.GateOpen(b.Id); s.BuildingFilterItem[bc] = sim.World.FilterOf(b.Id); s.BuildingFilterSide[bc] = sim.Content.Tables.Buildings[b.Kind].BeltFilter ? sim.World.FilterSide(b) : -1; s.BuildingSignalOn[bc] = sim.World.SignalOn(b.Id);
                s.BuildingHeroBoost[bc] = Math.Max(0f, b.RateScale - 1f); s.BuildingHeroBoosted[bc] = b.RateScale > 1f; s.BuildingOutLinked[bc] = sim.World.FrontLinked(b); s.BuildingWatchesBelt[bc] = sim.World.WatchesBelt(b); s.BuildingEndBeside[bc] = endsBeside.Contains(i);   // 18 Nov (ui)   // 17 Nov, rules 32
                s.BuildingLastShot[bc] = b.LastShotItem;
                s.BuildingWorkNode[bc] = st.WorkingNodeId(b);
                // Hoppers: one per item inside (the ammo first for a tower), up to four.
                int hn = 0, hb = bc * RenderSnapshot.MaxHoppers;
                if (b.Stock != null)
                {
                    if (b.Ammo >= 0 && b.Ammo < b.Stock.Length && b.Stock[b.Ammo] > 0) { s.HopperItem[hb] = b.Ammo; s.HopperCount[hb] = b.Stock[b.Ammo]; hn = 1; }
                    for (int k = 0; k < b.Stock.Length && hn < RenderSnapshot.MaxHoppers; k++)
                        if (k != b.Ammo && b.Stock[k] > 0) { s.HopperItem[hb + hn] = k; s.HopperCount[hb + hn] = b.Stock[k]; hn++; }
                }
                s.HopperN[bc] = hn;
                bool tower = st.IsTower(b);
                s.BuildingId[bc] = b.Id; s.BuildingKind[bc] = b.Kind; s.BuildingRotation[bc] = b.Rotation;
                {
                    var bk = st.BuildingKindOf(b);
                    s.BuildingReach[bc] = tower ? sim.World.TowerReach(b)
                        : bk.WorkRadius > 0 ? bk.WorkRadius
                        : bk.WallRepairPerSecond > 0 ? bk.Range
                        : b.Kind == sim.Content.OutpostKind ? sim.Content.OutpostSeesRiftWithin : 0f;
                }
                s.BuildingX[bc] = b.Pos.x; s.BuildingY[bc] = b.Pos.y; s.BuildingHalf[bc] = b.Half; FillFootprint(s, bc, b); s.BuildingHp01[bc] = b.MaxHp > 0 ? b.Hp / b.MaxHp : 1;
                // Hopper size for every building that takes items in (towers, refiners, barracks), not only towers.
                s.BuildingHopper[bc] = tower ? b.StockTotal : 0; s.BuildingHopperMax[bc] = st.BuildingKindOf(b).HopperMax;
                // 14 Nov evening (router review C6: his router's card said "0 of 10 inside", a hopper it does not have): a router's items crossing it, out of what it holds.
                // 26 Nov (FTT-157 for FTT-095, one fact in one place): a store with its own stock holds up to its step's most, read from the rules, never copied by the drawing.
                if (st.BuildingKindOf(b).Role == BuildingRole.Merge) { s.BuildingHopper[bc] = b.CrossCount; s.BuildingHopperMax[bc] = b.Crossing?.Length ?? 0; } else if (sim.World.OwnStore(st.BuildingKindOf(b))) s.BuildingHopperMax[bc] = sim.World.StoreMaxOf(b, st.BuildingKindOf(b));
                s.BuildingMaxHp[bc] = b.MaxHp; s.BuildingRule[bc] = (byte)b.Rule; s.BuildingRallyX[bc] = b.Rally.x; s.BuildingRallyY[bc] = b.Rally.y;
                s.BuildingHopperItem[bc] = tower ? b.Ammo : -1; s.BuildingProgress[bc] = b.Progress; s.BuildingFed[bc] = tower ? b.FedPercent : -1;
                bc++;
            }
            if (bsig != buildingSig) { buildingSig = bsig; buildingVersion++; }
            s.BuildingCount = bc; s.BuildingVersion = buildingVersion;
        }

        // What is on the clock, every tick. In no version: progress moves all the time and nothing is remade for it.
        void FillSites(RenderSnapshot s)
        {
            var sites = sim.State.Sites;
            int n = Math.Min(sites.Length, s.SiteId.Length);
            for (int i = 0; i < n; i++)
            {
                var site = sites[i];
                s.SiteId[i] = site.Id; s.SiteProgress[i] = site.Progress; s.SiteDown[i] = site.Down; s.SiteMend[i] = site.Mend;
                s.SiteX[i] = site.Pos.x; s.SiteY[i] = site.Pos.y; s.SiteTree[i] = Hollowtide.Core.Ids.Kind(site.Id) == Hollowtide.Core.Ids.KindStatic;
            }
            s.SiteCount = n;
        }

        void FillFog(RenderSnapshot s)
        {
            var st = sim.State;
            // Fog
            var fog = st.Fog;
            if (s.FogVersion != fog.Version + 1 || s.Fog.Length != fog.Width * fog.Height)
            {
                s.FogVersion = fog.Version + 1; s.FogWidth = fog.Width; s.FogHeight = fog.Height; s.FogCell = fog.CellSize; s.FogOriginX = fog.Origin.x; s.FogOriginY = fog.Origin.y;
                if (s.Fog.Length != fog.Width * fog.Height) s.Fog = new byte[fog.Width * fog.Height];
                fog.Revealed.CopyTo(s.Fog);
            }
        }
    }
}
