#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// Where stone for a lane of towers can come from (feed-the-towers-fight's catapults ask, belts' PlanTowerLane lays): a mine that does not stand yet on a free,
    /// safe quarry. Read only: nothing is laid or reserved.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>A mine's place and turn; the tile on its edge its stone leaves by and the way (one tile long); stone a minute by the node; what the mine costs.</summary>
        public sealed class StoneSource { public Vec2 Mine, From, Along; public int Rotation; public float Rate; public readonly Dictionary<int, float> Price = new Dictionary<int, float>();
            /// <summary>FTT-504: the tiles beside the mine other than its way out: a belt along them would take the mine's goods the wrong way (the mine stands beside its rock now, on open ground).</summary>
            public readonly HashSet<int> Touch = new HashSet<int>(); }
        string stoneWhy = "";
        public string LastStoneWhy => stoneWhy;

        /// <summary>The sources nearest to a place, at most so many (each quarry and way out counts one); empty with LastStoneWhy when there is none.</summary>
        public List<StoneSource> StoneSources(Vec2 toward, int most = 8)
        {
            var list = new List<StoneSource>(); int stone = T.Items.Find("stone"), k = -1;
            for (int i = 0; i < T.Buildings.Count && k < 0; i++) if (!T.Buildings[i].Retired && T.Buildings[i].Role == BuildingRole.Extractor && GroundGives(sim, T.Buildings[i], stone) > 0) k = i;
            stoneWhy = ""; if (stone < 0 || k < 0) { stoneWhy = "no row brings stone from this ground"; return list; }
            var row = T.Buildings[k]; float h = row.Size / 2, lane = row.Size % 2 < 0.5f ? 0.5f : 0f;
            if (Barred(row.Name)) { stoneWhy = Words(row.Name) + " is barred"; return list; }
            if (St.Hearthfire.Level < row.Level) { stoneWhy = $"{Words(row.Name)} opens at fire level {row.Level}"; return list; }
            var safe = SafeGrid(); string refusal = "no free safe quarry";
            foreach (var node in Enumerable.Range(0, St.Nodes.High).Where(i => St.Nodes.IsAlive(i) && St.Nodes.Items[i].Item == stone && row.Works(St.Nodes.Items[i].Kind)).OrderBy(i => Vec2.Dist(St.Nodes.Items[i].Pos, toward)))
            {
                var at = St.Nodes.Items[node].Pos;
                if (!safe.Contains(((int)Math.Round(at.x), (int)Math.Round(at.y)))) continue;
                foreach (var head in MineHeads(node, row))   // FTT-504: where the chain would stand its mine (beside the rock from rules 156)
                for (int turn = 0; turn < 8; turn++)
                {
                    var t = TryLayout(new List<LayoutPiece> { LayoutPiece.Building(row.Name, new Vec2(0, 0)), LayoutPiece.Belt(new Vec2(h + 0.5f, lane), new Vec2(h + 1.5f, lane)) }, head, turn & 3, turn >= 4, "stone-source");
                    if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                    var first = t.Pieces[1]; var d = first.To - first.At; float l = Vec2.Dist(first.At, first.To); var along = new Vec2(d.x / l, d.y / l);
                    var s = new StoneSource { Mine = t.Pieces[0].At, Rotation = t.Pieces[0].Rotation, From = first.At - along, Along = along, Rate = MineGives(row, St.Nodes.Items[node]) };
                    for (int i = 0; i < row.Cost.Items.Length; i++) s.Price[row.Cost.Items[i]] = s.Price.GetValueOrDefault(row.Cost.Items[i]) + row.Cost.Counts[i];
                    var cells = CellsOf(t.Pieces[0]); int exit = sim.World.Grid.CellOf(first.At);
                    foreach (int c in cells) for (int side = 0; side < 4; side++) if (sim.World.Neighbour(c, side) is int m && m >= 0 && m != exit && !cells.Contains(m)) s.Touch.Add(m);
                    if (list.Any(o => Vec2.Dist(o.Mine, s.Mine) < 0.1f && Vec2.Dist(o.From, s.From) < 0.1f)) continue;
                    list.Add(s); if (list.Count >= most) return list;
                }
            }
            if (list.Count == 0) stoneWhy = refusal;
            return list;
        }
    }
}
