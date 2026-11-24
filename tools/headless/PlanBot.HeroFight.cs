#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// How the hero keeps himself alive (feed-the-towers-hero, his 24 Nov: "running to the base to heal and then go again ... he should heal
    /// during the day also if hurt"). The brain ranks; these are the scripts. Every reach and damage is the row's.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>The heal need can act: life is missing and the fire heals.</summary>
        bool CanHeal() => St.Hero.Hp > 0 && St.Hero.MaxHp - St.Hero.Hp > 0.5f && sim.Content.HeroHealPerSecond > 0 && sim.Content.HealRadius > 0;

        /// <summary>hero:heal: to the calmest place of the fire's warmth, by the way least in monsters' reach; he stays when he is already well placed.</summary>
        void HealMove()
        {
            if (HealSpot() is not Vec2 spot) return;
            var next = SafeWay(St.Hero.Pos, spot);
            if (!sim.Apply(new HeroMove(next)).Ok) return;
            lastStand = next;
            Did("hero:heal", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero goes to the fire to heal ({St.Hero.Hp:0} of {St.Hero.MaxHp:0}), by ({next.x:0},{next.y:0})");
        }

        /// <summary>The place in the fire's warmth, on its floor, with the least damage in reach, then the nearest; null when he stands in one out of every reach.</summary>
        Vec2? HealSpot()
        {
            var fire = St.Hearthfire.Pos; var hero = St.Hero.Pos; float r = sim.Content.HealRadius;
            bool Warm(Vec2 p) => Vec2.Dist(p, fire) <= r && sim.World.Joined(fire, p);
            if (Warm(hero) && InReachOf(hero) <= 0) return null;
            Vec2? best = null; float bd = float.MaxValue, bl = float.MaxValue;
            foreach (float share in new[] { 0.85f, 0.6f })
                for (int a = 0; a < 16; a++)
                {
                    var p = fire + new Vec2((float)Math.Cos(a * Math.PI / 8), (float)Math.Sin(a * Math.PI / 8)) * (r * share);
                    if (!Warm(p)) continue;
                    float d = InReachOf(p), l = Vec2.Dist(p, hero);
                    if (d > bd || (d == bd && l >= bl) || !sim.Check(new HeroMove(p)).Ok) continue;
                    best = p; bd = d; bl = l;
                }
            return best;
        }

        /// <summary>The biggest live monster in three bow lengths that lets more through from behind than in front (its row's shield, still up), or -1.</summary>
        int WeakBack()
        {
            var e = sim.World.Enemies; int best = -1; float far = 3 * sim.Content.Hero.BowRange;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && Vec2.Dist(new Vec2(e.x[s], e.y[s]), St.Hero.Pos) <= far && (best < 0 || e.maxHp[s] > e.maxHp[best]) && LetsThrough(s, BehindOf(s, 1)) > LetsThrough(s, BehindOf(s, -1))) best = s;
            return best;
        }

        /// <summary>
        /// The place to shoot its back from: in the bow's reach and out of every blow's, within 60 degrees of straight behind it, nearest first;
        /// null when there is none. From outside its blow it does not turn to him.
        /// </summary>
        Vec2? BehindSpot()
        {
            int s = WeakBack(); if (s < 0) return null;
            var e = sim.World.Enemies; var at = new Vec2(e.x[s], e.y[s]); var back = new Vec2(-e.headX[s], -e.headY[s]);
            float reach = sim.Content.Hero.BowRange - 1.5f, bl = float.MaxValue; Vec2? best = null;
            for (float d = ReachOf(T.Enemies[e.kind[s]]) + 2; d <= reach; d += 1)
                for (int a = -2; a <= 2; a++)
                {
                    float c = (float)Math.Cos(a * Math.PI / 6), n = (float)Math.Sin(a * Math.PI / 6);
                    var p = at + new Vec2(back.x * c - back.y * n, back.x * n + back.y * c) * d; float l = Vec2.Dist(p, St.Hero.Pos);
                    if (l >= bl || InReachOf(p) > 0 || !sim.Check(new HeroMove(p)).Ok) continue;
                    best = p; bl = l;
                }
            return best;
        }

        /// <summary>hero:behind: to that place by the way least in reach; he stays while he is well placed (its back to him, in the bow's reach, out of every blow).</summary>
        void BehindMove()
        {
            int s = WeakBack(); if (s < 0 || BehindSpot() is not Vec2 spot) return;
            var e = sim.World.Enemies; var at = new Vec2(e.x[s], e.y[s]); var hero = St.Hero.Pos;
            var off = hero - at; float d = Vec2.Dist(hero, at);
            bool behind = d > 0 && (off.x * -e.headX[s] + off.y * -e.headY[s]) / d > 0.4f;
            if (behind && d <= sim.Content.Hero.BowRange - 1 && InReachOf(hero) <= 0) return;
            var next = SafeWay(hero, spot);
            if (!sim.Apply(new HeroMove(next)).Ok) return;
            lastStand = next;
            Did("hero:behind", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero goes behind the {T.Enemies[e.kind[s]].Name}, by ({next.x:0},{next.y:0})");
        }

        /// <summary>How far a monster's blow or shot lands on a unit: its range, body and club, and the rules' half metre.</summary>
        static float ReachOf(EnemyKind k) => k.AttackRange + k.Radius + k.ClubReach + 0.5f;

        /// <summary>The damage a second of the monsters that reach this point, a metre to spare.</summary>
        float InReachOf(Vec2 p)
        {
            var e = sim.World.Enemies; float sum = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var k = T.Enemies[e.kind[s]];
                if (Vec2.Dist(new Vec2(e.x[s], e.y[s]), p) <= ReachOf(k) + 1) sum += k.Damage * k.AttacksPerSecond;
            }
            return sum;
        }
        /// <summary>The damage in reach met along a straight walk, summed every half metre.</summary>
        float MetOnTheWay(Vec2 a, Vec2 b)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Vec2.Dist(a, b) / 0.5f)); float sum = 0;
            for (int i = 1; i <= n; i++) sum += InReachOf(a + (b - a) * (i / (float)n));
            return sum;
        }
        /// <summary>The next point of the walk from a to b that meets the least damage: b itself, or a point round a monster whose reach the straight walk crosses (asked again each second).</summary>
        Vec2 SafeWay(Vec2 a, Vec2 b)
        {
            float met = MetOnTheWay(a, b), len = Vec2.Dist(a, b);
            if (met <= 0) return b;
            var best = b; var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var at = new Vec2(e.x[s], e.y[s]); float round = ReachOf(T.Enemies[e.kind[s]]) + 2.5f;
                if (Vec2.Dist(at, a) > len + round) continue;
                for (int i = 0; i < 12; i++)
                {
                    var w = at + new Vec2((float)Math.Cos(i * Math.PI / 6), (float)Math.Sin(i * Math.PI / 6)) * round;
                    if (Vec2.Dist(w, a) < 1) continue;
                    float m = MetOnTheWay(a, w) + MetOnTheWay(w, b), l = Vec2.Dist(a, w) + Vec2.Dist(w, b);
                    if (m > met || (m == met && l >= len) || !sim.Check(new HeroMove(w)).Ok) continue;
                    best = w; met = m; len = l;
                }
            }
            return best;
        }
    }
}
