using UnityEngine;

namespace Hollowtide.World
{
    // One hooded figure working for one lumber camp. He walks to the tree the camp is working and
    // swings. The swing is read from the camp's progress toward its next wood, so the axe lands on the
    // very moment the sim makes the wood, at any game speed, and he stops when the camp stops.
    // He carries nothing and never walks home.
    public sealed class Woodcutter
    {
        const string Chop = "1H_Melee_Attack_Chop", Walk = "Walking_A", Rest = "Idle";
        const float BodyHeight = 1.9f, WalkSpeed = 2.6f, StandOff = 0.72f;
        // Above this share of a metre from the spot he counts as walking.
        const float Arrived = 0.05f;

        static Material axeLook;
        // The moment in the chop clip when the axe is at its lowest, measured once from the clip.
        static float impact = -1f, clipLength = 1f;

        readonly Transform root;
        readonly Animation anim;
        Transform home;
        string playing = "";
        Vector3 pos;
        bool placed;
        // Progress as it last changed, and how fast it moves per second.
        float lastProgress, lastChange, rate = 0.5f;

        public Woodcutter(Transform parent)
        {
            root = new GameObject("woodcutter").transform;
            root.SetParent(parent, false);
            var body = WorldKit.Model(root, "Characters/RogueHooded", Resources.Load<Texture2D>("Characters/rogue_texture"), Color.white, BodyHeight, true);
            anim = body.GetComponentInChildren<Animation>();
            Transform hand = null;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Knife") || t.name.Contains("Crossbow") || t.name.Contains("Throwable")) t.gameObject.SetActive(false);
                if (t.name == "handslot.r") hand = t;
            }
            if (hand != null) GiveAxe(hand);
            if (anim == null) return;
            foreach (var n in new[] { Walk, Rest }) if (anim[n] != null) anim[n].wrapMode = WrapMode.Loop;
            if (anim[Chop] != null)
            {
                anim[Chop].wrapMode = WrapMode.ClampForever;
                if (impact < 0f) Measure(hand);
            }
        }

        // The Barbarian's hand axe: the two models share one skeleton, so its place in the hand fits.
        static void GiveAxe(Transform hand)
        {
            var source = Resources.Load<GameObject>("Characters/Barbarian");
            if (source == null) return;
            foreach (var t in source.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "1H_Axe" || t.GetComponent<MeshFilter>() == null) continue;
                var axe = Object.Instantiate(t.gameObject, hand, false);
                axe.name = "axe";
                axe.SetActive(true);
                axeLook ??= WorldKit.Toon(Color.white, Resources.Load<Texture2D>("Characters/barbarian_texture"), 3f);
                foreach (var r in axe.GetComponentsInChildren<Renderer>()) r.sharedMaterial = axeLook;
                return;
            }
        }

        // Walks through the clip once and finds the lowest point of the hand after its highest: the hit.
        void Measure(Transform hand)
        {
            const int Steps = 30;
            var state = anim[Chop];
            clipLength = Mathf.Max(0.1f, state.length);
            impact = clipLength * 0.5f;
            if (hand == null) return;
            var heights = new float[Steps + 1];
            state.enabled = true;
            state.weight = 1f;
            for (int k = 0; k <= Steps; k++)
            {
                state.time = clipLength * k / Steps;
                anim.Sample();
                heights[k] = hand.position.y;
            }
            state.enabled = false;
            int top = 0;
            for (int k = 1; k <= Steps; k++) if (heights[k] > heights[top]) top = k;
            int low = top;
            for (int k = top + 1; k <= Steps; k++) if (heights[k] < heights[low]) low = k;
            impact = clipLength * low / Steps;
        }

        public void Tick(in FeelHooks.Worksite site, Rect view)
        {
            var building = FeelHooks.Building(site.BuildingId);
            if (building == null) { Hide(); return; }
            // A new run can reuse an id far away: start at the new camp, do not cross the map.
            if (!placed || (building != home && (building.position - pos).sqrMagnitude > 144f)) { pos = building.position; placed = true; }
            home = building;
            var tree = site.Node != 0 ? FeelHooks.Node(site.Node) : null;

            Vector3 target = pos, look = Vector3.zero;
            if (tree != null)
            {
                var toCamp = Vector3.ProjectOnPlane(building.position - tree.position, Vector3.up);
                toCamp = toCamp.sqrMagnitude > 0.01f ? toCamp.normalized : Vector3.forward;
                target = tree.position + toCamp * StandOff;
                look = -toCamp;
            }
            var flat = Vector3.ProjectOnPlane(target - pos, Vector3.up);
            bool walking = flat.magnitude > Arrived;
            if (walking)
            {
                look = flat.normalized;
                var next = Vector3.MoveTowards(pos, new Vector3(target.x, pos.y, target.z), WalkSpeed * Time.deltaTime);
                pos = WorldKit.ToWorld(next.x, next.z);
            }

            float shown = ReadProgress(site.Progress);

            bool visible = building.gameObject.activeInHierarchy && view.Contains(new Vector2(pos.x, pos.z));
            if (!visible) { Hide(); return; }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.position = pos;
            if (look.sqrMagnitude > 0.01f) root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(look), walking ? 0.2f : 0.3f);
            if (anim == null) return;

            if (walking) { Loop(Walk); return; }
            if (tree == null || site.Stall != "" || impact < 0f) { Loop(Rest); return; }
            // Faster than one clip per item (a rich tree, a fast game): the swing speeds up to fit.
            float speed = Mathf.Max(1f, clipLength * rate);
            float toHit = (1f - shown) / rate, sinceHit = shown / rate;
            if (toHit * speed <= impact) Swing(impact - toHit * speed);
            else if (sinceHit * speed <= clipLength - impact) Swing(impact + sinceHit * speed);
            else Loop(Rest);
        }

        // Follows the sim's progress between its ticks: the sim moves it 20 times a second, the screen
        // up to 60. Paused, it stays where it is.
        float ReadProgress(float progress)
        {
            float now = Time.time;
            if (!Mathf.Approximately(progress, lastProgress))
            {
                float moved = progress - lastProgress;
                if (moved < 0f) moved += 1f;
                float took = now - lastChange;
                if (took > 0.001f && took < 1f && moved > 0f && moved < 0.5f) rate = Mathf.Lerp(rate, Mathf.Max(0.05f, moved / took), 0.3f);
                lastProgress = progress;
                lastChange = now;
            }
            return Mathf.Clamp01(progress + rate * Mathf.Min(now - lastChange, 0.1f));
        }

        void Swing(float time)
        {
            if (playing != Chop)
            {
                playing = Chop;
                anim.CrossFade(Chop, 0.08f);
            }
            var state = anim[Chop];
            state.speed = 0f;
            state.time = time;
        }

        void Loop(string clip)
        {
            if (playing == clip || anim[clip] == null) return;
            playing = clip;
            anim[clip].speed = 1f;
            anim.CrossFade(clip, 0.2f);
        }

        void Hide()
        {
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
            playing = "";
        }

        public void Remove() => Object.Destroy(root.gameObject);
    }
}
