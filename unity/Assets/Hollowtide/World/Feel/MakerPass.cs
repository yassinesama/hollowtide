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

        // The local axis a part's mesh is thinnest along (a disk's axle), or fallback when it has no mesh.
        static Vector3 Thinnest(Transform part, Vector3 fallback)
        {
            var mf = part != null ? part.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return fallback;
            var s = mf.sharedMesh.bounds.size;
            return s.x <= s.y && s.x <= s.z ? Vector3.right : s.y <= s.z ? Vector3.up : Vector3.forward;
        }

        // FTT-301 (his "the machine moves at the rhythm at which it produces, one hit for each thing produced"): the tool words of a look row,
        // "dips" (the part that comes down), "dipMetres", "dipSeconds", "turns" (a name start: its wheels numbered from 1) and "swings" (a
        // balance). Nothing here knows a kind: a row that says them gets the motion. The dip is started by the rules' produced event only.
        public static int DipsStarted;   // checks: arm dips begun, one per produced event of a maker that has an arm
        public static float DipDeepest;  // checks: the deepest the arm was seen down, in metres
        public static string TipNow = "", TipKeys = "";   // checks: the arrow tip shown on the last maker with tips, and the tips its model has
        public static string TipKey(string item, string end) => item != null && end != null && item.EndsWith(end) ? item.Substring(0, item.Length - end.Length) : item;
        public static float TapNow;   // checks: how far down the last swinging part is this frame, 0 up to 1 at the bottom of its swing
        public static float ArmDepthNow, WheelAngleNow;  // checks: how far down the last arm is this frame, and the last wheel's angle
        static float[] TapDownOf(string word)
        {
            if (word == null) return null;
            var bits = word.Split(','); var list = new float[bits.Length];
            for (int i = 0; i < bits.Length; i++) float.TryParse(bits[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out list[i]);
            return list;
        }

        static void ToolParts(Maker m, string kind)
        {
            string dips = FeelKinds.Word(kind, "dips"), turns = FeelKinds.Word(kind, "turns"), swings = FeelKinds.Word(kind, "swings");
            if (dips != null) { m.Arm = Oak.Find(m.Root, dips); if (m.Arm != null) m.ArmRest = m.Arm.localPosition; }
            var row = LookTable.Building(kind);
            m.DipMetres = LookTable.F(row, "dipMetres", 0.3f); m.DipSeconds = Mathf.Max(0.1f, LookTable.F(row, "dipSeconds", 0.4f));
            if (swings != null) m.Balance = Oak.Find(m.Root, swings);
            m.DipDelay = LookTable.F(row, "dipDelay", 0f); m.Bed = LookTable.F(row, "bedMetres", 0f);
            string taps = FeelKinds.Word(kind, "taps");
            if (taps != null) { m.Tap = Oak.FindPart(m.Root, taps); if (m.Tap != null) { m.TapRest = m.Tap.localRotation; m.TapDegrees = LookTable.F(row, "tapDegrees", -35f); m.TapDelay = LookTable.F(row, "tapDelay", 0f); m.TapAxis = AxisOf(FeelKinds.Word(kind, "tapAxis")); m.TapUp = LookTable.F(row, "tapUp", 0f); m.TapDown = TapDownOf(LookTable.S(row, "tapDown")); } }
            CraneParts(m, kind);
            LaneParts(m, kind);
            OreParts(m, kind);
            string hangs = FeelKinds.Word(kind, "hangs");
            if (hangs != null) { m.Hang = Oak.Find(m.Root, hangs); if (m.Hang != null) m.HangRest = Quaternion.Inverse(m.Root.rotation) * m.Hang.rotation; m.HookDrop = LookTable.F(row, "hookDrop", 0.6f); }
            if (m.Hang == null) m.HookDrop = LookTable.F(row, "hookDrop", 0f);   // a gather machine's chute: its piece starts this far below the machine's middle (negative: above)
            m.Spot = m.Half - LookTable.F(row, "workZ", 0f);   // the one belt line works an item north (+) or south (-) of its middle: along runs 0 at the entry, 2 Half at the exit
            m.PieceWait = LookTable.F(row, "pieceSeconds", m.DipSeconds); m.HeldMax = Mathf.RoundToInt(LookTable.F(row, "mostHeld", MostHeld));   // how many pieces may be on their way at once: a fast machine needs more than a slow one, or its belt item appears with no piece near it
            ToolSpins(m, FeelKinds.Word(kind, "spins"));
            string tips = FeelKinds.Word(kind, "tips");
            if (tips != null)
            {
                m.TipEnd = FeelKinds.Word(kind, "tipEnd") ?? "";
                var all = new List<Transform>();
                foreach (var t in m.Root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(tips)) all.Add(t);
                m.Tips = all.ToArray();
            }
            ChoreoParts(m, kind);
            if (turns == null) return;
            var found = new List<Transform>();
            for (int n = 1; n < 9; n++) { var w = Oak.Find(m.Root, turns + n); if (w == null) break; found.Add(w); }
            m.Wheels = found.ToArray();
        }

        // "spins": "partname:degrees a second, partname:degrees a second" (a part that is not found is left out).
        static void ToolSpins(Maker m, string word)
        {
            if (word == null) return;
            var parts = new List<Transform>(); var rates = new List<float>();
            foreach (var one in word.Split(','))
            {
                var bits = one.Trim().Split(':');
                var t = Oak.Find(m.Root, bits[0]);
                if (t == null || bits.Length < 2 || !float.TryParse(bits[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float rate)) continue;
                parts.Add(t); rates.Add(rate);
            }
            m.Spins = parts.ToArray(); m.SpinRates = rates.ToArray(); m.SpinAngles = new float[parts.Count];
        }

        // The tip shown is the one named by the item last made: the item's name without its end ("stone_arrow" with end "_arrow" shows "stone").
        static void ToolTip(Maker m)
        {
            if (m.Tips == null || m.Tips.Length == 0) return;
            var keys = new List<string>();
            foreach (var t in m.Tips) { string key = t.name.Substring(t.name.LastIndexOf('_') + 1); keys.Add(key); t.gameObject.SetActive(m.Tip != null && key == m.Tip); }
            TipNow = m.Tip ?? ""; TipKeys = string.Join(",", keys);
        }

        static void ToolMotion(Maker m, bool working, float dt)
        {
            m.DipClock += dt;
            if (m.Arm != null && m.Fl == null)
            {
                float down = Mathf.Sin(Mathf.PI * Mathf.Clamp01((m.DipClock - m.DipDelay) / m.DipSeconds));   // up, down, up again in DipSeconds
                m.Arm.localPosition = m.ArmRest - Vector3.up * (m.DipMetres * down);
                DipDeepest = Mathf.Max(DipDeepest, m.DipMetres * down);
                ArmDepthNow = m.DipMetres * down;
            }
            if (m.Tap != null && m.Fl == null && m.TapUp != 0f)
            {
                // FTT-367 (his words: the tool goes up, smashes down, goes up again, one smash for each thing the rules gather): raised at rest, down fast, back up slowly.
                float u = Mathf.Clamp01((m.DipClock - m.TapDelay) / m.DipSeconds), shape = u < 0.3f ? Ease(u / 0.3f) : 1f - Ease((u - 0.3f) / 0.7f);
                int size = FeelHooks.NodeSize(m.Node);
                float bottom = m.TapDown != null && size < m.TapDown.Length ? m.TapDown[size] : 0f;
                TapNow = shape;
                m.Tap.localRotation = m.TapRest * Quaternion.AngleAxis(Mathf.Lerp(m.TapUp, bottom, shape), m.TapAxis);
            }
            else if (m.Tap != null && m.Fl == null) { TapNow = Mathf.Sin(Mathf.PI * Mathf.Clamp01((m.DipClock - m.TapDelay) / m.DipSeconds)); m.Tap.localRotation = m.TapRest * Quaternion.AngleAxis(m.TapDegrees * TapNow, m.TapAxis); }
            if (m.Cr != null) CraneMotion(m, dt);
            if (m.Lt != null) LaneMotion(m, working, dt);
            if (m.Hang != null) m.Hang.rotation = m.Root.rotation * m.HangRest;   // the line swings with the rod and stays hanging straight down
            if (m.Spins != null) for (int n = 0; n < m.Spins.Length; n++) { if (working) m.SpinAngles[n] = Mathf.Repeat(m.SpinAngles[n] + m.SpinRates[n] * dt, 360f); m.Spins[n].localRotation = Quaternion.AngleAxis(m.SpinAngles[n], Vector3.right); }
            ToolTip(m);
            if (m.Wheels == null && m.Balance == null) return;
            if (working) m.ToolAngle += 92f * dt;   // only while it works: a stalled machine stands still
            WheelAngleNow = m.ToolAngle;
            for (int n = 0; m.Wheels != null && n < m.Wheels.Length; n++) m.Wheels[n].localRotation = Quaternion.AngleAxis((n == 1 ? -1f : 1f) * m.ToolAngle, Vector3.right);
            if (m.Balance != null) m.Balance.localRotation = Quaternion.AngleAxis(63f * Mathf.Sin(m.ToolAngle * Mathf.Deg2Rad * 2f * 1.2f / 1.6f), Vector3.up);
        }

        void Spin(Maker m, bool working, float dt)
        {
            if (m.Spinner == null) return;
            float fast = m.How == "wheel" ? WheelFast : FastSpin;
            m.SpinAngle = Mathf.Repeat(m.SpinAngle + (working ? fast : IdleSpin) * dt, 360f);
            m.Spinner.localRotation = Quaternion.AngleAxis(m.SpinAngle, m.SpinAxis);
        }

        // FTT-405 (his rule: no building hides a belt item): the rules hold a made item back for the row's handoverSeconds and then put it on the belt tile in front of the machine.
        // The made thing the drawing shows rides to that tile in the same time (HandShare 0 to 1), so when the belt item appears the drawn thing is exactly there and goes.
        static Piece OldestHeld(Maker m)
        {
            foreach (var p in m.Pieces) if (p.Made && p.Held) return p;
            return null;
        }

        // The belt item's own height on the tile where it appears (build 554ded8a: the piece reached the tile 0.46 m above the belt item): the belt top over the ground there, the item's lift added by the caller.
        static Vector3 HandTileWorld(Maker m, Vector3 waits) => new Vector3(m.HandKeep.x, Ground.At(m.HandKeep.x, m.HandKeep.y) + BeltRenderer.Top, m.HandKeep.y);

        // The place the held thing has reached on its way to the belt tile: from where it waits, at the tile's height above ground (the machine's own height above its ground).
        // The first HandWrapped held things are through their wait (at the tile), the next one has the rules' share, the rest wait.
        static bool HandAt(Maker m, Piece p, Vector3 waits, out Vector3 at, out float share)
        {
            at = waits; share = 0f;
            if (m.Fl != null || !m.HasKeep) return false;
            int rank = 0;
            foreach (var q in m.Pieces) { if (q == p) break; if (q.Made && q.Held) rank++; }
            if (rank < m.HandWrapped) share = 1f;
            else if (rank == m.HandWrapped && m.HandShare >= 0f) share = m.HandShare;
            else return false;
            var look = FeelHooks.Item(p.Item);
            at = Vector3.Lerp(waits, HandTileWorld(m, waits) + Vector3.up * (look.HasValue ? look.Value.Lift : 0f), Mathf.Clamp01(share));
            return true;
        }

        void Place(Maker m, Piece p)
        {
            if (m.How == "rod" || m.How == "gather") { RodPlace(m, p); return; }
            var look = FeelHooks.Item(p.Item);
            float lift = Mathf.Max(BeltRenderer.Top, m.Bed) + (look.HasValue ? look.Value.Lift : 0f);   // FTT-321: on a machine with a bed (row word bedMetres) the pieces ride on the bed, level with the tilted belt's end
            var centre = m.Root.position + Vector3.up * lift;
            bool inHalf = p.Along < m.Half;
            var way = inHalf ? -m.InDir : m.OutDir;
            var at = inHalf ? centre + m.InDir * (m.Half - p.Along) : centre + m.OutDir * (p.Along - m.Half);
            var turn = Quaternion.LookRotation(way, Vector3.up) * (look.HasValue ? look.Value.Turn : Quaternion.identity);
            var across = Vector3.Cross(Vector3.up, way).normalized;
            float side = p.Side;
            // The combiner's two kinds slide together while the vise works.
            if (m.How == "joiner" && !p.Made) side *= 1f - 0.6f * Mathf.Clamp01(p.Work / WorkSeconds);
            at += across * side;
            if (p.Made && p.Held && HandAt(m, p, at, out var handed, out _)) at = handed;
            if (p.HasEntry)
            {
                // The offset to where the belt item went in closes at a steady walking pace (a slow frame counts as 50 ms), so a piece never moves more than a few cm a frame.
                if (!p.OffsetSet) { p.Offset = p.Entry - at; p.OffsetSet = true; }
                else p.Offset = Vector3.MoveTowards(p.Offset, Vector3.zero, EntrySpeed * Mathf.Min(Time.deltaTime, 0.05f));
                at += p.Offset;
            }
            float size = 1f;
            if (m.How == "kiln")
                size = p.Made ? Mathf.Clamp01((p.Along - m.Half) / DomeReach) : Mathf.Clamp01((m.Half - p.Along) / DomeReach);
            if (m.How == "smith" && !p.Made && LookTable.Is(LookTable.Item(p.Item), "burns")) size = 1f - 0.5f * Mathf.Clamp01(p.Work / WorkSeconds);
            if (m.How == "saw" && p.Split && !p.Made)
            {
                // Cut: two half logs, flat faces together at first (one log), sliding apart as the sim's work goes on
                // until half a log width parts them. Their mesh runs along local z, so they take the path's own turn.
                float opened = Mathf.Clamp01((m.Progress - CutAt) / OpenOver);
                var halves = Quaternion.LookRotation(way, Vector3.up);
                var gap = across * (LogWidth(p.Item) / 4f * opened);
                Set(p.A, at - gap, halves, 1f);
                Set(p.B, at + gap, halves, 1f);
            }
            else if (m.How == "saw" && p.B != null)
            {
                // Made: two plank stacks riding out half a log width apart, popping up a hand's breadth as the half
                // logs turn into them. One made without being seen cut parts in its first 0.15 m out.
                float w = LogWidth(p.From ?? p.Item), opened = p.Split ? 1f : Mathf.Clamp01((p.Along - p.MadeAt) / 0.15f);
                float pop = p.PoppedAt < 0f ? 0f : Mathf.Sin(Mathf.Clamp01((Time.time - p.PoppedAt) / 0.25f) * Mathf.PI) * 0.12f;
                var apart = across * (w / 4f + w / 4f * opened);
                Set(p.A, at - apart + Vector3.up * pop, turn, size);
                Set(p.B, at + apart + Vector3.up * pop, turn, size);
            }
            else Set(p.A, at, turn, size);
            if (m.How == "smith") Glow(p, m);
        }

        // FTT-321 (his "one move per piece, no piece ever jumps"): the step check. While it is on (a scene turns it on round a machine), every drawn
        // piece's place is noted each frame, the belt items and the pieces riding the machine alike (BeltRenderer and MakerPass.Set call
        // StepNote). A piece inside the region whose place has no piece within a quarter tile of it in the frame before is a jump: counted,
        // the largest step kept, and said where. PlantJump moves one noted piece a half metre once, to prove the check goes red.
        const float LeaveSeconds = 0.12f;   // a waiting arrow stays this long after its belt item appears: the belt item is drawn a frame after the event
        const float EntrySpeed = 1.5f;   // metres a second a piece slides from the belt's end to its place on the bed
        public const float StepLimit = 0.25f;
        public static int StepJumps; public static float StepMax; public static string StepWhere = ""; public static Vector3 StepAt;   // StepAt: where the last jump landed
        public static float PlantJump;
        public static float StepRate;   // metres a second a piece may move on its way (belt speed times game speed); the limit of a frame is StepLimit plus this times the frame's seconds, so a fast game never raises false alarms
        public static int StepSeen;   // pieces noted inside the region since StepWatch: proof the watch watches something
        static bool stepOn; static Vector2 stepCentre; static float stepRadius;
        static int stepFrame = -1;
        static readonly List<Vector3> stepNow = new List<Vector3>(), stepPrev = new List<Vector3>();
        static readonly List<string> stepNowTag = new List<string>(), stepPrevTag = new List<string>();
        static int stepLogged;   // one log line per jump, the first 30 of a watch

        public static void StepWatch(Vector2 centre, float radius)
        {
            stepOn = true; stepCentre = centre; stepRadius = radius; StepJumps = 0; StepSeen = 0; StepMax = 0f; StepWhere = ""; stepNow.Clear(); stepPrev.Clear(); stepNowTag.Clear(); stepPrevTag.Clear(); stepLogged = 0; stepFrame = -1;
        }
        public static void StepStop() { stepOn = false; }

        public static void StepNote(Vector3 p, string tag = "piece")
        {
            if (!stepOn) return;
            if (Time.frameCount != stepFrame) StepRoll();
            if (PlantJump > 0f && InStepRegion(p) && !tag.StartsWith("choreo")) { p += new Vector3(PlantJump, 0f, PlantJump); PlantJump = 0f; }   // along both ground axes: whichever way the belt runs, the piece lands off its line, clear of the next piece 0.75 m on (build 5: a half metre along it landed 0.09 m from a neighbour) }
            if (InStepRegion(p) && !tag.StartsWith("choreo")) StepSeen++;
            stepNow.Add(p); stepNowTag.Add(tag);
        }

        static bool InStepRegion(Vector3 p) => (new Vector2(p.x, p.z) - stepCentre).sqrMagnitude <= stepRadius * stepRadius;

        static void StepRoll()
        {
            float limit = StepLimit + StepRate * Time.unscaledDeltaTime;
            if (stepPrev.Count > 0)
                for (int n = 0; n < stepNow.Count; n++)
                {
                    var p = stepNow[n];
                    if (!InStepRegion(p) || stepNowTag[n].StartsWith("choreo")) continue;   // the choreographed pieces are neighbours for the others; they come from nothing by design
                    float best = float.MaxValue; int near = -1;
                    for (int j = 0; j < stepPrev.Count; j++) { float d = (p - stepPrev[j]).magnitude; if (d < best) { best = d; near = j; } }
                    if (best < float.MaxValue) StepMax = Mathf.Max(StepMax, Mathf.Min(best, 5f));
                    if (best >= limit && stepLogged++ < 30)
                        Debug.Log($"step jump: {stepNowTag[n]} at ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}), {best:0.00} m from the nearest piece a frame before ({(near >= 0 ? stepPrevTag[near] : "none")}), frame {Time.frameCount}, {Time.unscaledDeltaTime * 1000f:0} ms");
                    if (best >= limit) { StepJumps++; StepAt = p; StepWhere = $"a piece at ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) has nothing within {limit:0.00} m of it one frame before (nearest {best:0.00} m)"; }
                }
            stepPrev.Clear(); stepPrev.AddRange(stepNow); stepNow.Clear();
            stepPrevTag.Clear(); stepPrevTag.AddRange(stepNowTag); stepNowTag.Clear();
            stepFrame = Time.frameCount;
        }

        static void Set(Transform t, Vector3 at, Quaternion turn, float size)
        {
            if (size > 0.02f) StepNote(at, "machine " + t.name);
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
            float heat = p.Made ? 1f - Mathf.Clamp01((p.Along - m.Half) / m.Half) : LookTable.Is(LookTable.Item(p.Item), "heats") ? Mathf.Clamp01(p.Work / WorkSeconds) : 0f;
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
        static float SideOf(string how, string item)
        {
            // The two kind makers; which item waits left is its "waitsLeft" in Looks.json items (21 Nov: names were typed here).
            if (how != "smith" && how != "kiln" && how != "joiner") return 0f;
            return LookTable.ItemWaitsLeft(item, how) ? -Lane : Lane;
        }

        // FTT-372 (rules 154): a thing the refiner cannot take rides straight through. It is a made thing from the start: held at the back edge, it rides to the exit tile the rules name over the
        // row's handoverSeconds (HandAt) and goes with its ItemOut. It never sits at the working part and never goes into the store.
        void Passed(int building, string item, Vector3 at)
        {
            if (!makers.TryGetValue(building, out var m) || !m.InView || m.Fl != null || m.How == "rod" || m.How == "gather") return;
            int held = 0;
            foreach (var q in m.Pieces) if (q.Made && q.Held) held++;
            if (held >= MostHeld) return;
            var a = Make(item, 1f);
            if (a == null) return;
            m.Pieces.Add(new Piece { A = a, Item = item, Made = true, Held = true, Along = 0f, MadeAt = 0f, Born = Time.time });
        }

        void Arrived(int building, string item, Vector3 at)
        {
            if (!makers.TryGetValue(building, out var m) || !m.InView) return;
            if (m.Fl != null) return;   // a choreographed maker shows its own sticks and heads, not the items as they come in
            // A jammed maker (its output has nowhere to go) shows what it already has and takes no more.
            if (m.Stall == "output_full") return;
            float side = SideOf(m.How, item);
            // At most three on the table, counting what rides out; a two kind maker keeps room for the other
            // kind (two a lane). The rest wait in the hopper, out of sight.
            int onTable = m.Pieces.Count, inLane = 0;
            foreach (var p in m.Pieces) if (!p.Made && p.Side == side) inLane++;
            if (onTable >= MostShown || inLane >= (side != 0f ? 2 : MostShown)) return;
            var a = Make(item, 1f);
            if (a == null) return;
            var piece = new Piece { A = a, Item = item, Side = side, Born = Time.time };
            var belts = Object.FindFirstObjectByType<BeltRenderer>();
            if (belts != null && belts.EntryOf(m.Root.position.x, m.Root.position.z, item, out var entry)) { piece.Entry = entry; piece.HasEntry = true; }
            else if (m.Bed > 0f) { Drop(piece); return; }   // a machine with a bed and no belt item seen going in: show nothing rather than a piece that pops up at the lane's start
            m.Pieces.Add(piece);
        }

        // What a made item does to the tools: the arm comes down once for each thing the rules made (a choreographed maker plays its own press), the sign takes its tip.
        public static readonly System.Collections.Generic.Dictionary<int, int> HitsBy = new System.Collections.Generic.Dictionary<int, int>();   // checks: tool hits begun, by building id (the abbey has camps and mines of its own: a scene counts only its own)
        static void NoteMade(Maker m, int building, string item)
        {
            if ((m.Arm != null || m.Tap != null || m.Lt != null) && m.Fl == null) { m.DipClock = 0f; DipsStarted++; HitsBy[building] = (HitsBy.TryGetValue(building, out int h) ? h : 0) + 1; }
            if (m.Tips != null && item != null) m.Tip = TipKey(item, m.TipEnd);
        }

        // An item made: what waits at the working part goes into it, and it rides out of the front.
        void Produced(int building, string item, Vector3 at)
        {
            if (!makers.TryGetValue(building, out var m) || !m.InView) return;
            NoteMade(m, building, item);
            if (m.How == "saw") { Saw(m, item); return; }
            if (m.Fl != null) { ChoreoMade(m, item); return; }
            if (m.How == "rod") { RodMade(m, item); return; }
            if (m.How == "gather") { RodMade(m, item); return; }
            // The leading item of each lane goes in (the one at the working part, or the next on its way),
            // the mason takes its two stones. Items still in the hopper are not shown, so fewer may go.
            room[0] = 1; room[1] = 1; room[2] = m.How == "wheel" ? 2 : 1;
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
            if (outSeen)
            {
                // At most MostHeld made items wait at the working part (14 Nov, perf: one more every time the sim made
                // one, so a maker whose out belt stayed full, or whose ItemOut never came, piled up unseen pieces in one
                // spot, 520 renderers by day 5). They stand on top of each other, so one more shows nothing new.
                int held = 0;
                foreach (var p in m.Pieces) if (p.Made && p.Held) held++;
                if (held >= MostHeld) return;
            }
            var look = Make(item, 1f);
            if (look == null) return;
            if (outSeen)
            {
                // The sim says when it really leaves (ItemOut): until then it waits at the working part, so a maker
                // whose out belt is full shows its item stuck there instead of one riding out that never arrives.
                var held = new Piece { A = look, Item = item, Made = true, Held = true, Along = Mathf.Clamp(m.Half + FeatherAlong(m), 0f, m.Half * 2f - 0.1f), MadeAt = m.Half };
                m.Pieces.Add(held);
                if (watched == null && shotFolder != null && m.Kind == shotKind && shotsTaken == 2) watched = held;
            }
            else
            {
                // No ItemOut from this sim yet: it rides out at once, as before.
                // A second item made in the same breath (an iron arrow gives two) starts a little behind the first.
                float queued = m.OutQueue, start = m.Half - queued / OutSeconds * Spacing;
                m.OutQueue += OutSeconds;
                var became = new Piece { A = look, Item = item, Made = true, Along = start, MadeAt = m.Half };
                became.OutSpeed = (m.Half * 2f - start) / (OutSeconds + queued);
                m.Pieces.Add(became);
                if (watched == null && shotFolder != null && m.Kind == shotKind && shotsTaken == 2) watched = became;
            }
            if (m.How == "kiln")
            {
                var top = m.Root.position + Vector3.up * 1.2f;
                if (FeelHooks.InSight(top.x, top.z)) frost.Spawn(top);
            }
        }

        // An item really left the maker onto its out belt or the pile (sim ItemOut, 10 Nov; Yassine's "out animation
        // bug": it used to ride out on Produced even with the out belt full). The first made item waiting at the working
        // part, of that kind if one is, rides out of the front now. From the first ItemOut on, every made item waits
        // for its own (outSeen); a sim that never sends it keeps the old ride out on Produced.
        static int handLogged;   // diagnostic: the first twelve hand-overs of a run say where the piece was when the belt item appeared
        static bool outSeen = true;   // FTT-405: every sim since the handover sends ItemOut: a made thing always waits for its own (no ride out on Produced)

        void Out(int building, string item, Vector3 at)
        {
            if (!makers.TryGetValue(building, out var m) || !m.InView) return;
            if (m.HandWrapped > 0) m.HandWrapped--;   // one thing through its wait has left
            Piece go = null, any = null;
            foreach (var p in m.Pieces)
            {
                if (!p.Made || !p.Held || p.LeaveAt > 0f) continue;
                if (any == null) any = p;
                if (p.Item == item) { go = p; break; }
            }
            go ??= any;
            if (go == null) return;
            if (handLogged++ < 12) Debug.Log($"handover out: {m.Kind} share {m.HandShare:0.00}, seconds {m.HandSeconds:0.00}, tile ({m.HandTile.x:0.0}, {m.HandTile.y:0.0}), piece at {(go.A != null ? go.A.position.ToString("0.0") : "none")}, item at ({at.x:0.0}, {at.z:0.0}), oldest held {(OldestHeld(m) == go)}");
            if (m.How == "rod" || m.How == "gather") { RodOut(m, go, at); return; }
            if (m.Fl != null) { go.LeaveAt = Time.time + LeaveSeconds; return; }   // a choreographed maker's arrow waits at the out edge, where the belt item appears: it goes a moment after, no ride and no hiding
            // The belt item is on its tile now, where the drawn thing has just arrived: the drawn thing goes at once, nothing is hidden.
            if (go == watched) watched = null;
            Drop(go); m.Pieces.Remove(go);
        }

        // The bundle at the blade is cut once the sim's work is CutAt done (Yassine, 8 Nov: "cut in two and bam, planks
        // at the end"): it becomes two half logs, split faces inward, round bark outside, as long as the log, which
        // then part (Place) as the work goes on. Never two smaller bundles.
        void Cut(Maker m, float spot)
        {
            if (m.Progress < CutAt) return;
            foreach (var p in m.Pieces)
            {
                if (p.Made || p.Split || spot - p.Along > 0.05f) continue;
                var a = HalfLog(p.Item, false); var b = HalfLog(p.Item, true);
                if (a == null || b == null) { Give(a); Give(b); return; }   // the pool is full: the bundle stays whole
                Give(p.A);
                p.A = a; p.B = b; p.Split = true;
                return;   // one bundle at the blade at a time
            }
        }

        // A half log: a half round of bark along local z, its flat split face at x = 0 facing -x (right) or +x
        // (left), standing on y = 0. As wide together as the wood bundle, as long as it.
        // Made once per item the saw cuts (its input, from the piece at the blade; 21 Nov: "wood" was typed here).
        static readonly Dictionary<string, (Mesh right, Mesh left)> halves = new Dictionary<string, (Mesh, Mesh)>();
        static Material bark, cutFace;
        Transform HalfLog(string item, bool right)
        {
            if (!halves.TryGetValue(item, out var pair))
            {
                var look = FeelHooks.Item(item);
                var size = look.HasValue && look.Value.Mesh != null ? Vector3.Scale(look.Value.Mesh.bounds.size, look.Value.Scale) : new Vector3(0.4f, 0.3f, 0.6f);
                float r = Mathf.Max(0.05f, LogWidth(item) / 2f), length = Mathf.Max(0.2f, size.z);
                pair = (HalfLogMesh(r, length, 1f), HalfLogMesh(r, length, -1f));
                halves[item] = pair;
            }
            if (bark == null)
            {
                bark = WorldKit.Toon(new Color(0.45f, 0.29f, 0.16f), null, 2f);
                cutFace = WorldKit.Toon(new Color(0.93f, 0.79f, 0.55f), null, 2f);
            }
            return Take(right ? pair.right : pair.left, bark, cutFace, Vector3.one);
        }

        // side 1: the round side toward +x; -1: toward -x. Submesh 0 the bark, 1 the split face and the two ends.
        static Mesh HalfLogMesh(float r, float length, float side)
        {
            const int Steps = 8;
            var v = new List<Vector3>();
            var barkTris = new List<int>();
            var cutTris = new List<int>();
            float z0 = -length / 2f, z1 = length / 2f;
            // The bark: the half round from the top of the split face over to its bottom, both ends.
            for (int k = 0; k <= Steps; k++)
            {
                float a = Mathf.PI * k / Steps;   // 0 top, pi bottom
                var p = new Vector3(side * Mathf.Sin(a) * r, r + Mathf.Cos(a) * r, 0f);
                v.Add(new Vector3(p.x, p.y, z0)); v.Add(new Vector3(p.x, p.y, z1));
            }
            for (int k = 0; k < Steps; k++)
            {
                int a = 2 * k, b = a + 2;
                if (side > 0f) { barkTris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
                else { barkTris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); }
            }
            // The split face: a flat rectangle at x = 0, facing away from the bark.
            int f = v.Count;
            v.Add(new Vector3(0f, 2f * r, z0)); v.Add(new Vector3(0f, 2f * r, z1)); v.Add(new Vector3(0f, 0f, z0)); v.Add(new Vector3(0f, 0f, z1));
            if (side > 0f) cutTris.AddRange(new[] { f, f + 2, f + 1, f + 1, f + 2, f + 3 });
            else cutTris.AddRange(new[] { f, f + 1, f + 2, f + 1, f + 3, f + 2 });
            // The two ends: half discs, the cut wood colour.
            foreach (var (z, front) in new[] { (z0, false), (z1, true) })
            {
                int c = v.Count;
                v.Add(new Vector3(0f, r, z));
                for (int k = 0; k <= Steps; k++)
                {
                    float a = Mathf.PI * k / Steps;
                    v.Add(new Vector3(side * Mathf.Sin(a) * r, r + Mathf.Cos(a) * r, z));
                }
                for (int k = 0; k < Steps; k++)
                {
                    // Unity draws the face whose corners run clockwise as seen: worked out by hand per end and side.
                    bool flip = front ^ (side < 0f);
                    if (flip) cutTris.AddRange(new[] { c, c + 2 + k, c + 1 + k });
                    else cutTris.AddRange(new[] { c, c + 1 + k, c + 2 + k });
                }
            }
            var mesh = new Mesh { name = side > 0f ? "half log right" : "half log left" };
            mesh.SetVertices(v);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(barkTris, 0);
            mesh.SetTriangles(cutTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // The width of one bundle of an item across the belt, from its own mesh (0.4 when it has none).
        static readonly Dictionary<string, float> logWidths = new Dictionary<string, float>();
        static float LogWidth(string item)
        {
            if (item != null && logWidths.TryGetValue(item, out var w)) return w;
            var look = item != null ? FeelHooks.Item(item) : null;
            w = look.HasValue && look.Value.Mesh != null ? look.Value.Mesh.bounds.size.x * look.Value.Scale.x : 0.4f;
            if (w <= 0.01f) w = 0.4f;
            if (item != null) logWidths[item] = w;
            return w;
        }

        // The saw as world drew it: the bundles at the blade leave as two stacks of what it made (made: the sim's item,
        // planks today), the halves of a cut bundle turning into them where they are.
        void Saw(Maker m, string made)
        {
            int cut = 0;
            foreach (var p in m.Pieces)
            {
                if (p.Made || cut >= 2) continue;
                p.Made = true;
                p.Along = Mathf.Max(p.Along, m.Half - 0.05f * cut);
                p.MadeAt = p.Along;
                p.Held = outSeen;   // with ItemOut, the planks wait at the blade until they really leave
                if (!p.Held) p.OutSpeed = (m.Half * 2f - p.Along) / OutSeconds;
                var plank = Make(made, 1f);
                if (p.Split)
                {
                    // Bam: the half logs pop into plank stacks with a puff of sawdust at the blade.
                    p.PoppedAt = Time.time;
                    var at = m.Root.position + Vector3.up * 0.5f;
                    if (FeelHooks.InSight(at.x, at.z)) { dust.Spawn(at); dust.Spawn(at + m.OutDir * 0.2f); }
                }
                if (plank != null)
                {
                    Give(p.A); Give(p.B);
                    p.From = p.Item; p.A = plank; p.Item = made; p.B = Make(made, 1f);
                }
                else if (p.B == null) p.B = Make(p.Item, 0.5f);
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
                    Debug.Log($"maker spin: {m.Kind} turned {Mathf.Repeat(m.SpinAngle - firstAngle, 360f):F0} degrees between the at-work pictures, about local {(m.SpinAxis == Vector3.forward ? "z" : m.SpinAxis == Vector3.up ? "y" : "x")}");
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
            switch (m.How)
            {
                case "saw": return w.Split;   // just cut: 2b, 0.3 s on, shows the halves further apart
                case "kiln": return w.Along >= spot - DomeReach / 2f;
                case "wheel": return w.Work >= 0.4f;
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
            var scale = look.Value.Scale;
            return Take(look.Value.Mesh, look.Value.Material, null, new Vector3(scale.x * widthScale, scale.y, scale.z));
        }

        // The pool (14 Nov, design's rule: nothing made or destroyed per event while a game runs). Pooled pieces are made
        // up front and only ever shown, hidden and given another mesh and material; it grows only past the first lot,
        // never past Slots, and then an item is simply not shown (the sim's own item is never hidden for it).
        const int Warm = 64, Slots = 256;
        readonly Stack<Transform> free = new Stack<Transform>();
        readonly Material[] two = new Material[2];
        int made;

        void WarmUp() { while (made < Warm) Give(NewSlot()); }

        Transform NewSlot()
        {
            made++;
            var go = new GameObject("maker piece");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>();
            go.SetActive(false);
            return go.transform;
        }

        Transform Take(Mesh mesh, Material one, Material other, Vector3 scale)
        {
            Transform t = free.Count > 0 ? free.Pop() : made < Slots ? NewSlot() : null;
            if (t == null) return null;
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.GetComponent<MeshRenderer>();
            if (other == null) r.sharedMaterial = one;
            else { two[0] = one; two[1] = other; r.sharedMaterials = two; }
            r.SetPropertyBlock(null);   // no forge heat left from its last use
            bases.Remove(t);
            t.localScale = scale;
            t.gameObject.SetActive(true);
            return t;
        }

        void Give(Transform t)
        {
            if (t == null) return;
            bases.Remove(t);
            t.gameObject.SetActive(false);
            free.Push(t);
        }

        void Drop(Piece p) { Give(p.A); Give(p.B); p.A = p.B = null; }
    }
}
