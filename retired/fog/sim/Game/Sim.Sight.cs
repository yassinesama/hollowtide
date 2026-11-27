#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // Sight: what is in view right now comes only from the hero, the buildings and the units the player owns. Recomputed a few times a
    // second, so a place everyone left goes back to fog (seen before), and nothing stays in sight for free.
    public sealed partial class Sim
    {
        /// <summary>How often the in-sight mask is recomputed: every 5 ticks, a quarter of a second.</summary>
        internal const int SightEveryTicks = 5;

        /// <summary>One sight pass: the Hearthfire (by its level), every standing building (a wreck sees nothing), every unit, the hero.</summary>
        void UpdateSight()
        {
            var fog = World.Fog;
            fog.BeginSight();
            var b = World.Buildings;
            var kinds = Content.Tables.Buildings;
            for (int s = 0; s < b.High; s++)
            {
                if (!b.IsAlive(s)) continue;
                ref readonly Building bd = ref b.items[s];
                if (bd.Wrecked || bd.Rising) continue;
                float r = bd.Kind == Content.HearthfireKind ? (lit ? HearthfireRevealRadius : 0) : kinds[bd.Kind].RevealRadius;
                fog.AddSight(bd.Pos, r);
            }
            var u = World.Units;
            var ukinds = Content.Tables.Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s) || u.hp[s] <= 0) continue;
                float r = u.special[s] ? Content.Hero.RevealRadius : ukinds[u.kind[s]].RevealRadius;
                fog.AddSight(new Vec2(u.x[s], u.y[s]), r);
            }
            fog.EndSight();
            for (int i = 0; i < rifts.Count; i++) if (!rifts[i].Known && fog.IsRevealed(rifts[i].Pos)) rifts[i].Known = true;
            for (int i = 0; i < ruins.Count; i++) if (!ruins[i].Known && fog.IsRevealed(ruins[i].Pos)) ruins[i].Known = true;
        }
    }
}
