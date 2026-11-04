using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The hero on screen (pick H2, the Barbarian): one real animated model, placed between the last
    // two ticks, walking or standing as the snapshot says, the axe out with the sword and away with
    // the bow, a column of carried items on his back that sways as he walks, and the aura ring on
    // the ground at night (towers inside fire faster).
    public sealed class HeroLook
    {
        static readonly string[] Extras = { "Barbarian_Round_Shield", "1H_Axe_Offhand", "2H_Axe", "Mug" };
        readonly Transform root, model;
        public Transform Root => root;
        readonly Animation anim;
        readonly GameObject axe;
        readonly Transform aura, marker;
        readonly Material auraMat;
        readonly float scale;
        readonly List<InstancedBatch> stackBatches = new List<InstancedBatch>();
        string playing = "";
        float phase, sway, lean;

        // Where the hero is drawn this frame (blended between ticks). Anything attached to him reads this.
        public Vector3 Position => root.position;

        public HeroLook(Transform parent, float scale)
        {
            this.scale = scale;
            root = new GameObject("hero").transform;
            root.SetParent(parent, false);
            var tex = Resources.Load<Texture2D>("Characters/barbarian_texture");
            var go = WorldKit.Model(root, "Characters/Barbarian", tex, Color.white, 2.4f * scale, true);
            model = go.transform;
            anim = go.GetComponentInChildren<Animation>();
            foreach (var n in new[] { "Idle", "Walking_A", "Running_A", "Interact" })
                if (anim != null && anim[n] != null) anim[n].wrapMode = WrapMode.Loop;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                foreach (var e in Extras) if (t.name == e) t.gameObject.SetActive(false);
                if (t.name == "1H_Axe") axe = t.gameObject;
            }
            auraMat = WorldKit.Flat(new Color(1f, 0.85f, 0.35f, 0f));
            aura = WorldKit.Box(root, root.position + Vector3.up * 0.06f, Quaternion.identity, Vector3.one, auraMat, PrimitiveType.Cylinder).transform;
            // A round marker on the ground under him, a child of the same object the body moves with,
            // so it can never lag or shake against the body.
            marker = WorldKit.Box(root, root.position + Vector3.up * 0.04f, Quaternion.identity, new Vector3(1.6f, 0.01f, 1.6f), WorldKit.Flat(new Color(1f, 0.85f, 0.3f, 0.55f)), PrimitiveType.Cylinder).transform;
            WorldKit.Box(marker, marker.position + Vector3.up * 0.005f, Quaternion.identity, new Vector3(0.82f, 1f, 0.82f), WorldKit.Flat(new Color(0.3f, 0.5f, 0.2f, 1f)), PrimitiveType.Cylinder);
        }

        void Play(string clip, float speed = 1f)
        {
            if (anim == null || clip == playing || anim[clip] == null) return;
            playing = clip;
            anim[clip].speed = speed;
            anim.CrossFade(clip, 0.2f);
        }

        // Set by MainBoot to shift-ui's HeroRingOn: the ring shows while nothing else is selected.
        public static System.Func<bool> RingOn;

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha, BeltRenderer looks)
        {
            bool ring = RingOn == null || RingOn();
            if (marker.gameObject.activeSelf != ring) marker.gameObject.SetActive(ring);
            float x = Mathf.Lerp(prev.HeroX, cur.HeroX, alpha), y = Mathf.Lerp(prev.HeroY, cur.HeroY, alpha);
            bool dead = cur.HeroState == 6;
            root.gameObject.SetActive(!dead);
            if (dead) return;
            root.position = WorldKit.ToWorld(x, y);
            bool walking = cur.HeroState == 1 && (Mathf.Abs(cur.HeroX - prev.HeroX) + Mathf.Abs(cur.HeroY - prev.HeroY)) > 0.0001f;
            if (walking) root.rotation = Quaternion.Slerp(root.rotation, WorldKit.Facing(Mathf.LerpAngle(prev.HeroFacing, cur.HeroFacing, alpha)), 0.3f);
            bool loaded = cur.HeroStackCountA + cur.HeroStackCountB > 0;
            Play(walking ? (loaded ? "Walking_A" : "Running_A") : cur.HeroState == 3 || cur.HeroState == 4 ? "Interact" : "Idle", walking && loaded ? 1.3f : 1f);
            if (axe != null) axe.SetActive(cur.HeroWeapon == 1);

            // Lean forward under a load, and sway the column with the steps.
            float dt = Time.deltaTime;
            lean = Mathf.Lerp(lean, loaded && walking ? 4f + (cur.HeroStackCountA + cur.HeroStackCountB) * 0.5f : 0f, 1f - Mathf.Exp(-6f * dt));
            model.localRotation = Quaternion.Euler(lean, 0, 0);
            sway = Mathf.Lerp(sway, walking ? 1f : 0.15f, 1f - Mathf.Exp(-5f * dt));
            phase += dt * (walking ? 9f : 2f);
            DrawStack(cur, looks);

            // The aura ring, shown at dusk and night when where he stands matters.
            float show = cur.Phase == 0 ? 0f : 0.18f;
            var c = auraMat.GetColor("_BaseColor");
            c.a = Mathf.MoveTowards(c.a, show, dt * 0.5f);
            auraMat.SetColor("_BaseColor", c);
            aura.localScale = new Vector3(cur.AuraRadius * 2, 0.01f, cur.AuraRadius * 2);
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
        void DrawStack(RenderSnapshot cur, BeltRenderer looks)
        {
            if (current != this) Hook();
            while (stackBatches.Count < looks.Looks.Count) { var l = looks.Looks[stackBatches.Count]; stackBatches.Add(new InstancedBatch(l.Mesh, l.Material, true)); }
            foreach (var b in stackBatches) b.Clear();
            bool both = cur.HeroStackCountA > 0 && cur.HeroStackCountB > 0;
            Column(cur.HeroStackItemA, cur.HeroStackCountA, both ? -0.2f : 0f, looks, 0f);
            Column(cur.HeroStackItemB, cur.HeroStackCountB, both ? 0.2f : 0f, looks, 0.7f);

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

        void Column(int k, int count, float side, BeltRenderer looks, float phaseShift)
        {
            if (count <= 0 || k < 0 || k >= looks.Looks.Count) return;
            var look = looks.Looks[k];
            var b = stackBatches[k];
            var fwd = root.forward;
            var right = root.right;
            var basePos = root.position + Vector3.up * (1.25f * scale / 0.62f) - fwd * 0.4f + right * side;
            // Items a little smaller on his back than on a belt, stacked tight, so ten stay a column
            // about his own height.
            float shrink = side != 0f ? 0.62f : 0.75f;
            float step = Mathf.Min(look.Scale.x, Mathf.Min(look.Scale.y, look.Scale.z)) * shrink + 0.03f;
            // The ones still flying in are not on his back yet.
            int inAir = 0;
            foreach (var f in flyers) if (f.Item == k && f.Incoming) inAir++;
            int shown = Mathf.Max(0, count - inAir);
            if (k < landing.Length)
            {
                landing[k] = basePos + Vector3.up * (shown * step);
                top[k] = basePos + Vector3.up * (Mathf.Max(0, count - 1) * step);
            }
            for (int i = 0; i < shown; i++)
            {
                var p = basePos + Vector3.up * (i * step) + right * (Mathf.Sin(phase + phaseShift) * 0.025f * sway * i) - fwd * (lean * 0.004f * i);
                b.Add(Matrix4x4.TRS(p, root.rotation * Quaternion.Euler(0, 90, 0) * look.Turn, look.Scale * shrink));
            }
        }
    }
}
