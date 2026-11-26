using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hollowtide.Bridge;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov, shift-audit (docs/code-audit.md, E1): ONE presenter for every posed monster. Before, each posed kind had its own file
    // (WorldGame.Clogger, Catapult, Drakeling, Ram, Giant) with its own copy of: find my kind this run, one body per live monster,
    // place it, hide it under fog, pick two poses and a blend, remove it when gone. Now a kind is a ROW OF DATA, the "present" block
    // of its pose table (Resources/World/Poses/<kind>.json), and this file does the work for all of them. No kind name is typed here.
    //
    // To add a posed monster: give its pose table a "present" block. Nothing else.
    //
    //   "present": {
    //     "cycle":  {"poses": "walk_", "metres": 2.08}            the move cycle: every pose whose name starts so, in the order of the
    //                                                             number after it; one cycle per so many metres covered, or "seconds": 0.9
    //     "windup": {"from": "@cycle", "keys": [["throw_reaches", 0.54], ["throw_winds", 1.0]], "min": 0.3, "hold": 2}
    //                                                             on AttackWindup, over the sim's wind up: reach each pose at that share
    //                                                             of it; then hold the last for "hold" seconds more (-1: until the strike)
    //     "strike": {"on": ["ShotFired"], "from": "throw_winds", "keys": [["throw_lobs", 0.12], ["throw_follows", 0.42], ["@cycle", 0.72]],
    //                "needsWindup": true}                         on one of these events: reach each pose at that many seconds; a third
    //                                                             number is how far of "drop" the body has sunk at that key (a dive);
    //                                                             needsWindup: a strike with no wind up before it is not played
    //     "height": 2.6, "bob": 0.1, "drop": 1.2, "flies": true   metres over the ground, a small rise with the cycle, the dive's depth
    //     "scale": 0.55, "outline": 1, "phaseSeed": 0.29, "body": "creature_palette"
    //     "smooth": "always" | "attack"                           ease each blend in and out: always, or only in a wind up and strike
    //     "glow":   [0.45, 0.88, 1.0, 0.4, 0.8, 1.3]              the glow parts' colour and light (red, green, blue, twice)
    //     "offset": "world" | "turned"                            add the table's frame offset as it is, or turned with the body
    //     "wheels": {"parts": [...], "radius": 0.38}              parts turned by the distance covered
    //     "hide":   {"part": "..._rock", "untilStrike": 1.28}     a part hidden from the strike's start until that many seconds in
    //     "mesh":   {"part": "..._rock", "from": "skull_rock"}    a part wearing another model's shape
    //     "reach":  {"within": 0.9}                               a blow at a wall: the body is moved back or forward so the impact point
    //                                                             meets the wall's face (the wall piece within so far of its target) at
    //                                                             the strike's first key (the contact pose); how far ahead that point is
    //                                                             comes from the pose table itself, never typed (needs "impact")
    //     "impact": {"part": "..._ram", "at": [0, 0, 2.11], "spark": [0.8, 1, 0.85, 0.5, 0.25], "shake": [0.12, 0.25], "shakeThere": false, "dust": false}
    //                                                             on the strike: a spark, dust and a camera shake at that point of a part
    //     "layer":  {"parts": ["_arm_l", "_shield"], "on": "DomeUp", "off": "DomeDown",
    //                "up": {"from": "@cycle", "keys": [["raise_plants_lifts", 0.35], ["raise_held_high", 0.7]]},
    //                "down": {"from": "raise_held_high", "keys": [["raise_lowers", 0.4], ["@cycle", 0.8]]},
    //                "wholeBody": [0.35, 0.7], "glowPart": "shield_glow", "glowTimes": 2.6, "hidePart": "..._shield", "hideWhen": "ShieldGone"}
    //                                                             a second pose track for some parts (named by how their name ends),
    //                                                             held between two events: an arm raised while the body walks or strikes
    //     "see":    {"parts": ["_body", "_hem"], "amount": 0.45}   parts drawn half see through (a dotted ghost of themselves, the toon
    //                                                             shader's own see through, 0 solid to 1 gone), the glow parts kept solid
    //     "icon":   {"part": "..._head", "size": 0.6}             the picture of its icon: that part and so many metres around it (else the
    //                                                             top 55 percent of its height, the face of an upright monster)
    //     "marks":  1.3                                           how big the burn flames, the stun stars and the ice are drawn on it
    //                                                             (the body's height in metres over 1.8; the kind's "scale" when missing)
    //   }
    // "@cycle" is the first pose of the move cycle.
    public sealed class PosedPresenter
    {
        sealed class Key { public string Pose; public float At, Drop; }
        sealed class Track { public string From; public Key[] Keys = new Key[0]; public float Length => Keys.Length > 0 ? Keys[Keys.Length - 1].At : 0f; }

        sealed class Spec
        {
            public string Kind;
            public string[] Cycle; public float Metres, Seconds;
            public Track Wind; public float WindMin = 0.3f, WindHold = 2f;
            public HashSet<int> StrikeOn = new HashSet<int>(); public Track Strike; public bool StrikeNeedsWindup;
            public float Height, Bob, Drop, Scale = 1f, Outline = -1f, PhaseSeed;
            public bool Flies; public string Smooth, Offset, BodyPicture;
            public Color GlowColour = new Color(0.45f, 0.88f, 1f), GlowLight = new Color(0.4f, 0.8f, 1.3f);
            public string[] Wheels; public float WheelRadius;
            public string HidePart; public float HideUntil;
            public string MeshPart, MeshFrom;
            public string[] SeeParts; public float SeeAmount, MarkScale = -1f;
            public bool Reaches; public float ReachAhead, ReachWallHalf, ReachWithin, ReachContactAt; public string ReachContact;
            public string ImpactPart; public Vector3 ImpactAt; public float[] ImpactSpark, ImpactShake; public bool ImpactShakeThere, ImpactDust;
            // The layer: a second pose track on some parts, between two events.
            public string[] LayerParts; public int LayerOn = -1, LayerOff = -1; public Track LayerUp, LayerDown;
            public float LayerWholeFrom = -1f, LayerWholeTo = -1f; public string LayerGlowPart, LayerHidePart, LayerHideWhen; public float LayerGlowTimes = 1f;
        }

        sealed class Drawn
        {
            public PosedLook.Body Body; public float Phase, Roll, WindAt = -1f, WindLen = 1f, StrikeAt = -1f;
            public Vector2 Last; public bool Seen;
            public Transform[] Wheels; public Transform Hidden;
            public bool AtWall, Gauged; public Vector2 WallA, WallB; public float Pull, Square = 1f;
            public bool LayerUp; public float LayerAt = -1f, LayerDownAt = -1f; public Material LayerGlow; public Transform LayerHide;
        }

        sealed class KindState
        {
            public Spec Spec; public int Kind; public PosedLook Look; public Material Body, Glow; public Vector3? Contact; public Vector3[] ContactPoints; public Material Ghost;
            public readonly Dictionary<int, Drawn> Bodies = new Dictionary<int, Drawn>();
        }

        /// <summary>What a strike does at its point, for the game to draw: a spark, dust, a camera shake.</summary>
        public sealed class Impact { public Vector3 Point; public float[] Spark, Shake; public bool ShakeThere, Dust; }

        readonly Transform parent;
        readonly Func<IReadOnlyList<string>> enemyNames;
        readonly Action<int> crowdSkips;
        readonly Action<Impact> onImpact;
        readonly Action<int, byte, Vector3, float> statusMarks;   // the crowd's burn flames, stun stars and ice on a body: slot, effect bits, where, size
        RenderSnapshot lastDrawn;
        List<KindState> kinds;   // null until the first frame of a run: kind numbers belong to one run (a map change renumbers them)

        // Checks read these by kind name (the proof scenes): bodies drawn now; wind ups, strikes and layer raises seen since the start.
        static readonly Dictionary<string, int> drawn = new Dictionary<string, int>(), windups = new Dictionary<string, int>(), strikes = new Dictionary<string, int>(), raises = new Dictionary<string, int>();
        static readonly Dictionary<string, float> faceGap = new Dictionary<string, float>();
        public static int DrawnNow(string kind) => drawn.TryGetValue(kind, out int n) ? n : 0;
        public static int Windups(string kind) => windups.TryGetValue(kind, out int n) ? n : 0;
        public static int Strikes(string kind) => strikes.TryGetValue(kind, out int n) ? n : 0;
        public static int Raises(string kind) => raises.TryGetValue(kind, out int n) ? n : 0;
        /// <summary>Frames drawn in a reaching kind's contact pose at a wall, one a strike (the proof scenes freeze on it).</summary>
        public static int Contacts(string kind) => contacts.TryGetValue(kind, out int n) ? n : 0;
        static readonly Dictionary<string, int> contacts = new Dictionary<string, int>();
        /// <summary>Proof scenes only: while true, no body is moved or posed, each stays exactly as last drawn (a picture of one frame).</summary>
        public static bool Held;
        /// <summary>Metres between a reaching kind's impact point and the wall's face at its last strike (0 is touching); 99 before any.</summary>
        public static float FaceGap(string kind) => faceGap.TryGetValue(kind, out float g) ? g : 99f;
        public static float MostRockLift;   // the most a posed flyer was lifted over a rock
        static void Count(Dictionary<string, int> d, string kind) => d[kind] = (d.TryGetValue(kind, out int n) ? n : 0) + 1;

        public PosedPresenter(Transform parent, Func<IReadOnlyList<string>> enemyNames, Action<int> crowdSkips, Action<Impact> onImpact, Action<int, byte, Vector3, float> statusMarks = null)
        {
            this.parent = parent; this.enemyNames = enemyNames; this.crowdSkips = crowdSkips; this.onImpact = onImpact; this.statusMarks = statusMarks;
        }

        /// <summary>A new run: the bodies are gone with the world's objects, the kind numbers are read again.</summary>
        public void NewRun()
        {
            kinds = null; lastDrawn = null;
            drawn.Clear();
        }

        /// <summary>The kinds drawn here this run, by number.</summary>
        public IEnumerable<int> KindNumbers => Kinds().Select(k => k.Kind);

        /// <summary>For the check "every posed body is its own live monster": bodies on a slot of another kind or gone, and bodies in all.</summary>
        public (int wrong, int drawn) Audit(RenderSnapshot s)
        {
            // Judged on the frame the bodies were last drawn from: a monster that died since is no stray body (19 Nov, one run in two
            // counted one, the check reading a newer frame than the draw).
            int wrong = 0, n = 0; var en = (lastDrawn ?? s).Enemies;
            foreach (var k in Kinds())
                foreach (int slot in k.Bodies.Keys) { n++; if (slot >= en.High || !en.Alive[slot] || en.Kind[slot] != k.Kind) wrong++; }
            return (wrong, n);
        }

        /// <summary>A part of the first drawn body of a kind (the proof scenes measure where a club or a head is).</summary>
        public Transform PartOf(string kind, string part)
        {
            foreach (var k in Kinds())
                if (k.Spec.Kind == kind) foreach (var d in k.Bodies.Values) { var t = k.Look.Part(d.Body, part); if (t != null) return t; }
            return null;
        }

        /// <summary>The loaded cups: the part each drawn thrower hides during its strike ("hide"), where a thrown thing starts from.</summary>
        public IEnumerable<Transform> Cups()
        {
            foreach (var k in Kinds())
                foreach (var d in k.Bodies.Values) if (d.Hidden != null) yield return d.Hidden;
        }

        static int EventNumber(string name)
        {
            if (name == null) return -1;
            if (Enum.TryParse(typeof(Hollowtide.Game.EventType), name, out var v)) return Convert.ToInt32(v);
            var f = typeof(Hollowtide.Core.CoreEvents).GetField(name);
            if (f != null) return Convert.ToInt32(f.GetRawConstantValue());
            Debug.LogError($"posed presenter: no event called {name}");
            return -1;
        }

        static float F(JObject o, string key, float or) => o[key] != null ? (float)o[key] : or;
        static float[] Floats(JToken t) => (t as JArray)?.Select(x => (float)x).ToArray();

        static Track ReadTrack(JToken t, Func<string, string> named)
        {
            if (!(t is JObject o)) return null;
            var track = new Track { From = named((string)o["from"]) };
            if (o["keys"] is JArray a) track.Keys = a.Select(k => new Key { Pose = named((string)k[0]), At = (float)k[1], Drop = k.Count() > 2 ? (float)k[2] : 0f }).ToArray();
            return track;
        }

        static Spec Read(string kind, PosedLook look, JObject p)
        {
            var s = new Spec { Kind = kind };
            var cyc = p["cycle"] as JObject;
            string prefix = cyc != null ? (string)cyc["poses"] : null;
            s.Cycle = prefix == null ? new string[0]
                : look.Poses.Where(n => n.StartsWith(prefix)).OrderBy(n => float.Parse(n.Substring(prefix.Length), CultureInfo.InvariantCulture)).ToArray();
            if (cyc != null) { s.Metres = F(cyc, "metres", 0f); s.Seconds = F(cyc, "seconds", 0f); }
            string Named(string n) => n == "@cycle" ? (s.Cycle.Length > 0 ? s.Cycle[0] : null) : n;
            if (p["windup"] is JObject w) { s.Wind = ReadTrack(w, Named); s.WindMin = F(w, "min", 0.3f); s.WindHold = F(w, "hold", 2f); }
            if (p["strike"] is JObject st)
            {
                s.Strike = ReadTrack(st, Named);
                s.StrikeNeedsWindup = st["needsWindup"] != null && (bool)st["needsWindup"];
                foreach (var ev in st["on"] as JArray ?? new JArray()) s.StrikeOn.Add(EventNumber((string)ev));
            }
            s.Height = F(p, "height", 0f); s.Bob = F(p, "bob", 0f); s.Drop = F(p, "drop", 0f); s.Scale = F(p, "scale", 1f);
            s.Outline = F(p, "outline", -1f); s.PhaseSeed = F(p, "phaseSeed", 0f);
            s.Flies = p["flies"] != null && (bool)p["flies"];
            s.Smooth = (string)p["smooth"]; s.Offset = (string)p["offset"]; s.BodyPicture = (string)p["body"];
            if (Floats(p["glow"]) is float[] g && g.Length == 6) { s.GlowColour = new Color(g[0], g[1], g[2]); s.GlowLight = new Color(g[3], g[4], g[5]); }
            ReadOptions(s, p);
            ReadLayer(s, p, Named);
            ReachAhead(s, look);
            // A pose the table does not hold would blend from nothing: say it once, at load, by name.
            IEnumerable<string> Of(Track t) => t == null ? Enumerable.Empty<string>() : t.Keys.Select(k => k.Pose).Concat(new[] { t.From });
            foreach (var pose in s.Cycle.Concat(Of(s.Wind)).Concat(Of(s.Strike)).Concat(Of(s.LayerUp)).Concat(Of(s.LayerDown)))
                if (pose != null && !look.Has(pose)) Debug.LogError($"posed presenter: {kind} names the pose {pose}, which its table does not hold");
            if (s.Cycle.Length == 0) Debug.LogError($"posed presenter: {kind} has no move cycle (no pose starting with {prefix})");
            return s;
        }

        // The options of a kind: wheels, a hidden part, a borrowed shape, the reach to a wall, the strike's impact.
        static void ReadOptions(Spec s, JObject p)
        {
            if (p["see"] is JObject se) { s.SeeParts = (se["parts"] as JArray)?.Select(x => (string)x).ToArray(); s.SeeAmount = F(se, "amount", 0.45f); }
            s.MarkScale = F(p, "marks", -1f);
            if (p["wheels"] is JObject wh) { s.Wheels = (wh["parts"] as JArray)?.Select(x => (string)x).ToArray(); s.WheelRadius = F(wh, "radius", 0.4f); }
            if (p["hide"] is JObject h) { s.HidePart = (string)h["part"]; s.HideUntil = F(h, "untilStrike", 0f); }
            if (p["mesh"] is JObject m) { s.MeshPart = (string)m["part"]; s.MeshFrom = (string)m["from"]; }
            if (p["reach"] is JObject r) { s.Reaches = true; s.ReachWallHalf = WallRenderer.Thickness * 0.5f; s.ReachWithin = F(r, "within", 0.9f); }   // the wall's face: half the thickness it is drawn at
            if (p["impact"] is JObject im)
            {
                s.ImpactPart = (string)im["part"];
                if (Floats(im["at"]) is float[] at && at.Length == 3) s.ImpactAt = new Vector3(at[0], at[1], at[2]);
                s.ImpactSpark = Floats(im["spark"]); s.ImpactShake = Floats(im["shake"]);
                s.ImpactShakeThere = im["shakeThere"] != null && (bool)im["shakeThere"]; s.ImpactDust = im["dust"] != null && (bool)im["dust"];
            }
        }

        // 20 Nov (the ram's iron face stopped 0.31 m short of the wall): "ahead" was a typed 2.6 m while the pose table lands the face
        // 2.92 m ahead in its contact pose, and the gap was read at the strike event, one pose early. Now the distance is the table's:
        // the impact point in the strike's first key pose, scaled as the body is drawn.
        static void ReachAhead(Spec s, PosedLook look)
        {
            if (!s.Reaches) return;
            string contact = s.Strike != null && s.Strike.Keys.Length > 0 ? s.Strike.Keys[0].Pose : null;
            var at = s.ImpactPart != null ? look.PointIn(contact, s.ImpactPart, s.ImpactAt) : null;
            if (at == null) { Debug.LogError($"posed presenter: {s.Kind} reaches for walls but has no strike pose or impact point to reach with"); s.Reaches = false; return; }
            s.ReachContact = contact; s.ReachContactAt = s.Strike.Keys[0].At;
            s.ReachAhead = at.Value.z;   // the pose table's number, logged beside the drawn body's (ContactOf), which Reach uses
            Debug.Log($"posed presenter: {s.Kind} reaches {s.ReachAhead:F2} m ahead at {contact}");
        }

        // The layer: a second pose track on some parts, between two events.
        static void ReadLayer(Spec s, JObject p, Func<string, string> Named)
        {
            if (p["layer"] is JObject l)
            {
                s.LayerParts = (l["parts"] as JArray)?.Select(x => (string)x).ToArray() ?? new string[0];
                s.LayerOn = EventNumber((string)l["on"]); s.LayerOff = EventNumber((string)l["off"]);
                s.LayerUp = ReadTrack(l["up"], Named); s.LayerDown = ReadTrack(l["down"], Named);
                if (Floats(l["wholeBody"]) is float[] wb && wb.Length == 2) { s.LayerWholeFrom = wb[0]; s.LayerWholeTo = wb[1]; }
                s.LayerGlowPart = (string)l["glowPart"]; s.LayerGlowTimes = F(l, "glowTimes", 1f);
                s.LayerHidePart = (string)l["hidePart"]; s.LayerHideWhen = (string)l["hideWhen"];
            }
        }

        List<KindState> Kinds()
        {
            if (kinds != null) return kinds;
            kinds = new List<KindState>();
            var names = enemyNames();
            for (int i = 0; i < names.Count; i++)
            {
                if (!PosedLook.HasPresent(names[i])) continue;
                var look = PosedLook.Load(names[i]);
                if (look?.Present == null) continue;
                var spec = Read(names[i], look, look.Present);
                if (spec.Cycle.Length == 0) continue;
                var body = spec.BodyPicture != null ? WorldKit.Toon(Color.white, Oak.Picture(spec.BodyPicture), 2f) : new Material(CreatureLook.FlippedPalette());
                if (spec.Outline >= 0f && body.HasProperty("_OutlineWidth")) body.SetFloat("_OutlineWidth", spec.Outline);
                Material ghost = null;
                if (spec.SeeParts != null)
                {
                    // The toon shader's see through, switched on from the ground up: a dotted ghost of the body, its outline kept.
                    ghost = new Material(body); ghost.SetFloat("_CutAbove", -100000f); ghost.SetFloat("_SeeThrough", spec.SeeAmount);
                }
                kinds.Add(new KindState { Spec = spec, Kind = i, Look = look, Body = body, Ghost = ghost, Glow = WorldKit.Toon(spec.GlowColour, null, 0f, spec.GlowLight) });
                crowdSkips?.Invoke(i);
            }
            return kinds;
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float l = ab.sqrMagnitude;
            float t = l < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>An event of the game: a wind up, a strike or a layer's start or end, for a body drawn here.</summary>
        public void Event(RenderSnapshot cur, WorldEvent e)
        {
            if (!SimIds.IsEnemy(e.Id)) return;
            int slot = SimIds.Slot(e.Id);
            foreach (var k in Kinds())
            {
                if (!k.Bodies.TryGetValue(slot, out var d)) continue;
                var s = k.Spec;
                if (s.StrikeOn.Contains(e.Type)) Struck(k, d, cur, e);
                else if (e.Type == EventTypes.AttackWindup && s.Wind != null) WoundUp(s, d, cur, e);
                else if (e.Type == s.LayerOn && s.LayerOn >= 0) { d.LayerUp = true; d.LayerAt = Time.time; Count(raises, s.Kind); }
                else if (e.Type == s.LayerOff && s.LayerOff >= 0) { d.LayerUp = false; d.LayerDownAt = Time.time; }
                return;
            }
        }

        static void WoundUp(Spec s, Drawn d, RenderSnapshot cur, WorldEvent e)
        {
            d.WindAt = Time.time; d.WindLen = Mathf.Max(s.WindMin, e.Other / 20f); d.StrikeAt = -1f; Count(windups, s.Kind);
            if (!s.Reaches) return;
            // At a wall when its target lies on a wall or gate piece; the face is measured to that piece's line.
            var target = new Vector2(e.X, e.Y);
            d.AtWall = false; d.WallA = d.WallB = Vector2.zero;
            for (int i = 0; i < cur.WallCount; i++)
            {
                var wa = new Vector2(cur.WallFromX[i], cur.WallFromY[i]); var wb = new Vector2(cur.WallToX[i], cur.WallToY[i]);
                if (DistToSegment(target, wa, wb) < s.ReachWithin) { d.AtWall = true; d.WallA = wa; d.WallB = wb; break; }
            }
        }

        void Struck(KindState k, Drawn d, RenderSnapshot cur, WorldEvent e)
        {
            var s = k.Spec;
            if (s.StrikeNeedsWindup && d.WindAt < 0f) return;
            d.StrikeAt = Time.time; d.Gauged = false; Count(strikes, s.Kind);
            var part = s.ImpactPart != null ? k.Look.Part(d.Body, s.ImpactPart) : null;
            if (part == null) return;
            var face = part.TransformPoint(s.ImpactAt);
            if (FogRenderer.Revealed(cur, e.X, e.Y))
                onImpact?.Invoke(new Impact { Point = face, Spark = s.ImpactSpark, Shake = s.ImpactShake, ShakeThere = s.ImpactShakeThere, Dust = s.ImpactDust });
        }

        // Between two keys: from the pose before to the key's pose, by how far through that stretch the clock is.
        static void Along(Track track, float at, out string a, out string b, out float k, out float drop)
        {
            string prev = track.From; float prevAt = 0f, prevDrop = 0f;
            foreach (var key in track.Keys)
            {
                if (at < key.At)
                {
                    a = prev; b = key.Pose; k = key.At > prevAt ? (at - prevAt) / (key.At - prevAt) : 1f;
                    drop = Mathf.Lerp(prevDrop, key.Drop, k);
                    return;
                }
                prev = key.Pose; prevAt = key.At; prevDrop = key.Drop;
            }
            a = prev; b = prev; k = 0f; drop = prevDrop;
        }

        static float Ease(float k) => k * k * (3f - 2f * k);

        /// <summary>Each frame: every live monster of a posed kind is drawn as its own body, where the game has it.</summary>
        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            if (Held) return;
            var en = cur.Enemies;
            lastDrawn = cur;
            float t = Time.time;
            foreach (var kind in Kinds())
            {
                var s = kind.Spec; var look = kind.Look;
                foreach (var d in kind.Bodies.Values) d.Seen = false;
                for (int slot = 0; slot < en.High; slot++)
                {
                    if (!en.Alive[slot] || en.Kind[slot] != kind.Kind) continue;
                    if (!kind.Bodies.TryGetValue(slot, out var d)) { d = Make(kind, slot, en.X[slot], en.Y[slot]); kind.Bodies[slot] = d; }
                    d.Seen = true;
                    float x = en.X[slot], y = en.Y[slot];
                    if (prev != null && slot < prev.Enemies.High && prev.Enemies.Alive[slot]) { x = Mathf.Lerp(prev.Enemies.X[slot], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[slot], y, alpha); }
                    var now = new Vector2(x, y);
                    float moved = Vector2.Distance(now, d.Last); d.Last = now;
                    if (s.WheelRadius > 0f) d.Roll += moved / s.WheelRadius * Mathf.Rad2Deg;
                    if (s.Seconds > 0f) d.Phase = (d.Phase + Time.deltaTime / s.Seconds) % 1f;   // a wing beat goes on through an attack

                    bool layered = Layer(s, d, t, out string la, out string lb, out float lk, out bool whole);
                    bool striking = Poses(s, d, t, moved, whole, la, lb, lk, out string a, out string b, out float k, out float drop, out bool attacking);
                    Reach(kind, d, now, en.Facing[slot], attacking);
                    Place(kind, d, slot, x, y, en.Facing[slot], drop, cur);
                    if (layered) look.PoseMix(d.Body, a, b, k, part => InLayer(s, part), la, lb, lk);
                    else look.Pose(d.Body, a, b, k);
                    if (s.Flies) EnemyPresence.LiftOverGround(d.Body.Root.transform);   // posed for this frame now: no wing in a step's edge
                    if (striking) Gauge(kind, d, t);
                    Extras(s, d, slot, en, striking, t);
                    if (statusMarks != null && en.Effects[slot] != 0 && d.Body.Root.activeSelf)
                        statusMarks(slot, en.Effects[slot], d.Body.Root.transform.position, s.MarkScale > 0f ? s.MarkScale : s.Scale);
                    EnemyPresence.Show(slot, d.Body.Root);   // the click box, the body left where it fell: shared with every other enemy
                }
                List<int> gone = null;
                foreach (var kv in kind.Bodies) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
                if (gone != null) foreach (int slot in gone) { EnemyPresence.Release(slot, kind.Bodies[slot].Body.Root); kind.Bodies.Remove(slot); }
                drawn[s.Kind] = kind.Bodies.Count;
            }
        }

        static bool InLayer(Spec s, string part)
        {
            foreach (var end in s.LayerParts) if (part.EndsWith(end)) return true;
            return false;
        }

        // The layer's own two poses, when it is up or coming down. whole: for that stretch of the raise both hands are busy, the body takes
        // the layer's poses too.
        static bool Layer(Spec s, Drawn d, float t, out string la, out string lb, out float lk, out bool whole)
        {
            la = lb = null; lk = 0f; whole = false;
            if (s.LayerUp == null) return false;
            if (d.LayerUp)
            {
                float u = t - d.LayerAt;
                Along(s.LayerUp, u, out la, out lb, out lk, out _);
                whole = u >= s.LayerWholeFrom && u < s.LayerWholeTo;
            }
            else if (d.LayerDownAt >= 0f && s.LayerDown != null && t - d.LayerDownAt < s.LayerDown.Length) Along(s.LayerDown, t - d.LayerDownAt, out la, out lb, out lk, out _);
            else return false;
            if (s.Smooth == "always") lk = Ease(lk);
            return true;
        }

        // Which two poses, and how far between them: the strike, else the wind up, else the layer's raise, else the move cycle.
        // Returns true while striking; attacking is true in a wind up or a strike.
        static bool Poses(Spec s, Drawn d, float t, float moved, bool whole, string la, string lb, float lk, out string a, out string b, out float k, out float drop, out bool attacking)
        {
            drop = 0f;
            bool striking = d.StrikeAt >= 0f && s.Strike != null && t - d.StrikeAt < s.Strike.Length;
            bool winding = !striking && d.StrikeAt < 0f && d.WindAt >= 0f && s.Wind != null && (s.WindHold < 0f || t - d.WindAt < d.WindLen + s.WindHold);
            attacking = striking || winding;
            if (striking) Along(s.Strike, t - d.StrikeAt, out a, out b, out k, out drop);
            else if (winding) Along(s.Wind, Mathf.Clamp01((t - d.WindAt) / d.WindLen), out a, out b, out k, out _);
            else if (whole) { a = la; b = lb; k = lk; return false; }   // already eased with the layer
            else
            {
                d.StrikeAt = -1f; d.WindAt = -1f;
                if (s.Metres > 0f) d.Phase = (d.Phase + moved / s.Metres) % 1f;   // a walk is paced by the ground covered
                float f = d.Phase * s.Cycle.Length; int i0 = Mathf.FloorToInt(f) % s.Cycle.Length;
                a = s.Cycle[i0]; b = s.Cycle[(i0 + 1) % s.Cycle.Length]; k = f - Mathf.Floor(f);
            }
            if (s.Smooth == "always" || (s.Smooth == "attack" && attacking)) k = Ease(k);
            return striking;
        }

        // A blow at a wall: moved back (or forward, when it stands further off than its reach) so the impact point meets the wall's
        // face in the contact pose, eased in; back to its own place when walking.
        // 20 Nov, two side builds: with the table's 2.92 m the face was still 0.28 m short, then 0.26 m with the drawn scale (1.00) and
        // the facing (16 degrees off square) taken in. The pose table's point is not where the drawn head is. So the reach is the impact
        // point of the DRAWN body in the contact pose (ContactOf, measured once a kind the way Gauge measures the hit), its sideways
        // part included, and the body is moved along its facing until that point's distance across to the wall's face is nil.
        static void Reach(KindState k, Drawn d, Vector2 now, float facingAngle, bool attacking)
        {
            var s = k.Spec;
            if (!s.Reaches) return;
            if (!attacking) { d.Pull = Mathf.MoveTowards(d.Pull, 0f, Time.deltaTime * 2f); return; }
            float want = 0f;
            if (d.AtWall && k.Contact.HasValue)
            {
                var turn = WorldKit.Facing(facingAngle);
                var fw = turn * Vector3.forward; var facing = new Vector2(fw.x, fw.z).normalized;
                var scale = d.Body.Root.transform.lossyScale;
                var near = OnFace(now, d.WallA, d.WallB);
                var toWall = near - now; float across = toWall.magnitude;
                var n = across > 1e-3f ? toWall / across : facing;
                float square = Mathf.Max(0.5f, Vector2.Dot(facing, n));   // 1 when it faces the wall square on
                d.Square = square;
                // How far toward the wall the striking part reaches: its point furthest that way, as drawn at this angle.
                float reach = float.NegativeInfinity;
                foreach (var q in k.ContactPoints ?? new[] { k.Contact.Value }) { var w = turn * Vector3.Scale(scale, q); reach = Mathf.Max(reach, w.x * n.x + w.z * n.y); }
                want = (reach - (across - s.ReachWallHalf)) / square;
            }
            d.Pull = Mathf.MoveTowards(d.Pull, want, Time.deltaTime * (Mathf.Abs(want) / Mathf.Max(0.1f, d.WindLen * 0.35f) + 1f));
        }

        // Where a kind's impact point is in its contact pose, on a body as drawn (the body's own frame, before its root's scale): posed
        // once on the first body made, measured as Gauge measures a hit.
        static void ContactOf(KindState k, Drawn d)
        {
            var s = k.Spec;
            if (!s.Reaches || k.Contact.HasValue) return;
            var part = k.Look.Part(d.Body, s.ImpactPart);
            if (part == null) return;
            k.Look.Pose(d.Body, s.ReachContact, s.ReachContact, 0f);
            var root = d.Body.Root.transform;
            // 20 Nov (his look at the pictures: "not touching by some bit"): what meets the wall is the FRONTMOST point of the striking
            // part's drawn meshes, not the impact point typed for the spark.
            var local = root.InverseTransformPoint(part.TransformPoint(s.ImpactAt));
            if (FrontOf(part, root.forward, out var front)) local = root.InverseTransformPoint(front);
            k.Contact = local;
            // Every drawn point of the striking part in that pose (the body's own frame): which of them meets a wall depends on the angle
            // the body stands at to it (20 Nov, side build of 0636d877: 16 degrees off, the point frontmost along the facing was not
            // the one frontmost toward the wall, and the head went 10.5 cm in).
            var pts = new List<Vector3>();
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) foreach (var v in mf.sharedMesh.vertices) pts.Add(root.InverseTransformPoint(mf.transform.TransformPoint(v)));
            k.ContactPoints = pts.ToArray();
            Debug.Log($"posed presenter: {s.Kind} drawn front of {s.ImpactPart} at {s.ReachContact}: {local.z:F2} m ahead, {local.x:F2} m aside (pose table impact point {s.ReachAhead:F2} m ahead)");
        }

        /// <summary>The point of a part's drawn meshes (itself and its children) furthest along a way, in world space; false with no mesh.</summary>
        public static bool FrontOf(Transform part, Vector3 way, out Vector3 front)
        {
            front = default; float best = float.NegativeInfinity;
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) { var w = m.MultiplyPoint3x4(v); float a = Vector3.Dot(w, way); if (a > best) { best = a; front = w; } }
            }
            return best > float.NegativeInfinity;
        }

        // The nearest point of a wall's face line: the piece's line, not cut at its ends. 20 Nov (side build of 93fa682a: the math put the
        // head on the face, the check read 0.26 m): a wall is short pieces, and a body 16 degrees off square lands its head 0.8 m to the
        // side, past the end of the piece it aimed at, where the wall goes on; measured to the piece's end, the gap was its corner's.
        static Vector2 OnFace(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float l = ab.sqrMagnitude;
            return l < 1e-6f ? a : a + ab * (Vector2.Dot(p - a, ab) / l);
        }

        // The gap the scenes read: impact point to the wall's face, measured once a strike, on the first frame drawn in its contact pose.
        static void Gauge(KindState k, Drawn d, float t)
        {
            var s = k.Spec;
            if (!s.Reaches || !d.AtWall || d.Gauged || t - d.StrikeAt < s.ReachContactAt) return;
            var part = s.ImpactPart != null ? k.Look.Part(d.Body, s.ImpactPart) : null;
            if (part == null) return;
            d.Gauged = true; Count(contacts, s.Kind);
            var face = part.TransformPoint(s.ImpactAt);
            var head = new Vector2(face.x, face.z);
            faceGap[s.Kind] = Vector2.Distance(head, OnFace(head, d.WallA, d.WallB)) - s.ReachWallHalf;
            Debug.Log($"posed presenter: {s.Kind} strikes {faceGap[s.Kind]:F2} m from the wall face at {s.ReachContact} (moved back {d.Pull:F2} m, facing the wall {Mathf.Acos(Mathf.Clamp01(d.Square)) * Mathf.Rad2Deg:0} degrees off square)");
        }

        // Where: on the ground, or at its height with the cycle's small rise, less the dive; a flyer rises over the drawn rock. Hidden under fog.
        static void Place(KindState kind, Drawn d, int slot, float x, float y, float facingAngle, float drop, RenderSnapshot cur)
        {
            var s = kind.Spec;
            var root = d.Body.Root.transform;
            var facing = WorldKit.Facing(facingAngle);
            float h = s.Height + (s.Bob != 0f ? s.Bob * Mathf.Sin(d.Phase * Mathf.PI * 2f) : 0f) - s.Drop * drop;
            var at = h != 0f || s.Flies ? WorldKit.ToWorld(x, y, h) : WorldKit.ToWorld(x, y);
            if (s.Flies)
            {
                // Its parts as drawn last frame (21 Nov: a bat's wing went into a cliff face beside it), measured from the root, which
                // stands the table's offset away from at.
                var (below, across) = EnemyPresence.Reach(root);
                float offY = s.Offset == "world" || s.Offset == "turned" ? kind.Look.TableOffset.y : 0f;
                float lift = EnemyPresence.FlightLift(slot, at, facing, below - offY, across + new Vector2(kind.Look.TableOffset.x, kind.Look.TableOffset.z).magnitude);   // the one flight rule, the crowd's flyers use it too
                at.y += lift; if (lift > MostRockLift) MostRockLift = lift;
            }
            if (d.Pull != 0f) at -= facing * Vector3.forward * d.Pull;
            root.SetPositionAndRotation(at, facing);
            if (s.Offset == "world") root.position += kind.Look.TableOffset;
            else if (s.Offset == "turned") root.position += root.rotation * kind.Look.TableOffset;
            d.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
        }

        // On top of the pose: wheels turned by the real distance, the part hidden through a strike, the layer's glow and its hidden part.
        static void Extras(Spec s, Drawn d, int slot, Movers en, bool striking, float t)
        {
            if (d.Wheels != null) foreach (var w in d.Wheels) if (w != null) w.Rotate(Vector3.right, d.Roll, Space.Self);
            if (d.Hidden != null) d.Hidden.gameObject.SetActive(!(striking && t - d.StrikeAt < s.HideUntil));
            if (d.LayerHide != null && s.LayerHideWhen == "ShieldGone")
            {
                bool gone = en.ShieldGone != null && slot < en.ShieldGone.Length && en.ShieldGone[slot];
                if (d.LayerHide.gameObject.activeSelf == gone) d.LayerHide.gameObject.SetActive(!gone);
            }
            if (d.LayerGlow != null) d.LayerGlow.SetColor("_EmissionColor", s.GlowLight * (d.LayerUp ? s.LayerGlowTimes : 1f));
        }

        Drawn Make(KindState kind, int slot, float x, float y)
        {
            var s = kind.Spec;
            var d = new Drawn { Body = kind.Look.Make(parent, kind.Body, kind.Glow), Last = new Vector2(x, y), Phase = (slot * s.PhaseSeed) % 1f };
            if (s.Scale != 1f) d.Body.Root.transform.localScale = Vector3.one * s.Scale;
            if (s.Wheels != null) d.Wheels = s.Wheels.Select(w => kind.Look.Part(d.Body, w)).ToArray();
            if (s.HidePart != null) d.Hidden = kind.Look.Part(d.Body, s.HidePart);
            if (s.LayerHidePart != null) d.LayerHide = kind.Look.Part(d.Body, s.LayerHidePart);
            if (s.LayerGlowPart != null)
                foreach (var r in d.Body.Root.GetComponentsInChildren<Renderer>(true))
                    if (r.name.EndsWith(s.LayerGlowPart)) { d.LayerGlow = new Material(r.sharedMaterial); r.sharedMaterial = d.LayerGlow; }   // its own light, brighter while the layer is up
            if (s.MeshPart != null)
            {
                var from = ArtTable.Model(s.MeshFrom);
                var fromMesh = from != null ? from.GetComponentInChildren<MeshFilter>() : null;
                var part = kind.Look.Part(d.Body, s.MeshPart);
                var partMesh = part != null ? part.GetComponentInChildren<MeshFilter>() : null;
                if (fromMesh != null && partMesh != null) partMesh.sharedMesh = fromMesh.sharedMesh;
            }
            if (kind.Ghost != null)
                foreach (var r in d.Body.Root.GetComponentsInChildren<Renderer>(true))
                    foreach (var end in s.SeeParts) if (r.name.EndsWith(end)) { r.sharedMaterial = kind.Ghost; break; }
            ContactOf(kind, d);
            return d;
        }
    }
}
