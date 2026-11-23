using System;
using System.Linq;
using System.Text;
using Hollowtide.Headless;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// Why a test game was lost, from the game's own records (his rule of 23 Nov: "everytime you see the concept learner loose, analyse why
    /// and feed that back in the code of the concepts"). Per lost game: the night, what hurt the fire, what broke first, what stood at the
    /// last dusk, towers left empty, makers idle, the sense rules broken, what each concept earned and spent, and the moves it could not
    /// make. Written to out/why.txt by every eval; the cause goes to feed-the-towers-bots as the concept to correct, with this as evidence.
    /// </summary>
    public static class Why
    {
        public static string Explain(Tournament.GameResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"seed {r.Seed}: falls on {Report.FallsOn(r)}");
            if (r.LostNight <= 0 || r.LostNight > r.Nights.Count) return sb.ToString();
            var n = r.Nights[r.LostNight - 1];
            string Top<T>(System.Collections.Generic.IDictionary<string, T> d, int k) where T : IComparable<T> =>
                d.Count == 0 ? "none" : string.Join(", ", d.OrderByDescending(kv => kv.Value).Take(k).Select(kv => $"{kv.Key} {kv.Value:0.#}"));
            sb.AppendLine($"  fire hurt by: {Top(n.CoreDamageBy, 4)}");
            sb.AppendLine($"  first breaches: {(n.Breaches.Count == 0 ? "none (nothing in the way)" : string.Join("; ", n.Breaches.Take(3).Select(b => $"{b.by} at {b.dist:0} m from the fire, {b.alive} alive")))}");
            sb.AppendLine($"  buildings lost that night: {Top(n.BuildingsLostBy, 5)}");
            sb.AppendLine($"  kills that night: {Top(n.KillsBy, 5)}; most monsters alive at once {n.PeakEnemies}");
            var dusk = n.StandingAtDusk.Count > 0 ? n.StandingAtDusk : r.Nights.Take(r.LostNight - 1).LastOrDefault()?.StandingAtDusk;
            sb.AppendLine($"  standing at its dusk: {(dusk == null || dusk.Count == 0 ? "nothing" : string.Join(", ", dusk.Select(kv => $"{kv.Key} {kv.Value}")))}");
            sb.AppendLine($"  towers empty {n.TowerEmptySeconds} s, planks at dusk {n.PlanksAtDusk}, not connected at dusk {n.NotConnectedAtDusk}, hero dead {n.HeroDeadSeconds} s");
            if (n.IdleProducerSeconds.Count > 0) sb.AppendLine($"  makers idle: {Top(n.IdleProducerSeconds, 4)}");
            if (n.Sense != null && n.Sense.Count > 0) sb.AppendLine($"  sense rules broken: {string.Join("; ", n.Sense.Take(5))}");
            if (r.Credit != null)
            {
                var used = r.Credit.By.Where(kv => kv.Value.Kills + kv.Value.Dealt + kv.Value.Mended + kv.Value.Wood + kv.Value.Stone + kv.Value.Planks > 0)
                                      .OrderByDescending(kv => kv.Value.Kills).ThenByDescending(kv => kv.Value.Wood);
                sb.AppendLine("  concepts over the game: " + string.Join("; ", used.Select(kv => $"{kv.Key} kills {kv.Value.Kills:0}, mended {kv.Value.Mended:0}, spent wood {kv.Value.Wood:0} stone {kv.Value.Stone:0} planks {kv.Value.Planks:0}")));
                var idle = Policy.Concepts.Where(c => !r.Credit.By.TryGetValue(c, out var l) || l.Kills + l.Dealt + l.Mended + l.Wood + l.Stone + l.Planks == 0).ToList();
                if (idle.Count > 0) sb.AppendLine($"  concepts that did nothing: {string.Join(", ", idle)}");
            }
            if (r.PlanSkipped.Count > 0)
                sb.AppendLine($"  could not do ({r.PlanSkipped.Count}), the last: {string.Join("; ", r.PlanSkipped.Skip(Math.Max(0, r.PlanSkipped.Count - 6)))}");
            return sb.ToString();
        }
    }
}
