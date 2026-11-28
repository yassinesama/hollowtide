using System;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class TutorialTests
    {
        static Hollowtide.Game.Sim New()
        {
            return Hollowtide.Game.Sim.Create(G.Map(), G.ContentWithFirstNight(), 1, TestGame.Options(so => { so.Tutorial = true; so.GuidedId = "first-night"; }));   // frozen (content dropped it, 19 Nov night)
        }

        internal static void Until(Hollowtide.Game.Sim sim, int step, int seconds = 90)
        {
            for (int i = 0; i < seconds * 20 && sim.State.Tutorial.Step < step; i++) sim.Tick();
            Assert.Equal(step, sim.State.Tutorial.Step);
        }

        internal static int NearestTree(Hollowtide.Game.Sim sim)
        {
            var n = sim.State.Nodes;
            int best = 0;
            float d = float.MaxValue;
            for (int s = 0; s < n.High; s++)
            {
                if (!n.IsAlive(s) || n.Items[s].Kind < 0 || sim.State.NodeKindName(n.Items[s].Kind) != "woods") continue;
                float dd = Vec2.Dist(n.Items[s].Pos, sim.State.Hero.Pos);
                if (dd < d) { d = dd; best = n.Items[s].Id; }
            }
            return best;
        }

        [Fact]
        public void A_game_outside_the_tutorial_has_none()
        {
            var sim = G.New();
            Assert.False(sim.State.Tutorial.Active);
            Assert.Equal("no_tutorial", sim.Check(new SkipTutorial()).Reason);
        }

        [Fact]
        public void The_tutorial_starts_with_its_own_pile_and_pieces_and_the_day_waits()
        {
            var sim = New();
            var t = sim.State.Tutorial;
            Assert.True(t.Active);
            Assert.Equal(0, t.Step);
            Assert.Equal("Move your hero to the trees.", t.Text);
            Assert.Equal(sim.Map.StartPile["wood"], sim.State.Pile["wood"]);
            Assert.Equal(1, Enumerable.Range(0, sim.State.Buildings.High).Count(b => sim.State.Buildings.IsAlive(b) && sim.Content.Tables.Buildings[sim.State.Buildings.Items[b].Kind].Name == "belt_junction")); // the prebuilt fork is a junction since content d76fc8c
            Assert.True(t.HasSpot);
            G.Run(sim, 20 * 400);                                                               // far past a normal day
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(0, t.Step);
            Assert.True(t.Stalled);
            Assert.Equal(0, sim.World.PendingSpawns);
        }

        [Fact]
        public void A_step_shows_its_touch_words_and_a_step_without_them_shows_empty()
        {
            var sim = New();
            var t = sim.State.Tutorial;
            var plan = sim.tutorial;
            Assert.Equal("", t.TouchText);                                                      // the walk step has none of its own
            Assert.Equal("Tap the ground to walk.", t.TouchHelperText);
            sim.Apply(new HeroMove(plan.Places["grove"].Pos));
            Until(sim, 1);
            Assert.Equal("Tap a tree to chop it.", t.TouchText);
            Assert.NotEqual(t.Text, t.TouchText);
        }

        [Fact]
        public void The_tutorial_plays_from_the_first_step_to_the_real_game()
        {
            var sim = New();
            var t = sim.State.Tutorial;
            var plan = sim.tutorial;
            sim.Apply(new HeroMove(plan.Places["grove"].Pos));
            Until(sim, 1);
            Assert.True(sim.Apply(new HeroGather(NearestTree(sim))).Ok);
            Until(sim, 2);
            Assert.True(sim.Apply(new HeroUnload(sim.State.Hearthfire.Id)).Ok);
            Until(sim, 3);
            Assert.Equal(new[] { "arrow_tower" }, t.Bar);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(15, 5), 0));
            Assert.True(tower.Ok, tower.ToString());
            Until(sim, 4);
            Assert.True(t.IsLine);                                                              // the green road, fork to tower
            Assert.Equal(plan.Places["fork"].Pos, t.From);
            Assert.Equal(plan.Places["towerSpot"].Pos, t.To);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { new Vec2(9.5f, 4.5f), new Vec2(13.5f, 4.5f) })).Ok);
            Until(sim, 5);
            Assert.Equal("", t.TouchHelperText);                                                // a helper without touch words
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Until(sim, 6);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            var wall = sim.Apply(new PlaceWall(new Vec2(18, 8), new Vec2(18, 14), "palisade"));
            Assert.True(wall.Ok, wall.ToString());
            Until(sim, 7);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            bool hitAtNight = false;
            for (int i = 0; i < 20 * 60 && t.Step < 8; i++)
            {
                sim.Tick();
                var edges = sim.State.Walls;
                for (int s = 0; s < edges.High; s++)
                    if (edges.IsAlive(s) && edges.Items[s].Hp < edges.Items[s].MaxHp && sim.State.Clock.Phase == Phase.Night) hitAtNight = true;
            }
            Assert.True(hitAtNight, "the marked group reached the wall before dawn");
            Until(sim, 8);
            int hurt = -1;
            var w = sim.State.Walls;
            for (int s = 0; s < w.High; s++) if (w.IsAlive(s) && w.Items[s].Hp < w.Items[s].MaxHp) hurt = w.Items[s].Id;
            Assert.NotEqual(-1, hurt);
            Assert.True(sim.State.Hero.StackCount > 0, "the wood to mend it is in his hands");
            Assert.True(sim.Apply(new HeroUnload(hurt)).Ok);
            Until(sim, 9);
            Assert.Equal("", t.TouchHelperText);                                                // the last step has no helper
            Assert.False(t.WantsRealGame);
            Assert.True(sim.Apply(new StartRealGame()).Ok);
            G.Run(sim, 1);
            Assert.True(t.Finished);
            Assert.True(t.WantsRealGame);
            Assert.Equal(Outcome.Running, sim.State.Outcome);
        }

        [Fact]
        public void Chopping_other_trees_before_the_walk_step_does_not_stick_the_tutorial()
        {
            // Yassine's 14:49 run: the nearest trees to the hero are south of the core, the walk step's grove is north.
            var sim = New();
            Assert.True(sim.Apply(new HeroGather(G.NodeId(sim, "woods_s_6"))).Ok);
            Until(sim, 1);
            Until(sim, 2);
            Assert.Equal("core", sim.State.Tutorial.Id);
            Assert.True(sim.Apply(new HeroUnload(sim.State.Hearthfire.Id)).Ok);
            Until(sim, 3);
        }

        [Fact]
        public void A_log_says_it_was_a_tutorial()
        {
            Assert.True(CommandLog.Read(new[] { CommandLog.Header(1, "first.json", 0, tutorial: true) }).Tutorial);
            Assert.False(CommandLog.Read(new[] { CommandLog.Header(1, "first.json", 0) }).Tutorial);
        }

        [Fact]
        public void Skip_leaves_at_once()
        {
            var sim = New();
            Assert.True(sim.Apply(new SkipTutorial()).Ok);
            G.Run(sim, 1);
            Assert.True(sim.State.Tutorial.Finished);
            Assert.True(sim.State.Tutorial.WantsRealGame);
        }

        [Fact]
        public void The_core_cannot_die_in_the_tutorial()
        {
            var sim = New();
            sim.World.GoalRef.Hp = 0;
            G.Run(sim, 5);
            Assert.Equal(Outcome.Running, sim.State.Outcome);
        }
    }
}
