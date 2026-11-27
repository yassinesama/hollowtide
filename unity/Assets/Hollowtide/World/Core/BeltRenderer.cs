using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Belts from the snapshot, one full tile each: a frame, two rails and a striped top that scrolls at
    // the belt speed (so a belt reads as a belt even when empty). A tile that turns draws the turn
    // inside itself, along the very curve the sim moves its items on. All of it is drawn instanced from
    // four shapes (straight, turning left, turning right, a bridge), so a long belt costs few draw calls
    // and nothing is built per tile. A bridge is a straight tile that rides up over the belt below, on
    // two wooden posts and a plank deck; a crossed tile has two rows, the lower one drawn as usual.
    // Width and ForkSize are the half mesh try (Yassine, 7 Nov): 1.8 and 2 bring back the full tile.
    // With the golden oak models in the art table (Art/Models/oak) the shapes are content's meshes, frame
    // and tread apart, and a small roller closes a run where it starts or ends; without them, the code
    // built strips below.
    public sealed class BeltRenderer : MonoBehaviour
    {
        public float Speed = 2f;            // world units per second, from content/buildings.json belt.speed
        public const float Width = 0.9f;
        public const float ForkSize = 1f;   // the square of a fork or merge, on the line; arms reach the tile's edges
        public const float ItemScale = 1f;   // the oak items are made at belt size (0.6 long); was 0.6 for the old ones
        public const float Top = 0.24f;

        // Short-lived spots where belt items are not drawn: a maker that draws its own item leaving (the sawmill's
        // planks sliding off the table) hides the sim's copy on the first output tile until its own reaches it.
        // FTT-368 (his "no wood drawn after the junction near the lumber camp"): a spot can FOLLOW the one belt item that left (riding), so a corner,
        // a junction or a game speed does not matter: it holds that item and no other. A plain spot (Hide) stays where it is.
        sealed class Spot { public Vector2 at, centre; public float radius, until; public bool riding; }
        static readonly List<Spot> hidden = new List<Spot>();
        public static void Hide(Vector2 at, float radius, float seconds) => hidden.Add(new Spot { at = at, centre = at, radius = radius, until = Time.time + seconds });
        public static void HideRiding(Vector2 at, Vector2 vel, float radius, float seconds) => hidden.Add(new Spot { at = at, centre = at, radius = 0.2f, until = Time.time + seconds, riding = true });
        readonly HashSet<int> elevatorTiles = new HashSet<int>();
        // FTT-384: the two tiles of a belt elevator are drawn by the elevator drawing (WorldGame.Elevators.cs), never as flat belt tiles; an item riding one is drawn on its plate there.
        void NoteElevatorTiles(RenderSnapshot cur)
        {
            elevatorTiles.Clear();
            for (int e = 0; e < cur.ElevatorCount; e++) { elevatorTiles.Add(cur.ElevatorId[e]); elevatorTiles.Add(cur.ElevatorTailId[e]); }
        }
        bool OnElevator(RenderSnapshot cur, int tile) => elevatorTiles.Count > 0 && elevatorTiles.Contains(cur.BeltId[tile]);
        bool Drawable(RenderSnapshot cur, int item, int kind) => kind >= 0 && kind < batches.Count && cur.ItemRide[item] < 0f;
        public static int ItemsHidden => hiddenFrame == Time.frameCount ? hiddenNow : 0;   // check (FTT-410): belt items a hide spot held back this frame
        public static int HiddenMost;   // check: the most belt items hidden at once in one frame (a spot holds one)
        static int hiddenNow, hiddenFrame = -1;
        // Once a frame, before the items are drawn: each riding spot moves to the belt item nearest to it (within a metre), where it was last frame.
        static void FollowSpots(RenderSnapshot cur, float alpha)
        {
            for (int h = hidden.Count - 1; h >= 0; h--)
            {
                if (Time.time > hidden[h].until) { hidden.RemoveAt(h); continue; }
                if (!hidden[h].riding) continue;
                float best = 1f; var at = hidden[h].centre;
                for (int i = 0; i < cur.BeltItemCount; i++)
                {
                    var p = new Vector2(Mathf.Lerp(cur.ItemPrevX[i], cur.ItemX[i], alpha), Mathf.Lerp(cur.ItemPrevY[i], cur.ItemY[i], alpha));
                    float d = (p - hidden[h].centre).magnitude;
                    if (d < best) { best = d; at = p; }
                }
                hidden[h].centre = at;
            }
        }
        static bool Hidden(float x, float y)
        {
            for (int h = hidden.Count - 1; h >= 0; h--)
            {
                if ((new Vector2(x, y) - hidden[h].centre).sqrMagnitude <= hidden[h].radius * hidden[h].radius)
                {
                    if (hiddenFrame != Time.frameCount) { hiddenFrame = Time.frameCount; hiddenNow = 0; }
                    HiddenMost = Mathf.Max(HiddenMost, ++hiddenNow);
                    return true;
                }
            }
            return false;
        }

        // Per item kind: the mesh and material to draw it with, and its size. Filled by the game layer.
        public readonly List<ItemLook> Looks = new List<ItemLook>();

        // Scale goes in the matrix; Size is how big the item really is, in world units, for stacking.
        public struct ItemLook { public Mesh Mesh; public Material Material; public Vector3 Scale, Size; public float Lift; public Quaternion Turn; }

        // The water belt (the sim's BeltWater, content e75ab32): the same three shapes on piles, Water plus the shape.
        const int Straight = 0, FromRight = 1, FromLeft = 2, Over = 3, Water = 4, Shapes = 7;
        const int TileSeg = 10, BridgeSeg = 20;
        // One tread repeat a tile (content's oak tread has two slats a repeat), so a tile never reads as two:
        // repeats per world unit is one over the tile size (0.5 on the old 2 m tile, 1 on the 1 m one).
        static float StripesPerUnit => 1f / RenderSnapshot.TileSize;
        const float Rail = 0.09f, Inset = 0.11f;
        const float Deck = 0.55f, DeckFlat = 0.55f, Post = 0.62f;   // how high a bridge rides, how far from the centre it stays up, where its posts stand

        int version = -1;
        public IReadOnlyList<string> BuildingNames;   // set by the game layer: the kind names the rows are read by

        // 26 Nov (FTT-320, his "a piece rides in and out with no hop"): a machine's bed (the look row's "bedMetres", the sawmill's and the
        // fletcher's 0.5 m) is higher than the belt (Top). The last belt piece before its mouth is drawn tilted up to the bed, and the one
        // after its out end tilted down from it, the pieces riding on it follow the slope. Only the tile touching the machine tilts: its far
        // end stays on the belt's own height, so the neighbours meet.
        struct Bed { public Vector2 Centre, Half; public float Rise, Reach; }
        struct Tilt { public Vector2 Centre, Way, Far; public float Rise, Length; public bool Any => Rise > 0f; }
        readonly List<Bed> beds = new List<Bed>();
        public IReadOnlyList<string> ItemNames;   // set by the game layer: the item names, in the order of Looks

        // 26 Nov (FTT-321, build 6: pieces jumped 1.46 m inside the fletcher): where the last belt item of each kind that entered a machine
        // was drawn, so the piece the machine shows for it starts there and slides to its place on the bed instead of appearing at the
        // lane's start. The closest item to the machine within a short window is kept (the one about to go in, not the queue behind it).
        struct Entry { public Vector3 At; public float Dist, Time; }
        readonly Dictionary<(int, int, int), Entry> entries = new Dictionary<(int, int, int), Entry>();
        const float EntryReach = 0.9f, EntryWindow = 0.4f;
        static (int, int) CentreKey(Vector2 c) => (Mathf.RoundToInt(c.x * 2f), Mathf.RoundToInt(c.y * 2f));

        void NoteEntry(Vector2 at, int kind, Vector3 drawnAt)
        {
            foreach (var b in beds)
            {
                float d = (at - b.Centre).magnitude;
                if (Mathf.Abs(at.x - b.Centre.x) > b.Half.x + EntryReach || Mathf.Abs(at.y - b.Centre.y) > b.Half.y + EntryReach) continue;
                var (kx, ky) = CentreKey(b.Centre); var key = (kx, ky, kind);
                if (entries.TryGetValue(key, out var old) && Time.time - old.Time < EntryWindow && old.Dist < d) continue;
                entries[key] = new Entry { At = drawnAt, Dist = d, Time = Time.time };
            }
        }

        // The place a belt item of this kind last went into the machine whose middle is at (x, z), when that was a moment ago.
        public bool EntryOf(float x, float z, string item, out Vector3 at)
        {
            at = default;
            int kind = -1;
            if (ItemNames != null) for (int i = 0; i < ItemNames.Count; i++) if (ItemNames[i] == item) { kind = i; break; }
            if (kind < 0) return false;
            var (kx, ky) = CentreKey(new Vector2(x, z));
            if (!entries.TryGetValue((kx, ky, kind), out var e) || Time.time - e.Time > 1.5f) return false;
            at = e.At; return true;
        }
        readonly Dictionary<(int, int), Tilt> tilts = new Dictionary<(int, int), Tilt>();
        public readonly List<float> TiltSlopes = new List<float>();   // checks: each tilted piece's rise over its run, the way it was drawn
        public int TiltedPieces => tilts.Count;   // checks: the belt pieces drawn tilted to or from a machine's bed

        static Vector2 SideVector(int side) => side == 0 ? Vector2.up : side == 1 ? Vector2.right : side == 2 ? Vector2.down : Vector2.left;

        void FindBeds(RenderSnapshot s)
        {
            beds.Clear();
            if (BuildingNames == null) return;
            for (int b = 0; b < s.BuildingCount; b++)
            {
                if (s.BuildingWrecked[b] || s.BuildingKind[b] < 0 || s.BuildingKind[b] >= BuildingNames.Count) continue;
                float bed = LookTable.F(LookTable.Building(BuildingNames[s.BuildingKind[b]]), "bedMetres", 0f);
                if (bed <= Top) continue;
                // "bedReach": how far inside the footprint's edge the model's bed ends (the sawmill's and the fletcher's model is 2 m long in a 3 m
                // footprint, so 0.5): the tilted belt piece is drawn that much longer so its end meets the bed with no gap.
                float reach = LookTable.F(LookTable.Building(BuildingNames[s.BuildingKind[b]]), "bedReach", 0f);
                beds.Add(new Bed { Centre = new Vector2(s.BuildingX[b], s.BuildingY[b]), Half = WorldKit.FootHalf(s, b), Rise = bed - Top, Reach = reach });
            }
        }

        bool InBed(Vector2 p, out float rise, out float reach)
        {
            rise = 0f; reach = 0f;
            foreach (var b in beds) if (Mathf.Abs(p.x - b.Centre.x) <= b.Half.x && Mathf.Abs(p.y - b.Centre.y) <= b.Half.y) { rise = b.Rise; reach = b.Reach; return true; }
            return false;
        }

        // The height a tilted tile adds at a point of it: nothing at its far end, the bed's rise at the end that meets the machine.
        // (the tile runs from Far toward the machine for Length: its own tile and the reach into the footprint.)
        static float TiltLift(in Tilt t, float x, float y) => t.Rise * Mathf.Clamp01(((x - t.Far.x) * t.Way.x + (y - t.Far.y) * t.Way.y) / t.Length);

        float ItemTilt(float x, float y)
        {
            if (tilts.Count == 0) return 0f;
            float tile = RenderSnapshot.TileSize;
            return tilts.TryGetValue((Mathf.FloorToInt(x / tile), Mathf.FloorToInt(y / tile)), out var t) ? TiltLift(t, x, y) : 0f;
        }
        readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        readonly InstancedBatch[] frames = new InstancedBatch[Shapes], rails = new InstancedBatch[Shapes], running = new InstancedBatch[Shapes], still = new InstancedBatch[Shapes];
        readonly InstancedBatch[] greyFrames = new InstancedBatch[Shapes], greyRails = new InstancedBatch[Shapes], greyTops = new InstancedBatch[Shapes];
        InstancedBatch caps, wood, greyWood;
        // One full set of batches per step of the belt ladder (26 Nov, FTT-222): index 0 is the plain wood belt above, 1 plank,
        // 2 stone, 3 iron, each made from the game files <shape>_<step> (Art/Feel/belts) with the band picture belt_band_<step>.
        // A step whose files are missing draws as the wood belt.
        sealed class Set
        {
            public InstancedBatch[] frames, rails, running, still, greyFrames, greyRails, greyTops;
            public InstancedBatch caps, wood, greyWood;
            public Material stripeMat, stillMat;
            public bool anyStill;
        }
        static string[] stepNames;
        static string[] StepNames => stepNames ??= LookTable.List("beltSteps");   // the look table's "beltSteps"
        Set[] sets = new Set[0];
        // The selected belt or run (the screens' belt card fills it with belt ids): its tread is drawn again, lit, just above.
        public readonly HashSet<int> HighlightIds = new HashSet<int>();
        InstancedBatch[] lit = new InstancedBatch[Shapes];
        Mesh[] woodTread;
        Material litMat;
        // A side join (13 Nov night, Yassine: "nothing has changed on the belt but I saw it starting to produce"): a tile fed on a
        // flank (sim BeltSideIn: a maker joined on its side, a belt end arriving) wears an inlet on that side, a short tread from
        // the tile's edge to its middle, so the join shows.
        InstancedBatch inlets;
        readonly List<Matrix4x4> inletAt = new List<Matrix4x4>();
        readonly List<int> inletTile = new List<int>();
        public static int InletsShown;   // the parade's side join check reads it
        bool oak;
        // How much each tile's shapes are scaled across the ground to fill one tile: the shapes reach the
        // tile's edges at plus and minus 1 (a 2 unit tile), so on a 1 unit tile they are drawn at half.
        // The oak shapes are measured instead, so a set rebuilt at the tile's size is drawn at 1.
        float fit = 1f;
        // Worked out with the layout: the roller at the start of each run, where nothing feeds the tile.
        Matrix4x4[] startCap = new Matrix4x4[0];
        bool[] starts = new bool[0];
        int startBuildings = int.MinValue, startSplitters = int.MinValue;

        // The scrolling tread, for the fork and merge arms the game layer builds.
        public Material TreadMaterial { get { if (caps == null) Make(); return stripeMat; } }
        Material stripeMat, stillMat;
        Texture2D stripes;
        float stripePhase;
        public float StripePhase => stripePhase;   // the pause check (Parade quick)
        bool anyStill;
        // Worked out once per layout: where each tile stands and which of the three shapes it is.
        Matrix4x4[] placed = new Matrix4x4[0];
        int placedCount;
        public Matrix4x4 PlacedAt(int i) => placed[i];   // checks: each belt piece as drawn
        public int PlacedCount => placedCount;
        public float Fit => fit;   // checks: a piece's mesh runs half a tile over Fit ahead and behind its middle, in its own frame
        byte[] shape = new byte[0];

        public void Show(RenderSnapshot cur, float alpha, Rect view)
        {
            if (caps == null) Make();
            if (cur.BeltVersion != version || (oak && (cur.BuildingVersion != startBuildings || cur.SplitterVersion != startSplitters))) Rebuild(cur);
            if (sets.Length != StepNames.Length) sets = new Set[StepNames.Length];
            sets[0] ??= new Set { frames = frames, rails = rails, running = running, still = still, greyFrames = greyFrames, greyRails = greyRails, greyTops = greyTops, caps = caps, wood = wood, greyWood = greyWood, stripeMat = stripeMat, stillMat = stillMat };
            // The stripes move at the sim's belt speed for the season (slower in winter); the phase
            // adds up so a speed change does not make them jump.
            stripePhase = Mathf.Repeat(stripePhase - WorldKit.GameDt * Speed * cur.BeltSpeedScale * StripesPerUnit, 1f);
            foreach (var st in sets)
            {
                if (st == null) continue;
                st.stripeMat.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase));
                // A backed up tile stands still (Yassine: a stopped belt looks stopped): the still material
                // keeps the offset it had when the first tile stopped.
                if (!st.anyStill) st.stillMat.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase));
                for (int k = 0; k < Shapes; k++) { st.frames[k].Clear(); st.rails[k].Clear(); st.running[k].Clear(); st.still[k].Clear(); st.greyFrames[k].Clear(); st.greyRails[k].Clear(); st.greyTops[k].Clear(); }
                st.caps.Clear(); st.wood.Clear(); st.greyWood.Clear();
                st.anyStill = false;
            }
            bool litOn = oak && HighlightIds.Count > 0;
            if (litOn) { litMat ??= WorldKit.Toon(new Color(1f, 0.85f, 0.35f), null, 0f, new Color(0.8f, 0.6f, 0.2f)); for (int k = 0; k < Shapes; k++) lit[k] ??= new InstancedBatch(woodTread[k], litMat, false); for (int k = 0; k < Shapes; k++) lit[k].Clear(); }
            // FTT-384: the two tiles of a belt elevator are drawn by the elevator drawing (WorldGame.Elevators.cs), never as flat belt tiles.
            NoteElevatorTiles(cur);
            for (int i = 0; i < cur.BeltCount && i < placed.Length; i++)
            {
                if (!view.Contains(new Vector2(cur.BeltPosX[i], cur.BeltPosY[i])) || OnElevator(cur, i)) continue;
                int k = shape[i];
                int tier = cur.BeltTier[i];
                var S = tier > 0 && tier < sets.Length && sets[tier] != null ? sets[tier] : sets[0];
                if (k == Over) (cur.BeltGrey[i] ? S.greyWood : S.wood).Add(placed[i]);
                // A tile rising or coming down is plain grey; the sim moves nothing onto a frame.
                if (cur.BeltGrey[i]) { S.greyFrames[k].Add(placed[i]); S.greyRails[k].Add(placed[i]); S.greyTops[k].Add(placed[i]); continue; }
                S.frames[k].Add(placed[i]); S.rails[k].Add(placed[i]);
                if (cur.BeltStopped[i]) { S.still[k].Add(placed[i]); S.anyStill = true; } else S.running[k].Add(placed[i]);
                if (cur.BeltDeadEnd[i]) S.caps.Add(placed[i]);
                if (oak && starts[i]) S.caps.Add(startCap[i]);
                if (litOn && HighlightIds.Contains(cur.BeltId[i])) lit[k].Add(Matrix4x4.Translate(Vector3.up * 0.03f) * placed[i]);
            }
            AddRuins(cur, view);
            foreach (var st in sets)
            {
                if (st == null) continue;
                for (int k = 0; k < Shapes; k++) { st.frames[k].Draw(); st.rails[k].Draw(); st.running[k].Draw(); st.still[k].Draw(); st.greyFrames[k].Draw(); st.greyRails[k].Draw(); st.greyTops[k].Draw(); }
                st.caps.Draw(); st.wood.Draw(); st.greyWood.Draw();
            }
            if (litOn) for (int k = 0; k < Shapes; k++) lit[k].Draw();
            inlets ??= new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Toon(new Color(0.66f, 0.48f, 0.28f), null, 2f), false);
            inlets.Clear();
            for (int j = 0; j < inletAt.Count; j++)
            {
                int t = inletTile[j];
                if (t < cur.BeltCount && view.Contains(new Vector2(cur.BeltPosX[t], cur.BeltPosY[t])) && !cur.BeltGrey[t]) inlets.Add(inletAt[j]);
            }
            foreach (var plank in ruinPlanks) inlets.Add(plank);
            InletsShown = inletAt.Count;
            inlets.Draw();

            while (batches.Count < Looks.Count) { var l = Looks[batches.Count]; batches.Add(new InstancedBatch(l.Mesh, l.Material, false)); }
            foreach (var b in batches) b.Clear();
            // Each item slides from where it was one tick ago to where it is, one tick late like the hero.
            // Never ahead of the sim: a guess slides a blocked item forward, then the next tick snaps it back.
            if (hidden.Count > 0) FollowSpots(cur, alpha);
            for (int i = 0; i < cur.BeltItemCount; i++)
            {
                int k = cur.ItemKind[i];
                if (!Drawable(cur, i, k)) continue;
                float x = Mathf.Lerp(cur.ItemPrevX[i], cur.ItemX[i], alpha), y = Mathf.Lerp(cur.ItemPrevY[i], cur.ItemY[i], alpha);
                if (!view.Contains(new Vector2(x, y))) continue;
                if (hidden.Count > 0 && Hidden(x, y)) continue;
                var look = Looks[k];
                var dir = new Vector3(cur.ItemDirX[i], 0, cur.ItemDirY[i]);
                float height = Top + look.Lift * ItemScale + ItemTilt(x, y);   // on a tilted piece it rides the slope
                if (cur.ItemBridge[i])
                {
                    float tile = RenderSnapshot.TileSize;
                    height += Rise(((x - (Mathf.Floor(x / tile) + 0.5f) * tile) * dir.x + (y - (Mathf.Floor(y / tile) + 0.5f) * tile) * dir.z) / fit);
                }
                var rot = (dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity) * look.Turn;
                var drawnAt = WorldKit.ToWorld(x, y, height);
                MakerPass.StepNote(drawnAt, "belt " + (ItemNames != null && k < ItemNames.Count ? ItemNames[k] : k.ToString()));   // FTT-321: the step check sees every drawn belt item
                if (beds.Count > 0) NoteEntry(new Vector2(x, y), k, drawnAt);
                batches[k].Add(Matrix4x4.TRS(drawnAt, rot, look.Scale * ItemScale));
            }
            // Items hopping off a belt into a tower beside it (17 Nov, sim 017ee9e): a short arc from the tile into the building, smaller
            // as it goes in, then gone.
            for (int h = hops.Count - 1; h >= 0; h--)
            {
                var hp = hops[h];
                float t = (Time.time - hp.start) / HopSeconds;
                if (t >= 1f || hp.kind < 0 || hp.kind >= batches.Count) { hops.RemoveAt(h); continue; }
                var look = Looks[hp.kind];
                var from = hp.from + Vector3.up * (Top + look.Lift * ItemScale);
                var p = Vector3.Lerp(from, hp.to + Vector3.up * 1.2f, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.8f;
                var dir = hp.to - hp.from; dir.y = 0f;
                var rot = (dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity) * look.Turn;
                batches[hp.kind].Add(Matrix4x4.TRS(p, rot, look.Scale * ItemScale * Mathf.Lerp(1f, 0.6f, t)));
            }
            foreach (var b in batches) b.Draw();
        }

        const float HopSeconds = 0.35f;
        struct HopItem { public int kind; public Vector3 from, to; public float start; }
        readonly List<HopItem> hops = new List<HopItem>();
        public int HopsStarted;   // for the scenes
        void Hop(int kind, Vector3 from, Vector3 to) { if (hops.Count < 256) { hops.Add(new HopItem { kind = kind, from = from, to = to, start = Time.time }); HopsStarted++; } }
        void OnEnable() { FeelHooks.ItemHop += Hop; }
        void OnDisable() { FeelHooks.ItemHop -= Hop; }

        // 26 Nov (FTT-316, rules 142: a destroyed belt piece or splitter stays as a ruin, the snapshot's Gap* rows): each ruin is its own piece
        // (the shape its sides make: straight, a turn, a bridge, water; the step of the ladder it had) drawn as the grey frame of a piece
        // under construction, squashed to under half height and tipped a little, with four loose planks on the ground. The tip and the planks come
        // from the ruin's id, so they stay the same every frame. A splitter's ruin is a crossing of two. Gone when the rules stop listing it.
        readonly List<Matrix4x4> ruinPlanks = new List<Matrix4x4>();
        public static int RuinsDrawn;   // checks: ruins drawn this frame
        void AddRuins(RenderSnapshot cur, Rect view)
        {
            ruinPlanks.Clear();
            int shown = 0;
            for (int i = 0; i < cur.GapCount; i++)
            {
                var mid = new Vector2((cur.GapFromX[i] + cur.GapToX[i]) * 0.5f, (cur.GapFromY[i] + cur.GapToY[i]) * 0.5f);
                if (!view.Contains(mid)) continue;
                int tier = cur.GapTier[i], side = cur.GapOut[i], from = cur.GapIn[i];
                var S = tier > 0 && tier < sets.Length && sets[tier] != null ? sets[tier] : sets[0];
                int plain = from == (side + 2) % 4 ? Straight : from == (side + 1) % 4 ? FromRight : FromLeft;
                int shapeOf = cur.GapSplitter[i] ? Straight : cur.GapBridge[i] ? Over : cur.GapWater[i] ? Water + plain : plain;
                var rng = new System.Random(cur.GapId[i]);
                float yaw = cur.GapSplitter[i] ? cur.GapRotation[i] : side * 90f;
                for (int part = 0; part < (cur.GapSplitter[i] ? 2 : 1); part++)
                {
                    var tile = WorldKit.GroundTile(mid, yaw + part * 90f, new Vector3(fit, 1f, fit));
                    var broken = tile * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(rng.Next(-8, 9), 0f, rng.Next(-10, 11)), new Vector3(1f, 0.4f, 1f));
                    if (shapeOf == Over) S.greyWood.Add(broken);
                    S.greyFrames[shapeOf].Add(broken); S.greyRails[shapeOf].Add(broken); S.greyTops[shapeOf].Add(broken);
                }
                var at = WorldKit.ToWorld(mid.x, mid.y, 0f);
                for (int p = 0; p < 4; p++)
                    ruinPlanks.Add(Matrix4x4.TRS(at + new Vector3((float)rng.NextDouble() - 0.5f, 0.05f, (float)rng.NextDouble() - 0.5f) * 0.8f, Quaternion.Euler(0f, rng.Next(180), 0f), new Vector3(0.12f, 0.05f, 0.5f)));
                shown++;
            }
            RuinsDrawn = shown;
        }

        void Rebuild(RenderSnapshot s)
        {
            version = s.BeltVersion;
            startBuildings = s.BuildingVersion; startSplitters = s.SplitterVersion;
            if (placed.Length < s.BeltCount) { int n = s.BeltCount + 256; placed = new Matrix4x4[n]; shape = new byte[n]; startCap = new Matrix4x4[n]; starts = new bool[n]; }
            placedCount = s.BeltCount;
            FindBeds(s); tilts.Clear(); TiltSlopes.Clear();
            for (int i = 0; i < s.BeltCount; i++)
            {
                int side = s.BeltOut[i], from = s.BeltIn[i];
                int plain = from == (side + 2) % 4 ? Straight : from == (side + 1) % 4 ? FromRight : FromLeft;
                shape[i] = (byte)(s.BeltBridge[i] ? Over : s.BeltWater[i] ? Water + plain : plain);
                var scale = new Vector3(fit, 1f, fit);
                // On the ground's slope (WorldKit.GroundTile, shared with ui's ghost): a belt up a ramp is one sloping line, no steps.
                var bAt = new Vector2(s.BeltPosX[i], s.BeltPosY[i]);
                var tilt = new Tilt { Centre = bAt, Way = SideVector(side), Length = RenderSnapshot.TileSize };
                float reach = 0f;
                if (!s.BeltBridge[i])
                {
                    // the machine ahead: the piece rises toward it; the machine behind (an out end): the piece falls away from it, so it rises toward `from`
                    if (InBed(bAt + tilt.Way * RenderSnapshot.TileSize * 0.75f, out float up, out reach)) tilt.Rise = up;
                    else if (InBed(bAt + SideVector(from) * RenderSnapshot.TileSize * 0.75f, out float down, out reach)) { tilt.Rise = down; tilt.Way = SideVector(from); }
                }
                tilt.Length += reach; tilt.Far = bAt - tilt.Way * RenderSnapshot.TileSize * 0.5f;
                if (tilt.Any) TiltSlopes.Add(0f);   // filled below, once the piece is placed
                if (tilt.Any) tilts[(Mathf.FloorToInt(bAt.x / RenderSnapshot.TileSize), Mathf.FloorToInt(bAt.y / RenderSnapshot.TileSize))] = tilt;
                if (tilt.Any)
                {
                    // longer toward the machine by the reach: its far end stays where it was, its near end meets the bed's end
                    var stretched = new Vector3(fit, 1f, fit * tilt.Length / RenderSnapshot.TileSize);
                    var mid = bAt + tilt.Way * (reach * 0.5f);
                    placed[i] = WorldKit.GroundTile((x, y) => Ground.At(x, y) + TiltLift(tilt, x, y), mid, side * 90f, stretched, 0f, tilt.Length * 0.5f);
                    var al = placed[i].GetColumn(2); TiltSlopes[TiltSlopes.Count - 1] = al.y / Mathf.Sqrt(al.x * al.x + al.z * al.z);
                }
                else placed[i] = WorldKit.GroundTile(bAt, side * 90f, scale);
                startCap[i] = WorldKit.GroundTile(bAt, from * 90f, scale);   // the roller on the side items come in by
            }
            if (oak) FindStarts(s);
            inletAt.Clear(); inletTile.Clear();
            float tile = RenderSnapshot.TileSize;
            for (int i = 0; i < s.BeltCount; i++)
            {
                int bits = s.BeltSideIn[i];
                if (bits == 0 || s.BeltBridge[i]) continue;
                var mid = WorldKit.ToWorld(s.BeltPosX[i], s.BeltPosY[i]);
                for (int side = 0; side < 4; side++)
                {
                    if ((bits & (1 << side)) == 0) continue;
                    var dir = Quaternion.Euler(0, side * 90f, 0) * Vector3.forward;   // 0 north (+z), 1 east (+x), as the tiles turn
                    var outDir = Quaternion.Euler(0, s.BeltOut[i] * 90f, 0) * Vector3.forward;
                    if (Vector3.Dot(dir, outDir) < -0.5f || Vector3.Dot(dir, outDir) > 0.5f)
                    {
                        // Straight across (fed from behind or ahead): the short tread from the edge.
                        inletAt.Add(Matrix4x4.TRS(mid + dir * (tile * 0.3f) + Vector3.up * (Top * 0.5f), Quaternion.LookRotation(dir), new Vector3(Width * fit * 0.62f, Top, tile * 0.4f)));
                        inletTile.Add(i);
                        continue;
                    }
                    // A flank: a quarter arc round the corner between the fed side and the way out, so the side belt curves in.
                    var corner = mid + (dir + outDir) * (tile * 0.5f);
                    float r = tile * 0.5f;
                    const int Bits = 4;
                    for (int b = 0; b < Bits; b++)
                    {
                        float a0 = b * 90f / Bits, a1 = (b + 1) * 90f / Bits;
                        Vector3 P(float a) => corner + (-outDir * Mathf.Cos(a * Mathf.Deg2Rad) - dir * Mathf.Sin(a * Mathf.Deg2Rad)) * r;
                        var p0 = P(a0); var p1 = P(a1);
                        var seg = p1 - p0;
                        inletAt.Add(Matrix4x4.TRS((p0 + p1) * 0.5f + Vector3.up * (Top * 0.5f), Quaternion.LookRotation(seg), new Vector3(Width * fit * 0.62f, Top, seg.magnitude * 1.15f)));
                        inletTile.Add(i);
                    }
                }
            }
        }



        // A belt's first tile gets its start cap: the sim says whether anything feeds each tile's in side (BeltFed, World.BeltFedAt,
        // sim a08df40). The world no longer guesses it from neighbour cells (the sweep of 12 Nov).
        void FindStarts(RenderSnapshot s)
        {
            for (int i = 0; i < s.BeltCount; i++) starts[i] = !s.BeltFed[i];
        }

        // The middle line of a tile, the sim's curve (World.BeltItemPosition): from the side items come
        // in by, past the centre, to the side they leave by. Local to a tile whose items leave by +z.
        static Vector3 Line(int kind, float u, out Vector3 along)
        {
            var from = kind == FromRight ? Vector3.right : kind == FromLeft ? Vector3.left : Vector3.back;
            float w = 1f - u;
            along = (w * -from + u * Vector3.forward).normalized;
            var at = w * w * from + u * u * Vector3.forward;
            if (kind == Over) at.y = Rise(at.z);
            return at;
        }

        // How high a bridge rides at this distance from its tile's centre, along the line: level with
        // the belts at the tile's edges, up on the deck over the belt below.
        static float Rise(float along)
        {
            float t = Mathf.InverseLerp(1f, DeckFlat, Mathf.Abs(along));
            return Deck * t * t * (3f - 2f * t);
        }

        void Make()
        {
            var frameMat = WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f), null, 0f);
            var railMat = WorldKit.Toon(new Color(0.42f, 0.37f, 0.3f), null, 0f);
            var capMat = WorldKit.Toon(new Color(0.22f, 0.2f, 0.18f), null, 0f);
            var woodMat = WorldKit.Toon(new Color(0.5f, 0.34f, 0.2f), null, 0f);
            var greyLow = WorldKit.Toon(new Color(0.42f, 0.42f, 0.44f), null, 0f);
            var greyHigh = WorldKit.Toon(new Color(0.58f, 0.58f, 0.6f), null, 0f);
            stripeMat = WorldKit.Toon(Color.white, Stripes(), 0f);
            stillMat = WorldKit.Toon(Color.white, Stripes(), 0f);
            float half = Width / 2f, surface = half - Inset;
            fit = RenderSnapshot.TileSize / 2f;
            if (MakeOak(greyLow, greyHigh)) return;
            for (int k = 0; k < Shapes; k++)
            {
                int kind = k >= Water ? k - Water : k;   // no oak set: a water tile is drawn as the plain one
                Vector3 Path(float u, out Vector3 along) => Line(kind, u, out along);
                int Seg = kind == Over ? BridgeSeg : TileSeg;
                var frame = new Solid(); frame.Bar(Path, Seg, -half, half, 0f, Top - 0.02f);
                // A dark line across the in edge of every tile, on top of the stripes and not moving:
                // it shows where one tile ends and the next begins.
                frame.Strip((float u, out Vector3 along) => Path(u * 0.04f, out along), 1, -half, half, Top + 0.015f, 0f);
                var rail = new Solid();
                rail.Bar(Path, Seg, -half, -half + Rail, Top - 0.02f, Top + 0.08f);
                rail.Bar(Path, Seg, half - Rail, half, Top - 0.02f, Top + 0.08f);
                var top = new Solid(); top.Strip(Path, Seg, -surface, surface, Top + 0.005f, 1f);
                var frameMesh = frame.Mesh("belt frame");
                var railMesh = rail.Mesh("belt rails");
                frames[k] = new InstancedBatch(frameMesh, frameMat, false);
                rails[k] = new InstancedBatch(railMesh, railMat, false);
                var surfaceMesh = top.Mesh("belt top");
                running[k] = new InstancedBatch(surfaceMesh, stripeMat, false);
                still[k] = new InstancedBatch(surfaceMesh, stillMat, false);
                greyFrames[k] = new InstancedBatch(frameMesh, greyLow, false);
                greyRails[k] = new InstancedBatch(railMesh, greyHigh, false);
                greyTops[k] = new InstancedBatch(surfaceMesh, greyHigh, false);
            }
            // An open end (a belt that leads nowhere, where its items stop): a low wall across its far side.
            var cap = new Solid();
            cap.Bar((float u, out Vector3 along) => { along = Vector3.forward; return Vector3.forward * (0.84f + u * 0.14f); }, 1, -half - 0.02f, half + 0.02f, 0f, Top + 0.1f);
            caps = new InstancedBatch(cap.Mesh("belt cap"), capMat, false);
            // The bridge's plank deck under its belt, and a post each side of the belt below.
            var timber = new Solid();
            timber.Bar((float u, out Vector3 along) => Line(Over, u, out along), BridgeSeg, -half - 0.07f, half + 0.07f, -0.07f, 0f);
            foreach (float z in new[] { -Post, Post })
                timber.Bar((float u, out Vector3 along) => { along = Vector3.forward; return Vector3.forward * (z - 0.07f + u * 0.14f); }, 1, -half, half, 0f, Rise(Post));
            var timberMesh = timber.Mesh("belt bridge timber");
            wood = new InstancedBatch(timberMesh, woodMat, false);
            greyWood = new InstancedBatch(timberMesh, greyLow, false);
        }

        // The oak shapes, when content's models are in the art table: false (and nothing made) when one is missing.
        bool MakeOak(Material greyLow, Material greyHigh)
        {
            string[] files = LookTable.List("beltShapes");   // content's model of each belt shape, in the order of the shapes (Looks.json)
            if (files.Length < Shapes) return false;
            var frameMeshes = new Mesh[Shapes]; var treadMeshes = new Mesh[Shapes];
            for (int k = 0; k < Shapes; k++)
            {
                frameMeshes[k] = Oak.Mesh(files[k], files[k] + "_frame");
                treadMeshes[k] = Oak.Mesh(files[k], files[k] + "_tread");
                // A water tile whose file is missing is drawn as the plain one; any other missing shape: no oak set.
                if (k >= Water && (frameMeshes[k] == null || treadMeshes[k] == null)) { frameMeshes[k] = frameMeshes[k - Water]; treadMeshes[k] = treadMeshes[k - Water]; }
                if (frameMeshes[k] == null || treadMeshes[k] == null) return false;
            }
            var end = Oak.Mesh("belt_end", "belt_end");
            if (end == null) return false;
            oak = true;
            // The straight frame runs the whole tile along its line: its length is the tile it was made for.
            float made = frameMeshes[Straight].bounds.size.z;
            fit = made > 0.1f ? RenderSnapshot.TileSize / made : 1f;
            // 18 Nov (Yassine: belts too white in winter): the frame takes snow as light patches (side beams and edges), not a coat.
            var palette = new Material(Oak.Palette()) { name = "belt frame", enableInstancing = true };
            palette.SetFloat("_SnowPatch", 1f);
            stripeMat = Oak.Tread();
            stillMat = Oak.Tread();
            for (int k = 0; k < Shapes; k++)
            {
                frames[k] = new InstancedBatch(frameMeshes[k], palette, false);
                rails[k] = new InstancedBatch(null, palette, false);   // the oak frame has its rails
                running[k] = new InstancedBatch(treadMeshes[k], stripeMat, false);
                still[k] = new InstancedBatch(treadMeshes[k], stillMat, false);
                greyFrames[k] = new InstancedBatch(frameMeshes[k], greyLow, false);
                greyRails[k] = new InstancedBatch(null, greyHigh, false);
                greyTops[k] = new InstancedBatch(treadMeshes[k], greyHigh, false);
            }
            caps = new InstancedBatch(end, palette, false);
            wood = new InstancedBatch(null, palette, false);   // the oak bridge has its posts and deck
            greyWood = new InstancedBatch(null, greyLow, false);
            woodTread = treadMeshes;
            if (sets.Length != StepNames.Length) sets = new Set[StepNames.Length];
            for (int t = 1; t < StepNames.Length; t++) sets[t] = MakeStep(t, files, frameMeshes, treadMeshes, palette, greyLow, greyHigh);
            return true;
        }

        // One step's set (plank, stone, iron) from its game files; a piece whose file is missing is drawn as the wood belt's piece,
        // and null when the step has no straight piece at all (then every tile of that step draws as wood).
        Set MakeStep(int t, string[] files, Mesh[] woodFrame, Mesh[] woodTreadMesh, Material palette, Material greyLow, Material greyHigh)
        {
            string step = StepNames[t];
            var frameMeshes = new Mesh[Shapes]; var treadMeshes = new Mesh[Shapes];
            for (int k = 0; k < Shapes; k++)
            {
                string f = files[k] + "_" + step;
                frameMeshes[k] = Oak.Mesh(f, f + "_frame"); treadMeshes[k] = Oak.Mesh(f, f + "_tread");
                if (frameMeshes[k] == null || treadMeshes[k] == null) { frameMeshes[k] = woodFrame[k]; treadMeshes[k] = woodTreadMesh[k]; }
            }
            var end = Oak.Mesh("belt_end_" + step, "belt_end_" + step);
            if (frameMeshes[Straight] == woodFrame[Straight] || end == null) return null;
            var tread = Oak.Tread("belt_band_" + step);
            var still = Oak.Tread("belt_band_" + step);
            var st = new Set { stripeMat = tread, stillMat = still, frames = new InstancedBatch[Shapes], rails = new InstancedBatch[Shapes], running = new InstancedBatch[Shapes], still = new InstancedBatch[Shapes], greyFrames = new InstancedBatch[Shapes], greyRails = new InstancedBatch[Shapes], greyTops = new InstancedBatch[Shapes] };
            for (int k = 0; k < Shapes; k++)
            {
                st.frames[k] = new InstancedBatch(frameMeshes[k], palette, false);
                st.rails[k] = new InstancedBatch(null, palette, false);
                st.running[k] = new InstancedBatch(treadMeshes[k], tread, false);
                st.still[k] = new InstancedBatch(treadMeshes[k], still, false);
                st.greyFrames[k] = new InstancedBatch(frameMeshes[k], greyLow, false);
                st.greyRails[k] = new InstancedBatch(null, greyHigh, false);
                st.greyTops[k] = new InstancedBatch(treadMeshes[k], greyHigh, false);
            }
            st.caps = new InstancedBatch(end, palette, false);
            st.wood = new InstancedBatch(null, palette, false);
            st.greyWood = new InstancedBatch(null, greyLow, false);
            return st;
        }

        delegate Vector3 PathAt(float u, out Vector3 along);

        // A small mesh builder: bars and flat strips laid along a path, with their normals set here.
        // Each face is written in both windings, because the toon shader culls back faces.
        sealed class Solid
        {
            readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, float va = 0f, float vb = 0f)
            {
                int n = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                normals.Add(na); normals.Add(na); normals.Add(nb); normals.Add(nb);
                uv.Add(new Vector2(0, va)); uv.Add(new Vector2(1, va)); uv.Add(new Vector2(1, vb)); uv.Add(new Vector2(0, vb));
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }) tris.Add(n + i);
            }

            // A point of the line with the way it runs there and its right hand side.
            static Vector3 At(PathAt path, float t, out Vector3 along, out Vector3 side)
            {
                var at = path(t, out along);
                side = Vector3.Cross(Vector3.up, along);
                return at;
            }

            // A bar across l to r of the line (right of the way of travel is positive), y0 to y1 high:
            // its top, its two walls and its two ends.
            public void Bar(PathAt path, int segments, float l, float r, float y0, float y1)
            {
                var a = At(path, 0f, out var alongA, out var sideA);
                Vector3 up0 = Vector3.up * y0, up1 = Vector3.up * y1;
                Quad(a + sideA * l + up0, a + sideA * r + up0, a + sideA * r + up1, a + sideA * l + up1, -alongA, -alongA);
                for (int i = 1; i <= segments; i++)
                {
                    var b = At(path, (float)i / segments, out var alongB, out var sideB);
                    Quad(a + sideA * l + up1, a + sideA * r + up1, b + sideB * r + up1, b + sideB * l + up1, Vector3.up, Vector3.up);
                    Quad(a + sideA * r + up0, a + sideA * r + up1, b + sideB * r + up1, b + sideB * r + up0, sideA, sideB);
                    Quad(a + sideA * l + up1, a + sideA * l + up0, b + sideB * l + up0, b + sideB * l + up1, -sideA, -sideB);
                    a = b; alongA = alongB; sideA = sideB;
                }
                Quad(a + sideA * l + up0, a + sideA * r + up0, a + sideA * r + up1, a + sideA * l + up1, alongA, alongA);
            }

            // A flat strip l to r of the line at height y, its v running 0 to vEnd along the line, so
            // seams meet from tile to tile.
            public void Strip(PathAt path, int segments, float l, float r, float y, float vEnd)
            {
                var a = At(path, 0f, out var alongA, out var sideA);
                var up = Vector3.up * y;
                for (int i = 1; i <= segments; i++)
                {
                    var b = At(path, (float)i / segments, out var alongB, out var sideB);
                    Quad(a + sideA * l + up, a + sideA * r + up, b + sideB * r + up, b + sideB * l + up, Vector3.up, Vector3.up, vEnd * (i - 1) / segments, vEnd * i / segments);
                    a = b; alongA = alongB; sideA = sideB;
                }
            }

            public Mesh Mesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(points);
                m.SetNormals(normals);
                m.SetUVs(0, uv);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        Texture2D Stripes()
        {
            if (stripes != null) return stripes;
            stripes = new Texture2D(2, 8) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 2; x++)
                    stripes.SetPixel(x, y, y < 1 ? new Color(0.2f, 0.19f, 0.18f) : new Color(0.36f, 0.34f, 0.31f));
            stripes.Apply();
            return stripes;
        }
    }
}
