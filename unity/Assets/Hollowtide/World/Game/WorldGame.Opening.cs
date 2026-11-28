using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The opening glide (26 Nov, FTT-270, his decision "ok for animation"): a new game starts with the camera over a rift and slides
    // to the fire, so he sees where the night comes from before he plays. Its lengths are the look table's "opening" block.
    // Never on a loaded save (the bridge only asks for it on a new game), skipped by any key or click (CameraRig.Glide).
    public sealed partial class WorldGame
    {
        public bool OpeningPlayed { get; private set; }

        void StartOpening()
        {
            if (!UiGameBridge.OpeningPending) return;
            UiGameBridge.OpeningPending = false;
            var map = runner != null ? runner.Map : null;
            if (rig == null || map == null || map.Rifts.Count == 0 || runner.Cur == null) return;
            var (_, rx, ry) = map.Rifts[0];
            float seconds = LookTable.Opening("seconds", 10f);
            if (seconds <= 0f) return;
            var rift = ToGround(rx, ry); var fire = ToGround(runner.Cur.HearthX, runner.Cur.HearthY);
            var from = Vector3.MoveTowards(rift, fire, LookTable.Opening("insetMetres", 24f));   // a rift sits on the map's edge: rest a little inside it, never over the black beyond
            float home = rig.Distance;
            rig.Glide(from, () => rig.HeroFocus != null ? rig.HeroFocus() : ToGround(runner.Cur.HearthX, runner.Cur.HearthY),
                seconds, LookTable.Opening("holdSeconds", 1.5f), LookTable.Opening("distance", 70f), home);
            OpeningPlayed = true;
        }

        // Shows the player a spot of the map (sim x, y): the camera glides there, rests, and glides back to the hero (28 Nov,
        // FTT-474; the tutorial asks it once per step that points at a place). Its lengths are the look table's "showPlace" block.
        public void ShowPlace(float x, float y)
        {
            var block = LookTable.Section("showPlace");
            float seconds = LookTable.F(block, "seconds", 1.2f);
            if (rig == null || seconds <= 0f) return;
            rig.ShowPlace(ToGround(x, y), seconds, LookTable.F(block, "holdSeconds", 1f));
        }

        static Vector3 ToGround(float x, float y) => WorldKit.ToWorld(x, y, 0f);
    }
}
