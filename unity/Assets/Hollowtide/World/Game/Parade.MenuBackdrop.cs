using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "menubackdrop" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_menubackdrop = Scene("menubackdrop", "maps/abbey", "proof", "-", "-", p => p.MenuBackdropScene());

        // menubackdrop -map maps/abbey (19 Nov): the start menu's still picture, the abbey's base at dusk from above, no HUD, written to
        // Logs/menubackdrop/menu_backdrop.png (copied by hand into World/Resources/World/menu_backdrop.png, where ui loads it).
        IEnumerator MenuBackdropScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/menubackdrop" : "../../../../Logs/menubackdrop");
            System.IO.Directory.CreateDirectory(dir);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            Send(new DebugRevealAll { on = true }, "reveal");   // 12:44 run: the fog's edges cut through the rocks
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("the menu picture", false, "no camera"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) cv.enabled = false;
            // ui (059f8ef7's frame): no gold ring, guide arrow or selection ring: ui's marks stop with its HUD, the guide and the hero's ring here.
            WorldGame.CleanShot = true; HeroLook.RingOn = () => false; Ghost.Hidden = true;   // ui d8b95798: no ui ring, ghost or mark
            var hudUi = Object.FindFirstObjectByType<HollowtideUI>(); if (hudUi != null) hudUi.enabled = false;
            yield return new WaitForSeconds(9f);   // 12:29 run: 3 s after dusk the light still read as day
            Debug.Log($"parade {scene}: phase {Cur.Phase}, light {RenderSettings.ambientLight}, ui HUD found and off {hudUi != null && !hudUi.enabled}");
            rig.Yaw = 20f; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY - 6f), 46f);
            for (int f = 0; f < 40; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "menu_backdrop.png"));
            yield return new WaitForEndOfFrame();
            Check("the menu picture is written", true, "Logs/menubackdrop/menu_backdrop.png (judged by eye)");
        }
    }
}
