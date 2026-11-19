using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 18 Nov, rules 40 (Yassine, with the new wall pictures): a wall or gate piece broken or burnt down leaves a ruin on its edge. It blocks
    /// nothing (monsters and his people walk over it) and stays until it is restored (RestoreWall, for the kind's ruin price) or taken down
    /// (Remove), or a wall is laid on that edge.
    /// </summary>
    public sealed class WallRuin
    {
        /// <summary>The id the piece had; the ruin is known by it.</summary>
        public int Id;
        public int Kind;
        public Vec2 From, To;
        public int Cell;
        public bool North;
    }

    public sealed partial class World
    {
        [SaveAdded(20)] List<WallRuin> ruins;
        static readonly List<WallRuin> NoRuins = new List<WallRuin>();

        /// <summary>The ruins standing, in the order they fell.</summary>
        public IReadOnlyList<WallRuin> Ruins => ruins ?? NoRuins;

        /// <summary>The ruin with this id, or null.</summary>
        public WallRuin RuinOf(int id)
        {
            if (ruins == null || id == 0) return null;
            foreach (var r in ruins) if (r.Id == id) return r;
            return null;
        }

        void LeaveRuin(in Wall w)
        {
            if (Rules < RulesWallRuins) return;
            ClearRuinOn(w.Cell, w.North);
            (ruins ??= new List<WallRuin>()).Add(new WallRuin { Id = w.Id, Kind = w.Kind, From = w.From, To = w.To, Cell = w.Cell, North = w.North });
            LayoutVersion++;
        }

        /// <summary>A wall laid on this edge takes the ruin's place.</summary>
        void ClearRuinOn(int cell, bool north)
        {
            if (ruins == null) return;
            for (int i = ruins.Count - 1; i >= 0; i--)
                if (ruins[i].Cell == cell && ruins[i].North == north) { ruins.RemoveAt(i); LayoutVersion++; }
        }

        /// <summary>Takes a ruin away (the player's Remove); nothing back. False when there is no such ruin.</summary>
        public bool RemoveRuin(int id, EventBuffer events)
        {
            var r = RuinOf(id);
            if (r == null) return false;
            ruins.Remove(r);
            LayoutVersion++;
            events.Add(CoreEvents.RuinCleared, r.Id, r.Kind, 0, 0, (r.From + r.To) * 0.5f);
            return true;
        }

        /// <summary>What restoring a ruin of this kind costs: the kind's ruin price, else its build price.</summary>
        public Cost RuinCost(int kind)
        {
            var k = Tables.Walls[kind];
            return k.RuinCost != null && !k.RuinCost.IsFree ? k.RuinCost : WallCost(kind, default, default, out _);
        }

        /// <summary>Null when the ruin can be built up again where it lies (its edge free of any wall), else why.</summary>
        public string CheckRestore(WallRuin r)
        {
            if (Grid.EdgeWall(r.Cell, Neighbour(r.Cell, r.North ? 0 : 1)) != 0) return "blocked";
            return CheckWall(r.Kind, r.From, r.To);
        }

        /// <summary>Builds the ruin up again as a whole piece of its kind (the caller pays); the new piece's id.</summary>
        public int RestoreRuin(WallRuin r)
        {
            ruins.Remove(r);
            return AddWall(r.Kind, r.From, r.To);
        }
    }
}
