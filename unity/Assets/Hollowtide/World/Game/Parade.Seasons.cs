using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "seasons" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_seasons = Scene("seasons", "maps/abbey", "proof", "-", "-", p => p.SeasonsScene());

        // 18 Nov (feel 50e04560's trees): the abbey's forest through the year, the same view: summer, early autumn (yellowing), late
        // autumn (orange, thinning, leaves on the ground and falling), winter (bare). The season's progress is set for the picture.
        IEnumerator SeasonsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/seasons" : "../../../../Logs/seasons");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            // The view: the forest nearest the fire.
            var wg = WorldGame.Current;
            // The abbey's own trees (the ones you gather): the leafy one nearest the fire, by the same choice the world makes.
            Vector2 view = new Vector2(Cur.HearthX + 12f, Cur.HearthY + 10f); float best = float.MaxValue;
            foreach (var nd in runner.Map.Nodes)
            {
                if (nd.Kind == null || !(nd.Kind.Contains("wood") || nd.Kind.Contains("tree"))) continue;
                if (WorldGame.IsPine(nd.SimId)) continue;   // a pine (content's "tree"); the leafy ones turn
                float d = (nd.X - Cur.HearthX) * (nd.X - Cur.HearthX) + (nd.Y - Cur.HearthY) * (nd.Y - Cur.HearthY);
                if (d < best && d > 64f) { best = d; view = new Vector2(nd.X, nd.Y); }
            }
            // 18 Nov (design: a lumber camp in a wood of the new trees): a camp placed by the tree, in every season picture.
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            Send(new DebugGive { item = "wood", count = 300 }, "wood");
            Vector2? campAt = null;
            yield return host.StartCoroutine(PlaceFirst("lumber_camp", Around(new Vector2(Mathf.Round(view.x + 3f) + 0.5f, Mathf.Round(view.y - 3f) + 0.5f), 2f, 3), v => campAt = v));
            yield return new WaitForSeconds(3f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(view.x, view.y), 18f); }
            var said = new List<string> { $"lumber camp {(campAt.HasValue ? campAt.Value.ToString() : "refused everywhere")}" };
            foreach (var (season, p, file) in new[] { ("Summer", 0.5f, "1-summer"), ("Autumn", 0.15f, "2-autumn-early"), ("Autumn", 0.45f, "3-autumn-mid"), ("Autumn", 0.75f, "4-autumn-late"), ("Winter", 0.1f, "5-winter-start") })
            {
                Send(new DebugSetSeason { season = season }, season);
                WorldGame.SeasonProgressShown = p;
                yield return new WaitForSeconds(2.5f);
                said.Add($"{file}: clumps turned {(wg.Leafy != null ? wg.Leafy.ClumpsTurned : -1)}, fallen {(wg.Leafy != null ? wg.Leafy.ClumpsFallen : -1)}");
                Photo(System.IO.Path.Combine(dir, file + ".png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }
            WorldGame.SeasonProgressShown = -1f;
            // ui 8dc0d469: the working lumber camp on the one card (Gathers with its rate, the ring, Pause), 1.5 s after the click.
            {
                var hudS = Object.FindFirstObjectByType<HollowtideUI>();
                int camp = 0; float bestC = float.MaxValue;
                if (campAt.HasValue) foreach (var b in ui.State.buildings) if (b.kind == "lumber_camp") { float d = (b.pos - campAt.Value).sqrMagnitude; if (d < bestC) { bestC = d; camp = b.id; } }
                if (hudS != null && camp != 0)
                {
                    Send(new DebugSetSeason { season = "Summer" }, "summer");
                    yield return new WaitForSeconds(8f);   // a few logs cut, so it shows a rate
                    hudS.Select(camp);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Photo(System.IO.Path.Combine(dir, "6-lumber-camp-card.png"));
                    yield return new WaitForEndOfFrame(); yield return null;
                    hudS.Select(0);
                }
                said.Add($"camp card {(camp != 0 ? "pictured" : "no camp")}");
            }
            yield return new WaitForSeconds(0.5f);   // the last picture is written
            Check("the forest through the seasons pictured", System.IO.Directory.GetFiles(dir, "*.png").Length >= 5, string.Join(", ", said));
        }
    }
}
