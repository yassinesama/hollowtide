using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov, rules 25, three rules from Yassine's play: "I thought the hero would run to get closer and build things"; "the range of the hero
    /// to build should be huge as it is during the day. Then as the night goes on it goes lower. Down to what we have now for the night.
    /// Starting from the winter"; and a repair is building: the same range, the same walk.
    /// </summary>
    public class HeroBuildRangeTests
    {
        /// <summary>The real content's build range (G.Content takes it away), the treeless first map, waves off.</summary>
        static Hollowtide.Game.Sim Sim(int rules)
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = rules };
            var c = G.RealContent();
            foreach (var row in c.Buildings.Properties()) (row.Value as Newtonsoft.Json.Linq.JObject)?.Remove("buildSeconds");
            if (c.Buildings["walls"] is Newtonsoft.Json.Linq.JObject walls) foreach (var row in walls.Properties()) (row.Value as Newtonsoft.Json.Linq.JObject)?.Remove("buildSeconds");
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugGive("wood", 2000));
            return sim;
        }

        static float Radius(Hollowtide.Game.Sim sim) => sim.State.BuildRadius * GameContent.TileSize;

        [Theory]
        [InlineData(World.RulesPlanksOwn, false)]
        [InlineData(World.RulesNow, true)]
        public void The_night_keeps_the_days_range_before_winter_and_from_winter_on_shrinks_it_to_the_nights(int rules, bool shrinks)
        {
            var sim = Sim(rules);
            var h = sim.Content.Hero;
            float day = Radius(sim);
            Assert.True(day > h.NightBuildRadius, $"the day's {day} above the night's {h.NightBuildRadius}");
            int keeper = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(-80, 60), 1);   // the night lasts while one is out
            Assert.True(sim.World.Enemies.TryResolve(keeper, out int ks));
            sim.World.Enemies.stunLeft[ks] = 1e6f;
            Assert.True(sim.Apply(new DebugSetPhase("Night")).Ok);
            sim.Tick();
            if (!shrinks) { Assert.Equal(h.NightBuildRadius, Radius(sim), 2); return; }               // 24: the small circle at once
            Assert.Equal(day, Radius(sim), 2);                                                          // before the first winter: the day's all night
            sim.nightShrinks = true;                                                                    // the first winter has come
            float start = Radius(sim);
            for (int t = 0; t < 20 * 60; t++) sim.Tick();
            float later = Radius(sim);
            Assert.True(later < start && later > h.NightBuildRadius, $"shrinking: {start} then {later}");
            for (int t = 0; t < 20 * 600 && sim.State.Clock.Phase == Phase.Night; t++)
            {
                float before = Radius(sim);
                sim.Tick();
                if (sim.State.Clock.Phase == Phase.Night) Assert.True(Radius(sim) <= before + 1e-4f);
            }
        }

        [Theory]
        [InlineData(World.RulesPlanksOwn, false)]
        [InlineData(World.RulesNow, true)]
        public void A_building_out_of_range_is_walked_to_and_built(int rules, bool walks)
        {
            var sim = Sim(rules);
            for (int t = 0; t < 20; t++) sim.Tick();
            float r = Radius(sim);
            var far = sim.State.Hero.Pos + new Vec2(0, r + 6);
            var placed = sim.Apply(new PlaceBuilding("arrow_tower", far, 0));
            if (!walks) { Assert.Equal(Reasons.TooFar, placed.Reason); return; }
            Assert.True(placed.Ok, placed.ToString());
            Assert.Equal(Reasons.WalkToBuild, placed.Reason);
            Assert.Single(sim.State.BuildQueue);
            Assert.True(sim.State.WalkingToBuild);
            bool built = false;
            for (int t = 0; t < 20 * 30 && !built; t++)
                foreach (var e in sim.Tick()) if (e.Type == (int)EventType.BuildQueueDone && e.Kind == 1) built = true;
            Assert.True(built, $"he walked into range and built it: hero at {sim.State.Hero.Pos}, far {far}, r {Radius(sim)}, queue {sim.State.BuildQueue.Count}, walking {sim.State.WalkingToBuild}, check {sim.Check(new PlaceBuilding("arrow_tower", far, 0))}");
            Assert.Empty(sim.State.BuildQueue);
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, far) <= Radius(sim) + 0.5f);
        }

        [Fact]
        public void A_move_of_his_own_stops_the_walk_and_the_order_waits_as_a_ghost_until_he_comes_within_range()
        {
            var sim = Sim(World.RulesNow);
            float r = Radius(sim);
            var far = sim.State.Hero.Pos + new Vec2(0, r + 6);
            Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", far, 0)).Ok);
            Assert.True(sim.Apply(new HeroMove(sim.State.Hero.Pos + new Vec2(0, -3))).Ok);
            for (int t = 0; t < 20 * 10; t++) sim.Tick();
            Assert.False(sim.State.WalkingToBuild);
            Assert.Single(sim.State.BuildQueue);                                                      // a ghost
            Assert.True(sim.Apply(new HeroMove(far)).Ok);                                               // he goes that way himself
            bool built = false;
            for (int t = 0; t < 20 * 30 && !built; t++)
                foreach (var e in sim.Tick()) if (e.Type == (int)EventType.BuildQueueDone && e.Kind == 1) built = true;
            Assert.True(built);
        }

        [Theory]
        [InlineData(World.RulesPlanksOwn, false)]
        [InlineData(World.RulesNow, true)]
        public void A_repair_out_of_range_is_walked_to(int rules, bool walks)
        {
            var sim = Sim(rules);
            var w = sim.Apply(new PlaceWall(new Vec2(-30, 20), new Vec2(-30, 24), "palisade"));
            Assert.True(w.Ok, w.ToString());
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            Assert.True(sim.World.Walls.TryResolve(w.Id, out int ws));
            sim.World.Walls.items[ws].Hp *= 0.5f;
            Assert.True(sim.Apply(new HeroMove(new Vec2(25, -20))).Ok);
            for (int t = 0; t < 20 * 20; t++) sim.Tick();
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, new Vec2(-30, 22)) > Radius(sim), "out of range");
            var mend = sim.Apply(new RepairWall(w.Id));
            Assert.True(mend.Ok, mend.ToString());
            if (!walks) { Assert.Equal(sim.World.Walls.items[ws].MaxHp, sim.World.Walls.items[ws].Hp); return; }   // 24: mended from anywhere
            Assert.Equal(Reasons.WalkToBuild, mend.Reason);
            Assert.True(sim.World.Walls.items[ws].Hp < sim.World.Walls.items[ws].MaxHp);
            for (int t = 0; t < 20 * 40 && sim.World.Walls.items[ws].Hp < sim.World.Walls.items[ws].MaxHp; t++) sim.Tick();
            Assert.Equal(sim.World.Walls.items[ws].MaxHp, sim.World.Walls.items[ws].Hp);
        }

        /// <summary>
        /// 17 Nov, rules 27 (design: belts are what he draws most, a belt drawn out of range must not be cut silently): a long line, north then
        /// east, mostly out of range: he walks along it and lays it as it comes in range; it ends as one line that carries wood end to end.
        /// Under 26 it was cut to its first stretch in range.
        /// </summary>
        [Theory]
        [InlineData(World.RulesSwapPieces, false)]
        [InlineData(World.RulesNow, true)]
        public void A_belt_drawn_out_of_range_is_walked_along_and_laid_as_one_line(int rules, bool whole)
        {
            var sim = Sim(rules);
            var pts = new System.Collections.Generic.List<Vec2> { new Vec2(4.5f, 4.5f), new Vec2(4.5f, 60.5f), new Vec2(24.5f, 60.5f) };
            var cells = new System.Collections.Generic.List<int>();
            Assert.True(sim.World.BeltCells(pts, cells));
            var r = sim.Apply(new PlaceBelt(pts) { PressedOn = 0, ReleasedOn = 0 });
            Assert.True(r.Ok, r.ToString());
            int Laid()
            {
                int n = 0;
                foreach (int c in cells) for (int p = 0; p < sim.World.BeltPieces.High; p++) if (sim.World.BeltPieces.IsAlive(p) && sim.World.BeltPieces.Items[p].Cell == c) { n++; break; }
                return n;
            }
            if (!whole) { for (int t = 0; t < 20 * 5; t++) sim.Tick(); Assert.True(Laid() < cells.Count, "26: cut to the stretch in range"); return; }
            Assert.Equal(Reasons.WalkToBuild, r.Reason);
            for (int t = 0; t < 20 * 90 && sim.State.BuildQueue.Count > 0; t++) sim.Tick();
            Assert.Empty(sim.State.BuildQueue);
            Assert.Equal(cells.Count, Laid());
            var w = sim.World;
            int first = Enumerable.Range(0, w.BeltPieces.High).First(p => w.BeltPieces.IsAlive(p) && w.BeltPieces.Items[p].Cell == cells[0]);
            int last = Enumerable.Range(0, w.BeltPieces.High).First(p => w.BeltPieces.IsAlive(p) && w.BeltPieces.Items[p].Cell == cells[cells.Count - 1]);
            int wood = sim.State.ItemIndex("wood");
            bool arrived = false;
            for (int t = 0; t < 20 * 90 && !arrived; t++)
            {
                if (t % 10 == 0) w.AppendItem(first, wood, 0f);
                sim.Tick();
                arrived = w.BeltPieces.Items[last].ItemCount > 0;
            }
            Assert.True(arrived, "wood runs the whole line: its stretches joined as one");
        }
    }
}
