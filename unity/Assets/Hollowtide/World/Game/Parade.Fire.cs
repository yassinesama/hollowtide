using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "fire" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_fire = Scene("fire", "maps/test-walled-ring", "-", "-", "-", p => p.Fire());

        IEnumerator Fire()
        {
            foreach (var item in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = item, count = 200 }, "give");
            Send(new PlaceBuilding { kind = "sawmill", pos = new Vector2(0f, 6f) }, "sawmill");
            yield return new WaitForSeconds(0.5f);
            Spawn("bone_archer", 0f, 16f, 10, 1f);   // 6 stay live (the near set), the rest are baked
            var drawAt = new Dictionary<int, float>(); var holds = new List<float>();
            int liveDraws = 0, bakedDraws = 0, bakedHeld = 0, bakedWrong = 0;
            System.Action<int, int, float> seen = (type, id, amount) =>
            {
                if (!SimIds.IsEnemy(id)) return;
                int slot = SimIds.Slot(id);
                if (type == EventTypes.FireArrowDraw) drawAt[slot] = Time.time;
                if (type == EventTypes.FireArrow && drawAt.TryGetValue(slot, out var t0)) { holds.Add(Time.time - t0); drawAt.Remove(slot); }
            };
            WorldGame.EventSeen += seen;
            var crowd = WorldGame.Current.Crowd; var creatures = WorldGame.Current.Creatures;
            float end = Time.time + 14f;
            var counted = new HashSet<int>();
            while (Time.time < end)
            {
                yield return null;
                foreach (var kv in drawAt)
                {
                    bool live = creatures != null && creatures.IsNear(kv.Key);
                    if (counted.Add(kv.Key * 1000 + (int)kv.Value)) { if (live) liveDraws++; else bakedDraws++; }
                    // The first frames are skipped: the world reads the events after the crowd has drawn that frame, so the frame
                    // the draw starts on still shows the pose before it (first run: 4 frames of 660).
                    if (live || Time.time - kv.Value > 2.8f || Time.time - kv.Value < 0.1f) continue;
                    int shown = crowd.ShownState(kv.Key);
                    if (shown == CrowdRenderer.FireDraw) bakedHeld++; else if (shown >= 0) bakedWrong++;
                }
            }
            WorldGame.EventSeen -= seen;
            Check("fire draws", liveDraws > 0 && bakedDraws > 0, $"{liveDraws} live and {bakedDraws} baked archers drew a fire arrow");
            bool held = holds.Count > 0 && holds.TrueForAll(h => Mathf.Abs(h - 3f) < 0.25f);
            Check("fire hold", held, holds.Count == 0 ? "no arrow was let go after a draw" : $"{holds.Count} holds, {Mathf.Min(holds.ToArray()):F2} to {Mathf.Max(holds.ToArray()):F2} s (want 3.0)");
            Check("fire baked pose", bakedHeld > 0 && bakedWrong == 0, $"baked bodies in the fire draw pose for {bakedHeld} frames, another pose for {bakedWrong} frames during a hold");
        }
    }
}
