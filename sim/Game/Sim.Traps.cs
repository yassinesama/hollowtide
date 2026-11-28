#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 17 Nov (design: "where is the trap"): the stake trap laid by the player (World.Traps for what it does).
    public sealed partial class Sim
    {
        [NotSaved] List<int>? trapCells;

        Result DoPlaceTrap(PlaceTrap c, bool apply)
        {
            var t = Content.Tables;
            int kind = t.FindTrap(c.Kind);
            if (kind < 0) return Result.Fail(Reasons.UnknownKind);
            var k = t.Traps[kind];
            if (!LevelReached(k.Level)) return Result.Fail(Reasons.LockedAt(k.Level));
            var cells = trapCells ??= new List<int>();
            int facing = c.Facing ?? World.TrapFacingAway(c.From, c.To, Map.Hearthfire);
            if (World.Rules >= World.RulesTrapSkip) return PlaceTrapRow(kind, k, c, facing, apply);
            string why = World.CheckTrap(kind, c.From, c.To, cells);
            if (why != null) return Result.Fail(why);
            foreach (int cell in cells) if (!InBuildCircle(World.Grid.CellCentre(cell))) return Result.Fail(FarWhy(World.Grid.CellCentre(cell)));
            float tiles = cells.Count;
            why = World.MissingReason(k.Cost, tiles);
            if (why != null) return new Result(false, why) { Missing = World.MissingOf(k.Cost, tiles), Pays = PaysFor(k.Cost, tiles) };
            if (!apply) return new Result(true, null) { Pays = PaysFor(k.Cost, tiles) };
            var mid = (World.Grid.CellCentre(cells[0]) + World.Grid.CellCentre(cells[cells.Count - 1])) * 0.5f;
            int id = World.AddTrap(kind, cells, events, facing);
            PayTrap(k, tiles, id, mid);
            events.Add((int)EventType.TrapPlaced, id, kind, cells.Count, 0, mid);
            return Result.Made(id);
        }

        /// <summary>FTT-460: the one place a trap is paid for, whichever rules laid it (a strip before rules 37, the stretches after): its price
        /// per tile laid, under the first trap's id so a refund gives back the planks it took.</summary>
        void PayTrap(TrapKind k, float tiles, int id, Vec2 mid) => World.Pay(k.Cost, tiles, id, mid);

        [NotSaved] List<int>? trapTiles, trapRuns, trapLay;
        [NotSaved] List<string?>? trapWhy;
        [NotSaved] List<LineTile>? trapLine;

        /// <summary>
        /// 18 Nov, rules 37 (Yassine's abbey run 2026-11-18-202145: a row drawn over his own trap was refused whole as "something is in the way"):
        /// the free tiles are laid, one trap per stretch of them, and the others skipped, each with its own reason in LineTiles.
        /// </summary>
        Result PlaceTrapRow(int kind, TrapKind k, PlaceTrap c, int facing, bool apply)
        {
            var tiles = trapTiles ??= new List<int>();
            var why = trapWhy ??= new List<string?>();
            var runs = trapRuns ??= new List<int>();
            string bad = World.PlanTrap(kind, c.From, c.To, tiles, why);
            if (bad != null) return Result.Fail(bad);
            var g = World.Grid;
            // Out of the build circle: skipped too, like a wall piece past its edge; the stretches are planned again without them.
            for (int i = 0; i < tiles.Count; i++)
                if (why[i] == null && !InBuildCircle(g.CellCentre(tiles[i]))) why[i] = FarWhy(g.CellCentre(tiles[i]));
            runs.Clear();
            for (int i = 0; i < tiles.Count; i++)
            {
                if (why[i] != null) continue;
                bool joins = i > 0 && why[i - 1] == null && g.level[tiles[i - 1]] == g.level[tiles[i]] && g.WallBetween(tiles[i - 1], tiles[i]) == 0;
                if (!joins) runs.Add(i);
            }
            var line = trapLine ??= new List<LineTile>();
            line.Clear();
            int free = 0, firstBad = -1;
            for (int i = 0; i < tiles.Count; i++)
            {
                line.Add(new LineTile { Pos = g.CellCentre(tiles[i]), Status = why[i] ?? "new" });
                if (why[i] == null) free++;
                else if (firstBad < 0) firstBad = i;
            }
            if (free == 0) return new Result(false, why[0]) { LineTiles = line, RefusedAt = g.CellCentre(tiles[0]) };
            Vec2? skippedAt = firstBad >= 0 ? g.CellCentre(tiles[firstBad]) : (Vec2?)null;
            float paid = free;
            string short_ = World.MissingReason(k.Cost, paid);
            if (short_ != null) return new Result(false, short_) { Missing = World.MissingOf(k.Cost, paid), Pays = PaysFor(k.Cost, paid), LineTiles = line };
            if (!apply) return new Result(true, null) { Pays = PaysFor(k.Cost, paid), LineTiles = line, RefusedAt = skippedAt };
            var lay = trapLay ??= new List<int>();
            var mid = new Vec2();
            int first = 0;
            for (int r = 0; r < runs.Count; r++)
            {
                lay.Clear();
                for (int i = runs[r]; i < tiles.Count && why[i] == null && (i == runs[r] || r + 1 >= runs.Count || i < runs[r + 1]); i++) lay.Add(tiles[i]);
                var m = (g.CellCentre(lay[0]) + g.CellCentre(lay[lay.Count - 1])) * 0.5f;
                int id = World.AddTrap(kind, lay, events, facing);
                if (first == 0) { first = id; mid = m; }
                events.Add((int)EventType.TrapPlaced, id, kind, lay.Count, 0, m);
            }
            PayTrap(k, paid, first, mid);
            return new Result(true, null, null, first) { LineTiles = line, RefusedAt = skippedAt };
        }
    }
}
