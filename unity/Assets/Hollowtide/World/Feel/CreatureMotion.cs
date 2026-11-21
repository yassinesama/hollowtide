using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The second wave's moving parts (shift-feel, 8 Nov evening): the carrion kite, the mire eel, the drowned, the
    // bone archer and the shield husk, and the two launchers (ballista mast, harpoon pier). World makes each creature's
    // model under an anchor it places on the sim's spot every frame (CreatureLook); this moves every part under that
    // anchor, and every moving part of the two launchers, which TowerMotion and OakMotion leave alone. Parts and joints
    // are content's (Art/Models/creatures/README.md, Art/Models/oak/README.md): each part sits at its joint, at rest
    // unturned, so a move is its rest pose times turns about its own axes, in the README's order and signs.
    // Everything runs on game time: paused it holds, at 2x it runs twice as fast.
    public sealed partial class CreatureMotion
    {
        // The sim's dying state (sim/Core/Stores.cs EnemyState) and effect bits (Tables.cs Effects); world's rows carry
        // CreatureLook.Dying for the 2 s a dead creature's anchor lingers.
        const byte SimDying = 2, Frozen = 4, Stunned = 8;

        sealed class Part { public Transform T; public Quaternion R0; public Vector3 P0, S0; }

        // A walker's gait (content's pictures): seconds a stride, thigh swing, knee fold, arm swing, which arms swing,
        // thigh and shin lengths, and the two attack poses (about local x, as content's "arms up"/"slam" pictures).
        sealed class Gait
        {
            public float Period, Thigh, Knee, Arm, L1, L2;
            public bool ArmL, ArmR;
            public (string part, float rx)[] Up, Hit;
        }

        // 19 Nov, shift-audit: a walker's gait and every creature's traits come from the look table (World/Looks.json, the row's "motion"
        // block); no kind is named in this file. GaitOf is null for a kind that is no walker.
        static readonly Dictionary<string, Gait> gaits = new Dictionary<string, Gait>();
        static Gait GaitOf(string kind)
        {
            if (kind == null) return null;
            if (gaits.TryGetValue(kind, out var g)) return g;
            var m = LookTable.MotionOf(kind);
            g = !m.HasGait ? null : new Gait { Period = m.Period, Thigh = m.Thigh, Knee = m.Knee, Arm = m.Arm, L1 = m.L1, L2 = m.L2, ArmL = m.ArmL, ArmR = m.ArmR, Up = m.Up, Hit = m.Hit };
            return gaits[kind] = g;
        }
        static LookTable.Motion Traits(Rig r) => r.M ??= LookTable.MotionOf(r.Kind);

        static readonly string[] WalkerParts = { "hips", "torso", "head", "thigh_l", "thigh_r", "shin_l", "shin_r", "arm_l", "arm_r", "forearm_l", "forearm_r", "mace", "shield", "staff",
            "bow", "bow_limb_u", "bow_limb_d", "bow_cord_u", "bow_cord_d", "bow_nock", "arrow" };
        static readonly string[] KiteParts = { "body", "head", "wing_l", "wing_r", "tail", "talons" };
        static readonly string[] EelParts = { "head", "jaw", "seg_1", "seg_2", "seg_3", "seg_4", "seg_5", "seg_6", "seg_7" };

        // A bow: two limbs pinned at a grip, each with its half cord tied at its tip, the halves meeting at the nock.
        // The nock goes back along its parent's -z; each limb bends about Axis just enough that its half cord, which
        // does not stretch, still reaches the nock; each half cord points at the nock (content's bow_draw, vbow_draw).
        sealed class Bow
        {
            public Part LimbA, LimbB, CordA, CordB, Nock;
            public Vector3 Axis;
            public float SignA, SignB, Half;
            public Vector3 RestA, RestB, AlongA, AlongB;
        }

        sealed class Rig
        {
            public int Id;
            public string Kind;
            public LookTable.Motion M;   // its traits, from the look table (Traits)
            public Transform Anchor;
            public readonly Dictionary<string, Part> P = new Dictionary<string, Part>();
            public Bow Bow;
            public byte State, Effects;
            public bool InWater, WasInWater, HasLast;
            public Vector3 LastAt;
            public float LastYaw, YawRate, Phase, Walk, Wade, Height = -1f, Seed, Born;
            public float WindStart = -99f, WindSeconds = 1f, ShotAt = -99f, BlockAt = -99f, GrabAt = -99f, GrabHeight, DiedAt = -1f;
            public Vector3 WindTarget;
            public Transform Carry;
            public float RaiseAt = -99f;   // the necromancer's raise (BossSpecial "raise")
            public bool ShieldGone;        // the husk's shield burnt away (ShieldBurnt)
            public float KnockAt = -99f, KnockSize; public Vector3 KnockDir;   // the last blow (EnemyHit)
            public float SlamDue, GoneSeenAt = -1f;   // when a boss's blow lands (its wind-up's end), for the shake
        }

        // Model part names (not projectiles): the arrow on a bow's nock, and the bolt or harpoon lying on a launcher.
        const string NockedPart = "arrow", BoltPart = "bolt", HarpoonPart = "harpoon";
        sealed class Launcher
        {
            public int Id;
            public string Kind;
            public bool Ballista;   // its crew word is ballista (the look table); else the harpoon
            public Transform Root;
            public Part Turn, Tilt, Shot, Line, Reel, Winch, Haul;   // winch and haul: the great ballista only (17 Nov)
            public Bow Bow;
            public float Yaw, Pitch, ShotAt = -99f, Kick, Out, Reach, ReelAngle, Pull;
            public int TargetId;
            public Vector3 Target;
            public bool HasTarget, Rope;
        }

        readonly Transform parent;
        readonly Dictionary<int, Rig> rigs = new Dictionary<int, Rig>();
        readonly Dictionary<int, Launcher> launchers = new Dictionary<int, Launcher>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly HitEffects splash, sparks;
        float now;

        // Test runs with -creatureshots <folder> <kind> (a creature or a launcher): the camera on the first of that
        // kind, and a picture at each of its moments, once each: <kind>-walk-a and -walk-b on opposite steps, side on (fly or swim
        // for the kite and the eel), -attack-up at the end of the wind-up (full draw, full dive, mace up), -attack-hit
        // just after, -loosed, -carry, -wade, -rise, -block, -surfaced, -dying; for a launcher -drawn, -loosed and
        // -line-out. One picture a frame, in the order they fall due.
        readonly string shotFolder, shotKind;
        readonly HashSet<string> taken = new HashSet<string>();
        readonly List<(float at, string name)> due = new List<(float, string)>();
        int followId;
        bool sideOn;   // the walk pictures turned the camera side on; back to north once both are taken

        void Snap(Rig r, string name, float delay = 0f)
        {
            if (shotFolder == null || r.Kind != shotKind || r.Id != followId || !taken.Add(name)) return;
            due.Add((Time.time + delay, name));
            Clip(r.Kind, name, delay);
        }

        void Snap(Launcher l, string name, float delay = 0f)
        {
            if (shotFolder == null || l.Kind != shotKind || l.Id != followId || !taken.Add(name)) return;
            due.Add((Time.time + delay, name));
            Clip(l.Kind, name, delay);
        }

        // With -clips, the moments the sound pages play get a clip too, under the names shift-sound asked for (8 Nov).
        // A still is taken a little after its moment (lead): the clip's moment is the event itself, the grab for the
        // kite's snatch, the hit for a bite, the bounce for a block.
        void Clip(string kind, string moment, float delay)
        {
            var (name, lead) = LookTable.MomentClip(kind, moment);   // the look table's "clips": kind: moment
            if (name != null) FeelClips.Record(shotFolder, name, Time.time + delay - lead);
        }

        void TakeDue()
        {
            int first = -1;
            for (int i = 0; i < due.Count; i++) if (Time.time >= due[i].at && (first < 0 || due[i].at < due[first].at)) first = i;
            if (first < 0) return;
            string file = shotKind + "-" + due[first].name;
            due.RemoveAt(first);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotFolder, file + ".png"));
            Debug.Log("creature shot: " + file + " at " + Time.time.ToString("F2"));
        }

        // The camera centred on a point in the air: up close the camera looks down at 34 degrees (CameraRig), so it
        // aims at the ground where its middle ray, through the point, comes down: height / tan 34 further on.
        void Follow(Vector3 at, float distance)
        {
            float beyond = Mathf.Max(0f, at.y) / Mathf.Tan(34f * Mathf.Deg2Rad);
            var ahead = Quaternion.Euler(0f, WorldGame.LookYaw, 0f) * Vector3.forward;
            WorldGame.LookAt = new Vector2(at.x + ahead.x * beyond, at.z + ahead.z * beyond);
            WorldGame.LookDistance = distance;
        }

        public CreatureMotion(Transform parent)
        {
            this.parent = parent;
            splash = Puffs("feel: splash", new Color(0.85f, 0.93f, 1f, 0.85f), 0.14f, 0.55f, 1.2f, 0.6f);
            sparks = Puffs("feel: shield sparks", new Color(1.4f, 1.2f, 0.8f, 1f), 0.07f, 0.5f, 0.6f, 0.25f);
            if (TestRun.Muted)
            {
                var args = System.Environment.GetCommandLineArgs();
                int at = System.Array.IndexOf(args, "-creatureshots");
                if (at >= 0 && at + 2 < args.Length) { shotFolder = args[at + 1]; shotKind = args[at + 2]; System.IO.Directory.CreateDirectory(shotFolder); }
            }
            // The kite's height is this layer's (it dives and climbs): world's anchor stays on the ground under it.
            CreatureLook.FlyHeight = 0f;
            FeelHooks.AttackWindup += Windup;
            FeelHooks.EnemyShot += Loosed;
            FeelHooks.ItemLost += Grabbed;
            FeelHooks.Surfaced += Surfaced;
            FeelHooks.Bounced += Bounced;
            FeelHooks.TowerFired += Fired;
            FeelHooks.FireArrow += FireArrow;
            FeelHooks.ShieldBurnt += ShieldBurnt;
            FeelHooks.BossSpecial += BossSpecial;
            FeelHooks.EnemyRaised += Raised;
            FeelHooks.EnemyHit += Hit;
            fire = Puffs("feel: fire burst", new Color(1.6f, 0.7f, 0.15f, 1f), 0.16f, 0.7f, -0.8f, 0.45f);
            smoke = Puffs("feel: fire smoke", new Color(0.25f, 0.23f, 0.22f, 0.9f), 0.2f, 0.6f, -1.4f, 0.9f);
            embers = Puffs("feel: embers", new Color(1.8f, 0.9f, 0.3f, 1f), 0.05f, 0.15f, 0.4f, 0.25f);
            gloom = Puffs("feel: raise gloom", new Color(0.32f, 0.12f, 0.45f, 0.9f), 0.22f, 0.5f, -1.6f, 0.8f);
            dust = Puffs("feel: rock dust", new Color(0.55f, 0.47f, 0.36f, 0.9f), 0.24f, 0.7f, -0.6f, 0.6f);
            FeelHooks.ProjectileLanded += Landed;
            FeelHooks.FireArrowDraw += FireDraw;
            FeelHooks.Pierced += Pierced;
            FeelHooks.BoltRest += BoltRest;
            HookVolleys(true);
        }

        readonly HitEffects fire, smoke, embers, gloom, dust;
        readonly SkinnedMotion skinned = new SkinnedMotion();

        HitEffects Puffs(string name, Color color, float size, float reach, float fall, float life) => HitEffects.Make(parent, name, color, size, reach, fall, life);

        public void Dispose()
        {
            FeelHooks.AttackWindup -= Windup;
            FeelHooks.EnemyShot -= Loosed;
            FeelHooks.ItemLost -= Grabbed;
            FeelHooks.Surfaced -= Surfaced;
            FeelHooks.Bounced -= Bounced;
            FeelHooks.TowerFired -= Fired;
            FeelHooks.FireArrow -= FireArrow;
            FeelHooks.ShieldBurnt -= ShieldBurnt;
            FeelHooks.BossSpecial -= BossSpecial;
            FeelHooks.EnemyRaised -= Raised;
            FeelHooks.EnemyHit -= Hit;
            FeelHooks.ProjectileLanded -= Landed;
            FeelHooks.FireArrowDraw -= FireDraw;
            FeelHooks.Pierced -= Pierced;
            FeelHooks.BoltRest -= BoltRest;
            HookVolleys(false);
            CreatureLook.FlyHeight = 3.6f;
            Clear();
        }

        public void Clear()
        {
            foreach (var r in rigs.Values) DropCarry(r);
            rigs.Clear();
            skinned.Clear();
            launchers.Clear();
            arrows.Clear();
            fallen.Clear();
            rings.Clear();
            chips.Clear();
            lastPierce.Clear();
            ClearVolleys();
        }

        // ---- events

        void Windup(int id, string kind, Vector3 target, float seconds)
        {
            if (!rigs.TryGetValue(id, out var r)) return;
            r.WindStart = now; r.WindSeconds = Mathf.Max(0.1f, seconds); r.WindTarget = target;
            if (Traits(r).Heavy) r.SlamDue = now + r.WindSeconds;   // a boss blow shakes the camera as it lands
            float real = r.WindSeconds / Mathf.Max(1, FeelHooks.GameSpeed);   // pictures go by real seconds
            if (skinned.Windup(id, now, r.WindSeconds))
            {
                // The crossbow cycle's own moments (CrossbowShot: reload over the first 45 %, aim after).
                float cyc = Mathf.Min(r.WindSeconds, 1.2f) / Mathf.Max(1, FeelHooks.GameSpeed);
                Snap(r, "reload", cyc * 0.25f);
                Snap(r, "aim", cyc * 0.6f);
                return;
            }
            Snap(r, "attack-up", real - 0.05f);
            Snap(r, "attack-hit", real + 0.25f);
        }

        void Loosed(int id, string kind, int building, Vector3 from, Vector3 to, float damage)
        {
            skinned.Shot(id, now);
            skinned.AimAt(id, to, 1.5f);
            if (rigs.TryGetValue(id, out var r) && now - r.ShotAt > 0.3f) { r.ShotAt = now; Snap(r, "loosed", 0.05f); }
        }

        // The bone archer's fire arrow draw (sim FireArrowDraw, 3 s): reload, then the aim held with a flaming bolt.
        void FireDraw(int enemy, int building, float seconds, Vector3 at)
        {
            skinned.FireDraw(enemy, now, seconds);
            skinned.AimAt(enemy, at, seconds + 0.5f);   // the building it will set alight
            if (rigs.TryGetValue(enemy, out var r)) Snap(r, "fire-hold", 1.5f / Mathf.Max(1, FeelHooks.GameSpeed));
            FeelClips.Event("fire_draw");
        }

        // A swimmer came up onto land: the splash where it broke the surface.
        void Surfaced(int id, string kind, Vector3 at)
        {
            at.y = Mathf.Max(at.y, 0.1f);
            if (FeelHooks.InSight(at.x, at.z)) { splash.Spawn(at); splash.Spawn(at + Vector3.up * 0.2f); }
            if (rigs.TryGetValue(id, out var r)) Snap(r, "surfaced", 0.1f);
        }

        void Grabbed(int enemy, string item, int from, Vector3 at)
        {
            if (!rigs.TryGetValue(enemy, out var r) || Traits(r).Type != "kite") return;
            r.GrabAt = now; r.GrabHeight = r.Height;
            Snap(r, "carry", 0.6f);
            DropCarry(r);
            var look = FeelHooks.Item(item);
            if (!look.HasValue || look.Value.Mesh == null || !r.P.TryGetValue("talons", out var talons)) return;
            // One carried item a kite, made on its first grab and reused (14 Nov: nothing made per event); it lives
            // under the kite's talons, so it goes when world removes the kite.
            if (r.Carry == null || r.Carry.parent != talons.T)
            {
                var go = new GameObject("feel: carried item");
                go.transform.SetParent(talons.T, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
                r.Carry = go.transform;
            }
            r.Carry.localPosition = new Vector3(0f, -0.26f, 0f);
            r.Carry.localScale = look.Value.Scale * 0.7f;
            r.Carry.GetComponent<MeshFilter>().sharedMesh = look.Value.Mesh;
            r.Carry.GetComponent<MeshRenderer>().sharedMaterial = look.Value.Material;
            r.Carry.gameObject.SetActive(true);
        }

        static bool Carrying(Rig r) => r.Carry != null && r.Carry.gameObject.activeSelf;

        static void DropCarry(Rig r)
        {
            if (r.Carry != null) r.Carry.gameObject.SetActive(false);
        }

        // A hit the husk's shield stopped: it braces behind it, sparks where it struck.
        void Bounced(int target, string projectile, Vector3 at)
        {
            if (!rigs.TryGetValue(target, out var r) || !Traits(r).Shield) return;
            r.BlockAt = now;
            if (FeelHooks.InSight(at.x, at.z)) sparks.Spawn(at);
            Snap(r, "block", 0.17f);
        }

        void Fired(int tower, string projectile, int left, int targetId, Vector3 target)
        {
            if (!launchers.TryGetValue(tower, out var l)) return;
            l.ShotAt = now; l.Kick = 1f; l.TargetId = targetId; l.Target = target; l.HasTarget = true;
            // A harpoon trails its line; the powder barrel (the torpedo) does not.
            l.Rope = FeelKinds.Is(l.Kind, "crew", "harpoon") && projectile != null && projectile.Contains("harpoon");
            if (l.Shot != null) Show(l.Shot.T, false);
            Snap(l, "loosed", 0.1f);
            if (l.Rope) Snap(l, "line-out", 0.45f);
        }

        // ---- every frame

        public void Show()
        {
            float dt = Time.deltaTime * FeelHooks.GameSpeed;
            now += dt;
            seen.Clear();
            var list = FeelHooks.Creatures;
            for (int i = 0; i < list.Count; i++)
            {
                var row = list[i];
                if (row.Anchor == null) continue;
                if (!rigs.TryGetValue(row.Id, out var r) || r.Anchor != row.Anchor)
                {
                    if (r != null) DropCarry(r);
                    r = Bind(row.Id, row.Name, row.Anchor);
                    if (r == null) continue;
                    rigs[row.Id] = r;
                }
                seen.Add(row.Id);
                r.State = row.State; r.Effects = row.Effects; r.InWater = row.InWater;
                // A husk whose shield burnt while we did not watch (out of sight, or before this rig was made): no
                // shield, no fall. One that burns in view drops it (ShieldBurnt, CreatureMotion.Fire); the flag can come
                // a frame before that event, so it waits a third of a second for it.
                if (!row.ShieldGone) r.GoneSeenAt = -1f;
                else if (!r.ShieldGone && r.GoneSeenAt < 0f) r.GoneSeenAt = now;
                if (row.ShieldGone && !r.ShieldGone && (now - r.GoneSeenAt > 0.3f || now - r.Born < 0.1f)) { r.ShieldGone = true; var sh = Get(r, "shield"); if (sh != null) { sh.T.gameObject.SetActive(false); r.P.Remove("shield"); } }
                if ((r.State == CreatureLook.Dying || r.State == SimDying) && r.DiedAt < 0f) { r.DiedAt = now; DropCarry(r); if (Traits(r).DeathEvent != null) FeelClips.Event(Traits(r).DeathEvent); }
                if (row.Carry < 0 && Carrying(r) && now - r.GrabAt > 0.5f) DropCarry(r);   // the sim says it holds nothing
                float step = (r.Effects & (Frozen | Stunned)) != 0 ? 0f : dt;
                var at = r.Anchor.position;
                float yaw = r.Anchor.eulerAngles.y;
                float moved = r.HasLast ? new Vector2(at.x - r.LastAt.x, at.z - r.LastAt.z).magnitude : 0f;
                r.YawRate = r.HasLast && dt > 0f ? Mathf.DeltaAngle(r.LastYaw, yaw) / dt : 0f;
                r.LastAt = at; r.LastYaw = yaw; r.HasLast = true;
                if (r.InWater && !r.WasInWater && r.HasLast && Traits(r).Type != "kite") Splash(r);   // into the water; out of it is Surfaced
                r.WasInWater = r.InWater;
                if (row.Anim != null) skinned.Tick(row.Id, r.Kind, row.Anim, step > 0f ? moved : 0f, now, r.DiedAt >= 0f);   // on the human skeleton: clips, not parts
                else if (GaitOf(r.Kind) is Gait g) Walk(r, g, step, moved, dt);
                else if (Traits(r).Type == "kite") Kite(r, step);
                else if (Traits(r).Type == "eel") Eel(r, step, moved, dt);
                if (shotFolder != null) Moments(r, moved);
            }
            skinned.Sweep();
            TakeDue();
            gone.Clear();
            foreach (var id in rigs.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { DropCarry(rigs[id]); rigs.Remove(id); }
            Launchers(dt);
            Volleys(dt);
            Arrows();
            Fallen();
            Rings();
            Chips(dt);
        }

        // The pictures of a creature's own moments (see -creatureshots), with the camera on it.
        void Moments(Rig r, float moved)
        {
            if (followId == 0 && r.Kind == shotKind && r.DiedAt < 0f) followId = r.Id;
            if (r.Id != followId) return;
            // Close enough to read a pose: on the kite's body wherever it flies, on a walker's or the eel's middle.
            var middle = Traits(r).Type == "kite" && r.P.TryGetValue("body", out var kb) ? kb.T.position : r.Anchor.position + Vector3.up * (Traits(r).Type == "eel" ? 0.2f : 0.8f);
            // The walk pictures from the side (11 Nov: from behind, the robe hid the necromancer's steps), then the
            // camera back to north. The raise gets a wide picture too, for its whole 20 m ring.
            bool walkDue = (GaitOf(r.Kind) != null || skinned.WalkBeat(r.Id, out _)) && !taken.Contains("walk-b") && now - r.Born >= 5f;
            if (walkDue) { WorldGame.LookYaw = r.LastYaw + 90f; sideOn = true; }
            else if (sideOn) { WorldGame.LookYaw = 0f; sideOn = false; }
            float since = now - r.RaiseAt;
            bool wide = Traits(r).Raises && r.RaiseAt > 0f && since > 0.65f && since < 1.4f;
            // the necromancer: its raised arms and the bodies round it in frame; at 8 m the kite filled the frame (run 4)
            Follow(middle, wide ? 30f : walkDue && Traits(r).FollowWalk > 0f ? Traits(r).FollowWalk : Traits(r).Follow);
            if (wide) Snap(r, "raise-wide", 0.1f);
            if (now - r.Born < 5f) return;   // clear of the rift's rock first
            // A skinned body walks on its walk clip's beat (SkinnedMotion), a parts body on its own.
            bool skinnedWalk = skinned.WalkBeat(r.Id, out var beat);
            if ((skinnedWalk || (GaitOf(r.Kind) != null && r.Walk >= 0.99f)) && moved > 0f)
            {
                // On the walk's own beat, not a guessed time (11 Nov: 0.52 s apart came out the same step): walk-a at
                // one foot's furthest reach, walk-b at the other's, the next half stride.
                float s = Mathf.Sin((skinnedWalk ? beat : r.Phase) * Mathf.PI * 2f);
                if (!taken.Contains("walk-a") && s > 0.95f) Snap(r, "walk-a");
                else if (taken.Contains("walk-a") && s < -0.95f) Snap(r, "walk-b");
            }
            if (Traits(r).Type == "kite" && r.Height >= Cruise - 0.05f && r.DiedAt < 0f && moved > 0f) { Snap(r, "fly-a"); Snap(r, "fly-b", 0.3f); }
            if (Traits(r).Type == "eel" && moved > 0f && r.DiedAt < 0f) { Snap(r, "swim-a"); Snap(r, "swim-b", 0.3f); }
            if (Traits(r).Wades && r.Wade >= 0.99f) Snap(r, "wade");
            if (Traits(r).Wades && !r.InWater && r.Wade > 0.4f && r.Wade < 0.6f) Snap(r, "rise");
            if (r.DiedAt >= 0f) Snap(r, "dying", 0.45f);
        }

        Rig Bind(int id, string kind, Transform anchor)
        {
            string type = LookTable.MotionOf(kind).Type;
            string[] names = GaitOf(kind) != null ? WalkerParts : type == "kite" ? KiteParts : type == "eel" ? EelParts : null;
            if (names == null) return null;
            var r = new Rig { Id = id, Kind = kind, Anchor = anchor, Born = now, Seed = (unchecked((uint)id * 2654435761u) % 1000u) / 1000f };
            foreach (var n in names)
            {
                var t = Oak.Find(anchor, kind + "_" + n);
                if (t != null) r.P[n] = new Part { T = t, R0 = t.localRotation, P0 = t.localPosition, S0 = t.localScale };
            }
            if (LookTable.MotionOf(kind).Bow)
            {
                r.Bow = MakeBow(Get(r, "bow_limb_u"), Get(r, "bow_limb_d"), Get(r, "bow_cord_u"), Get(r, "bow_cord_d"), Get(r, "bow_nock"), Vector3.right);
                ArcherTable(r);
            }
            r.Phase = r.Seed;
            return r;
        }

        static Part Get(Rig r, string n) => r.P.TryGetValue(n, out var p) ? p : null;
        static void Turn(Part p, Quaternion q) { if (p != null) p.T.localRotation = p.R0 * q; }
        static Quaternion Rx(float a) => Quaternion.AngleAxis(a, Vector3.right);
        static Quaternion Ry(float a) => Quaternion.AngleAxis(a, Vector3.up);
        static Quaternion Rz(float a) => Quaternion.AngleAxis(a, Vector3.forward);
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static void Show(Transform t, bool on) { if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        void Splash(Rig r)
        {
            var head = Get(r, Traits(r).Type == "eel" ? "head" : "hips");
            var at = head != null ? head.T.position : r.Anchor.position;
            at.y = r.Anchor.position.y + 0.1f;
            if (FeelHooks.InSight(at.x, at.z)) { splash.Spawn(at); splash.Spawn(at + r.Anchor.forward * 0.3f); }
        }

        // The attack: (up, hit) weights. Up rises over the wind-up; the hit takes over in 0.15 s, holds, and goes.
        void Attack(Rig r, out float up, out float hit)
        {
            up = 0f; hit = 0f;
            float end = r.WindStart + r.WindSeconds;
            if (now < end) { up = Smooth((now - r.WindStart) / r.WindSeconds); return; }
            float since = now - end;
            if (since < 0.15f) { hit = since / 0.15f; up = 1f - hit; }
            else if (since < 0.45f) hit = 1f;
            else if (since < 0.85f) hit = 1f - (since - 0.45f) / 0.4f;
        }

        // ---- walkers: drowned, bone archer, shield husk

        readonly Dictionary<string, float> pose = new Dictionary<string, float>();
        readonly List<string> keys = new List<string>();

        void Walk(Rig r, Gait g, float step, float moved, float dt)
        {
            pose.Clear();
            // The feet do not slide: a stride is as long as the legs' swing makes it, so the phase goes by distance.
            float cycle = 4f * (g.L1 + g.L2) * Mathf.Sin(g.Thigh * Mathf.Deg2Rad) * (r.Wade > 0.5f ? 0.7f : 1f);
            if (step > 0f) r.Phase = Mathf.Repeat(r.Phase + moved / Mathf.Max(0.1f, cycle), 1f);
            bool walking = dt > 0f && moved / dt > 0.05f;
            r.Walk = Mathf.MoveTowards(r.Walk, walking ? 1f : 0f, step * 4f);
            // The bone archer stands to shoot (11 Nov: a knee stayed up from the walk through the draw): the steps fade
            // out over the first 0.15 s of the wind-up and come back 0.25 s after the loose has settled.
            float aim = 0f;
            if (Traits(r).Bow)
            {
                float into = now - r.WindStart, done = r.WindSeconds + 0.55f;
                if (into >= 0f && into < done) aim = Mathf.Min(Smooth(into / 0.15f), Smooth((done - into) / 0.25f));
            }
            float ph = r.Phase * Mathf.PI * 2f, w = r.Walk * (1f - aim), s = Mathf.Sin(ph), c = Mathf.Cos(ph);
            pose["thigh_l"] = -g.Thigh * s * w; pose["thigh_r"] = g.Thigh * s * w;
            pose["shin_l"] = g.Knee * Mathf.Max(0f, c) * w; pose["shin_r"] = g.Knee * Mathf.Max(0f, -c) * w;
            pose["arm_l"] = g.ArmL ? g.Arm * s * w : 0f; pose["arm_r"] = g.ArmR ? -g.Arm * s * w : 0f;
            pose["forearm_l"] = 0f; pose["forearm_r"] = 0f; pose["torso"] = 4f * w; pose["mace"] = 0f;

            // The drowned wades waist deep, arms out in front, and heaves itself up out of the water onto the shore.
            if (Traits(r).Wades)
            {
                float want = r.InWater ? 1f : 0f;
                r.Wade = Mathf.MoveTowards(r.Wade, want, step / (want > r.Wade ? 0.5f : 1.1f));
                pose["arm_l"] += -35f * r.Wade; pose["arm_r"] += -35f * r.Wade;
                pose["torso"] += 120f * r.Wade * (1f - r.Wade);   // the heave: most lean half way up
            }
            // The golem leans into its walk, and its weight rolls from foot to foot (the hips, below).
            if (Traits(r).WalkLean != 0f) pose["torso"] += Traits(r).WalkLean * w;
            // The necromancer leans on its staff as it walks (10 Nov, so the walk reads from the game camera under the
            // robe): each step the right arm swings the staff forward and plants it, the staff tipping ahead and back.
            if (Traits(r).Staff) { pose["arm_r"] += -28f * (0.5f + 0.5f * s) * w; pose["staff"] = (pose.TryGetValue("staff", out var st0) ? st0 : 0f) + 22f * s * w; pose["torso"] += (5f + 4f * s) * w; }

            Attack(r, out float up, out float hit);
            if (g.Up.Length > 0)
            {
                float rest = 1f - Mathf.Max(up, hit);
                keys.Clear(); keys.AddRange(pose.Keys);
                foreach (var k in keys) pose[k] *= rest;
                foreach (var (part, rx) in g.Up) pose[part] = (pose.TryGetValue(part, out var v) ? v : 0f) + rx * up;
                foreach (var (part, rx) in g.Hit) pose[part] = (pose.TryGetValue(part, out var v) ? v : 0f) + rx * hit;
            }

            if (Traits(r).Raises) RaisePose(r, pose);
            if (r.SlamDue > 0f && now >= r.SlamDue)
            {
                r.SlamDue = 0f;
                if (r.DiedAt < 0f && FeelHooks.InSight(r.Anchor.position.x, r.Anchor.position.z)) FeelHooks.Shake(Traits(r).SlamShake);
            }

            // The husk braces behind its shield: the shield up a little, the body back, over a third of a second.
            float brace = 0f;
            if (Traits(r).Shield && !r.ShieldGone && now - r.BlockAt < 0.35f) brace = Mathf.Sin((now - r.BlockAt) / 0.35f * Mathf.PI);
            pose["arm_l"] += -12f * brace; pose["torso"] += -8f * brace;

            if (Traits(r).Bow) Archer(r, w, ph);

            foreach (var kv in pose) Turn(Get(r, kv.Key), Rx(kv.Value));
            if (Traits(r).Raises) RaiseArms(r);

            // The hips ride as high as the lower foot lets them: that foot stays on the ground.
            var hips = Get(r, "hips");
            if (hips == null) return;
            float drop(float th, float kn) => g.L1 * Mathf.Cos(th * Mathf.Deg2Rad) + g.L2 * Mathf.Cos((th + kn) * Mathf.Deg2Rad);
            float lift = (g.L1 + g.L2) - Mathf.Max(drop(pose["thigh_l"], pose["shin_l"]), drop(pose["thigh_r"], pose["shin_r"]));
            var hp = hips.P0 + Knock(r) + Vector3.down * lift + Vector3.back * 0.06f * brace + Vector3.down * 0.45f * Smooth(r.Wade);
            // The golem's weight and the necromancer's robe roll from foot to foot (content: the robe hides the knees).
            var hr = Traits(r).HipsRoll != 0f ? Rz(Traits(r).HipsRoll * s * w) : Quaternion.identity;
            if (r.DiedAt >= 0f)
            {
                // Down on its face, the legs folding; in water it sinks after.
                float t = now - r.DiedAt, fall = Smooth(t / 0.6f);
                hr = Rx(85f * fall);
                hp.y = Mathf.Lerp(hp.y, 0.2f, fall);
                if (r.InWater) hp.y -= 1f * Smooth((t - 0.6f) / 1.4f);
                Turn(Get(r, "shin_l"), Rx(60f * fall)); Turn(Get(r, "shin_r"), Rx(60f * fall));
            }
            hips.T.localPosition = hp;
            hips.T.localRotation = hips.R0 * hr;
        }

        // ---- the bone archer: the draw over the wind-up, the loose on its shot, the right hand on the nock

        // The right arm's turns that put its hand on the nock, for pulls 0 to MaxPull in Steps, found once by search
        // the way content's reach() does (the shoulder about y then x, the elbow about x): (y, x, elbow) per step.
        const float MaxPull = 0.4f;
        const int Steps = 5;
        static Vector3[] reachTable;

        void ArcherTable(Rig r)
        {
            if (reachTable != null) return;
            var torso = Get(r, "torso"); var arm = Get(r, "arm_r"); var fore = Get(r, "forearm_r"); var nock = Get(r, "bow_nock"); var bow = Get(r, "bow");
            if (torso == null || arm == null || fore == null || nock == null || bow == null) return;
            var shoulder = arm.P0;
            float upper = fore.P0.magnitude, forearm = 0.27f;   // content: limb(arm_r, 0.28), limb(forearm_r, 0.27)
            var rest = torso.T.InverseTransformPoint(nock.T.position);
            var back = torso.T.InverseTransformDirection(bow.T.TransformDirection(Vector3.back));
            reachTable = new Vector3[Steps];
            for (int k = 0; k < Steps; k++)
            {
                var target = rest + back * (MaxPull * k / (Steps - 1));
                var best = Search(shoulder, upper, forearm, target, -150f, 150f, -180f, 60f, -150f, 0f, 6f);
                reachTable[k] = Search(shoulder, upper, forearm, target, best.x - 6f, best.x + 6f, best.y - 6f, best.y + 6f, best.z - 6f, Mathf.Min(0f, best.z + 6f), 1.5f);
            }
        }

        static Vector3 Search(Vector3 s, float upper, float fore, Vector3 target, float a0, float a1, float b0, float b1, float e0, float e1, float stepDeg)
        {
            var best = Vector3.zero;
            float bestD = float.MaxValue;
            for (float a = a0; a <= a1; a += stepDeg)
                for (float b = b0; b <= b1; b += stepDeg)
                {
                    var m = Ry(a) * Rx(b);
                    var elbow = s + m * new Vector3(0f, -upper, 0f);
                    if ((elbow - target).magnitude > fore + 0.02f) continue;
                    for (float e = e0; e <= e1; e += stepDeg)
                    {
                        float d = (elbow + m * Rx(e) * new Vector3(0f, -fore, 0f) - target).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = new Vector3(a, b, e); }
                    }
                }
            return best;
        }

        void Archer(Rig r, float walk, float ph)
        {
            // The draw follows the wind-up; the loose is the shot or the wind-up's end, whichever comes first.
            float end = r.WindStart + r.WindSeconds;
            if (now >= end && r.ShotAt < r.WindStart) r.ShotAt = end;
            float pull = 0f, reachW = 0f;
            if (r.ShotAt < r.WindStart) { float u = Smooth((now - r.WindStart) / r.WindSeconds); pull = MaxPull * u; reachW = u; }
            else
            {
                float since = now - r.ShotAt;
                reachW = since < 0.25f ? 1f : 1f - Smooth((since - 0.25f) / 0.3f);
            }
            DrawBow(r.Bow, pull);
            // The arrow on the nock leaves at the loose (world draws it in flight) and a new one is nocked 0.6 s on.
            Show(Get(r, NockedPart)?.T, now - r.ShotAt > 0.6f || r.ShotAt < r.WindStart);
            if (reachTable == null || reachW <= 0f) return;
            float f = pull / MaxPull * (Steps - 1);
            int k = Mathf.Min(Steps - 2, Mathf.FloorToInt(f));
            var a = Vector3.Lerp(reachTable[k], reachTable[k + 1], f - k);
            var walkArm = pose["arm_r"];
            pose.Remove("arm_r"); pose.Remove("forearm_r");
            Turn(Get(r, "arm_r"), Quaternion.Slerp(Rx(walkArm), Ry(a.x) * Rx(a.y), reachW));
            Turn(Get(r, "forearm_r"), Rx(a.z * reachW));
        }

        // ---- the carrion kite: flies high, flaps, banks into turns, dives on its wind-up, climbs away with the item

        const float Cruise = 3.6f;

        void Kite(Rig r, float step)
        {
            var body = Get(r, "body");
            if (body == null) return;
            if (r.Height < 0f) r.Height = Cruise;
            float climb = r.GrabAt > r.WindStart ? Smooth((now - r.GrabAt) / 1.4f) : 1f;
            r.Phase = Mathf.Repeat(r.Phase + step / (climb < 1f ? 0.7f : 1.2f), 1f);
            float flap = 34f * Mathf.Cos(r.Phase * Mathf.PI * 2f);
            // Now and then it glides a second, wings nearly flat.
            if (climb >= 1f && Mathf.Repeat(now * 0.33f + r.Seed, 1f) > 0.7f) flap = 6f;
            float dive = 0f;
            if (now < r.WindStart + r.WindSeconds + 0.1f && r.GrabAt < r.WindStart) dive = Smooth((now - r.WindStart) / r.WindSeconds);
            // The dive bottoms out with the talons (0.34 under the body) at belt height, over the target on the ground.
            const float low = 0.75f;
            if (dive > 0f) r.Height = Mathf.Lerp(Cruise, low, dive);
            else if (climb < 1f) r.Height = Mathf.Lerp(r.GrabHeight, Cruise, climb);
            else r.Height = Mathf.MoveTowards(r.Height, Cruise, step * 2f);
            float pitch = 50f * dive - 20f * (1f - climb) * (r.GrabAt > 0f ? 1f : 0f);
            float roll = Mathf.Clamp(-r.YawRate * 0.2f, -30f, 30f);
            float bob = 0.12f * Mathf.Sin(r.Phase * Mathf.PI * 2f) * (1f - dive);
            float fold = 55f * dive, deg = Mathf.Lerp(flap, 30f, dive);
            float talons = Carrying(r) ? -30f : -75f * dive;
            if (r.DiedAt >= 0f)
            {
                // Dead: it drops, tumbling, wings limp.
                float t = now - r.DiedAt;
                r.Height = Mathf.Max(0.15f, r.Height - 9.8f * t * step);   // falling: speed g t
                roll += 400f * t; deg = -20f; fold = 0f; pitch = 30f;
            }
            body.T.localPosition = body.P0 + Vector3.up * (r.Height + bob) + Knock(r);   // Knock: a blow or a ballista bolt going through
            body.T.localRotation = body.R0 * Rx(pitch) * Rz(roll);
            Turn(Get(r, "wing_l"), Ry(fold) * Rz(-deg));
            Turn(Get(r, "wing_r"), Ry(-fold) * Rz(deg));
            Turn(Get(r, "talons"), Rx(talons));
            Turn(Get(r, "tail"), Rx(-20f * dive));
            Turn(Get(r, "head"), Rx(-25f * dive));
        }

        // Where a kite really is (its body flies above the anchor), for a launcher's aim.
        bool FlyerAt(int id, out Vector3 at)
        {
            at = default;
            if (!rigs.TryGetValue(id, out var r) || !r.P.TryGetValue("body", out var b)) return false;
            at = b.T.position;
            return true;
        }

        // ---- the mire eel: a wave down the chain, the jaw on its bite, a splash where it meets the shore

        void Eel(Rig r, float step, float moved, float dt)
        {
            float amp = r.InWater ? 24f : 14f, period = r.InWater ? 1.2f : 0.9f;
            float speed = dt > 0f ? moved / dt : 0f;
            r.Phase = Mathf.Repeat(r.Phase + step / period * Mathf.Clamp(0.5f + speed / 3f, 0.5f, 2f), 1f);
            Attack(r, out float up, out float hit);
            // The jaw opens over the wind-up and shuts in the 0.15 s the hit takes over (up falls to 0 then).
            float lunge = hit > 0f ? Mathf.Sin(Mathf.Clamp01((now - (r.WindStart + r.WindSeconds)) / 0.2f) * Mathf.PI) : 0f;
            float a = amp * (1f - 0.4f * up);
            for (int k = 0; k < 7; k++)
            {
                var q = Ry(a * Mathf.Sin(r.Phase * Mathf.PI * 2f - 0.9f * k));
                if (k == 0) q = Rx(16f * up) * q;
                Turn(Get(r, "seg_" + (k + 1)), q);
            }
            Turn(Get(r, "jaw"), Rx(38f * up));
            var head = Get(r, "head");
            if (head == null) return;
            var hq = Rx(-16f * up);
            var hp = head.P0 + Vector3.forward * 0.25f * lunge;
            if (r.DiedAt >= 0f)
            {
                // Belly up; in water it sinks.
                float t = now - r.DiedAt;
                hq = Rz(180f * Smooth(t / 0.5f));
                if (r.InWater) hp.y -= 0.5f * Smooth((t - 0.5f) / 1.2f);
            }
            head.T.localRotation = head.R0 * hq;
            head.T.localPosition = hp;
        }

        // ---- the ballista mast and the harpoon pier

        const float BallistaPull = 0.24f, HarpoonPull = 0.18f, LineRest = 0.535f, ReelRadius = 0.07f;
        // The great ballista (docs/art/ballista/build_ballista.py, 17 Nov): a bow 2.07 wide drawn 0.5, a winch drum of radius
        // 0.06 that winds the hauling rope (0.734 long at rest), and at rest it looks up at the sky, ready for flyers.
        const float GreatPull = 0.5f, WinchRadius = 0.06f, HaulRest = 0.734f, SkyPitch = -35f;

        void Launchers(float dt)
        {
            seen.Clear();
            var stores = FeelHooks.Stores;
            for (int i = 0; i < stores.Count; i++)
            {
                var st = stores[i];
                if (st.Wrecked || !(FeelKinds.Is(st.Kind, "crew", "ballista") || FeelKinds.Is(st.Kind, "crew", "harpoon"))) continue;
                var root = FeelHooks.Building(st.BuildingId);
                if (root == null) continue;
                if (!launchers.TryGetValue(st.BuildingId, out var l) || l.Root != root)
                {
                    l = BindLauncher(st.BuildingId, st.Kind, root);
                    launchers[st.BuildingId] = l;
                }
                seen.Add(st.BuildingId);
                Launch(l, dt);
                if (shotFolder != null && followId == 0 && st.Kind == shotKind) followId = st.BuildingId;
                if (shotFolder != null && l.Id == followId)
                {
                    // Framed on the weapon itself: the ballista up in its nest, the harpoon gun on its post.
                    Follow(l.Tilt != null ? l.Tilt.T.position : root.position, 6f);
                    if (l.HasTarget && l.ShotAt > -50f && FeelHooks.Reload(l.Id) >= 0.99f) Snap(l, "drawn");
                }
            }
            gone.Clear();
            foreach (var id in launchers.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) launchers.Remove(id);
        }

        Launcher BindLauncher(int id, string kind, Transform root)
        {
            Part F(string n) { var t = Oak.Find(root, kind + "_" + n); return t == null ? null : new Part { T = t, R0 = t.localRotation, P0 = t.localPosition, S0 = t.localScale }; }
            bool ballista = FeelKinds.Is(kind, "crew", "ballista");
            var l = new Launcher { Id = id, Kind = kind, Ballista = ballista, Root = root,
                Turn = F(ballista ? "swivel" : "launcher"), Tilt = F(ballista ? "cradle" : "gun"), Shot = F(ballista ? BoltPart : HarpoonPart),
                Line = ballista ? null : F("line"), Reel = ballista ? null : F("reel") };
            l.Bow = MakeBow(F("limb_l"), F("limb_r"), F("cord_l"), F("cord_r"), F("nock"), Vector3.up);
            l.Winch = ballista ? F("winch") : null;
            l.Haul = ballista ? F("haul") : null;
            // The great bow (its half cord about 1 m) draws 0.5; the old small one keeps its 0.24.
            l.Pull = !ballista ? HarpoonPull : l.Bow != null && l.Bow.Half > 0.7f ? GreatPull : BallistaPull;
            if (ballista && l.Haul != null) l.Pitch = SkyPitch;
            return l;
        }

        void Launch(Launcher l, float dt)
        {
            bool ballista = l.Ballista;
            // What the sim's tower aims at now, between shots too, so it turns before the loose.
            int aim = FeelHooks.TowerTarget(l.Id);
            if (aim != 0 && FeelHooks.TowerTargetAt(l.Id, out var aimAt)) { l.TargetId = aim; l.Target = aimAt; l.HasTarget = true; }
            // Aim: the swivel or post turns toward the target, the cradle or gun tilts to it (negative raises).
            if (l.HasTarget && l.Turn != null && l.Tilt != null)
            {
                var target = FlyerAt(l.TargetId, out var flyer) ? flyer : l.Target + Vector3.up * 0.3f;
                var lt = l.Turn.T.parent.InverseTransformPoint(target) - l.Turn.P0;
                l.Yaw = Mathf.MoveTowardsAngle(l.Yaw, Mathf.Atan2(lt.x, lt.z) * Mathf.Rad2Deg, 200f * dt);
                var tt = l.Tilt.T.parent.InverseTransformPoint(target) - l.Tilt.P0;
                float want = -Mathf.Atan2(tt.y, new Vector2(tt.x, tt.z).magnitude) * Mathf.Rad2Deg;
                want = ballista ? Mathf.Clamp(want, -70f, 15f) : Mathf.Clamp(want, -15f, 10f);
                l.Pitch = Mathf.MoveTowards(l.Pitch, want, 120f * dt);
            }
            else if (ballista && l.Haul != null) l.Pitch = Mathf.MoveTowards(l.Pitch, SkyPitch, 30f * dt);   // idle: watching the sky
            l.Kick = Mathf.MoveTowards(l.Kick, 0f, dt / 0.2f);
            Turn(l.Turn, Ry(l.Yaw));
            Turn(l.Tilt, Rx(l.Pitch + 4f * l.Kick));

            // The reload, the sim's own (0 just shot, 1 ready): a fresh bolt or harpoon laid on, then the cord wound back.
            float r01 = FeelHooks.Reload(l.Id);
            float pull = l.Pull * Smooth((r01 - 0.2f) / 0.6f);

            // The harpoon's line runs from the eye to its own harpoon while that flies (the sim's shot from this pier),
            // then the reel winds it home in about a second.
            float before = l.Out;
            bool flying = false;
            if (l.Rope && l.Line != null)
            {
                var shots = FeelHooks.Shots;
                for (int i = 0; i < shots.Count; i++)
                {
                    if (shots[i].SourceId != l.Id) continue;
                    float d = Mathf.Max(0f, Vector3.Distance(l.Line.T.position, shots[i].Pos) - LineRest);
                    l.Out = Mathf.Lerp(l.Out, d, 1f - Mathf.Exp(-20f * dt));   // the sim's shots move by ticks: ease between them
                    l.Reach = Mathf.Max(l.Reach, l.Out);
                    flying = true;
                    break;
                }
            }
            if (!flying) l.Out = Mathf.MoveTowards(l.Out, 0f, Mathf.Max(1f, l.Reach) * dt);
            if (!flying && l.Out <= 0f && now - l.ShotAt > 0.5f) { l.Rope = false; l.Reach = 0f; }
            if (l.Out > 0f) pull = 0f;
            DrawBow(l.Bow, pull);
            // The winch winds the hauling rope in as the claw comes back; on the shot both spring back with the cord.
            if (l.Haul != null) l.Haul.T.localScale = new Vector3(l.Haul.S0.x, l.Haul.S0.y, l.Haul.S0.z * (HaulRest - pull) / HaulRest);
            if (l.Winch != null) Turn(l.Winch, Rx(-pull / WinchRadius * Mathf.Rad2Deg));
            if (l.Line != null)
            {
                float k = l.Out > 0f ? (LineRest + l.Out) / LineRest : (LineRest - pull) / LineRest;
                l.Line.T.localScale = new Vector3(l.Line.S0.x, l.Line.S0.y, l.Line.S0.z * k);
            }
            if (l.Reel != null)
            {
                l.ReelAngle += (l.Out - before) / ReelRadius * Mathf.Rad2Deg;
                Turn(l.Reel, Rx(l.ReelAngle));
            }
            if (l.Shot != null) Show(l.Shot.T, r01 > 0.15f && l.Out <= 0f && !l.Rope);
        }

        // ---- the bow, shared by the archer, the ballista and the harpoon gun

        static Bow MakeBow(Part limbA, Part limbB, Part cordA, Part cordB, Part nock, Vector3 axis)
        {
            if (limbA == null || limbB == null || cordA == null || cordB == null || nock == null) return null;
            var b = new Bow { LimbA = limbA, LimbB = limbB, CordA = cordA, CordB = cordB, Nock = nock, Axis = axis };
            b.Half = (nock.P0 - Tip(limbA, cordA, axis, 0f)).magnitude;
            b.SignA = Sign(limbA, cordA, axis, nock.P0);
            b.SignB = Sign(limbB, cordB, axis, nock.P0);
            b.RestA = CordVector(limbA, limbA.R0, cordA, nock.P0); b.RestB = CordVector(limbB, limbB.R0, cordB, nock.P0);
            b.AlongA = Along(cordA, b.RestA); b.AlongB = Along(cordB, b.RestB);
            return b;
        }

        // A limb's tip (where its cord is tied), in the limb's parent's space, bent by deg about the bow's axis.
        static Vector3 Tip(Part limb, Part cord, Vector3 axis, float deg) => limb.P0 + limb.R0 * Quaternion.AngleAxis(deg, axis) * cord.P0;

        // Which way a limb bends: the way that brings its tip toward a nock pulled back a little.
        static float Sign(Part limb, Part cord, Vector3 axis, Vector3 nock)
        {
            var pulled = nock + Vector3.back * 0.05f;
            return (pulled - Tip(limb, cord, axis, 2f)).sqrMagnitude < (pulled - Tip(limb, cord, axis, -2f)).sqrMagnitude ? 1f : -1f;
        }

        // From a cord's tie to the nock, in the limb's space, the limb turned by rot.
        static Vector3 CordVector(Part limb, Quaternion rot, Part cord, Vector3 nock) => Quaternion.Inverse(rot) * (nock - limb.P0) - cord.P0;

        static Vector3 Along(Part cord, Vector3 rest)
        {
            var a = Quaternion.Inverse(cord.R0) * rest.normalized;
            return new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z));
        }

        static void DrawBow(Bow b, float pull)
        {
            if (b == null) return;
            var nock = b.Nock.P0 + Vector3.back * pull;
            b.Nock.T.localPosition = nock;
            Bend(b, b.LimbA, b.CordA, b.SignA, b.RestA, b.AlongA, nock);
            Bend(b, b.LimbB, b.CordB, b.SignB, b.RestB, b.AlongB, nock);
        }

        static void Bend(Bow b, Part limb, Part cord, float sign, Vector3 rest, Vector3 along, Vector3 nock)
        {
            float deg = 0f;
            while (deg < 40f && (nock - Tip(limb, cord, b.Axis, sign * deg)).magnitude > b.Half) deg += 0.25f;
            var rot = limb.R0 * Quaternion.AngleAxis(sign * deg, b.Axis);
            limb.T.localRotation = rot;
            var nowV = CordVector(limb, rot, cord, nock);
            cord.T.localRotation = Quaternion.FromToRotation(rest, nowV) * cord.R0;
            float ratio = rest.sqrMagnitude > 1e-8f ? nowV.magnitude / rest.magnitude : 1f;
            cord.T.localScale = cord.S0 + Vector3.Scale(cord.S0, along) * (ratio - 1f);
        }
    }
}
