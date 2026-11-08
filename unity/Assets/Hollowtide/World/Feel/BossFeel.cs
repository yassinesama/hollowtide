using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The bosses' blows (shift-feel). When the skull colossus smashes a building: a shake and two puffs
    // of dust, so it reads as a collapse. When the bone dragon freezes a belt run: a frost puff running
    // down the frozen tiles from the dragon's end, and a smaller one on each tile as it thaws. When the
    // bone hound leaps a wall: a thud shake and dust where it lands, after its time in the air. World
    // draws the bosses, the ice and its own dust ring; this only adds the shake and the puffs. Nothing
    // shakes or puffs out of sight. Delays run on game time, so they wait on pause and hurry at 2x.
    public sealed class BossFeel
    {
        // The frost runs down the belt at FrostPerMetre seconds a metre, whatever the tile size.
        const float SmashShake = 0.5f, LandShake = 0.25f, SecondPuff = 0.15f, FrostPerMetre = 0.02f;

        struct Later { public float At; public Vector3 Where; public HitEffects Puff; public float Shake; }
        readonly List<Later> waiting = new List<Later>();
        readonly HitEffects dust, frost, thaw;
        float clock;

        public BossFeel(Transform parent)
        {
            dust = Make(parent, "feel: boss dust", new Color(0.55f, 0.47f, 0.38f, 0.9f), 0.45f, 2.6f, 0.8f, 0.7f);
            frost = Make(parent, "feel: frost", new Color(0.82f, 0.92f, 1f, 0.85f), 0.25f, 1.1f, -0.4f, 0.5f);
            thaw = Make(parent, "feel: thaw", new Color(0.82f, 0.92f, 1f, 0.6f), 0.15f, 0.7f, -0.3f, 0.4f);
        }

        static HitEffects Make(Transform parent, string name, Color color, float size, float reach, float fall, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<HitEffects>();
            fx.Color = color; fx.Size = size; fx.Reach = reach; fx.Fall = fall; fx.Life = life;
            return fx;
        }

        public void Clear() => waiting.Clear();

        static bool Seen(Vector3 p) => FeelHooks.InSight(p.x, p.z);

        public void Smashed(int building, string kind, Vector3 at)
        {
            if (!Seen(at)) return;
            FeelHooks.Shake(SmashShake);
            dust.Spawn(at + Vector3.up * 0.8f);
            Wait(SecondPuff, at + Vector3.up * 0.4f, dust, 0f);
        }

        public void Frozen(Vector3[] tiles, float seconds)
        {
            if (tiles == null) return;
            float along = 0f;
            for (int i = 0; i < tiles.Length; i++)
            {
                if (i > 0) along += Vector3.Distance(tiles[i - 1], tiles[i]);
                if (!Seen(tiles[i])) continue;
                Wait(along * FrostPerMetre, tiles[i] + Vector3.up * 0.3f, frost, 0f);
                Wait(seconds + along * FrostPerMetre, tiles[i] + Vector3.up * 0.2f, thaw, 0f);
            }
        }

        // The landing is checked for sight when it happens, not at takeoff: the hound may leap into view.
        public void Leapt(int enemy, string kind, Vector3 from, Vector3 to, float seconds) =>
            Wait(seconds, to + Vector3.up * 0.2f, dust, LandShake);

        void Wait(float after, Vector3 where, HitEffects puff, float shake) =>
            waiting.Add(new Later { At = clock + after, Where = where, Puff = puff, Shake = shake });

        public void Tick()
        {
            clock += Time.deltaTime * FeelHooks.GameSpeed;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var w = waiting[i];
                if (clock < w.At) continue;
                waiting.RemoveAt(i);
                if (w.Shake > 0f) { if (!Seen(w.Where)) continue; FeelHooks.Shake(w.Shake); }
                w.Puff.Spawn(w.Where);
            }
        }
    }
}
