using UnityEngine;

namespace Hollowtide.World
{
    // Every bow user carries the KayKit crossbow and shows a reload, an aim and a shot on each shot (design, 11 Nov,
    // Yassine: "crossbow is fine if you only have that"), with the pack's own clips (2H_Ranged_Reload,
    // 2H_Ranged_Aiming, 2H_Ranged_Shoot) sped to fit the time between shots. They play on the upper body only (from the
    // spine up, a copy of each clip on layer 2), so the legs keep whatever the body's own walk or stand is. A bolt sits on
    // the crossbow from the end of the reload until the shot; for the bone archer's fire arrow the aim holds for the
    // sim's draw (FireArrowDraw, 3 s) with a flame on the bolt's tip. The caller says when a cycle starts and when the
    // shot leaves (the hero: HeroShot; the bone archer: its wind-up or draw, then EnemyShot or FireArrow).
    public sealed class CrossbowShot
    {
        const string Reload = "2H_Ranged_Reload", Aim = "2H_Ranged_Aiming", Shoot = "2H_Ranged_Shoot";
        // Shares of a cycle; the shot gets the rest. A short cycle (under 1 s: the hero, a plain enemy shot) gives the aim
        // more of it, so the raised crossbow is seen (11 Nov: 0.3 s each read as nothing).
        float ReloadShare => cycleSeconds < 1f ? 0.28f : 0.45f;
        float AimShare => cycleSeconds < 1f ? 0.42f : 0.25f;
        const string Copy = "xb_";   // the upper body copies

        static Material shaftMat, headMat, flameMat;

        readonly Animation anim;
        readonly Transform crossbow, bolt, flame;
        float cycleStart = -99f, cycleSeconds = 0.6f, holdUntil = -99f, shotAt = -99f;
        string playing;
        // The clip being let go while the next comes in: SwapSeconds of blend between them, so his head and arms move from one
        // to the next as they would (21 Nov, the sinking scene: swapped at once at every reload, aim and shot, his head jumped
        // 10 to 15 cm against his chest and the stack on his back with it, 15 cm at its top in one frame).
        string fading; float blendIn = 1f;
        const float SwapSeconds = 0.15f;

        public bool OnFire;
        public bool AutoReload;
        public float Cycle { get => cycleSeconds; set => cycleSeconds = Mathf.Max(0.2f, value); }   // seconds between shots

        // ---- the push (11 Nov, bows2: KayKit's reload, aim and shot looked alike from the game camera, the crossbow low
        // across the hips): a turn of a few bones on top of the clip, after the body is posed, within what shoulders do.
        //   aim:    both upper arms raised 60 degrees forward, the chest back 10 (11 Nov: 35 left it at the chest): the stock comes up to the shoulder
        //   reload: the crossbow's nose tipped 40 degrees down at the right hand, the chest bowed 10 over it
        //   shot:   both upper arms kicked up 12 degrees in 0.08 s, back over 0.25 s, on top of the aim, which holds through the shot
        // Each eases in and out over 0.06 s (12 Nov: at the hero's 0.6 s cycle, 0.12 never reached the shoulder before the
        // shot, and the aim dropped as the shot began). Elbows are left to the clip.
        // 12 Nov, third parade: each clip holds the crossbow its own way (the bone archer's aim clip 46 down, the hero's shot
        // clip far up and aside), so a fixed raise suited none. The aim is now solved from the pose: both upper arms turn by
        // the one rotation that lays the crossbow's nose on the level line to the target, at most AimMax, so the kick on
        // top stays inside 80. AimArms is kept only for a body whose crossbow is not found.
        const float AimArms = 60f, AimMax = 68f, AimChest = -10f, ReloadNose = 40f, ReloadChest = 10f, Kick = 12f, Ease = 0.06f;
        Transform armL, armR, chest, handR, body, spineBone;
        float wAim, wReload, wShot;
        // The chest's lean forward to reload and back to aim, at most ChestRate degrees a second (21 Nov, the sinking scene: eased
        // with the arms over 0.06 s, it swung 20 degrees in one frame at 15 frames a second, the stack on his back with it).
        float lean;
        const float ChestRate = 80f;

