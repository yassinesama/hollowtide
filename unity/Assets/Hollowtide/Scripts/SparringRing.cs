using UnityEngine;

namespace Hollowtide
{
    // The fight dance in the middle ring, same steps as the Godot sparring_ring.gd: circle, one
    // steps in and swings, the other flinches and slides back, both step out, roles swap. Forever.
    public class SparringRing : MonoBehaviour
    {
        public struct Moves { public string[] Attacks; public string[] Hits; public string Guard; }

        const float Radius = 1.6f;
        const float Lunge = 0.45f;
        const float Knock = 0.55f;
        const float TurnSpeed = 0.6f;

        CastMember a, b;
        Moves aMoves, bMoves;
        float angle, rA = Radius, rB = Radius, phaseT, circleLen = 2f;
        string phase = "circle";
        bool aAttacks = true, hitDone;
        int swing;

        public void Begin(CastMember fa, Moves ma, CastMember fb, Moves mb)
        {
            a = fa; b = fb; aMoves = ma; bMoves = mb;
            a.Wander = false;
            b.Wander = false;
            trailA = MakeTrail(a, "1H_Sword");
            trailB = MakeTrail(b, "Blade");
        }

        // Unity's built in TrailRenderer leaves a glowing ribbon behind the weapon tip while swinging.
        TrailRenderer trailA, trailB;
        float freeze;
        public event System.Action<float> Shake;

        TrailRenderer MakeTrail(CastMember c, string weapon)
        {
            var w = c.FindPart(weapon);
            if (w == null) { Debug.LogWarning($"no weapon {weapon} on {c.Def.Name}"); return null; }
            var tip = new GameObject("tip").transform;
            tip.SetParent(w, false);
            tip.localPosition = Effects.WeaponTip(w);
            var t = tip.gameObject.AddComponent<TrailRenderer>();
            t.time = 0.16f;
            t.widthCurve = AnimationCurve.Linear(0, 0.55f, 1, 0.05f);
            t.material = Effects.GlowMaterial(Color.white, true);
            t.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0), new GradientColorKey(new Color(1f, 0.95f, 0.75f), 1) },
                alphaKeys = new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0f, 1) },
            };
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.emitting = false;
            return t;
        }

        static void SetTrail(TrailRenderer t, bool on) { if (t != null) t.emitting = on; }

        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }

        void Update()
        {
            if (a == null) return;
            float dt = Time.deltaTime;
            if (freeze > 0f) { freeze -= dt; return; }
            phaseT += dt;
            var att = aAttacks ? a : b;
            var dfd = aAttacks ? b : a;
            var attMoves = aAttacks ? aMoves : bMoves;
            var dfdMoves = aAttacks ? bMoves : aMoves;
            float rAtt = aAttacks ? rA : rB;
            float rDfd = aAttacks ? rB : rA;

            switch (phase)
            {
                case "circle":
                    angle += TurnSpeed * dt;
                    a.Play("Running_Strafe_Left", 0.3f, 0.5f);
                    b.Play("Running_Strafe_Left", 0.3f, 0.5f);
                    rAtt = Mathf.MoveTowards(rAtt, Radius, dt);
                    rDfd = Mathf.MoveTowards(rDfd, Radius, dt);
                    if (phaseT >= circleLen)
                    {
                        phase = "swing"; phaseT = 0f; hitDone = false;
                        att.Play(attMoves.Attacks[swing % attMoves.Attacks.Length], 0.15f);
                        SetTrail(aAttacks ? trailA : trailB, true);
                        dfd.Play(dfdMoves.Guard, 0.2f);
                    }
                    break;
                case "swing":
                    rAtt = Mathf.Lerp(Radius, Lunge, Smooth(0f, 0.35f, phaseT));
                    if (!hitDone && phaseT >= 0.45f)
                    {
                        hitDone = true;
                        dfd.Play(dfdMoves.Hits[swing % dfdMoves.Hits.Length], 0.1f);
                        // The blow lands: freeze both, sparks, a white flash on the one hit, a light
                        // flash and a small camera shake.
                        var contact = (att.transform.position + dfd.transform.position) / 2f + Vector3.up * 1.1f;
                        Effects.Burst(contact, 14, new Color(1f, 0.7f, 0.2f), 4.5f, 0.12f, 0.3f);
                        Effects.Flash(contact, new Color(1f, 0.9f, 0.7f), 3f, 4f);
                        dfd.Flash();
                        att.HitStop(0.08f);
                        dfd.HitStop(0.08f);
                        freeze = 0.08f;
                        Shake?.Invoke(0.18f);
                    }
                    if (hitDone) rDfd = Mathf.Lerp(Radius, Radius + Knock, Smooth(0.45f, 0.7f, phaseT));
                    if (phaseT >= 1.1f)
                    {
                        phase = "recover"; phaseT = 0f;
                        att.Play("Walking_Backwards", 0.2f);
                        SetTrail(aAttacks ? trailA : trailB, false);
                        dfd.Play(dfdMoves.Guard, 0.3f);
                    }
                    break;
                case "recover":
                    rAtt = Mathf.MoveTowards(rAtt, Radius, 1.8f * dt);
                    rDfd = Mathf.MoveTowards(rDfd, Radius, 1.2f * dt);
                    if (phaseT >= 0.7f)
                    {
                        phase = "circle"; phaseT = 0f;
                        circleLen = Random.Range(1.6f, 2.8f);
                        aAttacks = !aAttacks;
                        if (aAttacks) swing++;
                    }
                    break;
            }

            if (aAttacks) { rA = rAtt; rB = rDfd; } else { rB = rAtt; rA = rDfd; }
            // Unity's ground plane is x and z, like Godot's, so the same circle maths applies.
            var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            a.transform.position = transform.position + dir * rA;
            b.transform.position = transform.position - dir * rB;
            a.Face(b.transform.position - a.transform.position, dt, 20f);
            b.Face(a.transform.position - b.transform.position, dt, 20f);
        }
    }
}
