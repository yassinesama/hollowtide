using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// A test Yassine can watch: it plays the real first map through commands only, and on passing writes
    /// docs/playtest/replays/TestName.jsonl in the run log format. The last line carries the tick its claim holds at, the claim in words
    /// and the world hash. Before writing, the log is played again on a fresh sim and must reach that hash, so every watchable test also
    /// proves the replay is exact. make watch TEST=TestName plays it in the app.
    /// </summary>
    sealed class Scene
    {
        public readonly Hollowtide.Game.Sim Sim;
        readonly string name;
        readonly List<string> lines = new List<string>();
        readonly List<string> said = new List<string>();
        const ulong Seed = 1;
        const int Ring = 3;

        readonly bool tutorial;

        public Scene(bool tutorial = false, [CallerMemberName] string test = null)
        {
            name = test;
            this.tutorial = tutorial;
            Sim = Make(tutorial);
            lines.Add(CommandLog.Header(Seed, "first.json", tutorial ? 0 : Ring, tutorial));
            Sim.Recorder = (tick, c) => lines.Add(CommandLog.Line(tick, c));
            if (tutorial) return;
            Sim.Apply(new DebugSetCoreLevel(5));                                                 // all open, and the core sees far
            Sim.Apply(new DebugGive("wood", 500));
            Sim.Apply(new DebugGive("plank", 200));                                             // a storehouse costs 80 planks (8 Nov)
            Sim.Apply(new DebugGive("stone", 200));
            Seconds(1);
        }

        static Hollowtide.Game.Sim Make(bool tutorial) => Hollowtide.Game.Sim.Create(G.Map(), G.Content(), Seed, new SimOptions { MaxRing = Ring, Tutorial = tutorial });

        public List<SimEvent> Seconds(float s) => G.Run(Sim, (int)(s * 20));

        public Result Do(Command c)
        {
            var r = Sim.Apply(c);
            Assert.True(r.Ok, c + ": " + r);
            return r;
        }

        public int Wood => Sim.State.Pile["wood"];

        public BeltPiece Tile(float x, float y)
        {
            var at = new Vec2(x, y);
            var belts = Sim.State.Belts;
            for (int s = 0; s < belts.High; s++) if (belts.IsAlive(s) && belts.Items[s].Pos.Equals(at)) return belts.Items[s];
            throw new Exception("no belt tile at " + at);
        }

        public int Arrows(int id)
        {
            Sim.State.Buildings.TryResolve(id, out int s);
            return Sim.State.Arrows(Sim.State.Buildings.Items[s]);
        }

        public void Say(string words) => said.Add(words);

        /// <summary>Call last, after the asserts: plays the log again and writes the file.</summary>
        public void Finish()
        {
            int end = Sim.TickCount;
            ulong hash = Sim.Hash();
            Sim.Recorder = null;
            lines.Add(CommandLog.End(end, said, hash));
            var log = CommandLog.Read(lines);
            Assert.Empty(log.Problems);
            Assert.Equal(tutorial, log.Tutorial);
            var again = Make(tutorial);
            foreach (var (tick, cmd) in log.Commands)
            {
                while (again.TickCount < tick) again.Tick();
                again.Apply(cmd);
            }
            while (again.TickCount < log.EndTick) again.Tick();
            Assert.Equal(log.Hash, again.Hash().ToString("x16"));
            var dir = Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, name + ".jsonl"), lines);
        }
    }

    public class WatchTests
    {
        const string Camp = "lumber_camp";
        static Vec2 V(float x, float y) => new Vec2(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        /// <summary>
        /// One camp into a storehouse down a trunk, a second camp's belt ending against the trunk's east side at tile (10, 7). Points are
        /// in metres and snap to the tile under them: V(9, 5) is tile (9, 5), centre (9.5, 5.5). The camps (2 by 2) and the storehouse
        /// (4 by 4) stand on tile corners.
        /// </summary>
        static Scene TrunkAndSideBelt([CallerMemberName] string test = null)
        {
            var w = new Scene(test: test);
            w.Do(new PlaceBuilding(Camp, V(9, 11), 0));
            w.Do(new PlaceBuilding("storehouse", V(9, 3), 0));                                   // clear of the rock at (11, -1)
            w.Do(new PlaceBelt(L(V(9, 9), V(9, 5))));
            w.Do(new PlaceBuilding(Camp, V(13, 9), 0));
            var side = w.Do(new PlaceBelt(L(V(13, 7), V(10, 7))));
            Assert.True(side.EndsBesideBelt);
            return w;
        }

        [Fact]
        public void No_side_join()
        {
            var w = TrunkAndSideBelt();
            w.Seconds(30);
            int before = w.Wood;
            w.Seconds(30);
            int trunkOnly = w.Wood - before;
            var end = w.Tile(10.5f, 7.5f);
            Assert.Equal(BeltNext.None, end.NextType);
            Assert.True(end.Stopped);
            Assert.True(end.ItemCount > 0);
            Assert.Equal(1, w.Tile(9.5f, 7.5f).In == 0 ? 1 : 0);                                       // the trunk keeps its straight road
            w.Say("a belt ending against a belt's side feeds nothing into it");
            w.Say($"its logs stop and queue on its last tile ({end.ItemCount} there now)");
            w.Say($"only the trunk's camp reaches the storehouse: {trunkOnly} wood in 30 seconds");
            w.Finish();
        }

        [Fact]
        public void Merge_on_that_tile_joins_the_two_belts()
        {
            var w = TrunkAndSideBelt();
            w.Seconds(30);
            int before = w.Wood;
            w.Seconds(30);
            int alone = w.Wood - before;
            w.Do(new PlaceBuilding("belt_junction", V(9, 7), 0));
            w.Seconds(15);
            before = w.Wood;
            w.Seconds(30);
            int joined = w.Wood - before;
            Assert.True(joined > alone * 1.4f, $"{joined} against {alone}");
            w.Say("a merge dropped on the trunk's tile takes from the side belt too");
            w.Say($"wood in 30 seconds: {alone} before the merge, {joined} after");
            w.Finish();
        }

        [Fact]
        public void Hero_hands_the_tower_his_wood_and_keeps_the_stone()
        {
            var w = new Scene();
            var tower = w.Do(new PlaceBuilding("arrow_tower", V(5, -5), 0));
            int core = w.Sim.State.Hearthfire.Id;
            w.Do(new HeroLoad(core, "stone"));                                                   // stone in the first column
            w.Seconds(12);
            w.Do(new HeroLoad(core, "wood"));
            w.Seconds(12);
            w.Do(new HeroUnload(tower.Id));
            var given = w.Seconds(15).Where(e => e.Type == (int)EventType.HeroUnloaded).Select(e => w.Sim.State.ItemName(e.Kind)).ToList();
            Assert.NotEmpty(given);
            Assert.All(given, item => Assert.Equal("wood", item));
            Assert.True(w.Sim.State.Hero.StackCount > 0, "the stone stays on his back");
            w.Say("he loads stone first, then wood");
            w.Say($"at the arrow tower he hands over the {given.Count} logs and keeps the stone: stone alone is no ammo");
            w.Finish();
        }

        [Fact]
        public void Belt_flows_camp_to_tower_whichever_way_it_is_drawn()
        {
            var w = new Scene();
            w.Do(new PlaceBuilding(Camp, V(9, 11), 0));
            int east = w.Do(new PlaceBuilding("arrow_tower", V(9, 1), 0)).Id;
            var forward = w.Do(new PlaceBelt(L(V(9, 9), V(9, 2))));                              // the tower's top row is 1
            Assert.False(forward.Reversed);
            w.Do(new PlaceBuilding(Camp, V(-7, 9), 0));
            int west = w.Do(new PlaceBuilding("arrow_tower", V(-7, 1), 0)).Id;
            var backward = w.Do(new PlaceBelt(L(V(-7, 2), V(-7, 7))));                           // drawn from the tower to the camp
            Assert.True(backward.Reversed);
            w.Seconds(40);
            Assert.Equal(2, w.Tile(-6.5f, 2.5f).Out);
            Assert.True(w.Arrows(east) > 0);
            Assert.True(w.Arrows(west) > 0);
            w.Say("the east belt is drawn camp to tower, the west one tower to camp");
            w.Say($"both flow from the camp into the tower: {w.Arrows(east)} and {w.Arrows(west)} arrows");
            w.Finish();
        }

        [Fact]
        public void First_Night_first_steps()
        {
            var w = new Scene(tutorial: true);
            var t = w.Sim.State.Tutorial;
            w.Do(new HeroMove(w.Sim.Content.Tutorial.Places["grove"].Pos));
            TutorialTests.Until(w.Sim, 1);
            w.Do(new HeroGather(TutorialTests.NearestTree(w.Sim)));
            TutorialTests.Until(w.Sim, 2);
            w.Do(new HeroUnload(w.Sim.State.Hearthfire.Id));
            TutorialTests.Until(w.Sim, 3);
            w.Seconds(2);
            Assert.Equal("tower", t.Id);
            w.Say("he walks to the trees, chops three logs and hands them to the core");
            w.Say("each step passes as he does it, and the next one shows");
            w.Finish();
        }

        /// <summary>
        /// A player in a hurry: for each step it reads the trigger and does the one logical thing, then the step must pass within its seconds
        /// from tutorial.json, plus a little for the tick mark and the dawn pause. It reads no step by name, so a new step of a known trigger
        /// plays by itself.
        /// </summary>
        static void PlayStep(Scene w, TutorialStep step, TutorialPlan plan)
        {
            var sim = w.Sim;
            TutorialPlace place = step.Place != null ? plan.Places[step.Place] : null;
            switch (step.Trigger)
            {
                case "heroNear": w.Do(new HeroMove(place.Pos)); break;
                case "heroCarrying": w.Do(new HeroGather(TutorialTests.NearestTree(sim))); break;
                case "handedToCore": w.Do(new HeroUnload(sim.State.Hearthfire.Id)); break;
                case "buildingPlaced": w.Do(new PlaceBuilding(step.Kind, (step.Helper?.GhostAt != null ? plan.Places[step.Helper.GhostAt] : place).Pos, 0)); break;
                case "towerFed":
                    {
                        // The green road: the router's way from the fork to the tower (a 2 by 2 tower's centre is a corner, off the fork's row).
                        var road = sim.RouteBeltPoints(plan.Places[step.Helper.From].Pos, plan.Places[step.Helper.To].Pos);
                        Assert.True(road.Ok, road.Reason);
                        w.Do(new PlaceBelt(road.Points.ToList()));
                        break;
                    }
                case "wallEdges": w.Do(new PlaceWall(place.From, place.To, step.Kind)); break;
                case "wallMended":
                    {
                        var walls = sim.State.Walls;
                        for (int s = 0; s < walls.High; s++)
                            if (walls.IsAlive(s) && walls.Items[s].Hp < walls.Items[s].MaxHp) { w.Do(new HeroUnload(walls.Items[s].Id)); break; }
                        break;
                    }
                case "buttonPressed": w.Do(new StartRealGame()); break;
                case "enemiesDead": break;                                                       // the tower and the hero's bow do it
                default: throw new Exception("the bot knows no trigger " + step.Trigger);
            }
        }

        [Fact]
        public void First_Night_full()
        {
            var w = new Scene(tutorial: true);
            var t = w.Sim.State.Tutorial;
            var plan = w.Sim.Content.Tutorial;
            int started = w.Sim.TickCount;
            for (int i = 0; i < plan.Steps.Count; i++)
            {
                var step = plan.Steps[i];
                while (t.Done || t.Step != i) { if (t.Finished) break; w.Sim.Tick(); }               // wait for the step to show
                Assert.Equal(step.Id, t.Id);
                int at = w.Sim.TickCount, budget = (int)((step.Seconds + 5) * 20);
                PlayStep(w, step, plan);
                while (t.Step == i && !t.Finished && w.Sim.TickCount - at < budget) w.Sim.Tick();
                Assert.True(t.Step != i || t.Finished, $"step {step.Id} did not pass in {budget / 20} s");
                w.Say($"{step.Id}: {(w.Sim.TickCount - at) / 20f:0.0} s of {step.Seconds:0}");
            }
            w.Seconds(1);
            Assert.True(t.Finished);
            Assert.True(t.WantsRealGame);
            Assert.Equal(Outcome.Running, w.Sim.State.Outcome);
            float total = (w.Sim.TickCount - started) / 20f;
            w.Say($"every step passed by playing it, {total:0} s in all");
            w.Finish();
        }

        [Fact]
        public void Walls_lay_what_they_can()
        {
            var w = new Scene();
            w.Do(new DebugGive("wood", 6 - w.Wood));
            w.Do(new DebugGive("plank", -w.Sim.State.Pile["plank"]));                            // no planks to stand in for wood
            w.Seconds(1);
            var line = new PlaceWall(V(-4, -4), V(2, -4), "palisade");                            // six edges, 2 wood each
            var first = w.Do(line);
            Assert.Equal(6, first.Cost["wood"]);
            Assert.Equal(3, first.Plan.Count(p => p.Status == WallPieceStatus.Ok));
            Assert.Equal(3, first.Plan.Count(p => p.Status == WallPieceStatus.Blocked && p.Reason == "not_enough_wood"));
            Assert.Equal(3, w.Sim.State.Walls.Count);
            w.Seconds(3);
            w.Do(new DebugGive("wood", 6));
            w.Seconds(1);
            w.Do(line);
            w.Seconds(3);
            Assert.Equal(6, w.Sim.State.Walls.Count);
            w.Say("a line of six edges with wood for three lays three and charges for three");
            w.Say("drawn again with more wood, it lays the other three");
            w.Finish();
        }
    }
}
