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
    // (WorldGame.Clogger, Catapult, Drakeling, ...) with its own copy of: find my kind this run, one body per live monster, place it,
    // hide it under fog, pick two poses and a blend, remove it when gone. Now a kind is a ROW OF DATA, the "present" block of its pose
    // table (Resources/World/Poses/<kind>.json), and this file does the work for all of them. No kind name is typed here.
    //
    // To add a posed monster: give its pose table a "present" block. Nothing else.
    //
    //   "present": {
    //     "cycle":  {"poses": "walk_", "metres": 2.08}            the move cycle: every pose whose name starts so, in the order of the
    //                                                             number after it; one cycle per so many metres covered, or "seconds": 0.9
    //     "windup": {"from": "@cycle", "keys": [["throw_reaches", 0.54], ["throw_winds", 1.0]], "min": 0.3, "hold": 2}
    //                                                             on AttackWindup, over the sim's wind up: reach each pose at that share
    //                                                             of it; then hold the last for "hold" seconds more (-1: until the strike)
    //     "strike": {"on": ["ShotFired"], "from": "throw_winds", "keys": [["throw_lobs", 0.12], ["throw_follows", 0.42], ["@cycle", 0.72]]}
    //                                                             on one of these events: reach each pose at that many seconds; a third
    //                                                             number is how far of "drop" the body has sunk at that key (a dive)
    //     "height": 2.6, "bob": 0.1, "drop": 1.2, "flies": true   metres over the ground, a small rise with the cycle, the dive's depth
    //     "scale": 0.55, "outline": 1, "phaseSeed": 0.29, "smooth": true, "body": "creature_palette"
    //     "offset": "world" | "turned"                            add the table's frame offset as it is, or turned with the body
    //     "wheels": {"parts": [...], "radius": 0.38}              parts turned by the distance covered
    //     "hide":   {"part": "..._rock", "untilStrike": 1.28}     a part hidden from the strike's start until that many seconds in
    //     "mesh":   {"part": "..._rock", "from": "skull_rock"}    a part wearing another model's shape
    //   }
    // "@cycle" is the first pose of the move cycle.
    public sealed class PosedPresenter
    {
        sealed class Key { public string Pose; public float At, Drop; }

        sealed class Spec
        {
            public string Kind;
            public string[] Cycle; public float Metres, Seconds;
            public string WindFrom; public Key[] Wind; public float WindMin = 0.3f, WindHold = 2f;
            public HashSet<int> StrikeOn = new HashSet<int>(); public string StrikeFrom; public Key[] Strike;
            public float Height, Bob, Drop, Scale = 1f, Outline = -1f, PhaseSeed;
            public bool Flies, Smooth; public string Offset, BodyPicture;
            public string[] Wheels; public float WheelRadius;
            public string HidePart; public float HideUntil;
            public string MeshPart, MeshFrom;
        }

        sealed class Drawn
        {
            public PosedLook.Body Body; public float Phase, Roll, WindAt = -1f, WindLen = 1f, StrikeAt = -1f;
            public Vector2 Last; public bool Seen;
            public Transform[] Wheels; public Transform Hidden;
        }

        sealed class KindState
        {
            public Spec Spec; public int Kind; public PosedLook Look; public Material Body, Glow;
            public readonly Dictionary<int, Drawn> Bodies = new Dictionary<int, Drawn>();
        }

        readonly Transform parent;
        readonly Func<IReadOnlyList<string>> enemyNames;
        readonly Action<int> crowdSkips;
        RenderSnapshot lastDrawn;
        List<KindState> kinds;   // null until the first frame of a run: kind numbers belong to one run (a map change renumbers them)

        // Checks read these by kind name (the proof scenes): bodies drawn now, wind ups and strikes seen since the start.
        static readonly Dictionary<string, int> drawn = new Dictionary<string, int>(), windups = new Dictionary<string, int>(), strikes = new Dictionary<string, int>();
        public static int DrawnNow(string kind) => drawn.TryGetValue(kind, out int n) ? n : 0;
        public static int Windups(string kind) => windups.TryGetValue(kind, out int n) ? n : 0;
        public static int Strikes(string kind) => strikes.TryGetValue(kind, out int n) ? n : 0;
        public static float MostRockLift;   // the most a posed flyer was lifted over a rock
        static void Count(Dictionary<string, int> d, string kind) => d[kind] = (d.TryGetValue(kind, out int n) ? n : 0) + 1;

        public PosedPresenter(Transform parent, Func<IReadOnlyList<string>> enemyNames, Action<int> crowdSkips)
        {
            this.parent = parent; this.enemyNames = enemyNames; this.crowdSkips = crowdSkips;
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
            if (Enum.TryParse(typeof(Hollowtide.Game.EventType), name, out var v)) return Convert.ToInt32(v);
            var f = typeof(Hollowtide.Core.CoreEvents).GetField(name);
            if (f != null) return Convert.ToInt32(f.GetRawConstantValue());
            Debug.LogError($"posed presenter: no event called {name}");
            return -1;
        }

        static Key[] Keys(JToken t)
        {
            if (!(t is JArray a)) return new Key[0];
            return a.Select(k => new Key { Pose = (string)k[0], At = (float)k[1], Drop = k.Count() > 2 ? (float)k[2] : 0f }).ToArray();
        }

        static float F(JObject o, string key, float or) => o[key] != null ? (float)o[key] : or;

        static Spec Read(string kind, PosedLook look, JObject p)
        {
            var s = new Spec { Kind = kind };
            var cyc = p["cycle"] as JObject;
            string prefix = cyc != null ? (string)cyc["poses"] : null;
            s.Cycle = prefix == null ? new string[0]
                : look.Poses.Where(n => n.StartsWith(prefix)).OrderBy(n => float.Parse(n.Substring(prefix.Length), CultureInfo.InvariantCulture)).ToArray();
            if (cyc != null) { s.Metres = F(cyc, "metres", 0f); s.Seconds = F(cyc, "seconds", 0f); }
            string Named(string n) => n == "@cycle" ? (s.Cycle.Length > 0 ? s.Cycle[0] : null) : n;
            if (p["windup"] is JObject w)
            {
                s.WindFrom = Named((string)w["from"]); s.Wind = Keys(w["keys"]); s.WindMin = F(w, "min", 0.3f); s.WindHold = F(w, "hold", 2f);
                foreach (var k in s.Wind) k.Pose = Named(k.Pose);
            }
            if (p["strike"] is JObject st)
            {
                s.StrikeFrom = Named((string)st["from"]); s.Strike = Keys(st["keys"]);
                foreach (var k in s.Strike) k.Pose = Named(k.Pose);
                foreach (var ev in st["on"] as JArray ?? new JArray()) s.StrikeOn.Add(EventNumber((string)ev));
            }
            s.Height = F(p, "height", 0f); s.Bob = F(p, "bob", 0f); s.Drop = F(p, "drop", 0f); s.Scale = F(p, "scale", 1f);
            s.Outline = F(p, "outline", -1f); s.PhaseSeed = F(p, "phaseSeed", 0f);
            s.Flies = p["flies"] != null && (bool)p["flies"]; s.Smooth = p["smooth"] != null && (bool)p["smooth"];
            s.Offset = (string)p["offset"]; s.BodyPicture = (string)p["body"];
            if (p["wheels"] is JObject wh) { s.Wheels = (wh["parts"] as JArray)?.Select(x => (string)x).ToArray(); s.WheelRadius = F(wh, "radius", 0.4f); }
            if (p["hide"] is JObject h) { s.HidePart = (string)h["part"]; s.HideUntil = F(h, "untilStrike", 0f); }
            if (p["mesh"] is JObject m) { s.MeshPart = (string)m["part"]; s.MeshFrom = (string)m["from"]; }
            // A pose the table does not hold would blend from nothing: say it once, at load, by name.
            foreach (var pose in s.Cycle.Concat(new[] { s.WindFrom, s.StrikeFrom }).Concat((s.Wind ?? new Key[0]).Select(k => k.Pose)).Concat((s.Strike ?? new Key[0]).Select(k => k.Pose)))
                if (pose != null && !look.Has(pose)) Debug.LogError($"posed presenter: {kind} names the pose {pose}, which its table does not hold");
            if (s.Cycle.Length == 0) Debug.LogError($"posed presenter: {kind} has no move cycle (no pose starting with {prefix})");
            return s;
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
                kinds.Add(new KindState { Spec = spec, Kind = i, Look = look, Body = body, Glow = WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f)) });
                crowdSkips?.Invoke(i);
            }
            return kinds;
        }

        /// <summary>An event of the game: a wind up or a strike of a body drawn here starts its poses.</summary>
        public void Event(RenderSnapshot cur, WorldEvent e)
        {
            if (!SimIds.IsEnemy(e.Id)) return;
            int slot = SimIds.Slot(e.Id);
            foreach (var k in Kinds())
            {
                if (!k.Bodies.TryGetValue(slot, out var d)) continue;
                var s = k.Spec;
                if (s.StrikeOn.Contains(e.Type)) { d.StrikeAt = Time.time; Count(strikes, s.Kind); }
                else if (e.Type == EventTypes.AttackWindup && s.Wind != null)
                {
                    d.WindAt = Time.time; d.WindLen = Mathf.Max(s.WindMin, e.Other / 20f); d.StrikeAt = -1f; Count(windups, s.Kind);
                }
                return;
            }
        }

        // Between two keys: from the pose before to the key's pose, by how far through that stretch the clock is.
        static void Along(string from, Key[] keys, float at, out string a, out string b, out float k, out float drop)
        {
            string prev = from; float prevAt = 0f, prevDrop = 0f;
            foreach (var key in keys)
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

        /// <summary>Each frame: every live monster of a posed kind is drawn as its own body, where the game has it.</summary>
        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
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

                    bool striking = Poses(s, d, t, moved, out string a, out string b, out float k, out float drop);
                    Place(kind, d, slot, x, y, en.Facing[slot], drop, cur);
                    look.Pose(d.Body, a, b, k);
                    if (d.Wheels != null) foreach (var w in d.Wheels) if (w != null) w.Rotate(Vector3.right, d.Roll, Space.Self);   // on top of the pose: the real roll
                    if (d.Hidden != null) d.Hidden.gameObject.SetActive(!(striking && t - d.StrikeAt < s.HideUntil));
                    EnemyPresence.Show(slot, d.Body.Root);   // the click box, the body left where it fell: shared with every other enemy
                }
                List<int> gone = null;
                foreach (var kv in kind.Bodies) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
                if (gone != null) foreach (int slot in gone) { EnemyPresence.Release(slot, kind.Bodies[slot].Body.Root); kind.Bodies.Remove(slot); }
                drawn[s.Kind] = kind.Bodies.Count;
            }
        }

        // Which two poses, and how far between them: the strike, else the wind up, else the move cycle. True while striking.
        static bool Poses(Spec s, Drawn d, float t, float moved, out string a, out string b, out float k, out float drop)
        {
            drop = 0f;
            float strikeLen = s.Strike != null && s.Strike.Length > 0 ? s.Strike[s.Strike.Length - 1].At : 0f;
            bool striking = d.StrikeAt >= 0f && t - d.StrikeAt < strikeLen;
            bool winding = !striking && d.StrikeAt < 0f && d.WindAt >= 0f && s.Wind != null && (s.WindHold < 0f || t - d.WindAt < d.WindLen + s.WindHold);
            if (striking) Along(s.StrikeFrom, s.Strike, t - d.StrikeAt, out a, out b, out k, out drop);
            else if (winding) Along(s.WindFrom, s.Wind, Mathf.Clamp01((t - d.WindAt) / d.WindLen), out a, out b, out k, out _);
            else
            {
                d.StrikeAt = -1f; d.WindAt = -1f;
                if (s.Metres > 0f) d.Phase = (d.Phase + moved / s.Metres) % 1f;   // a walk is paced by the ground covered
                float f = d.Phase * s.Cycle.Length; int i0 = Mathf.FloorToInt(f) % s.Cycle.Length;
                a = s.Cycle[i0]; b = s.Cycle[(i0 + 1) % s.Cycle.Length]; k = f - Mathf.Floor(f);
            }
            if (s.Smooth) k = k * k * (3f - 2f * k);
            return striking;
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
                float lift = EnemyPresence.FlightLift(slot, at, facing);   // the one flight rule, the crowd's flyers use it too
                at.y += lift; if (lift > MostRockLift) MostRockLift = lift;
            }
            root.SetPositionAndRotation(at, facing);
            if (s.Offset == "world") root.position += kind.Look.TableOffset;
            else if (s.Offset == "turned") root.position += root.rotation * kind.Look.TableOffset;
            d.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
        }

        Drawn Make(KindState kind, int slot, float x, float y)
        {
            var s = kind.Spec;
            var d = new Drawn { Body = kind.Look.Make(parent, kind.Body, kind.Glow), Last = new Vector2(x, y), Phase = (slot * s.PhaseSeed) % 1f };
            if (s.Scale != 1f) d.Body.Root.transform.localScale = Vector3.one * s.Scale;
            if (s.Wheels != null) d.Wheels = s.Wheels.Select(w => kind.Look.Part(d.Body, w)).ToArray();
            if (s.HidePart != null) d.Hidden = kind.Look.Part(d.Body, s.HidePart);
            if (s.MeshPart != null)
            {
                var from = ArtTable.Model(s.MeshFrom);
                var fromMesh = from != null ? from.GetComponentInChildren<MeshFilter>() : null;
                var part = kind.Look.Part(d.Body, s.MeshPart);
                var partMesh = part != null ? part.GetComponentInChildren<MeshFilter>() : null;
                if (fromMesh != null && partMesh != null) partMesh.sharedMesh = fromMesh.sharedMesh;
            }
            return d;
        }
    }
}
