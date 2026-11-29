using System;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The light on a standing building (docs/building-lights.html): a 10 second work counter, 3 seconds at nothing is red (a maker waiting for input:
    // 15 s with nothing arrived), 3 seconds of grace, and since 8 Nov evening a change shows only once held 5 s (these judgement tests turn the hold off).
    public class BuildingLightTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public BuildingLightTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        const int Second = 20;

        static ref Building B(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return ref sim.World.Buildings.items[s]; }

        /// <summary>For the judgement tests: no 5 s hold, the light shows the judgement at once (Held() keeps the hold, as the game plays).</summary>
        static Hollowtide.Game.Sim Treeless() { var sim = G.Rich(5, map: G.Treeless()); sim.World.LightHoldTicks = 0; return sim; }
        static Hollowtide.Game.Sim Held() => G.Rich(5, map: G.Treeless());

        static int Item(Hollowtide.Game.Sim sim, string name) => sim.State.ItemIndex(name);

        static void Look(Hollowtide.Game.Sim sim, int id, BuildingLight light, LightReason why)
        {
            Assert.Equal(light, B(sim, id).Light);
            Assert.Equal(why, B(sim, id).LightReason);
        }

        [Fact]
        public void Grace_three_seconds_of_no_light_after_a_building_stands()
        {
            var sim = Treeless();
            int id = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0)).Id;
            G.Run(sim, 3 * Second);
            Look(sim, id, BuildingLight.None, LightReason.Grace);
            G.Run(sim, 1);
            Look(sim, id, BuildingLight.Amber, LightReason.Slow);  // idle since it stood, but stood under 15 s: starved, not stopped (8 Nov evening)
            Assert.Equal(0, sim.State.RedLights);
            G.Run(sim, 12 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.NoInput);  // 15 s with nothing at all
            Assert.Equal(1, sim.State.RedLights);
        }

        [Fact]
        public void A_frame_shows_nothing_and_its_grace_starts_when_it_stands()
        {
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), 1, o);
            sim.World.LightHoldTicks = 0;
            sim.Apply(new DebugGive("wood", 500));
            int id = sim.Apply(new PlaceBuilding("sawmill", G.Foot(3, 3, 3), 0)).Id;
            Assert.True(B(sim, id).Rising);
            int rise = (int)Math.Round(sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")].BuildSeconds * Second);
            G.Run(sim, rise - 1);
            Look(sim, id, BuildingLight.None, LightReason.NotLit);
            var done = G.Run(sim, 1);
            Assert.False(B(sim, id).Rising);
            Assert.Contains(done, e => (int)e.Type == (int)EventType.BuildDone);
            G.Run(sim, 3 * Second - 2);
            Look(sim, id, BuildingLight.None, LightReason.Grace);
            G.Run(sim, 2);
            Assert.Equal(BuildingLight.Amber, B(sim, id).Light);                                    // its first judgement, starved
            G.Run(sim, 12 * Second);
            Assert.Equal(BuildingLight.Red, B(sim, id).Light);
        }

        [Fact]
        public void Camp_green_at_work_amber_with_few_trees_red_with_none()
        {
            var map = G.Map();
            float radius = map.Nodes.First(n => n.Kind == "woods").Radius;
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            var at = T(6, 6);
            for (int i = 0; i < 4; i++)
                map.Nodes.Add(new MapNode { Name = "tree" + i, Kind = "woods", Pos = at + new Vec2(-3 + 2 * i, 4), Amount = 2000, Radius = radius });
            var sim = G.Rich(5, map: map);
            sim.World.LightHoldTicks = 0;
            var w = sim.World;
            int id = sim.Apply(new PlaceBuilding("lumber_camp", at, 0)).Id;
            sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { T(7, 6), T(9, 6) }));
            sim.Apply(new PlaceBuilding("storehouse", G.Foot(10, 6, 4), 0));
            G.Run(sim, 12 * Second);
            Look(sim, id, BuildingLight.Green, LightReason.None);

            int cut = 0;
            for (int s = 0; s < w.Nodes.High && cut < 2; s++)
                if (w.Nodes.IsAlive(s) && w.Nodes.items[s].Kind == B(sim, id).NodeKind && s != B(sim, id).NodeSlot) { w.Nodes.slots.Free(s); cut++; }   // 29 Nov: two trees gone for good (a bare tree grows back and still counts: CampLightRegrowTests)
            G.Run(sim, 2 * Second);
            Look(sim, id, BuildingLight.Amber, LightReason.FewTrees);

            for (int s = 0; s < w.Nodes.High; s++) if (w.Nodes.IsAlive(s) && w.Nodes.items[s].Kind == B(sim, id).NodeKind) w.Nodes.items[s].Remaining = 0;
            G.Run(sim, 5 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.NoTrees);
        }

        [Fact]
        public void Sawmill_amber_when_slow_or_its_belt_backs_up_red_with_no_way_out()
        {
            var sim = Treeless();
            int id = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0)).Id;
            int wood = Item(sim, "wood");
            G.Run(sim, 16 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.NoInput);

            // Fed well: at work all the time, for the whole window.
            void Feed(ref Building b) { b.Stock[wood] = 10; b.StockTotal = 10; Array.Clear(b.Out, 0, b.Out.Length); b.OutTotal = 0; }
            for (int t = 0; t < 12; t++) { Feed(ref B(sim, id)); G.Run(sim, Second); }
            Look(sim, id, BuildingLight.Green, LightReason.None);

            // Two seconds of work in every four and a half: never 3 seconds at nothing, under half overall.
            for (int t = 0; t < 4; t++)
            {
                B(sim, id).Stock[wood] = 2; B(sim, id).StockTotal = 2; Array.Clear(B(sim, id).Out, 0, B(sim, id).Out.Length); B(sim, id).OutTotal = 0;
                G.Run(sim, (int)(2.5f * Second) + 2 * Second);
            }
            Assert.Equal(BuildingLight.Amber, B(sim, id).Light);
            Assert.Equal(LightReason.Slow, B(sim, id).LightReason);

            // No way out at all, the output full: stopped.
            ref Building st = ref B(sim, id);
            st.Stock[wood] = 10; st.StockTotal = 10; st.OutTotal = sim.Content.Tables.Buildings[st.Kind].OutputCap;
            G.Run(sim, 4 * Second + 2 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.OutputFull);

            // A belt leaves its front (south), and that belt is full: the line backs up, the light stays amber.
            sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { T(7, 6), T(7, 4) }));
            G.Run(sim, 2);
            Assert.True(B(sim, id).OutWayCount > 0);
            Look(sim, id, BuildingLight.Amber, LightReason.BackingUp);
        }

        [Fact]
        public void Combiner_given_a_mix_no_recipe_takes_is_red_wrong_mix()
        {
            var sim = Treeless();
            int id = sim.Apply(new PlaceBuilding("combiner", G.Foot(6, 6, 3), 0)).Id;
            ref Building b = ref B(sim, id);
            b.Stock[Item(sim, "stone")] = 2; b.Stock[Item(sim, "iron")] = 2; b.StockTotal = 4;
            G.Run(sim, 4 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.WrongMix);
        }

        [Fact]
        public void Tower_green_above_a_fifth_amber_under_red_when_empty()
        {
            var sim = Treeless();
            int id = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(6, 6, 2), 0)).Id;
            int wood = Item(sim, "wood");
            G.Run(sim, 4 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.EmptyShots);
            Assert.Equal(1, sim.State.RedLights);

            B(sim, id).Shots[wood] = 40;
            G.Run(sim, 1);
            Look(sim, id, BuildingLight.Green, LightReason.None);
            Assert.Equal(0, sim.State.RedLights);

            B(sim, id).Shots[wood] = 15;
            G.Run(sim, 1);
            Look(sim, id, BuildingLight.Amber, LightReason.LowShots);
        }

        [Fact]
        public void Storehouse_no_belt_is_amber_then_quiet_then_green_when_something_arrives()
        {
            var sim = Treeless();
            int id = sim.Apply(new PlaceBuilding("storehouse", G.Foot(6, 6, 4), 0)).Id;
            G.Run(sim, 4 * Second);
            Look(sim, id, BuildingLight.Amber, LightReason.NoBelt);
            Assert.Equal(0, sim.State.RedLights);

            sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { T(3, 6), T(5, 6) }));
            G.Run(sim, 2);
            Look(sim, id, BuildingLight.Amber, LightReason.QuietStore);

            Assert.True(sim.World.BeltPieces.High > 0);
            int piece = -1;
            for (int p = 0; p < sim.World.BeltPieces.High; p++) if (sim.World.BeltPieces.IsAlive(p) && sim.World.BeltPieces.items[p].NextType == BeltNext.Building) piece = p;
            Assert.True(sim.World.SeedBeltItem(sim.World.BeltPieces.items[piece].Id, Item(sim, "wood"), 0f));
            G.Run(sim, 4 * Second);
            Look(sim, id, BuildingLight.Green, LightReason.None);
            G.Run(sim, 11 * Second);
            Look(sim, id, BuildingLight.Amber, LightReason.QuietStore);
        }

        [Fact]
        public void Unloader_red_with_nothing_picked_amber_on_a_low_pile_red_on_an_empty_one()
        {
            var sim = Treeless();
            sim.World.Rules = World.RulesRockBelts - 1;   // 29 Nov: its belt crosses a rock, incidental here (rules 162 is RockBeltTests)
            sim.Apply(new PlaceBuilding("storehouse", G.Foot(6, 6, 4), 0));
            int id = sim.Apply(new PlaceBuilding("unloader", G.Foot(10, 6, 2), 0)).Id;            // against the 4 by 4 store's east side
            sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { T(12, 6), T(18, 6) }));
            G.Run(sim, 4 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.NothingPicked);

            int block = Item(sim, "block");
            sim.World.AddToPile(block, 6 - sim.World.PileOf(block));
            B(sim, id).UnloaderItem = block;
            G.Run(sim, 1);
            Look(sim, id, BuildingLight.Amber, LightReason.PileLow);
            G.Run(sim, 10 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.PileEmpty);
        }

        [Fact]
        public void Goal_light_follows_its_hit_points()
        {
            var sim = Treeless();
            G.Run(sim, 4 * Second);
            int fire = sim.State.Hearthfire.Id;
            Look(sim, fire, BuildingLight.Green, LightReason.None);
            ref Building hf = ref B(sim, fire);
            hf.Hp = hf.MaxHp * 0.4f;
            G.Run(sim, 1);
            Look(sim, fire, BuildingLight.Amber, LightReason.GoalLow);
            hf.Hp = hf.MaxHp * 0.1f;
            G.Run(sim, 1);
            Look(sim, fire, BuildingLight.Red, LightReason.GoalGoingOut);
        }

        [Fact]
        public void Outposts_and_ruins_show_no_light()
        {
            var sim = Treeless();
            int post = sim.Apply(new PlaceBuilding("outpost", G.Foot(6, 6, 2), 0)).Id;
            int mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(9, 6, 3), 0)).Id;
            G.Run(sim, 16 * Second);
            Look(sim, post, BuildingLight.None, LightReason.NotLit);
            Assert.Equal(BuildingLight.Red, B(sim, mill).Light);
            B(sim, mill).Wrecked = true;
            G.Run(sim, 1);
            Look(sim, mill, BuildingLight.None, LightReason.NotLit);
            Assert.Equal(0, sim.State.RedLights);
        }

        [Fact]
        public void Mine_on_a_spent_rock_is_red_rock_empty()
        {
            var map = G.Treeless();
            map.Nodes.RemoveAll(n => n.Kind == "quarry");
            map.Nodes.Add(new MapNode { Name = "seam", Kind = "quarry", Pos = T(6, 6), Amount = 2000, Radius = 2 });
            var sim = G.Rich(5, map: map);
            int id = sim.Apply(new PlaceBuilding("mine", G.Foot(6, 6, 2), 0)).Id;
            Assert.True(id != 0);
            sim.World.Nodes.items[B(sim, id).NodeSlot].Remaining = 0;
            G.Run(sim, 5 * Second);
            Look(sim, id, BuildingLight.Red, LightReason.RockEmpty);
        }

        [Fact]
        public void Belts_and_walls_answer_not_lit_by_id()
        {
            var sim = Treeless();
            int belt = sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { T(3, 6), T(5, 6) })).Id;
            int wall = sim.Apply(new PlaceWall(T(8, 8) + new Vec2(-1, 1), T(8, 8) + new Vec2(1, 1), "palisade")).Id;
            int mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(9, 6, 3), 0)).Id;
            G.Run(sim, 16 * Second);
            foreach (int id in new[] { belt, wall, 0 })
            {
                Assert.Equal(BuildingLight.None, sim.State.LightOfId(id, out var why));
                Assert.Equal(LightReason.NotLit, why);
            }
            Assert.Equal(BuildingLight.Red, sim.State.LightOfId(mill, out var mine));
            Assert.Equal(LightReason.NoInput, mine);
        }

        [Fact]
        public void Two_runs_give_the_same_lights()
        {
            var a = Treeless();
            var b = Treeless();
            int ia = a.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0)).Id;
            int ib = b.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0)).Id;
            G.Run(a, 100);
            G.Run(b, 100);
            Assert.Equal(a.Hash(), b.Hash());
            Assert.Equal(B(a, ia).Light, B(b, ib).Light);
            Assert.Equal(B(a, ia).LightReason, B(b, ib).LightReason);
        }

        [Fact]
        public void A_maker_fed_slower_than_it_eats_shows_steady_amber_and_turns_red_only_after_fifteen_seconds_of_nothing()
        {
            var sim = Held();
            int id = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0)).Id;
            int wood = Item(sim, "wood");
            var ev = new EventBuffer(64);
            G.Run(sim, 4 * Second);
            // One log every 6 seconds: it saws for a moment and waits the rest, again and again.
            var seen = new System.Collections.Generic.HashSet<BuildingLight>();
            for (int t = 0; t < 60 * Second; t++)
            {
                if (t % (6 * Second) == 0) sim.World.Insert(ref B(sim, id), wood, ev);
                Array.Clear(B(sim, id).Out, 0, B(sim, id).Out.Length); B(sim, id).OutTotal = 0;
                G.Run(sim, 1);
                if (t > 10 * Second) seen.Add(B(sim, id).Light);
            }
            Assert.Equal(new[] { BuildingLight.Amber }, seen.ToArray());                             // steady: never green, never red
            // Then nothing at all: amber until 15 s have passed, red once that has held 5 s more.
            int last = sim.World.Tick;
            for (int t = 0; t < 14 * Second; t++) { G.Run(sim, 1); Assert.Equal(BuildingLight.Amber, B(sim, id).Light); }
            G.Run(sim, 8 * Second);
            Assert.Equal(BuildingLight.Red, B(sim, id).Light);
        }

        [Fact]
        public void A_light_changes_only_once_the_new_judgement_has_held_five_seconds()
        {
            var sim = Held();
            int id = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0)).Id;
            int wood = Item(sim, "wood");
            void Feed() { ref Building b = ref B(sim, id); b.Stock[wood] = 10; b.StockTotal = 10; Array.Clear(b.Out, 0, b.Out.Length); b.OutTotal = 0; }
            for (int t = 0; t < 16; t++) { Feed(); G.Run(sim, Second); }
            Assert.Equal(BuildingLight.Green, B(sim, id).Light);
            // Starve it: its judgement turns amber at once, its light only 5 s later.
            ref Building st = ref B(sim, id);
            st.Stock[wood] = 0; st.StockTotal = 0;
            int changedAt = -1;
            for (int t = 0; t < 20 * Second && changedAt < 0; t++) { G.Run(sim, 1); if (B(sim, id).Light != BuildingLight.Green) changedAt = t; }
            Assert.True(changedAt >= 5 * Second, $"it changed after {changedAt} ticks");
        }
    }
}
