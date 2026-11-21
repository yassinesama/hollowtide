#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 21 Nov (his ask: lazy and average bots, "verify they make sense"): five plain rules a sensible player keeps, checked at each dusk
    /// from the game's own answers (the building lights the player sees, the rules' own reach and sight, the pile's counts).
    ///   near     every building except camps and mines stands within 30 m of the fire (camps and mines go where the trees and rocks are, 45 m)
    ///   fed      every tower has shots (its light is not "no shots" or "no belt")
    ///   belts    no camp or maker is stuck with its output going nowhere (its light is not "output full" or "no belt")
    ///   faces    every tower reaches and sees at least one point of the monsters' road
    ///   spends   by dusk it has spent at least half of what came into the pile since dawn, or holds under 150 wood and planks
    /// Each broken rule is one line "rule: what, where".
    /// </summary>
    public static class SenseRules
    {
        public static readonly string[] Names = { "near", "fed", "belts", "faces", "spends" };

        /// <summary>The tower reaches and sees at least one point of the monsters' road (the rules' own reach and sight).</summary>
        public static bool SeesRoad(Sim sim, in Building b, ICollection<int>? live = null)
        {
            var w = sim.World;
            float reach = w.TowerReach(b);
            foreach (var r in sim.State.EnemyRoad)
            {
                if (live != null && !live.Contains(r.RiftId)) continue;
                foreach (var p in r.Points)
                    if (Vec2.Dist(p, b.Pos) <= w.ReachAt(b, reach, p) && w.InSightAt(b, p)) return true;
            }
            return false;
        }

        /// <summary>
        /// 21 Nov (night6-jump: the abbey's rift a sends nobody on any night, yet the bot stood a volley tower and three walls on its road):
        /// the ids of the rifts that send at least one monster, night or day, by the map's waves. Null when the map has no waves block.
        /// </summary>
        public static HashSet<int>? LiveRifts(Sim sim, string mapFile)
        {
            var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(mapFile));
            if (j["waves"]?["nights"] is not Newtonsoft.Json.Linq.JArray nights) return null;
            var names = new HashSet<string>();
            foreach (var n in nights)
                foreach (var block in new[] { n["byRift"], n["day"]?["byRift"] })
                    if (block is Newtonsoft.Json.Linq.JObject br)
                        foreach (var kv in br)
                            if (kv.Value is Newtonsoft.Json.Linq.JArray rows && rows.Any(r => ((int?)r["count"] ?? 0) > 0)) names.Add(kv.Key);
            foreach (var n in nights)
                if (n["bosses"] is Newtonsoft.Json.Linq.JArray bosses)
                    foreach (var b in bosses) if ((string?)b["rift"] is string rn) names.Add(rn);
            var ids = new HashSet<int>();
            foreach (var r in sim.State.Rifts) if (names.Contains(r.Name)) ids.Add(r.Id);
            return ids.Count > 0 ? ids : null;
        }

        public static List<string> Check(Sim sim, int pileAdded, int pileSpent, ICollection<int>? live = null)
        {
            var bad = new List<string>();
            var st = sim.State; var w = sim.World; var t = sim.Content.Tables;
            var fire = st.Hearthfire.Pos;
            var road = new List<Vec2>();
            foreach (var r in st.EnemyRoad) road.AddRange(r.Points);
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                ref readonly var b = ref w.Buildings.items[s];
                if (b.Wrecked || b.Id == st.Hearthfire.Id) continue;
                var k = t.Buildings[b.Kind];
                if (k.Name.StartsWith("belt")) continue;
                string at = $"{k.Name} at ({b.Pos.x:0},{b.Pos.y:0})";
                float d = Vec2.Dist(b.Pos, fire);
                if (d > (k.Role == BuildingRole.Extractor ? 45 : 30)) bad.Add($"near: {at} is {d:0} m from the fire");
                w.LightOfId(b.Id, out var why);
                if (k.Role == BuildingRole.Tower)
                {
                    if (why == LightReason.EmptyShots || why == LightReason.NoBelt) bad.Add($"fed: {at} has no shots ({why})");
                    if (!SeesRoad(sim, b, live)) bad.Add($"faces: {at} reaches no road point it can see");
                }
                // Full with a way out is fine (the tower it feeds is full); full with no way out, or no belt at all, is a belt to nowhere.
                else if ((k.Role == BuildingRole.Extractor || k.Role == BuildingRole.Refiner) && ((why == LightReason.OutputFull && b.OutWayCount == 0) || why == LightReason.NoBelt))
                    bad.Add($"belts: {at} has nowhere to send its goods ({why})");
            }
            int held = 0;
            foreach (var item in new[] { "wood", "plank" }) { int i = st.ItemIndex(item); if (i >= 0) held += st.PileByItem[i]; }
            if (held >= 150 && pileSpent * 2 < pileAdded) bad.Add($"spends: spent {pileSpent} of {pileAdded} that came in since dawn, holds {held} wood and planks");
            return bad;
        }

        /// <summary>One line per rule: how many dusks it held of how many, and its first break.</summary>
        public static IEnumerable<string> Summary(IEnumerable<Tournament.GameResult> games)
        {
            var dusks = games.SelectMany(g => g.Nights.Where(n => n.Sense != null).Select(n => (g.Seed, n.Night, n.Sense!))).ToList();
            foreach (var rule in Names)
            {
                var broke = dusks.Where(x => x.Item3.Any(l => l.StartsWith(rule + ":"))).ToList();
                string first = broke.Count == 0 ? "" : $"; first: seed {broke[0].Seed} dusk {broke[0].Night}, " + string.Join("; ", broke[0].Item3.Where(l => l.StartsWith(rule + ":")).Take(3).Select(l => l.Substring(rule.Length + 2)))
                                                       + (broke[0].Item3.Count(l => l.StartsWith(rule + ":")) > 3 ? $" (and {broke[0].Item3.Count(l => l.StartsWith(rule + ":")) - 3} more)" : "");
                yield return $"{(broke.Count == 0 ? "ok  " : "FAIL")} {rule,-6} held at {dusks.Count - broke.Count} of {dusks.Count} dusks{first}";
            }
        }
    }
}
