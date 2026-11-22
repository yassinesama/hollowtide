using System.Collections.Generic;
using UnityEngine;
using Hollowtide.Bridge;

namespace Hollowtide.World
{
    // 19 Nov night (Yassine: "they accumulate at the wall and then they teleport, kind of fly, and some pass over"; sim rules 61): the
    // runners stand in rows along the wall (the sim places them; row 0 touches the wall and keeps hitting it), and where the crowd is
    // thick enough a back runner climbs. Drawn at its sim spot, which moves smoothly along each stage, plus a height by stage, eased so
    // nothing jumps: ClimbStarted (its row), ClimbedOn (up onto a head; the one stepped on ducks), ClimbTop (up onto the wall top),
    // ClimbLanded (down the far side), ClimbBlocked (a wall too tall: it bumps under the top and slides back down over the rows,
    // tumbling). Leaning into the climb with a scramble the whole time; never a leap arc. The old mound (a lift by distance) is gone.
    public sealed partial class WorldGame
    {
        sealed class Climb { public float Height, Want, Tilt, TiltWant, Since; public int Steps; public bool Blocked, Down; public Vector2 Wall; public float WallTop; }
        readonly Dictionary<int, Climb> climbs = new Dictionary<int, Climb>();
        readonly Dictionary<int, float> ducked = new Dictionary<int, float>();   // slot: when it was stepped on
        public static int ClimbsStarted, ClimbsOver, ClimbsBlocked, ClimbSteps;   // checks
        public static float PileHighest;
        public int ClimbersNow => climbs.Count;
        const float StepUp = 0.75f;   // one runner's head height at crowd scale, more or less

        // A gold ring at a spot for a moment (a scene's way to show which runner it follows).
        public void MarkFollowed(Vector3 at) => marks.Spawn(GroundMarks.Kind.GuideRing, at, 0.9f, 0.9f, 0.4f, 0f, 0.3f);
        // A dot on one ground cell for a debug picture: red for the sim's rock, blue for a higher plateau cell.
        public void MarkCell(Vector3 at, bool rock) => marks.Now(rock ? GroundMarks.Kind.BloodGlow : GroundMarks.Kind.MoonGlow, at, 0.9f, 1f);   // filled discs: thin rings did not show at 02:41

        // How tall a wall piece is drawn: measured by the wall drawing on its first piece (20 Nov: the walls 30 percent taller; the heights
        // typed here by kind name went stale and broke the no kind names rule). 1.8 m before any piece of that kind was laid.
        static float WallTopOf(string kind) { float t = WallRenderer.TopOf(kind).drawn; return t > 0f ? t : 1.8f; }

        void PileEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (!SimIds.IsEnemy(e.Id) && e.Type != (int)Hollowtide.Game.EventType.ClimbedOn) return;
            int s = SimIds.Slot(e.Id);
            switch (e.Type)
            {
                case 75:   // ClimbStarted
                {
                    ClimbsStarted++;
                    string kind = null;
                    for (int i = 0; i < cur.WallCount; i++) if (cur.WallId[i] == e.Other) { int k = cur.WallKind[i]; kind = k >= 0 && k < runner.Sim.WallNames.Count ? runner.Sim.WallNames[k] : null; }
                    climbs[s] = new Climb { Want = 0.15f, TiltWant = 25f, WallTop = WallTopOf(kind), Since = Time.time };
                    CrowdRenderer.PileShape = PileShapeAt;   // this run's climbs (a new run makes a new world)
                    break;
                }
                case 76:   // ClimbedOn: up onto a head, the one below ducks
                    ClimbSteps++;
                    if (climbs.TryGetValue(s, out var c1)) { c1.Steps++; c1.Want = Mathf.Min(c1.WallTop - 0.2f, StepUp * c1.Steps); }
                    if (SimIds.IsEnemy(e.Other)) ducked[SimIds.Slot(e.Other)] = Time.time;
                    break;
                case 77:   // ClimbTop
                    if (climbs.TryGetValue(s, out var c2)) { c2.Want = c2.WallTop; c2.TiltWant = 35f; }
                    break;
                case 78:   // ClimbLanded: down the far side
                    ClimbsOver++;
                    if (climbs.TryGetValue(s, out var c3)) { c3.Want = 0f; c3.TiltWant = 0f; c3.Down = true; c3.Since = Time.time; }
                    break;
                case 79:   // ClimbBlocked: bumps under the top, slides back down tumbling
                    ClimbsBlocked++;
                    if (climbs.TryGetValue(s, out var c4)) { c4.Blocked = true; c4.Want = 0f; c4.TiltWant = -50f; c4.Down = true; c4.Since = Time.time; c4.Height = Mathf.Max(c4.Height, c4.WallTop - 0.45f); }
                    break;
            }
        }

