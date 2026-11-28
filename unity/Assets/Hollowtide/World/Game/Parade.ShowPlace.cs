using System.Collections;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The "showplace" proof scene (28 Nov, card FTT-474): the camera shows the player a place (what the tutorial asks once per
    // step that points somewhere) and comes back. Stills before, at the place, and back on the hero; a skip lands on the hero at once.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_showplace = Scene("showplace", "maps/test-flat-arena", "proof", "-", "-", p => p.ShowPlaceScene());

        IEnumerator ShowPlaceScene()
        {
            // parade limit: 60
            yield return WaitFor(() => WorldGame.Current != null && WorldGame.Current.Rig != null && Cur != null && Cur.Tick > 0, 20f);
            var wg = WorldGame.Current;
            var rig = wg != null ? wg.Rig : null;
            Check("a game with a camera", rig != null, "no WorldGame or camera rig");
            if (rig == null) yield break;
            var block = LookTable.Section("showPlace");
            float seconds = LookTable.F(block, "seconds", 0f), hold = LookTable.F(block, "holdSeconds", -1f);
            Check("the lengths come from the look table", seconds > 0f && hold >= 0f, $"{seconds} s glide, {hold} s hold");
            rig.FindHero();
            yield return new WaitForSeconds(1f);
            string dir = ShotDir("showplace");
            var hero = rig.Focus;
            Photo(System.IO.Path.Combine(dir, "1-on-the-hero.png"));
            yield return new WaitForEndOfFrame();

            // a place 22 m east of the fire, well off the screen's middle
            float px = Cur.HearthX + 22f, py = Cur.HearthY;
            var place = WorldKit.ToWorld(px, py, 0f);
            float t0 = Time.unscaledTime;
            wg.ShowPlace(px, py);
            yield return null;
            Check("asking for a place starts a glide", rig.Gliding, "the camera does not move");
            yield return WaitFor(() => Time.unscaledTime - t0 > seconds + hold * 0.5f, seconds + hold + 2f);
            float off = Vector2.Distance(new Vector2(rig.Focus.x, rig.Focus.z), new Vector2(place.x, place.z));
            Check("it rests on the place", off < 0.5f, $"{off:0.00} m from the place");
            Photo(System.IO.Path.Combine(dir, "2-at-the-place.png"));
            yield return new WaitForEndOfFrame();
            yield return WaitFor(() => !rig.Gliding, seconds * 2f + hold + 3f);
            float took = Time.unscaledTime - t0;
            float back = Vector2.Distance(new Vector2(rig.Focus.x, rig.Focus.z), new Vector2(hero.x, hero.z));
            Check("it comes back to the hero by itself", !rig.Gliding && back < 1f, $"{back:0.00} m from the hero, still gliding: {rig.Gliding}");
            Check("in about its table length", Mathf.Abs(took - (seconds * 2f + hold)) < 1f, $"took {took:0.0} s, expected {seconds * 2f + hold:0.0}");
            Photo(System.IO.Path.Combine(dir, "3-back-on-the-hero.png"));
            yield return new WaitForEndOfFrame();

            // skipped: any key or click lands on the hero at once, the way back included
            wg.ShowPlace(px, py);
            yield return new WaitForSeconds(0.5f);
            rig.SkipGlide();
            yield return null; yield return null;
            back = Vector2.Distance(new Vector2(rig.Focus.x, rig.Focus.z), new Vector2(hero.x, hero.z));
            Check("a skip lands on the hero at once", !rig.Gliding && back < 1f, $"{back:0.00} m from the hero, still gliding: {rig.Gliding}");
        }
    }
}
