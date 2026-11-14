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
            public Transform Anchor, Model, Hand;
            public Animation Anim;
            public string Playing = "";
            public float DiedAt = -1f, ShotAt = -9f, MovedAt = -9f, Sunk;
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

        // Per kind: the pack model, its texture, a tint and glow (the pyromancer's ember red), and its attack clip.
        static (string path, string tex, Color tint, Color glow, string attack) Look(string name) => name switch
        {
            "archer" => ("Characters/RogueHooded", "Characters/rogue_texture", Color.white, Color.black, Clips.Shoot2H),
            "pyromancer" => ("Characters/Mage", "Characters/mage_texture", new Color(1.4f, 0.5f, 0.25f), new Color(0.45f, 0.12f, 0.02f), Clips.Spellcast),   // ember red over the purple mage (design, 9 Nov)
            _ => ("Characters/Knight", "Characters/knight_texture", Color.white, Color.black, Clips.Chop1H),
        };

        // The pack props a unit never shows (its kept weapons are what remains in its hands; the hand table, 12 Nov).
        static string[] PropsHidden(string name) => name switch
        {
            "archer" => new[] { "Knife", "Knife_Offhand", "1H_Crossbow", "Throwable" },
            "pyromancer" => new[] { "Spellbook", "Spellbook_open", "1H_Wand" },
            _ => new[] { "Rectangle_Shield", "Spike_Shield", "Badge_Shield", "1H_Sword_Offhand", "2H_Sword" },
        };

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
                    if (dx * dx + dy * dy > MoveStep * MoveStep) u.MovedAt = t;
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
                if (u.Name == "archer" && FeelHooks.EnemyPoint(cur, c.AimId[s], out var aimAt))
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
                if (shown && Marks != null && u.Name == "pyromancer" && u.Hand != null)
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
        string Clip(Unit u, byte state, float t)
        {
            if (state == Attacking)
            {
                if (u.Name != "archer") return Look(u.Name).attack;
                float since = t - u.ShotAt, shoot = Length(u, Clips.Shoot2H), reload = Length(u, Clips.Reload2H);
                if (since < shoot) return Clips.Shoot2H;
                if (since < shoot + reload) return Clips.Reload2H;
                return Clips.Aim2H;
            }
            return t - u.MovedAt < WalkHold ? Clips.WalkA : Clips.Idle;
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
            string name = KindNames != null && kind >= 0 && kind < KindNames.Count ? KindNames[kind] : "knight";
            var look = Look(name);
            var prefab = Resources.Load<GameObject>(look.path);
            if (prefab == null) { Debug.LogError("unit look: missing model " + look.path); return null; }
            var anchor = new GameObject(name + " " + slot).transform;
            anchor.SetParent(transform, false);
            var go = Instantiate(prefab, anchor, false);
            go.transform.localScale *= Scale;
            if (!bodies.TryGetValue(name, out var body))
            {
                bodies[name] = body = WorldKit.BodySnow(WorldKit.Toon(look.tint, Resources.Load<Texture2D>(look.tex), 3f, look.glow));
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
            if (anim == null) Debug.LogError($"unit look: {look.path} has no Animation (import it as Legacy), it stands still");
            else
            {
                anim.playAutomatically = false;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (var n in new[] { Clips.Idle, Clips.WalkA, look.attack, Clips.Aim2H })
                    if (anim[n] != null) anim[n].wrapMode = WrapMode.Loop;
                foreach (var n in new[] { Clips.Shoot2H, Clips.Reload2H })
                    if (anim[n] != null) anim[n].wrapMode = WrapMode.ClampForever;
                foreach (var n in new[] { Clips.Idle, Clips.WalkA, look.attack, Clips.DeathA })
                    if (anim[n] == null) Debug.LogError($"unit look: {look.path} has no clip {n}");
            }
            var u = new Unit { Id = SimIds.Unit(slot, generation), Slot = slot, Generation = generation, Kind = kind, Name = name, Anchor = anchor, Model = go.transform, Anim = anim };
            u.Hand = Find(go.transform, "handslot.r");
            if (name == "archer") AttachCrossbow(go.transform);
            // One weapon set per unit (12 Nov, the hand table): the pack models come with every prop of their kit shown, and
            // the parade read a knight holding four shields and three swords, a pyromancer two spellbooks, a wand and a staff.
            // The same choice as the cast showcase (Scripts/CastShowcase.cs): knight sword and round shield, mage staff,
            // archer the crossbow only.
            var hide = PropsHidden(name);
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

        public static GameObject AttachCrossbow(Transform model)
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
