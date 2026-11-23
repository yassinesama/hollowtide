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
        public sealed class TowerNight { public string Kind = ""; public Vec2 At; public int EmptySeconds, Shots; public float Ammo, Dealt; }
        public sealed class NightLine
        {
            public int Night;
            public readonly Dictionary<int, TowerNight> Towers = new Dictionary<int, TowerNight>();
            public float WallsTaken, RepairCost; public int WallsLost;
            public string Line() => $"night {Night}: {Towers.Count} towers, empty seconds {(Towers.Count == 0 ? 0 : Towers.Values.Max(t => t.EmptySeconds))} worst {(Towers.Count == 0 ? 0 : Towers.Values.Average(t => t.EmptySeconds)):0} mean, ammo {Towers.Values.Sum(t => t.Ammo):0}, dealt {Towers.Values.Sum(t => t.Dealt):0}; walls took {WallsTaken:0}, lost {WallsLost}; repairs cost {RepairCost:0}"
                + "; " + string.Join(", ", Towers.Values.Select(t => $"{t.Kind.Replace('_', ' ')} ({t.At.x:0},{t.At.y:0}) empty {t.EmptySeconds} s, {t.Shots} shots, dealt {t.Dealt:0}"));
        }
        public readonly List<NightLine> Nights = new List<NightLine>();
        NightLine? tonight;
        float repairSpentBefore;

        TowerNight TowerOf(NightLine n, int id)
        {
            if (n.Towers.TryGetValue(id, out var t)) return t;
            t = new TowerNight();
            if (St.Buildings.TryResolve(id, out int s)) { t.Kind = T.Buildings[St.Buildings.Items[s].Kind].Name; t.At = St.Buildings.Items[s].Pos; }
            return n.Towers[id] = t;
        }

        /// <summary>Once a second: a night begins (the day's repair cost closes), each tower with no shots counts a second, a night ends (its line is logged).</summary>
        void NightSecond()
        {
            bool night = St.Clock.Phase == Phase.Night;
            if (night && tonight == null)
            {
                var rp = Credit.Of("repair"); float spent = rp.Wood + rp.Planks + rp.Stone;
                tonight = new NightLine { Night = St.Clock.Day, RepairCost = spent - repairSpentBefore };
                repairSpentBefore = spent;
                Nights.Add(tonight);
            }
            if (!night && tonight != null) { Log.Add("[night] " + tonight.Line()); tonight = null; }
            if (tonight == null) return;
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
                    break;
                case CoreEvents.WallDestroyed: tonight.WallsLost++; break;
            }
        }
    }
}
