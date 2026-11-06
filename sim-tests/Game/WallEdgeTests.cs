using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class WallEdgeTests
    {
        static readonly Vec2 A = new Vec2(-40, -40), B = new Vec2(-36, -40);    // two edges of bare ground far from the core

        static Hollowtide.Game.Sim Rich()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("wood", 500));
            sim.Apply(new DebugGive("stone", 500));
            sim.Apply(new DebugGive("plank", 500));
            sim.Apply(new DebugGive("block", 500));
            return sim;
        }

        static int Pile(Hollowtide.Game.Sim s, string item) => s.World.PileOf(s.Content.Tables.Items.Find(item));

        static ref Wall At(Hollowtide.Game.Sim s, int id) { Assert.True(s.World.Walls.TryResolve(id, out int slot)); return ref s.World.Walls.items[slot]; }

        static int[] Line(Hollowtide.Game.Sim s, string kind)
        {
            var r = s.Apply(new PlaceWall(A, B, kind));
            Assert.True(r.Ok, r.Reason);
            return Enumerable.Range(0, s.World.Walls.High).Where(s.World.Walls.IsAlive).Select(i => s.World.Walls.items[i]).Where(w => w.From.y == A.y && w.To.y == A.y).Select(w => w.Id).ToArray();
        }

        static int Price(Hollowtide.Game.Sim s, string wall, string item)
        {
            var w = s.Content.Tables.Walls[s.Content.Tables.FindWall(wall)];
            return (w.FixedCost.IsFree ? w.CostPerTile : w.FixedCost).Count(s.Content.Tables.Items.Find(item));
        }

        [Fact]
        public void A_gate_on_an_edge_of_the_same_material_replaces_it_for_the_gate_price_less_the_wall()
        {
            var sim = Rich();
            var ids = Line(sim, "plank");
            int planks = Pile(sim, "plank"), net = Price(sim, "gate", "plank") - Price(sim, "plank", "plank");
            Assert.True(net > 0);
            var gate = new PlaceWall(A, A + new Vec2(2, 0), "gate");
            var check = sim.Check(gate);
            Assert.True(check.Ok, check.Reason);
            Assert.Equal(net, check.Cost["plank"]);
            Assert.Equal(WallPieceStatus.Ok, check.Plan[0].Status);
            var r = sim.Apply(gate);
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(planks - net, Pile(sim, "plank"));
            Assert.False(sim.World.Walls.TryResolve(ids[0], out _));
            Assert.Equal("gate", sim.State.WallKindName(At(sim, r.Id).Kind));
            Assert.Equal(2, sim.World.Walls.Count);
        }

        [Theory]
        [InlineData("palisade", "wood")]
        [InlineData("stone", "block")]
        public void A_gate_on_an_edge_of_another_material_counts_nothing_off_and_gives_nothing_back(string wall, string item)
        {
            var sim = Rich();
            Line(sim, wall);
            int planks = Pile(sim, "plank"), other = Pile(sim, item), price = Price(sim, "gate", "plank");
            var r = sim.Apply(new PlaceWall(A, A + new Vec2(2, 0), "gate"));
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(price, r.Cost["plank"]);
            Assert.Equal((planks - price, other), (Pile(sim, "plank"), Pile(sim, item)));
        }

        [Fact]
        public void A_gate_on_a_gate_is_skipped()
        {
            var sim = Rich();
            var gate = new PlaceWall(A, A + new Vec2(2, 0), "gate");
            Assert.True(sim.Apply(gate).Ok);
            Assert.False(sim.Check(gate).Ok);
        }

        [Fact]
        public void Stone_over_wood_is_paid_keeps_the_health_share_and_gives_no_wood_back()
        {
            var sim = Rich();
            var ids = Line(sim, "palisade");
            var cap = At(sim, ids[0]).MaxHp;
            At(sim, ids[0]).Hp = cap / 2;
            int wood = Pile(sim, "wood"), blocks = Pile(sim, "block"), price = 2 * Price(sim, "stone", "block");
            var line = new PlaceWall(A, B, "stone");
            var check = sim.Check(line);
            Assert.Equal(new[] { WallPieceStatus.Ok, WallPieceStatus.Ok }, check.Plan.Select(p => p.Status));
            Assert.All(check.Plan, p => Assert.NotEqual(0, p.ReplacesWall));
            Assert.Equal(price, check.Cost["block"]);
            var r = sim.Apply(line);
            Assert.True(r.Ok, r.Reason);
            Assert.Equal((wood, blocks - price), (Pile(sim, "wood"), Pile(sim, "block")));
            Assert.Equal(2, sim.World.Walls.Count);
            ref var w = ref At(sim, r.Id);
            Assert.Equal(w.MaxHp / 2, w.Hp);
            Assert.True(w.MaxHp > cap);
            Assert.Equal("stone", sim.State.WallKindName(w.Kind));
        }

        [Fact]
        public void A_line_never_downgrades_and_pays_nothing_for_what_is_already_there()
        {
            var sim = Rich();
            Line(sim, "stone");
            Assert.All(sim.Check(new PlaceWall(A, B, "palisade")).Plan, p => Assert.Equal(WallPieceStatus.SkippedBuilding, p.Status));
            Assert.All(sim.Check(new PlaceWall(A, B, "stone")).Plan, p => Assert.Equal(WallPieceStatus.SkippedBuilding, p.Status));
        }

        [Fact]
        public void Stone_is_not_laid_over_a_gate()
        {
            var sim = Rich();
            sim.Apply(new PlaceWall(A, A + new Vec2(2, 0), "gate"));
            Assert.Equal(WallPieceStatus.SkippedBuilding, sim.Check(new PlaceWall(A, B, "stone")).Plan[0].Status);
        }

        [Fact]
        public void The_stone_level_rule_still_holds_over_wood()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { IgnoreFog = true, StartLevel = 1 });
            sim.Apply(new DebugGive("wood", 500));
            sim.Apply(new DebugGive("stone", 500));
            Assert.True(sim.Apply(new PlaceWall(A, B, "palisade")).Ok);
            Assert.False(sim.Check(new PlaceWall(A, B, "stone")).Ok);
        }

        [Fact]
        public void Undoing_an_upgrade_brings_the_wood_back_at_the_same_share_and_refunds_the_blocks()
        {
            var sim = Rich();
            var ids = Line(sim, "palisade");
            var cap = At(sim, ids[0]).MaxHp;
            At(sim, ids[0]).Hp = cap / 2;
            At(sim, ids[1]).Hp = cap / 2;
            int wood = Pile(sim, "wood"), blocks = Pile(sim, "block"), price = Price(sim, "stone", "block");
            int up = sim.Apply(new PlaceWall(A, B, "stone")).Id;
            var r = sim.Apply(new UndoWallUpgrade(up));
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(price, r.Refund["block"]);
            Assert.Equal((wood, blocks - price), (Pile(sim, "wood"), Pile(sim, "block"))); // the other edge is still stone
            ref var w = ref At(sim, r.Id);
            Assert.Equal("palisade", sim.State.WallKindName(w.Kind));
            Assert.Equal((cap, cap / 2, -1), (w.MaxHp, w.Hp, w.UpgradedFrom));
            Assert.Equal(2, sim.World.Walls.Count);
        }

        [Fact]
        public void Only_an_upgraded_wall_can_be_undone_and_a_save_replays_the_undo()
        {
            var sim = Rich();
            var ids = Line(sim, "palisade");
            Assert.False(sim.Apply(new UndoWallUpgrade(ids[0])).Ok);
            int up = sim.Apply(new PlaceWall(A, B, "stone")).Id;
            G.Run(sim, 3);
            Assert.True(sim.Apply(new UndoWallUpgrade(up)).Ok);
            G.Run(sim, 3);
            Assert.False(Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), sim.SaveText(), new SimOptions { IgnoreFog = true, StartLevel = 5 }).ResumeDiffers);
        }

        // ----- the short way -----

        static World Boxed(bool seeks)
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].SeeksWeakSpot = seeks;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(33, 33), 0, -1));
            w.Line(TinyGame.Fence, new Vec2(20, 26), new Vec2(20, 40));          // a short wall across the straight road, easy to walk round
            return w;
        }

        [Fact]
        public void A_walker_goes_straight_through_a_wall_and_one_that_seeks_a_weak_spot_goes_round()
        {
            bool Straight(bool seeks)
            {
                var w = Boxed(seeks);
                w.Step(new EventBuffer(4096));
                var road = w.WalkerRoad(TinyGame.Walker, new Vec2(3, 33));
                return road.Any(p => System.Math.Abs(p.x - 19) < 0.1f && p.y > 27 && p.y < 39) && road.Any(p => System.Math.Abs(p.x - 21) < 0.1f && p.y > 27 && p.y < 39);
            }
            Assert.True(Straight(false));
            Assert.False(Straight(true));
        }

        [Fact]
        public void The_road_shown_to_the_player_runs_through_a_wall_set_across_it()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Tick();
            var before = sim.State.EnemyRoad[0].Points.ToArray();
            var mid = before[before.Length / 2];
            var ahead = before[before.Length / 2 + 1];
            sim.Apply(new DebugGive("wood", 500));
            // A wall on the edge the road crosses, along both sides of it.
            var e = (mid + ahead) * 0.5f;
            bool eastWest = System.Math.Abs(ahead.y - mid.y) < 0.1f;
            Assert.True(eastWest || System.Math.Abs(ahead.x - mid.x) < 0.1f);    // a straight stretch of road
            var r = eastWest ? new PlaceWall(e + new Vec2(0, -7 + 1), e + new Vec2(0, 7 - 1), "palisade") : new PlaceWall(e + new Vec2(-7 + 1, 0), e + new Vec2(7 - 1, 0), "palisade");
            Assert.True(sim.Apply(r).Ok);
            G.Run(sim, 2);
            Assert.Contains(mid, sim.State.EnemyRoad[0].Points);
            Assert.Contains(ahead, sim.State.EnemyRoad[0].Points);
        }

        [Fact]
        public void The_flag_comes_from_content_and_defaults_to_off()
        {
            var c = G.Content();
            var t = GameContent.Build(c).Tables;
            Assert.All(t.Enemies, k => Assert.False(k.SeeksWeakSpot));
            ((Newtonsoft.Json.Linq.JObject)c.Enemies["runner"])["seeksWeakSpot"] = true;
            t = GameContent.Build(c).Tables;
            Assert.True(t.Enemies[t.FindEnemy("runner")].SeeksWeakSpot);
        }

        // ----- the tutorial's road and tower -----

        static Hollowtide.Game.Sim Tutorial() => Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { Tutorial = true });

        [Fact]
        public void The_tutorial_shows_one_road_from_its_spawn_place_to_the_core()
        {
            var sim = Tutorial();
            sim.Tick();
            var road = Assert.Single(sim.State.EnemyRoad);
            Assert.True(road.Known);
            Assert.False(road.Open);                                             // no night yet
            Assert.True(Vec2.Dist(road.Points[0], sim.Content.Tutorial.Places["spawn"].Pos) <= 2);
            Assert.True(Vec2.Dist(road.Points[road.Points.Count - 1], sim.State.Hearthfire.Pos) <= 2);
        }

        [Fact]
        public void The_tower_place_follows_the_tower_once_one_stands()
        {
            var sim = Tutorial();
            var spot = sim.Content.Tutorial.Places["towerSpot"].Pos;
            Assert.Equal(spot, sim.PlacePos("towerSpot"));
            var built = new Vec2(19, 11);
            sim.World.AddBuilding(sim.Content.Tables.FindBuilding("arrow_tower"), built, 0, -1);
            Assert.Equal(built, sim.PlacePos("towerSpot"));
            Assert.Equal(sim.Content.Tutorial.Places["fork"].Pos, sim.PlacePos("fork"));
        }

        // ----- a merge laid before the piece that feeds it -----

        static PlaceBelt Belt(params Vec2[] points) => new PlaceBelt(new System.Collections.Generic.List<Vec2>(points));

        [Fact]
        public void A_piece_laid_beside_a_merge_on_a_belts_first_tile_feeds_it()
        {
            var sim = Rich();
            var w = sim.World;
            Vec2 first = new Vec2(-39, -41), piece = new Vec2(-39, -39);
            Assert.True(sim.Apply(Belt(first, first + new Vec2(14, 0))).Ok);
            G.Run(sim, 2);
            var merge = sim.Apply(new PlaceBuilding("belt_merge", first, 270));
            Assert.True(merge.Ok, merge.Reason);
            G.Run(sim, 2);
            var r = sim.Apply(new PlaceBeltPiece(piece, 1));                     // east, as the screen sends it
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(2, w.TileOut(w.Grid.CellOf(piece)));                    // it turned south, into the merge
            G.Run(sim, 2);
            w.Buildings.TryResolve(merge.Id, out int m);
            Assert.Equal((1, 1), (w.Buildings.items[m].InPieceCount, w.Buildings.items[m].OutWayCount));
        }

        [Fact]
        public void A_piece_with_no_merge_beside_it_stays_as_asked()
        {
            var sim = Rich();
            var at = new Vec2(-39, -39);
            Assert.True(sim.Apply(new PlaceBeltPiece(at, 1)).Ok);
            Assert.Equal(1, sim.World.TileOut(sim.World.Grid.CellOf(at)));
        }

        [Fact]
        public void A_piece_with_a_tile_ahead_keeps_its_way_past_a_merge()
        {
            var sim = Rich();
            var w = sim.World;
            Vec2 first = new Vec2(-39, -41), piece = new Vec2(-39, -39);
            Assert.True(sim.Apply(Belt(first, first + new Vec2(14, 0))).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("belt_merge", first, 270)).Ok);
            Assert.True(sim.Apply(Belt(piece + new Vec2(2, 0), piece + new Vec2(14, 0))).Ok);
            Assert.True(sim.Apply(new PlaceBeltPiece(piece, 1)).Ok);
            Assert.Equal(1, w.TileOut(w.Grid.CellOf(piece)));
        }

        [Fact]
        public void A_belt_drawn_from_an_open_end_into_a_merge_turns_the_end_for_free()
        {
            var sim = Rich();
            var w = sim.World;
            Vec2 mid = new Vec2(-37, -41), end = new Vec2(-37, -39);
            Assert.True(sim.Apply(Belt(mid + new Vec2(-4, 0), mid + new Vec2(14, 0))).Ok);
            var merge = sim.Apply(new PlaceBuilding("belt_merge", mid, 90));
            Assert.True(merge.Ok, merge.Reason);
            Assert.True(sim.Apply(Belt(end + new Vec2(-4, 0), end + new Vec2(2, 0))).Ok); // runs east along the row above, past the merge
            Assert.True(sim.Apply(new Remove(w.BeltPieces.items[w.BeltOn(w.Grid.CellOf(end + new Vec2(2, 0)))].Id)).Ok); // now it stops over it, aimed east
            Assert.Equal(1, w.TileOut(w.Grid.CellOf(end)));
            int wood = Pile(sim, "wood");
            var r = sim.Apply(Belt(end, mid));
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(wood, Pile(sim, "wood"));
            Assert.Equal(2, w.TileOut(w.Grid.CellOf(end)));
            G.Run(sim, 2);
            w.Buildings.TryResolve(merge.Id, out int m);
            Assert.Equal(2, w.Buildings.items[m].InPieceCount);
        }
    }
}
