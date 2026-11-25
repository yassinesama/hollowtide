using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov (Yassine, with the new wall pictures): rules 40, a broken wall leaves a ruin that blocks nothing, restored for its ruin price or
    /// taken away; and one chain of walls upgraded in place (palisade, plank, stone...), each kind with its own burn rate and boss share.
    /// </summary>
    public class WallRuinTests
    {
        static (Hollowtide.Game.Sim sim, Vec2 h, ContentSet c) New(int rules)
        {
            var c = G.Content();
            var walls = (JObject)c.Buildings["walls"];
            walls["palisade"]["ruinCostPerTile"] = new JObject { ["wood"] = 2 };
            walls["palisade"]["upgradeTo"] = "plank";
            walls["plank"] = new JObject
            {
                ["level"] = 1, ["ring"] = 0, ["costPerTile"] = new JObject { ["wood"] = 6 }, ["upgradeCostPerTile"] = new JObject { ["wood"] = 3 },
                ["hp"] = 900, ["pileMaxRows"] = 8, ["burns"] = true, ["burnRate"] = 0.5, ["bossTakes"] = 0.5, ["repairItem"] = "wood", ["repairPerItem"] = 300, ["upgradeTo"] = "stone",
            };
            var o = new SimOptions { IgnoreFog = true, Rules = rules, StartLevel = 3 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 900)).Ok);
            Assert.True(sim.Apply(new DebugGive("plank", 200)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            return (sim, h, c);
        }

        static int OnlyWall(Hollowtide.Game.Sim sim) => Enumerable.Range(0, sim.World.Walls.High).Where(sim.World.Walls.IsAlive).Select(s => sim.World.Walls.items[s].Id).Single();

        static int Lay(Hollowtide.Game.Sim sim, Vec2 h)
        {
            var r = sim.Apply(new PlaceWall(h + new Vec2(4, 6), h + new Vec2(5, 6), "palisade"));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 3);
            return OnlyWall(sim);
        }

        static void Break(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.Walls.TryResolve(id, out int s));
            sim.World.Walls.items[s].Hp = 0;
            G.Run(sim, 2);
        }

        [Fact]
        public void A_broken_wall_leaves_a_ruin_that_blocks_nothing_and_is_restored_for_its_ruin_price()
        {
            var (old, oh, _) = New(World.RulesWallRuins - 1);
            Break(old, Lay(old, oh));
            Assert.Empty(old.World.Ruins);                                                         // before: gone, nothing left

            var (sim, h, c) = New(World.RulesNow);
            int id = Lay(sim, h);
            Break(sim, id);
            var w = sim.World;
            Assert.Single(w.Ruins);
            var ruin = w.Ruins[0];
            Assert.Equal(id, ruin.Id);
            Assert.Equal(0, w.Grid.EdgeWall(ruin.Cell, w.Neighbour(ruin.Cell, ruin.North ? 0 : 1)));   // the edge is open
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            Assert.Equal(1, snap.RuinCount);
            Assert.Equal(id, snap.RuinId[0]);

            // Kept in a save.
            var back = Hollowtide.Game.Sim.ResumeState(sim.Map, c, sim.SaveState(), new SimOptions { IgnoreFog = true });
            Assert.Single(back.World.Ruins);

            int wood = w.PileOf(sim.Content.Wood);
            var r = sim.Apply(new RestoreWall(id));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(wood - 2, w.PileOf(sim.Content.Wood));                                    // its ruin price, not the 4 of a new one
            Assert.Empty(w.Ruins);
            Assert.True(w.Walls.TryResolve(r.Id, out int ns));
            Assert.Equal(w.Walls.items[ns].MaxHp, w.Walls.items[ns].Hp);

            Break(sim, r.Id);
            Assert.True(sim.Apply(new Remove(r.Id)).Ok);                                           // taken away
            Assert.Empty(w.Ruins);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new RestoreWall(r.Id)).Reason);
        }

        [Fact]
        public void The_upgrade_command_steps_a_wall_up_its_chain_at_the_same_share_of_health()
        {
            var (sim, h, _) = New(World.RulesNow);
            int id = Lay(sim, h);
            var w = sim.World;
            Assert.True(w.Walls.TryResolve(id, out int s));
            w.Walls.items[s].Hp = w.Walls.items[s].MaxHp * 0.5f;
            int wood = w.PileOf(sim.Content.Wood);
            var r = sim.Apply(new UpgradeBuilding(id));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(wood - 3, w.PileOf(sim.Content.Wood));                                    // the plank row's upgrade price
            Assert.True(w.Walls.TryResolve(r.Id, out int ns));
            ref readonly var up = ref w.Walls.items[ns];
            Assert.Equal("plank", sim.Content.Tables.Walls[up.Kind].Name);
            Assert.Equal(900f, up.MaxHp);
            Assert.Equal(450f, up.Hp, 1);
        }

        [Fact]
        public void Drawn_over_a_wall_it_steps_up_one_level_only_at_the_step_price()
        {
            var (old, oh, _) = New(World.RulesOneStep - 1);
            Lay(old, oh);
            Assert.True(old.Apply(new DebugGive("block", 50)).Ok);
            Assert.True(old.Apply(new PlaceWall(oh + new Vec2(4, 6), oh + new Vec2(5, 6), "stone")).Ok);   // before: wood straight to stone

            var (sim, h, _) = New(World.RulesNow);
            Lay(sim, h);
            Assert.True(sim.Apply(new DebugGive("block", 50)).Ok);
            var skip = sim.Check(new PlaceWall(h + new Vec2(4, 6), h + new Vec2(5, 6), "stone"));
            Assert.Equal("one_step", skip.Reason);
            int wood = sim.World.PileOf(sim.Content.Wood);
            var step = sim.Apply(new PlaceWall(h + new Vec2(4, 6), h + new Vec2(5, 6), "plank"));
            Assert.True(step.Ok, step.ToString());
            G.Run(sim, 20 * 3);
            Assert.Equal("plank", sim.Content.Tables.Walls[sim.World.Walls.items[Enumerable.Range(0, sim.World.Walls.High).First(sim.World.Walls.IsAlive)].Kind].Name);
            Assert.Equal(wood - 3, sim.World.PileOf(sim.Content.Wood));                            // the step price, not the 6 of a new plank wall
        }

        [Fact]
        public void A_plank_wall_burns_at_its_burn_rate()
        {
            float Loss(string kind)
            {
                var (sim, h, _) = New(World.RulesNow);
                int id = Lay(sim, h);
                if (kind == "plank") id = sim.Apply(new UpgradeBuilding(id)).Id;
                Assert.True(sim.World.Walls.TryResolve(id, out int s));
                ref var w = ref sim.World.Walls.items[s];
                w.BurnLeft = 10f; w.BurnDps = 10f;
                float before = w.Hp;
                G.Run(sim, 20 * 2);
                return before - sim.World.Walls.items[s].Hp;
            }
            float wood = Loss("palisade"), plank = Loss("plank");
            Assert.Equal(wood * 0.5f, plank, 1);
        }
    }
}
