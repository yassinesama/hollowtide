using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov, rules 30 (Yassine via design): an archer shoots traps, then units, then towers, then other buildings, then wooden walls and
    /// gates; stone only when it is the only thing in its way, and its arrows wear stone by the wall kind's "arrowTakes".
    /// </summary>
    public class ArcherOrderTests
    {
        (float stone, float wood) Loss(int rules, bool woodStub, float arrowTakes = 1f, float hurtFloor = 0f, float ring = 8f)
        {
            var c = G.Content();
            c.Buildings["walls"]["stone"]["arrowTakes"] = arrowTakes;
            c.Enemies["bone_archer"]["hurtFloor"] = hurtFloor;
            c.Enemies["bone_archer"]["range"] = 12;   // the geometry below is for a reach of 12 (content raised it to 13 on 19 Nov night)
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "block", "plank" }) Assert.True(sim.Apply(new DebugGive(item, 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            var r4 = new[] { new Vec2(-ring, -ring), new Vec2(ring, -ring), new Vec2(ring, ring), new Vec2(-ring, ring) };
            for (int i = 0; i < 4; i++) { var r = sim.Apply(new PlaceWall(h + r4[i], h + r4[(i + 1) % 4], "stone")); Assert.True(r.Ok, r.ToString()); }
            if (woodStub) { var r = sim.Apply(new PlaceWall(h + new Vec2(6, 20), h + new Vec2(8, 20), "palisade")); Assert.True(r.Ok, r.ToString()); }
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var r0 = sim.Apply(new DebugSpawnEnemyAt("bone_archer", h + new Vec2(0, 30), 1, 1f));
            Assert.True(r0.Ok, r0.ToString());
            int archer = 0;
            var en = sim.World.Enemies;
            for (int q = 0; q < en.High; q++) if (en.IsAlive(q) && sim.Content.Tables.Enemies[en.kind[q]].Name == "bone_archer" && System.Math.Abs(en.y[q] - h.y - 30) < 2) archer = en.IdOf(q);
            float stone = 0, wood = 0;
            foreach (var ev in G.Run(sim, 20 * 40))
            {
                if (ev.Type != CoreEvents.Hit || ev.Other != archer || !sim.World.Walls.TryResolve(ev.Id, out int ws)) continue;
                if (sim.Content.Tables.Walls[sim.World.Walls.items[ws].Kind].Burns) wood += ev.Amount; else stone += ev.Amount;
            }
            return (stone, wood);
        }

        [Fact]
        public void A_wooden_piece_in_range_is_shot_before_the_stone_on_its_road()
        {
            var old = Loss(World.RulesShooterOrder - 1, true);
            Assert.True(old.stone > 0, "before, it shot the stone on its road");
            Assert.Equal(0f, old.wood);
            var now = Loss(World.RulesShooterOrder, true);
            Assert.Equal(0f, now.stone);
            Assert.True(now.wood > 0, "the wooden piece first");
        }

        [Fact]
        public void Stone_alone_in_its_way_is_worn_by_arrowTakes_and_not_shot_below_the_floor()
        {
            float full = Loss(World.RulesShooterOrder, false, 1f, 0f, 16f).stone;
            float quarter = Loss(World.RulesShooterOrder, false, 0.25f, 0f, 16f).stone;
            Assert.True(full > 0, "stone alone in its way is shot (the base out of its reach behind it)");
            Assert.Equal(full * 0.25f, quarter, 2);
            Assert.Equal(0f, Loss(World.RulesShooterOrder, false, 0.25f, 2f, 16f).stone);   // a quarter of 4 is under a floor of 2: no hurt, not chosen
        }
    }
}
