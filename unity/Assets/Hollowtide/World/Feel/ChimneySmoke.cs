using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Smoke from the fires that work (shift-feel, 10 Nov, Yassine's "do all of the animation"): a puff every half
    // second over the forge, the kiln and the pot maker while the sim names no stall for them; none while starved,
    // full, frozen, rising or wrecked, so a stopped building shows it. From the model's chimney when it has one
    // (pot_maker_chimney), else straight over its fire part (<kind>_fire) at the roof's height. The fire's own
    // flicker and the saw, axe, hammer and windlass are world's (OakMotion), stopped by the same stall.
    public sealed class ChimneySmoke
    {
        const float Every = 0.5f;
        static readonly HashSet<string> Kinds = new HashSet<string> { "forge", "kiln", "pot_maker" };

        // The forge's and the kiln's mouth glow, a warm light at the fire that reads at night: it flickers while the
        // building works and fades out over a second when it stalls (10 Nov, design).
        const float GlowRange = 3.2f, GlowIntensity = 2.2f;
        static readonly Color GlowColor = new Color(1f, 0.55f, 0.2f);

        sealed class Stack { public Transform Home, Spot; public float Top, Next, Level, Seed; public Light Glow; }
        readonly Dictionary<int, Stack> stacks = new Dictionary<int, Stack>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly HitEffects smoke;

        public ChimneySmoke(Transform parent)
        {
            var go = new GameObject("feel: chimney smoke");
            go.transform.SetParent(parent, false);
            smoke = go.AddComponent<HitEffects>();
            smoke.Color = new Color(0.55f, 0.53f, 0.5f, 0.85f);
            smoke.Size = 0.18f; smoke.Reach = 0.35f; smoke.Fall = -1.6f; smoke.Life = 1.6f;
        }

        public void Show(float now)
        {
            seen.Clear();
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var s = sites[i];
                if (!Kinds.Contains(s.Kind) || s.Wrecked || s.Rising) continue;
                var home = FeelHooks.Building(s.BuildingId);
                if (home == null || !home.gameObject.activeInHierarchy) continue;
                seen.Add(s.BuildingId);
                if (!stacks.TryGetValue(s.BuildingId, out var st) || st.Home != home)
                {
                    st = Make(home, s.Kind);
                    if (st == null) continue;
                    stacks[s.BuildingId] = st;
                }
                bool working = string.IsNullOrEmpty(s.Stall);
                if (st.Glow != null)
                {
                    st.Level = Mathf.MoveTowards(st.Level, working ? 1f : 0f, Time.deltaTime);
                    float flicker = 0.8f + 0.2f * Mathf.PerlinNoise(st.Seed, now * 6f);
                    st.Glow.intensity = GlowIntensity * st.Level * flicker;
                    if (st.Glow.enabled != st.Level > 0.01f) st.Glow.enabled = st.Level > 0.01f;
                }
                if (!working || now < st.Next) continue;
                st.Next = now + Every * Random.Range(0.8f, 1.2f);
                var p = st.Spot.position;
                if (st.Top > p.y) p.y = st.Top;
                if (FeelHooks.InSight(p.x, p.z)) smoke.Spawn(p + new Vector3(Random.Range(-0.05f, 0.05f), 0f, Random.Range(-0.05f, 0.05f)));
            }
            gone.Clear();
            foreach (var id in stacks.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone)
            {
                var g = stacks[id].Glow;
                if (g != null) Object.Destroy(g.gameObject);   // wrecked, rising again or gone: no glow left behind
                stacks.Remove(id);
            }
        }

        // Its chimney's top, or over its fire at the roof: the highest point of the model's meshes.
        static Stack Make(Transform home, string kind)
        {
            var chimney = Oak.Find(home, kind + "_chimney");
            var spot = chimney != null ? chimney : Oak.Find(home, kind + "_fire");
            if (spot == null) return null;
            float top = float.MinValue;
            if (chimney == null)
                foreach (var r in home.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            else foreach (var r in chimney.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            var st = new Stack { Home = home, Spot = spot, Top = top + 0.05f, Seed = Random.value * 10f };
            var fire = Oak.Find(home, kind + "_fire");
            if (fire != null && (kind == "forge" || kind == "kiln"))
            {
                var go = new GameObject("feel: " + kind + " glow");
                go.transform.SetParent(fire, false);   // under the building: it goes when the building goes
                go.transform.localPosition = Vector3.up * 0.15f;
                st.Glow = go.AddComponent<Light>();
                st.Glow.type = LightType.Point;
                st.Glow.color = GlowColor;
                st.Glow.range = GlowRange;
                st.Glow.intensity = 0f;
                st.Glow.shadows = LightShadows.None;
                st.Glow.enabled = false;
            }
            return st;
        }
    }
}
