using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class WorldGame
    {
        // Every sim event as the world sees it (type, id, amount), for the headless parade check (12 Nov). Null in play.
        public static System.Action<int, int, float> EventSeen;

        // What this frame's sim events look like: sparks, deaths, landings and the marks they leave.
        // This frame's resisted hits (sim c7d278a: Resisted follows its Hit), by enemy id and by spot, so the Hit before it and the
        // arrow's landing are drawn as a shrug (14 Nov, Yassine: "the arrow hitting him should do an animation on his skin to show he
        // resists"): no blood spark, a hard pale glint on the skin, the arrow breaking off instead of sticking.
        readonly HashSet<int> resistedNow = new HashSet<int>();
        readonly List<Vector2> resistedAt = new List<Vector2>();
        bool ResistedNear(float x, float y) { foreach (var p in resistedAt) if ((p.x - x) * (p.x - x) + (p.y - y) * (p.y - y) < 0.8f) return true; return false; }

        // 17 Nov (design: the ox head butt on every hit): every Hit an enemy deals plays its attack. After a wind-up the swing is
        // already timed to land then; with none (a boss, a kind with no wind-up) the attack starts at once, its blow on the hit.
        // Each blow is looked at two frames later: the attack pose shown (or the near body, drawn by feel) counts it; else the
        // kind is listed as hitting while idle (barshots).
        public int TrapHitsDrawn { get; private set; }
        public int RiftsWoken { get; private set; }   // RiftWoke seen (the rift wake scene)
        // 18 Nov (Yassine did not know the hero's aura existed): a tower his ring speeds up shows it. Light motes rising from its top
        // a few times a second, and a small gold speed chevron hovering over it; off the moment he walks away. Brighter at night.
        float boostEvery; public int TowersBoostedDrawn { get; private set; }
        static float lastShrugWord = -10f;   // the "resisted" or "immune" word: once a second for the whole screen
        readonly Dictionary<int, float> glintAt = new Dictionary<int, float>();
        void HeroBoost(RenderSnapshot s)
        {
            TowersBoostedDrawn = 0; boostEvery -= Time.deltaTime; bool emit = boostEvery <= 0f; if (emit) boostEvery = 0.18f;
            float night = Mathf.Clamp01(NightMood.Amount);
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (CleanShot || !s.BuildingHeroBoosted[i] || !FogRenderer.Revealed(s, s.BuildingX[i], s.BuildingY[i])) continue;   // the menu picture: no boost chevron
                TowersBoostedDrawn++;
                var root = buildings.Find(s.BuildingId[i]);
                float top = root != null ? WorldKit.Bounds(root).max.y : 3f;
                var foot = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                // 18 Nov pass (design: not told apart at a glance): louder. A warm pulsing glow on the ground round its foot, a chevron
                // twice the size, and twice the motes.
                marks.Now(GroundMarks.Kind.WarmGlow, foot + Vector3.up * 0.06f, 3.4f, 0.7f + 0.15f * Mathf.Sin(Time.time * 3f + i));
                marks.Now(GroundMarks.Kind.TargetArrow, new Vector3(foot.x, top + 1.1f + Mathf.Sin(Time.time * 4f + i) * 0.15f, foot.z), 1.1f, 0.8f + 0.2f * night);
                if (emit) for (int m = 0; m < 2; m++) marks.Spawn(GroundMarks.Kind.Spark, new Vector3(foot.x + Random.Range(-0.7f, 0.7f), top - 0.4f, foot.z + Random.Range(-0.7f, 0.7f)), 0.5f + 0.25f * night, 0.16f, 0.7f, 0.7f, 0.5f, Vector3.up * 2.2f);
            }
        }   // enemies drawn hurt by a stake trap (barshots)
        public static readonly Dictionary<string, int[]> StrikesByKind = new Dictionary<string, int[]>();   // kind: hits, attack shown, idle
        public static bool LogEnemyBlows;
        public static readonly List<(float time, bool charge, int id, int other, bool wall, float x, float y, int tick)> EnemyBlowLog = new List<(float, bool, int, int, bool, float, float, int)>();
        readonly List<(int slot, string kind, int frame, bool shown)> strikesToLook = new List<(int, string, int, bool)>();
        readonly float[] lastWindup = new float[8192], lastWindupLen = new float[8192];
        void Struck(RenderSnapshot cur, WorldEvent e, int attacker)
        {
            int s = SimIds.Slot(attacker);
            if (s < 0 || s >= cur.Enemies.High || !cur.Enemies.Alive[s]) return;
            int kind = cur.Enemies.Kind[s];
            string name = kind >= 0 && kind < runner.Sim.EnemyNames.Count ? runner.Sim.EnemyNames[kind] : "?";
            var at = WorldKit.ToWorld(e.X, e.Y, 0.9f);
            if (bossLook != null && bossLook.Owns(kind)) bossLook.Struck(s, at);
            else if (s < lastWindup.Length && Time.time - lastWindup[s] > lastWindupLen[s] + 0.3f) crowd.Swing(s, 0.08f);
            if (FogRenderer.Revealed(cur, e.X, e.Y)) marks.Spawn(GroundMarks.Kind.Spark, at, 0.6f, 0.15f, 0.2f, 0.2f, 0.15f);
            if (!StrikesByKind.TryGetValue(name, out var n)) StrikesByKind[name] = n = new int[3];
            n[0]++;
            strikesToLook.Add((s, name, Time.frameCount, false));
        }
        void LookAtStrikes()
        {
            for (int i = strikesToLook.Count - 1; i >= 0; i--)
            {
                var (s, name, frame, shown) = strikesToLook[i];
                shown |= (bossLook != null && bossLook.Attacking(s)) || (creatures != null && creatures.IsNear(s)) || crowd.ShownState(s) == 1;
                if (!shown && Time.frameCount - frame < 6) { strikesToLook[i] = (s, name, frame, false); continue; }
                StrikesByKind[name][shown ? 1 : 2]++;
                strikesToLook.RemoveAt(i);
            }
        }

        void PlayEvents(RenderSnapshot prev, RenderSnapshot cur)
        {
            LookAtStrikes();
            HeroBoost(cur);
            resistedNow.Clear(); resistedAt.Clear();
            foreach (var e in runner.Events)
                if (e.Type == EventTypes.Resisted) { resistedNow.Add(e.Id); resistedAt.Add(new Vector2(e.X, e.Y)); }
            foreach (var e in runner.Events)
            {
                EventSeen?.Invoke(e.Type, e.Id, e.Amount);
                HiddenOrSeen(cur, e);
                // Nothing in the fog makes a spark.
                if (!FogRenderer.Revealed(cur, e.X, e.Y)) continue;
                HitSparks(cur, e);
                if (Died(prev, e)) continue;
                BossMoves(cur, e);
                SmallMarks(cur, e);
                Landings(cur, e);
                Shots(cur, e);
                Breaks(e);
            }
        }

        // What an event does whether or not the player can see the place: the hero's work node, hits and flinches, the rift waking, the domes, piles, throws, the posed monsters.
        void HiddenOrSeen(RenderSnapshot cur, WorldEvent e)
        {
            // The node the hero works (sim: HeroGathered, Other the node id): his tool and clip follow it, not the nearest node.
            if (e.Type == EventTypes.HeroGathered && hero != null) hero.WorkNode = e.Other;
            // 18 Nov (queue 5a): an enemy hurt on a stake trap comes as TrapSprung (Id trap, Other the enemy, Amount dealt), not a
            // Hit: drawn hit the same way (flash and flinch away from the trap, a spark); sound plays its own TrapSprung row.
            if (e.Type == Hollowtide.Core.CoreEvents.TrapSprung && SimIds.IsEnemy(e.Other) && e.Amount > 0f)
            {
                int ts = SimIds.Slot(e.Other);
                crowd.Hit(ts, new Vector2(e.X, e.Y), false);   // away from the trap (sim ground coordinates, as LastShooterNear)
                bossLook?.Hit(ts);
                if (FogRenderer.Revealed(cur, e.X, e.Y)) { hits.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.7f)); TrapHitsDrawn++; }
            }
            if (e.Type == EventTypes.Hit && SimIds.IsEnemy(e.Other) && !SimIds.IsEnemy(e.Id) && !SimIds.IsBuilding(e.Id) && !SimIds.IsWall(e.Id)) Struck(cur, e, e.Other);   // buildings and walls: EnemyStruck below
            // sim 1bffd715 (the west rift sleeps until the first winter ends): it wakes at dawn. Its tear, glow and motes come back by
            // themselves as RiftDormant clears; here a rumble (the camera shakes) and, when the rift is off screen, the view drifts a
            // third of the way toward it so he sees which side woke.
            if (e.Type == (int)Hollowtide.Game.EventType.RiftWoke)
            {
                RiftsWoken++;
                var at = WorldKit.ToWorld(e.X, e.Y);
                rig?.Shake(0.35f, 1.4f);
                var cam = rig != null ? rig.Cam : null;
                var vp = cam != null ? cam.WorldToViewportPoint(at) : Vector3.zero;
                if (cam != null && (vp.z < 0f || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0.05f || vp.y > 0.95f))
                { rig.Locked = false; rig.Focus = Vector3.Lerp(rig.Focus, at, 0.35f); }
                marks.Spawn(GroundMarks.Kind.PurpleGlow, at, 0.9f, 6f, 1.6f, 1.2f, 0.9f);
            }
            // sim 40ce053f: every blow at a building or wall (a building's Hit comes once a second only).
            if (e.Type == Hollowtide.Core.CoreEvents.EnemyStruck && SimIds.IsEnemy(e.Id)) Struck(cur, e, e.Id);
            if (e.Type == (int)Hollowtide.Game.EventType.DomeUp || e.Type == (int)Hollowtide.Game.EventType.DomeDown || e.Type == (int)Hollowtide.Game.EventType.DomeCracked || e.Type == (int)Hollowtide.Game.EventType.DomeRestored || e.Type == EventTypes.Bounced || e.Type == EventTypes.Hit) DomeEvent(cur, e);
            if (e.Type >= (int)Hollowtide.Game.EventType.ClimbStarted && e.Type <= (int)Hollowtide.Game.EventType.ClimbBlocked) PileEvent(cur, e);   // rules 61: the climb stages
            if (e.Type == (int)Hollowtide.Game.EventType.Loaded || e.Type == (int)Hollowtide.Game.EventType.ThrownLanded) ThrowEvent(cur, e);   // rules 68: a runner thrown by a catapult
            if (e.Type == (int)Hollowtide.Game.EventType.FuseLit || e.Type == (int)Hollowtide.Game.EventType.Exploded) ExploderEvent(cur, e);   // rules 54: FuseLit, Exploded
            PosedEvent(cur, e);   // every posed monster (wind up, strike) and the thrown skulls: one presenter, WorldGame.Posed.cs
            // 18 Nov (sim asks): the oxcharge scene logs every enemy blow and charge with what it struck (Other) and whether that
            // is a wall or gate piece.
            if (LogEnemyBlows && SimIds.IsEnemy(e.Id) && (e.Type == Hollowtide.Core.CoreEvents.EnemyStruck || e.Type == EventTypes.ChargeStarted))
                EnemyBlowLog.Add((Time.time, e.Type == EventTypes.ChargeStarted, e.Id, e.Other, SimIds.IsWall(e.Other), e.X, e.Y, cur.Tick));
        }

        // The spark of a hit or a death, the glint of a resisted arrow, a looted ruin, a wall's ruin.
        void HitSparks(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type == EventTypes.Died || (e.Type == EventTypes.Hit && !resistedNow.Contains(e.Id))) hits.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.0f));
            if (e.Type == EventTypes.Resisted && SimIds.IsEnemy(e.Id))
            {
                // The glint: two hard pale sparks on the skin at the hit point, the second a little out, as the arrow glances off.
                var at = WorldKit.ToWorld(e.X, e.Y, 1.0f);
                // One calm glint per enemy at most every 0.6 s, however many arrows a volley lands on it.
                if (!glintAt.TryGetValue(e.Id, out var gt) || Time.time - gt >= 0.6f)
                {
                    glintAt[e.Id] = Time.time;
                    marks.Spawn(GroundMarks.Kind.Spark, at, 0.75f, 0.2f, 0.18f, 0.18f, 0.12f);
                    marks.Spawn(GroundMarks.Kind.Spark, at + Vector3.up * 0.35f + Random.insideUnitSphere * 0.25f, 0.4f, 0.1f, 0.3f, 0.3f, 0.2f, Vector3.up * 1.5f);
                    if (glintAt.Count > 4096) glintAt.Clear();
                }
                crowd.Hit(SimIds.Slot(e.Id), LastShooterNear(cur, e.X, e.Y), true);
                // 18 Nov (night 8, 113 shield husks: dozens of "resisted" words hid the crowd): the glint marks each enemy, the word
                // is shown at most once a second for the whole screen.
                if (Time.unscaledTime - lastShrugWord >= 1f) { lastShrugWord = Time.unscaledTime; try { Shrugged?.Invoke(e.Id, new Vector2(e.X, e.Y), false); } catch (System.Exception) { } }
            }
            if (e.Type == EventTypes.RuinLooted) LootRuinNear(e.X, e.Y);
            if (e.Type == EventTypes.WallDestroyed) walls?.Destroyed(e.Id);   // feel d7aaf6fe: its ruin where it stood, a few seconds
        }

        // The death played out where it fell. True when nothing else of this event is drawn (the hero, our units).
        bool Died(RenderSnapshot prev, WorldEvent e)
        {
            // The death played out where it fell (facing from the last frame it was alive).
            if (e.Type == EventTypes.Died)
            {
                if (e.Other == 3) return true;   // the hero has his own look and respawn
                if (e.Other == 1) EnemyDeath(e);
                if (e.Other == 1 && bossLook != null && bossLook.Owns(e.Kind)) bossLook.Died(SimIds.Slot(e.Id));
                if (e.Other == 1 && creatures != null && creatures.Owns(e.Kind)) creatures.Died(SimIds.Slot(e.Id));
                if (e.Other == 1) EnemyPresence.Died(SimIds.Slot(e.Id));   // a posed body leaves lying (EnemyPresence)
                int slot = SimIds.Slot(e.Id);
                if (e.Other == 2) { units.Died(slot); return true; }   // our units fall as real models (UnitLook)
                var movers = prev.Enemies;
                float face = slot < movers.High && movers.Alive[slot] ? movers.Facing[slot] : 0f;
                crowd.AddCorpse(e.Kind, e.X, e.Y, face);
            }
            return false;
        }

        // An enemy hit (flash and flinch), the bosses' moves, a wind-up.
        void BossMoves(RenderSnapshot cur, WorldEvent e)
        {
            // An enemy hit: flash and flinch (an enemy id has kind 1 in bits 16 to 19, its slot in the low 16).
            if (e.Type == EventTypes.Hit && SimIds.IsEnemy(e.Id)) { bossLook?.Hit(SimIds.Slot(e.Id)); creatures?.Hit(SimIds.Slot(e.Id)); }
            // The bosses: the hound's leap, the dragon's fire breath, the ox's charge, the colossus's crush.
            if (e.Type == EventTypes.EnemyLeapt) bossLook?.Leapt(SimIds.Slot(e.Id), e.Amount);
            if (e.Type == EventTypes.FireBreath) bossLook?.Breathed(SimIds.Slot(e.Id), e.Kind, e.Other, e.Amount);
            if (e.Type == EventTypes.ChargeHit)
            {
                bossLook?.ChargeLanded(SimIds.Slot(e.Id), WorldKit.ToWorld(e.X, e.Y), e.Kind == 1);
                // The wall piece bursts: planks thrown from its whole height.
                if (e.Kind == 1) { planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.4f)); planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.9f)); planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.5f)); }
            }
            if (e.Type == EventTypes.ChargeStarted) bossLook?.Charged(SimIds.Slot(e.Id), e.Amount);
            if (e.Type == EventTypes.GroundCrushed) bossLook?.Stomped(SimIds.Slot(e.Id), e.Amount);
            if (e.Type == EventTypes.Hit && SimIds.IsEnemy(e.Id)) crowd.Hit(SimIds.Slot(e.Id), LastShooterNear(cur, e.X, e.Y), e.Kind == DamageKinds.Fire || e.Kind == DamageKinds.Holy || e.Kind == DamageKinds.Rock);
            // A wind-up before a blow: the enemy holds still, and its attack clip is timed to it.
            if (e.Type == EventTypes.AttackWindup && SimIds.IsEnemy(e.Id))
            {
                float secs = e.Other / 20f;   // ticks to seconds (20 ticks a second)
                int ws = SimIds.Slot(e.Id);
                NoteWindupSpot(e.Id, e.X, e.Y);
                if (ws >= 0 && ws < lastWindup.Length) { lastWindup[ws] = Time.time; lastWindupLen[ws] = secs; }
                crowd.Swing(ws, secs);   // the attack clip, timed so the blow lands when the sim deals the damage
            }
        }

        // Small marks: a unit sent away, the hero recalled, a node grown back, sunburn, a shot that bounced, a shield spark, a burst where a hit lands.
        void SmallMarks(RenderSnapshot cur, WorldEvent e)
        {
            // A unit sent away (sim bd7170c, no death): a puff of dust and a pale wisp rising where it stood, no fall.
            if (e.Type == EventTypes.UnitDismissed)
            {
                marks.Spawn(GroundMarks.Kind.DustRing, WorldKit.ToWorld(e.X, e.Y), 0.4f, 1.6f, 0.6f, 0.6f, 0.4f);
                marks.Spawn(GroundMarks.Kind.Wisp, WorldKit.ToWorld(e.X, e.Y, 0.6f), 0.5f, 0.3f, 1.1f, 1.1f, 0.8f, Vector3.up * 1.2f);
            }
            // The hero recalled to the fire: a warm ring where he arrives.
            if (e.Type == EventTypes.HeroRecalled)
                marks.Spawn(GroundMarks.Kind.HolyRing, WorldKit.ToWorld(e.X, e.Y), 0.6f, 3f, 0.7f, 0.7f, 0.5f);
            // A bare tree or rock has grown back: a small puff where it stands.
            if (e.Type == EventTypes.NodeRegrown && FogRenderer.Revealed(cur, e.X, e.Y))
                marks.Spawn(GroundMarks.Kind.Mist, WorldKit.ToWorld(e.X, e.Y), 0.5f, 1.4f, 0.8f, 0.8f, 0.5f, default, 0.4f);
            if (e.Type == EventTypes.SunburnStarted) crowd.SunburnUntil[SimIds.Slot(e.Id)] = Time.time + 5f;
            // A shot that did no harm (Bounced): a husk lifts its shield, a white spark where the arrow struck and a flinch.
            if (e.Type == EventTypes.Bounced && SimIds.IsEnemy(e.Id))
            {
                crowd.Hit(SimIds.Slot(e.Id), LastShooterNear(cur, e.X, e.Y), true);
                marks.Spawn(GroundMarks.Kind.Spark, WorldKit.ToWorld(e.X, e.Y, 0.9f), 0.5f, 0.15f, 0.2f, 0.2f, 0.15f);
            }
            // A soldier with a shield (its look row) takes a blow on it: a white spark.
            if (e.Type == EventTypes.Hit && SimIds.IsUnit(e.Id))
            {
                int us = SimIds.Slot(e.Id);
                var un = cur.Units;
                if (us < un.High && un.Alive[us] && un.Kind[us] >= 0 && un.Kind[us] < runner.Sim.UnitNames.Count && LookTable.Unit(runner.Sim.UnitNames[un.Kind[us]])?.Shield == true)
                    marks.Spawn(GroundMarks.Kind.Spark, WorldKit.ToWorld(e.X, e.Y, 0.9f), 0.45f, 0.12f, 0.2f, 0.2f, 0.15f);
            }
            // Landings: fire, frost and rock hits burst;
            // a rock on screen shakes the camera a little.
            if (e.Type == EventTypes.Hit)
            {
                var at = WorldKit.ToWorld(e.X, e.Y, 0.6f);
                var ground = WorldKit.ToWorld(e.X, e.Y);
                if (e.Kind == DamageKinds.Fire) booms.Spawn(at);
                else if (e.Kind == DamageKinds.Frost) frosts.Spawn(at);
                else if (e.Kind == DamageKinds.Rock) dusts.Spawn(at);
            }
        }

        // Every shot that comes down, and what climbs out of a rift mother.
        void Landings(RenderSnapshot cur, WorldEvent e)
        {
            // Every shot that comes down, hit or miss (the sim's ProjectileLanded): the landing for
            // its kind, sized by its splash radius, the frost mark lasting its effect time.
            if (e.Type == EventTypes.PhaseChanged && e.Kind == 0) DawnClear();   // 19 Nov: the battlefield cleared at dawn
            if (e.Type == EventTypes.ProjectileLanded)
            {
                string shot = e.Kind >= 0 && e.Kind < runner.Sim.ProjectileNames.Count ? runner.Sim.ProjectileNames[e.Kind] : "";
                var ground = WorldKit.ToWorld(e.X, e.Y);
                float radius = e.Amount, seconds = e.Other / 1000f;
                // What it leaves is its shots row's "landing" (21 Nov: the names were typed here): an arrow stays stuck a moment (a
                // resisted one broke off), fire burns (a cone's reach is not a splash: its "scorch" caps the mark), frost chills, a rock
                // leaves its crater and shakes the view ("shake"), or by where it falls in the view ("shakeNear", the skull rock).
                var row = LookTable.Shot(shot);
                string landing = LookTable.S(row, "landing");
                if (landing == "stuck" && !ResistedNear(e.X, e.Y)) StickArrow(e.X, e.Y);
                radius = Mathf.Min(radius, LookTable.F(row, "scorch", radius));
                if (landing == "burn") Landing.Fire(marks, ground, this, radius);
                else if (landing == "chill") Landing.Frost(marks, ground, this, radius, seconds);
                else if (landing == "crater")
                {
                    Landing.Rock(marks, ground, this, radius);
                    if (LookTable.Block(row, "blast") != null) Landing.Blast(marks, ground, this, radius, (key, or) => LookTable.F(LookTable.Block(row, "blast"), key, or), key => LookTable.S(LookTable.Block(row, "blast"), key));   // 26 Nov: a real explosion, values on the row
                    if (LookTable.Is(row, "debris")) ThrowDebris(shot, ground, radius);   // its own parts thrown out burning (WorldGame.Windup)
                    if (LookTable.F(row, "shake", 0f) is float sh && sh > 0f) rig.Shake(sh);
                    if (LookTable.F(row, "shakeNear", 0f) is float near && near > 0f) ShakeAt(ground, near, near);
                }
            }
            // The rift mother drops a runner: a purple burst where it climbs out.
            if (e.Type == EventTypes.EnemySpawned) Landing.Spawn(marks, WorldKit.ToWorld(e.X, e.Y), this);
        }

        // An enemy leaving the Range, shots fired by units and enemies, the hero's swing, the flame cone and the holy pulse.
        void Shots(RenderSnapshot cur, WorldEvent e)
        {
            // The Range (sim 80d85382, 79f79c3a): EnemyLeft (82) at the lane's end (Amount 0) or held at an unbreakable wall (1): a pale
            // puff where it went, no body (it never died, so nothing is left lying).
            if (e.Type == (int)Hollowtide.Game.EventType.EnemyLeft) { var at = WorldKit.ToWorld(e.X, e.Y); marks.Spawn(GroundMarks.Kind.DustRing, at, 0.6f, 2.5f, 0.5f, 0.35f, 0.25f); LeftSeen++; }
            // The holy pulse: a ring that grows from the tower to its 6 m reach, with rising shafts.
            // One of our units shot: an archer's shoot, reload, aim starts now (UnitLook).
            if (e.Type == EventTypes.ShotFired && SimIds.IsUnit(e.Id)) units.Shot(SimIds.Slot(e.Id));
            // A baked enemy archer (12 Nov): shoot, reload, aim and the drawn fire arrow from its baked poses.
            if (e.Type == EventTypes.ShotFired && SimIds.IsEnemy(e.Id)) crowd.Shot(SimIds.Slot(e.Id));
            if (e.Type == EventTypes.FireArrowDraw && SimIds.IsEnemy(e.Id))
            {
                crowd.StartFireDraw(SimIds.Slot(e.Id), e.Amount);
                // 12 Nov: a test run says each draw, so a picture of the burning arrow can be timed and checked.
                if (TestRun.Muted) Debug.Log($"fire draw: enemy slot {SimIds.Slot(e.Id)} at {Time.time:F2}, {e.Amount:F1} s, near {(creatures != null && creatures.IsNear(SimIds.Slot(e.Id)) ? "live" : "baked")}");
            }
            // The hero's sword swing (sim MeleeSwing): one slice toward the aim; feel draws the arc it hits (SwingArc).
            if (e.Type == EventTypes.MeleeSwing && e.Id == cur.HeroId && cur.HeroId != 0) hero?.Swung(e.Other);
            string fired = e.Type == EventTypes.ShotFired && e.Kind >= 0 && e.Kind < runner.Sim.ProjectileNames.Count ? runner.Sim.ProjectileNames[e.Kind] : null;
            if (FeelHooks.ConeShot(fired)) FlameCone(cur, e, SimIds.IsUnit(e.Id) ? 4f : 5f, SimIds.IsUnit(e.Id) ? 4 : 8);
            if (LookTable.ShotIs(fired, "pulse")) Landing.Holy(marks, WorldKit.ToWorld(e.X, e.Y), this);
        }

        // A tink, a building shaken or broken, a belt broken, a sunburn.
        void Breaks(WorldEvent e)
        {
            // A hit that did nothing (immune or armoured): a small grey tink, no flash.
            if (e.Type == EventTypes.Bounced) tinks.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.1f));
            else if (e.Type == EventTypes.BuildingDamaged) { buildings.Shake(e.Id); hits.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.6f)); }
            else if (e.Type == EventTypes.BuildingDestroyed) { planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.2f)); planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.6f)); }
            else if (e.Type == EventTypes.BeltDestroyed) planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.4f));
            else if (e.Type == EventTypes.SunburnStarted) burns.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.9f));
        }
    }
}
