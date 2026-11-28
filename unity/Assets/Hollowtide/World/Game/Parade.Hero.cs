using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "hero" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_hero = Scene("hero", "maps/valley", "proof", "-", "300", p => p.Hero());

        IEnumerator Hero()
        {
            var hero = WorldGame.Current.Hero;
            Send(new DebugSetCoreLevel { level = 3 }, "core");   // the quarry opens at level 2 (first run: locked_2)
            Send(new SetSpeed { speed = 2 }, "speed");
            yield return new WaitForSeconds(1f);
            // 21 Nov (world 171a5078, the hero row word bowOnlyInUse): his crossbow is put away unless he shoots, aims or reloads, so
            // standing, walking and carrying hold nothing (the scene was stale: it still wanted the crossbow there).
            HandCheck("standing", null, hero.Playing == Clips.Idle);
            // His own model (21 Nov, the art session's ask): pictures from four sides of each pose, for the hero card.
            string dir = ShotDir("hero");
            yield return HeroAround(dir, "1-standing", hero);

            var st = ui.State;
            Send(new HeroMove { pos = st.hero.pos + new Vector2(6f, 0f) }, "walk");
            yield return WaitFor(() => Cur.HeroState == RenderSnapshot.HeroWalking && hero.Playing != Clips.Idle, 5f);
            HandCheck("walking", null, Cur.HeroState == RenderSnapshot.HeroWalking);
            for (int k = 0; k < 3; k++)   // several frames of the walk, a quarter second apart
            {
                yield return HeroAround(dir, $"2-walking-{k}", hero);
                yield return new WaitForSeconds(0.25f);
            }

            if (Nearest("woods", out var wood))
            {
                Send(new HeroGather { nodeId = wood }, "gather wood");
                yield return WaitFor(() => hero.Playing == Clips.Chop2H, 30f);
                HandCheck("chopping", "2H_Axe", hero.Playing == Clips.Chop2H);
                // The double axe at the top of its chop (his ask: the double axe above all).
                yield return HeroAround(dir, "3-chop", hero, true);
                yield return WaitFor(() => Cur.HeroStackCountA + Cur.HeroStackCountB > 0 && Cur.HeroState == RenderSnapshot.HeroWalking, 30f);
                var loaded = Held(hero.Model);
                // The carrying rule (hand table, 12 Nov; the crossbow put away since 171a5078): the load goes on his back, his hands are empty.
                Check("hand carrying", loaded.Count == 0, $"clip {hero.Playing}, holds {(loaded.Count == 0 ? "nothing" : string.Join(", ", loaded))}, wants nothing");
                // The column on his back while he walks loaded: it must clear the hood and the capelet (east and west are square to it).
                yield return HeroAround(dir, "3-stack-running", hero);
            }
            else Check("hand chopping", false, "no woods node on the map");

            string rock = null;
            foreach (var n in ui.State.nodes) if (n.kind != "woods") { rock = n.kind; break; }
            if (rock != null && Nearest(rock, out var stone))
            {
                Send(new HeroGather { nodeId = stone }, "gather " + rock);
                yield return WaitFor(() => hero.Playing == Clips.Chop1H, 60f);
                if (hero.Playing != Clips.Chop1H) Debug.Log($"parade {scene} mining: hero at ({Cur.HeroX:F1}, {Cur.HeroY:F1}) state {Cur.HeroState}, node {stone} of {rock}");
                HandCheck("mining", "pick", hero.Playing == Clips.Chop1H);
            }
            else Check("hand mining", false, "no rock node on the map");

            var at = ui.State.hero.pos;
            Send(new HeroMove { pos = at }, "stop");
            // 4 m off and two of them (fifth run: one runner 7 m off never drew him into a fight).
            Spawn("runner", at.x + 4f, at.y, 2, 1f);
            yield return WaitFor(() => Cur.HeroState == 5 && Cur.HeroWeapon != 1, 15f);
            // The look follows the state a frame later (fourth run: read on the frame the state turned, still the mining clip).
            yield return new WaitForSeconds(0.3f);
            HandCheck("bow", "2H_Crossbow", Cur.HeroState == 5);
            yield return HeroAround(dir, "4-bow-shot", hero);

            Send(new HeroToggleWeapon(), "sword");
            Spawn("runner", at.x - 2f, at.y, 1, 1f);
            yield return WaitFor(() => Cur.HeroWeapon == 1 && (hero.Playing == Clips.SliceAcross || hero.Playing == Clips.SliceDown), 10f);
            HandCheck("sword", "1H_Axe", Cur.HeroWeapon == 1 && (hero.Playing == Clips.SliceAcross || hero.Playing == Clips.SliceDown));
            yield return HeroAround(dir, "5-swing", hero, true);   // the axe at the top of the slice (21 Nov: 0.2 s in caught it at his side)
        }

        void HandCheck(string state, string want, bool reached)
        {
            var hero = WorldGame.Current.Hero;
            var held = Held(hero.Model);
            string list = held.Count == 0 ? "nothing" : string.Join(", ", held);
            if (!reached) { Check("hand " + state, false, $"never reached the state (clip {hero.Playing}), holds {list}"); return; }
            // The whole set and nothing more (12 Nov, the hand table): a tool in the hand never shows beside another.
            var distinct = new HashSet<string>(held);
            bool ok = want == null ? held.Count == 0 : distinct.Count == 1 && held.Exists(h => h.Contains(want));
            Check("hand " + state, ok, $"clip {hero.Playing}, holds {list}, wants {want ?? "nothing"}");
        }

        // The hero from four sides, framed on his middle, close and low (the art session, 21 Nov: he fills about half the picture,
        // the camera near his own height, east and west square to his back for the column). 3.5 m at 12 degrees down with the
        // 40 degree lens: a 1.5 m hero is about 58% of the picture's height.
        // His pose held still while the four are taken (HeroLook.Freeze), the sides around his own facing (front, right, back,
        // left: right and left are square side on to his back, 21 Nov). atWeaponTop: held where the weapon in his hand is
        // highest, the full swing.
        IEnumerator HeroAround(string dir, string name, HeroLook hero, bool atWeaponTop = false)
        {
            hero.Freeze(atWeaponTop);
            yield return PhotoAround(dir, name, hero.Position + Vector3.up * (HeroLook.Height * WorldGame.Current.HeroScale * 0.5f), 3.5f, 12f, hero.Yaw);
            hero.Unfreeze();
        }
    }
}
