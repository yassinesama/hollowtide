using System.Collections;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "keyslist" proof scene (28 Nov, card FTT-485 shortcuts-list): the pause menu's Keys card open over a running game, a picture
    // of it, and a check that it names the bar's letters, the rotate key and the hero's keys.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_keyslist = Scene("keyslist", "maps/first", "-", "-", "-", p => p.KeysListScene());

        IEnumerator KeysListScene()
        {
            // parade limit: 30
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("HUD", false, "no HollowtideUI"); yield break; }
            string words = hud.OpenKeys();
            for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
            Check("the Keys card lists the camera, the bar, rotate and the hero", words.Contains(KeyList.Camera) && words.Contains(BarKeyMap.RotateKey + ": ")
                && words.Contains(CardKeyPlan.Weapon + ": ") && words.Contains("1: "), words.Length > 300 ? words.Substring(0, 300) : words);
            Photo(System.IO.Path.Combine(ShotDir("keyslist"), "1-keys-card.png"));
            yield return new WaitForEndOfFrame();
            hud.ClosePause();
        }
    }
}
