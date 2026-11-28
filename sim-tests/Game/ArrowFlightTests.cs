#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov, rules 113 (his "the arrows can't cross the material ... you can shoot an arrow towards a tower you can see or a curved shoot can
    /// reach ... Just not through it"; design: one flight for every arrow): a tower's and the hero's arrows are checked on the same curved flight
    /// as the enemies' (World.ShotHeight), with their own numbers: limits.json "shotFlights" per projectile (its arc), "towerShotFromMetres" and
    /// "unitShotFromMetres" (how high it leaves), "shotAimMetres" (how high on the monster it lands). A projectile not listed keeps its own way.
    /// The scene: the fire on the low ground, a plateau 12 m high starting 8 m north of the shooter; one monster held 1 m in from the rim (a
    /// clearing arc reaches it), or one held set back (the flight would go through the rock).
    /// </summary>
    public class ArrowFlightTests
    {
        readonly ITestOutputHelper output;
        public ArrowFlightTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>Hits on the one held monster in 6 s by the shooter ("tower": an arrow tower on the low ground; "hero": the hero standing there).</summary>
        int Hits(string shooter, float setBack, int rules = World.RulesNow, bool ordered = false)
        {
            var c = G.Content();
            var limits = (JObject)c.Limits;
            limits["shotFlights"] = new JObject { ["arrow"] = new JObject { ["arcPerMetre"] = 0.2083, ["arcMaxMetres"] = 2.5 } };
            limits["towerShotFromMetres"] = 4; limits["unitShotFromMetres"] = 1.2; limits["shotAimMetres"] = 1;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 9000));
            var w = sim.World; var g = w.Grid;
            var h = sim.State.Hearthfire.Pos;
            var stand = h + new Vec2(0, 12);
            float rim = g.CellCentre(g.CellOf(stand + new Vec2(0, 8))).y - g.CellSize * 0.5f;   // the plateau's south edge on the cell lines
            g.MarkPlateau(new[] { new Vec2(h.x - 40, rim), new Vec2(h.x + 40, rim), new Vec2(h.x + 40, rim + 40), new Vec2(h.x - 40, rim + 40) }, 1, 12f);
            w.MarkFlowDirty();
            int shooterId;
            if (shooter == "tower")
            {
                var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(stand, 2), 0));
                Assert.True(t.Ok, t.ToString());
                shooterId = t.Id;
                Assert.True(sim.Apply(new HeroMove(h + new Vec2(0, -10))).Ok);   // the hero out of it, behind the fire
            }
            else
            {
                shooterId = sim.State.Hero.Id;
                Assert.True(sim.Apply(new HeroMove(stand)).Ok);
            }
            G.Run(sim, Ticks * 10);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var at = new Vec2(stand.x, rim + setBack);
            int e = w.SpawnEnemy(sim.Content.Tables.FindEnemy("husk"), at, -1);
            Assert.True(g.level[g.CellOf(at)] == 1, "the monster stands on the plateau");
            int hits = 0;
            if (ordered) Assert.True(sim.Apply(new AttackTarget(new System.Collections.Generic.List<int> { shooterId }, e)).Ok);   // the player's order: shoot that one
            closest = float.MaxValue;
            for (int tick = 0; tick < Ticks * 6; tick++)
            {
                if (w.Enemies.TryResolve(e, out int es)) { w.Enemies.hp[es] = w.Enemies.maxHp[es] = 1e6f; w.Enemies.x[es] = at.x; w.Enemies.y[es] = at.y; }
                if (shooter == "hero" && w.Units.TryResolve(shooterId, out int hs))
                {
                    if (!ordered) { w.Units.x[hs] = stand.x; w.Units.y[hs] = stand.y; }
                    closest = System.Math.Min(closest, Vec2.Dist(new Vec2(w.Units.x[hs], w.Units.y[hs]), at));
                }
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.Hit && ev.Id == e && ev.Other == shooterId) hits++;
            }
            output.WriteLine($"rules {rules}, {(ordered ? "ordered " : "")}{shooter} on the low ground 8 m from a 12 m cliff, the monster {setBack} m in from the rim ({Vec2.Dist(stand, at):0.0} m off): {hits} hits, came within {closest:0.0} m");
            return hits;
        }

        float closest;

        /// <summary>23 Nov (design: "a hero target the player orders is shot only when the flight clears ... when it does not, the hero walks toward it until it does"): an order is no way through the rock.</summary>
        [Fact]
        public void An_ordered_target_behind_the_rim_is_not_shot_through_the_rock_he_walks_toward_it()
        {
            Assert.Equal(0, Hits("hero", 3f, ordered: true));
            Assert.True(closest < 10.5f, $"he walked toward it (came within {closest:0.0} m; he stood 11 m off)");
            Assert.True(Hits("hero", 1f, ordered: true) > 0, "one at the rim, its flight clear, is shot on the order");
            Assert.True(Hits("hero", 3f, World.RulesAllArrowsFly - 1, ordered: true) > 0, "before: the order shot it through the rock");
        }

        /// <summary>Map: a map that loads a ring's slice shoots none of some names the full game lists; such a name is passed over.</summary>
        [Fact]
        public void A_listed_projectile_nothing_shoots_is_passed_over()
        {
            var c = G.Content();
            ((JObject)c.Limits)["shotFlights"] = new JObject { ["arrow"] = new JObject { ["arcPerMetre"] = 0.125, ["arcMaxMetres"] = 2.5 }, ["no_such_shot"] = new JObject { ["arcPerMetre"] = 1 } };
            var t = GameContent.Build(c).Tables;
            Assert.True(t.HasFlight(t.Projectiles.Find("arrow")));
            Assert.Equal(-1, t.Projectiles.Find("no_such_shot"));
        }

        [Fact]
        public void A_low_tower_hits_a_monster_at_the_rim_its_arc_clears_and_not_one_set_back()
        {
            Assert.True(Hits("tower", 1f) > 0, "the arc clears the rim");
            Assert.Equal(0, Hits("tower", 6f));
            Assert.Equal(0, Hits("tower", 1f, World.RulesAllArrowsFly - 1));   // before: any higher ground on the line hid it (rules 95)
        }

        [Fact]
        public void The_hero_hits_a_monster_at_the_rim_and_not_one_whose_flight_goes_through_the_rock()
        {
            Assert.True(Hits("hero", 1f) > 0, "the arc clears the rim");
            Assert.Equal(0, Hits("hero", 3f));
            Assert.True(Hits("hero", 3f, World.RulesAllArrowsFly - 1) > 0, "before: his arrows went through the rock");
        }
    }
}
