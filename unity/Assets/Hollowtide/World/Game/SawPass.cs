using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The sawmill's whole pass, drawn by world (7 Nov, open machine picks, sawmill O2 A): a bundle that
    // arrives by belt rides in from the entry edge along the table at belt speed and waits at the blade;
    // when the sim makes a plank the bundles at the blade split lengthwise into two halves, and the
    // halves ride on to the exit edge, where the sim's plank leaves on the output belt. The blade spins
    // fast only while a bundle is at it. The table's travel line is the model's local z: in at -z, out at
    // +z, the blade at the middle. Feel draws no hops on the sawmill (Workshop keeps it on its list).
    public sealed class SawPass
    {
        const float Spacing = 0.7f, AtBlade = 0.35f, SplitApart = 0.35f, OutSeconds = 0.3f, FastBlade = 1400f, IdleBlade = 60f;
        const int MostShown = 3;

        sealed class Bundle { public Transform A, B; public float Along, OutSpeed; public bool Split; public float SplitAt; }
        sealed class Saw
        {
            public Transform Root, Blade;
            public float Half, BladeAngle, LineAt = -9f;
            // The way in and the way out, from the centre to the edge, in the world: from the belts that end at
            // the table and start from it (any side can be either). Until belts are seen, the model's -z to +z.
            public Vector3 InDir, OutDir;
            public readonly List<Bundle> Bundles = new List<Bundle>();
        }

        readonly Dictionary<int, Saw> saws = new Dictionary<int, Saw>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly Transform parent;

        // Test runs with -sawshots <folder>: the camera on the first sawmill, and four pictures of the
        // first bundle (saw-1-entering, saw-2-at-blade, saw-3-split, saw-4-leaving).
        string shotFolder;
        Bundle watched;
        int shotsTaken;
        float nextStallLog, nextSawLog;
        void Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotFolder, name + ".png"));
            Debug.Log("saw shot: " + name + " at " + Time.time.ToString("F2"));
            shotsTaken++;
        }

        public SawPass(Transform parent)
        {
            this.parent = parent;
            if (TestRun.Muted)
            {
                var args = System.Environment.GetCommandLineArgs();
                int at = System.Array.IndexOf(args, "-sawshots");
                if (at >= 0 && at + 1 < args.Length) { shotFolder = args[at + 1]; System.IO.Directory.CreateDirectory(shotFolder); }
            }
            FeelHooks.BeltItemArrived += Arrived;
            FeelHooks.BuildingProduced += Produced;
        }

        public void Dispose()
        {
            FeelHooks.BeltItemArrived -= Arrived;
            FeelHooks.BuildingProduced -= Produced;
            Clear();
        }

        public void Clear()
        {
            foreach (var s in saws.Values) foreach (var b in s.Bundles) Drop(b);
            saws.Clear();
        }

        // Every frame, after OakMotion (this sets the blade's turn over its spin).
        public void Show(RenderSnapshot snap, BuildingRenderer buildings, IReadOnlyList<string> kindNames)
        {
            seen.Clear();
            float dt = Time.deltaTime, speed = 1.5f * snap.BeltSpeedScale * FeelHooks.GameSpeed;
            // Test runs: every 2 s, what the lumber camps and sawmills are waiting on, so a dry run says why.
            if (shotFolder != null && Time.time >= nextStallLog)
            {
                nextStallLog = Time.time + 2f;
                for (int i = 0; i < snap.BuildingCount; i++)
                {
                    int k = snap.BuildingKind[i];
                    string kind = k >= 0 && k < kindNames.Count ? kindNames[k] : null;
                    if (kind == "sawmill" || kind == "lumber_camp")
                        Debug.Log($"saw stall: {kind} {snap.BuildingId[i]} at {Time.time:F0}: {RenderSnapshot.StallName(snap.BuildingStall[i]) ?? "working"}, rising {snap.BuildingRising[i]}, belt items {snap.BeltItemCount}");
                }
            }
            for (int i = 0; i < snap.BuildingCount; i++)
            {
                int k = snap.BuildingKind[i];
                if (k < 0 || k >= kindNames.Count || kindNames[k] != "sawmill" || snap.BuildingWrecked[i]) continue;
                int id = snap.BuildingId[i];
                var root = buildings.Find(id);
                if (root == null) continue;
                if (!saws.TryGetValue(id, out var saw) || saw.Root != root)
                {
                    if (saw != null) foreach (var b in saw.Bundles) Drop(b);
                    saw = new Saw { Root = root, Blade = Oak.Find(root, "saw_table_blade"), Half = Mathf.Max(0.5f, snap.BuildingHalf[i]) };
                    saws[id] = saw;
                }
                seen.Add(id);
                if (Time.time - saw.LineAt > 1f) { saw.LineAt = Time.time; Line(saw, snap); }
                // Test runs, every 2 s with the stall line: where the table is, the bundles it draws, and the sim's
                // own belt items within 3 m, each as its distance from the centre along the in line (minus is inside).
                if (shotFolder != null && Time.time >= nextSawLog)
                {
                    var c = new Vector2(snap.BuildingX[i], snap.BuildingY[i]);
                    var inWay = new Vector2(saw.InDir.x, saw.InDir.z);
                    var sb = new System.Text.StringBuilder();
                    sb.Append($"saw look: {id} centre ({c.x:F2}, {c.y:F2}) half {saw.Half:F2} in ({inWay.x:F0}, {inWay.y:F0}), bundles");
                    foreach (var b in saw.Bundles) sb.Append(b.Split ? $" split@{b.Along:F2}" : $" whole@{b.Along:F2}");
                    sb.Append(", belt items within 3 m (along the in line, across):");
                    for (int t = 0; t < snap.BeltItemCount; t++)
                    {
                        var d = new Vector2(snap.ItemX[t], snap.ItemY[t]) - c;
                        if (d.sqrMagnitude > 9f) continue;
                        float along = Vector2.Dot(d, inWay), across = Mathf.Abs(d.x * inWay.y - d.y * inWay.x);
                        sb.Append($" {along - saw.Half:F2}/{across:F2}");
                    }
                    Debug.Log(sb.ToString());
                }
                Step(saw, speed, dt);
            }
            if (shotFolder != null && Time.time >= nextSawLog) nextSawLog = Time.time + 2f;
            gone.Clear();
            foreach (var id in saws.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { foreach (var b in saws[id].Bundles) Drop(b); saws.Remove(id); }
        }

        void Step(Saw saw, float speed, float dt)
        {
            float blade = saw.Half, exit = saw.Half * 2f;
            bool cutting = false;
            float ahead = float.MaxValue;
            for (int n = 0; n < saw.Bundles.Count; n++)
            {
                var b = saw.Bundles[n];
                if (b.Split)
                {
                    b.Along += Mathf.Max(speed, b.OutSpeed) * dt;
                    if (b.Along - blade < 0.5f) cutting = true;
                }
                else
                {
                    // Up to the blade, never into the bundle ahead of it.
                    float stop = Mathf.Min(blade, ahead - Spacing);
                    b.Along = Mathf.Min(b.Along + speed * dt, Mathf.Max(b.Along, stop));
                    ahead = b.Along;
                    if (blade - b.Along < AtBlade) cutting = true;
                }
            }
            for (int n = saw.Bundles.Count - 1; n >= 0; n--)
                if (saw.Bundles[n].Split && saw.Bundles[n].Along >= exit) { Drop(saw.Bundles[n]); saw.Bundles.RemoveAt(n); }
            foreach (var b in saw.Bundles) Place(saw, b);
            if (shotFolder != null)
            {
                if (watched == null && saw.Bundles.Count > 0) watched = saw.Bundles[0];
                if (watched != null && saw.Bundles.Contains(watched))
                {
                    WorldGame.LookAt = new Vector2(saw.Root.position.x, saw.Root.position.z);
                    WorldGame.LookDistance = 9f;
                    if (shotsTaken == 0 && watched.Along >= 0.3f) Shot("saw-1-entering");
                    else if (shotsTaken == 1 && !watched.Split && blade - watched.Along < 0.1f) Shot("saw-2-at-blade");
                    else if (shotsTaken == 2 && watched.Split && watched.Along - watched.SplitAt > 0.15f) Shot("saw-3-split");
                    else if (shotsTaken == 3 && watched.Split && exit - watched.Along < 0.25f) Shot("saw-4-leaving");
                }
            }
            if (saw.Blade != null)
            {
                saw.BladeAngle += (cutting ? FastBlade : IdleBlade) * dt * Mathf.Max(1, FeelHooks.GameSpeed);
                saw.Blade.localRotation = Quaternion.AngleAxis(saw.BladeAngle, Vector3.right);
            }
        }

        // Along runs 0 at the entry edge, Half at the centre (the blade), 2 Half at the exit edge.
        void Place(Saw saw, Bundle b)
        {
            var look = FeelHooks.Item(b.Split ? "plank" : "wood") ?? FeelHooks.Item("wood");
            float lift = BeltRenderer.Top + (look.HasValue ? look.Value.Lift : 0f);
            var centre = saw.Root.position + Vector3.up * lift;
            bool inHalf = b.Along < saw.Half;
            var way = inHalf ? -saw.InDir : saw.OutDir;
            var at = inHalf ? centre + saw.InDir * (saw.Half - b.Along) : centre + saw.OutDir * (b.Along - saw.Half);
            var turn = Quaternion.LookRotation(way, Vector3.up) * (look.HasValue ? look.Value.Turn : Quaternion.identity);
            if (!b.Split) { b.A.SetPositionAndRotation(at, turn); return; }
            // The halves ease apart over the first 0.2 m after the cut.
            var side = Vector3.Cross(Vector3.up, way).normalized * (SplitApart * Mathf.Clamp01((b.Along - b.SplitAt) / 0.15f));
            b.A.SetPositionAndRotation(at - side, turn);
            b.B.SetPositionAndRotation(at + side, turn);
        }

        // The belt tile whose far end touches the table brings the bundles in; the one whose near end
        // touches it takes them out. Their sides set the travel line through the blade.
        static void Line(Saw saw, RenderSnapshot s)
        {
            var c = new Vector2(saw.Root.position.x, saw.Root.position.z);
            float edge = saw.Half + 0.6f;
            Vector2? inAt = null, outAt = null;
            for (int i = 0; i < s.BeltCount; i++)
            {
                var from = new Vector2(s.BeltFromX[i], s.BeltFromY[i]);
                var to = new Vector2(s.BeltToX[i], s.BeltToY[i]);
                if ((to - c).magnitude <= edge && (from - c).magnitude > (to - c).magnitude) inAt ??= to;
                if ((from - c).magnitude <= edge && (to - c).magnitude > (from - c).magnitude) outAt ??= from;
            }
            Vector3 Flat(Vector2 v) { var d = new Vector3(v.x - c.x, 0f, v.y - c.y); return d.sqrMagnitude > 0.01f ? Snap(d) : Vector3.zero; }
            var inDir = inAt.HasValue ? Flat(inAt.Value) : Vector3.zero;
            var outDir = outAt.HasValue ? Flat(outAt.Value) : Vector3.zero;
            if (inDir == Vector3.zero) inDir = outDir != Vector3.zero ? -outDir : -saw.Root.forward;
            if (outDir == Vector3.zero) outDir = -inDir;
            saw.InDir = inDir; saw.OutDir = outDir;
        }

        // To the nearest of the four sides, so the line runs square through the table.
        static Vector3 Snap(Vector3 d) => Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));

        void Arrived(int building, string item, Vector3 at)
        {
            if (item != "wood" || !saws.TryGetValue(building, out var saw)) return;
            int waiting = 0;
            foreach (var b in saw.Bundles) if (!b.Split) waiting++;
            if (waiting >= MostShown) return;   // the rest wait in the hopper, out of sight
            var bundle = new Bundle { A = Make("wood", 1f), Along = 0f };
            if (bundle.A == null) return;
            saw.Bundles.Add(bundle);
        }

        // A plank made: the bundles at the blade (two wood make one plank) split and ride out.
        void Produced(int building, string item, Vector3 at)
        {
            if (!saws.TryGetValue(building, out var saw)) return;
            int cut = 0;
            foreach (var b in saw.Bundles)
            {
                if (b.Split || cut >= 2) continue;
                b.Split = true;
                b.Along = Mathf.Max(b.Along, saw.Half - 0.05f * cut);
                b.SplitAt = b.Along;
                b.OutSpeed = (saw.Half * 2f - b.Along) / OutSeconds;
                // The sim's plank is already on the first output tile: hide it there until the halves arrive.
                var exitTile = saw.Root.position + saw.OutDir * (saw.Half + 0.5f);
                BeltRenderer.Hide(new Vector2(exitTile.x, exitTile.z), 0.75f, OutSeconds);
                var half = Make("plank", 1f);
                if (half != null) { Object.Destroy(b.A.gameObject); b.A = half; b.B = Make("plank", 1f); }
                else b.B = Make("wood", 0.5f);
                cut++;
            }
        }

        Transform Make(string item, float widthScale)
        {
            var look = FeelHooks.Item(item);
            if (!look.HasValue || look.Value.Mesh == null) return null;
            var go = new GameObject("saw " + item);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = look.Value.Mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look.Value.Material;
            var scale = look.Value.Scale;
            go.transform.localScale = new Vector3(scale.x * widthScale, scale.y, scale.z);
            return go.transform;
        }

        static void Drop(Bundle b)
        {
            if (b.A != null) Object.Destroy(b.A.gameObject);
            if (b.B != null) Object.Destroy(b.B.gameObject);
        }
    }
}