        // Each frame: heights and leans eased toward their stage, finished climbs let go.
        void KeepPiles(RenderSnapshot cur)
        {
            DrawThrown(cur);
            if (climbs.Count == 0 && ducked.Count == 0) return;
            float dt = Time.deltaTime;
            List<int> done = null;
            foreach (var kv in climbs)
            {
                var c = kv.Value;
                // Up at a scramble (about 1.6 m/s), down faster when dropping off the far side, slower sliding back.
                float speed = c.Down ? (c.Blocked ? 2.2f : 4f) : 1.6f;
                c.Height = Mathf.MoveTowards(c.Height, c.Want, speed * dt);
                c.Tilt = Mathf.MoveTowards(c.Tilt, c.TiltWant, 180f * dt);
                if (c.Height > PileHighest) PileHighest = c.Height;
                bool alive = kv.Key < cur.Enemies.High && cur.Enemies.Alive[kv.Key];
                bool stillClimbing = alive && cur.Enemies.Climbing != null && cur.Enemies.Climbing[kv.Key];
                if (!alive || (c.Down && c.Height <= 0.01f && Mathf.Abs(c.Tilt) < 1f) || (!stillClimbing && !c.Down && Time.time - c.Since > 8f)) (done ??= new List<int>()).Add(kv.Key);
                if (c.Blocked && c.Height <= 0.01f) c.TiltWant = 0f;
            }
            if (done != null) foreach (var s in done) climbs.Remove(s);
            if (ducked.Count > 0)
            {
                List<int> up = null;
                foreach (var kv in ducked) if (Time.time - kv.Value > 0.35f) (up ??= new List<int>()).Add(kv.Key);
                if (up != null) foreach (var s in up) ducked.Remove(s);
            }
        }

        // 19 Nov night (sim rules 68, Yassine: the skeleton catapult throws whole runners): Loaded (80: Other the runner, X/Y where it
        // lands, Amount the flight seconds) starts a runner's flight; ThrownLanded (81) ends it with dust and a small shake.
        // 19 Nov (Yassine: "Can the trajectory of the runner they throw be a nice parabola, right now it's a little weird"): the flight is
        // drawn on its own path, one true parabola. It leaves from the catapult's cup (its real position at the throw), goes in a straight
        // line at a steady pace to sim's landing spot, its height the straight blend of the cup's and the landing ground's plus one arc
        // 4 * peak * u * (1 - u), peak 0.22 of the way's length; it turns head over heels at a steady rate, two whole turns, upright as it
        // lands. Before, it was drawn at the sim's spot (moved in 20 steps a second, never smoothed between them), a fixed 2.5 m start
        // falling away linearly, a peak capped at 5 m, and a wobble on top: that read as a jerky, lopsided arc.
        sealed class Throw { public float At, Secs, Peak, NextPuff; public float LandedAt = -1f; public Vector3 From, To; public readonly List<Vector3> Path = new List<Vector3>(); }
        readonly Dictionary<int, Throw> thrown = new Dictionary<int, Throw>();
        public static int RunnersThrown, RunnersLanded, ThrowShapeCalls;   // checks; ThrowShapeCalls: frames a flying runner's crowd copy was hidden
        public static int LastThrownSlot = -1;
        public static float ThrowStartGap = -1f, ThrowEndGap = -1f, ThrowPeakRatio = -1f, ThrowFrameStep = -1f, ThrowEndStep = -1f, LastThrowSecs = 1.5f;   // checks: first drawn point to the cup, last to the landing ground, peak over length
        public static bool ShowThrowPath;   // the throw scene: the last flight's path drawn as dots
        public static bool RingThrown;      // the throw scene only: a red ring of dots round each flying body, so a test picture shows it
        List<Vector3> lastPath;
        Mesh dotMesh; Material dotMat;
        const float ThrowPeakShare = 0.22f;

