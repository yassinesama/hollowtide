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
    /// 19 Nov night (his order: "For the tower, let's have an upgrade with plank first? ... fire faster and a bit harder"): an arrow tower's
    /// row lists "tiers"; UpgradeTower buys the next one from the pile, refused with a plain reason, keeping place, ammo and focus; the shots
    /// come faster and harder; a save keeps the tier.
    /// </summary>
    public class TowerTierTests
    {
        readonly ITestOutputHelper output;
        public TowerTierTests(ITestOutputHelper o) { output = o; }

        const string Tier = "[{\"name\": \"plank\", \"price\": {\"plank\": 20}, \"rateScale\": 1.25, \"damageScale\": 1.2, \"hp\": 400, \"model\": \"arrow_tower_plank\"}]";

        static ContentSet WithTier() { var c = G.Content(); ((JObject)c.Buildings["arrow_tower"])["tiers"] = JArray.Parse(Tier); return c; }

        static Hollowtide.Game.Sim New(int planks)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), WithTier(), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            foreach (var item in new[] { "wood", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 2000)).Ok);
            if (planks > 0) Assert.True(sim.Apply(new DebugGive("plank", planks)).Ok);
            return sim;
        }

        static int Tower(Hollowtide.Game.Sim sim)
        {
            var h = sim.State.Hearthfire.Pos;
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(8, 0), 2), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20);
            return r.Id;
        }

        [Fact]
        public void The_upgrade_is_allowed_or_refused_with_a_plain_reason()
        {
            var poor = New(0);
            int t0 = Tower(poor);
            poor.World.AddToPile(poor.State.ItemIndex("plank"), -poor.State.Pile["plank"]);   // the test map starts with planks now; none for this refusal
            Assert.Equal("not_enough_plank", poor.Check(new UpgradeTower(t0)).Reason);
            Assert.Equal(Reasons.NoTarget, poor.Check(new UpgradeTower(999999)).Reason);
            var mill = poor.Apply(new PlaceBuilding("sawmill", poor.SnapBuilding(poor.State.Hearthfire.Pos + new Vec2(-10, -6), 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            Assert.Equal(Reasons.NotATower, poor.Check(new UpgradeTower(mill.Id)).Reason);

            var sim = New(100);
            int t = Tower(sim);
            var ask = sim.Check(new UpgradeTower(t));
            Assert.True(ask.Ok, ask.ToString());
            Assert.Equal(20, ask.Cost["plank"]);
            int plank = sim.State.ItemIndex("plank"), before = sim.World.PileOf(plank);
            var seen = new List<SimEvent>();
            var done = sim.Apply(new UpgradeTower(t));
            Assert.True(done.Ok, done.ToString());
            seen.AddRange(G.Run(sim, 1));
            Assert.Equal(before - 20, sim.World.PileOf(plank));
            Assert.Equal(Reasons.TopTier, sim.Check(new UpgradeTower(t)).Reason);
            Assert.True(sim.World.Buildings.TryResolve(t, out int s));
            Assert.Equal(1, sim.World.TierCount(t));
            Assert.Equal(400f, sim.World.Buildings.items[s].MaxHp);
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            int i = System.Array.IndexOf(snap.BuildingId, t, 0, snap.BuildingCount);
            Assert.Equal(1, snap.BuildingTier[i]); Assert.Equal(1, snap.BuildingTierMax[i]); Assert.Equal("arrow_tower_plank", snap.BuildingTierModel[i]);
        }

        [Fact]
        public void An_upgraded_tower_keeps_its_place_ammo_and_focus_and_shoots_faster_and_harder()
        {
            (int shots, float damage, Vec2 pos, int ammo, int focus, int tier) Shoot(bool upgrade)
            {
                var sim = New(100);
                int t = Tower(sim);
                Assert.True(sim.Apply(new SetFocus(new List<int> { t }, "strongest")).Ok);
                Assert.True(sim.Apply(new DebugKeepHoppers("wood")).Ok);
                G.Run(sim, 20);
                if (upgrade) Assert.True(sim.Apply(new UpgradeTower(t)).Ok);
                Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
                Assert.True(sim.World.Buildings.TryResolve(t, out int s));
                var p = sim.World.Buildings.items[s].Pos;
                int e = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), p + new Vec2(6, 0), -1);
                Assert.True(sim.World.Enemies.TryResolve(e, out int es));
                sim.World.Enemies.hp[es] = sim.World.Enemies.maxHp[es] = 1e7f;
                int shots = 0; float dmg = 0;
                for (int g = 0; g < 20 * 20; g++)
                {
                    if (sim.World.Enemies.TryResolve(e, out int es2)) { sim.World.Enemies.x[es2] = p.x + 6; sim.World.Enemies.y[es2] = p.y; }   // held in range
                    foreach (var ev in sim.Tick().ToArray())
                    {
                        if (ev.Type == CoreEvents.ShotFired && ev.Id == t) shots++;
                        if (ev.Type == CoreEvents.Hit && ev.Id == e && ev.Other == t) dmg = System.Math.Max(dmg, ev.Amount);
                    }
                }
                Assert.True(sim.World.Buildings.TryResolve(t, out s));
                var b = sim.World.Buildings.items[s];
                return (shots, dmg, b.Pos, b.Ammo, b.FocusFirst, sim.World.TierCount(t));
            }
            var plain = Shoot(false);
            var up = Shoot(true);
            output.WriteLine($"own: {plain.shots} shots, {plain.damage:0.0} a hit; plank tier: {up.shots} shots, {up.damage:0.0} a hit");
            Assert.Equal(1, up.tier);
            Assert.Equal(plain.pos, up.pos);
            Assert.Equal(plain.ammo, up.ammo);
            Assert.Equal(plain.focus, up.focus);
            Assert.True(up.shots > plain.shots, "faster");
            Assert.True(up.damage > plain.damage * 1.15f, "harder");
        }

        [Fact]
        public void A_save_keeps_the_tier()
        {
            var sim = New(100);
            int t = Tower(sim);
            Assert.True(sim.Apply(new UpgradeTower(t)).Ok);
            G.Run(sim, 10);
            var back = Hollowtide.Game.Sim.ResumeState(G.Treeless(), WithTier(), sim.SaveState(), new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5 });
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.True(back.World.Buildings.TryResolve(t, out int s));
            Assert.Equal(1, back.World.TierCount(t));
            Assert.Equal(Reasons.TopTier, back.Check(new UpgradeTower(t)).Reason);
        }

        [Fact]
        public void On_the_abbey_with_contents_own_tier_the_arrow_tower_goes_up_at_once()
        {
            // 19 Nov night (world: "the check answers ok ... BuildingTier is still 0 after 20 s"): the real rows, the real map.
            var o = new SimOptions { FireCannotGoOut = true, IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")), G.RealContent(), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 500));
            var h = sim.State.Hearthfire.Pos;
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(6, 6), 2), 0) { ByPlayer = true });
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 20);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            var filler = new Hollowtide.View.SnapshotFiller(sim);
            filler.Fill(s);   // the same snapshot kept from frame to frame, as the game does
            var up = sim.Apply(new UpgradeTower(r.Id));
            Assert.True(up.Ok, up.ToString());
            Assert.Equal(1, sim.World.TierCount(r.Id));
            G.Run(sim, 2);
            filler.Fill(s);
            int i = System.Array.IndexOf(s.BuildingId, r.Id, 0, s.BuildingCount);
            Assert.Equal(1, s.BuildingTier[i]);
            Assert.Equal("arrow_tower_plank", s.BuildingTierModel[i]);
        }
    }
}
