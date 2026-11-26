#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class GameContent
    {
        /// <summary>24 Nov, rules 116: limits.json "wallsMendAtNight" (false): true lets walls be mended and put back at night as before.</summary>
        public bool WallsMendAtNight;
    }

    /// <summary>
    /// 24 Nov, rules 116 (his words, on the bot that won by mending its walls while they were hit: "go for 2, walls by day only"): at night no
    /// wall piece is mended (RepairWall, the hero's mend by hand) and none is put back (RestoreWall, a ruin taken away, a piece laid on a ruin's
    /// edge or over a damaged piece). Refused with night_walls. Dusk is day until the night starts. A new wall line may still be laid at night;
    /// buildings and towers are as before. limits.json "wallsMendAtNight" (false) turns it off.
    /// </summary>
    public sealed partial class Sim
    {
        /// <summary>True while walls cannot be mended or put back: the night, from rules 116, unless the limits say otherwise.</summary>
        internal bool WallsShutNow => World.Rules >= GameRules.RulesNightWalls && phase == Phase.Night && !Content.WallsMendAtNight;

        /// <summary>26 Nov (wallblow-moon-ahead): the moon of the coming night (by day, tonight's), the same reading as the dusk banner; the tick hands it to World.MoonComing.</summary>
        internal byte ComingMoon() => Map.MoonOf(ComingNight() > 0 ? ComingNight() : day);

        /// <summary>A wall plan at night: a piece on a ruin's edge, or one taking the place of a damaged piece, would put a wall back; it is marked and skipped.</summary>
        string? NightWallPieces(List<WallPiece> pieces)
        {
            if (!WallsShutNow) return null;
            string? why = null;
            for (int k = 0; k < pieces.Count; k++)
            {
                var piece = pieces[k];
                if (!WallPieces.Lays(piece.Status) || !(OnRuin(piece.From, piece.To) || (piece.Status == WallPieceStatus.Ok && Damaged(piece.ReplacesWall)))) continue;   // an upgrade keeps its share of health (SwapWall)
                piece.Status = WallPieceStatus.Blocked;
                piece.Reason = why = Reasons.NightWalls;
                pieces[k] = piece;
            }
            return why;
        }

        bool OnRuin(Vec2 from, Vec2 to)
        {
            var mid = (from + to) * 0.5f;
            foreach (var r in World.Ruins) if (Vec2.DistSq((r.From + r.To) * 0.5f, mid) < 1e-4f) return true;
            return false;
        }

        bool Damaged(int wallId) => wallId != 0 && World.Walls.TryResolve(wallId, out int ws) && World.Walls.items[ws].Hp < World.Walls.items[ws].MaxHp;
    }
}
