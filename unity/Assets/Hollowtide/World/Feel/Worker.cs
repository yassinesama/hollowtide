using UnityEngine;

namespace Hollowtide.World
{
    // One hooded figure working for one lumber camp or mine. He walks to the tree or rock the building
    // is working and swings at a human pace, one swing a game second, whatever the building's own
    // rate (Yassine, 6 Nov): faster with the game's 2x and 3x, held mid swing when it is paused, and
    // his walk follows the same speed. The item still comes when the sim makes it, so a swing and an
    // item need not line up. He stops when the building stops. He carries nothing and never walks
    // home. A woodcutter has an axe; a miner wears duller clothes and has a pick.
    public sealed class Worker
    {
        const string Chop = Clips.Chop1H, Walk = Clips.WalkA, Rest = Clips.Idle, Sit = Clips.SitFloor;
        const float SwingSeconds = 1f, StampHeight = 0.07f, StampSpeed = 9f;
        const float BodyHeight = 1.9f, WalkSpeed = 2.6f, TreeStandOff = 0.72f, RockGap = 0.35f;
        // Further than this from his spot, he walks (a rock shrinks, so a miner steps in now and then).
        const float Arrived = 0.12f;
        static readonly Color MinerTint = new Color(0.72f, 0.66f, 0.6f);

        static Material axeLook, pickWood, pickIron;

        readonly Transform root;
        readonly Animation anim;
        readonly bool miner;
        string playing = "";
        Vector3 pos;
        bool placed;

        public Worker(Transform parent, bool miner)
        {
            this.miner = miner;
            root = new GameObject(miner ? "miner" : "woodcutter").transform;
            root.SetParent(parent, false);
            var body = WorldKit.Model(root, "Characters/RogueHooded", Resources.Load<Texture2D>("Characters/rogue_texture"), miner ? MinerTint : Color.white, BodyHeight, true);
            anim = body.GetComponentInChildren<Animation>();
            Transform hand = null;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Knife") || t.name.Contains("Crossbow") || t.name.Contains("Throwable")) t.gameObject.SetActive(false);
                if (t.name == "handslot.r") hand = t;
            }
            if (hand != null) { if (miner) GivePick(hand); else GiveAxe(hand); }
            if (anim == null) return;
            foreach (var n in new[] { Walk, Rest, Sit, Chop }) if (anim[n] != null) anim[n].wrapMode = WrapMode.Loop;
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

        // No pick in the models: a handle and a bar, the same way the hero's is made. Sizes are in
        // metres, so the hand's own scale is undone first.
        static void GivePick(Transform hand)
        {
            pickWood ??= WorldKit.Toon(new Color(0.45f, 0.3f, 0.18f), null, 2f);
            pickIron ??= WorldKit.Toon(new Color(0.58f, 0.6f, 0.64f), null, 2f);
            var pick = new GameObject("pick").transform;
            pick.SetParent(hand, false);
            var s = hand.lossyScale;
            pick.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            WorldKit.Box(pick, hand.position + hand.up * 0.2f, hand.rotation, new Vector3(0.06f, 0.7f, 0.06f), pickWood);
            WorldKit.Box(pick, hand.position + hand.up * 0.55f, hand.rotation, new Vector3(0.5f, 0.07f, 0.09f), pickIron);
        }

        public void Tick(in FeelHooks.Worksite site, Rect view)
        {
            var building = FeelHooks.Building(site.BuildingId);
            if (building == null) { Hide(); return; }
            if (!placed) { pos = building.position; placed = true; }
            var tree = site.Node != 0 ? FeelHooks.Node(site.Node) : null;

            Vector3 target = pos, look = Vector3.zero;
            if (tree != null)
            {
                var toCamp = Vector3.ProjectOnPlane(building.position - tree.position, Vector3.up);
                toCamp = toCamp.sqrMagnitude > 0.01f ? toCamp.normalized : Vector3.forward;
                float standOff = miner ? RockCuts.RadiusAt(FeelHooks.NodeLeft(site.Node)) + RockGap : TreeStandOff;
                target = tree.position + toCamp * standOff;
                look = -toCamp;
            }
            var flat = Vector3.ProjectOnPlane(target - pos, Vector3.up);
            bool walking = flat.magnitude > Arrived;
            if (walking)
            {
                look = flat.normalized;
                var next = Vector3.MoveTowards(pos, new Vector3(target.x, pos.y, target.z), WalkSpeed * FeelHooks.GameSpeed * Time.deltaTime);
                pos = WorldKit.ToWorld(next.x, next.z);
            }

            else if (site.Stall == "output_full") look = -look;   // he turns to the camp and waits for it

            bool visible = building.gameObject.activeInHierarchy && view.Contains(new Vector2(pos.x, pos.z));
            if (!visible) { Hide(); return; }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.position = pos;
            if (look.sqrMagnitude > 0.01f) root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(look), walking ? 0.2f : 0.3f);
            if (anim == null) return;

            if (walking)
            {
                Loop(Walk);
                if (anim[Walk] != null) anim[Walk].speed = FeelHooks.GameSpeed;
                return;
            }
            if (tree == null || site.Stall != "" || anim[Chop] == null) { Stalled(tree == null ? "node_empty" : site.Stall); return; }
            Loop(Chop);
            anim[Chop].speed = anim[Chop].length / SwingSeconds * FeelHooks.GameSpeed;
        }

        // He stops and shows why: nothing left to cut, he sits on the ground; the output is full, he
        // stands facing his camp (Tick turns him); frozen, he stamps his feet in the cold.
        void Stalled(string why)
        {
            Loop(why == "node_empty" && anim[Sit] != null ? Sit : Rest);
            if (why == "frozen") root.position = pos + Vector3.up * StampHeight * Mathf.Abs(Mathf.Sin(Time.time * StampSpeed));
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
