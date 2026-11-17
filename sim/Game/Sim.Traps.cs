using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 17 Nov (design: "where is the trap"): the stake trap laid by the player (World.Traps for what it does).
    public sealed partial class Sim
    {
        [NotSaved] List<int> trapCells;

        Result DoPlaceTrap(PlaceTrap c, bool apply)
        {
            var t = Content.Tables;
            int kind = t.FindTrap(c.Kind);
            if (kind < 0) return Result.Fail(Reasons.UnknownKind);
            var k = t.Traps[kind];
            if (!LevelReached(k.Level)) return Result.Fail(Reasons.LockedAt(k.Level));
            var cells = trapCells ??= new List<int>();
            string why = World.CheckTrap(kind, c.From, c.To, cells);
            if (why != null) return Result.Fail(why);
            foreach (int cell in cells) if (!InBuildCircle(World.Grid.CellCentre(cell))) return Result.Fail(FarWhy(World.Grid.CellCentre(cell)));
            float tiles = cells.Count;
            why = World.MissingReason(k.Cost, tiles);
            if (why != null) return new Result(false, why) { Missing = World.MissingOf(k.Cost, tiles), Pays = PaysFor(k.Cost, tiles) };
            if (!apply) return new Result(true, null) { Pays = PaysFor(k.Cost, tiles) };
            var mid = (World.Grid.CellCentre(cells[0]) + World.Grid.CellCentre(cells[cells.Count - 1])) * 0.5f;
            int id = World.AddTrap(kind, cells, events);
            World.Pay(k.Cost, tiles, id, mid);
            events.Add((int)EventType.TrapPlaced, id, kind, cells.Count, 0, mid);
            return Result.Made(id);
        }
    }
}
