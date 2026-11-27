#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his bar for a night and his reward, through design): what each night did, read from the game's own events (fed by
    /// ConceptCredit.Observe, which Tournament already calls): per tower the seconds it stood with no shots, the shots it fired and the
    /// items those took, the damage it dealt; the damage walls took, the wall pieces lost, and what the day's repairs cost. One line a
    /// night in the log ("[night] ..."), the numbers in Nights, the last night's in Facts.
    /// </summary>
    public sealed partial class PlanBot
    {
        public sealed class TowerNight { public string Kind = ""; public Vec2 At; public int EmptySeconds, Shots; public float Ammo, Dealt; public int StoodDay, StoodSecond = -1; }
        /// <summary>When each tower first stood (built, no longer rising): day and second of that day's clock.</summary>
        readonly Dictionary<int, (int day, int second)> stood = new Dictionary<int, (int, int)>();
        public sealed partial class NightLine
        {
            public int Night;
            public readonly Dictionary<int, TowerNight> Towers = new Dictionary<int, TowerNight>();
            public float WallsTaken, RepairCost, HeroDealt; public int WallsLost;
            /// <summary>Wall pieces and buildings mended (need:repair) since the night before began, as RepairCost is counted.</summary>
            public int WallsMended, BuildingsMended;
            /// <summary>
            /// His question on wall pieces (24 Nov), counted, nothing judged. RoadOpen: seconds of the night in which a live rift has a way in on foot that
            /// breaks nothing; RoadClear: seconds in which its road (the rules' own traced way, which runs through a wall when that is quicker) meets no wall or
            /// gate; both only for a rift on whose road a wall stood at some time of the game. LetIn: monsters on foot that walked over a fallen
            /// piece toward the fire, each once. PutBack: pieces lost this night that stood again before the next dusk (restored or laid anew, not mended).
            /// LostPrice: what it costs by the rows to restore the pieces lost, item by item; LostWood: its wood, planks at the rate they stand in for wood.
            /// Blocks have no wood rate in the game, so they stay in LostPrice.
            /// </summary>
            public int RoadOpen, RoadClear, LetIn, PutBack;
            public float LostWood;
            /// <summary>
            /// 26 Nov (card wall-facts, the reward draft's wall terms). Open: seconds of the night in which any live rift has a way on foot to the fire
            /// that breaks nothing, walled or never walled. LetInDamage: over the monsters on foot let in (over a fallen piece, or striking the fire),
            /// each once, what each can do in a second once inside (InsideDamageASecond). TowersLost: what the towers the monsters wrecked cost with
            /// their steps (World.Worth), item by item, counted as each falls; TowersLostPrice: the same as one number (WoodWorth).
            /// </summary>
            public int Open;
            public float LetInDamage, TowersLostPrice;
            public readonly Dictionary<string, int> TowersLost = new Dictionary<string, int>();
            public readonly Dictionary<string, int> LostPrice = new Dictionary<string, int>();
            internal readonly List<(Vec2 mid, bool back)> Lost = new List<(Vec2, bool)>();
            internal readonly HashSet<int> Inside = new HashSet<int>();
            public string Line() => $"night {Night}: {Towers.Count} towers, empty seconds {(Towers.Count == 0 ? 0 : Towers.Values.Max(t => t.EmptySeconds))} worst {(Towers.Count == 0 ? 0 : Towers.Values.Average(t => t.EmptySeconds)):0} mean, ammo {Towers.Values.Sum(t => t.Ammo):0}, dealt {Towers.Values.Sum(t => t.Dealt):0}; walls took {WallsTaken:0}, lost {WallsLost}; repairs cost {RepairCost:0}; open {Open} s, let in {LetIn} ({LetInDamage:0} a second), towers lost worth {TowersLostPrice:0}"
                + "; " + string.Join(", ", Towers.Values.Select(t => $"{t.Kind.Replace('_', ' ')} ({t.At.x:0},{t.At.y:0}) stood day {t.StoodDay} t={t.StoodSecond}s, empty {t.EmptySeconds} s, {t.Shots} shots, dealt {t.Dealt:0}"));
        }
        public readonly List<NightLine> Nights = new List<NightLine>();
        NightLine? tonight;
        float repairSpentBefore; int wallsMended, wallsMendedBefore, repairedBefore;

        TowerNight TowerOf(NightLine n, int id)
        {
            if (n.Towers.TryGetValue(id, out var t)) return t;
            t = new TowerNight();
            if (St.Buildings.TryResolve(id, out int s)) { t.Kind = T.Buildings[St.Buildings.Items[s].Kind].Name; t.At = St.Buildings.Items[s].Pos; }
            if (stood.TryGetValue(id, out var when)) { t.StoodDay = when.day; t.StoodSecond = when.second; }
            return n.Towers[id] = t;
        }

        /// <summary>Once a second: a night begins (the day's repair cost closes), each tower with no shots counts a second, a night ends (its line is logged).</summary>
        void NightSecond()
        {
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Rising && St.IsTower(St.Buildings.Items[s]) && !stood.ContainsKey(St.Buildings.Items[s].Id))
                    stood[St.Buildings.Items[s].Id] = (St.Clock.Day, St.Clock.Tick / SimTime.TicksPerSecond);
            NoteDry();
            GarrisonSecond();
            bool night = St.Clock.Phase == Phase.Night;
            WallSecond(night);
            if (night && tonight == null)
            {
                var rp = Credit.Of("repair"); float spent = rp.Wood + rp.Planks + rp.Stone;
                tonight = new NightLine { Night = St.Clock.Day, RepairCost = spent - repairSpentBefore, WallsMended = wallsMended - wallsMendedBefore, BuildingsMended = Repaired - wallsMended - (repairedBefore - wallsMendedBefore) };
                repairSpentBefore = spent; wallsMendedBefore = wallsMended; repairedBefore = Repaired;
                Nights.Add(tonight); wereAt.Clear(); GarrisonNightStarts(tonight);
            }
            if (!night && tonight != null) { Log.Add("[night] " + tonight.Line()); NoteStarved(tonight); tonight = null; }
            if (tonight == null) return;
            NightWalls(tonight);
            NightGarrison(tonight);
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s];
                if (b.Wrecked || b.Rising || !St.IsTower(b)) continue;
                var t = TowerOf(tonight, b.Id);
                if (b.Shots == null || b.Shots.Sum() == 0) t.EmptySeconds++;
            }
        }

        void NightEvent(SimEvent e)
        {
            if (tonight == null) return;
            GarrisonEvent(tonight, e);
            switch (e.Type)
            {
                case CoreEvents.ShotFired:
                    if (Ids.Kind(e.Id) == Ids.KindBuilding && St.Buildings.TryResolve(e.Id, out int s) && St.IsTower(St.Buildings.Items[s]))
                    {
                        var t = TowerOf(tonight, e.Id); t.Shots++;
                        var k = T.Buildings[St.Buildings.Items[s].Kind]; int item = FeedItem(k);
                        t.Ammo += item >= 0 ? 1f / Math.Max(1, k.FeedByItem[item].ShotsPerItem) : 0;
                    }
                    break;
                case CoreEvents.Hit:
                    if (Ids.Kind(e.Id) == Ids.KindEnemy && Ids.Kind(e.Other) == Ids.KindBuilding && St.Buildings.TryResolve(e.Other, out int bs) && St.IsTower(St.Buildings.Items[bs])) TowerOf(tonight, e.Other).Dealt += e.Amount;
                    else if (Ids.Kind(e.Id) == Ids.KindWall) tonight.WallsTaken += e.Amount;
                    if (Ids.Kind(e.Id) == Ids.KindEnemy && Ids.Kind(e.Other) == Ids.KindUnit && e.Other == St.Hero.Id) tonight.HeroDealt += e.Amount;
                    break;
                case CoreEvents.EnemyStruck: if (e.Other == St.Hearthfire.Id) LetInAtFire(tonight, e.Id); break;   // a blow on the fire; an arrow from outside lets nobody in
                case CoreEvents.WallDestroyed: tonight.WallsLost++; WallLost(tonight, e); break;
                case CoreEvents.BuildingDestroyed: TowerLost(tonight, e); break;
            }
        }
    }
}
