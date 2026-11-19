using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>18 Nov, the ember tree (docs/tech-tree.md): requires, forks that lock, finishers that need their side, costs, the ember pace; and the advice triggers.</summary>
    public class EmberForkTests
    {
        static Hollowtide.Game.Sim New(string extraRows = "")
        {
            var c = G.Content();
            c.Tech = JObject.Parse(@"{""embersFromLevel"": 1, ""embersPerLevel"": 10, ""embersPerNight"": 2, ""embersFirstBoss"": 1, ""techs"": [
                {""id"": ""root"", ""branch"": ""towers"", ""effect"": ""towerRangeAdd"", ""amount"": 2},
                {""id"": ""sharp"", ""branch"": ""towers"", ""requires"": [""root""], ""fork"": ""fam"", ""side"": ""arrows"", ""family"": ""arrows"", ""effect"": ""towerDamagePct"", ""amount"": 25},
                {""id"": ""rocks"", ""branch"": ""towers"", ""requires"": [""root""], ""fork"": ""fam"", ""side"": ""siege"", ""family"": ""siege"", ""effect"": ""towerDamagePct"", ""amount"": 25},
                {""id"": ""fin"", ""branch"": ""towers"", ""cost"": 2, ""requiresSideOf"": ""fam"", ""effect"": ""arrowsIgnite"", ""amount"": 1}" + extraRows + @"]}");
            c.Buildings["arrow_tower"]["family"] = "arrows";
            var o = new SimOptions { IgnoreFog = true, StartLevel = 1 };
            return Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
        }

        [Fact]
        public void A_fork_locks_its_other_side_and_the_finisher_needs_the_side_picked()
        {
            var sim = New();
            Assert.Equal(10, sim.Embers);
            Assert.Equal(Reasons.NeedsFirst, sim.Apply(new Research("sharp")).Reason);          // the root first
            Assert.Equal(Reasons.NeedsFirst, sim.Apply(new Research("fin")).Reason);            // no side picked yet
            Assert.True(sim.Apply(new Research("root")).Ok);
            Assert.True(sim.Apply(new Research("sharp")).Ok);
            Assert.Equal(Reasons.Locked, sim.Apply(new Research("rocks")).Reason);              // the other side of the fork
            Assert.Equal("arrows", sim.SidePicked("fam"));
            int before = sim.Embers;
            Assert.True(sim.Apply(new Research("fin")).Ok);
            Assert.Equal(before - 2, sim.Embers);                                               // a finisher costs 2

            int arrow = sim.Content.Tables.FindBuilding("arrow_tower"), cat = sim.Content.Tables.FindBuilding("catapult");
            Assert.Equal(1.25f, World.KindScale(sim.World.KindDamageScale, arrow), 3);          // its family only
            Assert.Equal(1f, World.KindScale(sim.World.KindDamageScale, cat), 3);
        }

        [Fact]
        public void A_night_survived_gives_its_embers()
        {
            var sim = New();
            int before = sim.Embers;
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugKillAllEnemies()).Ok);
            for (int i = 0; i < 20 * 400 && sim.State.NightsSurvived == 0; i++) { if (i % 20 == 0) sim.Apply(new DebugKillAllEnemies()); sim.Tick(); }
            Assert.True(sim.State.NightsSurvived > 0);
            Assert.Equal(before + 2, sim.Embers);
        }

        [Fact]
        public void The_first_flyer_and_dragon_fire_their_advice_once_with_their_side()
        {
            var sim = New();
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("bat", sim.Map.Hearthfire + new Vec2(30, 0), 2, 1f)).Ok);
            var ev = G.Run(sim, 40);
            var bats = ev.Where(e => e.Type == (int)EventType.AdviceFired && sim.AdviceIdList[e.Id] == "first_bats").ToList();   // 19 Nov, rules 57: content rows fire too, read the whole list
            Assert.Single(bats);
            Assert.Equal(1, bats[0].Kind);                                                      // east
        }
    
        [Fact]
        public void Season_progress_runs_from_0_to_below_1_through_a_season()
        {
            var sim = New();
            Assert.Equal(0f, sim.SeasonProgress);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            G.Run(sim, 1);
            Assert.True(sim.SeasonProgress > 0f && sim.SeasonProgress < 1f);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.Equal(sim.SeasonProgress, s.SeasonProgress);
        }
    
        [Fact]
        public void A_tower_in_the_heros_aura_is_flagged_and_longbow_grows_the_aura()
        {
            var sim = New(@",{""id"": ""longbow"", ""branch"": ""hero"", ""effect"": ""heroBowRange"", ""amount"": 30}");
            float aura = sim.AuraRadius;
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 900)).Ok);
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(0, -6), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 5);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            int i = System.Array.IndexOf(s.BuildingId, r.Id, 0, s.BuildingCount);
            Assert.True(s.BuildingHeroBoosted[i]);                                             // he stands by the fire, the tower 6 m off
            Assert.True(s.BuildingHeroBoost[i] > 0f);
            Assert.Equal(aura, s.HeroAuraRadius, 3);
            Assert.True(sim.Apply(new Research("longbow")).Ok);
            Assert.Equal(aura + (30f - sim.Content.Hero.BowRange), sim.AuraRadius, 3);
        }
    }
}
