#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (Yassine: "We can't mend the fire ... once it takes dmg, it's forever"; the bot held night 1 by repairing the fire through the
    /// fight, 3030 damage on a fire of 500): from rules 105 a repair on the fire is refused, fire_cannot_be_mended, by day and at night, and
    /// its life stays where it is. Other buildings are repaired as before.
    /// </summary>
    public class FireNoMendTests
    {
        readonly ITestOutputHelper output;
        public FireNoMendTests(ITestOutputHelper o) { output = o; }

        static (Hollowtide.Game.Sim sim, int fire, int tower) Make(int rules = World.RulesNow)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 9000));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(sim.State.Hearthfire.Pos + new Vec2(0, 12), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            G.Run(sim, SimTime.TicksPerSecond * 2);
            return (sim, sim.State.Hearthfire.Id, tower.Id);
        }

        static float Hp(Hollowtide.Game.Sim sim, int id) { sim.World.Buildings.TryResolve(id, out int s); return sim.World.Buildings.items[s].Hp; }
        static void Hurt(Hollowtide.Game.Sim sim, int id) { sim.World.Buildings.TryResolve(id, out int s); sim.World.Buildings.items[s].Hp *= 0.5f; }

        [Theory]
        [InlineData("day")]
        [InlineData("night")]
        public void A_repair_on_the_fire_is_refused_and_its_life_stays(string phase)
        {
            var (sim, fire, tower) = Make();
            Assert.True(sim.Apply(new DebugSetPhase(phase)).Ok);
            Hurt(sim, fire);
            float before = Hp(sim, fire);
            var check = sim.Check(new RepairBuilding(fire));
            var r = sim.Apply(new RepairBuilding(fire));
            output.WriteLine($"{phase}: the fire at {before:0}, repair answers {r.Reason}, check answers {check.Reason}");
            Assert.False(check.Ok);
            Assert.False(r.Ok);
            Assert.Equal(Reasons.FireNoMend, r.Reason);
            Assert.Equal(before, Hp(sim, fire));
            Hurt(sim, tower);
            Assert.True(sim.Apply(new RepairBuilding(tower)).Ok, "another building is repaired as before");
        }

        [Fact]
        public void Before_rules_105_the_fire_was_repaired()
        {
            var (sim, fire, _) = Make(World.RulesFireNoMend - 1);
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            Hurt(sim, fire);
            Assert.True(sim.Apply(new RepairBuilding(fire)).Ok);
            sim.World.Buildings.TryResolve(fire, out int s);
            Assert.Equal(sim.World.Buildings.items[s].MaxHp, sim.World.Buildings.items[s].Hp);
        }

        /// <summary>23 Nov (map: with no day heal a fire hurt on night 1 held the tutorial's repair step, "nothingHurt", for good): a hurt fire alone is not "something hurt"; a hurt tower is.</summary>
        [Fact]
        public void A_hurt_fire_alone_does_not_hold_the_repair_lesson()
        {
            var (sim, fire, tower) = Make();
            Hurt(sim, fire);
            Assert.False(sim.SomethingHurt());
            Hurt(sim, tower);
            Assert.True(sim.SomethingHurt());
            var (old, oldFire, _) = Make(World.RulesFireNoMend - 1);
            Hurt(old, oldFire);
            Assert.True(old.SomethingHurt());   // before: the fire counted, it could be repaired
        }
    }
}
