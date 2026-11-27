using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The moving parts of the golden oak workshops, driven from the sim: each part is its own object at
    // its pivot, named <file>_<job> (Art/Models/oak/README.md). They move while the building works (the
    // sim names no stall for it) and ease to rest when it stops. The towers' parts are TowerMotion's,
    // the core's crystal is the hearth's own.
    public sealed class OakMotion
    {
        enum Job { Spin, Chop, Breathe, Slide, Tip, Goods }

        sealed class Part
        {
            public Transform T;
            public Job Job;
            public Vector3 Axis, Pos0, Scale0;
            public Quaternion Rot0;
            public float Rate, Reach, Speed, Angle, Phase;
            // A windlass with its rope and bucket (the mine): the drum winds the bucket up and lets it down.
            public Transform Rope, Bucket;
            public Vector3 RopeScale0, BucketPos0;
        }

        // The mine's drum (README): radius 0.1, the bucket rises 0.1 per radian up to 0.44, the rope hangs 0.52.
        const float DrumRadius = 0.1f, BucketTop = 0.44f, RopeLength = 0.52f, WindsPerSecond = 0.2f;

        sealed class Entry { public Transform Root; public readonly List<Part> Parts = new List<Part>(); }

        readonly Dictionary<int, Entry> byId = new Dictionary<int, Entry>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();

        // What each kind of part does: the end of its name, how it moves, about which local axis, how
        // fast (degrees a second for a spin, cycles a second otherwise) and how far.
        static readonly (string end, Job job, Vector3 axis, float rate, float reach)[] Jobs =
        {
            ("_blade", Job.Spin, Vector3.right, 900f, 0f),   // the axle along local x: the blade stands along the path (Yassine, 8 Nov evening)
            ("_wheel", Job.Spin, Vector3.right, 240f, 0f),
            ("_windlass", Job.Spin, Vector3.right, 120f, 0f),
            ("_dummy", Job.Spin, Vector3.up, 90f, 0f),
            ("_spindle", Job.Spin, Vector3.forward, 600f, 0f),   // 18 Nov (feel 1f02d468): the stick maker's spindle, about local z
            ("_axe", Job.Chop, Vector3.right, 1.1f, -40f),
            ("_hammer", Job.Chop, Vector3.forward, 1.4f, 35f),
            ("_fire", Job.Breathe, Vector3.one, 9f, 0.14f),
            ("_vise", Job.Slide, Vector3.right, 0.6f, 0.08f),
            ("_crate", Job.Tip, Vector3.right, 1f, -22f),
            ("_goods", Job.Goods, Vector3.zero, 0f, 0f),
        };

        public void Show(RenderSnapshot s, BuildingRenderer buildings, IReadOnlyList<string> kindNames)
        {
            seen.Clear();
            float t = WorldKit.GameTime, dt = WorldKit.GameDt;   // frozen while paused
            int stored = 0;
            for (int k = 0; k < s.Pile.Length; k++) stored += s.Pile[k];
            for (int i = 0; i < s.BuildingCount; i++)
            {
                string kind = WorldKit.KindName(kindNames, s.BuildingKind[i]);
                if (kind == null || s.BuildingWrecked[i] || LookTable.BuildingIs(kind, "fire") || TowerMotion.IsTower(kind) || TowerMotion.FeelMoves(kind) || LookTable.BuildingIs(kind, "ownMotion")) continue;   // FTT-339: a machine whose row says ownMotion is moved by the maker pass
                var root = buildings.Find(s.BuildingId[i]);
                if (root == null) continue;
                int id = s.BuildingId[i];
                if (!byId.TryGetValue(id, out var e) || e.Root != root) { e = Make(root); byId[id] = e; }
                seen.Add(id);
                if (e.Parts.Count == 0) continue;
                bool working = !s.BuildingRising[i] && s.BuildingStall[i] == 0;
                foreach (var p in e.Parts) Move(p, working, stored > 0, t, dt);
            }
            gone.Clear();
            foreach (var id in byId.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) byId.Remove(id);
        }

        static Entry Make(Transform root)
        {
            var e = new Entry { Root = root };
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr == root) continue;
                foreach (var (end, job, axis, rate, reach) in Jobs)
                {
                    if (!tr.name.EndsWith(end) || !UnderFile(tr, tr.name.Substring(0, tr.name.Length - end.Length))) continue;
                    // The point maker's hammer lifts about local x (feel 1f02d468: rx +35), not z as the forge's does.
                    var partAxis = end == "_hammer" && tr.name == "point_maker_hammer" ? Vector3.right : axis;
                    var part = new Part { T = tr, Job = job, Axis = partAxis, Rate = rate, Reach = reach, Pos0 = tr.localPosition, Rot0 = tr.localRotation, Scale0 = tr.localScale, Phase = Random.value };
                    if (end == "_windlass")
                    {
                        string file = tr.name.Substring(0, tr.name.Length - end.Length);
                        part.Rope = Oak.Find(root, file + "_rope");
                        part.Bucket = Oak.Find(root, file + "_bucket");
                        if (part.Rope != null) part.RopeScale0 = part.Rope.localScale;
                        if (part.Bucket != null) part.BucketPos0 = part.Bucket.localPosition;
                    }
                    e.Parts.Add(part);
                    break;
                }
            }
            return e;
        }

        // Only an oak model's own parts: the model's root object carries the file name (Oak.Make). A stone
        // model (<file>_stone) keeps the oak part names under its own root, so that root counts too.
        static bool UnderFile(Transform tr, string file)
        {
            string stone = file + "_stone", iron = file + "_iron", plank = file + "_plank";   // 19 Nov: feel's plank tier (arrow tower) keeps the part names too
            // Any tier model of this file (content's tiers name <file>_<tier>) keeps the part names under its own root.
            for (var up = tr.parent; up != null; up = up.parent) if (up.name == file || up.name == stone || up.name == iron || up.name == plank || up.name.StartsWith(file + "_")) return true;
            return false;
        }

        static void Move(Part p, bool working, bool stored, float t, float dt)
        {
            switch (p.Job)
            {
                case Job.Spin when p.Bucket != null:
                {
                    // Winds the bucket up to the drum and lets it back down, the drum turning only as far as the
                    // rope it takes in; the rope stays tied at the drum and gets shorter as the bucket rises.
                    p.Speed = Mathf.MoveTowards(p.Speed, working ? 1f : 0f, 2f * dt);
                    p.Phase = Mathf.Repeat(p.Phase + WindsPerSecond * p.Speed * dt, 1f);
                    float wound = BucketTop / DrumRadius * (0.5f - 0.5f * Mathf.Cos(p.Phase * Mathf.PI * 2f));   // radians
                    if (p.Speed <= 0f && !working) wound = p.Angle;   // stopped: hold where it is
                    p.Angle = wound;
                    float rise = DrumRadius * wound;
                    p.T.localRotation = p.Rot0 * Quaternion.AngleAxis(wound * Mathf.Rad2Deg, p.Axis);
                    p.Bucket.localPosition = p.BucketPos0 + Vector3.up * rise;
                    if (p.Rope != null) p.Rope.localScale = new Vector3(p.RopeScale0.x, p.RopeScale0.y * (RopeLength - rise) / RopeLength, p.RopeScale0.z);
                    break;
                }
                case Job.Spin:
                    // Spins up and runs down over about half a second, never jumps.
                    p.Speed = Mathf.MoveTowards(p.Speed, working ? p.Rate : 0f, p.Rate * 2f * dt);
                    p.Angle = Mathf.Repeat(p.Angle + p.Speed * dt, 360f);
                    p.T.localRotation = p.Rot0 * Quaternion.AngleAxis(p.Angle, p.Axis);
                    break;
                case Job.Chop:
                {
                    // Lifted slowly over three quarters of a stroke, dropped fast in the last quarter.
                    float phase = Mathf.Repeat(t * p.Rate + p.Phase, 1f);
                    float up = phase < 0.75f ? phase / 0.75f : 1f - (phase - 0.75f) / 0.25f;
                    p.Speed = Mathf.MoveTowards(p.Speed, working ? 1f : 0f, 2f * dt);
                    p.T.localRotation = p.Rot0 * Quaternion.AngleAxis(p.Reach * up * p.Speed, p.Axis);
                    break;
                }
                case Job.Breathe:
                {
                    // A fire flickers big while the building works and burns low as embers when it waits.
                    p.Speed = Mathf.MoveTowards(p.Speed, working ? 1f : 0.55f, dt);
                    float flicker = 1f + p.Reach * (Mathf.Sin(t * p.Rate + p.Phase * 6f) * 0.7f + Mathf.Sin(t * p.Rate * 2.6f) * 0.3f);
                    p.T.localScale = p.Scale0 * (p.Speed * flicker);
                    break;
                }
                case Job.Slide:
                {
                    p.Speed = Mathf.MoveTowards(p.Speed, working ? 1f : 0f, 2f * dt);
                    float closed = 0.5f + 0.5f * Mathf.Sin((t * p.Rate + p.Phase) * Mathf.PI * 2f);
                    p.T.localPosition = p.Pos0 + p.Axis * (p.Reach * closed * p.Speed);
                    break;
                }
                case Job.Tip:
                {
                    // Tips down the chute once a second while giving, then rocks back.
                    float phase = Mathf.Repeat(t * p.Rate + p.Phase, 1f);
                    float down = phase < 0.3f ? Mathf.Sin(phase / 0.3f * Mathf.PI) : 0f;
                    p.Speed = Mathf.MoveTowards(p.Speed, working ? 1f : 0f, 2f * dt);
                    p.T.localRotation = p.Rot0 * Quaternion.AngleAxis(p.Reach * down * p.Speed, p.Axis);
                    break;
                }
                case Job.Goods:
                    if (p.T.gameObject.activeSelf != stored) p.T.gameObject.SetActive(stored);
                    break;
            }
        }
    }
}
