using UnityEngine;

namespace Hollowtide.World
{
    // FTT-339 (his idea of 26 Nov: no people collecting, a designed machine does it): a lumber camp or a mine whose look row says maker "gather"
    // has no walking worker. Each item the rules gather is one move of the machine (the produced event, nothing of its own timing): the mine's
    // beam nods its pick once ("taps"), the camp's crane (row words "crane", "craneRope", "craneHook", "craneReel", "pullSeconds", "treeHeight")
    // turns to the tree the rules are working, casts its rope to the tree top, reels it in, turns back, and its axe bites once ("taps", "tapDelay").
    // Wheels and a balance turn only while the rules say it works ("spins", "swings"). Nothing here names a kind.
    public sealed partial class MakerPass
    {
        public static int PullsStarted;   // checks: crane pulls begun, one per produced event of a gather machine that has a crane

        public sealed class Crane
        {
            public Transform Turn, Rope, Hook, Reel;
            public Quaternion TurnRest, RopeRest, ReelRest;
            public Vector3 RopeScale, ArmLocal, HookOffset;   // the arm's way in the machine's frame, the hook's place below the rope's end (machine frame)
            public float Seconds = 2.4f, RopeLong = 0.3f, TreeHeight = 1.8f, Clock = 99f;
            public int Node;
        }

        static Vector3 AxisOf(string word) => word == "y" ? Vector3.up : word == "z" ? Vector3.forward : Vector3.right;

        static void CraneParts(Maker m, string kind)
        {
            var row = LookTable.Building(kind);
            string name = FeelKinds.Word(kind, "crane");
            if (name == null) return;
            var c = new Crane { Turn = Oak.Find(m.Root, name), Rope = Oak.Find(m.Root, FeelKinds.Word(kind, "craneRope") ?? ""), Hook = Oak.Find(m.Root, FeelKinds.Word(kind, "craneHook") ?? ""), Reel = Oak.Find(m.Root, FeelKinds.Word(kind, "craneReel") ?? "") };
            if (c.Turn == null || c.Rope == null) return;
            c.Seconds = Mathf.Max(0.5f, LookTable.F(row, "pullSeconds", 2.4f)); c.RopeLong = Mathf.Max(0.05f, LookTable.F(row, "ropeLong", 0.3f)); c.TreeHeight = LookTable.F(row, "treeHeight", 1.8f);
            c.TurnRest = c.Turn.localRotation; c.RopeRest = c.Rope.localRotation; c.RopeScale = c.Rope.localScale;
            var inv = Quaternion.Inverse(m.Root.rotation);
            var arm = inv * (c.Rope.position - c.Turn.position); arm.y = 0f;
            c.ArmLocal = arm.sqrMagnitude > 0.0001f ? arm.normalized : Vector3.right;
            if (c.Reel != null) c.ReelRest = c.Reel.localRotation;
            if (c.Hook != null) c.HookOffset = inv * (c.Hook.position - (c.Rope.position + Vector3.down * c.RopeLong));
            m.Cr = c;
        }

        // The rules gathered an item: the crane starts one pull toward the tree it works now.
        static void GatherMade(Maker m)
        {
            if (m.Cr == null) return;
            m.Cr.Clock = 0f; m.Cr.Node = m.Node; PullsStarted++;
        }

        // One pull: turn to the tree (0 to 0.25 of it), cast the rope to its top (to 0.45), reel it in with the reel turning (to 0.7), turn back (to 0.85), rest.
        static void CraneMotion(Maker m, float dt)
        {
            var c = m.Cr;
            c.Clock += dt;
            float u = c.Clock / c.Seconds;
            var tree = c.Node != 0 ? FeelHooks.Node(c.Node) : null;
            if (u >= 1f || tree == null)
            {
                c.Turn.localRotation = c.TurnRest; c.Rope.localRotation = c.RopeRest; c.Rope.localScale = c.RopeScale;
                if (c.Reel != null) c.Reel.localRotation = c.ReelRest;
                if (c.Hook != null) c.Hook.position = c.Rope.position + Vector3.down * c.RopeLong + m.Root.rotation * c.HookOffset;
                return;
            }
            var inv = Quaternion.Inverse(m.Root.rotation);
            var to = inv * (tree.position - c.Turn.position); to.y = 0f;
            float yaw = to.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(c.ArmLocal, to.normalized, Vector3.up) : 0f;
            float turned = u < 0.25f ? Ease(u / 0.25f) : u < 0.7f ? 1f : u < 0.85f ? 1f - Ease((u - 0.7f) / 0.15f) : 0f;
            c.Turn.localRotation = Quaternion.AngleAxis(yaw * turned, Vector3.up) * c.TurnRest;
            var tip = c.Rope.position;   // after the turn
            var hang = tip + Vector3.down * c.RopeLong;
            var top = tree.position + Vector3.up * c.TreeHeight;
            Vector3 end = u < 0.25f || u >= 0.7f ? hang : u < 0.45f ? Vector3.Lerp(hang, top, Ease((u - 0.25f) / 0.2f)) : Vector3.Lerp(top, hang, Ease((u - 0.45f) / 0.25f));
            var way = end - tip;
            if (way.sqrMagnitude > 0.0001f) c.Rope.rotation = Quaternion.FromToRotation(Vector3.down, way.normalized);
            c.Rope.localScale = new Vector3(c.RopeScale.x, c.RopeScale.y * way.magnitude / c.RopeLong, c.RopeScale.z);
            if (c.Hook != null) c.Hook.position = end + m.Root.rotation * c.HookOffset;
            if (c.Reel != null) c.Reel.localRotation = c.ReelRest * Quaternion.AngleAxis(720f * Ease((u - 0.25f) / 0.45f), Vector3.forward);
        }
    }
}