        // ---- the turn toward the target (Yassine, 12 Nov: the weapon faces the target, the body follows): the spine and
        // chest turn about up, half each, toward the aim point, clamped to AimLegs.TwistLimit; the legs keep the walk.
        // AimLegs decides when the legs give way. The arms' push then lifts about the turned chest's right, not the hips'.
        const float TwistRate = 400f;   // degrees a second, so a new target swings the torso round, never snaps it
        Vector3 aimPoint; float aimUntil = -99f;
        public float TwistYaw { get; private set; }

        // Where he aims, for holdSeconds (each shot sets it; a steady target from the sim can set it every frame).
        public void AimAt(Vector3 point, float holdSeconds) { aimPoint = point; aimUntil = Time.time + holdSeconds; }
        int phase;   // 0 nothing, 1 reload, 2 aim, 3 shot
        int logged = -1;
        readonly int id;
        static int next;

        // The bones a shot poses, found by name under a model: both upper arms, the chest, the right hand slot, and the crossbow
        // when the model carries one. Each is null when the model has none.
        static (Transform armL, Transform armR, Transform chest, Transform handR, Transform crossbow) Bones(Transform model)
        {
            Transform armL = null, armR = null, chest = null, handR = null, cb = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "upperarm.l") armL = t;
                if (t.name == "upperarm.r") armR = t;
                if (t.name == "chest") chest = t;
                if (t.name == "handslot.r") handR = t;
                if (t.name == "2H_Crossbow") cb = t;
            }
            return (armL, armR, chest, handR, cb);
        }

        CrossbowShot(Animation anim, Transform crossbow, Transform spine)
        {
            this.anim = anim; this.crossbow = crossbow; id = ++next;
            body = anim.transform; spineBone = spine;
            (armL, armR, chest, handR, _) = Bones(body);
            shaftMat ??= WorldKit.NoSnow(WorldKit.Toon(new Color(0.95f, 0.88f, 0.68f), null, 1.5f));   // light, against the dark crossbow (design, 11 Nov)
            headMat ??= WorldKit.NoSnow(WorldKit.Toon(new Color(0.25f, 0.25f, 0.28f), null, 1f));
            flameMat ??= WorldKit.NoSnow(WorldKit.Toon(new Color(1f, 0.55f, 0.15f), null, 0f, new Color(2.4f, 1.1f, 0.3f)));
            // Drawn with the bodies, after world's seen-through silhouette (world, 11 Nov), so it never shows through.
            shaftMat.renderQueue = headMat.renderQueue = flameMat.renderQueue = WorldKit.BodyQueue;
            var cube = WorldKit.Primitive(PrimitiveType.Cube);
            // The bolt lies along the crossbow's long side, on top of it, in metres whatever the crossbow node's own scale
            // (11 Nov: the pack's node is scaled, and a bolt sized in its space was too small to see). The long side and
            // the top come from the crossbow's meshes, in its own space.
            bool any = Shape(crossbow, out var local, out noseLocal, out var top);
            float unit = Mathf.Max(1e-4f, Mathf.Abs(crossbow.lossyScale.x));   // metres per crossbow unit
            float lengthM = any ? Mathf.Clamp(Mathf.Abs(Vector3.Dot(local.size, noseLocal)) * unit * 1.1f, 0.45f, 0.75f) : 0.5f;   // a little past the nose, so it reads
            bolt = new GameObject("feel: bolt").transform;
            bolt.SetParent(crossbow, false);
            bolt.localPosition = any ? local.center + Vector3.Scale(local.extents, top) : Vector3.zero;
            bolt.localRotation = any ? Quaternion.LookRotation(noseLocal, top) : Quaternion.identity;
            bolt.localScale = Vector3.one / unit;   // children below are in metres
            Piece(bolt, cube, shaftMat, new Vector3(0f, 0.03f, 0.08f), new Vector3(0.04f, 0.04f, lengthM));
            Piece(bolt, cube, headMat, new Vector3(0f, 0.03f, 0.08f + lengthM * 0.5f), new Vector3(0.07f, 0.07f, 0.08f));
            flame = Piece(bolt, WorldKit.Primitive(PrimitiveType.Sphere), flameMat, new Vector3(0f, 0.03f, 0.08f + lengthM * 0.5f + 0.06f), Vector3.one * 0.14f);
            bolt.gameObject.SetActive(false);
            foreach (var n in new[] { Reload, Aim, Shoot })
            {
                if (anim[n] == null || anim[Copy + n] != null) continue;
                anim.AddClip(anim[n].clip, Copy + n);
                var st = anim[Copy + n];
                st.layer = 2; st.wrapMode = WrapMode.ClampForever; st.speed = 0f; st.weight = 0f; st.enabled = false;
                if (spine != null) Upper(st, spine);
            }
        }

        // The copies move his spine, chest and arms, not his neck and head: those keep his own clip (21 Nov, the sinking scene: the
        // reload and aim clips run here in a fraction of their length, so a head that follows them nodded several times faster
        // than a head does, 10 to 15 cm against his chest in a frame, the stack on his back pushed with it).
        static void Upper(AnimationState st, Transform t)
        {
            var n = t.name.ToLowerInvariant();
            if (n.Contains("neck") || n.Contains("head")) return;
            st.AddMixingTransform(t, false);
            foreach (Transform c in t) Upper(st, c);
        }

        // The crossbow's own way, from its meshes in its own space (12 Nov, FeelChecks: the bolt was laid along x or z only,
        // and every crossbow measured about 107 degrees off its target whatever the target, so its long side is another
        // axis). nose: the longest of x, y and z, signed toward the end farther from the hand (the grip sits behind the
        // middle). top: the thinnest axis, positive. False when the crossbow has no mesh.
        public static bool Shape(Transform crossbow, out Bounds local, out Vector3 nose, out Vector3 top)
        {
            local = new Bounds(Vector3.zero, Vector3.zero); bool any = false;
            nose = Vector3.forward; top = Vector3.up;
            if (crossbow == null) return false;
            foreach (var mf in crossbow.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var p = crossbow.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { local = new Bounds(p, Vector3.zero); any = true; } else local.Encapsulate(p);
                }
            }
            if (!any) return false;
            var s = local.size;
            int longest = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            int thinnest = s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
            if (thinnest == longest) thinnest = (longest + 1) % 3;
            nose = Vector3.zero; nose[longest] = local.center[longest] >= 0f ? 1f : -1f;
            top = Vector3.zero; top[thinnest] = 1f;
            return true;
        }

        // The way the crossbow points, in the world (for the checks, and the bake which has no CrossbowShot).
        public static Vector3 NoseOf(Transform crossbow) => crossbow != null && Shape(crossbow, out _, out var n, out _) ? crossbow.TransformDirection(n).normalized : Vector3.zero;
        Vector3 noseLocal = Vector3.forward;
        public Vector3 Nose => crossbow.TransformDirection(noseLocal).normalized;

        // body: the skinned model. crossbowModel: RogueHooded's 2H_Crossbow node, copied into handslot.r when the body
        // has no crossbow of its own (world places one on the hero and our units). Null when the body has no Animation,
        // no right hand or no crossbow.
        public static CrossbowShot Attach(Transform body, Animation anim, GameObject crossbowModel)
        {
            if (anim == null || body == null) return null;
            Transform cb = null, hand = null, spine = null;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "2H_Crossbow") cb = t;
                if (t.name == "handslot.r") hand = t;
                if (spine == null && t.name.ToLowerInvariant().Contains("spine")) spine = t;
            }
            if (cb == null && hand != null && crossbowModel != null)
            {
                cb = Object.Instantiate(crossbowModel, hand, false).transform;
                cb.name = "2H_Crossbow";
                cb.localPosition = Vector3.zero; cb.localRotation = Quaternion.identity;
            }
            if (cb == null) return null;
            cb.gameObject.SetActive(true);
            // The pack's crossbow imports with its renderer off (fbx visibility off; world, 11 Nov): every one on, on a
            // copy and on a crossbow the body already had.
            foreach (var rend in cb.GetComponentsInChildren<Renderer>(true)) rend.enabled = true;
            return new CrossbowShot(anim, cb, spine);
        }

        // RogueHooded's crossbow, the one model every bow user carries (found once).
        static GameObject model; static bool looked;
        public static GameObject Model()
        {
            if (looked) return model;
            looked = true;
            var rogue = Resources.Load<GameObject>("Characters/RogueHooded");
            if (rogue != null) foreach (var t in rogue.GetComponentsInChildren<Transform>(true)) if (t.name == "2H_Crossbow") model = t.gameObject;
            if (model == null) Debug.LogWarning("CrossbowShot: no 2H_Crossbow in Characters/RogueHooded");
            return model;
        }

        public void Show(bool on) { if (crossbow != null && crossbow.gameObject.activeSelf != on) crossbow.gameObject.SetActive(on); }

        // A new cycle: the reload and the aim over seconds, then held on the aim until hold more seconds have gone.
        public void Begin(float now, float seconds, float hold = 0f)
        {
            cycleStart = now; cycleSeconds = Mathf.Max(0.2f, seconds);
            holdUntil = now + cycleSeconds * (ReloadShare + AimShare) + Mathf.Max(0f, hold);
        }

        // The bone archer's wind-up (sim AttackWindup) and fire draw (FireArrowDraw), here so the checks drive the same
        // timing as the game. Reload and aim fit in the first part (at most 1.2 s), then the aim holds until the shot is
        // due, plus Grace so a shot a frame late never finds the arms lowered (12 Nov, FeelChecks: the wind-up's hold ended
        // 0.36 s before the shot, so the archer dropped its crossbow just before every plain shot).
        const float Grace = 0.1f;
        public void Windup(float now, float seconds) { OnFire = false; Ready(now, seconds); }
        public void FireDraw(float now, float seconds) { OnFire = true; Ready(now, seconds); }
        void Ready(float now, float seconds)
        {
            float c = Mathf.Clamp(seconds, 0.2f, 1.2f);
            Begin(now, c);
            holdUntil = now + Mathf.Max(seconds, c * (ReloadShare + AimShare)) + Grace;
        }

        // For the checks (FeelChecks) and anyone who needs to read the cycle.
        public int Phase => phase;   // 0 nothing, 1 reload, 2 aim, 3 shot
        public Transform Crossbow => crossbow;
        public Transform Bolt => bolt;   // its forward is the way the crossbow points
        public bool Burning => flame != null && flame.gameObject.activeSelf;

        // The shot left: the shot clip plays from its start, the bolt is gone.
        public void Shot(float now)
        {
            if (now > AimEnd + cycleSeconds) Begin(now - cycleSeconds * (ReloadShare + AimShare), cycleSeconds);   // a shot with no cycle just before it: shoot from the aim
            shotAt = now;
        }

        float AimEnd => Mathf.Max(cycleStart + cycleSeconds * (ReloadShare + AimShare), holdUntil);
        float ShotSeconds => cycleSeconds * (1f - ReloadShare - AimShare);

        // The cycle owns the upper body: reloading, aiming or holding, or the shot still playing out.
        public bool Busy(float now) => now >= cycleStart && (now < AimEnd || (shotAt >= cycleStart && now - shotAt < ShotSeconds + 0.05f));

        public bool Loaded(float now) => now >= cycleStart + cycleSeconds * ReloadShare && !(shotAt >= cycleStart && now >= shotAt);

        // Each frame; lets the upper body go when the cycle is over.
        public void Tick(float now)
        {
            // 18:46 and 18:49 range runs: after a new run its model is destroyed while the bow users still tick it.
            if (anim == null || bolt == null || flame == null) return;
            // A steady shooter (the hero, our archers: only the shot is told): once the shot has played, reload and aim
            // for the next one at once, and hold the aim two cycles before lowering.
            if (AutoReload && shotAt >= cycleStart && now >= shotAt + ShotSeconds) Begin(now, cycleSeconds, cycleSeconds * 2f);
            if (!Busy(now)) { Release(); phase = 0; return; }
            float reloadEnd = cycleStart + cycleSeconds * ReloadShare;
            if (shotAt >= cycleStart && now >= shotAt) { Pose(Shoot, (now - shotAt) / Mathf.Max(0.05f, ShotSeconds)); phase = 3; }
            else if (now < reloadEnd) { Pose(Reload, (now - cycleStart) / (reloadEnd - cycleStart)); phase = 1; }
            else { Pose(Aim, (now - reloadEnd) / (cycleSeconds * AimShare)); phase = 2; }
            if (Hollowtide.Bridge.TestRun.Muted && phase != logged) { logged = phase; Debug.Log("crossbow " + id + ": " + (phase == 1 ? "reload" : phase == 2 ? "aim" : "shot") + ", clip " + playing + (anim[Copy + playing] != null ? " found" : " MISSING") + " at " + now.ToString("F2")); }
            bool loaded = Loaded(now);
            if (bolt.gameObject.activeSelf != loaded) bolt.gameObject.SetActive(loaded);
            bool fire = loaded && OnFire;
            if (flame.gameObject.activeSelf != fire) flame.gameObject.SetActive(fire);
            if (fire) flame.localScale = Vector3.one * (0.09f + 0.025f * Mathf.Sin(now * 23f) + 0.015f * Mathf.Sin(now * 37f));
        }

        // After the body is posed this frame (after Animation, or after Sample): the push, eased toward the phase.
        public void Push(float dt)
        {
            if (armL == null || armR == null || body == null) return;
            Twist(dt);
            var level = Quaternion.AngleAxis(TwistYaw, Vector3.up) * body.right;
            float step = dt / Ease;
            wReload = Mathf.MoveTowards(wReload, phase == 1 ? 1f : 0f, step);
            wAim = Mathf.MoveTowards(wAim, phase == 2 || phase == 3 ? 1f : 0f, step);   // held through the shot, the kick on top
            float kickTarget = phase == 3 ? 1f : 0f;
            wShot = Mathf.MoveTowards(wShot, kickTarget, dt / (kickTarget > wShot ? 0.08f : 0.25f));
            if (wReload + wAim + wShot < 0.001f) { KeepOffGround(level); return; }   // the clip's own stand holds it tipped down too (15:30 run)
            lean = Mathf.MoveTowards(lean, AimChest * wAim + ReloadChest * wReload, ChestRate * dt);
            var right = Quaternion.AngleAxis(TwistYaw, Vector3.up) * body.right;
            Turn(armL, armR, chest, handR, crossbow, noseLocal, right, AimDir(), wReload, wAim, wShot, lean);
            KeepOffGround(right);
        }

        // 23 Nov, measured (d2d32848): the pose dips any holder's crossbow under its feet, the red archer's 13 cm, the blue's 9 (the
        // same share as their sizes, so the crossbow is sized with the body); the red was only never caught before.
        // (sinking scene: the small blue archer's crossbow 9 cm under the ground while it reloaded, the nose tipped 40 degrees
        // down from hands only 30 cm up): the hand is turned, 8 degrees at a time and at most eight times, the way that lifts the
        // crossbow's lowest drawn point, while that point is under the feet. Every frame, posed or standing. A tall body never needs it.
        Renderer[] crossbowParts;
        void KeepOffGround(Vector3 right)
        {
            if (handR == null || crossbow == null) return;
            crossbowParts ??= crossbow.GetComponentsInChildren<Renderer>(true);
            float floor = body.position.y + 0.02f;
            float low = Lowest();
            if (low >= floor) return;
            // The way that lifts the lowest point (the nose or the stock may be the low end): tried once, then kept.
            float step = -8f;
            handR.rotation = Quaternion.AngleAxis(step, right) * handR.rotation;
            float now = Lowest();
            if (now < low) { handR.rotation = Quaternion.AngleAxis(-2f * step, right) * handR.rotation; step = -step; now = Lowest(); }
            for (int k = 1; k < 8 && now < floor; k++) { handR.rotation = Quaternion.AngleAxis(step, right) * handR.rotation; now = Lowest(); }
            Lifted = Mathf.Max(Lifted, floor - now);
        }
        /// <summary>For the parade: how far under the feet a crossbow still was after the lift, worst so far (0 when always clear).</summary>
        public static float Lifted;
        float Lowest()
        {
            float low = float.MaxValue;
            foreach (var r in crossbowParts) if (r != null && r.enabled) low = Mathf.Min(low, r.bounds.min.y);
            return low;
        }

        // The torso toward the aim point while there is one, back to the hips when it lapses.
        void Twist(float dt)
        {
            float want = 0f;
            if (Time.time < aimUntil)
            {
                var to = aimPoint - body.position; to.y = 0f;
                var fwd = body.forward; fwd.y = 0f;
                if (to.sqrMagnitude > 0.01f && fwd.sqrMagnitude > 0.0001f)
                    want = Mathf.Clamp(Vector3.SignedAngle(fwd, to, Vector3.up), -AimLegs.TwistLimit, AimLegs.TwistLimit);
            }
            TwistYaw = Mathf.MoveTowards(TwistYaw, want, TwistRate * dt);
            if (Mathf.Abs(TwistYaw) < 0.01f) return;
            // half on the spine, half on the chest (the chest rides the spine's half, so it ends at the whole)
            var half = Quaternion.AngleAxis(TwistYaw * 0.5f, Vector3.up);
            if (spineBone != null) spineBone.rotation = half * spineBone.rotation;
            if (chest != null) chest.rotation = half * chest.rotation;
            else if (spineBone != null) spineBone.rotation = half * spineBone.rotation;
        }

        // The push itself, shared by the live body and world's bake so the two never drift apart.
        // want: the level line the crossbow should lie on. The chest and the hand go first, so the solve sees them.
        static void Turn(Transform armL, Transform armR, Transform chest, Transform handR, Transform crossbow, Vector3 noseLocal,
                         Vector3 right, Vector3 want, float wReload, float wAim, float wShot, float chestLean = float.NaN)
        {
            if (float.IsNaN(chestLean)) chestLean = AimChest * wAim + ReloadChest * wReload;   // a baked pose: the lean it holds there
            if (chest != null) chest.rotation = Quaternion.AngleAxis(chestLean, right) * chest.rotation;
            if (handR != null) handR.rotation = Quaternion.AngleAxis(ReloadNose * wReload, right) * handR.rotation;
            Quaternion aim;
            if (crossbow != null && want.sqrMagnitude > 1e-6f)
            {
                Quaternion.FromToRotation(crossbow.TransformDirection(noseLocal), want).ToAngleAxis(out float ang, out var axis);
                if (ang > 180f) ang -= 360f;
                aim = Quaternion.AngleAxis(Mathf.Clamp(ang, -AimMax, AimMax) * wAim, axis);
            }
            else aim = Quaternion.AngleAxis(-AimArms * wAim, right);   // raising an arm forward: negative about right in Unity's left hand
            var arms = Quaternion.AngleAxis(-Kick * wShot, right) * aim;
            armL.rotation = arms * armL.rotation;
            armR.rotation = arms * armR.rotation;
        }

        // The level line toward the aim point while there is one, else the way the body faces.
        Vector3 AimDir()
        {
            Vector3 d = Time.time < aimUntil && crossbow != null ? aimPoint - crossbow.position : body.forward;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) { d = body.forward; d.y = 0f; }
            return d.normalized;
        }

        // World's baked crowds (12 Nov): the same push on any model at a point of a pose, with no state of its own. Called
        // between SampleAnimation and BakeMesh through FeelHooks.BakePose. pose: "reload", "aim", "shoot" or "fire_draw";
        // anything else is left as the clip has it. t01: 0 to 1 through the pose.
        public static void PoseAt(Transform model, string pose, float t01)
        {
            if (model == null) return;
            float wReload = 0f, wAim = 0f, wShot = 0f;
            t01 = Mathf.Clamp01(t01);
            switch (pose)
            {
                case "reload": wReload = Mathf.Clamp01(t01 / 0.2f); break;
                case "aim": case "fire_draw": wAim = 1f; break;
                case "shoot": wAim = 1f; wShot = t01 < 0.25f ? t01 / 0.25f : 1f - (t01 - 0.25f) / 0.75f; break;
                default: return;
            }
            var (armL, armR, chest, handR, cb) = Bones(model);
            if (armL == null || armR == null) return;
            var nose = Vector3.forward;
            if (cb != null && !Shape(cb, out _, out nose, out _)) cb = null;
            var want = model.forward; want.y = 0f;
            Turn(armL, armR, chest, handR, cb, nose, model.right, want.normalized, wReload, wAim, wShot);
        }

        // One clip's upper body copy at full weight, at that share of its length.
        void Pose(string clip, float share)
        {
            // 18:46 range run: after a new run the hero's model (and its Animation) was destroyed under a shot still ticking.
            if (anim == null) return;
            var st = anim[Copy + clip];
            if (st == null) return;
            if (playing != clip)
            {
                LetGo();
                st.enabled = true; st.weight = 0f; st.speed = 0f; playing = clip;
            }
            st.time = Mathf.Clamp01(share) * st.length;
            Blend();
        }

        // The playing clip becomes the one fading out (the one fading before it goes at once).
        void LetGo()
        {
            Off(fading);
            fading = playing; playing = null;
            blendIn = 0f;   // from his own pose too, when nothing was playing
        }
        void Off(string clip)
        {
            if (clip != null && anim != null && anim[Copy + clip] != null) { anim[Copy + clip].enabled = false; anim[Copy + clip].weight = 0f; }
        }
        // One frame of the blend: the new clip in, the old one out, the old one switched off when done.
        void Blend()
        {
            if (anim == null) return;
            blendIn = Mathf.MoveTowards(blendIn, 1f, Time.deltaTime / SwapSeconds);
            if (playing != null && anim[Copy + playing] != null) anim[Copy + playing].weight = blendIn;
            if (fading != null && anim[Copy + fading] != null) anim[Copy + fading].weight = 1f - blendIn;
            if (blendIn >= 1f) { Off(fading); fading = null; }
        }

        // The upper body handed back to his own clips, blended out (called each frame while he has no crossbow work).
        public void Release()
        {
            if (playing != null) LetGo();
            Blend();
            phase = 0;
            if (bolt != null && bolt.gameObject.activeSelf) bolt.gameObject.SetActive(false);
        }

        // Stop for good (the archer died, the hero was rebuilt): no clip, no bolt, no flame, nothing left blending.
        public void Stop() { Release(); Off(fading); fading = null; blendIn = 1f; OnFire = false; cycleStart = -99f; shotAt = -99f; holdUntil = -99f; }

        static Transform Piece(Transform parent, Mesh mesh, Material mat, Vector3 at, Vector3 size)
        {
            var go = new GameObject("part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }
    }
}
