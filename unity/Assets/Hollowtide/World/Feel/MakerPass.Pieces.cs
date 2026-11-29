using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The pieces on their way through a maker: where each is drawn, the belt hand-over, what comes in, what is made, what leaves, and the pool they are drawn from.
    // Split out of MakerPass.cs (FTT-413, docs/design/file-split-scheme.md): no behaviour change.
    public sealed partial class MakerPass
    {
        const float LeaveSeconds = 0.12f;   // a waiting arrow stays this long after its belt item appears: the belt item is drawn a frame after the event
        const float EntrySpeed = 1.5f;   // metres a second a piece slides from the belt's end to its place on the bed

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
            // FTT-499 (core 29 Nov): the rules list a thing's hold only for its handover seconds; on a full belt its time runs out while it waits for room and it then goes out
            // with no hold listed (share -1). A gather machine's piece then keeps its own clock (game time since it was made, Work), so it is at the tile when its ItemOut comes.
            else if ((m.How == "rod" || m.How == "gather") && m.HandSeconds > 0f) share = Mathf.Clamp01(p.Work / m.HandSeconds);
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

        static void Set(Transform t, Vector3 at, Quaternion turn, float size)
        {
            if (size > 0.02f) StepNote(at, "machine " + t.name, t);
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
        public static float PlantStay; public static int BothFrames;   // checks: PlantStay keeps the next choreographed arrow a moment past its belt item (red), BothFrames counts the frames a piece was drawn with its belt item already on the belt
        static int handLogged;   // diagnostic: the first twelve hand-overs of a run say where the piece was when the belt item appeared
        static bool outSeen = true;   // FTT-405: every sim since the handover sends ItemOut: a made thing always waits for its own (no ride out on Produced)

        void Out(int building, string item, Vector3 at)
        {
            if (!makers.TryGetValue(building, out var m) || !m.InView) return;
            if (m.HandWrapped > 0) m.HandWrapped--;   // one thing through its wait has left
            if (!m.HasKeep) { m.HandKeep = new Vector2(at.x, at.z); m.HasKeep = true; }   // FTT-405: a maker that came into view with its thing already through the hold never saw the tile; the belt item's tile is it from now on (a gatherer's tile never moves)
            Piece go = null, any = null;
            foreach (var p in m.Pieces)
            {
                if (!p.Made || !p.Held || p.LeaveAt > 0f) continue;
                if (any == null) any = p;
                if (p.Item == item) { go = p; break; }
            }
            go ??= any;
            if (go == null) return;
            if (handLogged++ < 12) Debug.Log($"handover out: {m.Kind} share {m.HandShare:0.00}, seconds {m.HandSeconds:0.00}, tile ({m.HandTile.x:0.0}, {m.HandTile.y:0.0}), piece at {(go.A != null ? go.A.position.ToString("0.0") : "none")}, item at ({at.x:0.0}, {at.z:0.0}), oldest held {(OldestHeld(m) == go)}, keep {m.HasKeep}, wrapped {m.HandWrapped}, pieces {m.Pieces.Count}, last share {m.HandLast:0.00}, frame {Time.frameCount}");
            if (m.How == "rod" || m.How == "gather") { RodOut(m, go, at); return; }
            // FTT-405 (his play: at the sawmill exit 2 planks showed, then 1): the arrow went a moment AFTER its belt item appeared, so for those frames the belt item and its arrow were both drawn. It goes at once now, like every maker's piece (the belt item is drawn in the same frame as the event).
            if (m.Fl != null) { if (PlantStay > 0f) { go.LeaveAt = Time.time + PlantStay; PlantStay = 0f; } else { if (go == watched) watched = null; Drop(go); m.Pieces.Remove(go); } return; }
            // The belt item is on its tile now, where the drawn thing has just arrived: the drawn thing goes at once, nothing is hidden.
            if (go == watched) watched = null;
            Drop(go); m.Pieces.Remove(go);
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
