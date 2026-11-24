#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The safe strike (feed-the-towers-hero, his 24 Nov: "going melee without taking risks ... stepping back before dying"): in with the
    /// sword when it is ready, out before the blow lands, read from each monster's own swing. Two numbers are not the rows': how fast he
    /// reacts and the life he keeps (design's yes, 24 Nov, to review by him).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>Seconds between two looks of the striking hero: a quick player.</summary>
        public const float StrikeReact = 0.2f;
        /// <summary>The share of his life a next blow must not take him under.</summary>
        public const float StrikeKeeps = 0.3f;
        bool strikeOn;

        /// <summary>The nearest monster on foot he may strike (in the bow's reach, its blow leaving him the life he keeps, his way to it open), or -1.</summary>
        int StrikeTarget()
        {
            var e = sim.World.Enemies; int best = -1; float bd = sim.Content.Hero.BowRange;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var k = T.Enemies[e.kind[s]]; float d = Vec2.Dist(new Vec2(e.x[s], e.y[s]), St.Hero.Pos);
                if (k.Flies || d > bd || St.Hero.Hp - k.Damage < StrikeKeeps * St.Hero.MaxHp) continue;
                best = s; bd = d;
            }
            if (best < 0) return -1;
            var hero = St.Hero.Pos; var at = new Vec2(e.x[best], e.y[best]);
            return SenseRules.WallsStanding(sim).Any(w => Crosses(hero, at, w.Item1, w.Item2)) ? -1 : best;
        }

        /// <summary>Seconds until this monster's blow can land on one in its reach: what is left of its swing, or its wait and a whole swing.</summary>
        float LandsIn(int s)
        {
            var e = sim.World.Enemies;
            return e.windup[s] > 0 ? e.windup[s] : Math.Max(0, e.attackCooldown[s]) + T.Enemies[e.kind[s]].WindupSeconds;
        }
        /// <summary>The soonest blow that reaches a point, the widest reach round it and the sum of the ways from those monsters (99 s: none).</summary>
        (float soonest, float deep, Vec2 away) BlowsAt(Vec2 p)
        {
            var e = sim.World.Enemies; float soonest = 99, deep = 0; var away = new Vec2(0, 0);
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var at = new Vec2(e.x[s], e.y[s]); float inside = ReachOf(T.Enemies[e.kind[s]]) - Vec2.Dist(at, p);
                if (inside < 0) continue;
                soonest = Math.Min(soonest, LandsIn(s)); deep = Math.Max(deep, inside); away = away + (p - at).Normalized;
            }
            return (soonest, deep, away);
        }

        /// <summary>Each look of the striking hero, between the brain's seconds.</summary>
        void StrikeTick()
        {
            if (!strikeOn) return;
            if (St.Clock.Phase == Phase.Day) { strikeOn = false; return; }
            if (sim.TickCount % Math.Max(1, (int)Math.Round(StrikeReact * SimTime.TicksPerSecond)) != 0) return;
            int s = St.Hero.Hp > 0 && St.BuildQueue.Count == 0 ? StrikeTarget() : -1;
            var hero = St.Hero.Pos; var (soonest, deep, away) = BlowsAt(hero);
            float speed = Math.Max(1, sim.Content.Hero.Speed), leave = (deep + 0.5f) / speed;
            if (!sim.World.Units.TryResolve(St.Hero.Id, out int u)) return;
            float ready = sim.World.Units.cooldown[u], blade = sim.Content.Hero.SwordRange * 0.9f;
            // out: the blow would land before his next look and the way out, or his blade is not ready for it
            if (deep > 0 && (s < 0 || soonest <= leave + 2 * StrikeReact || ready > leave + StrikeReact))
            {
                var dir = away.LengthSq > 1e-4f ? away.Normalized : (hero - St.Hearthfire.Pos).Normalized;
                sim.Apply(new HeroMove(hero + dir * (deep + 1)));
                return;
            }
            if (s < 0) return;
            var e = sim.World.Enemies; var at = new Vec2(e.x[s], e.y[s]); float d = Vec2.Dist(at, hero), reach = ReachOf(T.Enemies[e.kind[s]]);
            // a reach shorter than the blade: he stands just out of it and strikes
            float stand = reach + 0.2f <= blade ? reach + 0.2f : blade * 0.9f;
            if (d <= blade && (d <= stand + 0.3f || reach > blade)) return;
            var spot = at + (hero - at).Normalized * stand; float walk = Math.Max(0, d - stand) / speed;
            var (lands, inside, _) = BlowsAt(spot);
            if (inside > 0 && (ready > walk + StrikeReact || lands <= walk + (inside + 0.5f) / speed + 2 * StrikeReact)) return;
            sim.Apply(new HeroMove(spot));
        }
    }
}
