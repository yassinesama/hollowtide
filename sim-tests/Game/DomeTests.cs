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
    /// 19 Nov, rules 49 (Yassine via design, "Spice" 1): the shield husk holds a dome while its shield stands. Up to its capacity of others on foot
    /// gather in it and keep inside as it walks; a tower's shot does nothing to them there unless the tower pierces domes (the ballista mast).
    /// </summary>
    public class DomeTests
    {
        readonly ITestOutputHelper output;
        public DomeTests(ITestOutputHelper o) { output = o; }

        sealed class Run
        {
            public int MaxSheltered, HurtInside, BouncedInside, PiercedInside, TicksIn, TicksOut, Ups, Downs;
        }

        Run Night(int rules, string tower, bool burnShield = false)
        {
            var c = G.Content();
            var husk = (JObject)c.Enemies["shield_husk"];
            // 19 Nov night: content's own dome numbers (his ask: radius 3.2, capacity 10, gathering from 7 tiles); the test reads them.
            ((JObject)c.Buildings["ballista_mast"])["piercesDome"] = true;
            ((JObject)c.Buildings["ballista_mast"])["range"] = 18;   // 19 Nov night: the ballista's 10 m since content's tower roles; this scene is about the dome, laid for 18
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; so.MaxRing = 3; });
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            var t = sim.Apply(new PlaceBuilding(tower, sim.SnapBuilding(h + new Vec2(8, 10), 2), 0));
            Assert.True(t.Ok, t.ToString());
            int towerId = t.Id;
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(towerId, out int ts);
            sim.World.Buildings.items[ts].Protected = true;
            Assert.True(sim.Apply(new SetFocus(new System.Collections.Generic.List<int> { towerId }, "runner")).Ok);   // at those under the dome, not the giant holding it
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var tb = sim.Content.Tables;
            int huskId = sim.World.SpawnEnemy(tb.FindEnemy("shield_husk"), h + new Vec2(0, 30), -1);
            for (int i = 0; i < 6; i++) sim.World.SpawnEnemy(tb.FindEnemy("runner"), h + new Vec2(-3 + 1.2f * i, 34), -1);   // all within its gathering reach
            var r = new Run();
            var w = sim.World;
            var wasInside = new HashSet<int>();
            for (int tick = 0; tick < 20 * 60; tick++)   // 60 s: the giant (content 19 Nov night) walks slower
            {
                if (tick % 20 == 0) sim.Apply(new DebugFillHoppers());
                if (burnShield && tick == 20 * 8 && w.Enemies.TryResolve(huskId, out int hb)) w.Enemies.shieldGone[hb] = true;
                float radius = tb.Enemy(tb.FindEnemy("shield_husk")).DomeRadius;
                var insideBefore = new HashSet<int>();
                if (w.Enemies.TryResolve(huskId, out int h0))
                    for (int s = 0; s < w.Enemies.High; s++)
                        if (w.Enemies.IsAlive(s) && sim.Hooks.ShelterOf(w.Enemies.IdOf(s)) != 0 && Vec2.Dist(new Vec2(w.Enemies.x[s], w.Enemies.y[s]), new Vec2(w.Enemies.x[h0], w.Enemies.y[h0])) <= radius * 0.9f)   // well inside, not on the rim
                            insideBefore.Add(w.Enemies.IdOf(s));
                // 27 Nov, FTT-327 (the giant of FTT-294, a dome 8 tiles round): one under the dome before the tick may leave it during the tick (rules
                // 66: the holder two tiles behind it on its road) and take an arrow then, while still inside the circle; it was out of the dome, so
                // only those under it both before and after the tick count.
                var evs = sim.Tick().ToArray();
                bool huskThere = w.Enemies.TryResolve(huskId, out int hs);
                int sheltered = 0;
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || sim.Hooks.ShelterOf(w.Enemies.IdOf(s)) == 0) continue;
                    sheltered++;
                    if (!huskThere) continue;
                    bool inside = Vec2.Dist(new Vec2(w.Enemies.x[s], w.Enemies.y[s]), new Vec2(w.Enemies.x[hs], w.Enemies.y[hs])) <= radius;
                    if (inside) { r.TicksIn++; wasInside.Add(w.Enemies.IdOf(s)); }
                    else if (wasInside.Contains(w.Enemies.IdOf(s))) r.TicksOut++;
                }
                r.MaxSheltered = System.Math.Max(r.MaxSheltered, sheltered);
                foreach (var ev in evs)
                {
                    if (ev.Type == (int)EventType.DomeUp) r.Ups++;
                    if (ev.Type == (int)EventType.DomeDown) r.Downs++;
                    if ((ev.Type != CoreEvents.Hit && ev.Type != CoreEvents.Bounced) || ev.Other != towerId || !insideBefore.Contains(ev.Id) || sim.Hooks.ShelterOf(ev.Id) == 0) continue;   // FTT-327: and still under it after the tick (below)
                    if (ev.Type == CoreEvents.Bounced) r.BouncedInside++;
                    else if (ev.Amount > 0) { if (tb.Building(sim.World.Buildings.items[ts].Kind).PiercesDome) r.PiercedInside++; else r.HurtInside++; }
                }
            }
            output.WriteLine($"rules {rules}, {tower}{(burnShield ? ", shield burnt at 8 s" : "")}: most sheltered {r.MaxSheltered}, ticks inside {r.TicksIn}, outside after joining {r.TicksOut}, tower hits hurting inside {r.HurtInside}, bounced inside {r.BouncedInside}, pierced inside {r.PiercedInside}, domes up {r.Ups}, down {r.Downs}");
            return r;
        }

        [Fact]
        public void Runners_shelter_in_the_dome_up_to_its_capacity_and_arrows_bounce_off_them()
        {
            var before = Night(GameRules.RulesDomes - 1, "arrow_tower");
            Assert.Equal(0, before.MaxSheltered);
            var now = Night(GameRules.RulesDomeHolder - 1, "arrow_tower");   // the bounce; from rules 90 the tower does not aim into the dome at all (DomeHolderTests)
            var hk = GameContent.Build(G.Content()).Tables.Enemy(GameContent.Build(G.Content()).Tables.FindEnemy("shield_husk"));
            Assert.InRange(now.MaxSheltered, System.Math.Min(6, hk.DomeCapacity), hk.DomeCapacity);   // its six runners at least (the night's others may join), never past its capacity
            Assert.Equal(1, now.Ups);
            Assert.True(now.TicksOut * 10 < now.TicksIn, $"{now.TicksOut} ticks outside, {now.TicksIn} inside");
            Assert.Equal(0, now.HurtInside);
            Assert.True(now.BouncedInside > 0, "the tower shot at them and its arrows bounced");
        }

        [Fact]
        public void The_ballista_pierces_the_dome()
        {
            var now = Night(World.RulesNow, "ballista_mast");
            Assert.True(now.PiercedInside > 0, "its bolts hurt those inside");
        }

        [Fact]
        public void The_dome_falls_with_the_shield()
        {
            var now = Night(World.RulesNow, "arrow_tower", burnShield: true);
            Assert.Equal(1, now.Downs);
        }
    }
}
