using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (Yassine's choice B for the ammo gap: a tower whose store for that ammo is full does not hold the item, it passes on down the belt,
    /// "so we can loop back to a storage"): one line of wood and stone arrows runs past two towers into the fire. Each tower takes from the belt
    /// beside it what it has room for; with the wood store full, the stone arrows still reach both and the wood goes on to the fire. Under 22 a
    /// tower took only from a belt ending on it: these two got nothing.
    /// </summary>
    public class TowerSideTakeTests
    {
        readonly ITestOutputHelper output;
        public TowerSideTakeTests(ITestOutputHelper output) { this.output = output; }

        [Theory]
        [InlineData(World.RulesOxTramples, false)]
        [InlineData(World.RulesNow, true)]
        public void Stone_arrows_reach_two_towers_beside_a_line_whose_wood_goes_on_to_the_fire(int rules, bool taken)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, Rules = rules }, map: G.Treeless());
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugGive("wood", 2000));
            var fire = sim.State.Hearthfire;
            float edge = fire.Pos.x + 3.5f;                                                          // the 6 by 6 fire's east side
            var belt = sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { new Vec2(edge + 16, fire.Pos.y + 0.5f), new Vec2(edge, fire.Pos.y + 0.5f) }) { PressedOn = 0, ReleasedOn = fire.Id });
            Assert.True(belt.Ok, belt.ToString());
            var towers = new[] { new Vec2(edge + 12, fire.Pos.y + 2.5f), new Vec2(edge + 5, fire.Pos.y + 2.5f) }
                .Select(p => { var t = sim.Apply(new PlaceBuilding("arrow_tower", p, 0) { ByPlayer = true }); Assert.True(t.Ok, $"tower at {p}: {t}"); return t.Id; }).ToArray();
            G.Run(sim, 20);
            var w = sim.World;
            int wood = sim.State.ItemIndex("wood"), stone = sim.State.ItemIndex("stone_arrow");
            foreach (int id in towers) { Assert.True(w.Buildings.TryResolve(id, out int s)); w.Buildings.items[s].Shots[wood] = 100; }   // the wood store full
            int first = Enumerable.Range(0, w.BeltPieces.High).First(p => w.BeltPieces.IsAlive(p) && w.BeltPieces.Items[p].Cell == w.Grid.CellOf(new Vec2(edge + 16, fire.Pos.y + 0.5f)));
            int pile = sim.World.PileOf(wood);
            int sent = 0;
            for (int t = 0; t < 20 * 40; t++)
            {
                if (t % 10 == 0 && w.AppendItem(first, (t / 10) % 2 == 0 ? wood : stone, 0f)) sent++;
                sim.Tick();
            }
            var got = towers.Select(id => { w.Buildings.TryResolve(id, out int s); return w.Buildings.items[s].Shots[stone] + w.Buildings.items[s].Stock[stone]; }).ToArray();
            output.WriteLine($"rules {rules}: stone shots {string.Join(", ", got)}, wood at the fire {sim.World.PileOf(wood) - pile}, {sent} sent");
            Assert.All(got, n => Assert.Equal(taken, n > 0));
            Assert.True(sim.World.PileOf(wood) > pile, "the wood the towers had no room for went on to the fire");
        }
    }
}
