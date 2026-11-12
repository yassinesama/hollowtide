using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The bone archer and the necromancer on the human skeleton (design, 11 Nov evening; content: Skeleton_Rogue and
    // Skeleton_Mage, recoloured). World finds their legacy Animation (CreatureLook.Creature.Anim) and plays nothing on
    // it; feel sets one clip's time each frame on the base layer, so a clip can stop on any frame:
    //   the walk (Walking_D_Skeletons) moves with the ground walked, so the feet do not slide;
    //   standing, the archer holds its crossbow up (2H_Ranged_Aiming), the necromancer stands on the walk's first frame;
    //   the necromancer's raise plays Spellcast_Raise once;
    //   a hit plays Hit_A once over the walk (upper body free of it is not needed: it is short);
    //   the death plays Death_C_Skeletons once and stays on its last frame (ClampForever), which world's corpse keeps.
    // The archer's shots are CrossbowShot's, on the upper body over all of this.
    public sealed class SkinnedMotion
    {
        const string Walk = "Walking_D_Skeletons", Stand = "2H_Ranged_Aiming", Death = "Death_C_Skeletons", Cast = "Spellcast_Raise", Hit = "Hit_A";
        const float StrideMetres = 1.6f;   // ground covered by one walk cycle (to check in the walk pictures)
        const float HitSeconds = 0.5f;

        sealed class Body
        {
            public Animation Anim; public CrossbowShot Bow; public string Kind, Playing;
            public float WalkPhase, CastAt = -99f, DiedAt = -1f, HitAt = -99f;
        }

        readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();

        public static bool Has(Animation anim) => anim != null;

        // Each frame for each skinned creature: moved is the ground walked this frame (game metres).
        public void Tick(int id, string kind, Animation anim, float moved, float now, bool dying)
        {
            seen.Add(id);
            if (!bodies.TryGetValue(id, out var b) || b.Anim != anim)
            {
                b?.Bow?.Stop();
                b = new Body { Anim = anim, Kind = kind };
                foreach (var n in new[] { Walk, Stand, Death, Cast, Hit })
                    if (anim[n] != null) { anim[n].wrapMode = WrapMode.ClampForever; anim[n].speed = 0f; anim[n].layer = 0; }
                if (kind == "bone_archer") b.Bow = CrossbowShot.Attach(anim.transform, anim, CrossbowShot.Model());
                bodies[id] = b;
            }
            if (dying && b.DiedAt < 0f) { b.DiedAt = now; b.Bow?.Stop(); }
            if (b.DiedAt >= 0f) Pose(b, Death, now - b.DiedAt);
            else if (now - b.CastAt < Length(b, Cast)) Pose(b, Cast, now - b.CastAt);
            else if (now - b.HitAt < HitSeconds && anim[Hit] != null) Pose(b, Hit, (now - b.HitAt) / HitSeconds * Length(b, Hit));
            else if (moved > 0.0005f)
            {
                b.WalkPhase = Mathf.Repeat(b.WalkPhase + moved / StrideMetres, 1f);
                Pose(b, Walk, b.WalkPhase * Length(b, Walk));
            }
            else if (kind == "bone_archer" && anim[Stand] != null) Pose(b, Stand, Mathf.Repeat(now, Length(b, Stand)));
            else Pose(b, Walk, b.WalkPhase * Length(b, Walk));
            if (b.DiedAt < 0f) b.Bow?.Tick(now);
            anim.Sample();
            if (b.DiedAt < 0f) b.Bow?.Push(Time.deltaTime);   // on top of the sampled pose
        }

        // After every creature's Tick: forget the ones that went.
        public void Sweep()
        {
            gone.Clear();
            foreach (var id in bodies.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { bodies[id].Bow?.Stop(); bodies.Remove(id); }
            seen.Clear();
        }

        void Pose(Body b, string clip, float t)
        {
            var st = b.Anim[clip];
            if (st == null) return;
            if (b.Playing != clip)
            {
                if (b.Playing != null && b.Anim[b.Playing] != null) { b.Anim[b.Playing].enabled = false; b.Anim[b.Playing].weight = 0f; }
                st.enabled = true; st.weight = 1f; st.speed = 0f; b.Playing = clip;
            }
            st.time = Mathf.Clamp(t, 0f, st.length);
        }

        // The walk clip's beat, for the walk pictures: true while the body walks, phase 0 to 1 over one cycle.
        public bool WalkBeat(int id, out float phase)
        {
            phase = 0f;
            if (!bodies.TryGetValue(id, out var b) || b.Playing != Walk) return false;
            phase = b.WalkPhase;
            return true;
        }

        static float Length(Body b, string clip) => b.Anim[clip] != null ? b.Anim[clip].length : 0f;

        // From CreatureMotion's handlers. Seconds are game seconds, like now.
        public bool Windup(int id, float now, float seconds)
        {
            if (!bodies.TryGetValue(id, out var b) || b.Bow == null || b.DiedAt >= 0f) return false;
            b.Bow.OnFire = false;
            b.Bow.Begin(now, Mathf.Min(seconds, 1.2f), Mathf.Max(0f, seconds - 1.2f));
            return true;
        }

        // The fire arrow's draw (sim FireArrowDraw, 3 s): reload and aim in the first 1.2 s, held with the flame after.
        public void FireDraw(int id, float now, float seconds)
        {
            if (!bodies.TryGetValue(id, out var b) || b.Bow == null || b.DiedAt >= 0f) return;
            b.Bow.OnFire = true;
            b.Bow.Begin(now, 1.2f, Mathf.Max(0f, seconds - 1.2f * 0.7f));
        }

        public void Shot(int id, float now) { if (bodies.TryGetValue(id, out var b) && b.Bow != null && b.DiedAt < 0f) b.Bow.Shot(now); }

        // The enemy archer's torso turns toward what it shoots (12 Nov: it still stops to fire; only the turn, no strafe).
        public void AimAt(int id, Vector3 point, float holdSeconds) { if (bodies.TryGetValue(id, out var b) && b.Bow != null && b.DiedAt < 0f) b.Bow.AimAt(point, holdSeconds); }
        public void Raise(int id, float now) { if (bodies.TryGetValue(id, out var b)) b.CastAt = now; }
        public void Struck(int id, float now) { if (bodies.TryGetValue(id, out var b) && b.DiedAt < 0f && now - b.CastAt > Length(b, Cast)) b.HitAt = now; }

        public void Clear()
        {
            foreach (var b in bodies.Values) b.Bow?.Stop();
            bodies.Clear(); seen.Clear();
        }
    }
}
