using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 27 Nov, FTT-384 (his words: "many plates going up non stop like an escalator but vertical or slightly oblique, so that we can carry things
    // up or down a cliff"; his yes on FTT-380: each thing stands upright on its plate and is seen the whole ride). The belt elevators, drawn
    // from the rules' picture (RenderSnapshot.Elevator*, rules 147) with art's parts (FTT-383, docs/art/belts/build_elevator.py):
    // - the tower: the step's foot, as many middles as the rise (stretched in height to the real rise) and the head, upright, in one frame
    //   at the foot tile's middle, +z toward the top tile, stretched along z to the real distance from foot to top (a cliff that leans);
    // - the plates: never stopping, round the chain loop at the belt's speed, still when the rules stop the belt there;
    // - every thing riding (ItemRide >= 0): along the foot deck, up (or down) on a plate, along the head deck, from the rules' own progress,
    //   so it leaves the belt and comes back onto it where the belt draws it, with no jump. The belt pass leaves these things and these two
    //   tiles to this pass. Which files: the look table's "beltElevator" list (foot, middle, head, plate), with the belt's step words after.
    public sealed partial class WorldGame
    {
        static readonly bool newRunElevators = PerRun(w => w.ClearElevators());

        // The path, in the elevator's frame (one unit a tile), as art made it: the chain's up run and down run, the wheels' axle line and
        // radius, the incoming deck's end, the outgoing deck's start, the belt's top. Art's header says each.
        const float LiftZU = -0.05f, LiftZD = 0.29f, LiftZC = (LiftZU + LiftZD) / 2f, LiftR = (LiftZD - LiftZU) / 2f;
        const float LiftTop = BeltRenderer.Top, LiftHeadWheel = LiftTop - LiftR, LiftFootWheel = LiftTop, LiftHeadDeckEnd = 1.5f;

        sealed class LiftLook
        {
            public Transform Root, FootWheel, HeadWheel;
            public Quaternion FootWheelRest, HeadWheelRest;
            public bool Whole;
            public readonly List<Transform> Middles = new List<Transform>();
            public byte Tier = 255;
            public float Rise, Stretch, Phase, WheelTurn;
            public bool Up;
            public readonly List<float> Rides = new List<float>(), LastRides = new List<float>();
            public readonly List<float> RidesDrawn = new List<float>();   // the places the riders are DRAWN at (the smoothed ride), what the plates follow; Rides is the rules' own, for the counts
            public Material Tread; public float TreadPhase;   // FTT-384: one tread material for each elevator, so each scrolls its own way
        }

        readonly Dictionary<int, LiftLook> liftLooks = new Dictionary<int, LiftLook>();
        readonly HashSet<int> liftSeen = new HashSet<int>();
        readonly List<int> liftGone = new List<int>();
        InstancedBatch[] plateBatches, liftItems;
        Material plateMat;
        public static int SkipNoElevator, SkipNoLook, SkipNoBatch;   // checks: why a rider in the picture was not drawn (FTT-384)

        // For the scenes: elevators drawn, plates drawn, things riding in the rules' picture and things this pass drew on their way, things
        // that came onto an elevator and that left one since the run began, the elevators drawn with no tower model (a missing file), and
        // the widest gap between where the path starts or ends and the middle of the belt tile edge it meets (0 means the belt meets it).
        public int ElevatorsDrawn, PlatesDrawn, RidingInPicture, RidingDrawn, ElevatorsWithoutModel;
        public int RideEntered, RideLeft;
        public float ElevatorSeamGap;

        void ClearElevators()
        {
            foreach (var l in liftLooks.Values) if (l.Root != null) Destroy(l.Root.gameObject);
            liftLooks.Clear();
            RideEntered = RideLeft = 0;
        }

        // The look table's files: foot, middle, head, plate; null when the table has no such list.
        static string[] liftFilesCache; static bool liftFilesRead;   // the look table does not change in a run: read the list once, not every frame (the sinking build ran 34 to 49 ms a frame with elevators on its map)
        static string[] LiftFiles { get { if (!liftFilesRead) { var f = LookTable.List("beltElevator"); liftFilesCache = f.Length >= 4 ? f : null; liftFilesRead = true; } return liftFilesCache; } }
        static string StepFile(string file, int tier)
        {
            var steps = LookTable.List("beltSteps");
            string step = tier > 0 && tier < steps.Length ? steps[tier] : "";
            return string.IsNullOrEmpty(step) ? file : file + "_" + step;
        }

        // Called once a frame after the belts (with the same alpha): every elevator and every thing riding one.
        void ShowElevators(RenderSnapshot cur, float alpha)
        {
            ElevatorsDrawn = PlatesDrawn = RidingInPicture = RidingDrawn = ElevatorsWithoutModel = 0;
            ElevatorSeamGap = 0f;
            if (cur == null) return;
            var files = LiftFiles;
            if (cur.ElevatorCount == 0 && liftLooks.Count == 0) return;
            liftSeen.Clear();
            float u = belts.Fit;                                      // art's unit (a tile) in the world's metres, as the belt pieces
            float tile = RenderSnapshot.TileSize;
            float speed = belts.Speed * cur.BeltSpeedScale / u;       // in the frame's units a second
            float spacing = BeltSpacing() / u;
            EnsurePlateBatches(files);
            foreach (var b in plateBatches) b?.Clear();
            for (int n = 0; n < cur.ElevatorCount; n++)
            {
                int id = cur.ElevatorId[n];
                liftSeen.Add(id);
                if (!liftLooks.TryGetValue(id, out var look)) { liftLooks[id] = look = new LiftLook(); look.Tread = Oak.Tread(); }
                var foot = new Vector2(cur.ElevatorFootX[n], cur.ElevatorFootY[n]);
                var top = new Vector2(cur.ElevatorTopX[n], cur.ElevatorTopY[n]);
                float rise = (Ground.At(top.x, top.y) - Ground.At(foot.x, foot.y)) / u;
                float stretch = Mathf.Max(0.5f, (top - foot).magnitude / tile);
                byte tier = cur.ElevatorTier[n];
                if (look.Root == null || look.Tier != tier || Mathf.Abs(look.Rise - rise) > 0.01f || Mathf.Abs(look.Stretch - stretch) > 0.01f) BuildLift(look, files, tier, rise, stretch);
                look.Up = cur.ElevatorUp[n];
                var way = top - foot;
                look.Root.SetPositionAndRotation(WorldKit.ToWorld(foot.x, foot.y), Quaternion.LookRotation(new Vector3(way.x, 0f, way.y)));
                look.Root.localScale = new Vector3(u, u, u * stretch);
                if (!look.Root.gameObject.activeSelf) look.Root.gameObject.SetActive(true);
                if (!look.Whole) ElevatorsWithoutModel++;
                // The plates run unless the rules stop the belt on either of its tiles; the wheels turn with their chain.
                bool still = BeltStoppedById(cur, cur.ElevatorId[n]) || BeltStoppedById(cur, cur.ElevatorTailId[n]);
                float step = still ? 0f : speed * WorldKit.GameDt * (look.Up ? 1f : -1f);
                look.Phase += step;
                look.TreadPhase = Mathf.Repeat(look.TreadPhase - (still ? 0f : (look.Up ? 1f : -1f)) * WorldKit.GameDt * belts.Speed * cur.BeltSpeedScale / tile, 1f);   // the tread scrolls the way its own plates go, and rests when they rest
                look.Tread.SetTextureOffset("_BaseMap", new Vector2(0f, look.TreadPhase));
                look.WheelTurn += step / LiftR * Mathf.Rad2Deg;
                if (look.FootWheel != null) look.FootWheel.localRotation = look.FootWheelRest * Quaternion.Euler(-look.WheelTurn, 0f, 0f);   // about x, from art's rest
                if (look.HeadWheel != null) look.HeadWheel.localRotation = look.HeadWheelRest * Quaternion.Euler(-look.WheelTurn, 0f, 0f);
                look.Rides.Clear(); look.RidesDrawn.Clear();
                ElevatorsDrawn++;
                // The seam: the path's two ends against the middle of the two outer tile edges, in metres.
                var inEdge = WorldKit.ToWorld(foot.x - way.x / way.magnitude * tile * 0.5f, foot.y - way.y / way.magnitude * tile * 0.5f, LiftTop * u);
                var outEdge = WorldKit.ToWorld(top.x + way.x / way.magnitude * tile * 0.5f, top.y + way.y / way.magnitude * tile * 0.5f, LiftTop * u);
                ElevatorSeamGap = Mathf.Max(ElevatorSeamGap, Vector3.Distance(look.Root.TransformPoint(PathPoint(0f, rise)), inEdge));
                ElevatorSeamGap = Mathf.Max(ElevatorSeamGap, Vector3.Distance(look.Root.TransformPoint(PathPoint(PathLength(rise), rise)), outEdge));
            }
            DrawRiders(cur, alpha, u, spacing);
            foreach (var kv in liftLooks)
            {
                var look = kv.Value;
                if (!liftSeen.Contains(kv.Key)) continue;
                DrawPlates(look, spacing);
                CountRides(look);
            }
            foreach (var b in plateBatches) b?.Draw();
            foreach (var b in liftItems) b?.Draw();
            liftGone.Clear();
            foreach (var kv in liftLooks) if (!liftSeen.Contains(kv.Key)) liftGone.Add(kv.Key);
            foreach (int id in liftGone) { if (liftLooks[id].Root != null) Destroy(liftLooks[id].Root.gameObject); if (liftLooks[id].Tread != null) Destroy(liftLooks[id].Tread); liftLooks.Remove(id); }
        }

        // The belt's spacing (content's belt row), set where the belt's speed is set (WorldGame.cs, from the catalog).
        float beltSpacing = 0.75f;
        float BeltSpacing() => beltSpacing;

        static bool BeltStoppedById(RenderSnapshot cur, int id)
        {
            for (int i = 0; i < cur.BeltCount; i++) if (cur.BeltId[i] == id) return cur.BeltStopped[i];
            return false;
        }

        // The tower again, from the step's files: foot, the middles stretched in height to the real rise, head. The plates are batches.
        void BuildLift(LiftLook look, string[] files, byte tier, float rise, float stretch)
        {
            if (look.Root != null) Destroy(look.Root.gameObject);
            look.Root = new GameObject("belt elevator").transform;
            look.Root.SetParent(transform, false);
            look.Middles.Clear(); look.FootWheel = look.HeadWheel = null; look.Whole = false;
            look.Tier = tier; look.Rise = rise; look.Stretch = stretch;
            if (files == null) return;
            GameObject Part(string file, Vector3 at, float tall)
            {
                var go = Oak.Make(look.Root, StepFile(file, tier), look.Tread) ?? Oak.Make(look.Root, file, look.Tread);   // a step with no file: the wood one
                if (go == null) return null;
                go.transform.localPosition = at; go.transform.localScale = new Vector3(1f, tall, 1f);
                return go;
            }
            var footGo = Part(files[0], Vector3.zero, 1f);
            if (footGo != null) look.FootWheel = Oak.FindPart(footGo.transform, files[0] + "_wheel");
            if (look.FootWheel != null) look.FootWheelRest = look.FootWheel.localRotation;
            // art: middle k at 0.5 + k for k = 0 .. H - 2, each one tile tall, so the middles fill 0.5 to H - 0.5.
            float span = rise - 1f;
            int count = span > 0.05f ? Mathf.Max(1, Mathf.RoundToInt(span)) : 0;
            float each = count > 0 ? span / count : 1f;
            for (int k = 0; k < count; k++) { var m = Part(files[1], new Vector3(0f, 0.5f + k * each, 0f), each); if (m != null) look.Middles.Add(m.transform); }
            var headGo = Part(files[2], new Vector3(0f, rise, 0f), 1f);
            if (headGo != null) look.HeadWheel = Oak.FindPart(headGo.transform, files[2] + "_wheel");
            if (look.HeadWheel != null) look.HeadWheelRest = look.HeadWheel.localRotation;
            look.Whole = footGo != null && headGo != null && look.Middles.Count == count;
        }

        static int stepCount = -1;
        void EnsurePlateBatches(string[] files)
        {
            if (stepCount < 0) stepCount = Mathf.Max(1, LookTable.List("beltSteps").Length);
            int n = stepCount;
            if (plateBatches != null && plateBatches.Length == n) { EnsureItemBatches(); return; }
            plateMat ??= new Material(Oak.Palette()) { name = "elevator plate", enableInstancing = true };
            plateBatches = new InstancedBatch[n];
            for (int t = 0; t < n && files != null; t++)
            {
                string file = StepFile(files[3], t);
                var mesh = Oak.Mesh(file, file) ?? Oak.Mesh(files[3], files[3]);
                if (mesh != null) plateBatches[t] = new InstancedBatch(mesh, plateMat, false);
            }
            EnsureItemBatches();
        }

        void EnsureItemBatches()
        {
            if (liftItems != null && liftItems.Length == belts.Looks.Count) { foreach (var b in liftItems) b?.Clear(); return; }
            liftItems = new InstancedBatch[belts.Looks.Count];
            for (int k = 0; k < liftItems.Length; k++) liftItems[k] = new InstancedBatch(belts.Looks[k].Mesh, belts.Looks[k].Material, false);
        }

        // ---------- the path of a thing, in the elevator's frame, carrying up (going down: the same path backwards) ----------
        // A: the foot deck, from the tile's outer edge (z -0.5) to the plate at the up run; B: up on the plate, then a quarter round the head
        // wheel to its top (the give); C: the head deck to the top tile's outer edge (z 1.5). Its length in tiles: about 2 and the rise, as
        // the rules' ride (one tile and the rise, then one tile).
        static float LegA => LiftZU + 0.5f;
        static float LegB(float rise) => Mathf.Max(0f, rise - LiftR) + Mathf.PI * LiftR * 0.5f;
        static float LegC => LiftHeadDeckEnd - LiftZC;
        static float PathLength(float rise) => LegA + LegB(rise) + LegC;

        static Vector3 PathPoint(float d, float rise)
        {
            if (d < LegA) return new Vector3(0f, LiftTop, -0.5f + d);           // before 0: still on the belt tile before, in line
            d -= LegA;
            float upRun = Mathf.Max(0f, rise - LiftR);
            if (d < upRun) return new Vector3(0f, LiftTop + d, LiftZU);
            d -= upRun;
            float quarter = Mathf.PI * LiftR * 0.5f;
            if (d < quarter)
            {
                float a = Mathf.PI - d / LiftR;
                return new Vector3(0f, rise + LiftHeadWheel + LiftR * Mathf.Sin(a), LiftZC + LiftR * Mathf.Cos(a));
            }
            d -= quarter;
            return new Vector3(0f, rise + LiftTop, LiftZC + d);
        }

        // The plate under a thing at d along the path: on the up run and round the head wheel only; null on a deck.
        static bool OnPlate(float d, float rise) => d >= LegA && d < LegA + LegB(rise);

        // The plate loop, from the take (art's loop_point): s along the loop from the foot of the up run.
        static Vector3 LoopPoint(float s, float rise)
        {
            float up = Mathf.Max(0f, rise - LiftR), loop = 2f * up + 2f * Mathf.PI * LiftR;
            s = Mathf.Repeat(s, loop);
            if (s < up) return new Vector3(0f, LiftTop + s, LiftZU);
            s -= up;
            if (s < Mathf.PI * LiftR) { float a = Mathf.PI - s / LiftR; return new Vector3(0f, rise + LiftHeadWheel + LiftR * Mathf.Sin(a), LiftZC + LiftR * Mathf.Cos(a)); }
            s -= Mathf.PI * LiftR;
            if (s < up) return new Vector3(0f, rise + LiftHeadWheel - s, LiftZD);
            s -= up;
            float b = -s / LiftR;
            return new Vector3(0f, LiftFootWheel + LiftR * Mathf.Sin(b), LiftZC + LiftR * Mathf.Cos(b));
        }

        // Every thing riding an elevator: its elevator found from where the rules put it (on the lead tile or the tail tile), its place on
        // the path from the rules' ride, drawn one tick late like every belt item (the ride less what it moves in the rest of the tick).
        void DrawRiders(RenderSnapshot cur, float alpha, float u, float spacing)
        {
            if (cur.ItemRide == null || cur.ItemRide.Length == 0) return;
            float tile = RenderSnapshot.TileSize;
            for (int i = 0; i < cur.BeltItemCount && i < cur.ItemRide.Length; i++)
            {
                float ride = cur.ItemRide[i];
                if (ride < 0f) continue;
                RidingInPicture++;
                int n = ElevatorOfItem(cur, i);
                if (n < 0) { SkipNoElevator++; continue; }
                if (!liftLooks.TryGetValue(cur.ElevatorId[n], out var look) || look.Root == null) { SkipNoLook++; continue; }
                float rise = look.Rise;
                // How far it moved this tick, in the rules' tiles: on the lead tile the rules' picture moves it 1 / (1 + rise) as fast across.
                float moved2d = new Vector2(cur.ItemX[i] - cur.ItemPrevX[i], cur.ItemY[i] - cur.ItemPrevY[i]).magnitude / tile;
                float total = 2f + cur.ElevatorRise[n];
                bool onLead = ride * total < 1f + cur.ElevatorRise[n];
                float late = (1f - alpha) * moved2d * (onLead ? 1f + cur.ElevatorRise[n] : 1f) / total;
                float r = ride - late;                                   // may go below 0: still on the belt before, drawn in line
                look.Rides.Add(ride); look.RidesDrawn.Add(r);
                float len = PathLength(rise);
                float d = look.Up ? r * len : (1f - r) * len;
                var p = look.Root.TransformPoint(PathPoint(d, rise));
                int k = cur.ItemKind[i];
                if (k < 0 || k >= liftItems.Length || liftItems[k] == null) { SkipNoBatch++; continue; }
                var il = belts.Looks[k];
                var along = look.Root.forward * (look.Up ? 1f : -1f);
                var rot = Quaternion.LookRotation(along) * il.Turn;     // upright the whole way: the plate never tips
                liftItems[k].Add(Matrix4x4.TRS(p + Vector3.up * (il.Lift * BeltRenderer.ItemScale), rot, il.Scale * BeltRenderer.ItemScale));
                RidingDrawn++;
            }
        }

        // The elevator whose lead or tail tile the item's place is on (within half a tile of either middle), or -1.
        static int ElevatorOfItem(RenderSnapshot cur, int i)
        {
            float x = cur.ItemX[i], y = cur.ItemY[i], best = RenderSnapshot.TileSize * 1.6f;   // build 7f9e8376: a thing that has just come on the plate can be a little before the lead tile for a frame, it is still this elevator's
            best *= best;
            int found = -1;
            for (int n = 0; n < cur.ElevatorCount; n++)
            {
                float a = (cur.ElevatorFootX[n] - x) * (cur.ElevatorFootX[n] - x) + (cur.ElevatorFootY[n] - y) * (cur.ElevatorFootY[n] - y);
                float b = (cur.ElevatorTopX[n] - x) * (cur.ElevatorTopX[n] - x) + (cur.ElevatorTopY[n] - y) * (cur.ElevatorTopY[n] - y);
                float m = Mathf.Min(a, b);
                if (m < best) { best = m; found = n; }
            }
            return found;
        }

        // The plates: one under each thing on the up run or the head wheel, and empty ones round the rest of the loop at the belt's
        // spacing, turning with the chain, none within half a spacing of a carrying plate.
        readonly List<float> carryAt = new List<float>();
        void DrawPlates(LiftLook look, float spacing)
        {
            int t = look.Tier < plateBatches.Length ? look.Tier : 0;
            var batch = plateBatches[t] ?? plateBatches[0];
            if (batch == null || spacing <= 0.01f) return;
            float rise = look.Rise, len = PathLength(rise);
            float up = Mathf.Max(0f, rise - LiftR), loop = 2f * up + 2f * Mathf.PI * LiftR;
            carryAt.Clear();
            foreach (float ride in look.RidesDrawn)
            {
                float d = look.Up ? ride * len : (1f - ride) * len;
                if (!OnPlate(d, rise)) continue;
                float s = d - LegA;                                     // the loop and the path share the up run and the head's quarter
                carryAt.Add(s);
                batch.Add(look.Root.localToWorldMatrix * Matrix4x4.Translate(LoopPoint(s, rise)));
                PlatesDrawn++;
            }
            int plates = Mathf.Max(1, Mathf.FloorToInt(loop / spacing));
            float gap = loop / plates;
            for (int p = 0; p < plates; p++)
            {
                float s = Mathf.Repeat(look.Phase + p * gap, loop);
                bool near = false;
                foreach (float c in carryAt) { float dd = Mathf.Abs(Mathf.Repeat(s - c + loop * 0.5f, loop) - loop * 0.5f); if (dd < gap * 0.5f) { near = true; break; } }
                if (near) continue;
                batch.Add(look.Root.localToWorldMatrix * Matrix4x4.Translate(LoopPoint(s, rise)));
                PlatesDrawn++;
            }
        }

        // Things come on and go off in order (one lane, first in first out): those riding now further back than the hindmost of the last
        // frame came on; the rest of the difference went off. The scene compares these with what went in and what came out.
        void CountRides(LiftLook look)
        {
            look.Rides.Sort();
            int entered = 0;
            float hindmost = look.LastRides.Count > 0 ? look.LastRides[0] : float.MaxValue;
            foreach (float r in look.Rides) if (r < hindmost - 1e-4f) entered++;
            int left = look.LastRides.Count + entered - look.Rides.Count;
            RideEntered += entered;
            RideLeft += Mathf.Max(0, left);
            look.LastRides.Clear();
            look.LastRides.AddRange(look.Rides);
        }
    }
}
