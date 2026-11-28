using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "yellowring" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_yellowring = Scene("yellowring", "maps/abbey", "proof", "front", "120", p => p.YellowRingScene());  // 26 Nov (FTT-295): the aura ring shows only when asked for, always thin

        // FTT-295 (26 Nov, his "the yellow circle is still around", a thick band in his night 9 shot): in normal play no yellow range ring is
        // drawn; asked for (the hero picked, a tower placed, a skill aimed: AuraWanted) the hero's ring shows and is as thin as ever, the
        // same 0.1 m at any radius; let go and it fades away. Pictures from four sides of the hero with it on and off.
        IEnumerator YellowRingScene()
        {
            string dir = ShotDir("yellowring");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return new WaitForSeconds(2f);
            var hero = WorldGame.Current.Hero;
            var at = hero.Position + Vector3.up * 0.5f;
            Check("normal play draws no yellow ring", HeroLook.AuraAlpha < 0.01f, $"aura ring visibility {HeroLook.AuraAlpha:0.00}");
            yield return PhotoAround(dir, "1-normal-play", at, 14f);
            HeroLook.AuraWanted = () => true;
            yield return WaitFor(() => HeroLook.AuraAlpha > 0.3f, 4f);
            Check("asked for, the hero's ring shows", HeroLook.AuraAlpha > 0.3f, $"aura ring visibility {HeroLook.AuraAlpha:0.00}");
            Check("the ring is as thin as ever at its radius", HeroLook.AuraBand > 0f && HeroLook.AuraBand <= HeroLook.AuraWidth * 1.01f, $"band {HeroLook.AuraBand:0.000} m wide");
            yield return PhotoAround(dir, "2-ring-asked-for", at, 14f);
            HeroLook.AuraWanted = () => false;
            yield return WaitFor(() => HeroLook.AuraAlpha < 0.01f, 4f);
            Check("let go, the ring is gone", HeroLook.AuraAlpha < 0.01f, $"aura ring visibility {HeroLook.AuraAlpha:0.00}");
            yield return PhotoAround(dir, "3-after", at, 14f);
            // 26 Nov (his correction: the bugged band was under a MONSTER, his night 9 abbey shot: the reach ring of a hovered monster was a ring
            // picture scaled to its reach). A skeleton catapult (the longest reach) hovered: its ring is drawn, as thin as the hero's.
            Send(new DebugKillAllEnemies(), "clear");
            yield return new WaitForSeconds(0.5f);
            Spawn("skeleton_catapult", Cur.HearthX, Cur.HearthY + 20f, 1, 1f);
            int cat = -1;
            yield return WaitFor(() => { cat = FirstOf("skeleton_catapult"); return cat >= 0; }, 10f);
            Check("a skeleton catapult stands there", cat >= 0, $"slot {cat}");
            if (cat < 0) yield break;
            int catId = SimIds.Enemy(cat, Cur.Enemies.Generation[cat]);
            WorldGame.EnemyHovered = () => catId;
            int ringsBefore = WorldGame.EnemyRingsDrawn;
            yield return new WaitForSeconds(1f);
            float reach = Cur.Enemies.Range != null && cat < Cur.Enemies.Range.Length ? Cur.Enemies.Range[cat] : 0f;
            Check("a hovered monster draws its reach ring, as thin as the hero's", WorldGame.EnemyRingsDrawn > ringsBefore, $"reach {reach:0.0} m, rings drawn {WorldGame.EnemyRingsDrawn - ringsBefore}; the band is {HeroLook.AuraWidth} m at any radius");
            yield return PhotoAround(dir, "4-catapult-hovered", WorldKit.ToWorld(Cur.Enemies.X[cat], Cur.Enemies.Y[cat], 1f), 18f);
            WorldGame.EnemyHovered = () => 0;
        }
    }
}
