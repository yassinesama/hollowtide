#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The hero's own facts (feed-the-towers-hero, his 24 Nov: "an hp missing as a feature", "hitting giants from the back"): the life he
    /// misses, the seconds to heal it at the fire, and what the shield of the biggest monster near him lets through. The older hero facts
    /// are in PlanBot.Facts.Fight.cs: their order is the learner's.
    /// </summary>
    public sealed partial class PlanBot
    {
        static void HeroLifeNames(List<(string, string)> names)
        {
            names.Add(("hero:hp-missing", "the share of the hero's life he misses (0: whole, 1: down)"));
            names.Add(("hero:heal:seconds", "seconds at the fire to be whole again, by the fire's row (0: whole, 99: the fire heals nothing)"));
            names.Add(("hero:big:lets", "the share of a hit of the weapon in hand the biggest monster in the bow's reach lets through from where he stands (1: none near)"));
            names.Add(("hero:big:lets-behind", "the same from behind it"));
            foreach (var pl in WalkPlaces) names.Add(($"hero:at:{pl}:reach", $"from dusk to dawn, 1 when he can walk to {pl} now, gates open to him, 0 when he cannot or there is no such place; by day 1, not worked out"));
        }

        static readonly string[] WalkPlaces = { "stand", "wall", "guard", "back", "forward" };

        void MeasureHeroLife(List<(string, string, float)> facts)
        {
            var h = St.Hero;
            float missing = h.MaxHp <= 0 ? 0 : Math.Clamp(1 - h.Hp / h.MaxHp, 0, 1), rate = sim.Content.HeroHealPerSecond;
            facts.Add(("hero:hp-missing", "", missing));
            facts.Add(("hero:heal:seconds", "", missing <= 0 ? 0 : rate <= 0 ? 99 : Math.Min(99, missing * h.MaxHp / rate)));
            int big = BiggestNear(h.Pos, sim.Content.Hero.BowRange);
            facts.Add(("hero:big:lets", "", big < 0 ? 1 : LetsThrough(big, h.Pos)));
            facts.Add(("hero:big:lets-behind", "", big < 0 ? 1 : LetsThrough(big, BehindOf(big, 1))));
            foreach (var pl in WalkPlaces) facts.Add(($"hero:at:{pl}:reach", "", St.Clock.Phase == Phase.Day || (measured.TryGetValue(pl, out var at) && CanWalkTo(at)) ? 1 : 0));
        }

        /// <summary>The slot of the live monster with the most life of its own within r of p, or -1.</summary>
        int BiggestNear(Vec2 p, float r)
        {
            var e = sim.World.Enemies; int best = -1;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && Vec2.Dist(new Vec2(e.x[s], e.y[s]), p) <= r && (best < 0 || e.maxHp[s] > e.maxHp[best])) best = s;
            return best;
        }

        /// <summary>The point so many metres behind a monster, by the way it faces.</summary>
        Vec2 BehindOf(int s, float metres)
        {
            var e = sim.World.Enemies;
            return new Vec2(e.x[s] - e.headX[s] * metres, e.y[s] - e.headY[s] * metres);
        }

        /// <summary>
        /// The share of a hit of the hero's weapon in hand, struck from a point, that this monster lets through: its row's shield (the front
        /// arc for the kinds it blocks, its back for any) and what its row takes from his kind of unit. His damage against its class is not in it.
        /// </summary>
        float LetsThrough(int s, Vec2 from)
        {
            var w = sim.World; var e = w.Enemies; var k = T.Enemies[e.kind[s]]; var hero = sim.Content.Hero;
            float share = k.TakesFromUnits;
            if (w.Units.TryResolve(St.Hero.Id, out int u) && k.TakesFromUnitKind != null && w.Units.kind[u] < k.TakesFromUnitKind.Length && !float.IsNaN(k.TakesFromUnitKind[w.Units.kind[u]]))
                share = k.TakesFromUnitKind[w.Units.kind[u]];
            share = Math.Max(0, share);
            if (k.ShieldArcDegrees <= 0 || e.shieldGone[s]) return share;
            var to = from - new Vec2(e.x[s], e.y[s]);
            float len = (float)Math.Sqrt(to.LengthSq);
            bool front = len < 1e-3f || (to.x * e.headX[s] + to.y * e.headY[s]) / len >= Math.Cos(k.ShieldArcDegrees * Math.PI / 360) - 1e-4;
            var kind = St.Hero.Weapon == Weapon.Sword ? hero.SwordDamageKind : hero.BowDamageKind;
            if (!front) return share * k.ShieldBackTakes;
            return (k.ShieldBlocks & (1 << (int)kind)) != 0 ? share * k.ShieldFrontTakes : share;
        }
    }
}
