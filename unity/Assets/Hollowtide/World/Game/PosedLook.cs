using System.Collections.Generic;
using Hollowtide.Bridge;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (feel's ram carrier and bone catapult): a creature made of rigid parts driven by feel's pose table
    // (World/Resources/World/Poses/<kind>.json, a copy of docs/art/enemies/poses). Each pose lists, per part, moves applied in order
    // about that part's own joint in the model's axes (rx, ry, rz in degrees, move in metres); a child takes its parent's motion first.
    // Every pose is solved once into each part's place and turn in model space, so two poses blend part by part.
    // One GameObject per live monster of the kind, put where the sim has it each frame; the crowd skips the kind.
    public sealed class PosedLook
    {
        public readonly string Kind;
        readonly GameObject source;
        readonly Dictionary<string, Vector3> joints = new Dictionary<string, Vector3>();
        readonly Dictionary<string, (Vector3[] pos, Quaternion[] rot)> solved = new Dictionary<string, (Vector3[], Quaternion[])>();
        readonly Dictionary<string, HashSet<int>> hidden = new Dictionary<string, HashSet<int>>();   // per pose, the parts it hides
        string[] partNames;
        int[] parentOf;   // index into partNames, -1 for a root
        Vector3[] restPos; Quaternion[] restRot;   // model space
        public readonly JObject Notes;
        readonly JObject tableRef;
        public float Scale = 1f;
        bool mirrored;
        float turnSign = 1f;   // fact 2 below; the strike check picks the other sign if the sheet says so
        Vector3 tableOffset;   // the table's frame minus the model's own (the table measures from the feet, the model may not)
        public bool Mirrored => mirrored;
        public Vector3 TableOffset => tableOffset;

        public sealed class Body
        {
            public GameObject Root; public Transform[] Parts;
            public string From, To; public float Blend;   // the pose drawn: From blended toward To by Blend
        }

        PosedLook(string kind, GameObject src, JObject table)
        {
            Kind = kind; source = src;
            Notes = table["notes"] as JObject; tableRef = table;
            foreach (var p in ((JObject)table["joints"]).Properties()) { var a = (JArray)p.Value; joints[p.Name] = new Vector3((float)a[0], (float)a[1], (float)a[2]); }
            // The parts, parents before children, with their rest place in model space.
            var names = new List<string>(); var parents = new List<int>(); var pos = new List<Vector3>(); var rot = new List<Quaternion>();
            void Walk(Transform t, int parent)
            {
                int me = parent;
                if (joints.ContainsKey(t.name))
                {
                    me = names.Count; names.Add(t.name); parents.Add(parent);
                    pos.Add(src.transform.InverseTransformPoint(t.position)); rot.Add(Quaternion.Inverse(src.transform.rotation) * t.rotation);
                }
                foreach (Transform c in t) Walk(c, me);
            }
            Walk(src.transform, -1);
            partNames = names.ToArray(); parentOf = parents.ToArray(); restPos = pos.ToArray(); restRot = rot.ToArray();
            // 19 Nov night (the giant's club came apart from its hand): the table's joints are in Blender's axes; Unity's glTF import
            // mirrors x. Measured on the parts themselves: when the table's x and the part's own x disagree in sign, moves and turns are
            // mirrored (x of a move flipped, turns about y and z flipped), and each part turns about its own pivot (its joint, as feel
            // exports it) rather than the table's number.
            float agree = 0f;
            for (int i = 0; i < partNames.Length; i++) if (joints.TryGetValue(partNames[i], out var j)) agree += j.x * restPos[i].x;
            mirrored = agree < 0f;
            Vector3 sum = Vector3.zero; int counted = 0;
            for (int i = 0; i < partNames.Length; i++) if (joints.TryGetValue(partNames[i], out var tj)) { sum += tj - restPos[i]; counted++; }
            tableOffset = counted > 0 ? sum / counted : Vector3.zero;
            for (int i = 0; i < partNames.Length; i++) joints[partNames[i]] = restPos[i];
            foreach (var p in ((JObject)table["poses"]).Properties()) solved[p.Name] = Solve((JObject)p.Value);
            // 19 Nov (feel's clogger and catapult): ["hide", 1] hides a part in that pose; it is no move.
            foreach (var p in ((JObject)table["poses"]).Properties())
                for (int i = 0; i < partNames.Length; i++)
                    if (p.Value[partNames[i]] is JArray ms) foreach (var m in ms) if ((string)m[0] == "hide" && (float)m[1] != 0f) (hidden.TryGetValue(p.Name, out var h) ? h : hidden[p.Name] = new HashSet<int>()).Add(i);
            StrikeCheck();
        }

        // AXIS FACTS for every posed creature (19 Nov night, the bone giant came out in pieces, then with its shield flat):
        //  1. Blender to Unity: the glTF import mirrors x. A table written in Blender's axes can disagree in sign with the parts' own
        //     places; Solve flips a move's x and the y and z turns when it does (mirrored, logged on load). Joints are taken from the
        //     parts' own pivots, not the table's numbers.
        //  2. Turn direction: the table's numbers go straight into AngleAxis, NOT negated. Negating them (tried 03:19) swung the giant's
        //     club 3.3 m behind it; unity/tools/pose_check.py solves the table offline under every convention and only this one
        //     lands the strike ahead. Run it before any build when a pose table changes.
        //  3. Frames: the table measures from the feet; the model's own root may sit elsewhere. The difference is logged on load.
        // The check: feel writes where the strike lands in notes.strike_point ("the X part local (x, y, z); at <pose> about U m up and
        // A m ahead of the model root"). Solved here and compared; off by more than 0.5 m means the axes are wrong again, a loud warning
        // and StrikeErrors (counted by the scenes).
        public static int StrikeErrors;
        public string StrikeResult { get; private set; }
        void StrikeCheck()
        {
            var note = Notes?["strike_point"]?.ToString();
            if (string.IsNullOrEmpty(note)) return;
            var a = System.Text.RegularExpressions.Regex.Match(note, @"(\w+) part local \(([-\d.]+), ([-\d.]+), ([-\d.]+)\)");
            var b = System.Text.RegularExpressions.Regex.Match(note, @"at (\S+) (?:about |it is at \([^)]*\): )([-\d.]+) m up and ([-\d.]+) m ahead");
            if (!a.Success || !b.Success) { StrikeResult = "strike note not readable: " + note; Debug.LogWarning("PosedLook " + Kind + ": " + StrikeResult); return; }
            float F(System.Text.RegularExpressions.Group g) => float.Parse(g.Value, System.Globalization.CultureInfo.InvariantCulture);
            int i = System.Array.IndexOf(partNames, Kind + "_" + a.Groups[1].Value);
            string poseName = b.Groups[1].Value;
            if (!solved.ContainsKey(poseName)) foreach (var k in solved.Keys) if (k.EndsWith("_" + poseName)) { poseName = k; break; }
            var poseJson = (tableRef["poses"] as JObject)?[poseName] as JObject;
            if (i < 0 || poseJson == null) { StrikeResult = $"strike part {a.Groups[1].Value} or pose {b.Groups[1].Value} missing"; StrikeErrors++; Debug.LogWarning("PosedLook " + Kind + ": " + StrikeResult); return; }
            float up = F(b.Groups[2]), ahead = F(b.Groups[3]);
            var local = new Vector3(F(a.Groups[2]), F(a.Groups[3]), F(a.Groups[4]));
            // Both turn directions, the sheet decides; the other one is logged so a wrong guess shows its numbers.
            string tried = "";
            Vector3 at = Vector3.zero; bool ok = false; float keep = turnSign;
            foreach (var sign in new[] { turnSign, -turnSign })
            {
                turnSign = sign;
                var pose = Solve(poseJson);
                var p = pose.pos[i] + pose.rot[i] * local + tableOffset;
                bool good = Mathf.Abs(p.y - up) < 0.1f && Mathf.Abs(p.z - ahead) < 0.1f;   // feel computes these numbers now: 10 cm
                tried += $" [turns x{sign}: {p.y:0.00} up, {p.z:0.00} ahead, {p.x:0.00} aside]";
                if (good && !ok) { ok = true; at = p; keep = sign; }
            }
            turnSign = keep;
            if (ok && keep != 1f) foreach (var q in ((JObject)tableRef["poses"]).Properties()) solved[q.Name] = Solve((JObject)q.Value);
            StrikeResult = $"strike at {poseName} (sheet {up} up, {ahead} ahead):{tried}: {(ok ? "matches with turns x" + keep : "WRONG AXES")}";
            if (ok) Debug.Log("PosedLook " + Kind + ": " + StrikeResult); else { StrikeErrors++; Debug.LogWarning("PosedLook " + Kind + ": " + StrikeResult); }
        }

        public static PosedLook Load(string kind)
        {
            var src = ArtTable.Model(kind);
            var text = Resources.Load<TextAsset>("World/Poses/" + kind);
            if (src == null || text == null) { Debug.LogWarning($"PosedLook: {kind} has {(src == null ? "no model" : "a model")} and {(text == null ? "no pose table" : "a pose table")}"); return null; }
            var look = new PosedLook(kind, src, JObject.Parse(text.text));
            Debug.Log($"PosedLook: {kind}, {look.partNames.Length} parts, table mirrored against the model: {look.mirrored}, table frame minus model frame {look.tableOffset}");
            return look;
        }

        // 19 Nov, shift-audit: how the kind is presented (move cycle, wind up, strike, height...), the "present" block of its pose table.
        // A kind whose table has one is drawn by PosedPresenter with no code of its own.
        public JObject Present => tableRef["present"] as JObject;
        public static bool HasPresent(string kind)
        {
            var text = Resources.Load<TextAsset>("World/Poses/" + kind);
            return text != null && text.text.Contains("\"present\"");
        }

        public bool Has(string pose) => solved.ContainsKey(pose);

        /// <summary>Where a point of a part (its own local place) stands in a pose, in the body's frame (x right, y up, z ahead of the root,
        /// unscaled); null when the pose or the part is not in the table. The presenter's reach reads how far ahead the strike lands from here.</summary>
        public Vector3? PointIn(string pose, string part, Vector3 local)
        {
            int i = System.Array.IndexOf(partNames, part);
            if (i < 0 || pose == null || !solved.TryGetValue(pose, out var p)) return null;
            return p.pos[i] + p.rot[i] * local + tableOffset;
        }
        public IEnumerable<string> Poses => solved.Keys;

        // One pose: each part's place and turn in model space (parents first, so a child rides on its parent's motion).
        (Vector3[] pos, Quaternion[] rot) Solve(JObject pose)
        {
            int n = partNames.Length;
            var delta = new Matrix4x4[n];
            var outPos = new Vector3[n]; var outRot = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                var parentDelta = parentOf[i] >= 0 ? delta[parentOf[i]] : Matrix4x4.identity;
                var own = Matrix4x4.identity;
                if (pose[partNames[i]] is JArray moves)
                {
                    var joint = parentDelta.MultiplyPoint3x4(joints[partNames[i]]);
                    foreach (var m in moves)
                    {
                        var op = (string)m[0];
                        Matrix4x4 step;
                        if (op == "hide") continue;   // shown or hidden in Pose, never a turn
                        if (op == "move") { var v = (JArray)m[1]; step = Matrix4x4.Translate(new Vector3((mirrored ? -1f : 1f) * (float)v[0], (float)v[1], (float)v[2])); joint = step.MultiplyPoint3x4(joint); }
                        else
                        {
                            // Turn direction: see AXIS FACTS 2 (not negated; turnSign is 1 unless the strike check proves otherwise).
                            float deg = turnSign * (float)m[1] * (mirrored && op != "rx" ? -1f : 1f);
                            // AXIS FACTS 4: a turn is about the part's own axes as they stand after the turns before it and its parent's
                            // (feel's points, 19 Nov: only this matches the giant and the ram within 1 cm; the model's fixed axes miss).
                            var axis = (own * parentDelta).rotation * (op == "rx" ? Vector3.right : op == "ry" ? Vector3.up : Vector3.forward);
                            step = Matrix4x4.Translate(joint) * Matrix4x4.Rotate(Quaternion.AngleAxis(deg, axis)) * Matrix4x4.Translate(-joint);
                        }
                        own = step * own;   // applied in order: each move after the ones before it
                    }
                }
                delta[i] = own * parentDelta;
                outPos[i] = delta[i].MultiplyPoint3x4(restPos[i]);
                outRot[i] = delta[i].rotation * restRot[i];
            }
            return (outPos, outRot);
        }

        public Body Make(Transform parent, Material body, Material glow)
        {
            var go = Object.Instantiate(source, parent, false);
            go.name = Kind;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = r.name.EndsWith("_glow") ? glow : body;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            var parts = new Transform[partNames.Length];
            var all = go.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < partNames.Length; i++) foreach (var t in all) if (t.name == partNames[i]) { parts[i] = t; break; }
            return new Body { Root = go, Parts = parts };
        }

        // Put every part of a body at pose a blended toward pose b by k (0 is a, 1 is b).
        public void Pose(Body b, string a, string to, float k)
        {
            if (!solved.TryGetValue(a, out var pa)) return;
            if (to == null || !solved.TryGetValue(to, out var pb)) { pb = pa; k = 0f; }
            Place(b, pa, pb, k, null, default, default, 0f, a, to, true);
            b.From = a; b.To = to; b.Blend = k;
        }

        // Two blends side by side (feel's giant: the left arm and shield from one pose, everything else from another): parts whose name
        // passes side take side's blend, the rest the main one. Each part keeps its own pose's place, so an arm never mixes with another
        // pose's forearm or held part as long as side names the whole arm.
        public void PoseMix(Body b, string a, string to, float k, System.Func<string, bool> side, string sa, string sto, float sk)
        {
            if (!solved.TryGetValue(a, out var pa) || !solved.TryGetValue(sa, out var spa)) { Pose(b, a, to, k); return; }
            if (to == null || !solved.TryGetValue(to, out var pb)) { pb = pa; k = 0f; }
            if (sto == null || !solved.TryGetValue(sto, out var spb)) { spb = spa; sk = 0f; }
            Place(b, pa, pb, k, side, spa, spb, sk, a, to, false);
        }

        // The one loop both blends share: each part put at its place and turn between two solved poses (the side pair for the
        // parts side names, when there is one). hide: parts the nearer pose hides are switched off, as a plain Pose does.
        void Place(Body b, (Vector3[] pos, Quaternion[] rot) pa, (Vector3[] pos, Quaternion[] rot) pb, float k, System.Func<string, bool> side,
            (Vector3[] pos, Quaternion[] rot) spa, (Vector3[] pos, Quaternion[] rot) spb, float sk, string a, string to, bool hide)
        {
            var root = b.Root.transform;
            for (int i = 0; i < b.Parts.Length; i++)
            {
                var t = b.Parts[i];
                if (t == null) continue;
                bool alt = side != null && side(partNames[i]);
                var p = alt ? Vector3.Lerp(spa.pos[i], spb.pos[i], sk) : Vector3.Lerp(pa.pos[i], pb.pos[i], k);
                var q = alt ? Quaternion.Slerp(spa.rot[i], spb.rot[i], sk) : Quaternion.Slerp(pa.rot[i], pb.rot[i], k);
                t.SetPositionAndRotation(root.TransformPoint(p), root.rotation * q);
                // Hidden by the pose nearer in the blend (the catapult sets its rock after this, by its own clock).
                if (hide && hidden.Count > 0) { var near = k < 0.5f ? a : to ?? a; bool off = hidden.TryGetValue(near, out var hs) && hs.Contains(i); if (t.gameObject.activeSelf == off) t.gameObject.SetActive(!off); }
            }
        }

        public Transform Part(Body b, string name)
        {
            for (int i = 0; i < partNames.Length; i++) if (partNames[i] == name) return b.Parts[i];
            return null;
        }
    }
}
