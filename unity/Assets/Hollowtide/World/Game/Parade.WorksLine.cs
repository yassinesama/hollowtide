using System.Collections;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "worksline" proof scene (29 Nov, card FTT-509): on the abbey a copper rock and a silver rock stand 7 m apart. A mine ghost held
    // between them draws a line to the rock the rules say it will work, with that rock's item picture over it. Held nearer the copper,
    // then nearer the silver, pictures from four sides of each; the line's end is checked against a rock of the map and its item.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_worksline = Scene("worksline", "maps/abbey", "-", "-", "-", p => p.WorksLineScene());

        IEnumerator WorksLineScene()
        {
            // parade limit: 90
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("HUD", false, "no HollowtideUI"); yield break; }
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 120f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level");
            foreach (var it in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = it, count = 2000 }, it);
            yield return new WaitForSeconds(0.5f);
            string dir = ShotDir("worksline");

            // The nearest copper and silver rocks to each other.
            UiNode copper = null, silver = null; float best = float.MaxValue;
            foreach (var a in ui.State.nodes)
                foreach (var b in ui.State.nodes)
                    if (a.kind == "copper" && b.kind == "silver" && (a.pos - b.pos).sqrMagnitude < best) { best = (a.pos - b.pos).sqrMagnitude; copper = a; silver = b; }
            Check("the abbey has a copper and a silver rock near each other", copper != null && best < 15f * 15f, copper == null ? "none" : $"{Mathf.Sqrt(best):0.0} m apart");
            if (copper == null) yield break;

            hud.PickTool("mine");
            yield return null;
            Check("a mine is in hand", hud.Placement?.Row?.kind == "mine", $"in hand: {hud.Placement?.Row?.kind ?? "nothing"}");
            var rig = WorldGame.Current.Rig; rig.Locked = false;

            IEnumerator Point(Vector2 ground, int frames)
            {
                for (int f = 0; f < frames; f++)
                {
                    var sp = Camera.main.WorldToScreenPoint(WorldKit.ToWorld(ground.x, ground.y));
                    hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
                    FrameCap.Stir(); yield return null;
                }
            }

            var sides = new[] { ("north", 180f), ("east", 270f), ("south", 0f), ("west", 90f) };
            foreach (var (name, t) in new[] { ("nearer-copper", 0.35f), ("nearer-silver", 0.65f) })
            {
                var at = RealSim.SnapBuilding(Vector2.Lerp(copper.pos, silver.pos, t), 2f);
                var where = WorldKit.ToWorld(at.x, at.y);
                rig.Yaw = 180f; rig.Jump(where, 18f);
                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < 4f && hud.Placement.WorksAt == null) yield return Point(at, 5);
                var end = hud.Placement.WorksAt;
                UiNode hit = null;
                if (end is Vector2 e) foreach (var n in ui.State.nodes) if ((n.pos - e).sqrMagnitude < 0.01f) hit = n;
                Check($"{name}: the line ends on a rock with its item", hit != null && !string.IsNullOrEmpty(hud.Placement.WorksItem),
                    $"line to {end?.ToString() ?? "nothing"}, rock {hit?.kind ?? "-"}, item {hud.Placement.WorksItem ?? "-"}, cursor \"{hud.Placement.CursorText}\"");
                foreach (var (side, yaw) in sides)
                {
                    rig.Yaw = yaw; rig.Jump(where, 18f);
                    yield return Point(at, 20);
                    Photo(System.IO.Path.Combine(dir, name + "-" + side + ".png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                }
            }
            hud.ScriptedInput = null; hud.Placement.Cancel();
        }
    }
}
