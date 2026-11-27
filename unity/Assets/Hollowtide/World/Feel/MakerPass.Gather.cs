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
        public static readonly System.Collections.Generic.Dictionary<int, int> PullsBy = new System.Collections.Generic.Dictionary<int, int>();   // checks: crane pulls begun, by building id
        public static Vector3 RopeDrawnEnd, RopeWantedEnd, RopeTreeTop; public static bool RopeFlying;   // checks: where the drawn rope really ends, where it should end, the tree top it casts at, and whether it is casting now
        public static int RopePullsDone; public static float RopeWorst;   // checks: whole pulls played, and the worst of each pull's nearest approach of the drawn rope end to its tree top, in metres
        public static int PullsStarted;   // checks: crane pulls begun, one per produced event of a gather machine that has a crane

        public sealed class Crane
        {
            public Transform Turn, Rope, Hook, Reel;
            public Quaternion TurnRest, RopeRest, ReelRest;
            public Vector3 RopeScale, ArmLocal, HookOffset;   // the arm's way in the machine's frame, the hook's place below the rope's end (machine frame)
            public float Seconds = 2.4f, RopeLong = 0.3f, TreeHeight = 1.8f, Clock = 99f;
            public int Node; public Vector3 From, To; public float Sign, Closest = 99f; public bool Counted;   // Sign: which way a positive turn of the crane moves its arm in the world (1, or -1 on a mirrored model), found on its first pull
        }

        static Vector3 AxisOf(string word) => word == "y" ? Vector3.up : word == "z" ? Vector3.forward : Vector3.right;

        static void CraneParts(Maker m, string kind)
        {
            var row = LookTable.Building(kind);
            string name = FeelKinds.Word(kind, "crane");
            if (name == null) return;
            var c = new Crane { Turn = Oak.FindPart(m.Root, name), Rope = Oak.FindPart(m.Root, FeelKinds.Word(kind, "craneRope") ?? ""), Hook = Oak.FindPart(m.Root, FeelKinds.Word(kind, "craneHook") ?? ""), Reel = Oak.FindPart(m.Root, FeelKinds.Word(kind, "craneReel") ?? "") };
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

        // FTT-367 (his words: "the hook only comes once in many hits, to fetch a new tree"): the crane works only when the rules pull a full tree onto the camp's
        // spot (event NodePulled, FeelHooks.NodePulled). The tree stays where it stood until the hook has it, rides the hook to the spot, and the crane lets go.
        void Pulled(int node, int building, Vector3 from, Vector3 to)
        {
            if (!makers.TryGetValue(building, out var m) || m.Cr == null) return;
            var c = m.Cr;
            c.Clock = 0f; c.Node = node; c.From = from; c.To = to; c.Closest = 99f; c.Counted = false;
            PullsStarted++; PullsBy[building] = (PullsBy.TryGetValue(building, out int n) ? n : 0) + 1;
        }

        static float Smooth(float t) => Ease(Mathf.Clamp01(t));

        // One pull: turn to the tree (0 to 0.2 of it), cast the rope to its top (to 0.4), reel it in: the tree rides the hook from where it stood to the camp's spot while the arm
        // follows it (to 0.8), let go and turn back (to 0.9), rest.
        static void CraneMotion(Maker m, float dt)
        {
            var c = m.Cr;
            c.Clock += dt;
            float u = c.Clock / c.Seconds;
            if (u >= 1f || c.Node == 0)
            {
                if (!c.Counted && c.Closest < 98f) { c.Counted = true; RopePullsDone++; RopeWorst = Mathf.Max(RopeWorst, c.Closest); }
                c.Turn.localRotation = c.TurnRest; c.Rope.localRotation = c.RopeRest; c.Rope.localScale = c.RopeScale;
                if (c.Reel != null) c.Reel.localRotation = c.ReelRest;
                if (c.Hook != null) c.Hook.position = c.Rope.position + Vector3.down * c.RopeLong + m.Root.rotation * c.HookOffset;
                if (u >= 1f && c.Node != 0) { WorldGame.TreeRides.Remove(c.Node); c.Node = 0; }
                return;
            }
            // Where the pulled tree is now: still where it stood until the reel, then along an arc to the spot, then there.
            float ride = Smooth((u - 0.4f) / 0.4f);
            var treeAt = Vector3.Lerp(c.From, c.To, ride) + Vector3.up * (1.2f * Mathf.Sin(ride * Mathf.PI));
            WorldGame.TreeRides[c.Node] = new WorldGame.Ride { Pos = treeAt, Until = Time.time + 1f };
            var top = treeAt + Vector3.up * c.TreeHeight;
            // The turn is worked out in the world and applied through the model's own axes, so a model standing mirrored (its file's x is minus the game's x) still turns the right way.
            c.Turn.localRotation = c.TurnRest;
            var armW = c.Rope.position - c.Turn.position; armW.y = 0f;
            if (c.Sign == 0)
            {
                c.Turn.localRotation = Quaternion.AngleAxis(30f, Vector3.up) * c.TurnRest;
                var test = c.Rope.position - c.Turn.position; test.y = 0f;
                c.Sign = Vector3.SignedAngle(armW, test, Vector3.up) > 0f ? 1f : -1f;
                c.Turn.localRotation = c.TurnRest;
            }
            var toW = treeAt - c.Turn.position; toW.y = 0f;
            float yaw = armW.sqrMagnitude > 0.0001f && toW.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(armW, toW, Vector3.up) : 0f;
            float turned = u < 0.2f ? Smooth(u / 0.2f) : u < 0.8f ? 1f : u < 0.9f ? 1f - Smooth((u - 0.8f) / 0.1f) : 0f;
            c.Turn.localRotation = Quaternion.AngleAxis(c.Sign * yaw * turned, Vector3.up) * c.TurnRest;
            var tip = c.Rope.position;   // after the turn
            var hang = tip + Vector3.down * c.RopeLong;
            Vector3 end = u < 0.2f || u >= 0.9f ? hang : u < 0.4f ? Vector3.Lerp(hang, top, Smooth((u - 0.2f) / 0.2f)) : u < 0.8f ? top : Vector3.Lerp(top, hang, Smooth((u - 0.8f) / 0.1f));
            var way = end - tip;
            var localWay = c.Rope.parent.InverseTransformVector(way);   // in the rope's parent's own axes, scale and mirror included
            if (localWay.sqrMagnitude > 0.0001f) c.Rope.localRotation = Quaternion.FromToRotation(c.RopeRest * Vector3.down, localWay.normalized) * c.RopeRest;   // from the way the rope hangs at rest (its own rest turn included), to the way it must go
            c.Rope.localScale = new Vector3(c.RopeScale.x, c.RopeScale.y * localWay.magnitude / c.RopeLong, c.RopeScale.z);
            if (c.Hook != null) c.Hook.position = end + m.Root.rotation * c.HookOffset;
            RopeDrawnEnd = c.Rope.TransformPoint(Vector3.down * c.RopeLong); RopeWantedEnd = end; RopeTreeTop = top; RopeFlying = u >= 0.2f && u < 0.8f;
            if (RopeFlying) c.Closest = Mathf.Min(c.Closest, Vector3.Distance(RopeDrawnEnd, top));
            if (c.Reel != null) c.Reel.localRotation = c.ReelRest * Quaternion.AngleAxis(720f * Smooth((u - 0.2f) / 0.6f), Vector3.forward);
        }
    }
}
