#nullable enable
using System;

namespace Hollowtide.Core
{
    // 20 Nov, rules 92 (Yassine: a building may stand on ramp tiles, like a villa on a slope, at a price): which footprints stand over a ramp.
    public sealed partial class World
    {
        /// <summary>
        /// 20 Nov, rules 92 (Yassine: a building may stand on ramp tiles, like a villa on a slope): a footprint is astride a cliff when a
        /// tile of it that is no ramp tile lies lower than its highest tile. Ramp tiles join the two floors, so a footprint over a ramp
        /// and the plateau above it stands; one over the plateau's edge and the plain ground below it, with no ramp, does not.
        /// </summary>
        bool Astride(int x0, int x1, int y0, int y1, int top)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (!Grid.ramp[c] && Grid.level[c] != top) return true;
                }
            return false;
        }

        /// <summary>
        /// 20 Nov, rules 92 (his pick B, stone only): the slope extra of a building of this kind at pos: Cost.Free on flat ground, below rules
        /// 92 or with no slope item; over a ramp tile, Tables.RampSurchargeItem only, RampSurchargePct percent of the count of its whole price,
        /// rounded up, at least RampSurchargeMin. Placing pays its price with it, a move onto a ramp pays it and off one gets it back, a ruin's
        /// rebuild pays half of both and taking down gives back what was paid (PriceAt, half for a ruin). Rules 127 to 129 free: no building
        /// stood on a sloped tile. From rules 130 the price is back (PaysSlope).
        /// </summary>
        public Cost SlopeExtra(int kind, Vec2 pos, int rotation = 0)
        {
            if (Rules < RulesRampBuild || Tables.RampSurchargeItem < 0 || !PaysSlope(kind, pos, rotation)) return Cost.Free;
            if (slopeExtra == null || slopeExtra.Length != Tables.Buildings.Count) slopeExtra = new Cost?[Tables.Buildings.Count];
            return slopeExtra[kind] ??= SlopeExtraOf(Tables.Buildings[kind]);
        }

        [NotSaved] Cost?[]? slopeExtra;

        Cost SlopeExtraOf(BuildingKind k)
        {
            float whole = 0f;
            foreach (float n in k.Cost.Counts) whole += n;
            int count = Math.Max(Tables.RampSurchargeMin, Cost.Charge(whole, Tables.RampSurchargePct / 100f));
            return new Cost(new[] { Tables.RampSurchargeItem }, new[] { count });
        }

        /// <summary>20 Nov, rules 92: a building's whole price at pos, its own price plus its slope extra over a ramp tile.</summary>
        public Cost PriceAt(int kind, Vec2 pos, int rotation = 0)
        {
            var extra = SlopeExtra(kind, pos, rotation);
            return extra.IsFree ? Tables.Buildings[kind].Cost : Cost.Sum(Tables.Buildings[kind].Cost, extra);
        }

        /// <summary>20 Nov, rules 92: a building of this kind at pos covers a ramp tile (its price takes the slope surcharge).</summary>
        public bool FootprintOnRamp(int kind, Vec2 pos, int rotation = 0) => FootprintCovers(kind, pos, rotation, sloped: false);

        /// <summary>26 Nov, rules 127: a building of this kind at pos covers a sloped ramp tile (Grid.Sloped), so it is refused with SlopeReason.</summary>
        public bool FootprintOnSlope(int kind, Vec2 pos, int rotation = 0) => FootprintCovers(kind, pos, rotation, sloped: true);

        bool FootprintCovers(int kind, Vec2 pos, int rotation, bool sloped)
        {
            FootTiles(kind, pos, rotation, out int x0, out int y0, out int x1, out int y1);
            for (int y = Math.Max(0, y0); y <= Math.Min(Grid.Height - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(Grid.Width - 1, x1); x++)
                {
                    int c = y * Grid.Width + x;
                    if (sloped ? SlopedTile(c) : Grid.ramp[c]) return true;
                }
            return false;
        }

        /// <summary>
        /// The tile a building refuses (rules 127): a ramp tile with an uphill way. From rules 129 (Codex, build 6 review) only one that
        /// leans (Grid.Leans): the row past a ramp's top line stands level at the plateau's height and takes a building.
        /// </summary>
        bool SlopedTile(int c) => Rules >= RulesRampTopFlat ? Grid.Leans(c) : Grid.Sloped(c);

        /// <summary>
        /// Whether a building of this kind at pos takes the slope price: rules 92 to 126 over any ramp tile; 127 to 129 never (refused instead);
        /// from rules 130 (FTT slope-price-back: his decision of 20 Nov, a building on a ramp stands on a stone plinth and pays for it, wrongly
        /// replaced by the refusal of 127) over a tile that leans, and never for a belt piece (it lies on the belt, as under 128).
        /// </summary>
        bool PaysSlope(int kind, Vec2 pos, int rotation)
        {
            if (Rules < RulesNoSlope) return FootprintOnRamp(kind, pos, rotation);
            if (Rules < RulesSlopePrice || Tables.Buildings[kind].Role == BuildingRole.Merge) return false;
            return FootprintOnSlope(kind, pos, rotation);
        }

        /// <summary>
        /// Rules 127 to 129 only: this building is refused on this tile, a sloped one (a belt piece may sit there from 128). From rules 130 a
        /// slope is paid for instead (PaysSlope); a footprint astride a cliff edge is refused at every level ("cliff", FootprintGroundWhy).
        /// </summary>
        bool SlopeRefuses(BuildingKind k, int c) => Rules >= RulesNoSlope && Rules < RulesSlopePrice && SlopedTile(c) && (k.Role != BuildingRole.Merge || Rules < RulesRampPieces);

        /// <summary>26 Nov, rules 127 to 129 (a misreading of his words on the cliff faces): why a building was refused over a sloped tile.</summary>
        public const string SlopeReason = "slope";
    }
}
