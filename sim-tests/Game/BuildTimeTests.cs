using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 7 Nov morning: building happens in a wide circle around the hero, takes time, and so does taking down. T(x, y) is the
    // centre of tile (x, y); the hero starts just south of the Hearthfire. These tests read the shipping content, numbers read from it.
    [Xunit.Collection(Hollowtide.Sim.Tests.Alone.Name)] // counts its own thread's bytes: runs with nothing beside it
    public class BuildTimeTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public BuildTimeTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);
        const int Second = 20;

        static Hollowtide.Game.Sim Real(MapData map = null, ulong seed = 1)
        {
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = World.RulesPlanksOwn; });   // the build circle before rules 25 (HeroBuildRangeTests)
            var sim = Hollowtide.Game.Sim.Create(map ?? G.Treeless(), GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), seed, o);
            foreach (var item in new[] { "wood", "stone", "iron", "plank", "block", "coal", "lapis", "arrow" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        static int Ticks(float seconds) => (int)Math.Round(seconds * Second);

        static float Seconds(Hollowtide.Game.Sim sim, string building) => sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(building)].BuildSeconds;

        static ref Building B(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return ref sim.World.Buildings.items[s]; }

        // ----- the circle -----

        [Fact]
        public void Content_gives_a_circle_of_forty_tiles_and_a_time_on_every_row()
        {
            var sim = Real();
            Assert.Equal(40f, sim.State.BuildRadius);
            foreach (var b in sim.Content.Tables.Buildings) if (b.Name != "hearthfire") Assert.True(b.BuildSeconds > 0, b.Name);
            foreach (var w in sim.Content.Tables.Walls) Assert.True(w.BuildSeconds > 0, w.Name);
            Assert.True(sim.Content.Tables.Belt.BuildSeconds > 0);
            Assert.True(sim.Content.NodeCutSeconds["woods"] > 0);
        }

        [Fact]
        public void Nothing_is_placed_past_the_circle_and_the_admin_slider_moves_it()
        {
            var sim = Real();
            sim.Apply(new DebugBuildRadius(10));
            var far = T(10, 3);
            Assert.False(sim.State.InBuildCircle(far));
            Assert.Equal(Reasons.TooFar, sim.Check(new PlaceBuilding("arrow_tower", far, 0)).Reason);
            Assert.Equal(Reasons.TooFar, sim.Check(new PlaceBuilding("belt_junction", far, 0)).Reason);
            Assert.Equal(Reasons.TooFar, sim.Check(new PlaceBeltPiece(far, 1)).Reason);
            Assert.Equal(Reasons.TooFar, sim.Check(new PlaceBelt(L(T(10, 3), T(14, 3)))).Reason);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", G.Foot(3, 3, 2), 0)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", far, 0)).Ok, "0 is off");
            Assert.Equal(0f, sim.State.BuildRadius);
            Assert.Equal(Reasons.BadShape, sim.Check(new DebugBuildRadius(-1)).Reason);
            Assert.Equal(Reasons.BadShape, sim.Check(new DebugBuildRadius(float.NaN)).Reason);
        }

        [Fact]
        public void Take_down_is_refused_past_the_circle_too()
        {
            var sim = Real();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 3, 2), 0)).Id;
            int wall = sim.Apply(new PlaceWall(T(10, 5) + new Vec2(-1, 1), T(10, 5) + new Vec2(1, 1), "palisade")).Id;
            sim.Apply(new DebugBuildRadius(10));
            Assert.Equal(Reasons.TooFar, sim.Check(new Remove(id)).Reason);
            Assert.Equal(Reasons.TooFar, sim.Check(new Remove(wall)).Reason);
        }

        [Fact]
        public void A_far_answer_still_says_what_it_would_cost()
        {
            // 15 Nov, ui: the group panel sums the price from the first frame of a far box selection, so too_far carries the price.
            var sim = Real();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 3, 2), 0)).Id;
            G.Run(sim, Ticks(Seconds(sim, "arrow_tower")) + 1);
            B(sim, id).Hp = 0;
            G.Run(sim, 3);
            Assert.True(B(sim, id).Wrecked);
            var near = sim.Check(new Rebuild(id));
            Assert.True(near.Ok, near.ToString());
            Assert.NotEmpty(near.Cost);
            sim.Apply(new DebugBuildRadius(10));
            var far = sim.Check(new Rebuild(id));
            Assert.Equal(Reasons.TooFar, far.Reason);
            Assert.Equal(near.Cost, far.Cost);
            Assert.NotNull(far.Pays);
            var wall = sim.Check(new PlaceWall(new Vec2(20, 8), new Vec2(30, 8), "palisade"));
            Assert.Equal(Reasons.TooFar, wall.Reason);
            Assert.NotEmpty(wall.Cost);
            sim.Apply(new DebugBuildRadius(0));
            Assert.Equal(wall.Cost, sim.Check(new PlaceWall(new Vec2(20, 8), new Vec2(30, 8), "palisade")).Cost);
        }

        [Fact]
        public void A_belt_drawn_across_the_edge_lays_only_the_tiles_inside()
        {
            var sim = Real();
            sim.Apply(new DebugBuildRadius(10));
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            var r = sim.Apply(new PlaceBelt(L(T(1, 3), T(9, 3))));
            Assert.True(r.Ok, r.ToString());
            Assert.True(r.CutAtCircle);
            Assert.True(r.Points.All(p => sim.State.InBuildCircle(p)));
            Assert.True(sim.World.TileOut(sim.World.Grid.CellOf(T(1, 3))) >= 0);
            Assert.True(sim.World.TileOut(sim.World.Grid.CellOf(T(9, 3))) < 0, "past the edge nothing is laid");
            Assert.Equal(r.Points.Count, sim.World.BeltPieces.Count);
            Assert.True(sim.World.PileOf(sim.State.ItemIndex("wood")) >= wood - r.Points.Count, "only those tiles are paid");
            Assert.False(sim.Check(new PlaceBelt(L(T(1, 5), T(3, 5)))).CutAtCircle);
        }

        [Fact]
        public void A_wall_drawn_across_the_edge_lays_only_the_pieces_inside_and_marks_the_others()
        {
            var sim = Real();
            sim.Apply(new DebugBuildRadius(10));
            var r = sim.Apply(new PlaceWall(new Vec2(2, 4), new Vec2(20, 4), "palisade"));
            Assert.True(r.Ok, r.ToString());
            var outside = r.Plan.Where(p => p.Reason == Reasons.TooFar).ToList();
            Assert.NotEmpty(outside);
            Assert.Equal(r.Plan.Count(p => p.Status == WallPieceStatus.Ok), sim.World.Walls.Count);
            Assert.True(outside.All(p => !sim.State.InBuildCircle((p.From + p.To) * 0.5f)));
            sim.Apply(new DebugBuildRadius(1));
            Assert.Equal(Reasons.TooFar, sim.Check(new PlaceWall(new Vec2(20, 8), new Vec2(30, 8), "palisade")).Reason);
        }

        [Fact]
        public void The_circle_goes_with_the_hero_and_waits_on_the_fire_while_he_is_dead()
        {
            var sim = Real();
            sim.Apply(new DebugBuildRadius(10));
            var far = T(10, 3);
            sim.World.Units.TryResolve(sim.State.Hero.Id, out int h);
            sim.World.Units.x[h] = far.x; sim.World.Units.y[h] = far.y;
            Assert.True(sim.State.InBuildCircle(far));
            Assert.False(sim.State.InBuildCircle(T(0, 3) + new Vec2(-10, 0)));
            sim.World.Units.hp[h] = 0;
            G.Run(sim, 3);
            Assert.Equal(HeroState.Dead, sim.State.Hero.State);
            Assert.False(sim.State.InBuildCircle(far));
            Assert.True(sim.State.InBuildCircle(sim.State.Hearthfire.Pos));
        }

        [Fact]
        public void An_outposts_sight_is_a_build_circle_once_it_has_risen()
        {
            var sim = Real();
            sim.Apply(new DebugBuildRadius(10));
            var place = sim.Apply(new PlaceBuilding("outpost", G.Foot(5, 3, 2), 0));
            Assert.True(place.Ok, place.ToString());
            var far = T(10, 3);
            Assert.Equal(Reasons.TooFar, sim.Check(new PlaceBuilding("arrow_tower", far, 0)).Reason);
            G.Run(sim, Ticks(Seconds(sim, "outpost")) + 1);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", far, 0)).Ok);
        }

        [Fact]
        public void The_equilibrium_world_has_no_circle_and_what_a_map_places_stands_finished()
        {
            string text = File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "equilibrium.json"));
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(text, "maps/equilibrium"), G.RealContent(), 1);
            Assert.Equal(0f, sim.State.BuildRadius);
            Assert.Equal(0, sim.State.Sites.Length);
            Assert.True(sim.World.Buildings.Count > 1);
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s)) Assert.False(sim.World.Buildings.items[s].Rising);
            for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) Assert.False(sim.World.Walls.items[s].Rising);
        }

        // ----- frames -----

        [Fact]
        public void A_frame_is_paid_at_once_blocks_has_a_tenth_of_its_hit_points_and_takes_nothing()
        {
            var sim = Real();
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0));
            Assert.True(r.Ok, r.ToString());
            Assert.True(sim.World.PileOf(sim.State.ItemIndex("wood")) < wood);
            ref Building b = ref B(sim, r.Id);
            Assert.True(b.Rising);
            Assert.Equal(b.MaxHp * 0.1f, b.Hp, 3);
            Assert.Equal(Reasons.Blocked, sim.Check(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Reason);
            Assert.False(sim.World.Accepts(b, sim.State.ItemIndex("wood")));
            Assert.Equal(0f, sim.State.BuildProgress(r.Id));
            Assert.Equal(Reasons.Busy, sim.Check(new MoveBuilding(r.Id, T(6, 3), 0)).Reason);
        }

        [Fact]
        public void A_frame_rises_on_time_with_the_hero_gone_and_says_so()
        {
            var sim = Real();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Id;
            int ticks = Ticks(Seconds(sim, "arrow_tower"));
            var started = sim.Tick().ToArray();
            Assert.Contains(started, e => e.Type == (int)EventType.BuildStarted && e.Id == id);
            sim.Apply(new DebugBuildRadius(1));                                                // far from any circle now: it keeps rising
            var half = G.Run(sim, ticks / 2 - 1);
            Assert.DoesNotContain(half, e => e.Type == (int)EventType.BuildDone);
            Assert.Equal(0.5f, sim.State.BuildProgress(id), 1);
            Assert.Equal(1, sim.State.Sites.Length);
            var ev = G.Run(sim, ticks / 2 + 1);
            Assert.Contains(ev, e => e.Type == (int)EventType.BuildDone && e.Id == id);
            ref Building b = ref B(sim, id);
            Assert.False(b.Rising);
            Assert.Equal(b.MaxHp, b.Hp);
            Assert.Equal(1f, sim.State.BuildProgress(id));
            Assert.Equal(0, sim.State.Sites.Length);
            Assert.True(sim.World.Accepts(b, sim.State.ItemIndex("wood")));
        }

        [Fact]
        public void A_frame_hurt_while_rising_keeps_the_hurt()
        {
            var sim = Real();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Id;
            B(sim, id).Hp -= 5f;
            G.Run(sim, Ticks(Seconds(sim, "arrow_tower")) + 1);
            ref Building b = ref B(sim, id);
            Assert.Equal(b.MaxHp - 5f, b.Hp, 2);
        }

        [Fact]
        public void A_frame_broken_by_enemies_is_a_plain_ruin_and_leaves_the_clock()
        {
            var sim = Real();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Id;
            B(sim, id).Hp = 0;
            G.Run(sim, 3);
            ref Building b = ref B(sim, id);
            Assert.True(b.Wrecked);
            Assert.False(b.Rising);
            Assert.Equal(0, sim.State.Sites.Length);
            Assert.True(sim.Check(new Rebuild(id)).Ok);
        }

        [Fact]
        public void Belts_junctions_and_walls_rise_too_and_a_frame_of_belt_carries_nothing()
        {
            var sim = Real();
            var belt = sim.Apply(new PlaceBelt(L(T(1, 3), T(4, 3))));
            var junction = sim.Apply(new PlaceBuilding("belt_junction", T(1, 6), 0));
            var wall = sim.Apply(new PlaceWall(new Vec2(2, 18), new Vec2(4, 18), "palisade"));
            Assert.True(belt.Ok && junction.Ok && wall.Ok);
            var w = sim.World;
            Assert.True(w.BeltPieces.TryResolve(belt.Id, out int bs) && w.BeltPieces.items[bs].Rising);
            Assert.True(w.Buildings.TryResolve(junction.Id, out int js) && w.Buildings.items[js].Rising);
            Assert.True(w.Walls.TryResolve(wall.Id, out int ws) && w.Walls.items[ws].Rising);
            Assert.Equal(w.Walls.items[ws].MaxHp * 0.1f, w.Walls.items[ws].Hp, 3);
            Assert.Equal(Reasons.Busy, sim.Check(new RepairWall(wall.Id)).Reason);
            Assert.True(sim.State.Sites.Length >= 6);
            G.Run(sim, Ticks(w.Tables.Walls[w.Walls.items[ws].Kind].BuildSeconds) + Ticks(1f));
            Assert.False(w.BeltPieces.items[bs].Rising);
            Assert.False(w.Buildings.items[js].Rising);
            Assert.False(w.Walls.items[ws].Rising);
            Assert.Equal(w.Walls.items[ws].MaxHp, w.Walls.items[ws].Hp);
            Assert.Equal(0, sim.State.Sites.Length);
        }

        [Fact]
        public void A_rising_frame_holds_up_a_camp_and_its_belt_and_then_both_run()
        {
            var sim = Real(G.Map());
            var woods = sim.Map.Nodes.First(n => n.Kind == "woods" && Vec2.Dist(n.Pos, sim.Map.Hearthfire) < 30);
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", woods.Pos, 0));
            Assert.True(camp.Ok, camp.ToString());
            var ev = G.Run(sim, Ticks(Seconds(sim, "lumber_camp")) - 2);
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.ItemProduced);
            Assert.Contains(G.Run(sim, Second * 20), e => e.Type == (int)EventType.ItemProduced && e.Id == camp.Id);
        }

        // ----- taking down -----

        [Fact]
        public void Take_down_takes_half_the_time_keeps_it_working_and_refunds_at_the_end()
        {
            var sim = Real();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Id;
            G.Run(sim, Ticks(Seconds(sim, "arrow_tower")) + 1);
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            var r = sim.Apply(new Remove(id));
            Assert.True(r.Ok, r.ToString());
            Assert.Empty(r.Refund);
            Assert.Equal(wood, sim.World.PileOf(sim.State.ItemIndex("wood")));
            int ticks = Ticks(Seconds(sim, "arrow_tower") / 2);
            Assert.Contains(sim.Tick().ToArray(), e => e.Type == (int)EventType.TakeDownStarted && e.Id == id);
            G.Run(sim, ticks / 2 - 1);
            Assert.Equal(0.5f, sim.State.TakeDownProgress(id), 1);
            ref Building b = ref B(sim, id);
            Assert.False(b.Rising);
            Assert.True(sim.World.Accepts(b, sim.State.ItemIndex("wood")), "it stays working until it is gone");
            var ev = G.Run(sim, ticks / 2 + 1);
            Assert.Contains(ev, e => e.Type == (int)EventType.TakeDownDone && e.Id == id);
            Assert.False(sim.World.Buildings.TryResolve(id, out _));
            Assert.True(sim.World.PileOf(sim.State.ItemIndex("wood")) > wood, "the refund came");
            Assert.Equal(0, sim.State.Sites.Length);
        }

        [Fact]
        public void A_second_take_down_is_refused_and_cancel_take_down_keeps_it_with_no_refund()
        {
            var sim = Real();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Id;
            G.Run(sim, Ticks(Seconds(sim, "arrow_tower")) + 1);
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            sim.Apply(new Remove(id));
            G.Run(sim, 5);
            Assert.Equal(Reasons.AlreadyComingDown, sim.Apply(new Remove(id)).Reason);        // 12 Nov: a second click never cancels
            Assert.True(sim.Apply(new CancelTakeDown(id)).Ok);                                 // Undo does
            Assert.Contains(sim.Tick().ToArray(), e => e.Type == (int)EventType.TakeDownCancelled && e.Id == id);
            Assert.Equal(Reasons.NotComingDown, sim.Apply(new CancelTakeDown(id)).Reason);
            Assert.Equal(0f, sim.State.TakeDownProgress(id));
            G.Run(sim, Second * 10);
            Assert.True(sim.World.Buildings.TryResolve(id, out _));
            Assert.Equal(wood, sim.World.PileOf(sim.State.ItemIndex("wood")));
        }

        [Fact]
        public void A_frame_taken_down_mid_rise_goes_at_once_with_the_whole_price_back()
        {
            var sim = Real();
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Id;
            G.Run(sim, 5);
            var r = sim.Apply(new Remove(id));
            Assert.True(r.Ok, r.ToString());
            Assert.NotEmpty(r.Refund);
            Assert.False(sim.World.Buildings.TryResolve(id, out _));
            Assert.Equal(wood, sim.World.PileOf(sim.State.ItemIndex("wood")));
            Assert.Equal(0, sim.State.Sites.Length);
            Assert.Contains(sim.Tick().ToArray(), e => e.Type == (int)EventType.TakeDownDone && e.Id == id);
        }

        [Fact]
        public void A_tree_takes_its_cut_seconds_and_gives_nothing_and_cancel_saves_it()
        {
            var sim = Real(G.Map());
            int tree = 0;
            var nodes = sim.State.Nodes;
            for (int s = 0; s < nodes.High && tree == 0; s++)
                if (nodes.IsAlive(s) && nodes.Items[s].Kind >= 0 && sim.World.Blocks(nodes.Items[s].Kind) && Vec2.Dist(nodes.Items[s].Pos, sim.Map.Hearthfire) < 30) tree = nodes.Items[s].Id;
            Assert.NotEqual(0, tree);
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            int ticks = Ticks(sim.Content.NodeCutSeconds["woods"]);
            Assert.True(sim.Apply(new Remove(tree)).Ok);
            G.Run(sim, ticks / 2);
            Assert.True(sim.World.Nodes.TryResolve(tree, out _));
            Assert.True(sim.State.TakeDownProgress(tree) > 0);
            Assert.Equal(Reasons.AlreadyComingDown, sim.Apply(new Remove(tree)).Reason);
            Assert.True(sim.Apply(new CancelTakeDown(tree)).Ok);                               // called off
            G.Run(sim, ticks * 2);
            Assert.True(sim.World.Nodes.TryResolve(tree, out _));
            Assert.True(sim.Apply(new Remove(tree)).Ok);
            var ev = G.Run(sim, ticks + 1);
            Assert.False(sim.World.Nodes.TryResolve(tree, out _));
            Assert.Contains(ev, e => e.Type == (int)EventType.NodeRemoved && e.Id == tree);
            Assert.Contains(ev, e => e.Type == (int)EventType.TakeDownDone && e.Id == tree);
            Assert.Equal(wood, sim.World.PileOf(sim.State.ItemIndex("wood")));
        }

        [Fact]
        public void A_belt_run_comes_down_tile_by_tile_on_the_clock_and_a_second_click_is_refused()
        {
            var sim = Real();
            int first = sim.Apply(new PlaceBelt(L(T(1, 3), T(4, 3)))).Id;
            G.Run(sim, Second * 2);
            int tiles = sim.World.BeltPieces.Count;
            Assert.True(sim.Apply(new RemoveBeltRun(first)).Ok);
            Assert.Equal(tiles, sim.State.Sites.Length);
            Assert.Equal(Reasons.AlreadyComingDown, sim.Apply(new RemoveBeltRun(first)).Reason);
            Assert.Equal(tiles, sim.State.Sites.Length);
            G.Run(sim, Second * 2);
            Assert.Equal(0, sim.World.BeltPieces.Count);
        }

        // ----- the rules every tick keeps -----

        [Fact]
        public void The_same_commands_grow_and_fell_the_same_world_and_a_save_comes_back()
        {
            ulong Play(Hollowtide.Game.Sim sim)
            {
                int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0)).Id;
                sim.Apply(new PlaceBelt(L(T(1, 5), T(6, 5))));
                G.Run(sim, Second * 2);
                sim.Apply(new PlaceWall(new Vec2(2, 18), new Vec2(8, 18), "palisade"));
                G.Run(sim, Second * 3);
                sim.Apply(new Remove(id));
                G.Run(sim, 7);
                return sim.Hash();
            }
            var one = Real();
            Assert.Equal(Play(one), Play(Real()));
            Assert.NotEqual(0, one.State.Sites.Length);

            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = World.RulesPlanksOwn; });   // the build circle before rules 25 (HeroBuildRangeTests)
            var played = Hollowtide.Game.Sim.Create(G.Treeless(), G.RealContent(), 1, o);
            foreach (var item in new[] { "wood", "stone" }) played.Apply(new DebugGive(item, 500));
            Play(played);
            var back = Hollowtide.Game.Sim.Resume(played.Map, G.RealContent(), played.SaveText(), o);
            Assert.False(back.ResumeDiffers);
            Assert.Equal(played.Hash(), back.Hash());
        }

        [Fact]
        public void A_tick_with_frames_on_the_clock_allocates_nothing()
        {
            var sim = Real();
            sim.Apply(new PlaceWall(new Vec2(2, 18), new Vec2(10, 18), "gate"));
            sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 3, 2), 0));
            G.Run(sim, 2);
            Assert.True(sim.State.Sites.Length > 0);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10; i++) sim.Tick();
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(sim.State.Sites.Length > 0, "still on the clock at the end");
            Assert.Equal(0, after - before);
        }

        [Fact]
        public void A_bot_builds_past_the_circle_and_its_things_rise_in_time()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.RealContent(), 1, TestGame.Options(so => so.MaxRing = 0));
            var bot = new Bot(sim);
            Assert.Equal(0f, sim.State.BuildRadius);
            bool frames = false;
            for (int i = 0; i < Second * 120; i++) { bot.Step(); sim.Tick(); frames |= sim.State.Sites.Length > 0; }
            Assert.True(frames, "what it placed started as frames");
            Assert.DoesNotContain(bot.Log, l => l.Contains(Reasons.TooFar));
        }

        [Fact]
        public void At_night_the_circle_shrinks_to_the_bow_s_range_and_by_day_it_comes_back()
        {
            // 14 Nov, Yassine: "the zone of building of the hero during the night should be very small, like his range of bow".
            var sim = Real();
            Assert.Equal(40f, sim.State.BuildRadius);
            float bow = sim.Content.Hero.BowRange / GameContent.TileSize;
            Assert.Equal(sim.Content.Hero.BowRange, sim.Content.Hero.NightBuildRadius);           // no number in hero.json: the bow's range
            var centre = sim.State.BuildCentre;
            Vec2? Spot(float tiles)
            {
                // A free tile about that far from the hero, the junction taking it by day.
                for (int a = 0; a < 16; a++)
                {
                    double ang = a * Math.PI / 8;
                    var p = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(centre + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * tiles * GameContent.TileSize));
                    if (sim.Check(new PlaceBuilding("belt_junction", p, 0)).Ok) return p;
                }
                return null;
            }
            var near = Spot(bow - 3).Value;
            var mid = Spot(20).Value;
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.Equal(bow, sim.State.BuildRadius);
            Assert.Equal(centre, sim.State.BuildCentre);
            Assert.True(sim.Check(new PlaceBuilding("belt_junction", near, 0)).Ok, "inside the bow's range at night");
            Assert.Equal(Reasons.TooFarAtNight, sim.Check(new PlaceBuilding("belt_junction", mid, 0)).Reason);
            Assert.Equal(Reasons.TooFarAtNight, sim.Check(new PlaceBelt(L(mid, mid + new Vec2(3, 0)))).Reason);
            Assert.Equal(Reasons.TooFar, sim.Check(new PlaceBuilding("belt_junction", centre + new Vec2(60, 0), 0)).Reason);   // past the day's circle too
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            Assert.Equal(40f, sim.State.BuildRadius);
            Assert.True(sim.Check(new PlaceBuilding("belt_junction", mid, 0)).Ok, "by day the wide circle again");
        }

        [Fact]
        public void With_the_circle_off_night_changes_nothing()
        {
            var sim = Real();
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.Equal(0f, sim.State.BuildRadius);
            Assert.True(sim.State.InBuildCircle(sim.State.BuildCentre + new Vec2(30, 0)));
        }

        [Fact]
        public void A_game_begun_before_the_night_circle_keeps_the_day_s_circle_until_it_is_resumed()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 3, TestGame.Options());
            G.Run(sim, 20);
            string save = sim.SaveText();
            Assert.Contains($"\"rules\":{World.RulesNow}", save.Split('\n')[0]);                  // a new game says its rules level in its header
            var old = save.Replace($",\"rules\":{World.RulesNow}", "");
            Assert.Equal(0, CommandLog.Read(old.Split('\n')).Rules);
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), old);
            Assert.Equal(World.RulesNow, back.World.Rules);                                        // resumed: today's rules from here on...
            Assert.Contains("RulesUp", back.SaveText());                                           // ...written into its log
            Assert.DoesNotContain("rules", back.SaveText().Split('\n')[0]);                        // its header still says it began without
            Assert.Equal(Reasons.Already, back.Check(new RulesUp()).Reason);
        }

        [Fact]
        public void In_winter_the_small_circle_holds_by_day_too()
        {
            // 14 Nov, Yassine: in winter the zone is the night's size by day too (hero.json winterBuildRadius, the night's when absent).
            var sim = Real();
            Assert.Equal(40f, sim.State.BuildRadius);
            Assert.True(sim.Apply(new DebugSetSeason("winter")).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            float bow = sim.Content.Hero.BowRange / GameContent.TileSize;
            Assert.Equal(bow, sim.State.BuildRadius);
            var far = sim.State.BuildCentre + new Vec2(20, 0);
            Assert.Equal(Reasons.TooFarInWinter, sim.Check(new PlaceBuilding("belt_junction", sim.World.Grid.CellCentre(sim.World.Grid.CellOf(far)), 0)).Reason);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.Equal(Reasons.TooFarAtNight, sim.Check(new PlaceBuilding("belt_junction", sim.World.Grid.CellCentre(sim.World.Grid.CellOf(far)), 0)).Reason);
            Assert.True(sim.Apply(new DebugSetSeason("summer")).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            Assert.Equal(40f, sim.State.BuildRadius);
            sim.World.Rules = World.RulesColdCircle - 1;                                          // a game begun before: the day's circle in winter
            Assert.True(sim.Apply(new DebugSetSeason("winter")).Ok);
            Assert.Equal(40f, sim.State.BuildRadius);
        }
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_building_put_or_moved_onto_the_hero_leaves_him_standing_beside_it(bool move)
        {
            // 14 Nov, Yassine (HisBuilds 13, tick 7080, then seven walk orders that moved nothing): "He should stop being stuck by building, he should move away".
            var sim = G.Rich(map: G.Treeless());
            G.Run(sim, 2);
            Assert.True(sim.Apply(new HeroMove(sim.State.Hero.Pos + new Vec2(-8, -8))).Ok);   // off to open ground, away from the Hearthfire
            G.Run(sim, 20 * 5);
            var at = sim.State.Hero.Pos;
            var spot = new Vec2((float)System.Math.Floor(at.x) + 0.5f, (float)System.Math.Floor(at.y) + 0.5f);   // a sawmill (3 tiles) centred on his tile
            int id;
            if (move)
            {
                var put = sim.Apply(new PlaceBuilding("sawmill", spot + new Vec2(8, 0), 0) { ByPlayer = true });
                Assert.True(put.Ok, put.Reason);
                G.Run(sim, 20 * 6);
                Assert.True(sim.Apply(new MoveBuilding(put.Id, spot, 0)).Ok);
                id = put.Id;
            }
            else
            {
                var put = sim.Apply(new PlaceBuilding("sawmill", spot, 0) { ByPlayer = true });
                Assert.True(put.Ok, put.Reason);
                id = put.Id;
            }
            G.Run(sim, 2);
            var hero = sim.State.Hero.Pos;
            Assert.True(sim.World.BuildingOn(sim.World.Grid.CellOf(hero)) < 0, $"the hero still stands inside the building at {hero}");
            var walk = hero + new Vec2(0, -6);
            Assert.True(sim.Apply(new HeroMove(walk)).Ok);
            G.Run(sim, 20 * 4);
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, hero) > 2f, "he does not walk away");
        }
        [Theory]
        [InlineData(World.RulesCornerJoin, false)]
        [InlineData(World.RulesNow, true)]
        public void In_winter_his_units_walk_onto_the_frozen_lake(int rules, bool onIce)
        {
            // 14 Nov evening, Yassine: "Units can't walk on the lake" (the design: the lake freezes and your units cross it too). The group order's
            // target was checked as if lakes never froze and refused "blocked".
            var sim = G.Rich(map: G.Treeless());
            sim.World.Rules = rules;
            Assert.True(sim.Apply(new DebugSetSeason("winter")).Ok);
            G.Run(sim, 2);
            Assert.True(sim.World.LakesFrozen, "the lakes should be frozen in winter");
            var g = sim.World.Grid;
            var hero = sim.State.Hero.Pos;
            int best = -1; float bestD = float.MaxValue;
            for (int c = 0; c < g.CellCount; c++)
                if (g.terrain[c] == Grid.FreezingWater) { float d = Vec2.DistSq(g.CellCentre(c), hero); if (d < bestD) { bestD = d; best = c; } }
            Assert.True(best >= 0, "no freezing water on this map");
            var ice = g.CellCentre(best);
            int heroId = sim.State.Hero.Id;
            var r = sim.Apply(new MoveUnits(new List<int> { heroId }, ice));
            Assert.Equal(onIce, r.Ok);
            if (!onIce) return;
            G.Run(sim, 20 * 60);
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, ice) < 1.5f, $"the hero stopped at {sim.State.Hero.Pos}, the ice spot is {ice}");
        }
    }
}
