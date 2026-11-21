using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Hollowtide.World
{
    // Feel's facts as numbers, with no renderer (Yassine, 12 Nov: proofs by numbers, not pictures; world's headless
    // parade calls these). Each check builds the real model from Resources, drives the real CrossbowShot or AimLegs code
    // frame by frame (60 a second) with Animation.Sample, and measures the bones and the bolt. Nothing here draws.
    // A Result fails when its value goes past its limit. All() runs every check; Log() prints one line each and says
    // whether all passed. Every model it makes is destroyed before it returns.
    public static class FeelChecks
    {
        public struct Result
        {
            public string Name; public bool Pass; public float Value, Limit; public string Detail;
            public override string ToString() => "feel check " + (Pass ? "PASS " : "FAIL ") + Name + ": " + Value.ToString("F1") + " (limit " + Limit.ToString("F1") + ") " + Detail;
        }

        // The limits, in degrees unless said.
        public const float AimError = 15f;       // the crossbow against the line to the target, at the shot
        public const float ArmRaiseMax = 150f;   // an upper arm from hanging (0) through straight forward (90) to overhead (180)
        public const float ArmPushMax = 80f, SpinePushMax = 45f, ChestPushMax = 55f, HandPushMax = 45f;   // each bone's turn on top of the clip
        public const float FireHoldSeconds = 3f;
        const float Dt = 1f / 60f;
        static readonly float[] Offsets = { -80f, -40f, 0f, 40f, 80f };   // where the target is, from the body's facing

        public static List<Result> All()
        {
            var r = new List<Result>();
            Legs(r);
            Shooter(r, "hero", LookTable.Hero?.Model ?? "hero with no look row", Clips.Idle, 0.6f);   // his body, from the look table's "hero" row
            Shooter(r, "archer unit", "Characters/RogueHooded", Clips.Idle, 1f);
            BoneArcher(r);
            Bake(r);
            AimLegs.Clear();
            return r;
        }

        public static bool Log()
        {
            bool all = true;
            foreach (var x in All()) { Debug.Log(x.ToString()); all &= x.Pass; }
            Debug.Log("feel check " + (all ? "ALL PASS" : "SOME FAILED"));
            return all;
        }

        static void Add(List<Result> r, string name, float value, float limit, string detail, bool pass)
            => r.Add(new Result { Name = name, Value = value, Limit = limit, Detail = detail, Pass = pass });
        static void AtMost(List<Result> r, string name, float value, float limit, string detail = "")
            => Add(r, name, value, limit, detail, value <= limit);

        // ---- the legs: AimLegs.Pick for every walk and aim angle, steady state (no model needed)
        static void Legs(List<Result> r)
        {
            AimLegs.Clear();
            int id = 900000, wrong = 0; float worstTwist = 0f; var bad = new StringBuilder();
            foreach (float move in new[] { 0f, 37f, 200f })
                for (float off = -180f; off <= 180f; off += 5f)
                {
                    float aim = move + off, root = 0f;
                    AimLegs.Legs legs = AimLegs.Legs.Forward;
                    for (int f = 0; f < 60; f++) legs = AimLegs.Pick(id, true, move, true, aim, Dt, out root);   // 1 s: the root has settled
                    AimLegs.Forget(id++);
                    float twist = Mathf.Abs(Mathf.DeltaAngle(root, aim));
                    worstTwist = Mathf.Max(worstTwist, twist);
                    // the table from a body that was walking forward: under 80 forward, under 128 side on, past it backward
                    float a = Mathf.Abs(Mathf.DeltaAngle(move, aim));
                    var want = a < AimLegs.TwistLimit ? AimLegs.Legs.Forward
                        : a < AimLegs.StrafeLimit + AimLegs.Margin ? (Mathf.DeltaAngle(move, aim) > 0f ? AimLegs.Legs.StrafeLeft : AimLegs.Legs.StrafeRight)
                        : AimLegs.Legs.Backward;
                    if (legs != want && a != 180f) { wrong++; if (bad.Length < 200) bad.Append(" move " + move + " aim off " + off + ": " + legs + " not " + want + ";"); }
                }
            AtMost(r, "legs: torso turn needed, every walk and aim angle", worstTwist, AimLegs.TwistLimit, "(the most the torso must turn once the legs have picked)");
            AtMost(r, "legs: clip picked against the table", wrong, 0f, wrong == 0 ? "forward under 80, side on to 128, backward past it, target on the right steps left" : bad.ToString());

            // a target drifting round from ahead to behind and back with 3 degrees of shake: the legs change exactly 4 times
            int changes = 0; var last = AimLegs.Legs.Forward;
            for (int f = 0; f <= 480; f++)
            {
                float ramp = f <= 240 ? f * 0.75f : (480 - f) * 0.75f;
                var legs = AimLegs.Pick(id, true, 0f, true, ramp + 3f * Mathf.Sin(f * 1.7f), Dt, out _);
                if (legs != last) { changes++; last = legs; }
            }
            AimLegs.Forget(id++);
            AtMost(r, "legs: no flicker on the edges", Mathf.Abs(changes - 4), 0f, changes + " changes for ahead to behind and back (4 wanted)");

            // standing and aiming, the root turns to the target; walking without a target, the root follows the walk
            float rootStand = 0f, rootWalk = 0f;
            for (int f = 0; f < 60; f++) AimLegs.Pick(id, false, 0f, true, 130f, Dt, out rootStand);
            AimLegs.Forget(id++);
            for (int f = 0; f < 60; f++) AimLegs.Pick(id, true, -70f, false, 0f, Dt, out rootWalk);
            AimLegs.Forget(id++);
            AtMost(r, "legs: standing, faces the target", Mathf.Abs(Mathf.DeltaAngle(rootStand, 130f)), 1f);
            AtMost(r, "legs: no target, faces the walk", Mathf.Abs(Mathf.DeltaAngle(rootWalk, -70f)), 1f);
        }

        // ---- one model with its crossbow, driven like the game drives it
        sealed class Rig
        {
            public GameObject Go; public Animation Anim; public CrossbowShot Bow; public AnimationState Base;
            public Transform[] Bones = new Transform[5];   // spine, chest, upperarm.l, upperarm.r, handslot.r
            public Transform ElbowL, ElbowR;
            public readonly Quaternion[] Rest = new Quaternion[5], Sampled = new Quaternion[5];
            public readonly bool[] Keyed = new bool[5];
            public readonly float[] MaxPush = new float[5];
            public float MaxRaise, MaxTwist;
        }
        static readonly string[] BoneNames = { "spine", "chest", "upper arm", "upper arm", "right hand" };
        static readonly float[] PushLimit = { SpinePushMax, ChestPushMax, ArmPushMax, ArmPushMax, HandPushMax };

        static Rig Make(string path, string baseClip)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return null;
            var g = new Rig { Go = Object.Instantiate(prefab) };
            g.Go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            g.Anim = g.Go.GetComponentInChildren<Animation>(true);
            if (g.Anim == null) { Object.DestroyImmediate(g.Go); return null; }
            g.Bow = CrossbowShot.Attach(g.Anim.transform, g.Anim, CrossbowShot.Model());
            if (g.Bow == null) { Object.DestroyImmediate(g.Go); return null; }
            foreach (var t in g.Anim.transform.GetComponentsInChildren<Transform>(true))
            {
                if (g.Bones[0] == null && t.name.ToLowerInvariant().Contains("spine")) g.Bones[0] = t;
                if (t.name == "chest") g.Bones[1] = t;
                if (t.name == "upperarm.l") g.Bones[2] = t;
                if (t.name == "upperarm.r") g.Bones[3] = t;
                if (t.name == "handslot.r") g.Bones[4] = t;
                if (t.name == "lowerarm.l") g.ElbowL = t;
                if (t.name == "lowerarm.r") g.ElbowR = t;
            }
            g.Base = g.Anim[baseClip];
            if (g.Base != null) { g.Base.layer = 0; g.Base.enabled = true; g.Base.weight = 1f; g.Base.speed = 0f; g.Base.wrapMode = WrapMode.Loop; }
            // which bones the clip sets each frame: one it does not set keeps the push from the frame before
            for (int i = 0; i < 5; i++)
            {
                var b = g.Bones[i]; if (b == null) continue;
                g.Rest[i] = b.localRotation;
                b.localRotation = Quaternion.Euler(33f, 47f, 11f) * g.Rest[i];
            }
            g.Anim.Sample();
            for (int i = 0; i < 5; i++)
            {
                var b = g.Bones[i]; if (b == null) continue;
                g.Keyed[i] = Quaternion.Angle(b.localRotation, Quaternion.Euler(33f, 47f, 11f) * g.Rest[i]) > 0.5f;
                if (!g.Keyed[i]) b.localRotation = g.Rest[i];
                g.Rest[i] = b.localRotation;
            }
            return g;
        }

        // One game frame: the body's own clip, the cycle, the pose, then the push on top; then the bones are measured.
        static void Frame(Rig g, float now)
        {
            if (g.Base != null) g.Base.time = Mathf.Repeat(now, Mathf.Max(0.01f, g.Base.length));
            g.Bow.Tick(now);
            g.Anim.Sample();
            for (int i = 0; i < 5; i++) if (g.Bones[i] != null) g.Sampled[i] = g.Bones[i].localRotation;
            g.Bow.Push(Dt);
            for (int i = 0; i < 5; i++)
            {
                var b = g.Bones[i]; if (b == null) continue;
                // a bone the clip sets is measured against the clip; one it does not, against where it started (so a push that piles up shows)
                float push = Quaternion.Angle(b.localRotation, g.Keyed[i] ? g.Sampled[i] : g.Rest[i]);
                g.MaxPush[i] = Mathf.Max(g.MaxPush[i], push);
            }
            if (g.Bones[2] != null && g.ElbowL != null) g.MaxRaise = Mathf.Max(g.MaxRaise, Vector3.Angle(g.ElbowL.position - g.Bones[2].position, Vector3.down));
            if (g.Bones[3] != null && g.ElbowR != null) g.MaxRaise = Mathf.Max(g.MaxRaise, Vector3.Angle(g.ElbowR.position - g.Bones[3].position, Vector3.down));
            g.MaxTwist = Mathf.Max(g.MaxTwist, Mathf.Abs(g.Bow.TwistYaw));
        }

        // A target offset degrees from the body's facing, 12 m off, level with the crossbow.
        static Vector3 Target(Rig g, float offset)
        {
            var at = g.Bow.Crossbow.position;
            float yaw = (g.Anim.transform.eulerAngles.y + offset) * Mathf.Deg2Rad;
            return at + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 12f;
        }

        // The crossbow's way (its long side, from its meshes, toward the nose) against the line from the crossbow to the
        // target. 12 Nov: the first run measured the bolt's forward and got about 107 everywhere; the bolt was laid across.
        static float OffTarget(Rig g, Vector3 target) => Vector3.Angle(CrossbowShot.NoseOf(g.Bow.Crossbow), target - g.Bow.Crossbow.position);

        // Where each of the crossbow's own axes points at this moment: up (degrees above level) and turn (degrees aside
        // from the target, seen from above). Tells a crossbow tipped up apart from one turned aside (12 Nov: 70 off everywhere).
        static string Split(Transform cb, Vector3 target)
        {
            var to = target - cb.position; to.y = 0f;
            var sb = new StringBuilder();
            var names = new[] { "-x", "+x", "-z", "+z" };
            var axes = new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
            for (int i = 0; i < 4; i++)
            {
                var d = cb.TransformDirection(axes[i]);
                float up = 90f - Vector3.Angle(d, Vector3.up);
                var flat = d; flat.y = 0f;
                float turn = flat.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(to, flat, Vector3.up) : 0f;
                sb.Append(" " + names[i] + " up " + up.ToString("F0") + " turn " + turn.ToString("F0") + ";");
            }
            return sb.ToString();
        }

        // The shape found, and the bolt along it, so a wrong axis shows in the log by itself.
        static void Shape(List<Result> r, string who, Rig g)
        {
            CrossbowShot.Shape(g.Bow.Crossbow, out var b, out var nose, out var top);
            float along = Vector3.Angle(g.Bow.Bolt.forward, CrossbowShot.NoseOf(g.Bow.Crossbow));
            AtMost(r, who + ": bolt lies along the crossbow", along, 5f, "crossbow size in its own space " + b.size.ToString("F2") + ", centre " + b.center.ToString("F2") + ", nose " + nose + ", top " + top);
        }

        static void Joints(List<Result> r, string who, Rig g)
        {
            AtMost(r, who + ": upper arm raise", g.MaxRaise, ArmRaiseMax, "(0 hanging, 90 straight forward, 180 overhead)");
            for (int i = 0; i < 5; i++)
            {
                if (i == 3) continue;   // both arms share one line
                float v = i == 2 ? Mathf.Max(g.MaxPush[2], g.MaxPush[3]) : g.MaxPush[i];
                if (g.Bones[i] == null) { Add(r, who + ": " + BoneNames[i] + " turn", 0f, PushLimit[i], "bone not found", false); continue; }
                AtMost(r, who + ": " + BoneNames[i] + " turn on top of the clip", v, PushLimit[i], g.Keyed[i] ? "" : "(the clip does not set this bone: measured from where it started)");
            }
        }

        static bool Missing(List<Result> r, string who, string path, Rig g)
        {
            if (g != null) return false;
            Add(r, who + ": model", 0f, 0f, path + " not found, or no Animation, right hand or crossbow on it", false);
            return true;
        }

        // ---- the hero and the archer unit: steady shots every cycle, a target at each offset
        static void Shooter(List<Result> r, string who, string path, string baseClip, float cycle)
        {
            var g = Make(path, baseClip);
            if (Missing(r, who, path, g)) return;
            Shape(r, who, g);
            int lost = 0; var lostNames = new StringBuilder();
            foreach (var n in new[] { Clips.Reload2H, Clips.Aim2H, Clips.Shoot2H, AimLegs.WalkBackward, AimLegs.StrafeLeftClip, AimLegs.StrafeRightClip })
                if (g.Anim[n] == null) { lost++; lostNames.Append(" " + n); }
            AtMost(r, who + ": clips on the model", lost, 0f, lost == 0 ? "reload, aim, shot, backward walk, both strafes" : "missing:" + lostNames);

            g.Bow.AutoReload = true; g.Bow.Cycle = cycle;
            float worst = 0f, worstFirst = 0f, midAim = -1f; int badCycles = 0, cycles = 0; string split = "";
            var detail = new StringBuilder(); string sample = "";
            foreach (float offset in Offsets)
            {
                g.Bow.Stop();
                var target = Target(g, offset);
                g.Bow.AimAt(target, 999f);
                float now = 0f, next = 0.5f; int shots = 0; float atShot = 0f;
                var seq = new List<int>(); int lastPhase = -1;
                while (shots < 6)
                {
                    bool shoot = now >= next - 1e-4f;
                    if (shoot) { g.Bow.Shot(now); next += cycle; }
                    Frame(g, now);
                    int p = g.Bow.Phase;
                    if (offset == 0f && shots == 3 && p == 2 && midAim < 0f && now >= next - cycle * 0.12f) midAim = OffTarget(g, target);
                    if (shoot)
                    {
                        float off = OffTarget(g, target);
                        if (offset == 0f && shots == 3) split = Split(g.Bow.Crossbow, target);
                        if (shots == 0) worstFirst = Mathf.Max(worstFirst, off); else { worst = Mathf.Max(worst, off); atShot = Mathf.Max(atShot, off); }
                        // the phases between the last shot and this one: shot, reload, aim, once each
                        if (shots >= 2)
                        {
                            cycles++;
                            bool ok = seq.Count == 3 && seq[0] == 3 && seq[1] == 1 && seq[2] == 2;
                            if (!ok) { badCycles++; if (sample.Length == 0) sample = "e.g. " + string.Join(",", seq); }
                        }
                        seq.Clear(); lastPhase = -1;
                        shots++;
                    }
                    if (p != lastPhase) { seq.Add(p); lastPhase = p; }
                    now += Dt;
                }
                detail.Append(" target " + offset + ": " + atShot.ToString("F1") + ";");
            }
            AtMost(r, who + ": crossbow on the target at the shot", worst, AimError, "worst of shots 2 to 6, by target:" + detail + " At target 0, mid aim " + midAim.ToString("F1") + ", axes at the shot:" + split);
            AtMost(r, who + ": crossbow on the target at a first shot from rest", worstFirst, AimError, "(the arms start low and ease up over 0.06 s)");
            AtMost(r, who + ": torso turn", g.MaxTwist, AimLegs.TwistLimit, "(targets out to 80 each side)");
            AtMost(r, who + ": phases shot, reload, aim once per cycle", badCycles, 0f, cycles + " cycles of " + cycle + " s " + (badCycles == 0 ? "in order" : sample + " (3 shot, 1 reload, 2 aim, 0 down)"));
            Joints(r, who, g);
            Object.DestroyImmediate(g.Go);
        }

        // ---- the bone archer: a plain wind-up then the shot, and the fire arrow's 3 s draw then the shot
        static void BoneArcher(List<Result> r)
        {
            const string who = "bone archer", path = "Characters/Skeleton_Rogue";
            var g = Make(path, Clips.Aim2H);
            if (Missing(r, who, path, g)) return;
            Shape(r, who, g);
            float worst = 0f, downWind = 0f; var detail = new StringBuilder(); string seqText = ""; bool seqOk = true;
            foreach (float offset in new[] { 0f, 50f })
            {
                g.Bow.Stop();
                var target = Target(g, offset);
                g.Bow.AimAt(target, 999f);
                const float wind = 1.5f;
                g.Bow.Windup(0f, wind);
                var seq = new List<int>(); int last = -1;
                for (float now = 0f; now < wind + 1f; now += Dt)
                {
                    bool shoot = now >= wind - 1e-4f && now < wind + Dt - 1e-4f;
                    if (shoot) g.Bow.Shot(now);
                    Frame(g, now);
                    if (shoot) { float off = OffTarget(g, target); worst = Mathf.Max(worst, off); detail.Append(" target " + offset + ": " + off.ToString("F1") + ";" + (offset == 0f ? " axes at the shot:" + Split(g.Bow.Crossbow, target) : "")); }
                    if (now < wind && g.Bow.Phase == 0) downWind += Dt;
                    if (g.Bow.Phase != last) { seq.Add(g.Bow.Phase); last = g.Bow.Phase; }
                }
                bool ok = seq.Count == 4 && seq[0] == 1 && seq[1] == 2 && seq[2] == 3 && seq[3] == 0;
                if (!ok) seqOk = false;
                if (seqText.Length == 0 || !ok) seqText = string.Join(",", seq);
            }
            AtMost(r, who + ": crossbow on the target at the shot", worst, AimError, "after a 1.5 s wind-up, by target:" + detail);
            AtMost(r, who + ": seconds the crossbow is down before the shot", downWind, 0f, "(wind-up 1.5 s)");
            Add(r, who + ": phases reload, aim, shot, then down", seqOk ? 0f : 1f, 0f, "seen " + seqText + " (1 reload, 2 aim, 3 shot, 0 down)", seqOk);

            // the fire arrow: the draw holds the aim with the flame lit for the whole 3 s, the shot at the end
            g.Bow.Stop();
            g.Bow.AimAt(Target(g, 20f), 999f);
            g.Bow.FireDraw(0f, FireHoldSeconds);
            float held = 0f, firstDown = -1f; bool burning = false;
            for (float now = 0f; now < FireHoldSeconds + 0.5f; now += Dt)
            {
                bool shoot = now >= FireHoldSeconds - 1e-4f && now < FireHoldSeconds + Dt - 1e-4f;
                if (shoot) g.Bow.Shot(now);
                Frame(g, now);
                if (now < FireHoldSeconds)
                {
                    if (g.Bow.Phase == 0) { if (firstDown < 0f) firstDown = now; }
                    else if (firstDown < 0f) held = now + Dt;
                    if (now > FireHoldSeconds - 0.15f && now < FireHoldSeconds - 0.05f) burning = g.Bow.Burning;
                }
            }
            Add(r, who + ": fire draw holds the aim", held, FireHoldSeconds, firstDown < 0f ? "crossbow up from the draw to the shot" : "came down at " + firstDown.ToString("F2") + " s", firstDown < 0f && held >= FireHoldSeconds - Dt * 1.5f);
            Add(r, who + ": flame on the bolt just before the fire shot", burning ? 1f : 0f, 1f, burning ? "lit" : "not lit", burning);
            Joints(r, who, g);
            Object.DestroyImmediate(g.Go);
        }

        // ---- world's baked crowds: PoseAt on a still model, the same push, no cycle
        static void Bake(List<Result> r)
        {
            const string who = "baked bone archer", path = "Characters/Skeleton_Rogue";
            var g = Make(path, Clips.Aim2H);
            if (Missing(r, who, path, g)) return;
            Shape(r, who, g);
            if (g.Base == null) { Add(r, who + ": aim clip", 0f, 0f, Clips.Aim2H + " missing on " + path, false); Object.DestroyImmediate(g.Go); return; }
            float worst = 0f; var detail = new StringBuilder();
            foreach (var pose in new[] { "reload", "aim", "shoot", "fire_draw" })
                for (float t = 0f; t <= 1f; t += 0.25f)
                {
                    g.Base.time = t * g.Base.length;
                    g.Anim.Sample();
                    for (int i = 0; i < 5; i++) if (g.Bones[i] != null) g.Sampled[i] = g.Bones[i].localRotation;
                    if (pose == "aim" && t == 0f) detail.Append(" clip alone, axes:" + Split(g.Bow.Crossbow, Target(g, 0f)));
                    CrossbowShot.PoseAt(g.Anim.transform, pose, t);
                    if (pose == "aim" && t == 0f) detail.Append(" pushed, axes:" + Split(g.Bow.Crossbow, Target(g, 0f)));
                    for (int i = 0; i < 5; i++)
                    {
                        var b = g.Bones[i]; if (b == null) continue;
                        g.MaxPush[i] = Mathf.Max(g.MaxPush[i], Quaternion.Angle(b.localRotation, g.Keyed[i] ? g.Sampled[i] : g.Rest[i]));
                    }
                    if (g.Bones[2] != null && g.ElbowL != null) g.MaxRaise = Mathf.Max(g.MaxRaise, Vector3.Angle(g.ElbowL.position - g.Bones[2].position, Vector3.down));
                    if (g.Bones[3] != null && g.ElbowR != null) g.MaxRaise = Mathf.Max(g.MaxRaise, Vector3.Angle(g.ElbowR.position - g.Bones[3].position, Vector3.down));
                    if (pose != "reload" && t == 0f)
                    {
                        float off = OffTarget(g, Target(g, 0f));
                        worst = Mathf.Max(worst, off); detail.Append(" " + pose + ": " + off.ToString("F1") + ";");
                    }
                    for (int i = 0; i < 5; i++) if (g.Bones[i] != null && !g.Keyed[i]) g.Bones[i].localRotation = g.Rest[i];   // a still model starts clean each bake
                }
            AtMost(r, who + ": crossbow straight ahead when aiming", worst, AimError, "by pose:" + detail);
            Joints(r, who, g);
            Object.DestroyImmediate(g.Go);
        }
    }
}
