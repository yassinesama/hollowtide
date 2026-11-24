#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// What each tower kind shoots first, the brain's choice (feed-the-towers-fight; his order of 24 Nov: "per tower kind the brain chooses what it
    /// shoots first", starting from his picks): aim:&lt;kind&gt;:&lt;focus&gt; for every kind that stands and every focus word of the rules, asked at most
    /// every 5 s at night. The highest score above zero is set on all towers of the kind, else his pick (FocusOf).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>The tower kinds a focus is chosen for, in the rows' order.</summary>
        static List<int> AimKinds(Tables T) => AllTowerKinds(T).Where(k => T.Buildings[k].FeedByItem != null).ToList();
        /// <summary>Every choice by name, fixed before the game: the learner's weights are by name.</summary>
        public static List<(string Name, string What)> AimChoices(Tables T) =>
            AimKinds(T).SelectMany(k => Sim.FocusWords.Select(f => ($"aim:{T.Buildings[k].Name}:{f}", $"all {T.Buildings[k].Name.Replace('_', ' ')}s shoot {f} first"))).ToList();

        int aimTick = -100000; readonly Dictionary<int, string> aimNow = new Dictionary<int, string>();
        /// <summary>The focus a kind has now: the brain's choice of the last ask at night, else his pick.</summary>
        string? AimOf(int kind)
        {
            if (plan.Scorer == null) return null;
            if (St.Clock.Phase != Phase.Night) { aimNow.Clear(); return null; }
            if (sim.TickCount - aimTick >= 5 * SimTime.TicksPerSecond)
            {
                aimTick = sim.TickCount; aimNow.Clear();
                var up = new HashSet<int>(); for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && !St.Buildings.Items[s].Rising && St.IsTower(St.Buildings.Items[s])) up.Add(St.Buildings.Items[s].Kind);
                foreach (int k in AimKinds(T).Where(up.Contains))
                {
                    var best = Sim.FocusWords.Select(f => (f, score: plan.Scorer(this, $"aim:{T.Buildings[k].Name}:{f}"))).OrderByDescending(x => x.score).First();
                    if (best.score > 0) aimNow[k] = best.f;
                }
            }
            return aimNow.TryGetValue(kind, out var word) ? word : null;
        }

        static void AimNames(Tables T, List<(string, string)> names)
        {
            foreach (int k in AimKinds(T))
            {
                string n = T.Buildings[k].Name;
                names.Add(($"aim:{n}:in-reach", "monsters in the reach of at least one tower of this kind now"));
                foreach (var c in T.EnemyClasses) names.Add(($"aim:{n}:class:{c}", $"of them, the share that is {c}"));
                names.Add(($"aim:{n}:low", "of them, the share under half its life"));
                names.Add(($"aim:{n}:strongest", "the most life one of them has left"));
            }
        }
        List<(string, string, float)> aimFacts = new List<(string, string, float)>(); int aimFactsTick = -100000;
        void MeasureAim(List<(string, string, float)> facts)
        {
            if (sim.TickCount - aimFactsTick >= SimTime.TicksPerSecond)
            {
                aimFactsTick = sim.TickCount; aimFacts = new List<(string, string, float)>();
                var w = sim.World; var en = w.Enemies;
                foreach (int k in AimKinds(T))
                {
                    string n = T.Buildings[k].Name; var mine = new List<Building>();
                    if (St.Clock.Phase == Phase.Night) for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && w.Buildings.items[s].Kind == k && !w.Buildings.items[s].Wrecked && !w.Buildings.items[s].Rising) mine.Add(w.Buildings.items[s]);
                    int seen = 0, low = 0; float most = 0; var by = new float[T.EnemyClasses.Count];
                    if (mine.Count > 0)
                        for (int s = 0; s < en.High; s++)
                        {
                            if (!en.IsAlive(s)) continue;
                            var p = new Vec2(en.x[s], en.y[s]); var ek = T.Enemies[en.Kind[s]];
                            if (ek.Flies ? !T.Buildings[k].HitsAir : !T.Buildings[k].HitsGround) continue;
                            if (!mine.Any(b => Vec2.Dist(p, b.Pos) <= w.ReachAt(b, w.TowerReach(b), p))) continue;
                            seen++; if (en.hp[s] < 0.5f * ek.Hp) low++; most = Math.Max(most, en.hp[s]);
                            if (ek is GameEnemyKind g && g.Class >= 0 && g.Class < by.Length) by[g.Class]++;
                        }
                    aimFacts.Add(($"aim:{n}:in-reach", "", seen));
                    for (int c = 0; c < by.Length; c++) aimFacts.Add(($"aim:{n}:class:{T.EnemyClasses[c]}", "", seen == 0 ? 0 : by[c] / seen));
                    aimFacts.Add(($"aim:{n}:low", "", seen == 0 ? 0 : low / (float)seen)); aimFacts.Add(($"aim:{n}:strongest", "", most));
                }
            }
            facts.AddRange(aimFacts);
        }
    }
}