        // The cup of the catapult nearest this spot, where it is drawn now (the throw's start); null when none is drawn.
        Vector3? CupNear(float x, float y)
        {
            Vector3? best = null; float bd = 400f;
            foreach (var cup in Posed.Cups())   // the part a posed thrower hides while it throws: the catapult's loaded cup
            {
                var p = cup.position;
                float d = (new Vector2(p.x, p.z) - new Vector2(x, y)).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        void ThrowEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type == (int)Hollowtide.Game.EventType.Loaded && SimIds.IsEnemy(e.Other))
            {
                int s = SimIds.Slot(e.Other);
                Vector2 from2 = s >= 0 && s < cur.Enemies.High ? new Vector2(cur.Enemies.X[s], cur.Enemies.Y[s]) : new Vector2(e.X, e.Y);
                var from = CupNear(from2.x, from2.y) ?? WorldKit.ToWorld(from2.x, from2.y, 2.5f);
                var to = WorldKit.ToWorld(e.X, e.Y);
                float dist = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z));
                thrown[s] = new Throw { At = Time.time, Secs = Mathf.Max(0.3f, e.Amount), Peak = Mathf.Max(1f, dist * ThrowPeakShare), From = from, To = to };
                ThrowPeakRatio = dist > 0.1f ? Mathf.Max(1f, dist * ThrowPeakShare) / dist : -1f;
                RunnersThrown++; LastThrownSlot = s; LastThrowSecs = Mathf.Max(0.3f, e.Amount);
                CrowdRenderer.PileShape = PileShapeAt;
            }
            else if (e.Type == (int)Hollowtide.Game.EventType.ThrownLanded && SimIds.IsEnemy(e.Id))
            {
                int s = SimIds.Slot(e.Id);
                if (thrown.TryGetValue(s, out var t)) t.LandedAt = Time.time; else thrown[s] = new Throw { At = Time.time - 1f, Secs = 1f, LandedAt = Time.time, From = WorldKit.ToWorld(e.X, e.Y), To = WorldKit.ToWorld(e.X, e.Y) };
                RunnersLanded++;
                var at = WorldKit.ToWorld(e.X, e.Y, 0.1f);
                if (FogRenderer.Revealed(cur, e.X, e.Y)) { marks.Spawn(GroundMarks.Kind.DustRing, at, 0.6f, 2.2f, 0.7f, 0.5f, 0.4f); dusts?.Spawn(at); }
                ShakeAt(at, 0.1f, 0.25f);
            }
        }

        // Where the flight is at u (0 at the cup, 1 on the ground): straight across at a steady pace, one arc up.
        static Vector3 ThrowAt(Throw th, float u)
        {
            var p = Vector3.Lerp(th.From, th.To, u);
            p.y += 4f * th.Peak * u * (1f - u);
            return p;
        }

        // A thrown runner is in the air until its drawn flight has ended (not the sim's landing event, which can come a frame early).
        static bool InAir(Throw th) => Time.time - th.At < th.Secs;

        public static int ThrownDrawn, TrailPuffs;   // checks: frames a flying body was drawn
        void DrawThrown(RenderSnapshot cur)
        {
            if (ShowThrowPath && lastPath != null && lastPath.Count > 1) DrawPath(lastPath);
            if (thrown.Count == 0 || crowd == null) return;
            var en = cur.Enemies;
            foreach (var kv in thrown)
            {
                var th = kv.Value; int s = kv.Key;
                if (!InAir(th) || s < 0 || s >= en.High || !en.Alive[s]) continue;
                int kind = en.Kind[s];
                if (kind < 0 || kind >= crowd.Looks.Count) continue;
                var look = crowd.Looks[kind];
                Mesh mesh = null;
                for (int i = 0; i < look.Meshes.Length && mesh == null; i++) mesh = look.Meshes[i];
                if (mesh == null) continue;
                var mat = look.Tinted(0) ?? look.Material;   // the crowd's own material, untinted (batch 34: a plain toon came out grey)
                if (mat == null) continue;
                float u = Mathf.Clamp01((Time.time - th.At) / th.Secs);
                var pos = ThrowAt(th, u);
                if (th.Path.Count == 0) { ThrowStartGap = Vector3.Distance(pos, th.From); ThrowFrameStep = Mathf.Max((th.To - th.From + Vector3.up * 4f * th.Peak).magnitude, (th.To - th.From - Vector3.up * 4f * th.Peak).magnitude) / th.Secs * Time.deltaTime; }   // the arc's speed at its ends, one frame
                th.Path.Add(pos);
                ThrowEndGap = Vector3.Distance(pos, th.To);
                ThrowEndStep = Mathf.Max((th.To - th.From + Vector3.up * 4f * th.Peak).magnitude, (th.To - th.From - Vector3.up * 4f * th.Peak).magnitude) / th.Secs * Time.deltaTime;   // one frame of flight at this frame's length
                var flat = new Vector3(th.To.x - th.From.x, 0f, th.To.z - th.From.z);
                var face = flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat) : WorldKit.Facing(en.Facing[s]);
                // Two whole turns head over heels at a steady rate: upright at the cup and upright on the ground.
                var rot = face * Quaternion.Euler(u * 720f, 0f, 0f);
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(pos, rot, Vector3.one * look.Scale), mat, 0);
                ThrownDrawn++;
                if (RingThrown) DrawRing(pos);
                // 19 Nov (design: a speck at his 40 m): a short dust streak behind it so the eye follows the arc, like the rock's trail.
                if (Time.time >= th.NextPuff && FogRenderer.Revealed(cur, pos.x, pos.z))
                {
                    th.NextPuff = Time.time + 0.04f;
                    marks.Spawn(GroundMarks.Kind.Smoke, pos, 0.9f, 2.2f, 0.9f, 0.6f, 0.45f);   // 12:01 run: at 0.55 to 1.2 m it did not show at 40 m
                    TrailPuffs++;
                }
                lastPath = th.Path;
            }
        }

        Material ringMat;
        void DrawRing(Vector3 at)
        {
            if (dotMesh == null) DrawPath(new List<Vector3>());
            ringMat ??= WorldKit.Toon(new Color(1f, 0.15f, 0.1f), null, 0f, new Color(1.5f, 0.2f, 0.1f));
            for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f; Graphics.DrawMesh(dotMesh, Matrix4x4.TRS(at + new Vector3(Mathf.Cos(a) * 1.4f, 0f, Mathf.Sin(a) * 1.4f), Quaternion.identity, Vector3.one * 0.22f), ringMat, 0); }
        }

        void DrawPath(List<Vector3> path)
        {
            if (dotMesh == null) { var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); dotMesh = g.GetComponent<MeshFilter>().sharedMesh; Destroy(g); dotMat = WorldKit.Toon(new Color(1f, 0.85f, 0.2f), null, 0f, new Color(1.2f, 0.9f, 0.2f)); }
            int step = Mathf.Max(1, path.Count / 40);
            for (int i = 0; i < path.Count; i += step) Graphics.DrawMesh(dotMesh, Matrix4x4.TRS(path[i], Quaternion.identity, Vector3.one * 0.18f), dotMat, 0);
        }

        // Where a body on the pile is drawn instead of its sim spot, and how it is tipped. False: drawn as the crowd draws it.
        bool PileShapeAt(int slot, float x, float y, out Vector3 offset, out Quaternion tilt)
        {
            offset = Vector3.zero; tilt = Quaternion.identity;
            if (thrown.TryGetValue(slot, out var th))
            {
                if (InAir(th) || (th.LandedAt < 0f && Time.time - th.At < th.Secs + 1f))
                {
                    // In the air the crowd's own copy is put far under the ground (batch 32: high in the air it was not seen, only its
                    // shadow); DrawThrown draws the body on its arc instead.
                    ThrowShapeCalls++;
                    offset = new Vector3(0f, -500f, 0f);
                    return true;
                }
                float v = Time.time - Mathf.Max(th.LandedAt, th.At + th.Secs);   // the get up from where the drawn flight ended
                if (v < 0.35f) { tilt = Quaternion.Euler(15f * (1f - v / 0.35f), 0f, 0f); return true; }   // lands upright, a short stoop from the impact
                thrown.Remove(slot);
            }
            if (climbs.TryGetValue(slot, out var c))
            {
                float scramble = Mathf.Sin(Time.time * 14f + slot * 1.3f);
                offset = new Vector3(0f, c.Height + (c.Down ? 0f : 0.06f * Mathf.Abs(scramble)), 0f);
                // Leaning into the climb about the body's own sideways axis (the crowd turns it to face its way after this).
                tilt = Quaternion.Euler(c.Tilt + 6f * scramble, 0f, c.Blocked ? 25f * Mathf.Sin(Time.time * 9f + slot) : 0f);
                return true;
            }
            if (ducked.TryGetValue(slot, out var at))
            {
                float k = 1f - Mathf.Clamp01((Time.time - at) / 0.35f);
                // A stoop, not a sink: tipped forward on its feet (22 Nov, the sinking scene: drawn 12 cm down as well, a ducking runner's
                // front went 17 cm into flat ground; the crowd lifts a tipped body by what of it is still under).
                tilt = Quaternion.Euler(18f * k, 0f, 0f);
                return true;
            }
            return false;
        }
    }
}
