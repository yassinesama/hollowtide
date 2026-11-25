using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (design: "where is the volley tower"): a tower fed wood that throws a volley of arrows on the thickest group of walkers in its range
    /// ("aim": "densest"), never at flyers, never inside its least range; the volley's landing is told before it lands (ShotLanding).
    /// </summary>
    public class VolleyTowerTests
    {
        const string Row = @"{""group"": ""towers"", ""kind"": ""tower"", ""level"": 1, ""ring"": 1, ""buildSeconds"": 0, ""cost"": {""wood"": 30}, ""hp"": 200, ""repairShare"": 0.5, ""tiles"": 2,
            ""hopperMax"": 10, ""range"": 24, ""minRange"": 6, ""hitsAir"": false, ""aim"": ""densest"", ""volleyArrows"": 12,
            ""feeds"": {""wood"": {""projectile"": ""arrow"", ""projectileSpeed"": 14, ""damageKind"": ""physical"", ""damage"": 6, ""shotsPerSecond"": 0.5, ""splashRadius"": 2.5, ""shotsPerItem"": 2, ""storeMax"": 20}}}";

        static (Hollowtide.Game.Sim sim, int id, int slot) Tower(bool aimDensest = true)
        {
            var c = G.Content();
            var row = JObject.Parse(Row);
            if (!aimDensest) row.Remove("aim");
            c.Buildings["volley_tower"] = row;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 200)).Ok);
            var placed = sim.Apply(new PlaceBuilding("volley_tower", sim.SnapBuilding(new Vec2(10, -4), 2), 0));
            Assert.True(placed.Ok, placed.ToString());
            G.Run(sim, 20);
            Assert.True(sim.World.Buildings.TryResolve(placed.Id, out int s));
            var ev = new EventBuffer(64);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 5; i++) sim.World.Insert(ref sim.World.Buildings.items[s], wood, ev);
            Assert.Equal(1, sim.Content.Tables.Buildings[sim.World.Buildings.items[s].Kind].VolleyArrows > 0 ? 1 : 0);
            return (sim, placed.Id, s);
        }

        [Fact]
        public void The_volley_lands_on_the_thickest_group_not_the_nearest_walker_nor_a_flyer_nor_one_too_close()
        {
            var (sim, id, s) = Tower();
            sim.World.Rules = World.RulesLeadAll - 1;   // the group as it stands; from rules 87 the volley lands where it will be
            var pos = sim.World.Buildings.items[s].Pos;
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", pos + new Vec2(3, 0), 1, 1f)).Ok);     // inside its least range
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("bat", pos + new Vec2(8, 0), 1, 1f)).Ok);        // a flyer, nearer than the group
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", pos + new Vec2(10, 0), 1, 1f)).Ok);    // a lone walker, nearer than the group
            var group = pos + new Vec2(-18, 0);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", group, 6, 1f)).Ok);                     // the thickest group
            var ev = G.Run(sim, 3);
            var landing = ev.Where(e => e.Type == CoreEvents.ShotLanding && e.Id == id).ToList();
            Assert.NotEmpty(landing);
            Assert.True(Vec2.Dist(landing[0].Pos, group) < 3f, $"the volley lands at {landing[0].Pos}, the group is at {group}");
            Assert.Equal(2.5f, landing[0].Amount, 2);
        }

        [Fact]
        public void Without_aim_densest_the_same_tower_takes_the_nearest_as_towers_do()
        {
            var (sim, id, s) = Tower(aimDensest: false);
            var pos = sim.World.Buildings.items[s].Pos;
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", pos + new Vec2(10, 0), 1, 1f)).Ok);
            var group = pos + new Vec2(-18, 0);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", group, 6, 1f)).Ok);
            var ev = G.Run(sim, 3);
            var landing = ev.Where(e => e.Type == CoreEvents.ShotLanding && e.Id == id).ToList();
            Assert.NotEmpty(landing);
            Assert.True(Vec2.Dist(landing[0].Pos, group) > 5f, "the default aim is not the group");
        }
    }
}
