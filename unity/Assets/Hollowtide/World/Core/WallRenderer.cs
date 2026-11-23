using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Walls from the snapshot: each wall is a line from one point to another, drawn as one piece model
    // repeated along it (a table from the game layer maps a wall kind name to its piece and the piece
    // length). Rebuilt only when the wall list changes.
    public sealed class WallRenderer : MonoBehaviour
    {
        // How thick a wall is drawn, metres: the same as the sim blocks (DESIGN.md, 2026-11-04).
        public const float Thickness = 0.5f;
        // Exact: the piece is made to the wall's measures (the oak palisade and gate), so it is put on the
        // line as it is, not turned, squeezed or moved.
        public sealed class Look { public Func<Transform, GameObject> Piece; public float PieceLength = 1f; public bool Exact; public string File; }
        // 18 Nov (feel d7aaf6fe): a gate's two leaves, by its bar, swung with the bar's lift: door_a +90 about y, door_b -90.
        // feel ca479056: the hurt leaves (_door_a_hurt, _door_b_hurt) swing the same way: every leaf, its rest and its turn (+90 or -90).
        public readonly Dictionary<Transform, List<(Transform door, Quaternion rest, float turn)>> GateDoors = new Dictionary<Transform, List<(Transform, Quaternion, float)>>();
        // The oak gates' bars, each with the middle of its gate, for the game layer to lift.
        public readonly List<(Transform bar, Vector3 at, Quaternion rest)> GateBars = new List<(Transform, Vector3, Quaternion)>();
        public int ShortGatesDrawn;   // gates shorter than their model, drawn at full size (counted per rebuild, for checks)
        readonly HashSet<int> shortGatesSaid = new HashSet<int>();
        public readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>();
        public IReadOnlyList<string> KindNames;

        // 20 Nov (his words, on the ram pictures: "this wall looks very small compared to enemies ... increase it ... by 30% at least, same
        // for other walls; the iron one must follow"): every wall piece is drawn "wallTall" times its model's height (the look table,
        // one number for all, so their order stays), stretched up once when the piece is made. The rules use no wall height (climbing
        // goes by stages, blocksClimbers is a flag). Each kind's model height and drawn top are measured on its first piece: the climbers
        // stand on the drawn top (TopOf), the wallheights scene checks both.
        static readonly Dictionary<string, (float model, float drawn)> tops = new Dictionary<string, (float, float)>();
        static float Height(Transform spot)
        {
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            foreach (var mf in spot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) { float y = m.MultiplyPoint3x4(v).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
            }
            return hi > lo ? hi - lo : 0f;
        }
        static void Tall(string kind, Transform spot)
        {
            float model = kind != null && !tops.ContainsKey(kind) ? Height(spot) : 0f;
            var sc = spot.localScale; sc.y *= LookTable.Number("wallTall", 1f); spot.localScale = sc;
            if (model > 0f) tops[kind] = (model, Height(spot));
        }
        /// <summary>How tall a wall kind is drawn (its first piece), and its model's own height; 0 before one was laid.</summary>
        public static (float model, float drawn) TopOf(string kind) => kind != null && tops.TryGetValue(kind, out var t) ? t : (0f, 0f);

        // 20 Nov (the ram's head 10.5 cm inside a stone wall; shift-audit: every body the rules stop at a stone wall was): an exact look
        // (the oak pieces, made to the wall's measures along its line) kept its own depth, so the oak stone wall stood 0.365 m out from
        // its line where the rules stop everything at Thickness / 2 (0.25 m). Its depth is now squeezed to Thickness like every other
        // look and its middle put on the line across; its length stays exact. One thickness for the rules and the drawing.
        // 20 Nov (side build of acffeef9: the cap sat on 0.25 m, the stones 9.7 cm deeper): what lines up on Thickness / 2 is the wall's
        // surface where bodies meet it, its points from BodyLow to BodyHigh over the piece's foot; a cap or a ledge may overhang.
        public const float BodyLow = 0.5f, BodyHigh = 1.8f;
        // The one fitting of a wall piece to its line, every look (20 Nov, the push reviewer: one mechanism per job): its depth to
        // Thickness, its middle on the line across, and along too when centreAlong (an art piece off its own centre).
        static void FitAcross(Transform spot, Vector3 mid, Vector3 dir, bool centreAlong = false)
        {
            var right = Vector3.Cross(Vector3.up, dir);
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            void Measure()
            {
                lo = float.PositiveInfinity; hi = float.NegativeInfinity;
                var pts = new List<Vector3>(); float foot = float.PositiveInfinity;
                foreach (var mf in spot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var m = mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices) { var w = m.MultiplyPoint3x4(v); pts.Add(w); foot = Mathf.Min(foot, w.y); }
                }
                foreach (var w in pts)
                {
                    if (w.y < foot + BodyLow || w.y > foot + BodyHigh) continue;
                    float a = Vector3.Dot(w - mid, right); lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a);
                }
                if (!(hi > lo)) foreach (var w in pts) { float a = Vector3.Dot(w - mid, right); lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a); }   // a piece lower than the band: its whole face
            }
            Measure();
            if (!(hi - lo > 0.01f)) return;
            var sc = spot.localScale;
            if (Mathf.Abs(Vector3.Dot(spot.right, right)) > 0.7f) sc.x *= Thickness / (hi - lo); else sc.z *= Thickness / (hi - lo);
            spot.localScale = sc;
            Measure();
            spot.position -= right * ((lo + hi) * 0.5f);
            if (centreAlong) { var bb = WorldKit.Bounds(spot); float off = Vector3.Dot(mid - bb.center, dir); spot.position += dir * off; }
        }
        int version = -1;
        Transform root;
        // The walls and posts drawn in batches (14 Nov, batching step 1): one call per piece mesh and material instead of one per piece.
        readonly RendererBatcher batcher = new RendererBatcher();
        public int BatchedRenderers => batcher.Taken;
        public int BatchGroups => batcher.GroupsDrawn;

        // Draws the batched walls, after the gates were lifted this frame.
        public void DrawBatched() => batcher.Draw();

        public void Show(RenderSnapshot s)
        {
            if (s.WallVersion != version) Rebuild(s);
            ShowSites(s);
            ShowStates(s);
            for (int i = ruins.Count - 1; i >= 0; i--) if (Time.time > ruins[i].until) { if (ruins[i].t != null) Destroy(ruins[i].t.gameObject); ruins.RemoveAt(i); }
        }

        // 18 Nov (feel d7aaf6fe): each wall piece holds its states as parts, <file>_fresh, _hurt, _broken, _charred and _ruin; exactly one
        // shows. Fresh above 0.66 of its hp, hurt from 0.33, broken below; charred while it burns (feel's fire on top) and after (the scar).
        public const int Fresh = 0, Hurt = 1, Broken = 2, Charred = 3, Ruin = 4;
        static readonly string[] StateEnds = { "_fresh", "_hurt", "_broken", "_charred", "_ruin" };
        readonly Dictionary<int, int> stateShown = new Dictionary<int, int>();   // by holder (its instance id)
        readonly Dictionary<Transform, int> worstOf = new Dictionary<Transform, int>();
        readonly HashSet<int> burntOnce = new HashSet<int>(), burningNow = new HashSet<int>();
        public int WallsHurtShown, WallsCharredShown;   // last frame, for the pictures

        void ShowStates(RenderSnapshot s)
        {
            burningNow.Clear();
            for (int i = 0; i < s.BurnCount; i++) if (s.BurnThing[i] == 0) burningNow.Add(s.BurnId[i]);
            WallsHurtShown = WallsCharredShown = 0;
            // A holder shared by several pieces (a joined gate) shows the worst of them.
            worstOf.Clear();
            for (int i = 0; i < s.WallCount; i++)
            {
                int id = s.WallId[i];
                if (!holders.TryGetValue(id, out var holder)) continue;
                if (burningNow.Contains(id)) burntOnce.Add(id);
                float hp = s.WallHp01[i];
                int st = burntOnce.Contains(id) ? Charred : hp > 0.66f ? Fresh : hp >= 0.33f ? Hurt : Broken;
                if (st == Hurt || st == Broken) WallsHurtShown++; else if (st == Charred) WallsCharredShown++;
                if (!worstOf.TryGetValue(holder, out var w) || st > w) worstOf[holder] = st;
            }
            foreach (var kv in worstOf)
            {
                int key = kv.Key.GetInstanceID();
                if (stateShown.TryGetValue(key, out var was) && was == kv.Value) continue;
                stateShown[key] = kv.Value;
                SetState(kv.Key, kv.Value);
            }
        }

        // Shows one state part under root (falling back to fresh when the piece has no such part, so stone, which has no charred
        // part, stays whole). Pieces without state parts are left alone.
        public static void SetState(Transform root, int state)
        {
            foreach (Transform piece in root) ShowOne(piece, state);
            if (root.name == "piece") ShowOne(root, state);
        }
        static readonly List<Transform> partsFound = new List<Transform>();
        static void ShowOne(Transform piece, int state)
        {
            partsFound.Clear();
            piece.GetComponentsInChildren(true, partsFound);
            bool has = false;
            foreach (var t in partsFound) if (t.name.EndsWith(StateEnds[state])) { has = true; break; }
            int want = has ? state : Fresh;
            foreach (var t in partsFound)
                for (int k = 0; k < StateEnds.Length; k++)
                    if (t.name.EndsWith(StateEnds[k])) { bool on = k == want; if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
            // feel ca479056, a gate's hurt look: <file>_frame_hurt and the hurt leaves take the place of the whole ones below 0.66 (the bar
            // stays). Each _hurt part swaps with the part of its name without _hurt.
            bool hurtGate = state == Hurt || state == Broken;
            foreach (var t in partsFound)
            {
                if (!(t.name.EndsWith("_frame_hurt") || t.name.EndsWith("_door_a_hurt") || t.name.EndsWith("_door_b_hurt"))) continue;   // gates only: a wall's <file>_hurt is a state part
                string whole = t.name.Substring(0, t.name.Length - 5);
                Transform w = null; foreach (var u in partsFound) if (u.name == whole) { w = u; break; }
                if (w == null) continue;
                if (t.gameObject.activeSelf != hurtGate) t.gameObject.SetActive(hurtGate);
                if (w.gameObject.activeSelf == hurtGate) w.gameObject.SetActive(!hurtGate);
            }
        }

        // A wall the sim destroyed (WallDestroyed): its ruin where it stood, for RuinSeconds, outside the batches.
        public const float RuinSeconds = 8f;
        readonly Dictionary<int, (string kind, Vector3 a, Vector3 b)> lastLines = new Dictionary<int, (string, Vector3, Vector3)>();
        readonly List<(Transform t, float until)> ruins = new List<(Transform, float)>();
        public int RuinsShown => ruins.Count + RuinsDrawn;
        public void Destroyed(int id)
        {
            if (!lastLines.TryGetValue(id, out var line)) return;
            if (simRuins) return;   // the sim keeps the ruin (rules 40): drawn from the snapshot instead
            var ruinRoot = LayRuin(line.kind, line.a, line.b, transform);
            if (ruinRoot != null) ruins.Add((ruinRoot, Time.time + RuinSeconds));
        }

        // A wall line laid showing only its _ruin parts. Null when the kind has no look or no ruin part.
        Transform LayRuin(string kind, Vector3 a, Vector3 b, Transform parent)
        {
            var ruinRoot = Lay(kind, a, b, parent);
            if (ruinRoot == null) return null;
            ruinRoot.name = "ruin";
            bool any = false;
            foreach (var t in ruinRoot.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("_ruin")) { any = true; break; }
            if (!any) { Destroy(ruinRoot.gameObject); return null; }
            foreach (var t in ruinRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == ruinRoot || t.name == "piece") continue;
                bool isRuin = t.name.EndsWith("_ruin");
                bool underRuin = false; for (var p = t.parent; p != null && p != ruinRoot; p = p.parent) if (p.name.EndsWith("_ruin")) underRuin = true;
                if (!isRuin && !underRuin && t.GetComponent<Renderer>() != null) t.gameObject.SetActive(false);
                else if (isRuin) t.gameObject.SetActive(true);
            }
            return ruinRoot;
        }
        // sim 7783134f (rules 40): a fallen piece stays as a ruin until rebuilt or cleared; RuinsDrawn counts them for the pictures.
        bool simRuins;
        public int RuinsDrawn { get; private set; }

        // One holder per wall on the ground, so a wall rises and comes down by its holder's height alone.
        readonly Dictionary<int, Transform> holders = new Dictionary<int, Transform>();
        HashSet<int> scaled = new HashSet<int>(), scaledBefore = new HashSet<int>();

        void ShowSites(RenderSnapshot s)
        {
            (scaled, scaledBefore) = (scaledBefore, scaled);
            scaled.Clear();
            hammersUsed = 0;
            for (int i = 0; i < s.SiteCount; i++)
            {
                if (!holders.TryGetValue(s.SiteId[i], out var holder)) continue;
                // Rules 101: a piece mended at night stays standing; a hammer taps on its top while the health comes back.
                if (s.SiteMend[i]) { holder.localScale = Vector3.one; Hammer(hammersUsed++, holder, s.SiteId[i]); MendsDrawn++; continue; }
                float high = s.SiteDown[i] ? 1f - s.SiteProgress[i] : s.SiteProgress[i];
                holder.localScale = new Vector3(1f, Mathf.Max(0.05f, high), 1f);
                scaled.Add(s.SiteId[i]);
            }
            foreach (int id in scaledBefore)
                if (!scaled.Contains(id) && holders.TryGetValue(id, out var holder)) holder.localScale = Vector3.one;
            for (int i = hammersUsed; i < hammers.Count; i++) if (hammers[i] != null) hammers[i].gameObject.SetActive(false);
        }

        /// <summary>Wall pieces drawn as mended this frame, summed since the scene began (the nightmend proof reads it).</summary>
        public int MendsDrawn { get; private set; }
        readonly List<Transform> hammers = new List<Transform>();
        int hammersUsed;

        // One hammer per piece on a mend site, kept and reused; it sits on the piece's top, tilted down onto it.
        void Hammer(int n, Transform holder, int id)
        {
            if (n == hammers.Count) hammers.Add(null);
            if (hammers[n] == null) hammers[n] = WorldKit.MendHammer(transform);
            var h = hammers[n];
            h.gameObject.SetActive(true);
            var bb = WorldKit.Bounds(holder);
            h.position = new Vector3(bb.center.x, bb.max.y + 0.3f, bb.center.z - 0.3f);
            WorldKit.MendTap(h, id, 25f);
        }

        void Rebuild(RenderSnapshot s)
        {
            version = s.WallVersion;
            holders.Clear();
            stateShown.Clear();
            GateBars.Clear(); ShortGatesDrawn = 0;
            GateDoors.Clear();
            batcher.Clear();
            if (root != null) Destroy(root.gameObject);
            if (lastLines.Count > 8192) lastLines.Clear();
            root = new GameObject("walls").transform;
            root.SetParent(transform, false);
            // 18 Nov (Yassine's 22:13 shot): a gate the sim keeps as several 1 m pieces in a row is drawn as ONE gate across all of them.
            // Gate pieces of one kind that meet end to end in a straight line are joined; each piece's id points at the one holder.
            var groupOf = new int[s.WallCount];
            for (int i = 0; i < s.WallCount; i++) groupOf[i] = i;
            int Find(int i) { while (groupOf[i] != i) i = groupOf[i] = groupOf[groupOf[i]]; return i; }
            string KindAt(int i) => KindNames != null && s.WallKind[i] >= 0 && s.WallKind[i] < KindNames.Count ? KindNames[s.WallKind[i]] : null;
            for (int i = 0; i < s.WallCount; i++)
            {
                if (!IsGate(KindAt(i))) continue;
                var di = new Vector2(s.WallToX[i] - s.WallFromX[i], s.WallToY[i] - s.WallFromY[i]).normalized;
                for (int j = i + 1; j < s.WallCount; j++)
                {
                    if (s.WallKind[j] != s.WallKind[i]) continue;
                    var dj = new Vector2(s.WallToX[j] - s.WallFromX[j], s.WallToY[j] - s.WallFromY[j]).normalized;
                    if (Mathf.Abs(Vector2.Dot(di, dj)) < 0.99f) continue;
                    bool touch = false;
                    foreach (var (px, py) in new[] { (s.WallFromX[i], s.WallFromY[i]), (s.WallToX[i], s.WallToY[i]) })
                        foreach (var (qx, qy) in new[] { (s.WallFromX[j], s.WallFromY[j]), (s.WallToX[j], s.WallToY[j]) })
                            if (Mathf.Abs(px - qx) < 0.05f && Mathf.Abs(py - qy) < 0.05f) touch = true;
                    if (touch) groupOf[Find(j)] = Find(i);
                }
            }
            var groupLine = new Dictionary<int, (Vector2 a, Vector2 b, Vector2 dir)>();
            for (int i = 0; i < s.WallCount; i++)
            {
                if (!IsGate(KindAt(i))) continue;
                int g = Find(i);
                var pa = new Vector2(s.WallFromX[i], s.WallFromY[i]); var pb = new Vector2(s.WallToX[i], s.WallToY[i]);
                if (!groupLine.TryGetValue(g, out var gl)) { gl = (pa, pb, (pb - pa).normalized); }
                // Stretch the group's line to cover this piece along its own direction.
                foreach (var p in new[] { pa, pb })
                {
                    float t = Vector2.Dot(p - gl.a, gl.dir), tb = Vector2.Dot(gl.b - gl.a, gl.dir);
                    if (t < 0f) gl.a = p; else if (t > tb) gl.b = p;
                }
                groupLine[g] = gl;
            }
            var groupHolder = new Dictionary<int, Transform>();
            for (int i = 0; i < s.WallCount; i++)
            {
                string kind = KindAt(i);
                var a = WorldKit.ToWorld(s.WallFromX[i], s.WallFromY[i]);
                var b = WorldKit.ToWorld(s.WallToX[i], s.WallToY[i]);
                Transform holder;
                if (IsGate(kind))
                {
                    int g = Find(i);
                    var gl = groupLine[g];
                    if (!groupHolder.TryGetValue(g, out holder))
                    {
                        var ga = WorldKit.ToWorld(gl.a.x, gl.a.y); var gb = WorldKit.ToWorld(gl.b.x, gl.b.y);
                        // 18 Nov (his iron gate: one gate piece left of a 3 tile gate, drawn squashed into 1 m as a thin dark door):
                        // a gate shorter than its model is drawn at its real size, centred on its pieces, so a gate the sim left short
                        // shows plainly as wrong instead of as a narrow door. Said once in the log.
                        if (Looks.TryGetValue(kind, out var gLook) && gLook.PieceLength > 0f && Vector3.Distance(ga, gb) < gLook.PieceLength - 0.5f)
                        {
                            var gm = (ga + gb) * 0.5f; var gd = (gb - ga).sqrMagnitude > 1e-6f ? (gb - ga).normalized : Vector3.right;
                            if (shortGatesSaid.Add(s.WallId[i])) Debug.LogWarning($"WallRenderer: gate {s.WallId[i]} ({kind}) is {Vector3.Distance(ga, gb):F1} m, shorter than a gate ({gLook.PieceLength:F1} m): drawn at full size");
                            ga = gm - gd * gLook.PieceLength * 0.5f; gb = gm + gd * gLook.PieceLength * 0.5f;
                            ShortGatesDrawn++;
                        }
                        holder = Lay(kind, ga, gb, root, GateBars);
                        groupHolder[g] = holder;
                    }
                }
                else holder = Lay(kind, a, b, root, GateBars);
                if (holder == null) continue;
                holders[s.WallId[i]] = holder;
                lastLines[s.WallId[i]] = (kind, a, b);
                var flatAb = new Vector3(b.x - a.x, 0f, b.z - a.z);   // the posts stand upright too
                var dir = flatAb.sqrMagnitude > 0.000001f ? flatAb.normalized : Vector3.right;
                AddEnd(s.WallFromX[i], s.WallFromY[i], dir, kind);
                AddEnd(s.WallToX[i], s.WallToY[i], -dir, kind);
            }
            // Posts: one at every end of a wall line (where the sim stops a wall at a building's edge
            // it stands flush against it), one at every corner where two lines meet at an angle.
            // Gates get none of their own; the wall next to them carries the post.
            foreach (var kv in ends)
            {
                var (count, kind, d0, d1) = kv.Value;
                bool corner = count >= 2 && Mathf.Abs(Vector3.Dot(d0, d1)) < 0.7f;
                bool end = count == 1;
                if (!corner && !end && count < 3) continue;   // T joins and crosses carry a post too (feel's posts)
                if (IsGate(kind)) continue;
                var at = new Vector3(kv.Key.x / 10f, 0, kv.Key.y / 10f);
                at.y = LowestNear(at.x, at.z);   // on the lowest ground beside it: at a cliff, its foot (14 Nov), not the top
                // feel d7aaf6fe: the kind's own post model (<file>_post), origin on the ground.
                if (kind != null && Looks.TryGetValue(kind, out var pl) && pl.File != null && Oak.Has(pl.File + "_post"))
                {
                    var post = new GameObject("post").transform; post.SetParent(root, false);
                    post.SetPositionAndRotation(at, Quaternion.LookRotation(d0));
                    Oak.Make(post, pl.File + "_post");
                    WorldKit.SnowPatches(post.gameObject);
                    continue;
                }
                if (!corner && !end) continue;
                string postOf = LookTable.S(LookTable.Wall(kind), "post");   // what its corner posts are made of: stone, plank, else wood
                bool stone = postOf == "stone";
                var mat = stone ? (stoneMat ??= WorldKit.Toon(new Color(0.62f, 0.6f, 0.57f)))
                    : postOf == "plank" ? (plankMat ??= WorldKit.Toon(WorkBenches.Planed)) : (woodMat ??= WorldKit.Toon(new Color(0.45f, 0.3f, 0.18f)));
                var size = stone ? new Vector3(0.6f, 2.1f, 0.6f) : new Vector3(0.5f, 1.5f, 0.5f);
                WorldKit.Box(root, at + Vector3.up * size.y / 2f, Quaternion.LookRotation(d0), size, mat);
                if (stone) WorldKit.Box(root, at + Vector3.up * (size.y + 0.08f), Quaternion.LookRotation(d0), new Vector3(0.95f, 0.16f, 0.95f), mat);
            }
            ends.Clear();
            simRuins = true; RuinsDrawn = 0;
            for (int i = 0; i < s.RuinCount; i++)
            {
                string rk = KindNames != null && s.RuinKind[i] >= 0 && s.RuinKind[i] < KindNames.Count ? KindNames[s.RuinKind[i]] : null;
                if (LayRuin(rk, WorldKit.ToWorld(s.RuinFromX[i], s.RuinFromY[i]), WorldKit.ToWorld(s.RuinToX[i], s.RuinToY[i]), root) != null) RuinsDrawn++;
            }
            batcher.Take(root);
        }

        // Any gate kind: "gate" on its walls row (the oak gate and each wall's own).
        public static bool IsGate(string kind) => LookTable.Is(LookTable.Wall(kind), "gate");

        // One wall line of a kind from a to b, under parent, with the same pieces the world draws:
        // the placement ghost and the upgrade preview use it too. Gate bars found go in bars when given.
        // Null when the kind has no look.
        public Transform Lay(string kind, Vector3 a, Vector3 b, Transform parent, List<(Transform bar, Vector3 at, Quaternion rest)> bars = null)
        {
            if (kind == null || !Looks.TryGetValue(kind, out var look)) return null;
            // Every piece stands upright on the ground under it (13 Nov, Yassine's stone wall closing the valley up the cliff: "it looks
            // weird going from the floor up to upstairs"). The line was laid along the 3D line between its ends, so a wall from the
            // low ground to the cliff top tilted each piece up the face. Now the line runs flat, each piece stands at the lowest ground
            // under its own span, and a piece whose span climbs the cliff is drawn taller, a pier from the low ground up to the top.
            var flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float len = flat.magnitude;
            var dir = len > 0.001f ? flat / len : Vector3.right;
            // 18 Nov (Yassine: "the south wall is weird", a 6 m gate drawn as two gates side by side, two bars and four leaves): a gate
            // is ONE model however long its line, centred on it and stretched along it to fit.
            bool oneGate = IsGate(kind);
            int n = oneGate ? 1 : Mathf.Max(1, Mathf.RoundToInt(len / look.PieceLength));
            // 14 Nov (Yassine, his valley wall ending at the cliff: a tall leaning piece up the face, "still there is a bug with the
            // walls"): a wall stops at the cliff foot. The ground is read a little to each side of the line too, since a leg laid on the
            // cell border at the foot of a cliff has the plateau on its line; a piece stands on the lowest ground beside its span, never
            // stretched up the face, and a piece whose ground is all higher than the line's lowest (on the face or the top) is not drawn.
            // 14 Nov evening (Yassine: "When I build a wall on that slope ... it builds on level 0 (down) and level 1 being up"): that rule is
            // for a cliff, a jump in the ground. On a ramp the ground climbs smoothly, so a piece there stands on the ground under its own span
            // and the wall steps up the slope piece by piece.
            float lineLow = GroundSpan(a, b, dir).low;
            var holder = new GameObject("wall").transform;
            holder.SetParent(parent, false);
            for (int k = 0; k < n; k++)
            {
                var (low, _, cliff, lineOnly) = GroundSpanFull(a + dir * (len * k / n), a + dir * (len * (k + 1) / n), dir);
                if (cliff) { if (low > lineLow + SkipAbove) continue; }   // at a cliff: on the foot, nothing on the face or the top
                else low = lineOnly;                                       // flat or a ramp: on the ground under its own span
                var spot = new GameObject("piece").transform;
                spot.SetParent(holder, false);
                var mid = a + dir * (len * (k + 0.5f) / n);
                mid.y = low;
                spot.position = mid;
                spot.rotation = Quaternion.LookRotation(dir);
                look.Piece(spot);
                Tall(kind, spot);
                if (oneGate && Mathf.Abs(len - look.PieceLength) > 0.05f) spot.localScale = new Vector3(1f, spot.localScale.y, len / look.PieceLength);
                WorldKit.SnowPatches(spot.gameObject);   // winter: snow patches on the wall tops, not a coat (13 Nov)
                SetState(spot, Fresh);
                var bar = Oak.Find(spot, "gate_bar") ?? FindEnd(spot, "_bar");
                if (bar != null) bars?.Add((bar, mid, bar.localRotation));
                if (bar != null && bars != null)
                {
                    var leaves = new List<(Transform, Quaternion, float)>();
                    foreach (var (end, turn) in new[] { ("_door_a", 90f), ("_door_b", -90f), ("_door_a_hurt", 90f), ("_door_b_hurt", -90f) })
                    { var d = FindEnd(spot, end); if (d != null) leaves.Add((d, d.localRotation, turn)); }
                    if (leaves.Count > 0) GateDoors[bar] = leaves;
                }
                if (!look.Exact)
                {
                    // The art's pieces lie along different axes and some sit off their own centre (the KayKit fence is long along z and
                    // 1 m to the side): turned to lie along the line if it lies across; FitAcross then fits its depth and puts it on the line.
                    var bb = WorldKit.Bounds(spot);
                    var right = Vector3.Cross(Vector3.up, dir);
                    float along = Mathf.Abs(Vector3.Dot(bb.size, new Vector3(Mathf.Abs(dir.x), 0, Mathf.Abs(dir.z))));
                    float across = Mathf.Abs(Vector3.Dot(bb.size, new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z))));
                    if (across > along * 1.2f) spot.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 90, 0);
                }
                FitAcross(spot, mid, dir, !look.Exact);   // every look: one fitting of the depth to Thickness (an exact one keeps its place along)
            }
            // 19 Nov (design: the iron doors read as a wall in the dark): a small lit lantern over each face of a gate, so a gate shows
            // as a gate at night. Not on the placing ghost (no bars list there).
            if (oneGate && bars != null) GateLanterns(holder, a, b);
            return holder;
        }

        static Material lanternMat, lanternFrameMat;
        static void Kill(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }
        public int LanternsMade;
        void GateLanterns(Transform holder, Vector3 a, Vector3 b)
        {
            var bb = WorldKit.Bounds(holder);
            if (bb.size == Vector3.zero) return;
            lanternMat ??= WorldKit.Toon(new Color(1f, 0.78f, 0.4f), null, 1f, new Color(1.6f, 1.05f, 0.45f));
            lanternFrameMat ??= WorldKit.Toon(new Color(0.12f, 0.1f, 0.09f), null, 1f);
            var dir = (b - a); dir.y = 0f; dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, dir);
            var mid = (a + b) * 0.5f;
            float y = bb.min.y + bb.size.y * 0.72f;
            foreach (float side in new[] { -1f, 1f })
            {
                var at = new Vector3(mid.x, y, mid.z) + right * side * (Thickness * 0.5f + 0.12f);
                var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
                frame.name = "gate_lantern"; Kill(frame.GetComponent<Collider>());
                frame.transform.SetParent(holder, true); frame.transform.position = at; frame.transform.rotation = Quaternion.LookRotation(dir);
                frame.transform.localScale = new Vector3(0.22f, 0.3f, 0.22f);
                frame.GetComponent<Renderer>().sharedMaterial = lanternFrameMat;
                var glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                glow.name = "gate_lantern_glow"; Kill(glow.GetComponent<Collider>());
                glow.transform.SetParent(frame.transform, false); glow.transform.localScale = new Vector3(1.12f, 0.7f, 1.12f);
                glow.GetComponent<Renderer>().sharedMaterial = lanternMat;
                LanternsMade++;
            }
        }

        // The UI's wall ghost while dragging (14 Nov evening, shift-ui pooling its ghost): the same holder Lay made, fitted to new ends
        // instead of thrown away and made again every spot. An exact look (the oak pieces, the game's walls today) moves the pieces it has,
        // makes the extra ones and drops the rest; any other look is laid again inside the same holder. False for a kind with no look.
        public bool Refit(Transform holder, string kind, Vector3 a, Vector3 b)
        {
            if (holder == null || kind == null || !Looks.TryGetValue(kind, out var look)) return false;
            var have = new List<Transform>();
            foreach (Transform c in holder) if (c.name == "piece") have.Add(c);
            if (!look.Exact)
            {
                foreach (Transform c in holder) Destroy(c.gameObject);
                var fresh = Lay(kind, a, b, holder.parent);
                if (fresh == null) return false;
                while (fresh.childCount > 0) fresh.GetChild(0).SetParent(holder, false);
                Destroy(fresh.gameObject);
                return true;
            }
            var flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float len = flat.magnitude;
            var dir = len > 0.001f ? flat / len : Vector3.right;
            bool oneGate = IsGate(kind);
            int n = oneGate ? 1 : Mathf.Max(1, Mathf.RoundToInt(len / look.PieceLength));
            float lineLow = GroundSpan(a, b, dir).low;
            int used = 0;
            for (int k = 0; k < n; k++)
            {
                var (low, _, cliff, lineOnly) = GroundSpanFull(a + dir * (len * k / n), a + dir * (len * (k + 1) / n), dir);
                if (cliff) { if (low > lineLow + SkipAbove) continue; } else low = lineOnly;
                Transform spot;
                if (used < have.Count) spot = have[used];
                else { spot = new GameObject("piece").transform; spot.SetParent(holder, false); look.Piece(spot); Tall(kind, spot); WorldKit.SnowPatches(spot.gameObject); SetState(spot, Fresh); have.Add(spot); }
                used++;
                var mid = a + dir * (len * (k + 0.5f) / n);
                mid.y = low;
                spot.SetPositionAndRotation(mid, Quaternion.LookRotation(dir));
                if (oneGate) spot.localScale = new Vector3(1f, spot.localScale.y, Mathf.Abs(len - look.PieceLength) > 0.05f ? len / look.PieceLength : 1f);
                FitAcross(spot, mid, dir);
            }
            for (int i = have.Count - 1; i >= used; i--) Destroy(have[i].gameObject);
            return true;
        }

        // A piece whose lowest ground is this much above its line's lowest stands on the cliff face or top: not drawn.
        const float SkipAbove = 0.3f;
        // How far to each side of the line the ground is read (a line on a cell border has a cell on each side).
        const float Side = 0.3f;
        // A jump in the ground bigger than this between two samples a quarter metre apart is a cliff; a ramp climbs far less (6 m over 9 m:
        // about 0.17 m a sample).
        const float CliffJump = 0.6f;
        static (float low, float high) GroundSpan(Vector3 from, Vector3 to, Vector3 dir) { var g = GroundSpanFull(from, to, dir); return (g.low, g.high); }
        // The lowest and highest ground along a piece's span (world x, z), sampled every 0.25 m on the line and Side to each side; whether a
        // cliff runs through it (a jump between neighbouring samples); and the lowest ground on the line itself.
        static (float low, float high, bool cliff, float lineLow) GroundSpanFull(Vector3 from, Vector3 to, Vector3 dir)
        {
            float low = float.MaxValue, high = float.MinValue, line = float.MaxValue;
            bool cliff = false;
            var across = Vector3.Cross(Vector3.up, dir) * Side;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(new Vector3(from.x, 0, from.z), new Vector3(to.x, 0, to.z)) / 0.25f));
            float prevMid = float.NaN;
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)steps);
                float mid = Ground.At(p.x, p.z);
                line = Mathf.Min(line, mid);
                if (!float.IsNaN(prevMid) && Mathf.Abs(mid - prevMid) > CliffJump) cliff = true;
                prevMid = mid;
                for (int side = -1; side <= 1; side++)
                {
                    float h = side == 0 ? mid : Ground.At(p.x + across.x * side, p.z + across.z * side);
                    if (Mathf.Abs(h - mid) > CliffJump) cliff = true;
                    low = Mathf.Min(low, h); high = Mathf.Max(high, h);
                }
            }
            return (low, high, cliff, line);
        }

        // A post's ground: at a cliff (a jump within Side of it) the lowest, its foot; otherwise the ground right under it (on a ramp, its slope).
        static float LowestNear(float x, float z)
        {
            float here = Ground.At(x, z), low = here;
            for (int i = 0; i < 4; i++) low = Mathf.Min(low, Ground.At(x + (i < 2 ? (i == 0 ? Side : -Side) : 0f), z + (i >= 2 ? (i == 2 ? Side : -Side) : 0f)));
            return here - low > CliffJump ? low : here;
        }

        readonly Dictionary<Vector2Int, (int count, string kind, Vector3 d0, Vector3 d1)> ends = new Dictionary<Vector2Int, (int, string, Vector3, Vector3)>();
        Material stoneMat, woodMat, plankMat;

        static Transform FindEnd(Transform root, string end)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith(end)) return t;
            return null;
        }

        // Counts the wall lines meeting at a point and keeps their directions (to tell a corner from
        // a straight join). A gate never decides the post's look over a wall.
        void AddEnd(float x, float y, Vector3 dir, string kind)
        {
            var key = new Vector2Int(Mathf.RoundToInt(x * 10f), Mathf.RoundToInt(y * 10f));
            if (ends.TryGetValue(key, out var e))
                ends[key] = (e.count + 1, IsGate(e.kind) ? kind : e.kind, e.d0, dir);
            else
                ends[key] = (1, kind, dir, dir);
        }
    }
}
