using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Our own units as real animated models, like the hero (design, 11 Nov evening: at most 8 of them, so no baked
    // copies; the bake stays for the enemy crowd). One anchor per live unit, put every frame where the sim says,
    // turned to its facing, hidden in the fog. Standing plays Idle, walking only while the sim moves it, attacking its
    // kind's clip; an archer reloads, aims and shoots with the crossbow at its right hand. A dead one plays its death,
    // lies CorpseSeconds on the last frame, sinks and goes. Feel gets each model through FeelHooks.UnitMade and UnitGone.
    public sealed class UnitLook : MonoBehaviour
    {
        public sealed class Unit
        {
            public int Id, Slot, Generation, Kind;
            public string Name;
            public LookTable.UnitRow Look;   // its row of the look table
            public Transform Anchor, Model, Hand;
            public Animation Anim;
            public string Playing = "";
            public float DiedAt = -1f, ShotAt = -9f, MovedAt = -9f, Sunk, Speed;   // Speed: metres a second over its last tick that moved
        }

        const float CorpseSeconds = 3f, SinkSeconds = 1.5f, SinkDepth = 0.8f, Blend = 0.15f;
        // Standing or walking (design, 11 Nov: "they walk while standing still"): walking only while the sim moved it at
        // least MoveStep metres in a tick (0.2 m/s at speed 1), held WalkHold seconds so one still tick does not flicker.
        public const float MoveStep = 0.01f, WalkHold = 0.2f;

        public IReadOnlyList<string> KindNames;
        public float Scale = 0.55f;
        public GroundMarks Marks;
        readonly Dictionary<int, Unit> bySlot = new Dictionary<int, Unit>();
        // The live unit in a sim slot, or null (the headless parade check reads its model, hand and clip, 12 Nov).
        public Unit At(int slot) => bySlot.TryGetValue(slot, out var u) ? u : null;
        readonly List<Unit> dying = new List<Unit>();
        readonly List<int> gone = new List<int>();
        public readonly List<Unit> All = new List<Unit>();
        readonly Dictionary<string, Material> bodies = new Dictionary<string, Material>();
        Material seen;

        // Per kind, from the look table (Looks.json "units", 19 Nov): the pack model, its texture, a tint and glow, its attack clip,
        // the pack props it never shows, and its traits (bow, shield, handFlame). No soldier's name is typed here, and a soldier
        // with no row is not drawn (LookTable says so in the log): there is no default body.
        static bool noNamesSaid;

        // The one body box (design, 11 Nov night "build the general thing once"): a living unit's box from its model.
        System.Func<int, Bounds?> picks;
        Bounds? Body(int slot) => bySlot.TryGetValue(slot, out var u) && u.DiedAt < 0f && u.Model != null ? BodyPicks.Of(u.Model) : null;
        void OnDestroy() { if (picks != null) BodyPicks.Unit.Remove(picks); }

        // How many burning units got their flames this frame (the parade reads it).
        public static int BurningShown;
        // Why a burning unit got no flames this frame (the parade names it): hidden by the fog, no marks layer, or no body box.
        public static int BurningHidden, BurningNoMarks, BurningNoBox;

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            BurningShown = 0; BurningHidden = BurningNoMarks = BurningNoBox = 0;
            float t = Time.time;
            if (picks == null) { picks = Body; BodyPicks.Unit.Add(picks); }
            var p = prev.Units; var c = cur.Units;
            gone.Clear();
            foreach (var kv in bySlot)
            {
                int s = kv.Key; var u = kv.Value;
                if (s >= c.High || !c.Alive[s] || c.Generation[s] != u.Generation || c.Kind[s] != u.Kind) gone.Add(s);
            }
            foreach (var s in gone) { var u = bySlot[s]; bySlot.Remove(s); StartDeath(u, t); }

            All.Clear();
            for (int s = 0; s < c.High; s++)
            {
                if (!c.Alive[s]) continue;
                if (!bySlot.TryGetValue(s, out var u)) { u = Make(s, c.Kind[s], c.Generation[s]); if (u == null) continue; bySlot[s] = u; }
                float x = c.X[s], y = c.Y[s], face = c.Facing[s];
                bool same = s < p.High && p.Alive[s] && p.Generation[s] == c.Generation[s];
                if (same)
                {
                    float dx = c.X[s] - p.X[s], dy = c.Y[s] - p.Y[s];
                    if (dx * dx + dy * dy > MoveStep * MoveStep) { u.MovedAt = t; u.Speed = Mathf.Sqrt(dx * dx + dy * dy) / RenderSnapshot.TickSeconds; }
                    x = Mathf.Lerp(p.X[s], x, alpha); y = Mathf.Lerp(p.Y[s], y, alpha);
                    face = Mathf.LerpAngle(p.Facing[s], face, alpha);
                }
                bool shown = FogRenderer.Revealed(cur, x, y);
                if (u.Anchor.gameObject.activeSelf != shown) u.Anchor.gameObject.SetActive(shown);
                // Weapon faces the target, legs the walk (12 Nov, feel's AimLegs): an archer with a target (sim AimId) takes its root
                // and leg clip from AimLegs; the others, and an archer with none, face as before.
                var anchorAt = WorldKit.ToWorld(x, y);
                bool walking = t - u.MovedAt < WalkHold;
                string legsClip = null;
                if (u.Look.Bow && FeelHooks.EnemyPoint(cur, c.AimId[s], out var aimAt))
                {
                    bool hasMove = c.MoveX[s] * c.MoveX[s] + c.MoveY[s] * c.MoveY[s] > 0.01f;
                    float moveYaw = hasMove ? AimLegs.YawOf(new Vector3(c.MoveX[s], 0f, c.MoveY[s])) : AimLegs.FromSim(face);
                    var legs = AimLegs.Pick(u.Id, walking, moveYaw, true, AimLegs.YawOf(aimAt - anchorAt), Time.deltaTime, out float rootYaw);
                    u.Anchor.SetPositionAndRotation(anchorAt, Quaternion.Euler(0f, rootYaw, 0f));
                    if (walking) legsClip = AimLegs.Clip(legs);
                }
                else u.Anchor.SetPositionAndRotation(anchorAt, WorldKit.Facing(face));
                Play(u, legsClip ?? Clip(u, c.State[s], t));
                // Burning (the sim's BurnLeft, mapped to Effects since the sweep of 13 Nov): flames on its body while it burns, as an
                // enemy shows its fire. Measured from its body box, so a small or tall unit burns where its body is.
                bool burns = (c.Effects[s] & 1) != 0;
                if (burns && !shown) BurningHidden++;
                if (burns && Marks == null) BurningNoMarks++;
                var burnBox = shown && Marks != null && burns ? BodyPicks.Of(u.Model) : null;
                if (burns && shown && Marks != null && !burnBox.HasValue) BurningNoBox++;
                if (burnBox.HasValue)
                {
                    float tall = burnBox.Value.size.y;
                    float flick = 0.85f + 0.3f * Mathf.Sin(t * 11f + s * 1.7f);
                    Marks.Now(GroundMarks.Kind.Flame, anchorAt + Vector3.up * (tall * 0.55f), tall * 0.45f * flick, 0.95f);
                    BurningShown++;
                }
                // The pyromancer's staff tip: a small flickering flame at its right hand, so it reads as a fire mage.
                if (shown && Marks != null && u.Look.HandFlame && u.Hand != null)
                    Marks.Now(GroundMarks.Kind.Flame, u.Hand.position + Vector3.up * 0.1f, 0.22f * (0.8f + 0.3f * Mathf.Sin(t * 13f + s)), 0.95f);
                All.Add(u);
            }

            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var u = dying[i];
                float dead = t - u.DiedAt, life = DeathLength(u) + CorpseSeconds;
                if (dead > life || u.Anchor == null) { Drop(u); dying.RemoveAt(i); continue; }
                float left = life - dead, sinkNow = left < SinkSeconds ? SinkDepth * (1f - left / SinkSeconds) : 0f;
                var ap = u.Anchor.position;
                u.Anchor.position = new Vector3(ap.x, ap.y - (sinkNow - u.Sunk), ap.z);
                u.Sunk = sinkNow;
                All.Add(u);
            }
        }

        // The sim's own unit state (Hollowtide.Core.UnitState: 0 idle, 1 walking, 2 attacking), never a number of our own. The
        // sweep of 12 Nov found this read 1 as attacking: knights and pyromancers swung while they walked and stood idle in a
        // fight. Attacking: its attack; else standing or walking by whether the sim moved it. An archer after a shot: shoot,
        // reload, then aim until the next one.
        public const byte Attacking = RenderSnapshot.UnitAttacking;
        public static int RunClipsShown;   // checks: frames a unit was given the run clip
        string Clip(Unit u, byte state, float t)
        {
            if (state == Attacking)
            {
                if (!u.Look.Bow) return u.Look.Attack;
                float since = t - u.ShotAt, shoot = Length(u, Clips.Shoot2H), reload = Length(u, Clips.Reload2H);
                if (since < shoot) return Clips.Shoot2H;
                if (since < shoot + reload) return Clips.Reload2H;
                return Clips.Aim2H;
            }
            if (t - u.MovedAt >= WalkHold) return Clips.Idle;
            if (u.Look.RunAbove > 0f && u.Speed > u.Look.RunAbove) { RunClipsShown++; return Clips.RunA; }
            return Clips.WalkA;
        }

        static float Length(Unit u, string clip) => u.Anim != null && u.Anim[clip] != null ? u.Anim[clip].length : 0.6f;
        static float DeathLength(Unit u) => Length(u, Clips.DeathA);

        static void Play(Unit u, string clip)
        {
            if (u.Anim == null || clip == u.Playing || u.Anim[clip] == null) return;
            u.Playing = clip;
            // A shot always starts from its first frame, even right after the last one.
            if (clip == Clips.Shoot2H) u.Anim[clip].time = 0f;
            u.Anim.CrossFade(clip, Blend);
        }

        // One of our units fired (its ShotFired): the archer's shot starts now.
        public void Shot(int slot)
        {
            if (!bySlot.TryGetValue(slot, out var u)) return;
            u.ShotAt = Time.time;
            u.Playing = "";
        }

        // A unit's Died event (Other 2): its death starts now, before the slot is seen empty.
        public void Died(int slot)
        {
            if (bySlot.TryGetValue(slot, out var u)) { bySlot.Remove(slot); StartDeath(u, Time.time); }
        }

        void StartDeath(Unit u, float t)
        {
            if (u.DiedAt >= 0f) return;
            u.DiedAt = t;
            if (u.Anim != null && u.Anim[Clips.DeathA] != null)
            {
                u.Anim[Clips.DeathA].wrapMode = WrapMode.ClampForever;
                u.Anim[Clips.DeathA].time = 0f;
                u.Anim.CrossFade(Clips.DeathA, 0.1f);
                u.Playing = Clips.DeathA;
            }
            dying.Add(u);
        }

        Unit Make(int slot, int kind, int generation)
        {
            if (KindNames == null || kind < 0 || kind >= KindNames.Count)
            {
                if (!noNamesSaid) { noNamesSaid = true; Debug.LogError($"unit look: the game sent soldier kind {kind} and the list of soldier names does not hold it; it is not drawn"); }
                return null;
            }
            string name = KindNames[kind];
            var look = LookTable.Unit(name);
            if (look == null) return null;   // the look table said why, once
            var prefab = Resources.Load<GameObject>(look.Model);
            if (prefab == null) { Debug.LogError("unit look: missing model " + look.Model); return null; }
            var anchor = new GameObject(name + " " + slot).transform;
            anchor.SetParent(transform, false);
            var go = Instantiate(prefab, anchor, false);
            go.transform.localScale *= Scale;
            if (!bodies.TryGetValue(name, out var body))
            {
                bodies[name] = body = WorldKit.BodySnow(WorldKit.Toon(look.Tint, Resources.Load<Texture2D>(look.Texture), 3f, look.Glow));
                body.renderQueue = WorldKit.BodyQueue;   // after its silhouette (WorldKit.SilhouetteFirst)
            }
            // Behind a cliff they stay seen (11 Nov): each part drawn once more as a flat blue silhouette.
            seen ??= WorldKit.SilhouetteFirst(WorldKit.UnitSeen);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length + 1];
                for (int i = 0; i < mats.Length - 1; i++) mats[i] = body;
                mats[mats.Length - 1] = seen;
                r.sharedMaterials = mats;
            }
            var anim = go.GetComponentInChildren<Animation>();
            if (anim == null) Debug.LogError($"unit look: {look.Model} has no Animation (import it as Legacy), it stands still");
            else
            {
                anim.playAutomatically = false;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (var n in new[] { Clips.Idle, Clips.WalkA, Clips.RunA, look.Attack, Clips.Aim2H })
                    if (anim[n] != null) anim[n].wrapMode = WrapMode.Loop;
                foreach (var n in new[] { Clips.Shoot2H, Clips.Reload2H })
                    if (anim[n] != null) anim[n].wrapMode = WrapMode.ClampForever;
                foreach (var n in new[] { Clips.Idle, Clips.WalkA, look.Attack, Clips.DeathA })
                    if (anim[n] == null) Debug.LogError($"unit look: {look.Model} has no clip {n}");
            }
            var u = new Unit { Id = SimIds.Unit(slot, generation), Slot = slot, Generation = generation, Kind = kind, Name = name, Look = look, Anchor = anchor, Model = go.transform, Anim = anim };
            u.Hand = Find(go.transform, "handslot.r");
            if (look.Bow) AttachCrossbow(go.transform);
            // One weapon set per unit (12 Nov, the hand table): the pack models come with every prop of their kit shown, and
            // the parade read a knight holding four shields and three swords, a pyromancer two spellbooks, a wand and a staff.
            // The same choice as the cast showcase (Scripts/CastShowcase.cs): knight sword and round shield, mage staff,
            // archer the crossbow only.
            var hide = look.Hide;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (System.Array.IndexOf(hide, t.name) >= 0) t.gameObject.SetActive(false);
            Play(u, Clips.Idle);
            FeelHooks.RaiseUnitMade(u.Id, name, u.Model, anim);
            return u;
        }

        void Drop(Unit u)
        {
            FeelHooks.RaiseUnitGone(u.Id);
            if (u.Anchor != null) Destroy(u.Anchor.gameObject);
        }

        public Transform Anchor(int id)
        {
            foreach (var u in All) if (u.Id == id) return u.Anchor;
            return null;
        }

        // A new run: every unit goes.
        public void Clear()
        {
            foreach (var u in bySlot.Values) Drop(u);
            foreach (var u in dying) Drop(u);
            bySlot.Clear(); dying.Clear(); All.Clear();
        }

        // The crossbow (design, 11 Nov: bow users carry the pack's crossbow): a copy of RogueHooded's "2H_Crossbow" node in
        // the model's handslot.r, with the rogue's texture. Kept under that name so feel's CrossbowShot finds it and never adds
        // a second. A model that already has one keeps it. Null when the model has no hand slot or the pack has no crossbow.
        static GameObject crossbowSource;
        static Material crossbowMat;
        // drawnHeight (metres, 0 = keep the hand's own scale): the copy is sized as a share of the body's drawn height, the share
        // it had on the KayKit Barbarian (21 Nov, the hero's own model: his file is shorter than the Barbarian's 2.40 with the
        // hat, so he is drawn at a bigger scale and a bow at the hand's scale came out 1.2 times too big, reaching the ground).
        // KitBodyHeight is that Barbarian file's height: a bow at scale 1 in its hand looked right on him.
        const float KitBodyHeight = 2.40f;

        public static GameObject AttachCrossbow(Transform model, float drawnHeight = 0f)
        {
            var hand = Find(model, "handslot.r");
            var have = Find(model, "2H_Crossbow");
            // In the hand at the slot's own frame, as feel's copy on the enemy archer (which showed): the pack's node may sit
            // elsewhere in the rig.
            if (have != null)
            {
                if (hand != null && have.parent != hand) { have.SetParent(hand, false); have.localPosition = Vector3.zero; have.localRotation = Quaternion.identity; }
                have.gameObject.SetActive(true); Show(have.gameObject); return have.gameObject;
            }
            if (hand == null) return null;
            if (crossbowSource == null)
            {
                var rogue = Resources.Load<GameObject>("Characters/RogueHooded");
                var src = rogue != null ? Find(rogue.transform, "2H_Crossbow") : null;
                if (src == null) { Debug.LogError("crossbow: RogueHooded has no 2H_Crossbow node"); return null; }
                crossbowSource = src.gameObject;
            }
            var copy = Instantiate(crossbowSource, hand, false);
            copy.name = "2H_Crossbow";
            copy.transform.localPosition = Vector3.zero; copy.transform.localRotation = Quaternion.identity;
            if (drawnHeight > 0f && copy.transform.lossyScale.x > 1e-6f)
                copy.transform.localScale *= crossbowSource.transform.localScale.x * drawnHeight / KitBodyHeight / copy.transform.lossyScale.x;
            copy.SetActive(true);
            Show(copy);
            if (crossbowMat == null) { crossbowMat = WorldKit.NoSnow(WorldKit.Toon(Color.white, Resources.Load<Texture2D>("Characters/rogue_texture"), 3f)); crossbowMat.renderQueue = WorldKit.BodyQueue; }
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = crossbowMat;
                r.sharedMaterials = mats;
            }
            return copy;
        }

        // The pack's fbx keeps its spare weapons with the renderer off (11 Nov: the crossbow never showed): switch them on.
        static void Show(GameObject part) { foreach (var r in part.GetComponentsInChildren<Renderer>(true)) r.enabled = true; }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}
