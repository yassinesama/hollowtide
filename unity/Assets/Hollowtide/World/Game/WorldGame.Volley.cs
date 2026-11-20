using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunVolley = PerRun(w => { w.volleyTowers.Clear(); w.volleyFlying.Clear(); w.volleyPool.Clear(); w.volleyKind = w.volleyProjectile = w.stoneVolleyProjectile = -2; w.volleyBox = null; });

        // 17 Nov, the volley tower (feel's Art/Feel/wood-set/volley_tower.glb, content's "volley_tower" with its own "volley" shot):
        // the sim flies one splash shot, hidden (ShotLook "volley"); the world draws twelve arrows instead. While the tower is
        // loaded (snapshot reload 1 and ammo in it) its drawn strings and its twelve arrows show; after the shot the loose
        // strings show and the arrows hide, until the reload is done. At the sim's ShotLanding the twelve leave the rack's
        // 4 by 3 spots along the rack's own forward (0, 0.67, 0.74), curve down and land spread inside the landing circle at
        // the sim's flight time, stay stuck a moment and go. Feel eases the swivel, release bar and winch on VolleyLoosed.
        const int VolleyCount = 12;
        const float VolleyStuck = 0.6f;
        static readonly Vector3 RackForward = new Vector3(0f, 0.67f, 0.74f).normalized;
        static readonly float[] VolleyCols = { -0.45f, -0.15f, 0.15f, 0.45f };
        static readonly float[] VolleyRows = { -0.16f, 0f, 0.16f };

        sealed class VolleyTower { public Transform Root, Rack, Drawn, Loose, Arrows; public int Id; }
        struct VolleyArrow { public Transform T; public Vector3 From, Mid, To; public float Age, Flight, Delay, Stuck; public int Tower; public bool Last; public string Model; }
        readonly Dictionary<int, VolleyTower> volleyTowers = new Dictionary<int, VolleyTower>();
        readonly List<VolleyArrow> volleyFlying = new List<VolleyArrow>();
        // 18 Nov (feel 46e8e0b2): one arrow model per ammo (Art/Feel/missiles/volley, stoneVolley), pooled per model.
        readonly Dictionary<string, Stack<Transform>> volleyPool = new Dictionary<string, Stack<Transform>>();
        int stoneVolleyProjectile = -2;
        readonly HashSet<int> volleySeen = new HashSet<int>();
        readonly List<int> volleyGone = new List<int>();
        Transform volleyBox;
        int volleyKind = -2, volleyProjectile = -2;
        public int VolleysLoosed { get; private set; }   // for the parade's check
        public int VolleyArrowsFlying => volleyFlying.Count;

        void Volleys(RenderSnapshot cur)
        {
            if (volleyKind == -2) volleyKind = IndexOf(runner.Sim.BuildingNames, LookTable.BuildingWith("crew", "volley"));
            if (volleyProjectile == -2) { volleyProjectile = IndexOf(runner.Sim.ProjectileNames, "volley"); stoneVolleyProjectile = IndexOf(runner.Sim.ProjectileNames, "stoneVolley"); }
            if (volleyKind < 0) return;
            // The towers: parts found once, the strings and arrows swapped by whether it is loaded.
            volleySeen.Clear();
            for (int i = 0; i < cur.BuildingCount; i++)
            {
                if (cur.BuildingKind[i] != volleyKind || cur.BuildingWrecked[i]) continue;
                int id = cur.BuildingId[i];
                var root = buildings.Find(id);
                if (root == null) continue;
                volleySeen.Add(id);
                if (!volleyTowers.TryGetValue(id, out var v) || v.Root != root)
                    volleyTowers[id] = v = new VolleyTower { Id = id, Root = root, Rack = Deepest(root, "volley_tower_rack"), Drawn = Deepest(root, "volley_tower_strings_drawn"),
                        Loose = Deepest(root, "volley_tower_strings_loose"), Arrows = Deepest(root, "volley_tower_arrows") };
                bool loaded = !cur.BuildingRising[i] && cur.BuildingReload[i] >= 0.999f && cur.BuildingAmmoFraction[i] > 0f;
                Show(v.Drawn, loaded); Show(v.Loose, !loaded); Show(v.Arrows, loaded);
            }
            volleyGone.Clear();
            foreach (var id in volleyTowers.Keys) if (!volleySeen.Contains(id)) volleyGone.Add(id);
            foreach (var id in volleyGone) volleyTowers.Remove(id);

            // A volley leaves: twelve arrows from the rack to the landing circle.
            foreach (var e in runner.Events)
            {
                if (e.Type != Hollowtide.Core.CoreEvents.ShotLanding || e.Kind < 0 || (e.Kind != volleyProjectile && e.Kind != stoneVolleyProjectile)) continue;
                if (!volleyTowers.TryGetValue(e.Id, out var v)) continue;
                var land = WorldKit.ToWorld(e.X, e.Y);
                float flight = Mathf.Max(0.3f, e.Other / 1000f);
                LooseVolley(v, land, e.Amount, flight, VolleyModel(runner.Sim.ProjectileNames[e.Kind]));
                VolleysLoosed++;
                FeelHooks.RaiseVolleyLoosed(v.Id, land, e.Amount, flight / Mathf.Max(1, runner.Speed));
            }

            // The flights, in game time (paused holds them, x3 runs them faster); the stuck time in real time.
            float dt = Time.deltaTime, simDt = dt * Mathf.Max(0, runner.Speed);
            for (int i = volleyFlying.Count - 1; i >= 0; i--)
            {
                var a = volleyFlying[i];
                if (a.Stuck > 0f || a.Age >= a.Flight + a.Delay)
                {
                    if (a.Stuck == 0f && a.Last) FeelHooks.RaiseVolleyLanded(a.Tower, a.To);
                    a.Stuck += dt;
                    a.Age = a.Flight + a.Delay;
                    if (a.Stuck >= VolleyStuck) { a.T.gameObject.SetActive(false); PoolOf(a.Model).Push(a.T); volleyFlying.RemoveAt(i); continue; }
                }
                else a.Age += simDt;
                float u = Mathf.Clamp01((a.Age - a.Delay) / a.Flight);
                a.T.gameObject.SetActive(a.Age >= a.Delay);
                var p = Bezier(a.From, a.Mid, a.To, u);
                var d = 2f * (1f - u) * (a.Mid - a.From) + 2f * u * (a.To - a.Mid);
                a.T.position = p;
                if (d.sqrMagnitude > 1e-6f) a.T.rotation = Quaternion.LookRotation(d.normalized);   // volley_arrow points along +z
                volleyFlying[i] = a;
            }
        }

        void LooseVolley(VolleyTower v, Vector3 land, float radius, float flight, string model)
        {
            var rack = v.Rack != null ? v.Rack : v.Root;
            var fwd = rack.TransformDirection(RackForward).normalized;
            float spread = Mathf.Max(0.5f, radius * 0.75f);
            float scale = v.Root.lossyScale.x;
            int n = 0;
            foreach (float row in VolleyRows)
                foreach (float col in VolleyCols)
                {
                    if (n >= VolleyCount) break;
                    var from = rack.TransformPoint(new Vector3(col, row, 0f));
                    // Spread evenly over the circle (a sunflower pattern), turned at random per volley.
                    float ang = n * 2.39996f + Random.value * 6.2832f, r = spread * Mathf.Sqrt((n + 0.5f) / VolleyCount);
                    var to = land + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    to.y = WorldKit.ToWorld(to.x, to.z).y + 0.15f;
                    float dist = Vector3.Distance(from, to);
                    var mid = from + fwd * Mathf.Max(1.5f, dist * 0.55f);
                    var t = TakeVolleyArrow(scale, model);
                    if (t == null) return;
                    t.position = from;
                    volleyFlying.Add(new VolleyArrow { Model = model, T = t, From = from, Mid = mid, To = to, Flight = flight, Delay = n * 0.012f, Tower = v.Id, Last = n == VolleyCount - 1 });
                    n++;
                }
        }

        // The arrow model for this ammo: its projectile's own file (feel's missiles), else the old volley_arrow.
        static string VolleyModel(string projectile) => ArtTable.Model(projectile) != null ? projectile : "volley_arrow";
        Stack<Transform> PoolOf(string model) { if (!volleyPool.TryGetValue(model ?? "", out var p)) volleyPool[model ?? ""] = p = new Stack<Transform>(); return p; }
        Transform TakeVolleyArrow(float scale, string modelName)
        {
            var pool = PoolOf(modelName);
            if (pool.Count > 0) { var p = pool.Pop(); if (p != null) { p.localScale = Vector3.one * scale; return p; } }
            var model = ArtTable.Model(modelName ?? "volley_arrow");
            if (model == null) return null;
            Box(ref volleyBox, "volley arrows");
            var t = Instantiate(model, volleyBox).transform;
            t.localScale = Vector3.one * scale;
            t.gameObject.SetActive(false);
            return t;
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float u) { float w = 1f - u; return w * w * a + 2f * w * u * b + u * u * c; }
        static void Show(Transform t, bool on) { if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
        static int IndexOf(IReadOnlyList<string> names, string want) { for (int i = 0; i < names.Count; i++) if (names[i] == want) return i; return -1; }

        // The deepest object of that name under root (an imported file may wrap a part in a node of the same name).
        static Transform Deepest(Transform root, string name)
        {
            Transform found = null; int depth = -1;
            void Walk(Transform t, int d) { if (t.name == name || t.name.StartsWith(name + ".")) { if (d > depth) { found = t; depth = d; } } foreach (Transform c in t) Walk(c, d + 1); }
            Walk(root, 0);
            return found;
        }
    }
}
