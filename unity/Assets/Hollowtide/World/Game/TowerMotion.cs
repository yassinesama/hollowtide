using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Each tower's one moving part on its roof (VFX brief 6), so a shot is seen even when the
    // projectile is not: two archers turning to the target, a flame nozzle that turns and smokes, a
    // frost crystal that charges then snaps back, a lightning ball that grows with sparks then goes
    // dark, a holy light that breathes and flares, a catapult arm pulled back over the reload and
    // snapped forward with a dip. Driven by FeelHooks.TowerFired (when, and toward what).
    public sealed class TowerMotion
    {
        sealed class Part
        {
            public Transform Root, Turn, Moving;
            public Material Glow;
            public string Kind;
            public string How;   // how this tower moves, its row's "tower" word in the look table: bow, arm, coil, frost, flame, holy
            public float Roof, LastShot = -9f, Reload = 1f, HomeY;
            public Vector3 Aim = Vector3.forward;
            // A golden oak tower brings its own moving parts (Art/Models/oak): the bow, the catapult's arm,
            // the flame tower's fire, ball and breath, the frost tower's crystal, motes and shard. Then nothing is added on top.
            public bool Oak;
            public Transform Bow, Arm, Fire, Crystal;
            public Quaternion ArmRot, CrystalRot;
            public Vector3 FireScale, CrystalScale;
            // The firing loop's parts (content 203f660): what is loaded, drawn and shot. Missing ones are skipped.
            public Transform Cord, Bolt, Stone, Winch, Ball, Shard, Coil, Light;
            // The bow as a real bow (DESIGN.md, "Moving parts obey their physics"): two cord halves tied at the
            // bow tips, a nock where they meet (the bolt rides it), limbs that bend a little. Optional.
            public Transform Nock, CordL, CordR, LimbL, LimbR;
            public Vector3 NockPos, CordLRest, CordRRest;
            public Quaternion CordLRot, CordRRot, LimbLRot, LimbRRot;
            public Vector3 CordLScale, CordRScale;
            public readonly Transform[] Sparks = new Transform[3];
            public Vector3 CordPos, CoilScale;
            public Quaternion WinchRot, CoilRot, BowAim;
            public float Interval = 1f;   // seconds between shots: content's, or the measured gap (Measured) when shorter or unknown
            public float Measured;
            public float Kick;            // the bow's kick, 1 on the shot, easing to 0
            public float ArmUp;           // the catapult arm's swing last frame, 0 level (cocked) to 1 at the top
            // Content e75ab32. The catapult's turntable (the arm and winch ride it), its heading in degrees about its own
            // up from rest. The flame tower's breath (a cone, 0.95 long along +z at rest) and the fire's rest turn. The
            // frost tower's motes. Where the tower aims now (FeelHooks.TowerTargetAt) and where its last shot went.
            public int Id;
            public Transform CatTurn, Breath, Motes;
            public float JetLogged = -1f;
            public Transform Jet;   // the flame's jet, made on the first shot: mouth to target for JetSeconds (design, 9 Nov)
            public Quaternion CatTurnRot, FireRot, MotesRot, ShardRot;
            public Vector3 BreathScale, BallScale;
            public float CatYaw;
            public bool HasTarget;
            public Vector3 TargetPos, ShotAt;
            // Towers starving (design, 10 Nov): the head droops while the tower is dry (FeelHooks.IsDry), eased
            // in and out. Put on after the frame's animation and taken off before the next, so aims never drift.
            public float Droop;
            public Quaternion DroopOn = Quaternion.identity;
            public float DroopSink;
            public Transform DroopHead;
        }
        const float DroopDegrees = 45f, DroopSinkMetres = 0.2f, DroopSeconds = 0.8f, EmptyMarkUp = 1.2f, EmptyMarkSize = 0.9f;   // 11 Nov: 28 degrees did not read at 12 m

        // The part that hangs: an oak tower's bow, catapult turntable, fire or crystal; else the made head.
        static Transform HeadOf(Part p) => p.Oak ? (p.Bow != null ? p.Bow : p.CatTurn != null ? p.CatTurn : p.Fire != null ? p.Fire : p.Crystal) : p.Turn;

        static void DroopOff(Part p)
        {
            if (p.DroopHead == null) return;
            p.DroopHead.localRotation = p.DroopHead.localRotation * Quaternion.Inverse(p.DroopOn);
            p.DroopHead.position -= Vector3.down * p.DroopSink;
            p.DroopOn = Quaternion.identity; p.DroopSink = 0f;
        }

        static void DroopOnNow(Part p, float dt)
        {
            p.Droop = Mathf.MoveTowards(p.Droop, FeelHooks.IsDry(p.Id) ? 1f : 0f, dt / DroopSeconds);
            p.DroopHead = HeadOf(p);
            if (p.DroopHead == null || p.Droop <= 0f) return;
            float k = p.Droop * p.Droop * (3f - 2f * p.Droop);
            p.DroopOn = Quaternion.Euler(DroopDegrees * k, 0f, 0f);
            p.DroopSink = DroopSinkMetres * k;
            p.DroopHead.localRotation = p.DroopHead.localRotation * p.DroopOn;
            p.DroopHead.position += Vector3.down * p.DroopSink;
        }

        // The loop between two shots, as parts of the time between them (Interval): recover from the shot,
        // then load (the next bolt, stone, ball or shard appears), then draw (the cord back, the fire
        // growing, the crystal brightening) until the next shot releases it. Held drawn for one more
        // interval in case the next shot is late, then eased back to rest, loaded, while nothing comes.
        const float LoadAt = 0.35f, DrawEnd = 1f, HoldEnd = 2f;
        const float KickDegrees = 10f, KickSeconds = 0.2f, CordBack = 0.22f, LimbBend = 4.75f;   // content 7b7f5b2: at 0.22 back the limbs bend 4.75 degrees and the cord keeps its length

        // Where each tower's last shot left its muzzle, by the tower's position: the projectile drawn from
        // that tower starts there and blends into the sim's path (ProjectileRenderer.MuzzleAt).
        static readonly Dictionary<Vector2Int, Vector3> muzzles = new Dictionary<Vector2Int, Vector3>();
        static Vector2Int Key(float x, float y) => new Vector2Int(Mathf.RoundToInt(x * 2f), Mathf.RoundToInt(y * 2f));
        public static bool MuzzleAt(float x, float y, out Vector3 muzzle) => muzzles.TryGetValue(Key(x, y), out muzzle);
        readonly Dictionary<int, Part> parts = new Dictionary<int, Part>();
        readonly List<int> gone = new List<int>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly GroundMarks marks;
        Transform container;

        // The content's seconds between shots for a tower kind holding this ammo item (0 when unknown),
        // filled by WorldGame. The loop runs on it from the first shot; a measured gap only when it is
        // missing, or when the shots come faster than it (the hero's aura makes nearby towers 50 percent faster).
        public System.Func<string, int, float> SecondsPerShot;

        readonly Transform parent;
        public TowerMotion(GroundMarks marks, Transform parent)
        {
            this.marks = marks;
            this.parent = parent;
            FeelHooks.TowerFired += (id, shot, left, target, at) =>
            {
                if (!parts.TryGetValue(id, out var p) || p.Root == null) return;
                float gap = WorldKit.GameTime - p.LastShot;
                if (gap > 0.2f && gap < 6f) p.Measured = p.Measured > 0f ? Mathf.Lerp(p.Measured, gap, 0.5f) : gap;
                p.LastShot = WorldKit.GameTime;
                p.Kick = 1f;
                // A cone shot (the flame) names no single enemy, so the event's point is the tower itself: then the
                // shot goes where the tower aims (FeelHooks.TowerTargetAt), else the jet and cone point into the tower.
                var flatAt = at - p.Root.position; flatAt.y = 0f;
                p.ShotAt = flatAt.sqrMagnitude < 2.25f && p.HasTarget ? p.TargetPos : at;
                var d = p.ShotAt - p.Root.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) p.Aim = d.normalized;
                if (!p.Oak) return;
                // The shot leaves now: from the loaded part, before the loop hides it this frame.
                var muzzle = Muzzle(p);
                muzzles[Key(p.Root.position.x, p.Root.position.z)] = muzzle;
                var dir = at - muzzle;
                FeelHooks.Shot(p.Kind, muzzle, dir.sqrMagnitude > 0.0001f ? dir.normalized : p.Aim);
            };
        }

        public void Show(RenderSnapshot s, BuildingRenderer buildings, IReadOnlyList<string> kindNames)
        {
            seen.Clear();
            float t = WorldKit.GameTime, dt = WorldKit.GameDt;   // frozen while paused
            bool night = s.Phase != 0;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                string kind = WorldKit.KindName(kindNames, s.BuildingKind[i]);
                if (kind == null || !IsTower(kind) || s.BuildingWrecked[i] || s.BuildingRising[i]) continue;   // a frame has no roof to measure yet
                int id = s.BuildingId[i];
                var root = buildings.Find(id);
                if (root == null) continue;
                seen.Add(id);
                if (!parts.TryGetValue(id, out var p) || p.Root != root || p.Kind != kind)
                {
                    if (p != null && p.Turn != null) Object.Destroy(p.Turn.gameObject);
                    if (p != null && p.Jet != null) Object.Destroy(p.Jet.gameObject);
                    p = Make(root, kind); parts[id] = p;
                }
                bool shown = root.gameObject.activeInHierarchy;
                if (p.Turn.gameObject.activeSelf != shown) p.Turn.gameObject.SetActive(shown);
                if (shown)
                {
                    // Game speed shortens the real time between shots: content's seconds are game seconds.
                    float content = SecondsPerShot != null ? SecondsPerShot(kind, s.BuildingHopperItem[i]) : 0f;
                    if (content > 0f && s.Speed > 0) content /= s.Speed;
                    p.Interval = content <= 0f ? (p.Measured > 0f ? p.Measured : p.Interval) : p.Measured > 0f && p.Measured < content * 0.8f ? p.Measured : content;
                    p.Id = id;
                    p.HasTarget = FeelHooks.TowerTargetAt(id, out p.TargetPos);
                    DroopOff(p);
                    Animate(p, t, dt, night, s.BuildingFed[i] > 0f || s.BuildingHopper[i] > 0);
                    DroopOnNow(p, dt);
                    // The empty sign over a dry tower, in time with the droop (design, 11 Nov), bobbing a little.
                    if (p.Droop > 0.05f && buildings.Roof(id, out var mid, out float top, out _))
                        marks.Now(GroundMarks.Kind.Empty, new Vector3(mid.x, top + EmptyMarkUp + 0.1f * Mathf.Sin(t * 3f + id), mid.z), EmptyMarkSize, p.Droop);
                }
            }
            gone.Clear();
            foreach (var id in parts.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { var p = parts[id]; if (p.Turn != null) Object.Destroy(p.Turn.gameObject); if (p.Jet != null) Object.Destroy(p.Jet.gameObject); parts.Remove(id); }
        }

        // The towers whose every moving part is feel's (Feel, 8 Nov): neither this nor OakMotion turns them.
        // Both read the building's row of the look table: "crew" (feel works it) and "tower" (how a kit tower moves).
        public static bool FeelMoves(string k) => LookTable.BuildingIs(k, "crew");
        public static bool IsTower(string k) => LookTable.BuildingIs(k, "tower");

        // The roof of a tower that has been shown, 0 for anything else.
        public float RoofOf(int id) => parts.TryGetValue(id, out var p) ? p.Roof : 0f;

        Part Make(Transform root, string kind)
        {
            // The roof: the top of the model's drawn bounds.
            float top = 0f;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y - root.position.y);
            var p = new Part { Root = root, Kind = kind, How = LookTable.BuildingWord(kind, "tower"), Roof = top };
            // The parts live in their own container at plain scale (not under the tower, whose
            // hierarchy may be scaled), placed on the tower's roof and shown while the tower is.
            if (container == null)
            {
                container = new GameObject("tower motions").transform;
                container.SetParent(parent, false);
                var ls = parent != null ? parent.lossyScale : Vector3.one;
                container.localScale = new Vector3(1f / Mathf.Max(0.001f, ls.x), 1f / Mathf.Max(0.001f, ls.y), 1f / Mathf.Max(0.001f, ls.z));
            }
            var turn = new GameObject("motion").transform;
            turn.SetParent(container, false);
            turn.position = root.position + Vector3.up * (p.How == "arm" ? top * 0.55f : top - 0.05f);
            p.Turn = turn;
            p.HomeY = turn.position.y;
            var at = turn.position;
            if (FindOak(p, root, kind)) return p;
            switch (p.How)
            {
                case "bow":
                {
                    var skin = WorldKit.Toon(new Color(0.85f, 0.75f, 0.6f), null, 2f);
                    var bow = WorldKit.Toon(new Color(0.45f, 0.28f, 0.12f), null, 1f);
                    for (int a = -1; a <= 1; a += 2)
                    {
                        var body = WorldKit.Box(turn, at + turn.right * 0.3f * a + Vector3.up * 0.3f, turn.rotation, new Vector3(0.14f, 0.15f, 0.14f), skin, PrimitiveType.Capsule).transform;
                        WorldKit.Box(turn, body.position + turn.forward * 0.2f + Vector3.up * 0.05f, turn.rotation, new Vector3(0.05f, 0.45f, 0.05f), bow);
                    }
                    break;
                }
                case "flame":
                {
                    var iron = WorldKit.Toon(new Color(0.3f, 0.28f, 0.27f), null, 2f);
                    WorldKit.Box(turn, at + turn.forward * 0.35f + Vector3.up * 0.15f, turn.rotation * Quaternion.Euler(90, 0, 0), new Vector3(0.22f, 0.35f, 0.22f), iron, PrimitiveType.Cylinder);
                    p.Glow = WorldKit.Toon(new Color(1f, 0.4f, 0.1f), null, 0f, new Color(0.6f, 0.2f, 0.02f));
                    WorldKit.Box(turn, at + turn.forward * 0.72f + Vector3.up * 0.15f, turn.rotation * Quaternion.Euler(90, 0, 0), new Vector3(0.18f, 0.03f, 0.18f), p.Glow, PrimitiveType.Cylinder);
                    break;
                }
                case "frost":
                {
                    p.Glow = WorldKit.Toon(new Color(0.7f, 0.92f, 1f), null, 1f, new Color(0.2f, 0.5f, 0.7f));
                    p.Moving = WorldKit.Box(turn, at + Vector3.up * 0.5f, Quaternion.Euler(45, 0, 45), Vector3.one * 0.4f, p.Glow).transform;
                    p.Reload = 1f;
                    break;
                }
                case "coil":
                {
                    var copper = WorldKit.Toon(new Color(0.75f, 0.45f, 0.2f), null, 2f);
                    WorldKit.Box(turn, at + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0.12f, 0.3f, 0.12f), copper, PrimitiveType.Cylinder);
                    p.Glow = WorldKit.Toon(new Color(1f, 0.95f, 0.6f), null, 0f, new Color(0.8f, 0.75f, 0.4f));
                    p.Moving = WorldKit.Box(turn, at + Vector3.up * 0.72f, Quaternion.identity, Vector3.one * 0.3f, p.Glow, PrimitiveType.Sphere).transform;
                    p.Reload = 1f;
                    break;
                }
                case "holy":
                {
                    p.Glow = WorldKit.Toon(new Color(1f, 0.92f, 0.6f), null, 0f, new Color(0.7f, 0.6f, 0.3f));
                    p.Moving = WorldKit.Box(turn, at + Vector3.up * 0.35f, Quaternion.identity, Vector3.one * 0.35f, p.Glow, PrimitiveType.Sphere).transform;
                    break;
                }
                case "arm":
                {
                    var wood = WorldKit.Toon(new Color(0.5f, 0.34f, 0.2f), null, 2f);
                    // The arm pivots at the turn point: a bar along the aim with a cup at its end.
                    var pivot = new GameObject("arm").transform;
                    pivot.SetParent(turn, false);
                    pivot.position = at;
                    WorldKit.Box(pivot, at + turn.forward * 0.7f, turn.rotation, new Vector3(0.14f, 0.14f, 1.4f), wood);
                    WorldKit.Box(pivot, at + turn.forward * 1.35f + Vector3.up * 0.08f, turn.rotation, new Vector3(0.35f, 0.12f, 0.35f), wood);
                    p.Moving = pivot;
                    p.Reload = 2f;
                    break;
                }
            }
            return p;
        }

        static bool FindOak(Part p, Transform root, string kind)
        {
            p.Bow = Oak.Find(root, kind + "_bow");
            p.Arm = Oak.Find(root, kind + "_arm");
            p.Fire = Oak.Find(root, kind + "_fire");
            p.CatTurn = Oak.Find(root, kind + "_turn");
            if (p.CatTurn != null) p.CatTurnRot = p.CatTurn.localRotation;
            p.Breath = Oak.Find(root, kind + "_breath");
            if (p.Breath != null) { p.BreathScale = p.Breath.localScale; Show(p.Breath, false); }
            p.Motes = Oak.Find(root, kind + "_motes");
            if (p.Motes != null) p.MotesRot = p.Motes.localRotation;
            p.Crystal = Oak.Find(root, kind + "_crystal");
            p.Cord = Oak.Find(root, kind + "_cord");
            p.Nock = Oak.Find(root, kind + "_nock");
            p.CordL = Oak.Find(root, kind + "_cord_l");
            p.CordR = Oak.Find(root, kind + "_cord_r");
            p.LimbL = Oak.Find(root, kind + "_limb_l");
            p.LimbR = Oak.Find(root, kind + "_limb_r");
            if (p.Nock != null)
            {
                p.NockPos = p.Nock.localPosition;
                // Each cord half's rest line: from its tie at the bow tip to the nock, in its parent's space.
                if (p.CordL != null) { p.CordLRot = p.CordL.localRotation; p.CordLScale = p.CordL.localScale; p.CordLRest = ToNock(p.CordL, p.Nock); }
                if (p.CordR != null) { p.CordRRot = p.CordR.localRotation; p.CordRScale = p.CordR.localScale; p.CordRRest = ToNock(p.CordR, p.Nock); }
            }
            if (p.LimbL != null) p.LimbLRot = p.LimbL.localRotation;
            if (p.LimbR != null) p.LimbRRot = p.LimbR.localRotation;
            p.Bolt = Oak.Find(root, kind + "_bolt");
            // The fixed arrow bundle (content's arrow_tower_quiver, once split out): hidden, feel's ammo rack stands there instead (11 Nov).
            var quiver = Oak.Find(root, kind + "_quiver"); if (quiver != null) quiver.gameObject.SetActive(false);
            if (CameraRig.NoInput && kind.StartsWith("arrow")) Debug.Log($"tower parts: {kind} under {root.name}, quiver {(quiver != null ? "found and hidden" : "not found")}, bow {(p.Bow != null ? "found" : "not found")}");   // picture runs (11 Nov: the crate still showed)
            p.Stone = Deepest(root, kind + "_stone");   // not the stone model's own top object, which has the same name
            p.Winch = Oak.Find(root, kind + "_winch");
            p.Ball = Oak.Find(root, kind + "_ball");
            p.Shard = Oak.Find(root, kind + "_shard");
            p.Coil = Oak.Find(root, kind + "_coil");
            p.Light = Oak.Find(root, kind + "_light");
            for (int k = 0; k < p.Sparks.Length; k++) p.Sparks[k] = Oak.Find(root, kind + "_spark_" + (k + 1));
            p.Oak = p.Bow != null || p.Arm != null || p.Fire != null || p.Crystal != null || p.Coil != null || p.Light != null;
            if (p.Arm != null) p.ArmRot = p.Arm.localRotation;
            if (p.Fire != null) { p.FireScale = p.Fire.localScale; p.FireRot = p.Fire.localRotation; }
            if (p.Ball != null) p.BallScale = p.Ball.localScale;
            if (p.Shard != null) p.ShardRot = p.Shard.localRotation;
            if (p.Crystal != null) { p.CrystalRot = p.Crystal.localRotation; p.CrystalScale = p.Crystal.localScale; }
            if (p.Bow != null) p.BowAim = p.Bow.rotation;
            if (p.Cord != null) p.CordPos = p.Cord.localPosition;
            if (p.Winch != null) p.WinchRot = p.Winch.localRotation;
            if (p.Coil != null) { p.CoilRot = p.Coil.localRotation; p.CoilScale = p.Coil.localScale; }
            // Until two shots have been seen: the content rate (1 a second, the catapult and holy light 0.5).
            p.Interval = LookTable.F(LookTable.Building(p.Kind), "interval", 1f);
            p.Reload = p.Interval;
            return p.Oak;
        }

        // The point a shot leaves from, in the world: the bolt's middle, the stone at the top of the throw,
        // the fireball, the shard, the coil, the light. The tower's roof when the part is missing.
        static Vector3 Muzzle(Part p)
        {
            switch (p.How)
            {
                case "bow":
                    if (p.Bolt != null) return WorldKit.Bounds(p.Bolt).center;
                    if (p.Bow != null) return p.Bow.position;
                    break;
                case "arm":
                    if (p.Stone != null && p.Arm != null)
                    {
                        // Where the spoon is at the top of the swing: the rest of the way from where the arm is now.
                        var from = WorldKit.Bounds(p.Stone).center - p.Arm.position;
                        return p.Arm.position + Quaternion.AngleAxis(ThrowTop * (1f - p.ArmUp), p.Arm.right) * from;
                    }
                    break;
                case "flame": if (p.Ball != null) return p.Ball.position; break;
                case "frost": if (p.Shard != null) return p.Shard.position; break;
                case "coil": if (p.Coil != null) return p.Coil.position; break;
                case "holy": if (p.Light != null) return p.Light.position; break;
            }
            return p.Root.position + Vector3.up * p.Roof;
        }

        // The catapult's turntable: a quarter turn in 0.6 s. The fire's lean on the shot, degrees. The breath: out
        // this long after the shot; the model's cone length at rest (content e75ab32).
        const float JetSeconds = 0.45f, JetWide = 1.1f, ConeReach = 2f, JetStream = 2.5f;
        const int JetPuffs = 26;
        const float TurnPerSecond = 150f, FireLean = 25f, BreathSeconds = 0.45f, BreathLength = 0.95f, BreathWide = 1.2f, BreathDip = 0.35f;
        const float CatWind = 0.7f;   // the catapult winds its arm down over this share of the reload (9 Nov: 5 s shots, no 3 s freeze)
        const float ThrowTop = 100f, ThrowSeconds = 0.15f, WinchTurns = 1.5f;   // the winch turns 1.5 times for the whole wind down

        // The deepest object of that name under root. The stone catapult's file is catapult_stone, so its own top
        // object carries the ammo's name; the ammo sits below it (8 Nov, the stone catapult hidden while unloaded).
        static Transform Deepest(Transform root, string name)
        {
            Transform best = null; int bestDepth = -1;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != name) continue;
                int depth = 0;
                for (var up = t; up != null && up != root; up = up.parent) depth++;
                if (depth > bestDepth) { best = t; bestDepth = depth; }
            }
            // Only the model's top object: that is not the ammo (a stone model without its own ammo node).
            return best != null && best.GetComponent<Renderer>() == null && best.childCount > 1 ? null : best;
        }

        // From a cord half's tie (its pivot) to the nock, in the cord's parent's space.
        static Vector3 ToNock(Transform cord, Transform nock)
        {
            var at = cord.parent != null ? cord.parent.InverseTransformPoint(nock.position) : nock.position;
            return at - cord.localPosition;
        }

        // A cord half stays tied at its pivot and points at the nock wherever the nock is: turned from its rest
        // line onto the new one, and stretched along its own length by as much as the line grew.
        static void AimCord(Transform cord, Transform nock, Vector3 rest, Quaternion restRot, Vector3 restScale)
        {
            if (cord == null || rest.sqrMagnitude < 1e-6f) return;
            var now = ToNock(cord, nock);
            cord.localRotation = Quaternion.FromToRotation(rest, now) * restRot;
            var along = Quaternion.Inverse(restRot) * rest.normalized;   // the cord's length, in its own axes
            float grow = now.magnitude / rest.magnitude;
            var sc = restScale;
            float ax = Mathf.Abs(along.x), ay = Mathf.Abs(along.y), az = Mathf.Abs(along.z);
            if (ax >= ay && ax >= az) sc.x *= grow; else if (ay >= az) sc.y *= grow; else sc.z *= grow;
            cord.localScale = sc;
        }

        static void Show(Transform t, bool on) { if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        // The oak towers' firing loop (DESIGN.md, "Every tower plays a full firing loop"), timed from the
        // last shot and the measured time between shots: load, draw, shoot (on the sim's shot), recover.
        void AnimateOak(Part p, float t, float dt, bool fed)
        {
            float since = t - p.LastShot, I = Mathf.Max(0.3f, p.Interval);
            float u = since / I;
            bool loaded = fed && u >= LoadAt;
            // Draw: 0 at rest, up to 1 by the next shot, held, then eased back when no shot comes.
            float draw = !loaded ? 0f : u < DrawEnd ? Smooth((u - LoadAt) / (DrawEnd - LoadAt)) : u < HoldEnd ? 1f : 1f - Smooth((u - HoldEnd) * I / 0.4f);
            p.Kick = Mathf.MoveTowards(p.Kick, 0f, dt / KickSeconds);

            OakBow(p, dt, loaded, draw);

            OakCatapult(p, dt, since, I, loaded);

            OakFlame(p, t, dt, fed, since, draw);

            OakFrost(p, t, dt, loaded, draw);

            OakCoil(p, t, dt, loaded, draw);

            OakLight(p, t, since, loaded, draw);
        }

        // The bow: turned to its aim and kicked up on the shot, the cord drawn back as a V with the limbs bending, the bolt shown while loaded.
        void OakBow(Part p, float dt, bool loaded, float draw)
        {
            if (p.Bow != null)
            {
                p.BowAim = Quaternion.Slerp(p.BowAim, Quaternion.LookRotation(p.Aim), 1f - Mathf.Exp(-12f * dt));
                p.Bow.rotation = p.BowAim * Quaternion.Euler(-KickDegrees * p.Kick * p.Kick, 0f, 0f);   // pitch up on the shot, settling
            }
            if (p.Nock != null)
            {
                // The nock goes back along the bow's axis and the two halves follow it as a V; on the shot the
                // draw drops to 0 in a frame, so the nock snaps forward and the cord is straight again.
                p.Nock.localPosition = p.NockPos + Vector3.back * (CordBack * draw);
                AimCord(p.CordL, p.Nock, p.CordLRest, p.CordLRot, p.CordLScale);
                AimCord(p.CordR, p.Nock, p.CordRRest, p.CordRRot, p.CordRScale);
                // The limbs bend back a little at their roots, about the bow's up axis.
                if (p.LimbL != null) p.LimbL.localRotation = p.LimbLRot * Quaternion.AngleAxis(-LimbBend * draw, Vector3.up);
                if (p.LimbR != null) p.LimbR.localRotation = p.LimbRRot * Quaternion.AngleAxis(LimbBend * draw, Vector3.up);
            }
            // The old one piece cord cannot bend: it stays where it is tied (sliding it would pull it off the bow).
            Show(p.Bolt, loaded);
        }

        // The catapult: turned toward its target, the arm thrown to the top of its swing on the shot and wound back down with the winch, the stone in the spoon.
        void OakCatapult(Part p, float dt, float since, float I, bool loaded)
        {
            if (p.CatTurn != null)
            {
                // Turned toward the target the whole time there is one, at a steady pace, so it already faces it when
                // the shot comes (the sim's rock flies from the shot's tick). No target: the last heading is kept.
                var look = p.HasTarget ? p.TargetPos : p.ShotAt;
                if (p.HasTarget || p.LastShot > 0f)
                {
                    var frame = (p.CatTurn.parent != null ? p.CatTurn.parent.rotation : Quaternion.identity) * p.CatTurnRot;
                    var local = Quaternion.Inverse(frame) * (look - p.CatTurn.position);
                    if (local.x * local.x + local.z * local.z > 0.01f)
                        p.CatYaw = Mathf.MoveTowardsAngle(p.CatYaw, Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, TurnPerSecond * dt);
                }
                p.CatTurn.localRotation = p.CatTurnRot * Quaternion.AngleAxis(p.CatYaw, Vector3.up);
            }
            float catDown = Mathf.Max(0.1f, Mathf.Min(CatWind * I, I - ThrowSeconds - 0.2f));
            if (p.Arm != null)
            {
                // The throw is timed to end at the top of its swing on the next shot (the stone leaves the spoon
                // there, at the sim's shot): it starts ThrowSeconds before the shot is due. After the shot the
                // arm is wound back down to level (cocked) with the winch. A shot that does not come in time:
                // the arm eases back down, the stone still in the spoon.
                float down = catDown;   // slow and steady with the winch, the stone loaded once it is down
                float rise = I - ThrowSeconds;
                float up;
                if (since < down) up = 1f - Smooth(since / down);
                else if (!loaded || since < rise) up = 0f;
                else if (since < I) up = Smooth((since - rise) / ThrowSeconds);
                else up = 1f - Smooth((since - I) / 0.3f);
                // The first shot, or one early: the arm was not up yet, so it throws now, fast.
                if (since < ThrowSeconds && p.ArmUp < 0.9f) up = Mathf.Max(up, p.ArmUp + (1f - p.ArmUp) * since / ThrowSeconds);
                float was = p.ArmUp;
                p.ArmUp = up;
                p.Arm.localRotation = p.ArmRot * Quaternion.AngleAxis(ThrowTop * up, Vector3.right);
                // The winch turns only about its axle, and only while it winds the arm down: as far as the rope paid in.
                if (p.Winch != null && up < was && since < down) p.Winch.localRotation *= Quaternion.AngleAxis(-(was - up) * WinchTurns * 360f, Vector3.right);
            }
            Show(p.Stone, loaded && (p.Arm == null || since >= catDown || since >= I));
        }

        // The flame tower: its fire leaning on the shot, the ball that swells as it charges, the cone at the mouth and the jet of puffs to the target.
        void OakFlame(Part p, float t, float dt, bool fed, float since, float draw)
        {
            if (p.Fire != null)
            {
                float flare = since < 0.4f ? 1f - since / 0.4f : 0f;
                float size = (fed ? 0.85f : 0.45f) + 0.1f * Mathf.Sin(t * 9f) + 0.05f * Mathf.Sin(t * 23f) + 0.5f * flare + 0.2f * draw;
                p.Fire.localScale = p.FireScale * size;
                // Leaned toward where the shot went, for the moment of the shot, then upright.
                var toward = p.Fire.parent != null ? p.Fire.parent.InverseTransformDirection(p.ShotAt - p.Fire.position) : p.ShotAt - p.Fire.position;
                toward.y = 0f;
                var axis = Vector3.Cross(Vector3.up, toward);
                p.Fire.localRotation = axis.sqrMagnitude > 1e-4f ? Quaternion.AngleAxis(FireLean * flare, axis.normalized) * p.FireRot : p.FireRot;
                if (fed && since > 0.6f && Random.value < dt * 1.2f) marks.Spawn(GroundMarks.Kind.Smoke, p.Fire.position + Vector3.up * 0.3f, 0.3f, 0.9f, 1.4f, 1.4f, 0.8f, default, 0.9f);
            }
            // The ball between the prongs swells as it charges and shrinks back on the shot; it is never thrown.
            if (p.Ball != null) p.Ball.localScale = p.BallScale * (fed ? 0.55f + 0.45f * draw : 0.4f);
            if (p.Breath != null)
            {
                // The shot itself: the cone from the ball to the target, the sim's 60 degrees kept by stretching it the
                // same on every axis, out for BreathSeconds after the shot.
                bool out_ = p.LastShot > 0f && since < BreathSeconds;
                Show(p.Breath, out_);
                if (out_)
                {
                    // Aimed mostly flat (no steeper than BreathDip down), so the cone leaves the ball outward and does not
                    // pour down through the tower; stretched to its full length along z, widened at most BreathWide times
                    // (stretched evenly, a 5 m reach made a 5 m wide cone over the whole tower: run of 8 Nov 21:32).
                    var dir = p.ShotAt - p.Breath.position;
                    float flat = new Vector2(dir.x, dir.z).magnitude;
                    if (flat > 0.01f) dir.y = Mathf.Max(dir.y, -BreathDip * flat);
                    // A short flare at the mouth (at most ConeReach m); the narrow jet below carries the flame on to the aim
                    // point (9 Nov: stretched to the full 4.5 m, the cone became a fat wedge past the husks).
                    float reach = Mathf.Min(dir.magnitude, ConeReach) * Mathf.Clamp01(since / 0.08f);
                    if (dir.sqrMagnitude > 0.01f) p.Breath.rotation = Quaternion.LookRotation(dir);
                    float fade = 1f - 0.3f * Smooth((since - 0.2f) / (BreathSeconds - 0.2f));
                    float along = Mathf.Max(0.05f, reach / BreathLength), wide = Mathf.Min(along, BreathWide);
                    p.Breath.localScale = Vector3.Scale(p.BreathScale, new Vector3(wide, wide, along)) * fade;
                }
                // The jet (design, 9 Nov: the cone alone read as puffs on the husks, nothing from the mouth), out for JetSeconds.
                bool jetOut = p.LastShot > 0f && since < JetSeconds;
                // Where this tower's own flame shot is going, while it flies: the jet and cone follow it, so they point
                // where the hits land (9 Nov: aimed at the nearest husk, the hits went to the front group).
                if (jetOut) foreach (var ls in FeelHooks.Shots) if (ls.SourceId == p.Id && FeelHooks.ConeShot(ls.Kind)) { p.ShotAt = ls.Target + Vector3.up; break; }
                // The flame itself (design, 11 Nov: the old thin jet read as a brown pole): a wide cone of flame puffs
                // streaming from the mouth to the aim point, yellow hot near the mouth, orange and wider toward the target,
                // fading over JetSeconds. Unlit marks, so it burns as bright at night as by day.
                if (jetOut)
                {
                    var jFrom = p.Breath.position; var jDir = p.ShotAt - jFrom; float jLen = jDir.magnitude;
                    if (jLen > 0.05f)
                    {
                        float life = 1f - Smooth(since / JetSeconds);
                        var along = jDir / jLen;
                        var side = Vector3.Cross(along, Vector3.up); if (side.sqrMagnitude < 0.01f) side = Vector3.right; side.Normalize();
                        var lift = Vector3.Cross(side, along);
                        for (int k = 0; k < JetPuffs; k++)
                        {
                            float along01 = Mathf.Repeat(k / (float)JetPuffs + since * JetStream, 1f);
                            // One cone (design, 11 Nov): round puffs leave the mouth small and swell as they travel to the target,
                            // centred on the line (a mark stands on its foot, so it is lowered by half its size).
                            float a = k * 2.399f, spread = JetWide * along01 * 0.8f;
                            var at = jFrom + jDir * along01 + (side * Mathf.Cos(a) + lift * Mathf.Sin(a)) * spread;
                            float size = (0.25f + 1.35f * along01) * (0.9f + 0.2f * Mathf.Sin(t * 23f + k));
                            marks.Now(along01 < 0.3f ? GroundMarks.Kind.Fireball : GroundMarks.Kind.FireTail, at - Vector3.up * (size * 0.5f), size, life * (1f - 0.35f * along01));
                        }
                        // One line per shot in picture runs, so a picture with no visible flame can be read (10 Nov).
                        if (CameraRig.NoInput && p.JetLogged != p.LastShot) { p.JetLogged = p.LastShot; Debug.Log($"flame jet: from {jFrom} to {p.ShotAt}, {jLen:F1} m long, {JetPuffs} puffs, cone {JetWide * 1.25f:F1} m wide at the target"); }
                    }
                }
            }
        }

        // The frost tower's crystal and motes turning with the charge, and the shard inside pointed at its target.
        void OakFrost(Part p, float t, float dt, bool loaded, float draw)
        {
            if (p.Crystal != null)
            {
                p.Crystal.localRotation = p.CrystalRot * Quaternion.Euler(0f, t * (40f + 140f * draw), 0f);
                p.Crystal.localScale = p.CrystalScale * (0.85f + 0.3f * draw * draw);
                if (Random.value < dt * (0.8f + 2f * draw)) marks.Spawn(GroundMarks.Kind.Mist, p.Crystal.position, 0.4f, 0.9f, 1.2f, 1.2f, 0.7f, default, -0.2f);
            }
            if (p.Motes != null) p.Motes.localRotation = p.MotesRot * Quaternion.Euler(0f, -t * (70f + 120f * draw), 0f);
            Show(p.Shard, loaded);
            if (p.Shard != null && loaded && p.HasTarget)
            {
                // Inside the ball, pointed at what it will hit, so the shot leaves the way it points.
                var dir = p.TargetPos - p.Shard.position;
                if (dir.sqrMagnitude > 0.01f) p.Shard.rotation = Quaternion.LookRotation(dir);
            }
        }

        // The lightning tower's coil: it spins faster as the charge builds, and its sparks light in turn.
        void OakCoil(Part p, float t, float dt, bool loaded, float draw)
        {
            if (p.Coil != null)
            {
                p.Coil.localRotation = p.CoilRot * Quaternion.Euler(0f, t * (30f + 400f * draw), 0f);
                p.Coil.localScale = p.CoilScale * (1f + 0.08f * draw * Mathf.Abs(Mathf.Sin(t * 20f)));
            }
            for (int k = 0; k < p.Sparks.Length; k++)
            {
                var sp = p.Sparks[k];
                if (sp == null) continue;
                bool on = loaded && draw > (k + 1) / 4f && Random.value > 0.25f;   // in turn as the charge builds, flickering
                Show(sp, on);
                if (on) sp.localRotation = Quaternion.Euler(0f, k * 120f + Random.Range(-25f, 25f), 0f);
            }
            // 26 Nov (FTT-239, his "big scary coil"): the row's word "arcs" gives the top ball a glow that grows with the charge and
            // arcs that jump between the copper rings while it is charged. The rings are a narrowing cone under the crown: wider
            // lower down, so an arc is two points on two rings, drawn as a short jagged chain of sparks that last a blink.
            if (p.Coil == null || !LookTable.BuildingIs(p.Kind, "arcs")) return;
            float charge = loaded ? 0.3f + 0.7f * draw : 0.15f;
            var ball = p.Coil.position;
            float halo = 1.1f + 0.9f * charge * (0.9f + 0.1f * Mathf.Sin(t * 13f));
            marks.Now(GroundMarks.Kind.Spark, ball - Vector3.up * (halo * 0.5f), halo, 0.45f + 0.4f * charge);
            if (!loaded || Random.value > dt * (3f + 22f * draw)) return;
            Vector3 OnRings(float down, float turn) { float r = Mathf.Min(0.9f, 0.2f + 0.2f * down); return ball - Vector3.up * down + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * r; }
            var from = OnRings(Random.Range(0.5f, 2.0f), Random.Range(0f, 6.28f));
            var to = OnRings(Random.Range(0.5f, 2.0f), Random.Range(0f, 6.28f));
            for (int i = 0; i <= 5; i++)
            {
                var at = Vector3.Lerp(from, to, i / 5f) + (i == 0 || i == 5 ? Vector3.zero : Random.insideUnitSphere * 0.12f);
                marks.Spawn(GroundMarks.Kind.Spark, at - Vector3.up * 0.07f, 0.16f, 0.06f, 0.09f, 0f, 0.05f);
            }
        }

        // The holy tower's light: it gathers through the draw, flares on the shot, then fades.
        void OakLight(Part p, float t, float since, bool loaded, float draw)
        {
            if (p.Light != null)
            {
                // Gathers through the draw, flares on the shot, then fades to nothing.
                float flare = since < 0.4f ? 1.5f * (1f - since / 0.4f) : 0f;
                float glow = Mathf.Max(flare, loaded ? draw * (0.9f + 0.1f * Mathf.Sin(t * 6f)) : 0f);
                p.Light.localScale = Vector3.one * glow;
                if (s_night && glow > 0.05f) marks.Now(GroundMarks.Kind.HolyShaft, p.Light.position, 0.6f, 0.35f * Mathf.Min(1f, glow));
            }
        }
        bool s_night;

        void Animate(Part p, float t, float dt, bool night, bool fed)
        {
            if (p.Oak) { s_night = night; AnimateOak(p, t, dt, fed); return; }
            float since = t - p.LastShot;
            // Turn toward the last target (the arm and the nozzle point where the shot went).
            if (!LookTable.BuildingIs(p.Kind, "still"))
                p.Turn.rotation = Quaternion.Slerp(p.Turn.rotation, Quaternion.LookRotation(p.Aim), 1f - Mathf.Exp(-12f * dt));
            switch (p.How)
            {
                case "flame":
                {
                    float hot = since < 0.4f ? 1f : 0.15f + 0.1f * Mathf.Sin(t * 3f);
                    p.Glow.SetColor("_EmissionColor", new Color(1f, 0.4f, 0.05f) * (0.3f + 0.9f * hot));
                    // Smoke from the roof between shots, while it has fuel.
                    if (fed && since > 0.6f && Random.value < dt * 1.2f) marks.Spawn(GroundMarks.Kind.Smoke, p.Turn.position + Vector3.up * 0.3f, 0.3f, 0.9f, 1.4f, 1.4f, 0.8f, default, 0.9f);
                    break;
                }
                case "frost":
                {
                    // Charges over the reload (up and brighter), snaps back on the shot; mist leaks.
                    float charge = fed ? Mathf.Clamp01(since / p.Reload) : 0f;
                    p.Moving.localScale = Vector3.one * (0.3f + 0.2f * charge * charge);
                    p.Moving.Rotate(Vector3.up, 40f * dt, Space.World);
                    p.Glow.SetColor("_EmissionColor", new Color(0.3f, 0.65f, 0.9f) * (0.3f + 0.7f * charge * charge));
                    if (Random.value < dt * 0.8f) marks.Spawn(GroundMarks.Kind.Mist, p.Turn.position, 0.4f, 0.9f, 1.2f, 1.2f, 0.7f, default, -0.2f);
                    break;
                }
                case "coil":
                {
                    bool dark = since < 0.2f;
                    float charge = fed && !dark ? Mathf.Clamp01((since - 0.2f) / Mathf.Max(0.1f, p.Reload - 0.2f)) : 0f;
                    p.Moving.localScale = Vector3.one * (dark ? 0.2f : 0.25f + 0.2f * charge);
                    p.Glow.SetColor("_EmissionColor", dark ? Color.black : new Color(0.9f, 0.85f, 0.45f) * (0.3f + 0.6f * charge));
                    // Sparks climb the coil in the last part of the charge.
                    if (charge > 0.6f && Random.value < dt * 10f)
                        marks.Spawn(GroundMarks.Kind.Star, p.Turn.position + new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0.1f, 0.6f), Random.Range(-0.1f, 0.1f)), 0.12f, 0.05f, 0.2f, 0.2f, 0.15f, Vector3.up * 1.5f);
                    break;
                }
                case "holy":
                {
                    // Kept under the glow halo's threshold: a brighter ball blooms to three times its size.
                    float breathe = 0.4f + 0.2f * Mathf.Sin(t * 1.6f);
                    float flare = since < 0.5f ? 1.2f * (1f - since / 0.5f) : 0f;
                    p.Glow.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.45f) * (breathe + flare));
                    p.Moving.localScale = Vector3.one * (0.28f + 0.06f * flare);
                    if (night) marks.Now(GroundMarks.Kind.HolyShaft, p.Turn.position, 0.6f, 0.35f);   // 0.6 wide, 1.8 m: a faint shaft up from the light
                    break;
                }
                case "arm":
                {
                    // Snap forward in 0.1 s on the shot, then pulled back 60 degrees over the reload.
                    float back = since < 0.1f ? 1f - since / 0.1f : Mathf.Clamp01((since - 0.1f) / Mathf.Max(0.1f, p.Reload - 0.1f));
                    if (!fed && since > p.Reload) back = 1f;
                    p.Moving.localRotation = Quaternion.Euler(-60f * back, 0, 0);
                    // The whole building dips 5 cm on the snap.
                    float dip = since < 0.15f ? -0.05f * (1f - since / 0.15f) : 0f;
                    var wp = p.Turn.position;
                    p.Turn.position = new Vector3(wp.x, p.HomeY + dip, wp.z);
                    break;
                }
            }
        }
    }
}
