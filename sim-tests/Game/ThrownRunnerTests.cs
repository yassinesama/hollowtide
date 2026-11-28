using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 68 (Yassine: "the catapults could throw runners entirely! and the runners would land wherever they would, dealing
    /// damage (take 50% damage) and start attacking where they are"): a catapult with a live runner beside it throws the runner at what it aims at.
    /// </summary>
    public class ThrownRunnerTests
    {
        readonly ITestOutputHelper output;
        public ThrownRunnerTests(ITestOutputHelper o) { output = o; }

        const string Row = "{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 300, \"speed\": 1, \"size\": 1.8, \"range\": 22, \"damage\": 40, \"attacksPerSecond\": 0.3, \"windupSeconds\": 0.5, \"targets\": \"tower_or_refiner\", \"projectile\": \"skullRock\", \"projectileSpeed\": 18, \"siegeWalls\": true, \"siegeHoldSeconds\": 25, \"siegeStepTiles\": 6, \"siegeCloseShare\": 0.5, \"throws\": {\"escortWaitSeconds\": 20, \"enemy\": \"runner\", \"loadReachTiles\": 3, \"landDamage\": 30, \"landRadiusTiles\": 2.5, \"lifeLoss\": 0.5, \"scatterTiles\": 1, \"flightSeconds\": 1.5}}";

        sealed class Run { public int Loaded, Thrown, Skulls, Landed, LandedInside, DiedOnLanding, StruckInside; public float Dealt; }

        Run Night(int rules, int runners, float runnerLife01)
        {
            var c = G.ShortestWalk(G.Content());   // staged walks past placed walls
            c.Enemies["test_catapult"] = JObject.Parse(Row);
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 10), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            // A closed stone square round the tower: the only way in is over.
            float x0 = h.x - 6, x1 = h.x + 6, y0 = h.y + 4, y1 = h.y + 16;
            var ps = new[] { new Vec2(x0, y1), new Vec2(x1, y1), new Vec2(x1, y0), new Vec2(x0, y0), new Vec2(x0, y1) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")); Assert.True(lay.Ok, lay.ToString()); }
            G.Run(sim, 20 * 40);
            var w = sim.World; var t = sim.Content.Tables;
            w.Buildings.TryResolve(tower.Id, out int tb); w.Buildings.items[tb].Protected = true;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int cat = w.SpawnEnemy(t.FindEnemy("test_catapult"), h + new Vec2(0, 42), -1);
            w.Enemies.TryResolve(cat, out int cs); w.Enemies.hp[cs] = w.Enemies.maxHp[cs] = 1e6f;
            bool Inside(Vec2 p) => p.x > x0 && p.x < x1 && p.y > y0 && p.y < y1;
            var r = new Run(); int rock = t.Projectiles.Find("skullRock"); bool sent = false;
            var mine = new System.Collections.Generic.HashSet<int>();
            int landed = 0;
            for (int tick = 0; tick < 20 * 60; tick++)
            {
                if (w.Enemies.TryResolve(cat, out cs) && w.Enemies.state[cs] == (byte)EnemyState.Attacking) sent = true;
                if (sent && mine.Count < runners && tick % (20 * 4) == 0)
                {
                    // a stream of runners going by it, one every 4 s
                    var at = new Vec2(w.Enemies.x[cs], w.Enemies.y[cs]);
                    int id = w.SpawnEnemy(t.FindEnemy("runner"), at + new Vec2(0, 1.5f), -1);
                    if (rules >= World.RulesPassFighters) w.Follows(id, t.FindEnemy("test_catapult"));   // rules 97: a plain one walks past a catapult standing to shoot; sent with it, it keeps beside it
                    mine.Add(id);
                    w.Enemies.TryResolve(id, out int rs); w.Enemies.hp[rs] = w.Enemies.maxHp[rs] * runnerLife01;
                }
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type == CoreEvents.Loaded && ev.Id == cat) r.Loaded++;
                    if (ev.Type == CoreEvents.ShotFired && ev.Id == cat && ev.Kind == CoreEvents.ThrownBody) r.Thrown++;
                    if ((ev.Type == CoreEvents.ShotFired && ev.Id == cat && ev.Kind == rock) || (ev.Type == CoreEvents.EnemyShot && ev.Id == cat)) r.Skulls++;   // a rock at a tower flies; at a wall it lands at once
                    if (ev.Type == CoreEvents.ThrownLanded)
                    {
                        r.Landed++; r.Dealt += ev.Amount;
                        if (Inside(ev.Pos)) r.LandedInside++;
                        if (ev.Other == 0) r.DiedOnLanding++;
                    }
                    if (ev.Type == CoreEvents.EnemyStruck && mine.Contains(ev.Id) && Inside(new Vec2(w.Enemies.TryResolve(ev.Id, out int ss) ? w.Enemies.x[ss] : 0, w.Enemies.TryResolve(ev.Id, out ss) ? w.Enemies.y[ss] : 0))) r.StruckInside++;
                    if (ev.Type == CoreEvents.ThrownLanded) landed = ev.Id;
                }
            }
            output.WriteLine($"rules {rules}, {runners} runners at {runnerLife01:0.00} life beside it: loaded {r.Loaded}, thrown {r.Thrown}, skulls {r.Skulls}, landed {r.Landed} (inside {r.LandedInside}, died {r.DiedOnLanding}), landing damage {r.Dealt:0}, blows struck inside {r.StruckInside}");
            return r;
        }

        [Fact]
        public void Thrown_over_a_stone_wall_it_lands_inside_and_attacks()
        {
            var before = Night(World.RulesThrow - 1, 3, 1f);
            Assert.Equal(0, before.Thrown);
            var now = Night(World.RulesNow, 3, 1f);
            Assert.True(now.Thrown >= 3, $"{now.Thrown} thrown");
            Assert.Equal(now.Thrown, now.Loaded);
            Assert.True(now.LandedInside >= 3, $"{now.LandedInside} landed inside");
            Assert.Equal(0, now.DiedOnLanding);
            Assert.True(now.Dealt > 0, "the landing hurt something");
            Assert.True(now.StruckInside > 0, "it fought where it fell");
        }

        /// <summary>
        /// 19 Nov night, rules 71 (design: in world's scene the runners outran the catapult and none was loaded): five runners sent with a catapult
        /// (their row follows it) walk beside it and get thrown. Content's real rows, a stone square round an arrow tower.
        /// </summary>
        (int thrown, int escortsHit) Escorted(int rules)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.ShortestWalk(G.Content()), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 10), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            float x0 = h.x - 6, x1 = h.x + 6, y0 = h.y + 4, y1 = h.y + 16;
            var ps = new[] { new Vec2(x0, y1), new Vec2(x1, y1), new Vec2(x1, y0), new Vec2(x0, y0), new Vec2(x0, y1) };
            for (int i = 0; i + 1 < ps.Length; i++) Assert.True(sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")).Ok);
            G.Run(sim, 20 * 40);
            var w = sim.World; var t = sim.Content.Tables;
            w.Buildings.TryResolve(tower.Id, out int tb); w.Buildings.items[tb].Protected = true;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int catKind = t.FindEnemy("skeleton_catapult");
            Assert.True(t.Enemies[catKind].ThrowsKind == t.FindEnemy("runner"), "content's catapult throws runners");
            int cat = w.SpawnEnemy(catKind, h + new Vec2(0, 50), -1);
            w.Enemies.TryResolve(cat, out int cs); w.Enemies.hp[cs] = w.Enemies.maxHp[cs] = 1e6f;
            var mine = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 5; i++) { int r = w.SpawnEnemy(t.FindEnemy("runner"), h + new Vec2(-2 + i, 52), -1); w.Follows(r, catKind); mine.Add(r); }
            int thrown = 0;
            for (int tick = 0; tick < 20 * 120; tick++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.Loaded && ev.Id == cat && mine.Contains(ev.Other)) thrown++;
            output.WriteLine($"rules {rules}, a catapult (content's row) with 5 runners following it: thrown {thrown} of 5");
            return (thrown, 0);
        }

        [Fact]
        public void Runners_sent_with_a_catapult_stay_with_it_and_get_thrown()
        {
            Assert.True(Escorted(World.RulesEscort - 1).thrown <= 1);
            Assert.True(Escorted(World.RulesNow).thrown >= 4);
        }

        [Fact]
        public void A_runner_under_half_its_life_dies_on_landing()
        {
            var now = Night(World.RulesNow, 2, 0.4f);
            Assert.True(now.Landed >= 2, $"{now.Landed} landed");
            Assert.Equal(now.Landed, now.DiedOnLanding);
        }

        [Fact]
        public void With_no_runner_near_it_throws_its_skull()
        {
            var now = Night(World.RulesNow, 0, 1f);
            Assert.Equal(0, now.Thrown);
            Assert.True(now.Skulls >= 3, $"{now.Skulls} skulls");
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>19 Nov night (sound: events 80 and 81 came out nameless and silent): every event id the sim's core raises has a name in EventType.</summary>
    public class EventNamesTests
    {
        [Fact]
        public void Every_core_event_has_a_name()
        {
            var named = new System.Collections.Generic.HashSet<int>(System.Enum.GetValues(typeof(EventType)).Cast<EventType>().Select(v => (int)v));
            var missing = typeof(CoreEvents).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(int) && (int)f.GetRawConstantValue() >= 0 && !named.Contains((int)f.GetRawConstantValue()))
                .Select(f => f.Name + " " + f.GetRawConstantValue()).ToList();
            Assert.True(missing.Count == 0, "no name in EventType: " + string.Join(", ", missing));
        }
    }
}
