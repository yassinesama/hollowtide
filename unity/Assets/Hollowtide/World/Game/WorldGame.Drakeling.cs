using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov: the posed flyers, drawn from feel's pose tables (pose_check: part axes, within 2 cm), the crowd stand-in skipped for them.
    // - bone_drakeling (feel aeb42215): a small flying bone dragon, 3 m up, one wing beat in 0.9 s.
    // - bat (feel c9838031, Yassine: the bats were still the hooded stand-in): 2.2 m up as the stand-in was, one beat in 0.42 s.
    // Flying: the table's fly_* poses over one beat with a small rise. An attack (AttackWindup) runs feel's order with the table's
    // timings: hovers, dives (dropping toward what it bites), bites, back to flying. Glow parts lit blue.
    public sealed partial class WorldGame
    {
        sealed class FlyerSpec { public string Kind; public float Height, Beat, Drop, Hover, Dive, Bite, Back; }
        static readonly FlyerSpec[] FlyerSpecs =
        {
            new FlyerSpec { Kind = "bone_drakeling", Height = 3f, Beat = 0.9f, Drop = 1.6f, Hover = 0.3f, Dive = 0.35f, Bite = 0.12f, Back = 0.3f },
            new FlyerSpec { Kind = "bat", Height = 2.2f, Beat = 0.42f, Drop = 1.2f, Hover = 0.25f, Dive = 0.3f, Bite = 0.1f, Back = 0.25f },
        };
        sealed class FlyerKind { public FlyerSpec Spec; public int Kind; public PosedLook Look; public string[] Fly; public Material Body, Glow; public readonly Dictionary<int, Drake> Drawn = new Dictionary<int, Drake>(); }
        sealed class Drake { public PosedLook.Body Body; public float Phase, AttackAt = -1f; public bool Seen; }
        List<FlyerKind> flyerKinds;
        public int DrakelingsDrawn => flyerKinds?.FirstOrDefault(f => f.Spec.Kind == "bone_drakeling")?.Drawn.Count ?? 0;
        public int PosedBatsDrawn => flyerKinds?.FirstOrDefault(f => f.Spec.Kind == "bat")?.Drawn.Count ?? 0;
        public static int DrakelingAttacks, FlyerAttacks;
        public static float MostPosedRockLift;   // checks: the most a posed flyer was lifted over a rock
        public static readonly HashSet<string> PosedFlyerKinds = new HashSet<string>();   // checks: kinds drawn here, not by the crowd

        // 19 Nov (the bodies scene: the bat, the bone giant, the ram carrier and the catapult had no body box: not clickable, bar at a guess):
        // every posed body answers the click pick with its model's bounds while it is shown.
        System.Func<int, Bounds?> posedPicks;
        void PosedPicksOn()
        {
            if (posedPicks != null) return;
            posedPicks = PosedBox;
            BodyPicks.Enemy.Add(posedPicks);
        }
        void PosedPicksOff() { if (posedPicks != null) BodyPicks.Enemy.Remove(posedPicks); }
        Bounds? PosedBox(int slot)
        {
            GameObject root = null;
            if (cats.TryGetValue(slot, out var c)) root = c.Body.Root;
            else if (giants.TryGetValue(slot, out var g)) root = g.Body.Root;
            else if (rams.TryGetValue(slot, out var r)) root = r.Body.Root;
            else if (clogs.TryGetValue(slot, out var cl)) root = cl.Body.Root;
            else if (flyerKinds != null) foreach (var f in flyerKinds) if (f.Drawn.TryGetValue(slot, out var d)) { root = d.Body.Root; break; }
            if (root == null || !root.activeInHierarchy) return null;
            return BodyPicks.Of(root.transform);
        }

        List<FlyerKind> Flyers()
        {
            if (flyerKinds != null) return flyerKinds;
            flyerKinds = new List<FlyerKind>();
            var names = runner.Sim.EnemyNames;
            foreach (var spec in FlyerSpecs)
            {
                int kind = -1;
                for (int i = 0; i < names.Count; i++) if (names[i] == spec.Kind) kind = i;
                if (kind < 0) continue;
                var look = PosedLook.Load(spec.Kind);
                if (look == null) continue;
                var fly = look.Poses.Where(p => p.StartsWith("fly_")).OrderBy(p => float.Parse(p.Substring(4), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if (fly.Length == 0) continue;
                var f = new FlyerKind { Spec = spec, Kind = kind, Look = look, Fly = fly, Body = new Material(CreatureLook.FlippedPalette()), Glow = WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f)) };
                if (crowd != null) { crowd.SkipKinds ??= new HashSet<int>(); crowd.SkipKinds.Add(kind); }
                PosedFlyerKinds.Add(spec.Kind);
                flyerKinds.Add(f);
            }
            return flyerKinds;
        }

        void DrakelingEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type != EventTypes.AttackWindup || !SimIds.IsEnemy(e.Id)) return;
            int s = SimIds.Slot(e.Id);
            foreach (var f in Flyers())
                if (f.Drawn.TryGetValue(s, out var d)) { d.AttackAt = Time.time; FlyerAttacks++; if (f.Spec.Kind == "bone_drakeling") DrakelingAttacks++; }
        }

        void ShowDrakelings(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            PosedPicksOn();
            var list = Flyers();
            if (list.Count == 0) return;
            var en = cur.Enemies;
            float t = Time.time;
            foreach (var f in list)
            {
                var sp = f.Spec;
                foreach (var d in f.Drawn.Values) d.Seen = false;
                for (int s = 0; s < en.High; s++)
                {
                    if (!en.Alive[s] || en.Kind[s] != f.Kind) continue;
                    if (!f.Drawn.TryGetValue(s, out var d)) { d = new Drake { Body = f.Look.Make(transform, f.Body, f.Glow), Phase = (s * 0.37f) % 1f }; f.Drawn[s] = d; }
                    d.Seen = true;
                    float x = en.X[s], y = en.Y[s];
                    if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                    d.Phase = (d.Phase + Time.deltaTime / sp.Beat) % 1f;
                    string a, b; float k; float drop = 0f;
                    float v = d.AttackAt >= 0f ? t - d.AttackAt : 99f;
                    float h1 = sp.Hover, d1 = h1 + sp.Dive, b1 = d1 + sp.Bite, e1 = b1 + sp.Back;
                    if (v < h1) { a = f.Fly[0]; b = "attack_hovers"; k = v / h1; }
                    else if (v < d1) { a = "attack_hovers"; b = "attack_dives"; k = (v - h1) / sp.Dive; drop = k; }
                    else if (v < b1) { a = "attack_dives"; b = "attack_bites"; k = (v - d1) / sp.Bite; drop = 1f; }
                    else if (v < e1) { a = "attack_bites"; b = f.Fly[0]; k = (v - b1) / sp.Back; drop = 1f - k; }
                    else
                    {
                        d.AttackAt = -1f;
                        float fp = d.Phase * f.Fly.Length; int i0 = Mathf.FloorToInt(fp) % f.Fly.Length;
                        a = f.Fly[i0]; b = f.Fly[(i0 + 1) % f.Fly.Length]; k = fp - Mathf.Floor(fp);
                    }
                    float h = sp.Height + 0.1f * Mathf.Sin(d.Phase * Mathf.PI * 2f) - sp.Drop * drop;
                    // Over the drawn rocks as the crowd's flyers are (barshots 12:59: posed bats were never lifted over the ridge).
                    var at = WorldKit.ToWorld(x, y, h);
                    float rock = RockTopAt(at.x, at.z);
                    if (rock > 0f && at.y < rock + 0.8f) { float lift = rock + 0.8f - at.y; at.y += lift; if (lift > MostPosedRockLift) MostPosedRockLift = lift; }
                    d.Body.Root.transform.SetPositionAndRotation(at, WorldKit.Facing(en.Facing[s]));
                    d.Body.Root.transform.position += d.Body.Root.transform.rotation * f.Look.TableOffset;
                    d.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
                    f.Look.Pose(d.Body, a, b, k);
                }
                List<int> gone = null;
                foreach (var kv in f.Drawn) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
                if (gone != null) foreach (var s in gone) { Destroy(f.Drawn[s].Body.Root); f.Drawn.Remove(s); }
            }
        }
    }
}
