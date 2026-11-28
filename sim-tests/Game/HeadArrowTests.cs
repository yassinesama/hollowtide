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
    /// 26 Nov, FTT fire-stun-arrows-rules (his pick on FTT-158): two new arrow heads, made at the combiner like the others and eaten by the
    /// arrow, volley and ballista towers. A fire arrow (coal head): the monster burns about 4 s and fire ignores armour. A stun arrow (silver
    /// head): the monster stops about 1 s. No new rule: a tower's feed row already says what a hit does ("damageKind", "effect" with
    /// "burnSeconds" and "burnDamagePerSecond", or "stunSeconds"), and armour only cuts a physical hit (World.AfterArmor). These tests give
    /// the three towers the rows map will write, the numbers read from them, and prove each effect in a real fight.
    /// </summary>
    public class HeadArrowTests
    {
        readonly ITestOutputHelper output;
        public HeadArrowTests(ITestOutputHelper o) { output = o; }

        public const float BurnSeconds = 4f, BurnPerSecond = 5f, StunSeconds = 1f;

        /// <summary>The feed rows map writes for an arrow of this head on this tower: the tower's stone arrow feed with the head's hit.</summary>
        static JObject FeedOf(JObject stone, string head)
        {
            var f = (JObject)stone.DeepClone();
            f.Remove("effect");
            switch (head)
            {
                case "fire": f["damageKind"] = "fire"; f["effect"] = "burn"; f["burnSeconds"] = BurnSeconds; f["burnDamagePerSecond"] = BurnPerSecond; break;
                case "stun": f["effect"] = "stun"; f["stunSeconds"] = StunSeconds; break;
                case "plain": break;
            }
            return f;
        }

        /// <summary>What the first hit of this tower, fed only this arrow, did to one monster: the hit, the effects it left, how far it went on.</summary>
        sealed class FirstHit { public float Amount, BurnLeft, BurnDps, StunLeft, MovedAfter, HpLostAfter; public bool HitAgain; }

        FirstHit Shoot(string tower, string head, string enemy, float armor = -1f)
        {
            var c = G.Content();
            if (armor >= 0f) ((JObject)c.Enemies[enemy]!)["armor"] = armor;   // the frozen content predates the armoured monsters
            string item = head + "_arrow";
            ((JObject)c.Items)[item] = new JObject { ["color"] = "#444444", ["raw"] = false, ["level"] = 1, ["ring"] = 0, ["icon"] = "Items/stone_arrow", ["name"] = head + " arrow", ["plural"] = head + " arrows" };
            var row = (JObject)c.Buildings[tower]!;
            var stone = (JObject)row["feeds"]!["stone_arrow"]!;
            row["feeds"] = new JObject { [item] = FeedOf(stone, head) };
            row["feedPriority"] = new JArray(item);
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var it in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(it, 9000));
            var h = sim.State.Hearthfire.Pos;
            var tw = sim.Apply(new PlaceBuilding(tower, sim.SnapBuilding(h + new Vec2(0, 8), 2), 0));
            Assert.True(tw.Ok, tw.ToString());
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(tw.Id, out int tb));
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy(enemy), w.Buildings.items[tb].Pos + new Vec2(0, 6), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f;
            var r = new FirstHit();
            for (int t = 0; t < 20 * 30; t++)
            {
                var hit = sim.Tick().ToArray().FirstOrDefault(ev => ev.Type == CoreEvents.Hit && ev.Id == id && ev.Other == tw.Id);
                if (hit.Type != CoreEvents.Hit) continue;
                Assert.True(w.Enemies.TryResolve(id, out s));
                r.Amount = hit.Amount; r.BurnLeft = w.Enemies.burnLeft[s]; r.BurnDps = w.Enemies.burnDps[s]; r.StunLeft = w.Enemies.stunLeft[s];
                // The next 0.75 s: how far it went and what it lost, with any further hit of the tower noted (its own damage is not the burn's).
                var at = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                float hp = w.Enemies.hp[s];
                for (int u = 0; u < 15; u++)
                    foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.Hit && ev.Id == id) r.HitAgain = true;
                r.MovedAfter = Vec2.Dist(at, new Vec2(w.Enemies.x[s], w.Enemies.y[s]));
                r.HpLostAfter = hp - w.Enemies.hp[s];
                output.WriteLine($"{tower} {head} arrow on a {enemy}: hit {r.Amount}, burn {r.BurnLeft:0.00} s at {r.BurnDps}/s, stun {r.StunLeft:0.00} s; next 0.75 s moved {r.MovedAfter:0.00} m, lost {r.HpLostAfter:0.0}{(r.HitAgain ? " (hit again)" : "")}");
                return r;
            }
            Assert.Fail($"{tower} never hit the {enemy} with a {head} arrow");
            return r;
        }

        [Theory]
        [InlineData("arrow_tower")]
        [InlineData("volley_tower")]
        [InlineData("ballista_mast")]
        public void A_fire_arrow_sets_the_monster_burning_from_its_row(string tower)
        {
            var r = Shoot(tower, "fire", "runner");
            Assert.True(r.Amount > 0, "the hit");
            Assert.InRange(r.BurnLeft, BurnSeconds - 0.06f, BurnSeconds);
            Assert.True(r.BurnDps > 0, "it burns");
            if (!r.HitAgain) Assert.InRange(r.HpLostAfter, r.BurnDps * 0.7f, r.BurnDps * 0.85f + 0.01f);   // 15 or 16 ticks of burning, nothing else
        }

        [Theory]
        [InlineData("arrow_tower")]
        [InlineData("volley_tower")]
        [InlineData("ballista_mast")]
        public void A_stun_arrow_stops_the_monster_from_its_row(string tower)
        {
            var r = Shoot(tower, "stun", "runner");
            Assert.InRange(r.StunLeft, StunSeconds - 0.06f, StunSeconds);
            Assert.True(r.MovedAfter < 0.05f, $"it stood still for 0.75 s, moved {r.MovedAfter} m");
            var plain = Shoot(tower, "plain", "runner");
            Assert.True(plain.StunLeft <= 0f && plain.MovedAfter > 0.5f, $"a plain arrow does not stop it: moved {plain.MovedAfter} m");
        }

        /// <summary>Fire ignores armour: on an armoured golem the fire arrow's hit is whole, the same arrow as a plain one loses the armour.</summary>
        [Fact]
        public void A_fire_arrow_ignores_armour()
        {
            var fire = Shoot("arrow_tower", "fire", "golem", 3f);
            var plain = Shoot("arrow_tower", "plain", "golem", 3f);
            Assert.True(fire.Amount > plain.Amount + 0.5f, $"fire {fire.Amount}, plain {plain.Amount}");
        }
    }
}
