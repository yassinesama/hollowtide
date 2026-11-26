using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 22 Nov (card necro-meteor, docs/DESIGN.md): a shot that grows over what throws it during its wind-up. An enemy's look row names
    // the shot its wind-up grows ("windupShot"); that shot's row says how ("grows"). While the enemy's Charge01 (the rules' wind-up,
    // 0 to 1, rules 98) climbs, the shot's model is drawn over it in its parts: every part but the core flies in from a ring around the
    // thrower with a swirl and settles where it sits on the finished ball; then the core comes in and swells; the whole glows more and
    // more. When it is thrown the flying shot leaves from that ball (ShooterMuzzle), and a row with "debris" throws the same parts out
    // burning where it lands. No kind is named here: a second grown shot is a second row.
    public sealed partial class WorldGame
    {
        static readonly bool newRunWindup = PerRun(w => { w.windupShotOf = null; w.balls.Clear(); w.debris.Clear(); w.windupSpots.Clear(); w.windupSeen.Clear(); });

        // One grown shot's parts, read once from its model: each part's mesh and where it sits in the finished ball.
        sealed class GrownShot
        {
            public readonly List<(Mesh mesh, Matrix4x4 at)> Pieces = new List<(Mesh, Matrix4x4)>();
            public Mesh Core; public Matrix4x4 CoreAt = Matrix4x4.identity;
            public Material Material;
            public float Ring = 1.7f, Swirl = 0.25f, StonesUntil = 0.7f, CoreFrom = 0.7f, CoreStart = 0.7f, Height = 3.7f, Ahead = 0.2f, GlowBase = 0.2f, GlowTimes = 5f, GlowFloor, Size = 1f;
            public Color GlowColour = Color.white;
        }
        readonly Dictionary<string, GrownShot> grownShots = new Dictionary<string, GrownShot>();
        string[] windupShotOf;   // per enemy kind of this run: the shot its wind-up grows, null for none
        MaterialPropertyBlock glowBlockMade;
        MaterialPropertyBlock glowBlock => glowBlockMade ??= new MaterialPropertyBlock();   // made on first use: Unity refuses one made while a MonoBehaviour is being constructed (health B1k)
        // Where each thrower's ball was last drawn, and when, so the flying shot leaves from it.
        readonly Dictionary<int, (Vector3 at, float time)> balls = new Dictionary<int, (Vector3, float)>();
        public static int WindupsDrawn, DebrisThrown, WindupCirclesDrawn;   // checks
        // 26 Nov (card meteor-circle): where each winding-up enemy's shot will land, from its AttackWindup event (Pos), kept until the wind-up ends.
        readonly Dictionary<int, Vector2> windupSpots = new Dictionary<int, Vector2>();
        readonly HashSet<int> windupSeen = new HashSet<int>();
        void NoteWindupSpot(int enemyId, float x, float y) => windupSpots[enemyId] = new Vector2(x, y);

        sealed class Piece { public Mesh Mesh; public Material Material; public Vector3 At, Fly, Spin; public Quaternion Turn, Rest; public float Start, Size, Glow; public bool Down, HasRest; }
        readonly List<Piece> debris = new List<Piece>();
        const float DebrisSeconds = 1.6f;

        string WindupShot(int kind)
        {
            var names = runner.Sim.EnemyNames;
            if (windupShotOf == null || windupShotOf.Length != names.Count)
            {
                windupShotOf = new string[names.Count];
                for (int i = 0; i < names.Count; i++) windupShotOf[i] = LookTable.S(LookTable.Row(names[i]), "windupShot");
            }
            return kind >= 0 && kind < windupShotOf.Length ? windupShotOf[kind] : null;
        }

        // The parts of a shot's model and its row's "grows" block; null when its model has none.
        GrownShot Grown(string shot)
        {
            if (grownShots.TryGetValue(shot, out var g)) return g;
            grownShots[shot] = g = null;
            var row = LookTable.Shot(shot);
            GameObject model = null;
            foreach (var file in LookTable.ShotModels(shot)) if ((model = ArtTable.Model(file)) != null) break;
            if (model == null) { StandIns.Add("grown shot " + shot + " (no model)"); return null; }
            g = new GrownShot();
            var grows = LookTable.Block(row, "grows");
            string core = LookTable.S(grows, "core") ?? "core";
            g.Ring = LookTable.F(grows, "ring", g.Ring); g.Swirl = LookTable.F(grows, "swirl", g.Swirl);
            g.StonesUntil = LookTable.F(grows, "piecesUntil", g.StonesUntil); g.CoreFrom = LookTable.F(grows, "coreFrom", g.CoreFrom);
            g.CoreStart = LookTable.F(grows, "coreStart", g.CoreStart); g.Height = LookTable.F(grows, "height", g.Height);
            g.Ahead = LookTable.F(grows, "ahead", g.Ahead); g.Size = LookTable.F(grows, "size", g.Size);
            if (LookTable.Pair(grows, "glow", out float gb, out float gt)) { g.GlowBase = gb; g.GlowTimes = gt; }
            g.GlowColour = LookTable.Colour(grows, "glowColour", Color.white);
            g.GlowFloor = LookTable.F(grows, "glowFloor", 0f);   // the least glow once it grows, so the cracks read hot by day too
            var root = model.transform.worldToLocalMatrix;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var at = root * mf.transform.localToWorldMatrix;
                if (g.Material == null && mf.TryGetComponent<MeshRenderer>(out var mr) && mr.sharedMaterial != null) g.Material = mr.sharedMaterial;
                if (mf.name == core || mf.transform.parent?.name == core) { g.Core = mf.sharedMesh; g.CoreAt = at; }
                else g.Pieces.Add((mf.sharedMesh, at));
            }
            if (g.Material == null) g.Material = WorldKit.Toon(LookTable.ShotColour(shot), null, 2f);
            return grownShots[shot] = g;
        }

        // Every thrower winding up a grown shot, its ball drawn at this moment of the wind-up; then the debris in the air.
        void ShowWindups(RenderSnapshot prev, RenderSnapshot cur, float a)
        {
            var en = cur.Enemies;
            windupSeen.Clear();
            if (en.Charge01 != null)
                for (int slot = 0; slot < en.High; slot++)
                {
                    if (!en.Alive[slot] || en.Charge01[slot] <= 0f) continue;
                    string shot = WindupShot(en.Kind[slot]);
                    if (shot == null) continue;
                    var g = Grown(shot);
                    if (g == null) continue;
                    WorldKit.Between(prev.Enemies, en, slot, a, out float x, out float y, out float face);
                    if (!FogRenderer.Revealed(cur, x, y)) continue;
                    var turn = WorldKit.Facing(face);
                    var feet = WorldKit.ToWorld(x, y);
                    var centre = feet + Vector3.up * g.Height + turn * Vector3.forward * g.Ahead;
                    DrawGrowing(g, slot, en.Charge01[slot], feet, centre, turn);
                    ShowWindupCircle(cur, shot, SimIds.Enemy(slot, en.Generation[slot]), en.Charge01[slot], en.Blast[slot]);
                    balls[SimIds.Enemy(slot, en.Generation[slot])] = (centre, Time.time);
                    WindupsDrawn++;
                }
            DropGone(windupSpots, windupSeen);
            ShowDebris();
        }

        // A red circle on the ground where the grown shot will land, as wide as its blast (the snapshot's Enemies.Blast, the rules' own radius),
        // there from the start of the wind-up and clearer as it climbs. A shot's "grows" block asks for it with "circle" (and "circleAlpha").
        void ShowWindupCircle(RenderSnapshot cur, string shot, int enemyId, float charge, float blast)
        {
            var grows = LookTable.Block(LookTable.Shot(shot), "grows");
            if (!LookTable.Is(grows, "circle") || blast <= 0f || marks == null) return;
            windupSeen.Add(enemyId);
            if (!windupSpots.TryGetValue(enemyId, out var spot) || !FogRenderer.Revealed(cur, spot.x, spot.y)) return;
            float alpha = LookTable.F(grows, "circleAlpha", 0.9f) * Mathf.Lerp(0.5f, 1f, charge);
            marks.Now(GroundMarks.Kind.WarnRing, WorldKit.ToWorld(spot.x, spot.y) + Vector3.up * 0.05f, 2f * blast / GroundMarks.WarnEdge, alpha);
            WindupCirclesDrawn++;
        }

        void DrawGrowing(GrownShot g, int slot, float grown, Vector3 feet, Vector3 centre, Quaternion turn)
        {
            float glow = Mathf.Max(g.GlowFloor, g.GlowBase + g.GlowTimes * grown * grown);
            glowBlock.Clear();
            glowBlock.SetColor("_EmissionColor", g.GlowColour * glow);
            glowBlock.SetColor("emissiveFactor", g.GlowColour * glow);
            // The ball turns slowly as it builds, so it reads as alive.
            var ball = Matrix4x4.TRS(centre, turn * Quaternion.Euler(0f, Time.time * 35f, 0f), Vector3.one * g.Size);
            float settle = Mathf.Clamp01(grown / Mathf.Max(0.01f, g.StonesUntil));
            float e = settle * settle * (3f - 2f * settle);
            for (int i = 0; i < g.Pieces.Count; i++)
            {
                var (mesh, at) = g.Pieces[i];
                var home = ball * at;
                Vector3 to = home.GetColumn(3);
                // From a ring around the thrower at chest height, turned a little more each moment (the swirl), to its place on the ball.
                float angle = (i / (float)g.Pieces.Count + slot * 0.137f) * Mathf.PI * 2f + g.Swirl * Mathf.PI * 2f * e;
                var from = feet + Vector3.up * 1.1f + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * g.Ring;
                var p = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.4f;
                float size = Mathf.Clamp01(settle * 4f);   // they come up out of nothing over the first quarter of their way
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(p, home.rotation, home.lossyScale * size), g.Material, 0, null, 0, glowBlock);
            }
            if (g.Core != null && grown >= g.CoreFrom)
            {
                float k = Mathf.Clamp01((grown - g.CoreFrom) / Mathf.Max(0.01f, 1f - g.CoreFrom));
                var core = ball * g.CoreAt;
                Graphics.DrawMesh(g.Core, Matrix4x4.TRS(core.GetColumn(3), core.rotation, core.lossyScale * Mathf.Lerp(g.CoreStart, 1f, k)), g.Material, 0, null, 0, glowBlock);
            }
            // Sparks drift off it once it burns.
            if (grown > 0.4f && marks != null && Random.value < Time.deltaTime * 6f * grown)
                marks.Spawn(GroundMarks.Kind.Smoke, centre + Random.insideUnitSphere * 0.5f, 0.15f, 0.4f, 0.6f, 1f, 0.6f, Vector3.up * 0.6f, 0.5f);
        }

        // The ball a thrower holds now (drawn this moment or a breath ago): where its flying shot leaves from.
        bool WindupBall(int source, out Vector3 at)
        {
            at = default;
            if (!balls.TryGetValue(source, out var b) || Time.time - b.time > 0.5f) return false;
            at = b.at;
            return true;
        }

        // A grown shot comes down: its parts thrown out from where it lands, burning, then falling and going out.
        void ThrowDebris(string shot, Vector3 ground, float radius)
        {
            var g = Grown(shot);
            if (g == null) return;
            // 26 Nov (meteor-impact-look): a "debrisModel" on the blast block is art's own chunks, each thrown to the place the file rests it.
            var chunks = LookTable.S(LookTable.Block(LookTable.Shot(shot), "blast"), "debrisModel") is string dm ? ArtTable.Model(dm) : null;
            if (chunks != null) { ThrowChunks(g, chunks, ground); return; }
            var all = new List<(Mesh mesh, Matrix4x4 at)>(g.Pieces);
            if (g.Core != null) all.Add((g.Core, g.CoreAt));
            float reach = Mathf.Max(1.5f, radius);
            foreach (var (mesh, at) in all)
            {
                var out2 = Random.insideUnitCircle.normalized;
                var fly = new Vector3(out2.x, 0f, out2.y) * reach * Random.Range(0.9f, 1.6f) + Vector3.up * Random.Range(3.5f, 6f);
                debris.Add(new Piece
                {
                    Mesh = mesh, Material = g.Material, At = ground + Vector3.up * 0.6f, Fly = fly, Turn = at.rotation,
                    Spin = Random.insideUnitSphere * 540f, Start = Time.time, Size = at.lossyScale.x * g.Size * (mesh == g.Core ? 0.5f : 1f), Glow = g.GlowBase + g.GlowTimes,
                });
                DebrisThrown++;
            }
        }

        // Art's chunks: each starts at the impact and flies in an arc that comes down on the spot its node holds in the file (metres from the
        // impact point), settling at the angle the file gives it; burning while it flies as the other debris does.
        void ThrowChunks(GrownShot g, GameObject chunks, Vector3 ground)
        {
            var root = chunks.transform.worldToLocalMatrix;
            const float gravity = 14f, startUp = 0.6f;
            foreach (var mf in chunks.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var at = root * mf.transform.localToWorldMatrix;
                var rest = ground + (Vector3)at.GetColumn(3);
                float vy = Random.Range(5f, 7f);
                float flight = (vy + Mathf.Sqrt(vy * vy + 2f * gravity * startUp)) / gravity;   // up and down onto its resting height
                var start = ground + Vector3.up * startUp;
                var mat = mf.TryGetComponent<MeshRenderer>(out var mr) && mr.sharedMaterial != null ? mr.sharedMaterial : g.Material;
                debris.Add(new Piece
                {
                    Mesh = mf.sharedMesh, Material = mat, At = start, Turn = Random.rotation, Rest = at.rotation, HasRest = true,
                    Fly = new Vector3((rest.x - start.x) / flight, vy, (rest.z - start.z) / flight),
                    Spin = Random.insideUnitSphere * 360f, Start = Time.time, Size = at.lossyScale.x, Glow = g.GlowBase + g.GlowTimes,
                });
                DebrisThrown++;
            }
        }

        void ShowDebris()
        {
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var p = debris[i];
                float t = Time.time - p.Start;
                if (t > DebrisSeconds) { debris.RemoveAt(i); continue; }
                float dt = Time.deltaTime;
                if (!p.Down)
                {
                    p.Fly += Vector3.down * 14f * dt;
                    p.At += p.Fly * dt;
                    p.Turn = Quaternion.Euler(p.Spin * dt) * p.Turn;
                    float floor = Ground.At(p.At.x, p.At.z);
                    if (p.At.y <= floor) { p.At.y = floor; p.Down = true; if (p.HasRest) p.Turn = p.Rest; if (marks != null) marks.Spawn(GroundMarks.Kind.Smoke, p.At, 0.2f, 0.7f, 0.8f, 1f, 0.6f, Vector3.up * 0.4f, 0.6f); }
                    else if (marks != null && Random.value < dt * 10f) marks.Spawn(GroundMarks.Kind.Smoke, p.At, 0.12f, 0.35f, 0.5f, 1f, 0.6f, Vector3.up * 0.3f, 0.4f);
                }
                // Burning bright while it flies, going dark and small as it lies.
                float k = Mathf.Clamp01(1f - t / DebrisSeconds);
                glowBlock.Clear();
                glowBlock.SetColor("_EmissionColor", Color.white * p.Glow * k * k);
                glowBlock.SetColor("emissiveFactor", Color.white * p.Glow * k * k);
                Graphics.DrawMesh(p.Mesh, Matrix4x4.TRS(p.At, p.Turn, Vector3.one * p.Size * Mathf.Lerp(0.4f, 1f, Mathf.Sqrt(k))), p.Material, 0, null, 0, glowBlock);
            }
        }
    }
}
