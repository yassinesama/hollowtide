using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads the wall and trap rows of content/buildings.json, and the wall kind scales.
    public sealed partial class GameContent
    {
        /// <summary>The wall kinds of the ring, then what each says of the others (its gate, what it upgrades to, what a retired one becomes).</summary>
        static void ReadWalls(GameTables t, JObject b, int maxRing)
        {
            foreach (var w in b.Properties())
            {
                var wo = (JObject)w.Value;
                if (J.I(wo, "ring", 1) > maxRing) continue;
                bool gate = w.Name == "gate" || J.B(wo, "beltsCross", false) || w.Name.EndsWith("_gate");
                t.Walls.Add(new GameWallKind
                {
                    Name = w.Name, Level = J.I(wo, "level", 1), Hp = J.F(wo, "hp", 100), CostPerTile = CostOf(t, wo["costPerTile"] ?? wo["costPerMetre"]), FixedCost = CostOf(t, wo["cost"]),
                    Burns = J.B(wo, "burns", false), BeltsCross = gate || J.B(wo, "beltsCross", false), FixedLength = gate ? J.F(wo, "width", 3) : J.F(wo, "width", 0),
                    RepairPerItem = J.F(wo, "repairPerItem", 10), MaxAttackersPerEdge = J.I(wo, "maxAttackersPerEdge", 0), ArrowTakes = J.F(wo, "arrowTakes", 1f), BuildSeconds = J.F(wo, "buildSeconds", 0),
                    Retired = J.B(wo, "retired", false), BurnRate = J.F(wo, "burnRate", 1f), BossTakes = J.F(wo, "bossTakes", 1f), PileToClimb = J.I(wo, "pileToClimb", 0), Material = MaterialOf(J.S(wo, "material"), J.B(wo, "burns", false) ? Materials.Wood : Materials.Stone), ClimbRows = J.I(wo, "climbRows", 3), BlocksClimbers = J.B(wo, "blocksClimbers", false), UpgradeCost = wo["upgradeCostPerTile"] != null || wo["upgradeCost"] != null ? CostOf(t, wo["upgradeCostPerTile"] ?? wo["upgradeCost"]) : null, RuinCost = wo["ruinCostPerTile"] != null || wo["ruinCost"] != null ? CostOf(t, wo["ruinCostPerTile"] ?? wo["ruinCost"]) : null,
                });
                // Mended by hand with what it is built of: its first cost item (wood for a palisade, stone for a stone wall).
                var wk = t.Walls[t.Walls.Count - 1];
                ((GameWallKind)wk).Ring = J.I(wo, "ring", 1); ReadWallNeeds(wk, wo, "buildings.json walls." + w.Name);
                wk.RepairItem = J.S(wo, "repairItem") is string ri ? t.Items.Find(ri) : wk.CostPerTile.Items.Length > 0 ? wk.CostPerTile.Items[0] : wk.FixedCost.Items.Length > 0 ? wk.FixedCost.Items[0] : -1;
            }
            // Each wall's own gate, of its material: the row's "gate" key, else the row named gate_<wall> (gate_plank, gate_stone).
            foreach (var w in b.Properties())
            {
                int wi = t.FindWall(w.Name);
                if (wi >= 0 && J.S((JObject)w.Value, "upgradeTo") is string up) t.Walls[wi].UpgradeTo = t.FindWall(up); // a later ring's gate: -1, the top here
                // 15 Nov: a retired kind's standing pieces become "retiredAs" from rules level 14; by default the wooden gate for a gate, the wooden wall for a wall.
                if (wi >= 0 && t.Walls[wi].Retired) t.Walls[wi].RetiredAs = t.FindWall(J.S((JObject)w.Value, "retiredAs") ?? (t.Walls[wi].BeltsCross ? "gate" : "palisade"));
                if (wi < 0 || t.Walls[wi].BeltsCross) continue;
                t.Walls[wi].GateKind = J.S((JObject)w.Value, "gate") is string gname ? t.FindWall(gname) : t.FindWall("gate_" + w.Name); CheckGateMatches(t, wi);
            }
        }

        /// <summary>A trap row.</summary>
        static void ReadTrap(GameTables t, string name, JObject b)
        {
            var tk = new TrapKind
            {
                Name = name, Cost = CostOf(t, b["cost"]), Level = J.I(b, "level", 1), MaxTiles = J.I(b, "maxTiles", 4), Charges = J.I(b, "charges", 8),
                BigCharges = J.I(b, "bigCharges", 3), Damage = J.F(b, "damage", 20), StopSeconds = J.F(b, "stopSeconds", 0.6f), BurnSeconds = J.F(b, "burnSeconds", 4),
                PushDamage = J.F(b, "pushDamage", 30), BigRadius = J.F(b, "bigRadius", 0.8f), Material = MaterialOf(J.S(b, "material"), Materials.Wood),
            };
            if (J.S(b, "damageKind") is string dk && Enum.TryParse(dk, true, out DamageKind parsed)) tk.DamageKind = parsed;
            tk.Shot = new GameShotKind { Projectile = -1, Damage = tk.Damage, DamageKind = tk.DamageKind, Vs = Vs(t, b["vs"], null) };
            t.AddTrapKind(tk);
        }

        /// <summary>18 Nov, rules 48 (the ram carrier): an enemy's "wallKindScale" {wall kind: multiplier} on its blows to that kind, and to that kind's own gate unless the gate is listed too.</summary>
        static void ReadWallKindScales(ContentSet c, GameTables t)
        {
            foreach (var ek in t.Enemies)
            {
                if (!(c.Enemies[ek.Name] is JObject er) || !(er["wallKindScale"] is JObject ws)) continue;
                var scale = new float[t.Walls.Count];
                for (int i = 0; i < scale.Length; i++) scale[i] = 1f;
                foreach (var w in ws.Properties())
                {
                    int wi = t.FindWall(w.Name);
                    if (wi < 0) continue;   // a wall of a later ring
                    scale[wi] = (float)w.Value;
                    int gi = t.Walls[wi].GateKind;
                    if (gi >= 0 && ws[t.Walls[gi].Name] == null) scale[gi] = (float)w.Value;
                }
                ek.WallKindScale = scale;
            }
        }
    }
}
