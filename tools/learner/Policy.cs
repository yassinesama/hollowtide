using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Learner
{
    /// <summary>
    /// What the learner can do and what it looks at. The actions are a player's: build one kind of building (each building kind the
    /// rules list, read from the content, so a new kind is a new action with no code), lay a belt, a wall line, upgrade, repair, rebuild,
    /// grow the fire. Each action has a weight per thing it looks at (the pile, the day, how many towers stand...); every second of the day
    /// the action with the highest score is tried, when that score is above zero. The numbers are all the learner knows: they start at zero
    /// and the training (Train.cs) moves them toward what held more nights.
    /// </summary>
    public sealed class Layout
    {
        /// <summary>What the learner looks at, the same for every action.</summary>
        public static readonly string[] Looks = { "bias", "day", "wood", "plank", "stone", "towers", "camps", "hungry", "fire_level", "day_left", "quality" };
        public static readonly string[] Fixed = { "belt_fire", "belt_tower", "belt_maker", "wall", "upgrade", "repair", "rebuild", "grow" };
        /// <summary>How a tower spot is weighed: road in its reach, road no other tower reaches yet, near the fire, near the road.</summary>
        public static readonly string[] SpotLooks = { "cover", "new_cover", "near_fire", "near_road" };
        /// <summary>Where a belt goes: the fire, a tower, a maker; and how far.</summary>
        public static readonly string[] BeltLooks = { };   // 22 Nov: the belt kinds are three actions now, each weighed on everything it looks at
        public static readonly float[] WallAt = { 10, 14, 18, 22 };
        /// <summary>The focus a tower or the hero shoots first (the rules' own words; "" its own rule).</summary>
        public static readonly string[] Focus = { "", "ranged", "boss", "lowest_hp" };

        public readonly List<string> Actions = new List<string>();
        public int Size => Actions.Count * Looks.Length + SpotLooks.Length + BeltLooks.Length + WallAt.Length + 3 + 2 * Focus.Length;

        /// <summary>Every building kind the content offers up to the fire's third level, as "build:kind". Sorted, so the layout is stable.</summary>
        public static Layout From(Tables t)
        {
            var l = new Layout();
            var kinds = new List<string>();
            for (int i = 0; i < t.Buildings.Count; i++)
            {
                var k = t.Buildings[i];
                if (k.Retired || k.Cost.IsFree || k.Level > 3) continue;
                if (k.Role == BuildingRole.Tower || k.Role == BuildingRole.Extractor || k.Role == BuildingRole.Refiner) kinds.Add(k.Name);
            }
            kinds.Sort(StringComparer.Ordinal);
            l.Actions.AddRange(kinds.Select(k => "build:" + k));
            l.Actions.AddRange(Fixed);
            return l;
        }

        public int ActionAt(int action, int look) => action * Looks.Length + look;
        int Tail => Actions.Count * Looks.Length;
        public int Spot(int i) => Tail + i;
        public int Belt(int i) => Tail + SpotLooks.Length + i;
        public int Wall(int i) => Tail + SpotLooks.Length + BeltLooks.Length + i;
        /// <summary>The hero's night spot: how far from the fire toward the road (0 to 20 m), and how far off it to the side.</summary>
        public int HeroOut => Tail + SpotLooks.Length + BeltLooks.Length + WallAt.Length;
        public int HeroSide => HeroOut + 1;
        public int HeroFeed => HeroOut + 2;
        public int TowerFocus(int i) => HeroOut + 3 + i;
        public int HeroFocus(int i) => HeroOut + 3 + Focus.Length + i;

        public string Name(int p)
        {
            if (p < Tail) return Actions[p / Looks.Length] + "." + Looks[p % Looks.Length];
            int q = p - Tail;
            if (q < SpotLooks.Length) return "spot." + SpotLooks[q]; q -= SpotLooks.Length;
            if (q < BeltLooks.Length) return "belt_to." + BeltLooks[q]; q -= BeltLooks.Length;
            if (q < WallAt.Length) return $"wall_at.{WallAt[q]}m"; q -= WallAt.Length;
            if (q == 0) return "hero.out"; if (q == 1) return "hero.side"; if (q == 2) return "hero.feed"; q -= 3;
            if (q < Focus.Length) return "tower_focus." + (Focus[q] == "" ? "own" : Focus[q]); q -= Focus.Length;
            return "hero_focus." + (Focus[q] == "" ? "own" : Focus[q]);
        }
    }

    /// <summary>A policy: the layout and one number per weight. Saved as JSON with the weights by name.</summary>
    public sealed class Policy
    {
        public Layout L;
        public double[] W;
        public Policy(Layout l, double[] w) { L = l; W = w; }

        public JObject Json(JObject extra = null)
        {
            var o = extra ?? new JObject();
            var ws = new JObject();
            for (int i = 0; i < W.Length; i++) ws[L.Name(i)] = Math.Round(W[i], 4);
            o["weights"] = ws;
            return o;
        }

        public static double[] Read(Layout l, JObject o)
        {
            var w = new double[l.Size];
            if (o?["weights"] is JObject ws) for (int i = 0; i < w.Length; i++) if (ws[l.Name(i)] is JToken t) w[i] = (double)t;
            return w;
        }

        public static Policy FromFile(Layout l, string file) => new Policy(l, Read(l, JObject.Parse(File.ReadAllText(file))));
    }
}
