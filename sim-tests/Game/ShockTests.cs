#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, rules 136 (card shock-snapshot, for world's buzz loop and electrified look): a lightning stun sets the Shocked bit beside
    /// Stunned and remembers the ammo item that stunned (copper or silver); the picture carries both. A stun arrow stuns but never shocks.
    /// </summary>
    public class ShockTests
    {
        readonly ITestOutputHelper output;
        public ShockTests(ITestOutputHelper o) { output = o; }

        /// <summary>One hit of this tower's feed for this item on a fresh runner, then a tick: its effect bits, and the item World.ShockItem says.</summary>
        static (byte fx, int item, byte pictured, int pictureItem) HitWith(int rules, string tower, string item)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 20; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(ContentSet.FromDirectory(Fixtures.LiveContentDir), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            var t = sim.Content.Tables; var w = sim.World;
            var shot = t.Buildings[t.FindBuilding(tower)].FeedByItem[t.Items.Find(item)]!;
            int id = w.SpawnEnemy(t.FindEnemy("runner"), sim.State.Hearthfire.Pos + new Vec2(0, 40), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f;
            w.DamageEnemy(s, 1f, shot, new EventBuffer(16));
            sim.Tick();
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            return (w.Enemies.effects[s], w.ShockItem(id), snap.Enemies.Effects[s], snap.Enemies.ShockItem[s]);
        }

        [Fact]
        public void A_lightning_stun_shocks_with_its_ammo_a_stun_arrow_only_stuns()
        {
            var t = GameContent.Build(ContentSet.FromDirectory(Fixtures.LiveContentDir), 3, "desktop").Tables;
            int copper = t.Items.Find("copper"), silver = t.Items.Find("silver");
            var c = HitWith(World.RulesNow, "tesla_tower", "copper");
            var sv = HitWith(World.RulesNow, "tesla_tower", "silver");
            var arrow = HitWith(World.RulesNow, "arrow_tower", "stun_arrow");
            output.WriteLine($"copper: bits {c.fx} item {c.item} (picture {c.pictured}, {c.pictureItem}); silver: bits {sv.fx} item {sv.item}; stun arrow: bits {arrow.fx} item {arrow.item}");
            const byte stunned = (byte)Effects.Stunned, shocked = (byte)Effects.Shocked;
            Assert.Equal(stunned | shocked, c.fx & (stunned | shocked)); Assert.Equal(copper, c.item);
            Assert.Equal(stunned | shocked, c.pictured & (stunned | shocked)); Assert.Equal(copper, c.pictureItem);
            Assert.Equal(stunned | shocked, sv.fx & (stunned | shocked)); Assert.Equal(silver, sv.item);
            Assert.Equal(stunned, arrow.fx & (stunned | shocked)); Assert.Equal(-1, arrow.item); Assert.Equal(-1, arrow.pictureItem);
            var before = HitWith(World.RulesShock - 1, "tesla_tower", "silver");
            Assert.Equal(0, before.fx & shocked);   // before rules 136 no shock
        }

        [Fact]
        public void A_sound_row_reads_its_fade_out()
        {
            var table = SoundTable.From("{\"loops\": {\"buzz\": {\"clip\": \"buzz.ogg\", \"fadeOutSeconds\": 0.4}, \"hum\": {\"clip\": \"hum.ogg\"}}}");
            Assert.Equal(0.4f, table.Loops[0].FadeOutSeconds);
            Assert.Null(table.Loops[1].FadeOutSeconds);
        }
    }
}
