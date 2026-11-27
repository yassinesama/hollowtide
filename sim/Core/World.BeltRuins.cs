#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// A belt tile (or, from rules 142, a splitter) the enemies destroyed: its ruin, waiting to be laid again. From rules 142 it keeps all the
    /// piece was (its id, the sides it took from and gave by, bridge, water, its step of the belt's ladder; a splitter its turn), and the Rebuild
    /// command puts it back as it stood, by the building ruins' rule (World.BeltRuins.cs).
    /// </summary>
    public struct BeltGap
    {
        public Vec2 From, To;
        /// <summary>The tile, and the side it gave by: PlaceBeltPiece(Pos, Out) lays it again.</summary>
        public Vec2 Pos;
        public int Out;
        /// <summary>Rules 142: the id the piece had (the ruin is known by it), the side it took from, and DrawnInPlus1 as the piece had it.</summary>
        public int Id;
        public byte In, DrawnInPlus1;
        /// <summary>Rules 142: a bridge tile, a water tile; Tier its step of the belt's ladder (0 plain).</summary>
        public bool Bridge, Water;
        public byte Tier;
        /// <summary>Rules 142: a splitter's ruin (Rotation its turn) rather than a belt tile's.</summary>
        public bool Splitter;
        public int Rotation;
    }

    // 26 Nov, rules 142 (FTT-304, his words: "when things get destroyed, belts should stay in ruins like other things, so it is easy to rebuild"):
    // a destroyed belt tile or splitter leaves its ruin in the belt gaps that were already there; it blocks nothing. The player's Rebuild puts it
    // back where it lay with its sides, its bridge and its step, for half what it was worth, as a building ruin (Sim.DoRebuild); Remove clears it
    // for half back, as a building ruin's. A belt laid on its tile, or a building or splitter put over it, takes its place. Junctions, filters and
    // the other belt buildings are buildings: they were already ruins with their settings (WreckBuilding).
    public sealed partial class World
    {
        public const int RulesBeltRuins = 142;

        /// <summary>A belt tile just destroyed: its ruin, all it was.</summary>
        void LeaveBeltRuin(in BeltPiece p) => beltGaps.Add(new BeltGap { From = p.From, To = p.To, Pos = p.Pos, Out = p.Out, Id = p.Id, In = p.In, DrawnInPlus1 = p.DrawnInPlus1, Bridge = p.Bridge, Water = p.Water, Tier = p.Tier });

        /// <summary>A splitter just destroyed: from rules 142 its ruin, on its tile.</summary>
        void LeaveSplitterRuin(in Splitter f)
        {
            if (Rules < RulesBeltRuins) return;
            beltGaps.Add(new BeltGap { From = f.Pos, To = f.Pos, Pos = f.Pos, Id = f.Id, Splitter = true, Rotation = f.Rotation });
        }

        /// <summary>
        /// Something new on this cell takes the ruins' place there. A belt tile (layer 0 plain, 1 bridge): before rules 142 every ruin on it, from
        /// rules 142 the ruin of its own layer. A building or splitter (layer -1): from rules 142 every ruin on it.
        /// </summary>
        void FillBeltRuins(int cell, int layer)
        {
            if (layer < 0 && Rules < RulesBeltRuins) return;
            for (int g = beltGaps.Count - 1; g >= 0; g--)
            {
                var r = beltGaps[g];
                if (Grid.CellOf(r.Pos) != cell) continue;
                if (layer >= 0 && Rules >= RulesBeltRuins && (r.Splitter || r.Bridge != (layer == 1))) continue;
                beltGaps.RemoveAt(g);
            }
        }

        /// <summary>A building's ground covers these ruins: they go (rules 142).</summary>
        void FillBeltRuinsUnder(in Building b)
        {
            if (Rules < RulesBeltRuins || beltGaps.Count == 0) return;
            FootTiles(b, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) FillBeltRuins(y * Grid.Width + x, -1);
        }

        /// <summary>Where the belt ruin with this id stands in BeltGaps, or -1 (none, or rules before 142).</summary>
        public int BeltRuinOf(int id)
        {
            if (Rules < RulesBeltRuins || id == 0) return -1;
            for (int g = 0; g < beltGaps.Count; g++) if (beltGaps[g].Id == id) return g;
            return -1;
        }

        /// <summary>What the piece was worth whole: its kind's price (plain, bridge, water tile or splitter) and every step it had taken.</summary>
        public Cost BeltRuinWorth(in BeltGap r)
        {
            if (ElevatorRuinWorth(r) is Cost lift) return lift; if (r.Splitter) return Tables.Belt.SplitterCost;   // rules 147: an elevator's ruin, its row's price and steps
            if (r.Bridge) return Tables.Belt.BridgeCost;
            if (r.Water) return Tables.Belt.WaterCost;
            var worth = Tables.Belt.CostPerTile;
            var tiers = Tables.Belt.Tiers;
            for (int i = 0; tiers != null && i < r.Tier && i < tiers.Length; i++) worth = Cost.Sum(worth, tiers[i].Cost);
            return worth;
        }

        /// <summary>Null when the ruin can be put back where it lies, else why: under_attack (an enemy on its tile), or why its tile is taken.</summary>
        public string? CheckBeltRuin(int g)
        {
            var r = beltGaps[g];
            int cell = Grid.CellOf(r.Pos);
            for (int e = 0; e < Enemies.High; e++)
                if (Enemies.IsAlive(e) && Grid.CellOf(new Vec2(Enemies.x[e], Enemies.y[e])) == cell) return "under_attack";
            if (ElevatorRuinWhy(r) is string liftWhy) return liftWhy; if (r.Splitter) return beltAt[cell] > 0 || bridgeAt[cell] > 0 ? "blocked" : CheckSplitter(r.Pos);
            if (r.Bridge) return bridgeAt[cell] > 0 || buildingAt[cell] > 0 || forkAt[cell] > 0 ? "blocked" : null;   // over the belt below it, or over nothing
            if (beltAt[cell] > 0) return "blocked";
            return CheckBeltTile(cell, r.Water);
        }

        /// <summary>
        /// Puts the ruin back as it stood (the caller pays): the same sides, bridge, water and step, empty; a splitter with its turn. The new piece's
        /// id. Its look and links come at the next Relink.
        /// </summary>
        public int RestoreBeltRuin(int g)
        {
            var r = beltGaps[g];
            beltGaps.RemoveAt(g);
            int cell = Grid.CellOf(r.Pos);
            if (r.Splitter) return AddSplitter(r.Pos, r.Rotation);
            bool water = LayingWater;
            LayingWater = r.Water;
            int id = AddBeltTile(cell, r.Out, r.Bridge, (r.DrawnInPlus1 & 7) != 0 ? (r.DrawnInPlus1 & 7) - 1 : -1);
            LayingWater = water;
            BeltPieces.TryResolve(id, out int s);
            ref BeltPiece p = ref BeltPieces.items[s];
            p.DrawnInPlus1 = r.DrawnInPlus1;
            p.In = r.In;
            SetBeltEnds(ref p);
            if (r.Tier > 0) StepBelts(new[] { id }, r.Tier); RestoreElevator(r.Id, id, r.Tier);   // rules 147: an elevator's other tile with it
            LayoutVersion++;
            return id;
        }

        /// <summary>Takes the ruin away (the player's Remove): half what it was worth back, as a building ruin.</summary>
        public void RemoveBeltRuin(int g, EventBuffer events)
        {
            var r = beltGaps[g];
            beltGaps.RemoveAt(g);
            RefundTiles(0.5f, r.Id, r.Pos, BeltRuinWorth(r));
            LayoutVersion++;
            events.Add(CoreEvents.RuinCleared, r.Id, r.Splitter ? 1 : 0, 0, 0, r.Pos);
        }
    }
}
