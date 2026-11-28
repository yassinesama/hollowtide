using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed class Clock
    {
        public int Tick;
        /// <summary>Day number, 1 to the last night. Night n belongs to day n.</summary>
        public int Day;
        public Phase Phase;
        /// <summary>The rift (index in the map's list) that sends tonight on a oneRiftPerNight map, from dusk to dawn; -1 every open rift.</summary>
        public int ActiveRift = -1;
        /// <summary>The night's time is up but a necromancer still lives, so dawn waits until he dies (SecondsLeftInPhase stays 0).</summary>
        public bool NightHeld;
        public float SecondsLeftInPhase;
        public int SeasonIndex;
        public string Season;
        public int Speed;
        public int TotalNights;
        /// <summary>16 Nov: the moon of the night under way, else of the coming night: Forms.Night (none), FullMoon or BloodMoon.</summary>
        [SaveAdded(7)] public byte Moon;
        /// <summary>19 Nov night, rules 75: the boss's enemy kind the night under way or the coming one (from dusk) brings, -1 none; set at dusk or when one appears, cleared at dawn.</summary>
        [SaveAdded(25)] public int BossComing = -1;
        /// <summary>19 Nov night: day 1 is held by the opening's steps (no clock: SecondsLeftInPhase does not run); the screen hides the day's clock.</summary>
        [SaveAdded(26)] public bool DayHeld;
    }

    public sealed class HearthfireView
    {
        public int Id;
        public Vec2 Pos;
        public int Level;
        public int MaxLevel;
        public int UnitCap;
        public bool Lit;
        /// <summary>Hit points of the ring around it. At 0 it goes out and the run is lost.</summary>
        public float Hp, MaxHp;
        /// <summary>What the next level costs, one line per item (empty at the top level), paid from the pile by GrowHearthfire. Reused: copy to keep.</summary>
        public readonly List<CoreBillLine> Bill = new List<CoreBillLine>();
        /// <summary>Wood in the pile toward the next level (capped at what it asks), and how much GrowHearthfire spends for it (0 at the top).</summary>
        public int WoodFed, WoodToNext;
        public float RevealRadius;
    }

    public struct CoreBillLine
    {
        public int Item, Count, Delivered;
        /// <summary>Always 0 since one wood (16 Nov), and read by nobody. Kept because saves hold bill lines with it: a field taken out of this struct would misread every save.</summary>
        public int FromPlanks;
    }

    /// <summary>
    /// What the screen reads. A read-only view over the sim's live arrays, valid until the next Tick(); it allocates nothing.
    /// Lists of moving things are the Core stores: loop slot 0 to High, skip slots where IsAlive is false.
    /// </summary>
    public sealed partial class State
    {
        readonly Sim sim;
        readonly Tables t;

        public readonly Clock Clock = new Clock();
        public readonly HearthfireView Hearthfire = new HearthfireView();
        public readonly HeroView Hero = new HeroView();
        public readonly TutorialView Tutorial = new TutorialView();
        public Outcome Outcome { get; private set; }
        /// <summary>The ring this run loaded: the map's maxRing when it sets one, otherwise the build's.</summary>
        public int Ring => sim.Content.MaxRing;

        public EnemyStore Enemies => sim.World.Enemies;
        public ProjectileStore Projectiles => sim.World.Projectiles;
        /// <summary>Includes the hero (Special is true for him); skip special units in a plain unit list.</summary>
        public UnitStore Units => sim.World.Units;
        public StructStore<Building> Buildings => sim.World.Buildings;
        /// <summary>World units in one tile: divide a world length by it to show it in tiles.</summary>
        public float TileSize => sim.World.Grid.CellSize;
        /// <summary>19 Nov night: the plain game's day checklist rows (id, done, why), empty in a guided game or when there is nothing to show. Reused: copy to keep.</summary>
        public IReadOnlyList<ChecklistRow> DayChecklist => sim.Checklist;
        /// <summary>Terrain per path cell (0 ground, 1 water, 2 water that freezes), for drawing the lake.</summary>
        public Grid Grid => sim.World.Grid;

        /// <summary>The pile as counts per item index (fast). Names: ItemName(i).</summary>
        public ReadOnlySpan<int> PileByItem => sim.World.Pile;

        readonly Dictionary<string, int> pile = new Dictionary<string, int>();
        readonly Dictionary<string, int> stats = new Dictionary<string, int>();

        /// <summary>The pile by item name. The same dictionary all run long, refreshed every tick and on every read (keeping a reference is fine).</summary>
        public Dictionary<string, int> Pile { get { RefreshCounts(); return pile; } }

        /// <summary>
        /// Counters for the end screen, the same dictionary all run long, refreshed every tick and on every read: enemiesKilled, itemsProduced, towersLost,
        /// buildingsLost, wallsLost, unitsLost, shotsFired, nightsSurvived, wreckedRebuilt, spawnsDelayed, projectilesSkipped.
        /// </summary>
        public Dictionary<string, int> Stats { get { RefreshCounts(); return stats; } }

        void RefreshCounts()
        {
            var p = sim.World.Pile;
            for (int i = 0; i < p.Length; i++) pile[t.Items[i]] = p[i];
            var s = sim.World.Stats;
            stats["enemiesKilled"] = s.EnemiesKilled;
            stats["itemsProduced"] = s.ItemsProduced;
            stats["towersLost"] = s.TowersLost;
            stats["buildingsLost"] = s.BuildingsLost;
            stats["wallsLost"] = s.WallsLost;
            stats["unitsLost"] = s.UnitsLost;
            stats["shotsFired"] = s.ShotsFired;
            stats["nightsSurvived"] = sim.nightsSurvived;
            stats["wreckedRebuilt"] = s.WrecksRebuilt;
            stats["spawnsDelayed"] = s.SpawnsDelayed;
            stats["endlessSpawned"] = sim.rateSpawned;   // spawned by the live rates (the endless block and the sliders)
            stats["projectilesSkipped"] = s.ProjectilesSkipped;
        }

        internal State(Sim sim)
        {
            this.sim = sim;
            t = sim.Content.Tables;
        }

        // ----- names for the ints in the stores and events -----

        public string ItemName(int i) => t.Items[i];
        public string ProjectileName(int i) => t.Projectiles[i];
        public string NodeKindName(int i) => t.NodeKinds[i];

        public string EnemyKindName(int i) => i >= 0 && i < t.Enemies.Count ? t.Enemies[i].Name : null;
        public string UnitKindName(int i) => i >= 0 && i < t.Units.Count ? t.Units[i].Name : null;
        public string BuildingKindName(int i) => i >= 0 && i < t.Buildings.Count ? t.Buildings[i].Name : null;
        public string WallKindName(int i) => i >= 0 && i < t.Walls.Count ? t.Walls[i].Name : null;
        public string SeasonName(int i) => sim.Content.Calendar.Seasons[i].Name;
        public string DamageKindName(int i) => DamageKinds.Name((DamageKind)i);
        public int ItemIndex(string name) => t.Items.Find(name);
        public int BuildingKindIndex(string name) => t.FindBuilding(name);
        public int ItemCount => t.Items.Count;

        /// <summary>The kind of thing an id points at (Ids.KindEnemy, Ids.KindBuilding...).</summary>
        public int KindOfId(int id) => Ids.Kind(id);

        internal void Refresh()
        {
            RefreshCounts();
            RefreshNextNight();
            RefreshEnemyRoad();
            RefreshBurning();
            sim.FillTutorialView(Tutorial);
            sim.FillChecklist();   // 19 Nov night: the plain game's day checklist (Sim.Checklist.cs)
            var c = Clock;
            c.Tick = sim.World.Tick;
            c.Day = sim.day;
            c.Phase = sim.phase;
            c.ActiveRift = sim.activeRift;
            c.NightHeld = sim.nightHeld;
            c.DayHeld = sim.dayHeld;
            c.BossComing = sim.bossTonight;   // rules 75
            c.SecondsLeftInPhase = sim.phaseTicksLeft * SimTime.Dt;
            c.SeasonIndex = sim.seasonIndex;
            c.Season = sim.Season.Name;
            c.Speed = sim.speed;
            c.Moon = sim.phase == Phase.Night ? sim.World.MoonTonight : sim.ComingMoon();   // 16 Nov: the dusk banner's moon
            c.TotalNights = sim.Map.NoWin ? 0 : sim.Map.LastNight > 0 ? sim.Map.LastNight : sim.Content.Calendar.TotalNights;   // 16 Nov: the map's lastNight when it has one; 0 nights without end
            Outcome = sim.outcome;

            var h = Hearthfire;
            ref readonly Building hf = ref sim.World.Goal;
            var levels = sim.Content.HearthfireLevels;
            h.Id = hf.Id;
            h.Pos = hf.Pos;
            h.Level = sim.hearthfireLevel;
            h.MaxLevel = levels.Count;
            h.UnitCap = sim.UnitCap;
            h.Lit = sim.lit;
            h.Hp = hf.Hp;
            h.MaxHp = hf.MaxHp;
            int spareForFire = sim.World.PaysStandIn >= 0 ? Math.Max(0, sim.World.PileOf(sim.World.PaysStandIn)) * sim.World.StandInRate : 0; // a plank pays two wood (11 Nov)
            h.WoodFed = sim.Content.Wood >= 0 ? Math.Min(sim.World.PileOf(sim.Content.Wood) + spareForFire, sim.WoodToNextLevel) : 0;
            h.WoodToNext = sim.WoodToNextLevel;
            h.RevealRadius = sim.HearthfireRevealRadius;
            h.Bill.Clear();
            int billPlanks = 0;
            foreach (var (item, count) in sim.CoreBill) if (item >= 0 && item == sim.World.PaysStandIn) billPlanks += count;
            foreach (var (item, count) in sim.CoreBill)
            {
                if (item < 0) continue;
                if (item == sim.Content.Wood && sim.World.PaysStandIn >= 0)
                {
                    int wood = sim.World.PileOf(item), spare = Math.Max(0, sim.World.PileOf(sim.World.PaysStandIn) - billPlanks);
                    int rate = sim.World.StandInRate, fromWood = Math.Min(count, wood), fromPlanks = Math.Min((count - fromWood + rate - 1) / rate, spare);
                    h.Bill.Add(new CoreBillLine { Item = item, Count = count, Delivered = Math.Min(count, fromWood + fromPlanks * rate) });
                }
                else h.Bill.Add(new CoreBillLine { Item = item, Count = count, Delivered = Math.Min(count, sim.World.PileOf(item)) });
            }

            var he = Hero;
            var cfg = sim.Content.Hero;
            he.Id = sim.heroUnitId;
            he.Pos = sim.heroPos;
            he.Facing = sim.heroFacing;
            he.MaxHp = cfg.Hp;
            he.Hp = sim.World.Units.TryResolve(sim.heroUnitId, out int us) ? sim.World.Units.hp[us] : 0;
            he.Weapon = sim.weapon;
            for (int i = 0; i < 2; i++) { he.StackItems[i] = sim.slotItem[i]; he.StackCounts[i] = sim.slotCount[i]; }
            int first = sim.slotCount[0] > 0 ? 0 : (sim.slotCount[1] > 0 ? 1 : 0);
            he.StackItem = sim.slotItem[first];
            he.StackCount = sim.slotCount[first];
            he.StackMax = sim.HeroStackMax;
            he.State = sim.heroState;
            he.Idle = sim.heroIdle;
            he.TaskNode = sim.HeroTaskNode;
            he.RespawnIn = sim.heroRespawnTicks * SimTime.Dt;
            he.RecallIn = sim.heroRecallTicks * SimTime.Dt;
            he.Healing = sim.World.Units.TryResolve(sim.heroUnitId, out int healSlot) && sim.World.Units.Healing[healSlot];
            he.AuraRadius = cfg.AuraRadius;
            he.RevealRadius = cfg.RevealRadius;
            int heroTick = sim.World.Units.TryResolve(sim.heroUnitId, out int hsl) ? sim.World.Units.lastShotTick[hsl] : -100000;
            he.SinceLastShot = (sim.World.Tick - heroTick) * SimTime.Dt;
            // Never during an action (gathering, handing over, mending): the look follows the hands.
            he.Shooting = he.SinceLastShot <= 0.5f && !(sim.World.Units.TryResolve(sim.heroUnitId, out int hbusy) && sim.World.Units.holdFire[hbusy]);
            he.HasMoveTarget = sim.HeroMoving;
            he.MoveTarget = sim.HeroMoveTarget;
        }
    }
}
