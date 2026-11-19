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

        // How tall a wall piece is drawn, by its kind (feel's models; the Ironbound now 2.35 m at its merlons).
        static float WallTopOf(string kind) => kind == null ? 1.8f : kind.Contains("reinforced") ? 2.35f : kind.Contains("stone") ? 1.45f : kind.Contains("plank") ? 1.7f : 1.85f;

        void PileEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (!SimIds.IsEnemy(e.Id) && e.Type != 76) return;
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

        // 19 Nov night (sim rules 68, Yassine: the skeleton catapult throws whole runners): Loaded (80: Other the runner, Amount the
        // flight seconds) starts a runner's flight; the sim moves it in a straight line, drawn here on a high arc (the shared lob, about
        // a third of the distance high) tumbling head over heels; ThrownLanded (81) ends it with dust, a small shake and a short tumble.
        sealed class Throw { public float At, Secs, High; public float LandedAt = -1f; }
        readonly Dictionary<int, Throw> thrown = new Dictionary<int, Throw>();
        public static int RunnersThrown, RunnersLanded, ThrowShapeCalls;   // checks; ThrowShapeCalls: frames a flying runner was drawn on its arc
        public static int LastThrownSlot = -1;
        void ThrowEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type == 80 && SimIds.IsEnemy(e.Other))
            {
                int s = SimIds.Slot(e.Other);
                float dist = 10f;
                if (s >= 0 && s < cur.Enemies.High) dist = Vector2.Distance(new Vector2(cur.Enemies.X[s], cur.Enemies.Y[s]), new Vector2(e.X, e.Y));
                thrown[s] = new Throw { At = Time.time, Secs = Mathf.Max(0.3f, e.Amount), High = Mathf.Clamp(dist * 0.2f, 1.5f, 5f) };   // batch 33: up to 9 m it flew over a close camera, only its shadow in frame
                RunnersThrown++; LastThrownSlot = s;
                CrowdRenderer.PileShape = PileShapeAt;
            }
            else if (e.Type == 81 && SimIds.IsEnemy(e.Id))
            {
                int s = SimIds.Slot(e.Id);
                if (thrown.TryGetValue(s, out var t)) t.LandedAt = Time.time; else thrown[s] = new Throw { At = Time.time - 1f, Secs = 1f, LandedAt = Time.time };
                RunnersLanded++;
                var at = WorldKit.ToWorld(e.X, e.Y, 0.1f);
                if (FogRenderer.Revealed(cur, e.X, e.Y)) { marks.Spawn(GroundMarks.Kind.DustRing, at, 0.6f, 2.2f, 0.7f, 0.5f, 0.4f); dusts?.Spawn(at); }
                ShakeAt(at, 0.1f, 0.25f);
            }
        }

        // The runner's own body on its arc, every frame of its flight: leaves the cup (2.5 m up), rises about a third of the way's length
        // and comes down, tumbling head over heels. One plain draw per flying body.
        public static int ThrownDrawn;   // checks: frames a flying body was drawn
        readonly Dictionary<int, Material> thrownMats = new Dictionary<int, Material>();
        void DrawThrown(RenderSnapshot cur)
        {
            if (thrown.Count == 0 || crowd == null) return;
            var en = cur.Enemies;
            foreach (var kv in thrown)
            {
                var th = kv.Value; int s = kv.Key;
                if (th.LandedAt >= 0f || s < 0 || s >= en.High || !en.Alive[s]) continue;
                int kind = en.Kind[s];
                if (kind < 0 || kind >= crowd.Looks.Count) continue;
                var look = crowd.Looks[kind];
                Mesh mesh = null;
                for (int i = 0; i < look.Meshes.Length && mesh == null; i++) mesh = look.Meshes[i];
                if (mesh == null) continue;
                // A plain toon material with the body's own texture: the crowd's material wants per-instance data a single draw lacks.
                if (!thrownMats.TryGetValue(kind, out var mat)) thrownMats[kind] = mat = WorldKit.Toon(look.SourceTint, look.SourceTex, 0f);
                float u = Mathf.Clamp01((Time.time - th.At) / th.Secs);
                var pos = WorldKit.ToWorld(en.X[s], en.Y[s]) + Vector3.up * (2.5f * (1f - u) + th.High * 4f * u * (1f - u));
                var rot = WorldKit.Facing(en.Facing[s]) * Quaternion.Euler(u * 720f, 0f, 25f * Mathf.Sin(u * 20f));
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(pos, rot, Vector3.one * look.Scale), mat, 0);
                ThrownDrawn++;
            }
        }

        // Where a body on the pile is drawn instead of its sim spot, and how it is tipped. False: drawn as the crowd draws it.
        bool PileShapeAt(int slot, float x, float y, out Vector3 offset, out Quaternion tilt)
        {
            offset = Vector3.zero; tilt = Quaternion.identity;
            if (thrown.TryGetValue(slot, out var th))
            {
                if (th.LandedAt < 0f)
                {
                    // In the air the crowd's own copy is put far under the ground (batch 32: high in the air it was not seen, only its
                    // shadow); DrawThrown draws the body on its arc instead.
                    ThrowShapeCalls++;
                    offset = new Vector3(0f, -500f, 0f);
                    return true;
                }
                float v = Time.time - th.LandedAt;
                if (v < 0.6f) { tilt = Quaternion.Euler(80f * (1f - v / 0.6f), 0f, 0f); return true; }   // lands on its back, gets up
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
                offset = new Vector3(0f, -0.12f * k, 0f);
                tilt = Quaternion.Euler(18f * k, 0f, 0f);
                return true;
            }
            return false;
        }
    }
}
