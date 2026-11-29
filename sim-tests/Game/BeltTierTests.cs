#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, rules 131, belt tiers (his order of 25 Nov: "Can the belt also be upgraded? so they don't burn for example?", "Iron belt can
    /// counter the winter"; start values: plank life 60 and half the burning, stone no burning and life 100, iron no burning and speed 3.5
    /// against 2.5). A belt tile steps up its row's ladder one step at a time, alone (UpgradeBuilding with its id) or with its whole run
    /// (UpgradeBeltRun), paid a quarter of an item per tile; every step comes back when it is taken up.
    /// </summary>
    public class BeltTierTests
    {
        readonly ITestOutputHelper output;
        public BeltTierTests(ITestOutputHelper o) { output = o; }

        /// <summary>The belt row's ladder as map writes it in content/buildings.json.</summary>
        public static JArray Tiers() => JArray.Parse(@"[
            {""name"": ""Plank"", ""price"": {""plank"": 0.25}, ""hp"": 60, ""burnScale"": 0.5},
            {""name"": ""Stone"", ""material"": ""stone"", ""price"": {""block"": 0.25}, ""hp"": 100, ""burnScale"": 0},
            {""name"": ""Iron"", ""material"": ""iron"", ""price"": {""iron"": 0.25}, ""hp"": 100, ""burnScale"": 0, ""rateScale"": 1.4}]");

        /// <summary>A treeless game with the belt's ladder, a pile of everything, and a 4 tile belt north of the fire, risen; its tile ids in order.</summary>
        internal static Hollowtide.Game.Sim WithBelt(out List<int> ids, int rules = World.RulesNow)
        {
            var c = G.Content();
            ((JObject)c.Buildings["belt"]!)["tiers"] = Tiers();
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var it in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(it, 500));
            var h = sim.State.Hearthfire.Pos;
            var from = sim.SnapTile(h + new Vec2(-6, 10));
            var lay = sim.Apply(new PlaceBelt(new List<Vec2> { from, from + new Vec2(3 * sim.World.Grid.CellSize, 0) }));
            Assert.True(lay.Ok, lay.ToString());
            G.Run(sim, 20 * 10);
            var w = sim.World;
            ids = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                int cell = w.Grid.CellOf(from + new Vec2(i * w.Grid.CellSize, 0));
                int slot = w.BeltOn(cell);
                Assert.True(slot >= 0 && !w.BeltPieces.items[slot].Rising, $"tile {i} laid and risen");
                ids.Add(w.BeltPieces.items[slot].Id);
            }
            return sim;
        }

        static ref BeltPiece Piece(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.BeltPieces.TryResolve(id, out int s)); return ref sim.World.BeltPieces.items[s]; }
        static int Have(Hollowtide.Game.Sim sim, string item) => sim.World.Pile[sim.World.Tables.Items.Find(item)];

        [Fact]
        public void A_tile_and_a_run_step_up_plank_stone_iron_paying_a_quarter_a_tile()
        {
            var sim = WithBelt(out var ids);
            float plainSpeed = sim.World.Tables.Belt.Speed;
            int plank0 = Have(sim, "plank"), block0 = Have(sim, "block"), iron0 = Have(sim, "iron");
            // One tile alone: plank, life 60.
            var one = sim.Apply(new UpgradeBuilding(ids[0]));
            Assert.True(one.Ok, one.ToString());
            Assert.Equal(1, Piece(sim, ids[0]).Tier);
            Assert.Equal(60f, Piece(sim, ids[0]).MaxHp);
            Assert.Equal(0, Piece(sim, ids[1]).Tier);
            // The run: the three plain tiles to plank (the planked one is left), then all four to stone, then to iron.
            Assert.True(sim.Apply(new UpgradeBeltRun(ids[2])).Ok);
            Assert.All(ids, id => Assert.Equal(1, Piece(sim, id).Tier));
            Assert.Equal(1, plank0 - Have(sim, "plank"));   // four quarters
            Assert.True(sim.Apply(new UpgradeBeltRun(ids[0])).Ok);
            Assert.All(ids, id => Assert.Equal(2, Piece(sim, id).Tier));
            Assert.Equal(1, block0 - Have(sim, "block"));
            Assert.True(sim.Apply(new UpgradeBeltRun(ids[3])).Ok);
            Assert.All(ids, id => Assert.Equal(3, Piece(sim, id).Tier));
            Assert.Equal(1, iron0 - Have(sim, "iron"));
            // Iron carries 1.4 times the plain belt: 3.5 against 2.5.
            Assert.All(ids, id => Assert.Equal(plainSpeed * 1.4f, Piece(sim, id).Speed, 4));
            output.WriteLine($"plain {plainSpeed}, iron {Piece(sim, ids[0]).Speed}");
            Assert.Equal("top_tier", sim.Check(new UpgradeBeltRun(ids[0])).Reason);
            // Taken up, every step comes back: a plank, a block and an iron for the four tiles.
            int p1 = Have(sim, "plank"), b1 = Have(sim, "block"), i1 = Have(sim, "iron");
            foreach (int id in ids) Assert.True(sim.Apply(new Remove(id)).Ok);
            G.Run(sim, 20 * 10);
            Assert.Equal(1, Have(sim, "plank") - p1);
            Assert.Equal(1, Have(sim, "block") - b1);
            Assert.Equal(1, Have(sim, "iron") - i1);
        }

        /// <summary>26 Nov (FTT-234, for the drawing and the belt card): the snapshot carries each tile's step, refreshed every fill even when no belt changed shape.</summary>
        [Fact]
        public void The_snapshot_carries_each_tiles_step_every_fill()
        {
            var sim = WithBelt(out var ids);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            var filler = new Hollowtide.View.SnapshotFiller(sim);
            int At(int id) => System.Array.IndexOf(s.BeltId, id, 0, s.BeltCount);
            filler.Fill(s);
            Assert.All(ids, id => Assert.Equal(0, s.BeltTier[At(id)]));
            Assert.True(sim.Apply(new UpgradeBuilding(ids[1])).Ok);
            Assert.True(sim.Apply(new UpgradeBuilding(ids[1])).Ok);   // stone
            Assert.True(sim.Apply(new UpgradeBuilding(ids[2])).Ok);   // plank
            filler.Fill(s);                                             // the same filler: the belt shape version has not moved
            Assert.Equal(0, s.BeltTier[At(ids[0])]);
            Assert.Equal(2, s.BeltTier[At(ids[1])]);
            Assert.Equal(1, s.BeltTier[At(ids[2])]);
            Assert.Equal(0, s.BeltTier[At(ids[3])]);
        }

        /// <summary>FTT-237 (Codex on build 10): a run upgraded from its bridge tile (step 0, its own price) steps its planks to stone; the bridge is not the run's lowest.</summary>
        [Fact]
        public void A_run_upgraded_from_its_bridge_tile_steps_its_planks_to_stone()
        {
            var sim = WithBelt(out var ids);
            Assert.True(sim.Apply(new UpgradeBeltRun(ids[1])).Ok);   // all four to plank
            Piece(sim, ids[0]).Bridge = true; Piece(sim, ids[0]).Tier = 0;   // the run starts on a bridge
            var r = sim.Apply(new UpgradeBeltRun(ids[0]));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(0, Piece(sim, ids[0]).Tier);
            for (int i = 1; i < 4; i++) Assert.Equal(2, Piece(sim, ids[i]).Tier);
        }

        [Fact]
        public void One_step_at_a_time_and_none_before_rules_131()
        {
            var sim = WithBelt(out var ids);
            var into = new List<int>();
            Assert.Equal(World.OneStepReason, sim.World.BeltStepsTo(ids, 2, into));   // plain to stone: skips the plank
            Assert.Null(sim.World.BeltStepsTo(ids, 1, into));
            Assert.Equal(4, into.Count);
            var old = WithBelt(out var oldIds, World.RulesBeltTiers - 1);
            Assert.Equal(Reasons.UnknownKind, old.Check(new UpgradeBuilding(oldIds[0])).Reason);
        }

        [Fact]
        public void Plank_burns_half_as_long_stone_and_iron_never()
        {
            var sim = WithBelt(out var ids);
            var w = sim.World;
            Assert.True(sim.Apply(new UpgradeBuilding(ids[1])).Ok);   // plank
            Assert.True(sim.Apply(new UpgradeBuilding(ids[2])).Ok);
            Assert.True(sim.Apply(new UpgradeBuilding(ids[2])).Ok);   // stone
            Assert.True(sim.Apply(new UpgradeBuilding(ids[3])).Ok);
            Assert.True(sim.Apply(new UpgradeBuilding(ids[3])).Ok);
            Assert.True(sim.Apply(new UpgradeBuilding(ids[3])).Ok);   // iron
            foreach (int id in ids) w.IgniteBelts(Piece(sim, id).Pos, 0.4f, 0, new EventBuffer(64));
            float plain = Piece(sim, ids[0]).BurnLeft;
            output.WriteLine($"burning: plain {plain}, plank {Piece(sim, ids[1]).BurnLeft}, stone {Piece(sim, ids[2]).BurnLeft}, iron {Piece(sim, ids[3]).BurnLeft}");
            Assert.True(plain > 0);
            Assert.Equal(plain * 0.5f, Piece(sim, ids[1]).BurnLeft, 4);
            Assert.Equal(0f, Piece(sim, ids[2]).BurnLeft);
            Assert.Equal(0f, Piece(sim, ids[3]).BurnLeft);
        }

        [Fact]
        public void Items_stay_on_the_belt_and_a_copy_keeps_the_steps()
        {
            var sim = WithBelt(out var ids);
            var w = sim.World;
            int items = 0;
            foreach (int id in ids) items += Piece(sim, id).ItemCount;
            Assert.True(sim.Apply(new UpgradeBeltRun(ids[0])).Ok);
            int after = 0;
            foreach (int id in ids) after += Piece(sim, id).ItemCount;
            Assert.Equal(items, after);
            var copy = sim.Copy();
            Assert.All(ids, id => { Assert.True(copy.World.BeltPieces.TryResolve(id, out int s)); Assert.Equal(1, copy.World.BeltPieces.items[s].Tier); });
            Assert.Contains(copy.State.BeltTiles, t => t.PieceId == ids[0] && t.Tier == 1);
        }
    }
}
