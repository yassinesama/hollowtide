using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunEnemyArrows = PerRun(w => { w.enemyArrows.Clear(); w.enemyLoosed.Clear(); w.enemyArrowBatch = null; });

        // 17 Nov, Yassine on the 17:48 build: "the animation of the archer enemy is bugged, I don't see their projectile."
        // The cause: an enemy archer's shot at a unit, a wall piece or a building is a hit at once in the sim (EnemyShot, and
        // FireArrow for the burning one); no sim projectile flies (content gives the bone archer no "shot"), so nothing was ever
        // drawn between bow and target, and the crowd's shoot pose only started on ShotFired, which these shots never raise.
        // Now each EnemyShot starts the crowd archer's shoot pose and flies a drawn arrow from its bow (the baked hand, or the
        // live crossbow's nose) to the target FeelHooks resolved (a unit's chest, a building, a wall piece's nearest point),
        // in a shallow arc at 26 m/s; a fire arrow burns on the way (the fireball and its tail); where it lands a spark, and on
        // a wall or the ground the arrow stays stuck. All arrows in one instanced draw, so 30 archers cost one call.
        struct EnemyArrow { public Vector3 From, To; public float Age, Flight, Size, RuleFrom, RuleTo, Flat; public Vector3 Pos; public bool Fire; public int Target; }
        readonly List<EnemyArrow> enemyArrows = new List<EnemyArrow>();
        readonly List<(int id, int target, Vector3 from, Vector3 to, bool fire)> enemyLoosed = new List<(int, int, Vector3, Vector3, bool)>();
        readonly HashSet<int> fireThisFrame = new HashSet<int>();
        InstancedBatch enemyArrowBatch;
        Quaternion enemyArrowTurn = Quaternion.identity; Vector3 enemyArrowScale = Vector3.one;
        bool enemyArrowsHooked;
        public static int ArrowsSkippedForThrowers;
        const float EnemyArrowSpeed = 18f, EnemyArrowMax = 600;
        public int EnemyArrowsFlying => enemyArrows.Count;   // for the parade's check
        public int EnemyArrowsLoosed { get; private set; }
        public int FireArrowsAtWalls { get; private set; }   // drawn fire arrows whose target is a wall piece (rules 33), for the firewall scene

        void HookEnemyArrows()
        {
            if (enemyArrowsHooked) return;
            enemyArrowsHooked = true;
            // 19 Nov night (Yassine: the catapults "shoot like arrows"): a kind that throws its own projectile (the bone catapult's skull
            // rock, drawn by the shots in its arc) draws no arrow for its EnemyShot.
            FeelHooks.EnemyShot += (id, kind, target, from, to, dmg) => { if (LookTable.Effect(kind, "noArrows") == "true") { ArrowsSkippedForThrowers++; return; } enemyLoosed.Add((id, target, from, to, false)); };
            FeelHooks.FireArrow += (id, target, from, to) => { fireThisFrame.Add(id); enemyLoosed.Add((id, target, from, to, true)); };
        }

        void EnemyArrows(RenderSnapshot cur)
        {
            HookEnemyArrows();
            if (enemyArrowBatch == null)
            {
                // The tower arrow's own look (mesh, material, turn and size), so both read as the same kind of arrow.
                int ai = -1; for (int k = 0; k < runner.Sim.ProjectileNames.Count && ai < 0; k++) if (LookTable.ShotIs(runner.Sim.ProjectileNames[k], "plainArrow")) ai = k;
                var look = ai >= 0 && ai < shots.Looks.Count ? shots.Looks[ai] : null;
                if (look == null || look.Mesh == null) { enemyLoosed.Clear(); fireThisFrame.Clear(); return; }
                enemyArrowBatch = new InstancedBatch(look.Mesh, look.Material, false);
                enemyArrowTurn = look.Turn; enemyArrowScale = look.Scale;
            }
            // This frame's shots: a fire arrow comes as both EnemyShot and FireArrow, drawn once, burning.
            foreach (var l in enemyLoosed)
            {
                if (!l.fire && fireThisFrame.Contains(l.id)) continue;
                if (SimIds.IsEnemy(l.id)) crowd.Shot(SimIds.Slot(l.id));   // the bow's release on a crowd archer
                var from = ShooterMuzzle(l.id, out var m) ? m : l.from;
                bool seen = FogRenderer.Revealed(cur, from.x, from.z) || FogRenderer.Revealed(cur, l.to.x, l.to.z);
                if (!seen || enemyArrows.Count >= EnemyArrowMax) continue;
                float dist = Vector3.Distance(from, l.to);
                // 23 Nov (Yassine, the small blue archers: "it should be small"): the arrow is drawn at its shooter's size share (LookTable.SizeShare,
                // 1 for a kind with no "like"), so a half size archer looses a half size arrow, and a half size flame when it burns.
                // 23 Nov, rules 112 (Yassine: "can you see the arrow going through the map somehow? That's what I don't want"): the arrow
                // flies the rules' own flight (MapView.ShotHeight with the rules' numbers), from the shooter's ground to the mark's, the
                // one the rules check clears the ground; the bow's tip and the drawn mark are eased onto it, all of the gap at each end.
                var arc = ShotArc();
                float flat = Vector2.Distance(new Vector2(l.from.x, l.from.z), new Vector2(l.to.x, l.to.z));
                enemyArrows.Add(new EnemyArrow { From = from, To = l.to, Flight = Mathf.Max(0.08f, dist / EnemyArrowSpeed), Fire = l.fire, Target = l.target, Size = ShooterShare(cur, l.id),
                    RuleFrom = Ground.At(l.from.x, l.from.z) + arc.from, RuleTo = Ground.At(l.to.x, l.to.z) + arc.aim, Flat = flat });
                EnemyArrowsLoosed++;
                if (l.fire && SimIds.IsWall(l.target)) FireArrowsAtWalls++;
            }
            enemyLoosed.Clear(); fireThisFrame.Clear();

            enemyArrowBatch.Clear();
            float simDt = Time.deltaTime * Mathf.Max(0, runner.Speed);
            for (int i = enemyArrows.Count - 1; i >= 0; i--)
            {
                var a = enemyArrows[i];
                a.Age += simDt;
                if (a.Age >= a.Flight)
                {
                    // Landed: a spark on a body or a building; stuck in a wall piece or the ground.
                    marks.Spawn(a.Fire ? GroundMarks.Kind.FireBurst : GroundMarks.Kind.Spark, a.To, (a.Fire ? 0.5f : 0.35f) * a.Size, 0.1f, 0.18f, 0.18f, 0.12f);
                    if (!SimIds.IsUnit(a.Target) && !buildings.Find(a.Target)) StickArrow(a.To.x, a.To.z);
                    enemyArrows.RemoveAt(i);
                    continue;
                }
                enemyArrows[i] = a;
                float u = a.Age / a.Flight;
                var arcN = ShotArc();
                float FlightY(float t) => MapView.ShotHeight(a.RuleFrom, a.RuleTo, a.Flat, arcN.perMetre, arcN.max, t) + (a.From.y - a.RuleFrom) * (1f - t) + (a.To.y - a.RuleTo) * t;
                var pos = Vector3.Lerp(a.From, a.To, u); pos.y = FlightY(u);
                a.Pos = pos; enemyArrows[i] = a;
                LowestArrowClearance = Mathf.Min(LowestArrowClearance, pos.y - Ground.At(pos.x, pos.z));
                var ahead = Vector3.Lerp(a.From, a.To, Mathf.Min(1f, u + 0.02f)); ahead.y = FlightY(Mathf.Min(1f, u + 0.02f));
                var behind = Vector3.Lerp(a.From, a.To, Mathf.Max(0f, u - 0.02f)); behind.y = FlightY(Mathf.Max(0f, u - 0.02f));
                var along = ahead - behind;
                if (along.sqrMagnitude < 1e-6f) along = Vector3.forward;
                along.Normalize();
                enemyArrowBatch.Add(Matrix4x4.TRS(pos, Quaternion.LookRotation(along) * enemyArrowTurn, enemyArrowScale * a.Size));
                if (a.Fire)
                {
                    float fb = 0.35f * a.Size;
                    marks.Now(GroundMarks.Kind.Fireball, pos - Vector3.up * fb * 0.5f, fb);
                    for (int b = 1; b <= 4; b++) { float k2 = 1f - b / 5f; marks.Now(GroundMarks.Kind.FireTail, pos - along * (fb * 0.45f * b) - Vector3.up * fb * 0.5f * k2, fb * (0.25f + 0.7f * k2), k2); }
                }
            }
            enemyArrowBatch.Draw();
        }

        // The rules' arrow flight numbers (RealSim.EnemyShotArc).
        (float from, float aim, float perMetre, float max) ShotArc() => runner.Sim is RealSim rs ? rs.EnemyShotArc : default;   // no rules: a straight line, numbers kept in the rules only

        // The shooter's size share (its kind's look), 1 for anything that is not a known enemy.
        float ShooterShare(RenderSnapshot cur, int id)
        {
            if (!SimIds.IsEnemy(id)) return 1f;
            int s = SimIds.Slot(id);
            if (s < 0 || s >= cur.Enemies.High) return 1f;
            int kind = cur.Enemies.Kind[s];
            return kind >= 0 && kind < runner.Sim.EnemyNames.Count ? LookTable.SizeShare(runner.Sim.EnemyNames[kind]) : 1f;
        }

        // The size of the last arrow loosed, for the proof scene (0 before any).
        public float LastEnemyArrowSize => enemyArrows.Count > 0 ? enemyArrows[enemyArrows.Count - 1].Size : 0f;
        // The least height over the ground any drawn enemy arrow has had since a proof scene set it to a big number (the cliff scene).
        public float LowestArrowClearance = float.MaxValue;
        public float LastEnemyArrowDone => enemyArrows.Count > 0 ? enemyArrows[enemyArrows.Count - 1].Age / enemyArrows[enemyArrows.Count - 1].Flight : 0f;   // 0 at the bow, 1 at the mark
        public Vector3 LastEnemyArrowAt => enemyArrows.Count > 0 ? enemyArrows[enemyArrows.Count - 1].Pos : Vector3.zero;
    }
}
