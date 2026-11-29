using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 13 Nov evening (Yassine's piece beside a lumber camp: the ghost took from the camp on its flank, the built piece ran straight): what
    // Check(PlaceBeltPiece) shows for the new tile is what Apply builds, beside buildings that give on any side and next to other belts.
    public class BeltPiecePreviewTests
    {
        static (BeltTile shown, BeltTile built)? Try(Hollowtide.Game.Sim sim, Vec2 at, int side)
        {
            var check = sim.Check(new PlaceBeltPiece(at, side));
            if (!check.Ok) return null;
            var shown = check.Tiles.First(t => t.IsNew);
            if (!sim.Apply(new PlaceBeltPiece(at, side)).Ok) return null;
            sim.Tick();
            var built = sim.State.BeltTiles.Last(t => Vec2.DistSq(t.Pos, shown.Pos) < 0.01f && !t.Bridge);
            return (shown, built);
        }

        /// <summary>A rich game with lumber camps on the map's first woods nodes; the camps' positions.</summary>
        static (Hollowtide.Game.Sim sim, List<Vec2> camps) Camps(int count)
        {
            var sim = G.Rich();
            var camps = new List<Vec2>();
            for (int s = 0; s < sim.World.Nodes.High && camps.Count < count; s++)
            {
                if (!sim.World.Nodes.IsAlive(s) || sim.State.NodeKindName(sim.World.Nodes.items[s].Kind) != "woods") continue;
                var p = sim.World.Nodes.items[s].Pos;
                if (G.SpotAt(sim, "lumber_camp", new Vec2((float)System.Math.Round(p.x), (float)System.Math.Round(p.y))) is not Vec2 at) continue;   // from rules 156 beside the tree
                if (camps.Any(c => Vec2.Dist(c, at) < 6f)) continue;
                if (sim.Apply(new PlaceBuilding("lumber_camp", at, 0)).Ok) camps.Add(at);
            }
            G.Run(sim, 20 * 6);
            return (sim, camps);
        }

        [Fact]
        public void A_piece_laid_beside_a_lumber_camp_is_built_as_its_ghost_showed()
        {
            // His case (log 2026-11-13-202101-valley, tick 475): a camp at (-7, -51), a piece on (-5.5, -50.5), the tile on its east flank.
            int tried = 0;
            foreach (var off in new[] { new Vec2(1.5f, 0.5f), new Vec2(1.5f, -0.5f), new Vec2(-1.5f, 0.5f), new Vec2(0.5f, 1.5f), new Vec2(-0.5f, -1.5f) })
                for (int side = 0; side < 4; side++)
                {
                    var (s2, c2) = Camps(1);
                    Assert.NotEmpty(c2);
                    var at = c2[0] + off;
                    var r = Try(s2, at, side);
                    if (r == null) continue;
                    tried++;
                    Assert.True(r.Value.shown.FromSide == r.Value.built.FromSide && r.Value.shown.ToSide == r.Value.built.ToSide,
                        $"at {at} toward {side}: shown {r.Value.shown.FromSide}->{r.Value.shown.ToSide}, built {r.Value.built.FromSide}->{r.Value.built.ToSide}");
                }
            Assert.True(tried > 4, $"only {tried} pieces could be laid beside the camp");
        }

        [Fact]
        public void Four_hundred_random_pieces_round_camps_and_belts_are_built_as_shown()
        {
            var rng = new System.Random(13);
            var (sim, camps) = Camps(3);
            Assert.NotEmpty(camps);
            int laid = 0;
            for (int i = 0; i < 400; i++)
            {
                var c = camps[rng.Next(camps.Count)];
                var at = sim.SnapTile(c + new Vec2(rng.Next(-5, 6), rng.Next(-5, 6)));
                var r = Try(sim, at, rng.Next(4));
                if (r == null) continue;
                laid++;
                Assert.True(r.Value.shown.FromSide == r.Value.built.FromSide && r.Value.shown.ToSide == r.Value.built.ToSide,
                    $"piece {i} at {at}: shown {r.Value.shown.FromSide}->{r.Value.shown.ToSide}, built {r.Value.built.FromSide}->{r.Value.built.ToSide}");
            }
            Assert.True(laid > 40, $"only {laid} pieces laid");
        }
    }
}
