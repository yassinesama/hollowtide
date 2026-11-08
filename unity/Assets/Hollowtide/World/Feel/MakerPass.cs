using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Every maker's pass, straight through the machine (shift-feel, 8 Nov rule "Makers take in at the back
    // and give out at the front"). An item that arrives by belt rides in from the back edge at belt speed
    // and waits at the working part; when the sim makes the item, what waits there turns into it and it
    // rides out of the front edge, where the sim's own item is hidden until it gets there. In at the
    // model's +z (north at rotation 0) and out at -z, content's maker axis. Each maker shows its work its own way:
    //   sawmill: the bundle splits lengthwise at the blade, which spins fast while a bundle is at it.
    //   mason: the stones wait under the wheel, which spins fast and throws grey dust; out comes a block.
    //   forge: ore and coal side by side in the fire, the ore warms to orange, the coal burns down; the iron
    //     comes out glowing and cools on its way to the edge.
    //   kiln: the items shrink away under the dome and the crystal grows out of the far side, a pale puff.
    //   combiner: the two kinds wait side by side at the vise and slide together; out comes the arrow.
    // Times come only from the sim's arrived and made events and run on game time. Built once world calls
    // Show every frame after OakMotion (this sets the blade's and the wheel's turn over their spin).
    public sealed class MakerPass
    {
        const float Spacing = 0.7f, AtSpot = 0.35f, SplitApart = 0.35f, OutSeconds = 0.3f, Lane = 0.16f;
        const float FastSpin = 1400f, IdleSpin = 60f, WheelFast = 600f, DustEvery = 0.3f, WorkSeconds = 2f, DomeReach = 0.6f;
        const int MostShown = 3;

        sealed class Piece
        {
            public Transform A, B;
            public string Item;
            public float Along, OutSpeed, MadeAt, Work, Side;
            public bool Made;
        }

        sealed class Maker
        {
            public Transform Root, Spinner;
            public string Kind, Stall = "";
            public float Half, SpinAngle, NextDust, OutQueue;
            public Vector3 InDir, OutDir, SpinAxis;
            public readonly List<Piece> Pieces = new List<Piece>();
        }

        static readonly HashSet<string> Kinds = new HashSet<string> { "sawmill", "mason", "forge", "kiln", "combiner" };

        // The one pass world runs, null until world makes it: Workshop draws no hops on a kind this draws.
        static MakerPass live;
        public static bool Draws(string kind) => live != null && Kinds.Contains(kind);

        readonly Dictionary<int, Maker> makers = new Dictionary<int, Maker>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly Transform parent;
        readonly HitEffects dust, frost;
        readonly MaterialPropertyBlock glow = new MaterialPropertyBlock();
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly Color Hot = new Color(1.6f, 0.55f, 0.1f);

        // Test runs with -makershots <folder> <kind>: the camera on the first maker of that kind and four
        // pictures of the first item through it: <kind>-r<turn>-1-entering, -2-at-work, -3-made, -4-leaving.
        string shotFolder, shotKind;
        Piece watched;
        int shotsTaken, shotTurn;
        float secondFrom = -1f, firstAngle;
        float nextCount;

        public MakerPass(Transform parent)
        {
            this.parent = parent;
            // Stone dust: bigger, paler and closer together than a spark, drifting up a little as it shrinks away
            // over 0.4 s (8 Nov, the first pictures read as two specks at the usual camera).
            dust = Puffs(parent, "feel: maker dust", new Color(0.8f, 0.77f, 0.72f, 0.7f), 0.16f, 0.35f, -0.5f, 0.4f);
            frost = Puffs(parent, "feel: kiln frost", new Color(0.7f, 0.88f, 1f, 0.8f), 0.12f, 0.5f, -0.8f, 0.8f);
            if (TestRun.Muted)
            {
                var args = System.Environment.GetCommandLineArgs();
                int at = System.Array.IndexOf(args, "-makershots");
                if (at >= 0 && at + 2 < args.Length) { shotFolder = args[at + 1]; shotKind = args[at + 2]; System.IO.Directory.CreateDirectory(shotFolder); }
            }
            FeelHooks.BeltItemArrived += Arrived;
            FeelHooks.BuildingProduced += Produced;
            live = this;
        }

        static HitEffects Puffs(Transform parent, string name, Color color, float size, float reach, float fall, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<HitEffects>();
            fx.Color = color; fx.Size = size; fx.Reach = reach; fx.Fall = fall; fx.Life = life;
            return fx;
        }

        public void Dispose()
        {
            FeelHooks.BeltItemArrived -= Arrived;
            FeelHooks.BuildingProduced -= Produced;
            Clear();
            if (live == this) live = null;
        }

        public void Clear()
        {
            foreach (var m in makers.Values) foreach (var p in m.Pieces) Drop(p);
            makers.Clear();
            watched = null;
            secondFrom = -1f;
        }

        public void Show()
        {
            seen.Clear();
            // Game time (paused 0, 2x twice as fast); belt speed 1.5 m a game second times the sim's belt scale.
            float dt = Time.deltaTime * FeelHooks.GameSpeed, speed = 1.5f * FeelHooks.BeltSpeedScale;
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                if (site.Wrecked || site.Rising || !Kinds.Contains(site.Kind)) continue;
                var root = FeelHooks.Building(site.BuildingId);
                if (root == null) continue;
                if (!makers.TryGetValue(site.BuildingId, out var m) || m.Root != root)
                {
                    if (m != null) foreach (var p in m.Pieces) Drop(p);
                    m = new Maker { Root = root, Kind = site.Kind, Half = Mathf.Max(0.5f, FeelHooks.BuildingHalf(site.BuildingId)) };
                    m.Spinner = site.Kind == "sawmill" ? Oak.Find(root, "saw_table_blade") : site.Kind == "mason" ? Oak.Find(root, "mason_wheel") : null;
                    // The oak README: the saw blade stands across the items' path, round its axle along local z
                    // (8 Nov); the mason's wheel turns about local x. Both rest unturned in their file, and OakMotion
                    // has already turned them this frame, so their rest is not read back from the object.
                    m.SpinAxis = site.Kind == "sawmill" ? Vector3.forward : Vector3.right;
                    makers[site.BuildingId] = m;
                }
                seen.Add(site.BuildingId);
                m.Stall = site.Stall ?? "";
                Axis(m, site.BuildingId);
                Step(m, speed, dt);
            }
            gone.Clear();
            foreach (var id in makers.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { foreach (var p in makers[id].Pieces) Drop(p); makers.Remove(id); }
        }

        // The back and front, read every frame (a turn shows at once), snapped square to the table: the sim's
        // sides first; when a kind has no single in and out side, the model's turn (content's rotation 0
        // takes in at north, +z, and gives out at south, -z, CONTRACT.md "Maker axis").
        static void Axis(Maker m, int id)
        {
            if (FeelHooks.MakerAxis(id, out var inSide, out var outSide)) { m.InDir = Snap(inSide); m.OutDir = Snap(outSide); return; }
            m.InDir = Snap(m.Root.forward);
            m.OutDir = -m.InDir;
        }

        static Vector3 Snap(Vector3 d) => Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));

        // Along runs 0 at the back edge, Half at the working part, 2 Half at the front edge.
        void Step(Maker m, float speed, float dt)
        {
            float spot = m.Half, exit = m.Half * 2f;
            bool working = false;
            // One queue a lane: an item stops at the spot, or Spacing behind the one ahead of it in its lane.
            ahead[0] = ahead[1] = ahead[2] = float.MaxValue;
            foreach (var p in m.Pieces)
            {
                if (p.Made) { p.Along += Mathf.Max(speed, p.OutSpeed) * dt; continue; }
                int lane = LaneOf(p);
                float stop = Mathf.Min(spot, ahead[lane] - Spacing);
                p.Along = Mathf.Min(p.Along + speed * dt, Mathf.Max(p.Along, stop));
                ahead[lane] = p.Along;
                if (spot - p.Along < AtSpot) { working = true; p.Work += dt; }
            }
            for (int n = m.Pieces.Count - 1; n >= 0; n--)
                if (m.Pieces[n].Made && m.Pieces[n].Along >= exit) { if (m.Pieces[n] == watched) watched = null; Drop(m.Pieces[n]); m.Pieces.RemoveAt(n); }
            m.OutQueue = Mathf.Max(0f, m.OutQueue - dt);
            foreach (var p in m.Pieces) Place(m, p);
            Spin(m, working, dt);
            if (working && m.Kind == "mason" && Time.time >= m.NextDust)
            {
                m.NextDust = Time.time + DustEvery / Mathf.Max(1, FeelHooks.GameSpeed);
                var at = m.Root.position + Vector3.up * 0.3f;
                if (FeelHooks.InSight(at.x, at.z)) dust.Spawn(at);
            }
            if (shotFolder != null && m.Kind == shotKind)
            {
                // The maker's turn (0 to 3, a quarter each, clockwise from north) goes in every picture's name.
                shotTurn = ((Mathf.RoundToInt(m.Root.eulerAngles.y / 90f) % 4) + 4) % 4;
                Shots(m, spot, exit);
                // Every 2 s, how many items this layer shows on the table, so a crowded picture says whose they are.
                if (Time.time >= nextCount)
                {
                    nextCount = Time.time + 2f;
                    int waiting = 0, made = 0;
                    foreach (var p in m.Pieces) if (p.Made) made++; else waiting++;
                    Debug.Log($"maker count: {m.Kind} at {Time.time:F0}: {waiting} waiting, {made} riding out");
                }
            }
        }

        void Spin(Maker m, bool working, float dt)
        {
            if (m.Spinner == null) return;
            float fast = m.Kind == "mason" ? WheelFast : FastSpin;
            m.SpinAngle = Mathf.Repeat(m.SpinAngle + (working ? fast : IdleSpin) * dt, 360f);
            m.Spinner.localRotation = Quaternion.AngleAxis(m.SpinAngle, m.SpinAxis);
        }

        void Place(Maker m, Piece p)
        {
            var look = FeelHooks.Item(p.Item);
            float lift = BeltRenderer.Top + (look.HasValue ? look.Value.Lift : 0f);
            var centre = m.Root.position + Vector3.up * lift;
            bool inHalf = p.Along < m.Half;
            var way = inHalf ? -m.InDir : m.OutDir;
            var at = inHalf ? centre + m.InDir * (m.Half - p.Along) : centre + m.OutDir * (p.Along - m.Half);
            var turn = Quaternion.LookRotation(way, Vector3.up) * (look.HasValue ? look.Value.Turn : Quaternion.identity);
            var across = Vector3.Cross(Vector3.up, way).normalized;
            float side = p.Side;
            // The combiner's two kinds slide together while the vise works.
            if (m.Kind == "combiner" && !p.Made) side *= 1f - 0.6f * Mathf.Clamp01(p.Work / WorkSeconds);
            at += across * side;
            float size = 1f;
            if (m.Kind == "kiln")
                size = p.Made ? Mathf.Clamp01((p.Along - m.Half) / DomeReach) : Mathf.Clamp01((m.Half - p.Along) / DomeReach);
            if (m.Kind == "forge" && !p.Made && p.Item == "coal") size = 1f - 0.5f * Mathf.Clamp01(p.Work / WorkSeconds);
            Set(p.A, at, turn, size);
            if (m.Kind == "sawmill" && p.Made && p.B != null)
            {
                var apart = across * (SplitApart * Mathf.Clamp01((p.Along - p.MadeAt) / 0.15f));
                p.A.position = at - apart;
                Set(p.B, at + apart, turn, size);
            }
            if (m.Kind == "forge") Glow(p, m);
        }

        static void Set(Transform t, Vector3 at, Quaternion turn, float size)
        {
            t.SetPositionAndRotation(at, turn);
            bool show = size > 0.02f;
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            if (show) t.localScale = Base(t) * size;
        }

        // The scale an item was made at, kept on the first frame so a shrink can always come back.
        static readonly Dictionary<Transform, Vector3> bases = new Dictionary<Transform, Vector3>();
        static Vector3 Base(Transform t) { if (!bases.TryGetValue(t, out var s)) { s = t.localScale; bases[t] = s; } return s; }

        // Ore warms to orange in the fire; the iron leaves glowing and cools by the front edge.
        void Glow(Piece p, Maker m)
        {
            float heat = p.Made ? 1f - Mathf.Clamp01((p.Along - m.Half) / m.Half) : p.Item == "iron_ore" ? Mathf.Clamp01(p.Work / WorkSeconds) : 0f;
            var r = p.A.GetComponent<MeshRenderer>();
            if (r == null) return;
            r.GetPropertyBlock(glow);
            glow.SetColor(Emission, Hot * heat);
            r.SetPropertyBlock(glow);
        }

        // Lanes by index: 0 left, 1 right, 2 the middle of a one kind maker. Reused, never kept between calls.
        readonly float[] ahead = new float[3];
        readonly int[] room = new int[3];
        static int LaneOf(Piece p) => p.Side < 0f ? 0 : p.Side > 0f ? 1 : 2;

        // Which side of the table an item waits on: the first of a two kind recipe left, the other right.
        static float SideOf(string kind, string item)
        {
            switch (kind)
            {
                case "forge": return item == "iron_ore" ? -Lane : Lane;
                case "kiln": return item == "lapis" ? -Lane : Lane;
                case "combiner": return item == "plank" || item == "wood" ? -Lane : Lane;   // planks since 8 Nov
                default: return 0f;
            }
        }

        void Arrived(int building, string item, Vector3 at)
        {
            if (!makers.TryGetValue(building, out var m)) return;
            // A jammed maker (its output has nowhere to go) shows what it already has and takes no more.
            if (m.Stall == "output_full") return;
            float side = SideOf(m.Kind, item);
            // At most three on the table, counting what rides out; a two kind maker keeps room for the other
            // kind (two a lane). The rest wait in the hopper, out of sight.
            int onTable = m.Pieces.Count, inLane = 0;
            foreach (var p in m.Pieces) if (!p.Made && p.Side == side) inLane++;
            if (onTable >= MostShown || inLane >= (side != 0f ? 2 : MostShown)) return;
            var a = Make(item, 1f);
            if (a == null) return;
            m.Pieces.Add(new Piece { A = a, Item = item, Side = side });
        }

        // An item made: what waits at the working part goes into it, and it rides out of the front.
        void Produced(int building, string item, Vector3 at)
        {
            if (!makers.TryGetValue(building, out var m)) return;
            if (m.Kind == "sawmill") { Saw(m); return; }
            // The leading item of each lane goes in (the one at the working part, or the next on its way),
            // the mason takes its two stones. Items still in the hopper are not shown, so fewer may go.
            room[0] = 1; room[1] = 1; room[2] = m.Kind == "mason" ? 2 : 1;
            for (int n = 0; n < m.Pieces.Count; n++)
            {
                var p = m.Pieces[n];
                if (p.Made) continue;
                int lane = LaneOf(p);
                if (room[lane] == 0) continue;
                room[lane]--;
                if (p == watched) watched = null;
                Drop(p);
                m.Pieces.RemoveAt(n--);
            }
            var look = Make(item, 1f);
            if (look == null) return;
            // A second item made in the same breath (an iron arrow gives two) starts a little behind the first.
            float queued = m.OutQueue, start = m.Half - queued / OutSeconds * Spacing;
            m.OutQueue += OutSeconds;
            var became = new Piece { A = look, Item = item, Made = true, Along = start, MadeAt = m.Half };
            became.OutSpeed = (m.Half * 2f - start) / (OutSeconds + queued);
            m.Pieces.Add(became);
            if (watched == null && shotFolder != null && m.Kind == shotKind && shotsTaken == 2) watched = became;
            var exitTile = m.Root.position + m.OutDir * (m.Half + 0.5f);
            BeltRenderer.Hide(new Vector2(exitTile.x, exitTile.z), 0.75f, OutSeconds + queued);
            if (m.Kind == "kiln")
            {
                var top = m.Root.position + Vector3.up * 1.2f;
                if (FeelHooks.InSight(top.x, top.z)) frost.Spawn(top);
            }
        }

        // The saw as world drew it: the bundles at the blade (two wood make one plank) split and ride out.
        void Saw(Maker m)
        {
            int cut = 0;
            foreach (var p in m.Pieces)
            {
                if (p.Made || cut >= 2) continue;
                p.Made = true;
                p.Along = Mathf.Max(p.Along, m.Half - 0.05f * cut);
                p.MadeAt = p.Along;
                p.OutSpeed = (m.Half * 2f - p.Along) / OutSeconds;
                var exitTile = m.Root.position + m.OutDir * (m.Half + 0.5f);
                BeltRenderer.Hide(new Vector2(exitTile.x, exitTile.z), 0.75f, OutSeconds);
                var half = Make("plank", 1f);
                if (half != null) { bases.Remove(p.A); Object.Destroy(p.A.gameObject); p.A = half; p.Item = "plank"; p.B = Make("plank", 1f); }
                else p.B = Make("wood", 0.5f);
                cut++;
            }
        }

        void Shots(Maker m, float spot, float exit)
        {
            // A maker with a spinning part takes one more picture about 0.3 s after the at-work one, so the two
            // show it turning. The saw blade has 12 teeth, 30 degrees apart, and at full speed 0.3 s is exactly two
            // teeth on, which would look the same: so it waits for a frame half a tooth off (up to 0.3 s more).
            if (secondFrom >= 0f && m.Spinner != null && Time.time >= secondFrom)
            {
                float turned = Mathf.Repeat(m.SpinAngle - firstAngle, 30f);
                if ((turned > 8f && turned < 22f) || Time.time >= secondFrom + 0.3f)
                {
                    Shot("2b-at-work-later", false);
                    Debug.Log($"maker spin: {m.Kind} turned {Mathf.Repeat(m.SpinAngle - firstAngle, 360f):F0} degrees between the at-work pictures, about local {(m.SpinAxis == Vector3.forward ? "z" : "x")}");
                    secondFrom = -1f;
                }
            }
            if (shotsTaken >= 4) return;
            if (watched == null || !m.Pieces.Contains(watched))
            {
                if (shotsTaken != 0) return;
                foreach (var p in m.Pieces) if (!p.Made) { watched = p; break; }
                if (watched == null) return;
            }
            WorldGame.LookAt = new Vector2(m.Root.position.x, m.Root.position.z);
            WorldGame.LookDistance = 9f;
            var w = watched;
            if (shotsTaken == 0 && !w.Made && w.Along >= 0.3f) Shot("1-entering");
            else if (shotsTaken == 1 && !w.Made && AtWork(m, w, spot))
            {
                Shot("2-at-work");
                if (m.Spinner != null) { secondFrom = Time.time + 0.3f; firstAngle = m.SpinAngle; }
            }
            else if (shotsTaken == 2 && w.Made && w.Along - w.MadeAt > 0.15f) Shot("3-made");
            else if (shotsTaken == 3 && w.Made && exit - w.Along < 0.25f) Shot("4-leaving");
        }

        // The second picture: at the blade, half way through the fire or the vise, half gone under the dome.
        static bool AtWork(Maker m, Piece w, float spot)
        {
            switch (m.Kind)
            {
                case "sawmill": return spot - w.Along < 0.1f;
                case "kiln": return w.Along >= spot - DomeReach / 2f;
                case "mason": return w.Work >= 0.4f;
                default: return w.Work >= WorkSeconds / 2f;
            }
        }

        void Shot(string name, bool counts = true)
        {
            string file = shotKind + "-r" + shotTurn + "-" + name;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotFolder, file + ".png"));
            Debug.Log("maker shot: " + file + " at " + Time.time.ToString("F2"));
            if (counts) shotsTaken++;
        }

        Transform Make(string item, float widthScale)
        {
            var look = FeelHooks.Item(item);
            if (!look.HasValue || look.Value.Mesh == null) return null;
            var go = new GameObject("maker " + item);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = look.Value.Mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look.Value.Material;
            var scale = look.Value.Scale;
            go.transform.localScale = new Vector3(scale.x * widthScale, scale.y, scale.z);
            return go.transform;
        }

        static void Drop(Piece p)
        {
            if (p.A != null) { bases.Remove(p.A); Object.Destroy(p.A.gameObject); }
            if (p.B != null) { bases.Remove(p.B); Object.Destroy(p.B.gameObject); }
        }
    }
}
