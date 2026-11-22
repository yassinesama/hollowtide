using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The hero on screen: one real animated model (his own since 21 Nov, the look table's "hero" row; the Barbarian before),
    // placed between the last two ticks, walking or standing as the snapshot says, the axe out with the sword and away with
    // the bow, a column of carried items on his back that sways as he walks, and the aura ring on
    // the ground at night (towers inside fire faster).
    public sealed class HeroLook
    {
        // His height on screen, in units of the hero scale; the column on his back is placed in shares of it.
        public const float Height = 2.4f;
        // The rig's hand slot nodes (handslot.r, handslot.l): what hangs there is a weapon, not his body.
        const string HandSlot = "handslot";
        readonly Transform root, model;
        public Transform Root => root;
        public Transform Model => model;
        // The clip he plays now (the parade check reads the legs clip by target angle, 12 Nov).
        public string Playing => playing;
        // The ring under him goes right after the ground and before his body, so it never paints over his legs (11 Nov).
        const int RingQueue = 2001, BodyQueue = WorldKit.BodyQueue;
        readonly Animation anim;
        // Found or made by the constructor's helpers (FindParts, MakePick, MakeFullSign), so not readonly.
        GameObject axe, bigAxe, sword, bow, pick;
        Transform hand, chest;
        Vector3 chestRest;
        Quaternion chestRestTurn = Quaternion.identity, columnTurn = Quaternion.identity, columnLocal = Quaternion.identity;
        // Frozen for the proof pictures (Freeze): the clip held still, his turn and lean kept, until Unfreeze.
        bool frozen; float frozenSpeed, columnBack;
        readonly TextMesh fullSign;
        float cheerUntil, signUntil;
        AnimationState upper;
        bool upperOn, bowOnlyInUse;
        int swing;
        // A sword swing from the sim (MeleeSwing, 11 Nov night): one slice played whole, turned to the aim, the sword in hand.
        float swungUntil = -9f, swungAim; bool swungDown;
        public void Swung(float aimDegrees)
        {
            swungUntil = Time.time + 0.55f; swungAim = aimDegrees; swungDown = !swungDown;
            playing = null;
            var c = swungDown ? Clips.SliceDown : Clips.SliceAcross;
            if (anim != null && anim[c] != null) anim[c].time = 0f;   // from the start, even if the same slice still plays
        }
        // A node by its sim id, and the one he last gathered from (set by the world on HeroGathered, 0 none).
        public static System.Func<int, (string kind, Vector2 pos)?> NodeById;
        public int WorkNode;
        readonly Transform aura, marker;
        readonly Material auraMat;
        readonly float scale;
        readonly List<InstancedBatch> stackBatches = new List<InstancedBatch>();
        string playing = "";
        float movedAt = -9f;
        float phase, sway, lean;

        // Where the hero is drawn this frame (blended between ticks). Anything attached to him reads this.
        public Vector3 Position => root.position;
        // The way he faces (degrees around the vertical).
        public float Yaw => root.eulerAngles.y;

        // The clips: the check that they are there, which loop, and the upper body copy of the bow clip.
        void SetUpClips(GameObject go, string modelName)
        {
            // 21 Nov: his own model came in imported with no animation at all, and he stood still with no word in the log.
            if (anim == null) { Debug.LogError($"hero model {modelName} has no Animation: import it as Legacy with its animations (animationType 1, importAnimation 1 in its .fbx.meta)"); return; }
            foreach (var n in Clips.Hero) if (anim[n] == null) Debug.LogError("hero model has no clip " + n);
            // The walks loop. Every action repeats while it lasts, except the cheer, as two copies of itself played once each, the
            // next blended in from its start as the last one ends (Seam).
            foreach (var n in new[] { Clips.Idle, Clips.WalkA, Clips.RunA })
                if (anim[n] != null) anim[n].wrapMode = WrapMode.Loop;
            foreach (var n in Repeats)
                if (anim[n] != null) { anim[n].wrapMode = WrapMode.ClampForever; anim.AddClip(anim[n].clip, n + Twin); anim[n + Twin].wrapMode = WrapMode.ClampForever; }
            // Shooting while walking: a copy of the bow clip on a second layer, limited to the upper
            // body (the spine and everything under it), so the legs keep walking while the arms shoot.
            if (anim[Clips.Shoot2H] == null) return;
            Transform spine = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (spine == null && t.name.ToLowerInvariant().Contains("spine")) spine = t;
            if (spine == null) return;
            foreach (var name in new[] { UpperShoot, UpperShoot + Twin })
            {
                anim.AddClip(anim[Clips.Shoot2H].clip, name);
                var u = anim[name];
                u.layer = 1;
                u.wrapMode = WrapMode.ClampForever;
                u.AddMixingTransform(spine, true);
                u.speed = ShootSpeed();
            }
            upper = anim[UpperShoot];
        }

        // Repeats without a snap (21 Nov, the sinking scene: each new bow shot jumped from the clip's last pose to its first in one
        // frame, his chest's twist with it, and the stack turning with his chest swung 1.5 m at the top of a 3.5 m column): an action
        // that repeats is two copies of its clip, each played once; as one ends the other starts from its beginning, blended in over
        // SeamSeconds, so his arm draws back as an arm would. The same for the upper body's shot while walking.
        const string Twin = " again", UpperShoot = "upper_shoot";
        const float SeamSeconds = 0.15f;
        static readonly string[] Repeats = { Clips.Interact, Clips.Chop2H, Clips.Chop1H, Clips.Shoot2H, Clips.SliceAcross, Clips.SliceDown };
        string live;   // the copy of the playing clip that plays now: playing, or playing + Twin
        static bool Ending(AnimationState s) => s.length > 0f && s.time >= s.length - SeamSeconds * Mathf.Abs(s.speed);
        void Seam()
        {
            if (anim == null || playing == null || live == null || anim[playing + Twin] == null) return;
            var now = anim[live];
            if (now != null && Ending(now))
            {
                var next = anim[live == playing ? playing + Twin : playing];
                next.time = 0f; next.speed = now.speed;
                anim.CrossFade(next.name, SeamSeconds);
                live = next.name;
            }
            if (upperOn && Ending(upper))
            {
                var next = anim[upper.name == UpperShoot ? UpperShoot + Twin : UpperShoot];
                next.time = 0f; next.speed = upper.speed;
                anim.Blend(next.name, 1f, SeamSeconds);
                anim.Blend(upper.name, 0f, SeamSeconds);
                upper = next;
            }
        }

        // His chest is the chest bone his body is skinned to (22 Nov, the sinking scene: a point held 100% by "the chest" moved 7 cm
        // against the chest found by name among all his parts, so the stack stood against another one). One log line when they differ.
        void BodyChest(GameObject go)
        {
            foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (sk.bones == null) continue;
                foreach (var b in sk.bones)
                    if (b != null && b.name == "chest")
                    {
                        if (b != chest) Debug.Log($"hero: the chest his body is skinned to ({sk.name}, {b.GetInstanceID()}) is not the one found by name ({(chest != null ? chest.GetInstanceID() + " under " + chest.parent?.name : "none")}); the skinned one is used");
                        else Debug.Log($"hero: one chest, the one his body {sk.name} is skinned to");
                        chest = b;
                        return;
                    }
            }
        }

        // The parts the hand table names, found by node name; the row's hide list switched off.
        void FindParts(GameObject go, LookTable.UnitRow row)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (row != null && System.Array.IndexOf(row.Hide, t.name) >= 0) t.gameObject.SetActive(false);
                if (t.name == "1H_Axe") axe = t.gameObject;
                if (t.name == "2H_Axe") bigAxe = t.gameObject;
                if (t.name == "1H_Sword") sword = t.gameObject;
                if (t.name == "2H_Crossbow") bow = t.gameObject;
                if (t.name == "handslot.r") hand = t;
                if (t.name == "chest") chest = t;
                if (t.name == "neck" || t.name == "head") steady.Add(t);
            }
        }

        // Where his chest sits standing (the idle clip's first frame), in his own frame: the column follows the chest's move and
        // turn away from it (21 Nov, art: placed from his feet, the run's forward lean opened a third of a metre at his shoulders).
        void RecordChestRest()
        {
            if (chest == null || anim == null || anim[Clips.Idle] == null) return;
            anim[Clips.Idle].clip.SampleAnimation(anim.gameObject, 0f);
            chestRest = root.InverseTransformPoint(chest.position);
            chestRestTurn = Quaternion.Inverse(root.rotation) * chest.rotation;
        }

        // No pick in the rig: a stick with a bent head, made here, in the right hand (kept, design 11 Nov: an axe on a rock reads wrong).
        static GameObject MakePick(Transform hand)
        {
            var pick = new GameObject("pick");
            pick.transform.SetParent(hand, false);
            var wood = WorldKit.Toon(new Color(0.45f, 0.3f, 0.18f));
            var iron = WorldKit.Toon(new Color(0.55f, 0.56f, 0.6f));
            WorldKit.Box(pick.transform, hand.position, hand.rotation, new Vector3(0.05f, 0.5f, 0.05f), wood);
            WorldKit.Box(pick.transform, hand.position + hand.up * 0.25f, hand.rotation, new Vector3(0.32f, 0.06f, 0.06f), iron);
            pick.SetActive(false);
            return pick;
        }

        // The "full" sign over his head when a column fills.
        static TextMesh MakeFullSign(Transform root)
        {
            var signGo = new GameObject("full sign");
            signGo.transform.SetParent(root, false);
            signGo.transform.localPosition = Vector3.up * 3.4f;
            var sign = signGo.AddComponent<TextMesh>();
            sign.text = "FULL";
            sign.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            signGo.GetComponent<MeshRenderer>().sharedMaterial = sign.font.material;
            sign.fontSize = 48; sign.characterSize = 0.06f; sign.anchor = TextAnchor.MiddleCenter;
            sign.color = new Color(1f, 0.85f, 0.3f);
            signGo.SetActive(false);
            return sign;
        }

        public HeroLook(Transform parent, float scale)
        {
            this.scale = scale;
            root = new GameObject("hero").transform;
            root.SetParent(parent, false);
            var row = LookTable.Hero;
            bowOnlyInUse = row != null && row.BowOnlyInUse;
            var tex = row?.Texture != null ? Resources.Load<Texture2D>(row.Texture) : null;
            // Measured on his body only: the weapons in the hand slots (the double axe is 1.65 long) stay out of the height.
            var go = WorldKit.Model(root, row?.Model ?? "hero with no look row", tex, row?.Tint ?? Color.white, Height * scale, true, skipUnder: HandSlot);
            // 21 Nov: his own model first came in 6 times too small (the file said centimetres). One line says how big he came
            // out and how much he was scaled to get there, so a model with the wrong units shows in the log, not only in pictures.
            Debug.Log($"hero: model {row?.Model} drawn {WorldKit.Bounds(go.transform, HandSlot).size.y:0.00} m tall (asked {Height * scale:0.00}), scaled by {go.transform.localScale.x:0.####}");
            foreach (var r in go.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) WorldKit.BodySnow(m);   // winter: snow patches on his shoulders and head (13 Nov)
            // Behind a cliff he stays seen (11 Nov): each part drawn once more as a flat gold silhouette where terrain hides it.
            var seen = WorldKit.SilhouetteFirst(WorldKit.HeroSeen);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new List<Material>(r.sharedMaterials) { seen };
                r.sharedMaterials = mats.ToArray();
            }
            model = go.transform;
            BodyPicks.Hero = () => model != null && model.gameObject.activeInHierarchy ? BodyPicks.Of(model) : null;   // a click on his body selects him (11 Nov)
            // His crossbow: the model's own "2H_Crossbow" as drawn when it has one (21 Nov, the art session's), else a copy of
            // the pack's, sized to his height.
            UnitLook.AttachCrossbow(go.transform, Height * scale);
            anim = go.GetComponentInChildren<Animation>();
            SetUpClips(go, row?.Model);
            FindParts(go, row);
            BodyChest(go);
            RecordChestRest();
            if (hand != null) pick = MakePick(hand);
            // The 2H axe and the sword are the pack's own (Yassine, 11 Nov: "he should have an axe or sword"); the fbx imports its
            // spare weapons with the renderer off, so they are switched on here.
            // Barbarian.fbx has no sword (12 Nov, "hands empty" in sword mode): his melee weapon is the pack's 1H axe.
            if (sword == null) sword = axe;
            foreach (var part in new[] { bigAxe, sword })
                if (part != null) foreach (var r in part.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            fullSign = MakeFullSign(root);
            // Normal depth test (11 Nov evening: drawn over everything it tinted the enemies standing in it yellow); lifted a
            // little so the ground does not cut it on a slope.
            auraMat = WorldKit.Flat(new Color(1f, 0.85f, 0.35f, 0f));
            auraMat.renderQueue = RingQueue;
            // 18 Nov (Yassine: only a circle line, nothing inside): a thin ring, radius 1 (scaled to the range), 8 cm wide at radius 9.
            var ringGo = new GameObject("hero range ring"); ringGo.transform.SetParent(root, false); ringGo.transform.position = root.position + Vector3.up * 0.06f;
            ringGo.AddComponent<MeshFilter>().sharedMesh = RingMesh(0.991f, 1f, 96);
            ringGo.AddComponent<MeshRenderer>().sharedMaterial = auraMat;
            aura = ringGo.transform;
            // A round marker on the ground under him, a child of the same object the body moves with,
            // so it can never lag or shake against the body.
            var ringMat = WorldKit.Flat(new Color(1f, 0.85f, 0.3f, 0.55f));
            ringMat.renderQueue = RingQueue;
            marker = WorldKit.Box(root, root.position + Vector3.up * 0.1f, Quaternion.identity, new Vector3(1.6f, 0.01f, 1.6f), ringMat, PrimitiveType.Cylinder).transform;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && m != seen && m.renderQueue < BodyQueue) m.renderQueue = BodyQueue;
            WorldKit.Box(marker, marker.position + Vector3.up * 0.005f, Quaternion.identity, new Vector3(0.82f, 1f, 0.82f), WorldKit.Flat(new Color(0.3f, 0.5f, 0.2f, 1f)), PrimitiveType.Cylinder);
        }

        static Mesh RingMesh(float inner, float outer, int steps)
        {
            var v = new Vector3[steps * 2]; var t = new int[steps * 6];
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * inner; v[i * 2 + 1] = d * outer;
                int n = (i + 1) % steps;
                t[i * 6] = i * 2; t[i * 6 + 1] = n * 2; t[i * 6 + 2] = i * 2 + 1; t[i * 6 + 3] = i * 2 + 1; t[i * 6 + 4] = n * 2; t[i * 6 + 5] = n * 2 + 1;
            }
            var m = new Mesh { name = "hero range ring", vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        void Face(float dx, float dy)
        {
            if (dx * dx + dy * dy < 0.01f) return;
            root.rotation = Quaternion.Slerp(root.rotation, WorldKit.Facing(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg), 0.25f);
        }

        void Play(string clip, float speed = 1f)
        {
            if (anim == null || clip == playing || anim[clip] == null) return;
            playing = clip; live = clip;
            anim[clip].speed = speed;
            if (anim[clip].wrapMode == WrapMode.ClampForever) anim[clip].time = 0f;   // a repeated action starts from its beginning
            anim.CrossFade(clip, 0.2f);
        }

        // For proof pictures (Parade's HeroAround): his pose held still, so the four sides show one moment, not four. The paused
        // game alone does not do it: clips run on, and after a short still spell he stops walking and drops his lean.
        // atWeaponTop: held instead at the moment of the clip when the weapon in his hand is highest (21 Nov, art: the swing
        // pictures caught the axe hanging at his side).
        public void Freeze(bool atWeaponTop = false)
        {
            if (frozen || anim == null || playing == null || anim[live ?? playing] == null) return;
            var state = anim[live ?? playing];
            float at = state.normalizedTime % 1f;
            anim.Play(state.name);   // no cross fade left: one clip, one pose
            frozenSpeed = state.speed; state.speed = 0f;
            if (upperOn) upper.speed = 0f;
            var weapon = atWeaponTop ? InHand() : null;
            if (weapon != null)
            {
                float best = float.MinValue;
                for (int i = 0; i < 40; i++)
                {
                    state.normalizedTime = i / 40f; anim.Sample();
                    float top = WorldKit.Bounds(weapon.transform).max.y;
                    if (top > best) { best = top; at = i / 40f; }
                }
            }
            state.normalizedTime = at; anim.Sample();
            frozen = true;
            // The proof's measure of the column (21 Nov, art: the pictures read 0.8 m where 0.34 was meant): how far its base
            // stands behind his chest bone, along his facing, in metres. Only with a column on his back (with none, the first
            // freezes logged 0.00).
            if (chest != null && !float.IsNaN(columnBack))
                Debug.Log($"hero: clip {playing}, column base {columnBack:0.00} m behind his chest bone (his back measured at {columnOff:0.00})");
        }

        public void Unfreeze()
        {
            if (!frozen) return;
            frozen = false;
            if (playing != null && anim[live ?? playing] != null) anim[live ?? playing].speed = frozenSpeed;
            if (upperOn) upper.speed = ShootSpeed();
        }

        GameObject InHand()
        {
            foreach (var w in new[] { bigAxe, sword, axe, pick, bow }) if (w != null && w.activeInHierarchy) return w;
            return null;
        }

        // Set by MainBoot to shift-ui's HeroRingOn: the ring shows while nothing else is selected.
        public static System.Func<bool> RingOn;

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha, BeltRenderer looks)
        {
            bool ring = RingOn == null || RingOn();
            if (marker.gameObject.activeSelf != ring) marker.gameObject.SetActive(ring);
            float x = Mathf.Lerp(prev.HeroX, cur.HeroX, alpha), y = Mathf.Lerp(prev.HeroY, cur.HeroY, alpha);
            bool dead = cur.HeroState == RenderSnapshot.HeroDead;
            root.gameObject.SetActive(!dead);
            if (dead) return;
            PlaceOnGround(x, y);
            if (frozen) { StackLater(cur, looks); return; }
            var (walking, aiming, legsClip) = Legs(prev, cur, alpha);
            bool loaded = cur.HeroStackCountA + cur.HeroStackCountB > 0;
            // Each state its clip and what is in his hand (VFX brief 4): the overhead axe chop at a
            // tree, a low pick swing at a rock, the bow (the crossbow for now) or the sword when he
            // fights, interact when he loads or unloads, a cheer when a column fills.
            string clip; float speed = 1f;
            bool chop = false, mine = false, shoot = false;
            int st = cur.HeroState;
            bool swinging = Time.time < swungUntil;
            if (swinging)
            {
                clip = swungDown ? Clips.SliceDown : Clips.SliceAcross; speed = 1.4f;
                root.rotation = Quaternion.Slerp(root.rotation, WorldKit.Facing(swungAim), 0.5f);
            }
            else if (Time.time < cheerUntil && !walking) clip = Clips.Cheer;
            else if (walking) { clip = legsClip ?? (loaded ? Clips.WalkA : Clips.RunA); speed = legsClip != null ? 1f : loaded ? 1.3f : 1f; }
            else if (st == 2) { clip = GatherClip(cur, out chop); mine = !chop; }
            else if (st == 3 || st == 4) clip = Clips.Interact;
            else if (st == 5) { shoot = true; clip = FightClip(cur, aiming, out speed); }
            else clip = Clips.Idle;
            Play(clip, speed);
            Seam();
            HandsAndSign(cur, walking, swinging, chop, mine, shoot || aiming);

            // Lean forward under a load, and sway the column with the steps.
            float dt = Time.deltaTime;
            lean = Mathf.Lerp(lean, loaded && walking ? 4f + (cur.HeroStackCountA + cur.HeroStackCountB) * 0.5f : 0f, 1f - Mathf.Exp(-6f * dt));
            model.localRotation = Quaternion.Euler(lean, 0, 0);
            sway = Mathf.Lerp(sway, walking ? 1f : 0.15f, 1f - Mathf.Exp(-5f * dt));
            phase += dt * (walking ? 9f : 2f);
            StackLater(cur, looks);

            AuraRing(cur, dt);
        }

        // Gathering: the axe chop at a tree, else the pick at a rock, turned to the node.
        string GatherClip(RenderSnapshot cur, out bool chop)
        {
            // The node the sim says he is sent to gather (State.Hero.TaskNode, sim a08df40, from the order on), else the one he
            // last took an item from (HeroGathered). No nearest-node guess any more (the sweep of 12 Nov: he swung the previous
            // node's tool for the first seconds at a new one; the parade once saw him mine stone with the axe beside a tree).
            int nodeId = cur.HeroTaskNode != 0 ? cur.HeroTaskNode : WorkNode;
            var node = nodeId != 0 ? NodeById?.Invoke(nodeId) : null;
            chop = node == null || LookTable.NodeTool(node.Value.kind) == "chop";
            if (node != null) Face(node.Value.pos.x - cur.HeroX, node.Value.pos.y - cur.HeroY);
            return chop ? Clips.Chop2H : Clips.Chop1H;
        }

        // Fighting: the slices with the axe out, else the bow, turned to his facing when he has no target.
        string FightClip(RenderSnapshot cur, bool aiming, out float speed)
        {
            if (!aiming) root.rotation = Quaternion.Slerp(root.rotation, WorldKit.Facing(cur.HeroFacing), 0.3f);
            if (cur.HeroWeapon != 1) { speed = ShootSpeed(); return Clips.Shoot2H; }
            speed = 1.2f;
            return (swing++ / 60) % 2 == 0 ? Clips.SliceAcross : Clips.SliceDown;
        }

        // Where he stands, with his ring and aura lying on the ground's slope.
        void PlaceOnGround(float x, float y)
        {
            root.position = WorldKit.ToWorld(x, y);
            // The ring and aura lie on the ground's slope (11 Nov night: on a ramp half the flat ring sank into it).
            float gx = Ground.At(x + 0.5f, y) - Ground.At(x - 0.5f, y), gz = Ground.At(x, y + 0.5f) - Ground.At(x, y - 0.5f);
            if (Mathf.Abs(gx) > 1.5f) gx = 0f;   // a cliff edge beside him, not a slope
            if (Mathf.Abs(gz) > 1.5f) gz = 0f;
            var tilt = Quaternion.FromToRotation(Vector3.up, new Vector3(-gx, 1f, -gz).normalized);
            if (marker != null) marker.rotation = tilt;
            if (aura != null) aura.rotation = tilt;
        }

        // His legs: walking only while the sim moves him, the body turned to his target when he has one, and the leg clip for that.
        (bool walking, bool aiming, string legsClip) Legs(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            // Walking only while the sim really moves him (11 Nov: he walked on the spot): at least UnitLook.MoveStep in a tick,
            // held UnitLook.WalkHold seconds so one still tick does not flicker to idle. Before, any 0.1 mm nudge counted.
            float mdx = cur.HeroX - prev.HeroX, mdy = cur.HeroY - prev.HeroY;
            if (mdx * mdx + mdy * mdy > UnitLook.MoveStep * UnitLook.MoveStep) movedAt = Time.time;
            bool walking = cur.HeroState == RenderSnapshot.HeroWalking && Time.time - movedAt < UnitLook.WalkHold;
            // The weapon faces the target, the legs the walk (12 Nov, feel's AimLegs): with a target (sim AimId) the root and the
            // leg clip come from AimLegs; without one he faces his walk as before. Not with the axe out (melee turns to its swing).
            Vector3 aimAt = default;
            bool aiming = cur.HeroAimId != 0 && cur.HeroWeapon != 1 && FeelHooks.EnemyPoint(cur, cur.HeroAimId, out aimAt);
            string legsClip = null;
            if (aiming || walking)
            {
                bool hasMove = cur.HeroMoveX * cur.HeroMoveX + cur.HeroMoveY * cur.HeroMoveY > 0.01f;
                float moveYaw = hasMove ? AimLegs.YawOf(new Vector3(cur.HeroMoveX, 0f, cur.HeroMoveY)) : AimLegs.FromSim(Mathf.LerpAngle(prev.HeroFacing, cur.HeroFacing, alpha));
                float aimYaw = aiming ? AimLegs.YawOf(aimAt - root.position) : 0f;
                var legs = AimLegs.Pick(cur.HeroId, walking, moveYaw, aiming, aimYaw, Time.deltaTime, out float rootYaw);
                root.rotation = Quaternion.Euler(0f, rootYaw, 0f);
                if (walking) legsClip = AimLegs.Clip(legs);
            }
            return (walking, aiming, legsClip);
        }

        // What is in his hands for what he does (axe, pick, sword, bow), the arms shooting over a walk, and the sign over a full column.
        void HandsAndSign(RenderSnapshot cur, bool walking, bool swinging, bool chop, bool mine, bool shoot)
        {
            // Walking and shooting at once: the arms shoot over the walk, the bow out.
            bool walkShoot = walking && cur.HeroShooting && cur.HeroWeapon != 1 && upper != null;
            if (walkShoot != upperOn)
            {
                upperOn = walkShoot;
                if (walkShoot) { upper.time = 0f; anim.Blend(upper.name, 1f, 0.1f); }
                else { anim.Blend(UpperShoot, 0f, 0.15f); anim.Blend(UpperShoot + Twin, 0f, 0.15f); }
            }
            if (walkShoot) shoot = true;
            bool swordOut = (cur.HeroWeapon == 1 || swinging) && !chop && !mine;
            if (axe != null && axe != sword) axe.SetActive(false);
            if (bigAxe != null) bigAxe.SetActive(chop);
            if (pick != null) pick.SetActive(mine);
            if (sword != null) sword.SetActive(swordOut);
            // The bow is out whenever it is his weapon (design, 11 Nov: he wants to see the hero carrying it), not only while shooting.
            // Barbarian.fbx has no bow node, so this is null today and feel's SharedBow (on FeelHooks.HeroMade) draws it.
            // Put away while he chops or mines (Yassine, 11 Nov: "He is mining with the bow now").
            // A row with "bowOnlyInUse" keeps it put away unless he shoots, aims or reloads (21 Nov, the art session: his big
            // crossbow hanging from his hand reached the ground while he ran).
            if (bow != null) bow.SetActive(cur.HeroWeapon != 1 && !chop && !mine && !swinging && (shoot || !bowOnlyInUse));
            if (fullSign != null)
            {
                bool showSign = Time.time < signUntil;
                if (fullSign.gameObject.activeSelf != showSign) fullSign.gameObject.SetActive(showSign);
                var cam = Camera.main;
                if (showSign && cam != null) fullSign.transform.rotation = cam.transform.rotation;
            }
        }

        // The aura ring round him, a thin line all day, as wide as the sim says his aura is.
        void AuraRing(RenderSnapshot cur, float dt)
        {
            // The aura ring, shown at dusk and night when where he stands matters.
            float show = cur.Phase == 0 ? 0.35f : 0.55f;   // a thin line now, so it can be seen all day (it was a faint filled disc at night only)
            var c = auraMat.GetColor("_BaseColor");
            c.a = Mathf.MoveTowards(c.a, show, dt * 0.5f);
            auraMat.SetColor("_BaseColor", c);
            float ringR = cur.HeroAuraRadius > 0f ? cur.HeroAuraRadius : cur.AuraRadius;   // sim 7bdecaac: aura and bow the same (content 12 m); the Longbow grows it
            aura.localScale = new Vector3(ringR, 1f, ringR);   // the ring mesh is radius 1
        }

        // Items hop on and off one by one, like the proof's carry: each HeroLoaded flies from where it
        // came from (the node, the storehouse) onto the top of its column, each HeroUnloaded flies
        // from the top of the column to where it goes. A column hides the items still in the air.
        struct Flyer { public int Item; public Vector3 From, To; public float T; public bool Incoming; }
        readonly List<Flyer> flyers = new List<Flyer>();
        readonly Vector3[] landing = new Vector3[64], top = new Vector3[64];
        static HeroLook current;
        static bool hooked;
        const float FlightSeconds = 0.35f, Gap = 0.09f;

        void Hook()
        {
            current = this;
            if (hooked) return;
            hooked = true;
            FeelHooks.HeroLoaded += (item, id, from, to) => current?.Fly(item, from + Vector3.up * 0.6f, true);
            FeelHooks.HeroUnloaded += (item, id, from, to) => current?.Fly(item, to + Vector3.up * 0.8f, false);
            // A column filled: cheer for 0.8 s, and the "full" sign over his head for 1.5 s.
            FeelHooks.HeroStackFull += item => { if (current == null) return; current.cheerUntil = Time.time + 0.8f; current.signUntil = Time.time + 1.5f; };
        }

        void Fly(string item, Vector3 there, bool incoming)
        {
            int k = -1;
            var names = FeelHooks.itemNames;
            if (names != null) for (int i = 0; i < names.Count; i++) if (names[i] == item) k = i;
            if (k < 0 || k >= landing.Length) return;
            // One after the other: each waits for the ones of its kind already queued.
            int queued = 0;
            foreach (var f in flyers) if (f.Item == k && f.Incoming == incoming) queued++;
            flyers.Add(new Flyer { Item = k, From = incoming ? there : top[k], To = there, T = -queued * Gap / FlightSeconds, Incoming = incoming });
        }

        // Two columns on his back, side by side, each one item kind, both swaying with his walk.
        // The bow fires 1.6 times a second (content f5a85c5): one draw and release fits in ShootCycle seconds, so the
        // hands keep up with the arrows (design, 11 Nov). Never slower than the clip as made.
        const float ShootCycle = 0.6f;
        float ShootSpeed() => anim != null && anim[Clips.Shoot2H] != null ? Mathf.Max(1f, anim[Clips.Shoot2H].length / ShootCycle) : 1f;

        // The stack is placed after the clips and feel's bow twist have posed him this frame (WorkLayer's LateUpdate, else MainBoot's,
        // calls AfterPoses): placed here, in
        // the frame's first step, it followed the pose of the frame before, a frame late on every quick move (21 Nov rerun: 16 cm
        // into his back after the 2H chop, 12 cm off it in the 1H slice, at the end of frame, where the sinking scene measures).
        // Every frame, drawn or not (21 Nov, build 21:22: the world skips its draw work on a frame it will not show, Show with it,
        // while his clips run on; the stack kept the frame before's place and the sinking scene, which reads every frame, saw it a
        // frame late against his body: the hood 4 cm in, the distance flipping), from the last snapshot Show was given.
        RenderSnapshot stackCur; BeltRenderer stackLooks; int stackFrame;
        void StackLater(RenderSnapshot cur, BeltRenderer looks)
        {
            if (current != this) Hook();
            stackCur = cur; stackLooks = looks; stackFrame = Time.frameCount;
        }
        // His neck and head turn from his chest at most HeadRate degrees a second, after every pose of the frame and before the stack
        // is placed against him (22 Nov, the sinking scene with his body measured where it is drawn: the one handed chop swings his
        // head and hood back 8.6 cm in one frame, faster than a head moves, and the stack on his back with it).
        const float HeadRate = 120f;
        readonly List<Transform> steady = new List<Transform>();
        readonly List<Quaternion> steadyHeld = new List<Quaternion>();
        void SteadyHead()
        {
            float dt = Time.deltaTime;
            bool snap = frozen || dt <= 0f || dt > 0.25f || steadyHeld.Count != steady.Count;
            if (steadyHeld.Count != steady.Count) { steadyHeld.Clear(); foreach (var t in steady) steadyHeld.Add(t != null ? t.localRotation : Quaternion.identity); }
            for (int i = 0; i < steady.Count; i++)
            {
                var t = steady[i];
                if (t == null) continue;
                var held = snap ? t.localRotation : Quaternion.RotateTowards(steadyHeld[i], t.localRotation, HeadRate * dt);
                t.localRotation = held;
                steadyHeld[i] = held;
            }
        }

        public static void AfterPoses()
        {
            var h = current;
            if (h == null || h.stackCur == null || h.root == null || !h.root.gameObject.activeInHierarchy) return;
            if (Time.frameCount - h.stackFrame > 8) return;   // the world stopped drawing him (the start menu): no stack either
            h.SteadyHead();
            h.DrawStack(h.stackCur, h.stackLooks);
            h.KeepArmsOff();
        }

        void DrawStack(RenderSnapshot cur, BeltRenderer looks)
        {
            if (current != this) Hook();
            while (stackBatches.Count < looks.Looks.Count) { var l = looks.Looks[stackBatches.Count]; stackBatches.Add(new InstancedBatch(l.Mesh, l.Material, true)); }
            foreach (var b in stackBatches) b.Clear();
            columnBack = float.NaN;   // set again by Column when a column is drawn this frame
            stackFront = float.NaN;
            stackDrawn.Clear();
            // The chest's turn away from standing (see Column).
            // Strapped: the column turns and tilts with his chest as it is (21 Nov, the sinking scene's frame by frame log: eased, it
            // trailed his chest on any quick move, and on a long frame, 0.2 s at a new bow shot, the lean caught up from 16 to 2
            // degrees at once, 1.4 m at the top of 18 items). columnLocal is the chest's turn from standing, seen from his feet.
            // Held for pictures too (Freeze): it swaps his blended pose for one clip's, and a column kept from before stood in the
            // old pose for that frame (21 Nov, build 20:54: 11 cm at the top, the hood 4 cm into a log, each on one frame).
            if (chest != null) columnLocal = Quaternion.Inverse(root.rotation) * chest.rotation * Quaternion.Inverse(chestRestTurn);
            columnTurn = root.rotation * columnLocal * Quaternion.Inverse(root.rotation);
            // Two kinds: the second column stands behind the first (along his facing), same item
            // size, ten high each (Yassine: the first must not shrink to make room).
            // How far behind his chest the columns stand: measured on his body as drawn this frame (see BackClear).
            // The first column is the first one with an item already on his back (21 Nov: with the wood all still flying in, the
            // stone stood a log's width off his back, a 6 cm gap at his head).
            bool aOn = cur.HeroStackItemA >= 0 && OnBack(cur.HeroStackItemA, cur.HeroStackCountA) > 0;
            // The column stands off his back by what his body needs at any place in it, filled or not, up past his head (21 Nov, the
            // sinking scene: measured over the items there, each log landing level with his hood moved every log on his back out 9 to
            // 12 cm in one frame; measured item by item, his hood came down over the lowest log, 3 cm into it).
            int places = Mathf.Max(ColumnPlaces, Mathf.Max(cur.HeroStackCountA, cur.HeroStackCountB)) + 1;
            bool hasA = cur.HeroStackItemA >= 0 && cur.HeroStackItemA < looks.Looks.Count, hasB = cur.HeroStackItemB >= 0 && cur.HeroStackItemB < looks.Looks.Count;
            if (hasA) BackClear(looks.Looks[cur.HeroStackItemA], places, ref offA);
            if (hasB) BackClear(looks.Looks[cur.HeroStackItemB], places, ref offB);
            KeepPoints();
            // The second column stands behind the first, a log's width further at the same height, and clear of his body too (21 Nov,
            // build 20:16: his right forearm, drawn back for the bow shot, went 15 cm into it; only the first was measured against him).
            if (aOn && hasA && hasB)
            {
                var la = looks.Looks[cur.HeroStackItemA].Size;
                float gap = Mathf.Max(la.x, Mathf.Max(la.y, la.z)) * 0.75f + 0.06f;
                float stepA = Step(looks.Looks[cur.HeroStackItemA]), stepB = Step(looks.Looks[cur.HeroStackItemB]);
                for (int i = 0; i < places; i++)
                {
                    int level = Mathf.Clamp(Mathf.RoundToInt(i * stepB / Mathf.Max(0.01f, stepA)), 0, places - 1);
                    offB[i] = Mathf.Max(offB[i], offA[level] + gap);
                }
            }
            columnOff = aOn && hasA ? offA[0] : hasB ? offB[0] : ColumnBehind * Height * scale;
            SayJump();
            if (hasA) Column(cur.HeroStackItemA, cur.HeroStackCountA, offA, aOn, looks, 0f);
            if (hasB) Column(cur.HeroStackItemB, cur.HeroStackCountB, offB, !aOn, looks, 0.7f);

            float dt = Time.deltaTime / FlightSeconds;
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                f.T += dt;
                if (f.T >= 1f || f.Item >= looks.Looks.Count) { flyers.RemoveAt(i); continue; }
                flyers[i] = f;
                if (f.T < 0f) continue;
                var look = looks.Looks[f.Item];
                var to = f.Incoming ? landing[f.Item] : f.To;
                var from = f.Incoming ? f.From : f.From;
                float t = f.T;
                var p = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(Mathf.PI * t) * 1.3f;
                stackBatches[f.Item].Add(Matrix4x4.TRS(p, Quaternion.Euler(0, t * 360f, t * 180f) * look.Turn, look.Scale * 0.75f));
            }
            foreach (var b in stackBatches) b.Draw();
        }

        // The items on his back this frame (not the ones flying to or from it), each with its placing and its mesh's own box:
        // read only, for the parade's sinking scene (21 Nov, shift-audit: the stack must touch his back, not sink in or float).
        readonly List<(Matrix4x4 place, Mesh mesh)> stackDrawn = new List<(Matrix4x4, Mesh)>();
        public void StackParts(List<(Matrix4x4 place, Mesh mesh)> into) { into.Clear(); into.AddRange(stackDrawn); }
        public void StackParts(List<(Matrix4x4 place, Bounds mesh)> into) { into.Clear(); foreach (var (p, m) in stackDrawn) into.Add((p, m.bounds)); }
        /// <summary>His body as posed now, every renderer (skinned ones baked), for measuring the stack against it.</summary>
        public void BodyParts(List<(Mesh mesh, Matrix4x4 place)> into) => EnemyPresence.PartsOf(root, into);

        public const float ColumnUp = 0.7f, ColumnBehind = 0.215f;
        const float ColumnShrink = 0.75f;
        float columnOff;

        // Where a place of his skeleton is drawn: his body is drawn at skinSize of his bones' size about the renderer's place (22 Nov:
        // the skin check measured 1.348; the stack placed from the chest bone itself drifted 7 to 9 cm against the drawn hood whenever
        // his chest moved away from his feet, in the chops and the slice). The identity until the check has run, or when it failed.
        float DrawnSize => skinTrusted && skinAt != null ? skinSize : 1f;
        Vector3 Drawn(Vector3 bone) => skinTrusted && skinAt != null ? skinAt.position + (bone - skinAt.position) * skinSize : bone;
        Transform skinAt;
        float stackFront = float.NaN, stackLow, stackHigh, stackAcross;
        // A point against his chest as drawn, in metres along the chest's own axes.
        Vector3 ChestLocal(Vector3 p) => Quaternion.Inverse(chest.rotation) * (p - Drawn(chest.position));

        // The column's line: where its base would stand with no gap, its up and his facing (the frame Column and BackClear share).
        (Vector3 origin, Vector3 up) ColumnLine()
        {
            var anchor = root.position;
            float lift = ColumnUp * Height * scale;
            var up = Vector3.up;
            if (chest != null)
            {
                anchor = Drawn(chest.position);
                lift -= (root.TransformPoint(chestRest).y - root.position.y) * DrawnSize;   // the chest's standing height above his feet, as drawn
                up = columnTurn * Vector3.up;
            }
            // Lifted along the chest's own up, so the column's foot is strapped to the chest like the rest of it (21 Nov, art's per frame
            // measure of the clips: his head and capelet hardly move against the chest; the chop's lean and the shot's twist move
            // the chest itself, and a foot lifted along the world's up slid against it, the measured clearance jumping 5 to 12 cm).
            return (anchor + up * lift, up);
        }

        // How far behind the column's line its items must stand to touch his back and not go into it (21 Nov, the sinking scene:
        // a fixed 0.215 of his height pressed the logs 16 cm into his fur collar and hood while he walked, and left 6 cm of air at
        // the start of the chop). Measured on his body as drawn this frame: every point of it level with the column (its height
        // along the column, within the item's width across) that sticks out furthest behind, plus the item's own depth in front
        // of its middle. Any item, any body, any clip; every skinned part of him counts (his body; a held model with no skin does not).
        readonly List<Vector3> backPoints = new List<Vector3>();
        Mesh backBake;
        Renderer[] bodyParts;
        float[] offA = new float[0], offB = new float[0];
        static float Step(BeltRenderer.ItemLook look) => Mathf.Min(look.Size.x, Mathf.Min(look.Size.y, look.Size.z)) * ColumnShrink + 0.03f;
        void BackClear(BeltRenderer.ItemLook look, int places, ref float[] into)
        {
            float fallback = ColumnBehind * Height * scale;
            if (into.Length < places) into = new float[places + 8];
            for (int i = 0; i < into.Length; i++) into[i] = float.MinValue;
            Measure(look, places, into);
            // One straight column: every place at the furthest any place needs; none touched: the fallback.
            float most = float.MinValue;
            for (int i = 0; i < into.Length; i++) most = Mathf.Max(most, into[i]);
            for (int i = 0; i < into.Length; i++) into[i] = most > float.MinValue ? most : fallback;
        }
        const int ColumnPlaces = 10;   // places measured even when empty: ten logs reach well above his head
        void Measure(BeltRenderer.ItemLook look, int count, float[] own)
        {
            if (look.Mesh == null || model == null) return;
            // The item as it lies on his back, in his own frame (x across, y up the column, z his facing): its front (towards his
            // back) at each height, in 1 cm rows, from its points (its box's corners when its mesh cannot be read).
            var shape = FrontOf(look);
            float step = Step(look);
            int n = Mathf.Max(1, count);
            var (origin, up) = ColumnLine();
            // Measured in the items' own frame: they turn with his chest (columnTurn), and the column stands off along his chest's
            // facing too (Column), so a twist to aim or a lean into a chop keeps them square to his back (21 Nov reruns: measured
            // square to his feet's facing, the bow shot put a log 16 cm into him and then, pushed along a facing his back no longer
            // had, 58 cm off him).
            var toItem = Quaternion.Inverse(columnTurn * root.rotation);
            if (bodyParts == null) bodyParts = model.GetComponentsInChildren<Renderer>(true);
            float deepest = float.MinValue;
            limitBy = null;
            foreach (var r in bodyParts)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Matrix4x4 place;
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null)
                {
                    if (SkinNow(sk, backPoints)) { place = Matrix4x4.identity; if (!skinChecked) CheckSkin(sk, backPoints); }
                    else
                    {
                        if (backBake == null) backBake = new Mesh { name = "hero back" };
                        sk.BakeMesh(backBake, true);
                        backBake.GetVertices(backPoints);
                        place = Matrix4x4.TRS(sk.transform.position, sk.transform.rotation, Vector3.one);
                    }
                    FillFaces(sk.sharedMesh, backPoints);
                }
                else continue;
                int pointIndex = -1;
                // Each point against his chest this frame, kept for the next (the log line says whether the point that set the
                // distance moved, or another point took over).
                if (chest != null && r == limitBy0)
                {
                    nowLocal.Clear();
                    foreach (var q in backPoints) nowLocal.Add(ChestLocal(place.MultiplyPoint3x4(q)));
                }
                var onArm = r is SkinnedMeshRenderer armSk ? ArmPoints(armSk) : null;
                foreach (var v in backPoints)
                {
                    pointIndex++;
                    if (onArm != null && OnArm(onArm, pointIndex, (SkinnedMeshRenderer)r)) continue;   // his arms do not move the stack
                    var d = place.MultiplyPoint3x4(v) - origin;
                    var dl = toItem * d;
                    if (Mathf.Abs(dl.x) > shape.across) continue;
                    float along = dl.y;
                    // Each item level with this point: the item's front at that height must stand behind it.
                    int first = Mathf.Max(0, Mathf.CeilToInt((along - shape.high) / step)), last = Mathf.Min(n - 1, Mathf.FloorToInt((along - shape.low) / step));
                    for (int i = first; i <= last; i++)
                    {
                        // The front at this height: the further of the two 1 cm rows around it (21 Nov: the row below alone missed
                        // 5 cm where the log's top curves away, his hood against the lowest log in the chop).
                        int row = Mathf.FloorToInt((along - i * step - shape.low) / FrontRow);
                        if (row < 0 || row >= shape.front.Length) continue;
                        float f = Mathf.Max(shape.front[row], row + 1 < shape.front.Length ? shape.front[row + 1] : float.MinValue);
                        if (f == float.MinValue) continue;
                        if (f - dl.z > own[i]) own[i] = f - dl.z;
                        if (f - dl.z > deepest) { deepest = f - dl.z; limitAt = place.MultiplyPoint3x4(v); limitBy = r; limitPoint = pointIndex; limitWas = pointIndex < lastLocal.Count && lastBy == r ? lastLocal[pointIndex] : new Vector3(float.NaN, 0, 0); }
                    }
                }
            }
        }
        const float FrontRow = 0.01f;
        // Only his torso, neck and head move the stack, as a load strapped to his back (22 Nov, design: his forearm swinging behind
        // him in the slices pushed the whole column out 20 cm and back; an arm stops at the load instead, KeepArmsOff). A point is
        // on an arm when most of its share is on bones that hang from his chest other than his neck and head.
        readonly Dictionary<Mesh, bool[]> armPoints = new Dictionary<Mesh, bool[]>();
        bool[] ArmPoints(SkinnedMeshRenderer sk)
        {
            var mesh = sk.sharedMesh;
            if (mesh == null || !mesh.isReadable || chest == null) return null;
            if (armPoints.TryGetValue(mesh, out var got)) return got;
            var bones = sk.bones;
            var arm = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++) arm[b] = IsArm(bones[b]);
            var weights = mesh.boneWeights;
            var flags = new bool[weights.Length];
            float Arm(int i, float w) => i < arm.Length && arm[i] ? w : 0f;
            for (int v = 0; v < weights.Length; v++)
            {
                var w = weights[v];
                flags[v] = Arm(w.boneIndex0, w.weight0) + Arm(w.boneIndex1, w.weight1) + Arm(w.boneIndex2, w.weight2) + Arm(w.boneIndex3, w.weight3) > 0.5f;
            }
            return armPoints[mesh] = flags;
        }
        bool IsArm(Transform b)
        {
            if (b == null || b == chest) return false;
            for (var t = b; t != null; t = t.parent)
            {
                var n = t.name.ToLowerInvariant();
                if (n.Contains("neck") || n.Contains("head")) return false;
                if (t.parent == chest) return true;
            }
            return false;
        }
        // A point added across a face is on an arm when two of its three corners are.
        bool OnArm(bool[] flags, int point, SkinnedMeshRenderer sk)
        {
            if (point < flags.Length) return flags[point];
            if (!faceFill.TryGetValue(sk.sharedMesh, out var fill)) return false;
            int s = point - flags.Length;
            if (s < 0 || s * 3 + 2 >= fill.corner.Length) return false;
            int n = 0;
            for (int c = 0; c < 3; c++) { int at = fill.corner[s * 3 + c]; if (at < flags.Length && flags[at]) n++; }
            return n >= 2;
        }

        // While he carries, his arms stop at the load: after his pose and the stack's place, each upper arm turns forward just enough
        // that its elbow stays in front of the logs, then the forearm that its hand does (22 Nov, design: a real arm stops at the load;
        // the sinking check counts arms). Only where the column is: at its height and across its width.
        readonly List<(Transform upper, Transform lower, Transform hand)> arms = new List<(Transform, Transform, Transform)>();
        void FindArms()
        {
            arms.Clear();
            if (chest == null) return;
            foreach (Transform upper in chest)
            {
                if (!IsArm(upper)) continue;
                Transform lower = null, hand = null;
                foreach (var t in upper.GetComponentsInChildren<Transform>(true))
                {
                    var n = t.name.ToLowerInvariant();
                    if (lower == null && n.StartsWith("lowerarm")) lower = t;
                    if (hand == null && n.StartsWith("hand")) hand = t;
                }
                if (lower != null && hand != null) arms.Add((upper, lower, hand));
            }
        }
        void KeepArmsOff()
        {
            if (frozen || chest == null || stackDrawn.Count == 0 || float.IsNaN(stackFront)) return;
            if (arms.Count == 0) FindArms();
            var (origin, up) = ColumnLine();
            var fwd = columnTurn * root.forward;
            var right = columnTurn * root.right;
            // How far behind the column's line a point may go: the logs' front, less a little room.
            float limit = stackFront - 0.02f;
            float Excess(Transform t)
            {
                var d = Drawn(t.position) - origin;
                float along = Vector3.Dot(d, up), across = Mathf.Abs(Vector3.Dot(d, right));
                if (along < stackLow || along > stackHigh || across > stackAcross) return 0f;
                return -Vector3.Dot(d, fwd) - limit;
            }
            void Forward(Transform joint, Transform point)
            {
                for (int i = 0; i < 4; i++)
                {
                    float e = Excess(point);
                    if (e <= 0.001f) return;
                    var v = Drawn(point.position) - Drawn(joint.position);
                    var axis = Vector3.Cross(v, fwd);
                    float reach = Vector3.ProjectOnPlane(v, fwd).magnitude;
                    if (axis.sqrMagnitude < 1e-8f || reach < 0.02f) return;
                    float degrees = Mathf.Min(60f, (e + 0.005f) / Mathf.Max(reach, 0.05f) * Mathf.Rad2Deg);
                    joint.rotation = Quaternion.AngleAxis(degrees, axis.normalized) * joint.rotation;
                }
            }
            foreach (var (upper, lower, hand) in arms) { Forward(upper, lower); Forward(lower, hand); }
        }
        // His skinned body's points where his bones are now, worked out here from each point's bones and shares (22 Nov, the sinking
        // scene: a point of his hood held 100% by his chest moved 8.5 cm against his chest in one frame; BakeMesh gave the skin of
        // the frame before while the chest bone was this frame's, so the stack came out a frame late). False for a mesh that cannot be read.
        readonly Dictionary<Mesh, (Vector3[] rest, BoneWeight[] weights, Matrix4x4[] bind)> skins = new Dictionary<Mesh, (Vector3[], BoneWeight[], Matrix4x4[])>();
        Matrix4x4[] boneNow = new Matrix4x4[0];
        int skinnedFrame = -1; SkinnedMeshRenderer skinnedBy; readonly List<Vector3> skinnedPoints = new List<Vector3>();
        Vector3[] shaped = new Vector3[0], shapeDelta = new Vector3[0];
        bool skinChecked;
        // Once: his points skinned here against Unity's own bake of the same frame, in one line, so a missing step shows (22 Nov, build
        // e14a0703: the points came out lower than the drawn hood, 11 cm of logs in it).
        void CheckSkin(SkinnedMeshRenderer sk, List<Vector3> mine)
        {
            skinChecked = true;
            if (backBake == null) backBake = new Mesh { name = "hero back" };
            sk.BakeMesh(backBake, true);
            var baked = new List<Vector3>(); backBake.GetVertices(baked);
            var at = Matrix4x4.TRS(sk.transform.position, sk.transform.rotation, Vector3.one);
            int n = Mathf.Min(mine.Count, baked.Count);
            var from = sk.transform.position;
            // The one size that brings mine onto Unity's, about the renderer's own place (22 Nov, build bde9e868: mine came out at 0.758 of
            // the drawn size, about his own 0.74 scale applied once more).
            double num = 0, den = 0;
            for (int v = 0; v < n; v++) { var m = mine[v] - from; var b = at.MultiplyPoint3x4(baked[v]) - from; num += Vector3.Dot(b, m); den += m.sqrMagnitude; }
            skinSize = den > 1e-9 ? (float)(num / den) : 1f;
            skinAt = sk.transform;
            skinnedFrame = -1;   // this frame's points are re-sized below; the next measure works them out again
            float worst = 0f; int worstAt = -1; float topMine = float.MinValue, topBaked = float.MinValue;
            for (int v = 0; v < n; v++)
            {
                var b = at.MultiplyPoint3x4(baked[v]);
                var m = from + (mine[v] - from) * skinSize;
                float d = (b - m).magnitude;
                if (d > worst) { worst = d; worstAt = v; }
                topMine = Mathf.Max(topMine, m.y); topBaked = Mathf.Max(topBaked, b.y);
            }
            // Still apart after that (more than a pose's frame of difference can explain at rest): Unity's bake from now on.
            skinTrusted = worst <= 0.02f;
            // This frame's points too, as they will be from now on.
            for (int v = 0; v < n; v++) mine[v] = skinTrusted ? from + (mine[v] - from) * skinSize : at.MultiplyPoint3x4(baked[v]);
            Debug.Log($"hero skin check: {sk.name}, {mine.Count} points mine, {baked.Count} baked, {sk.sharedMesh.blendShapeCount} shape keys, scale {sk.transform.lossyScale}, root bone {sk.rootBone?.name}; mine sized by {skinSize:0.0000}; then furthest apart {worst:0.000} m at point {worstAt}; highest point mine {topMine:0.000}, baked {topBaked:0.000}; {(skinTrusted ? "mine used" : "Unity's bake used")}");
        }
        float skinSize = 1f; bool skinTrusted = true;
        bool SkinNow(SkinnedMeshRenderer sk, List<Vector3> into)
        {
            var mesh = sk.sharedMesh;
            if (mesh == null || !mesh.isReadable || sk.bones == null || sk.bones.Length == 0) return false;
            if (!skins.TryGetValue(mesh, out var skin)) skins[mesh] = skin = (mesh.vertices, mesh.boneWeights, mesh.bindposes);
            if (skin.weights.Length != skin.rest.Length || skin.bind.Length < sk.bones.Length) return false;
            if (!skinTrusted) return false;
            // Once a frame per body part: both columns measure against the same points (22 Nov: worked out twice, with the points
            // added across faces, the scene's frames went from 67 to 100 ms).
            if (skinnedFrame == Time.frameCount && skinnedBy == sk) { into.Clear(); into.AddRange(skinnedPoints); return true; }
            var skinFrom = sk.transform.position;
            var bones = sk.bones;
            if (boneNow.Length < bones.Length) boneNow = new Matrix4x4[bones.Length];
            for (int b = 0; b < bones.Length; b++) boneNow[b] = bones[b] != null ? bones[b].localToWorldMatrix * skin.bind[b] : Matrix4x4.zero;
            into.Clear();
            // His shape keys as set now, on the rest points first (Unity applies them before the bones).
            if (shaped.Length < skin.rest.Length) shaped = new Vector3[skin.rest.Length];
            System.Array.Copy(skin.rest, shaped, skin.rest.Length);
            for (int k = 0; k < mesh.blendShapeCount; k++)
            {
                float weight = sk.GetBlendShapeWeight(k) / 100f;
                if (weight == 0f) continue;
                int frames = mesh.GetBlendShapeFrameCount(k);
                if (frames == 0) continue;
                if (shapeDelta.Length < skin.rest.Length) shapeDelta = new Vector3[skin.rest.Length];
                mesh.GetBlendShapeFrameVertices(k, frames - 1, shapeDelta, null, null);
                float frameWeight = mesh.GetBlendShapeFrameWeight(k, frames - 1) / 100f;
                float share = frameWeight != 0f ? weight / frameWeight : weight;
                for (int v = 0; v < skin.rest.Length; v++) shaped[v] += shapeDelta[v] * share;
            }
            for (int v = 0; v < skin.rest.Length; v++)
            {
                var w = skin.weights[v]; var q = shaped[v];
                var p = boneNow[w.boneIndex0].MultiplyPoint3x4(q) * w.weight0;
                if (w.weight1 > 0f) p += boneNow[w.boneIndex1].MultiplyPoint3x4(q) * w.weight1;
                if (w.weight2 > 0f) p += boneNow[w.boneIndex2].MultiplyPoint3x4(q) * w.weight2;
                if (w.weight3 > 0f) p += boneNow[w.boneIndex3].MultiplyPoint3x4(q) * w.weight3;
                into.Add(skinFrom + (p - skinFrom) * skinSize);
            }
            skinnedFrame = Time.frameCount; skinnedBy = sk; skinnedPoints.Clear(); skinnedPoints.AddRange(into);
            return true;
        }
        // Points across his faces, not only at their corners (21 Nov, build c8670dca: his low poly hood has faces wider than a log is
        // round; a log's edge went 4 cm into the middle of one in the chop with no corner inside it, and in the bow shot a corner
        // sliding in and out of a log's height moved the column 9 cm and back). Every face with a side over FaceSpacing gets points
        // on a grid of that spacing, worked out once per mesh from its first pose and placed each frame from its corners as posed.
        const float FaceSpacing = 0.025f;
        readonly Dictionary<Mesh, (int[] corner, Vector3[] share)> faceFill = new Dictionary<Mesh, (int[], Vector3[])>();
        void FillFaces(Mesh mesh, List<Vector3> points)
        {
            if (mesh == null || !mesh.isReadable) return;
            if (!faceFill.TryGetValue(mesh, out var fill))
            {
                var tris = mesh.triangles;
                var corner = new List<int>(); var share = new List<Vector3>();
                int count = points.Count;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    if (a >= count || b >= count || c >= count) continue;
                    float side = Mathf.Max((points[a] - points[b]).magnitude, Mathf.Max((points[b] - points[c]).magnitude, (points[c] - points[a]).magnitude));
                    int n = Mathf.Min(24, Mathf.CeilToInt(side / FaceSpacing));
                    if (n < 2) continue;
                    for (int i = 0; i <= n; i++)
                        for (int j = 0; i + j <= n; j++)
                        {
                            int k = n - i - j;
                            if (i == n || j == n || k == n) continue;   // its corners are points already
                            corner.Add(t); share.Add(new Vector3(i, j, k) / n);
                        }
                }
                // corner holds the face's first index into the triangle list; kept as the three corner points
                var corners = new int[corner.Count * 3];
                for (int s = 0; s < corner.Count; s++) { corners[s * 3] = tris[corner[s]]; corners[s * 3 + 1] = tris[corner[s] + 1]; corners[s * 3 + 2] = tris[corner[s] + 2]; }
                fill = faceFill[mesh] = (corners, share.ToArray());
            }
            int have = points.Count;
            for (int s = 0; s < fill.share.Length; s++)
            {
                int a = fill.corner[s * 3], b = fill.corner[s * 3 + 1], c = fill.corner[s * 3 + 2];
                if (a >= have || b >= have || c >= have) continue;
                var w = fill.share[s];
                points.Add(points[a] * w.x + points[b] * w.y + points[c] * w.z);
            }
        }
        // The point of his body that set the last BackClear, and its part: for the log line when the column's distance jumps.
        Vector3 limitAt; Renderer limitBy; int limitPoint;
        Vector3 limitWas; Renderer limitBy0, lastBy; readonly List<Vector3> lastLocal = new List<Vector3>(), nowLocal = new List<Vector3>();
        // After a measure: this frame's points become last frame's (only the body part that set the distance is kept).
        void KeepPoints()
        {
            lastLocal.Clear(); lastLocal.AddRange(nowLocal); lastBy = limitBy0;
            limitBy0 = limitBy;
        }
        float lastOff = float.NaN; int lastOffFrame;
        // One line when the first column's distance behind his chest moves more than 4 cm in a frame (21 Nov: the sinking scene saw
        // 11 cm at the top on one frame of a new bow shot; this says which part of him pushed it, and how long that frame was).
        void SayJump()
        {
            bool next = lastOffFrame == Time.frameCount - 1;
            if (next && Mathf.Abs(columnOff - lastOff) > 0.04f && limitBy is SkinnedMeshRenderer sk && chest != null)
            {
                Transform near = null; float best = float.MaxValue;
                foreach (var b in sk.bones) if (b != null) { float d = (b.position - limitAt).sqrMagnitude; if (d < best) { best = d; near = b; } }
                // The bone that carries that point most (a point added across a face: its first corner's), and the bone it hangs from.
                Transform carrier = null; string shares = "";
                var weights = sk.sharedMesh != null && sk.sharedMesh.isReadable ? sk.sharedMesh.boneWeights : null;
                if (weights != null && weights.Length > 0)
                {
                    int at = limitPoint < weights.Length ? limitPoint : -1;
                    string corners = "";
                    if (at < 0 && faceFill.TryGetValue(sk.sharedMesh, out var fill))
                    {
                        int s = limitPoint - weights.Length;
                        if (s >= 0 && s * 3 + 2 < fill.corner.Length)
                        {
                            at = fill.corner[s * 3];
                            string Top(int c) => weights[c].boneIndex0 < sk.bones.Length ? sk.bones[weights[c].boneIndex0].name : "?";
                            corners = $"; a point across a face, its corners on {Top(fill.corner[s * 3])}, {Top(fill.corner[s * 3 + 1])}, {Top(fill.corner[s * 3 + 2])}";
                        }
                    }
                    if (at >= 0 && weights[at].boneIndex0 < sk.bones.Length) carrier = sk.bones[weights[at].boneIndex0];
                    if (at >= 0)
                    {
                        var w = weights[at];
                        string B(int i) => i < sk.bones.Length && sk.bones[i] != null ? sk.bones[i].name : "?";
                        shares = $"{B(w.boneIndex0)} {w.weight0:0.00}, {B(w.boneIndex1)} {w.weight1:0.00}, {B(w.boneIndex2)} {w.weight2:0.00}, {B(w.boneIndex3)} {w.weight3:0.00}{corners}";
                    }
                }
                Debug.Log($"hero stack: off his chest {lastOff:0.000} to {columnOff:0.000} m in a frame of {Time.deltaTime * 1000f:0} ms, carried by {carrier?.name} (under {carrier?.parent?.name}; shares {shares}) in {sk.name}, set by {near?.name} at {ChestLocal(limitAt)} m from his chest as drawn ({(float.IsNaN(limitWas.x) ? "new point" : $"that point moved {(ChestLocal(limitAt) - limitWas).magnitude:0.000} m against his chest since the frame before")}), clip {playing} at {(anim != null && live != null && anim[live] != null ? anim[live].normalizedTime : -1f):0.00}");
            }
            lastOff = columnOff; lastOffFrame = Time.frameCount;
        }
        readonly Dictionary<(Mesh, Quaternion, Vector3), (float[] front, float low, float high, float across)> fronts = new Dictionary<(Mesh, Quaternion, Vector3), (float[], float, float, float)>();
        (float[] front, float low, float high, float across) FrontOf(BeltRenderer.ItemLook look)
        {
            var key = (look.Mesh, look.Turn, look.Scale);
            if (fronts.TryGetValue(key, out var got)) return got;
            var turn = Quaternion.Euler(0, 90, 0) * look.Turn;
            var size = look.Scale * ColumnShrink;
            var pts = new List<Vector3>();
            if (look.Mesh.isReadable) { look.Mesh.GetVertices(pts); for (int i = 0; i < pts.Count; i++) pts[i] = turn * Vector3.Scale(size, pts[i]); }
            else { var b = look.Mesh.bounds; for (int c = 0; c < 8; c++) pts.Add(turn * Vector3.Scale(size, new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z))); }
            float low = float.MaxValue, high = float.MinValue, across = 0f;
            foreach (var q in pts) { low = Mathf.Min(low, q.y); high = Mathf.Max(high, q.y); across = Mathf.Max(across, Mathf.Abs(q.x)); }
            var front = new float[Mathf.FloorToInt((high - low) / FrontRow) + 1];
            for (int i = 0; i < front.Length; i++) front[i] = float.MinValue;
            foreach (var q in pts) { int row = Mathf.FloorToInt((q.y - low) / FrontRow); front[row] = Mathf.Max(front[row], q.z); }
            if (!look.Mesh.isReadable) for (int i = 0; i < front.Length; i++) front[i] = Mathf.Max(front[i], front[0], front[front.Length - 1]);   // a box: its front at every height
            // Rows between two points (a low poly log has a ring of points every few centimetres): a straight line between them.
            for (int i = 0, prev = -1; i < front.Length; i++)
            {
                if (front[i] == float.MinValue) continue;
                if (prev >= 0) for (int j = prev + 1; j < i; j++) front[j] = Mathf.Lerp(front[prev], front[i], (j - prev) / (float)(i - prev));
                prev = i;
            }
            return fronts[key] = (front, low, high, across);
        }

        // How many of an item are on his back now: the ones still flying in are not yet (and do not count when measuring his back:
        // 21 Nov, one high up by his hood held the landed ones off his capelet).
        int OnBack(int k, int count)
        {
            int inAir = 0;
            foreach (var f in flyers) if (f.Item == k && f.Incoming) inAir++;
            return Mathf.Max(0, count - inAir);
        }

        void Column(int k, int count, float[] offs, bool front, BeltRenderer looks, float phaseShift)
        {
            if (count <= 0 || k < 0 || k >= looks.Looks.Count) return;
            var look = looks.Looks[k];
            var b = stackBatches[k];
            var fwd = columnTurn * root.forward;
            var right = columnTurn * root.right;
            // Strapped to his chest bone (21 Nov): the base is ColumnUp of his height above his feet as he stands (his shoulder
            // blades) and stands behind the bone, along his chest's facing, by what BackClear measured on his body this frame. It
            // moves with the bone and takes the chest's turn as it is, strapped (DrawStack).
            // No chest bone: the same from his feet. ColumnBehind (0.215 of his height) is only the fallback with no body to measure.
            var (origin, up) = ColumnLine();
            // Items a little smaller on his back than on a belt, stacked tight, so ten stay a column
            // about his own height. Each at its own distance from his back (offs, DrawStack).
            const float shrink = ColumnShrink;
            float step = Step(look);
            Vector3 At(int i) => origin - fwd * offs[Mathf.Clamp(i, 0, offs.Length - 1)] + up * (i * step);
            if (front) columnBack = Vector3.Dot((chest != null ? Drawn(chest.position) : root.position) - At(0), fwd);
            if (front && count > 0)
            {
                var shape = look.Mesh != null ? FrontOf(look) : default;
                float reachFront = shape.front != null ? Mathf.Max(shape.front) : 0f;
                stackFront = offs[0] - reachFront;
                stackLow = shape.front != null ? shape.low : -step * 0.5f;
                stackHigh = (Mathf.Max(1, OnBack(k, count)) - 1) * step + (shape.front != null ? shape.high : step * 0.5f);
                stackAcross = shape.front != null ? shape.across : 0.3f;
            }
            int shown = OnBack(k, count);
            if (k < landing.Length)
            {
                landing[k] = At(shown);
                top[k] = At(Mathf.Max(0, count - 1));
            }
            // His lean comes in through the chest's turn now (it was added here by hand before 21 Nov); the sway stays, a third of what
            // it was (22 Nov, the sinking scene: 2.5 cm a place swung the top of ten logs 14 cm sideways in one frame while he walked).
            for (int i = 0; i < shown; i++)
            {
                var p = At(i) + right * (Mathf.Sin(phase + phaseShift) * 0.008f * sway * i);
                var place = Matrix4x4.TRS(p, columnTurn * root.rotation * Quaternion.Euler(0, 90, 0) * look.Turn, look.Scale * shrink);
                b.Add(place);
                if (look.Mesh != null) stackDrawn.Add((place, look.Mesh));
            }
        }
    }
}
