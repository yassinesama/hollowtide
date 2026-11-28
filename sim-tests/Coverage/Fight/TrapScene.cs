#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-440 (cover-fight): the one starting scene of the stake trap tests in this folder: the shipped (frozen) stake trap row, no build
    /// circle, planks in the pile, and the three small helpers every one of them needs. Written once here, read by the test classes beside it.
    /// </summary>
    static class TrapScene
    {
        public static Hollowtide.Game.Sim New()
        {
            var o = TestGame.Options(so => so.FireCannotGoOut = true);
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugBuildRadius(0));
            sim.Apply(new DebugGive("plank", 400));
            return sim;
        }

        /// <summary>The centre of the tile dx, dy away from a fixed free tile of the first map (x 10, y -10).</summary>
        public static Vec2 Tile(Hollowtide.Game.Sim sim, int dx, int dy) => sim.World.Grid.CellCentre(sim.World.Grid.CellOf(new Vec2(10, -10))) + new Vec2(dx, dy) * sim.World.Grid.CellSize;

        /// <summary>Lays a row of this many tiles going east from the fixed tile; the result of the command.</summary>
        public static Result Lay(Hollowtide.Game.Sim sim, int tiles, int? facing = null) => sim.Apply(new PlaceTrap("stake_trap", Tile(sim, 0, 0), Tile(sim, tiles - 1, 0)) { Facing = facing });

        public static ref Trap Of(Hollowtide.Game.Sim sim, int id)
        {
            sim.World.Traps.TryResolve(id, out int s);
            return ref sim.World.Traps.items[s];
        }
    }
}
