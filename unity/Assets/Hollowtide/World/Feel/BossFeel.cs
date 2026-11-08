using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The bosses' blows (shift-feel), by the 8 Nov rule "each boss breaks a basic base its own way".
    // Dragon: small flames licking on every burning thing (read from the sim's burning list each frame,
    // so they stop when the fire does), embers when a burning thing collapses. The breath itself is
    // world's fire stream alone (8 Nov: one fire, not two). Ox: a dust trail behind its charge, a burst of splinters and dust plus a shake on
    // the hit, bigger when the wall piece breaks. Colossus: a shake, a ring of dust at the full reach of
    // its crush, a puff where each unit fell. Hound: dust and a thud where it lands. A big boss treading
    // down a tree: a needle puff, wood chips and the smallest shake. World draws the
    // breath, the charge, the crush ring and the bosses; this only adds the puffs and the shake. Nothing
    // shows or shakes out of sight. Delays run on game time, so they wait on pause and hurry at 2x.
    public sealed class BossFeel
    {
        const float TrampleShake = 0.08f, LandShake = 0.25f, ChargeShake = 0.35f, BrokeShake = 0.5f, CrushShake = 0.6f;
        const float LickEvery = 0.2f, TrailEvery = 0.08f;
        const int RingPuffs = 18, MostLicks = 24;

        struct Later { public float At; public Vector3 Where; public HitEffects Puff; public float Shake; }
        struct Charge { public int Enemy; public Vector3 From, To; public float Start, Seconds, Next; }

        readonly List<Later> waiting = new List<Later>();
        readonly List<Charge> charges = new List<Charge>();
        readonly HitEffects dust, lick, ember, splinter, needles;
        float clock, nextLick;

        public BossFeel(Transform parent)
        {
            dust = Make(parent, "feel: boss dust", new Color(0.55f, 0.47f, 0.38f, 0.9f), 0.45f, 2.6f, 0.8f, 0.7f);
            // Fire is small, tight and rising (a negative fall lifts): a little flicker on burning things, not a
            // burst of orange balls (world's 8 Nov pictures read as polka dots).
            lick = Make(parent, "feel: flames", new Color(1f, 0.75f, 0.25f, 0.85f), 0.07f, 0.12f, -2.4f, 0.3f);
            ember = Make(parent, "feel: embers", new Color(1f, 0.4f, 0.08f, 1f), 0.08f, 1.6f, -0.6f, 1.1f);
            splinter = Make(parent, "feel: splinters", new Color(0.6f, 0.42f, 0.24f, 1f), 0.12f, 3.2f, 2.5f, 0.6f);
            needles = Make(parent, "feel: needles", new Color(0.12f, 0.38f, 0.22f, 0.95f), 0.1f, 1.4f, 1.2f, 0.6f);
        }

        static HitEffects Make(Transform parent, string name, Color color, float size, float reach, float fall, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<HitEffects>();
            fx.Color = color; fx.Size = size; fx.Reach = reach; fx.Fall = fall; fx.Life = life;
            return fx;
        }

        public void Clear() { waiting.Clear(); charges.Clear(); }

        static bool Seen(Vector3 p) => FeelHooks.InSight(p.x, p.z);

        // A big boss walked through a tree: a puff of needles at crown height and a smaller one lower, a
        // few pale wood chips on the ground (world's sound gives the crack), and the smallest of shakes.
        public void Trampled(int node, Vector3 at)
        {
            if (!Seen(at)) return;
            needles.Spawn(at + Vector3.up * 1.6f);
            Wait(0.08f, at + Vector3.up * 1.0f, needles, 0f);
            FeelHooks.Shake(TrampleShake);
            var marks = FeelHooks.Marks;
            if (marks == null) return;
            for (int k = 0; k < 4; k++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                marks.Spawn(GroundMarks.Kind.Bone, at + Vector3.up * 0.5f, 0.15f, 0.15f, 0.6f, 0f, 0.3f, new Vector3(Mathf.Cos(a), 1f, Mathf.Sin(a)) * 1.8f);
            }
        }

        // Anything destroyed: if it burnt down, embers fly up.
        public void Destroyed(int id, string kind, Vector3 at, bool burnt)
        {
            if (!burnt || !Seen(at)) return;
            ember.Spawn(at + Vector3.up * 0.6f);
            Wait(0.12f, at + Vector3.up * 0.3f, ember, 0f);
        }

        public void ChargeStarted(int enemy, Vector3 from, Vector3 to, float seconds) =>
            charges.Add(new Charge { Enemy = enemy, From = from, To = to, Start = clock, Seconds = Mathf.Max(0.05f, seconds), Next = clock });

        public void ChargeHit(int enemy, Vector3 at, bool broke)
        {
            charges.RemoveAll(c => c.Enemy == enemy);
            if (!Seen(at)) return;
            FeelHooks.Shake(broke ? BrokeShake : ChargeShake);
            dust.Spawn(at + Vector3.up * 0.6f);
            splinter.Spawn(at + Vector3.up * 0.8f);
            if (broke) { Wait(0.1f, at + Vector3.up * 0.4f, splinter, 0f); Wait(0.15f, at + Vector3.up * 0.3f, dust, 0f); }
        }

        // The colossus: one shake, a ring of dust at the edge of its reach, a puff where each unit fell.
        public void Crushed(int enemy, Vector3 at, float reach, Vector3[] unitsKilled)
        {
            if (Seen(at)) FeelHooks.Shake(CrushShake);
            for (int i = 0; i < RingPuffs; i++)
            {
                float a = i * Mathf.PI * 2f / RingPuffs;
                var p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * reach + Vector3.up * 0.3f;
                if (Seen(p)) Wait(0.05f, p, dust, 0f);
            }
            if (unitsKilled == null) return;
            foreach (var u in unitsKilled) if (Seen(u)) Wait(0.08f, u + Vector3.up * 0.2f, dust, 0f);
        }

        // The hound lands after its time in the air; sight is checked at the landing, it may leap into view.
        public void Leapt(int enemy, string kind, Vector3 from, Vector3 to, float seconds) =>
            Wait(seconds, to + Vector3.up * 0.2f, dust, LandShake);

        void Wait(float after, Vector3 where, HitEffects puff, float shake) =>
            waiting.Add(new Later { At = clock + after, Where = where, Puff = puff, Shake = shake });

        public void Tick()
        {
            float step = Time.deltaTime * FeelHooks.GameSpeed;
            clock += step;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var w = waiting[i];
                if (clock < w.At) continue;
                waiting.RemoveAt(i);
                if (w.Shake > 0f) { if (!Seen(w.Where)) continue; FeelHooks.Shake(w.Shake); }
                w.Puff.Spawn(w.Where);
            }
            ShowFires();
            // The charge's dust trail, at where the ox should be by now along its line.
            for (int i = charges.Count - 1; i >= 0; i--)
            {
                var c = charges[i];
                float t = (clock - c.Start) / c.Seconds;
                if (t >= 1f) { charges.RemoveAt(i); continue; }
                if (clock < c.Next) continue;
                c.Next = clock + TrailEvery;
                charges[i] = c;
                var p = Vector3.Lerp(c.From, c.To, t) + Vector3.up * 0.15f;
                if (Seen(p)) dust.Spawn(p);
            }
        }

        // Every LickEvery seconds of game time, a small flame at a random spot on each burning thing in
        // sight, at most MostLicks a round so a whole burning wall does not flood the puff pool.
        void ShowFires()
        {
            if (clock < nextLick) return;
            nextLick = clock + LickEvery;
            var burning = FeelHooks.Burning;
            int shown = 0;
            for (int i = 0; i < burning.Count && shown < MostLicks; i++)
            {
                var b = burning[i];
                if (b.SecondsLeft <= 0f) continue;
                float h = b.HalfWidth > 0f ? b.HalfWidth : 0.5f;
                var p = b.Pos + new Vector3(Random.Range(-h, h), 0.5f, Random.Range(-h, h));
                if (!Seen(p)) continue;
                lick.Spawn(p);
                shown++;
            }
        }
    }
}
