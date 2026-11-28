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
    public sealed partial class MakerPass
    {
        const float Spacing = 0.7f, AtSpot = 0.35f, OutSeconds = 0.3f, Lane = 0.16f;
        const float FastSpin = 1400f, IdleSpin = 60f, WheelFast = 600f, DustEvery = 0.3f, WorkSeconds = 2f, DomeReach = 0.6f;
        const int MostShown = 3, MostHeld = 2;
        // The saw cuts a bundle when the sim's work is CutAt done, and its halves are fully apart OpenOver later
        // (first pictures: cut at half and apart at the end, the parting too slow to see in 0.3 s).
        const float CutAt = 0.3f, OpenOver = 0.3f;

        sealed class Piece
        {
            public Transform A, B;
            public string Item;
            // What it was before the saw made it (the log a plank stack was cut from): its width parts the two stacks.
            public string From;
            public float Along, OutSpeed, MadeAt, Work, Side, Born;
            public Vector3 Entry, Offset; public bool HasEntry, OffsetSet;   // where the belt item went in: the piece starts there and its offset to its place on the bed closes at EntrySpeed
            public bool Made, Split;   // Split: a bundle the saw has cut in two, its half logs A and B
            public bool Held;          // made, waiting at the working part until the sim says it really left (ItemOut)
            public float LeaveAt;      // a choreographed maker's arrow: real time it goes, a moment after its belt item appeared (so one frame never shows neither)
            public Vector3 Way, Belt; public bool HasBelt; public float SlideAt = -1f;   // Belt: where the rules put its belt item (ItemOut's place), so the piece ends exactly there;   // a gather machine's piece: the side its belt takes it by (the rules' ItemOut says where the belt is), and the work time its slide began
            public float OutAt = -1f;      // a rod machine's fish: real time the rules said it left (its belt item is on its way along the belt from then)
            public float PoppedAt = -1f;   // real time the half logs turned into plank stacks (their bounce)
        }

        sealed class Maker
        {
            public Transform Root, Spinner;
            public bool InView;
            public string Kind, Stall = "";
            public string How;   // how it works its item, the maker word of its look row: saw, wheel, smith, kiln, joiner
            public float Half, SpinAngle, NextDust, OutQueue, Progress;   // Progress: the sim's, 0 to 1 toward the next item
            public Vector3 InDir, OutDir, SpinAxis;
            public Transform Arm, Balance; public Transform[] Wheels; public Vector3 ArmRest;   // the tool words of the look row (FTT-301): the arm that dips once per item made, wheels and a balance that move while it works
            public float Bed;   // the bed's height in metres (the row's bedMetres), 0 when the machine has none
            public float DipClock = 99f, DipMetres, DipSeconds = 0.4f, DipDelay, ToolAngle;
            public Transform Tap; public Quaternion TapRest; public float TapDegrees, TapUp; public float[] TapDown;   // FTT-367: TapUp (row "tapUp") a tool that waits raised that many degrees and smashes down at each item, to its bottom turn for the size of what it hits (row "tapDown": "full,mid,small");    // a part that swings down and back once per item made (a hammer): row words "taps", "tapDegrees"
            public Transform[] Spins; public float[] SpinRates, SpinAngles;             // parts that turn only while it works: row word "spins" ("part:degrees a second, ...")
            public Transform[] Tips; public string TipEnd; public string Tip;           // arrow tips: one shown, the one the last made item names (row words "tips", "tipEnd")
            public Transform Hang; public Quaternion HangRest; public float HookDrop;   // FTT-315: a part that keeps hanging straight down while its parent swings (a fishing line), and how far the hook hangs below it (row words "hangs", "hookDrop")
            public Vector3 TapAxis = Vector3.right; public float TapDelay;   // FTT-339: the axis the tapping part swings about and how long after the item it starts (row words "tapAxis", "tapDelay")
            public List<LaneTool> Lt;   // FTT-372: a laned refiner's tools in pairs (row "laneTools", MakerPass.Lanes.cs)
            public List<OrePart> Ores; public string OreNode = "?";   // FTT-401, MakerPass.Ore.cs
            public float HandLast = -1f; public int HandWrapped; public Vector2 HandKeep; public bool HasKeep; public float Spot; public float HandShare = -1f, HandSeconds; public Vector2 HandTile; public Crane Cr; public int Node; public float PieceWait; public int HeldMax = MostHeld;   // PieceWait: seconds after the item is made before its drawn piece leaves the machine (row word "pieceSeconds", else the dip)
            //   // FTT-339: a gather machine's crane (row words "crane"...) and the node the rules say it works now
            public Choreo Fl;   // FTT-328: a whole cycle played from the rules' progress (the row's "choreo" block), null for a maker without one
            public readonly List<Piece> Pieces = new List<Piece>();
        }

        static HashSet<string> Kinds => FeelKinds.With("maker");   // the kinds whose look row has a maker word

        // The one pass world runs, null until world makes it: Workshop draws no hops on a kind this draws.
        static MakerPass live;
        public static bool Draws(string kind) => live != null && Kinds.Contains(kind);

        readonly Dictionary<int, Maker> makers = new Dictionary<int, Maker>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly Transform parent;
        readonly HitEffects dust, frost;
        MaterialPropertyBlock glowMade;
        MaterialPropertyBlock glow => glowMade ??= new MaterialPropertyBlock();   // made on first use: Unity refuses one made while a MonoBehaviour is being constructed (health B1k)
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
            WarmUp();
            FeelHooks.BeltItemArrived += Arrived;
            FeelHooks.BeltItemPassed += Passed;
            FeelHooks.BuildingProduced += Produced;
            FeelHooks.NodePulled += Pulled;
            FeelHooks.BuildingItemOut += Out;
            live = this;
        }

        static HitEffects Puffs(Transform parent, string name, Color color, float size, float reach, float fall, float life) => HitEffects.Make(parent, name, color, size, reach, fall, life);

        public void Dispose()
        {
            FeelHooks.BeltItemArrived -= Arrived;
            FeelHooks.BeltItemPassed -= Passed;
            FeelHooks.BuildingProduced -= Produced;
            FeelHooks.NodePulled -= Pulled;
            FeelHooks.BuildingItemOut -= Out;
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
            var view = WorldKit.GroundRect(Camera.main, 6f);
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
                    m = new Maker { Root = root, Kind = site.Kind, How = FeelKinds.Word(site.Kind, "maker"), Half = Mathf.Max(0.5f, FeelHooks.BuildingHalf(site.BuildingId)) };
                    m.Spinner = m.How == "saw" ? Oak.Find(root, "saw_table_blade") : m.How == "wheel" ? Oak.Find(root, "mason_wheel") : null;
                    // A wheel turns on its axle, its thinnest way: read from its mesh, so the saw blade turns right
                    // whichever way content stands it (across the path, axle z, 8 Nov afternoon; along it, axle x, 8 Nov
                    // evening). The mason's wheel turns about local x. Both rest unturned in their file, and OakMotion
                    // has already turned them this frame, so their rest is not read back from the object.
                    m.SpinAxis = m.How == "saw" ? Thinnest(m.Spinner, Vector3.forward) : Vector3.right;
                    ToolParts(m, site.Kind);
                    makers[site.BuildingId] = m;
                }
                seen.Add(site.BuildingId);
                m.Stall = site.Stall ?? "";
                m.Progress = site.Progress;
                m.HandShare = site.HandShare; m.HandSeconds = site.HandSeconds; m.HandTile = site.HandTile;
                // The rules' share is the oldest held thing's. When it falls (or the queue empties) that thing is through its wait: it is at the tile until its ItemOut comes, a frame or a tick later,
                // and the share now belongs to the next one (build 34ff9425: the first piece jumped back to the start for that frame, 1.2 m at the camp).
                if (!float.IsNaN(site.HandTile.x)) { m.HandKeep = site.HandTile; m.HasKeep = true; }
                if (m.HandLast >= 0f && site.HandShare < m.HandLast - 0.001f) m.HandWrapped++;
                m.HandLast = site.HandShare;
                m.Node = site.Node;
                // Off the camera's ground view, or in fog: nothing kept (its pieces go back to the pool) and nothing
                // taken in until it is back on screen (14 Nov).
                var p0 = root.position;
                m.InView = shotFolder != null || (root.gameObject.activeInHierarchy && view.Contains(new Vector2(p0.x, p0.z)));
                if (!m.InView)
                {
                    m.HandWrapped = 0; m.HandLast = -1f;
                    if (m.Pieces.Count > 0) { foreach (var p in m.Pieces) { if (p == watched) watched = null; Drop(p); } m.Pieces.Clear(); }
                    continue;
                }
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
            float spot = m.Spot, exit = m.Half * 2f;
            bool working = false;
            if (m.Fl != null) ChoreoLeave(m);
            if (m.Ores != null) OreShow(m);
            // One queue a lane: an item stops at the spot, or Spacing behind the one ahead of it in its lane.
            ahead[0] = ahead[1] = ahead[2] = float.MaxValue;
            foreach (var p in m.Pieces)
            {
                if (p.Made) { if (!p.Held) p.Along += Mathf.Max(speed, p.OutSpeed) * dt; continue; }
                int lane = LaneOf(p);
                float stop = Mathf.Min(spot, ahead[lane] - Spacing);
                p.Along = Mathf.Min(p.Along + speed * dt, Mathf.Max(p.Along, stop));
                ahead[lane] = p.Along;
                // (build 6: a piece waiting at the spot for the rest of its recipe kept the wheels turning while the rules said the maker was stalled)
                if (spot - p.Along < AtSpot && m.Stall == "") { working = true; p.Work += dt; }
            }
            for (int n = m.Pieces.Count - 1; n >= 0; n--)
                if (m.Pieces[n].Made && !m.Pieces[n].Held && m.Pieces[n].Along >= exit) { if (m.Pieces[n] == watched) watched = null; Drop(m.Pieces[n]); m.Pieces.RemoveAt(n); }
            m.OutQueue = Mathf.Max(0f, m.OutQueue - dt);
            if (m.How == "saw") Cut(m, spot);
            foreach (var p in m.Pieces) Place(m, p);
            Spin(m, working, dt);
            ToolMotion(m, working || (m.Progress > 0.001f && m.Stall == ""), dt);
            if (m.Fl != null) ChoreoMotion(m, dt);   // working: a piece at the spot, or the rules' own progress toward the next item (a hopper fed maker has no piece)
            if (working && m.How == "wheel" && Time.time >= m.NextDust)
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
    }
}
