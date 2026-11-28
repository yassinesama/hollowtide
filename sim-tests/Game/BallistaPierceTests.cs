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
    /// 19 Nov night, rules 73 (Yassine via design: the ballista on the ground hits exactly one, still through a dome's skin; against flyers it
    /// impales along its line): with "pierceAir" on its feed, a bolt at a flyer goes through up to that many, one on the ground hits only that one.
    /// </summary>
    public class BallistaPierceTests
    {
        readonly ITestOutputHelper output;
        public BallistaPierceTests(ITestOutputHelper o) { output = o; }

        int FirstBoltHits(int rules, string kind)
        {
            var c = G.Content();
            foreach (var f in ((JObject)c.Buildings["ballista_mast"]["feeds"]).Properties()) { ((JObject)f.Value)["pierceAir"] = 5; ((JObject)f.Value)["pierceCount"] = 3; ((JObject)f.Value)["pierceReachTiles"] = 4; ((JObject)f.Value)["pierceWidthTiles"] = 0.75; }   // its own numbers (23 Nov: the live ballista no longer pierces on the ground; 25 Nov: a piercing feed writes its reach and width)
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 9000)).Ok);
            Assert.True(sim.Apply(new DebugGive("plank", 9000)).Ok);   // 19 Nov night: content prices towers in planks too
            var h = sim.State.Hearthfire.Pos;
            var tw = sim.Apply(new PlaceBuilding("ballista_mast", sim.SnapBuilding(h + new Vec2(0, 8), 2), 0));
            Assert.True(tw.Ok, tw.ToString());
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World;
            w.Buildings.TryResolve(tw.Id, out int tb);
            var tp = w.Buildings.items[tb].Pos;
            var mine = new HashSet<int>();
            for (int i = 0; i < 5; i++)   // a file straight out from the tower, 0.8 m apart
            {
                int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), tp + new Vec2(0, 5 + 0.8f * i), -1);   // inside its reach (10 m since 19 Nov night)
                w.Enemies.TryResolve(id, out int es); w.Enemies.hp[es] = w.Enemies.maxHp[es] = 1e6f; w.Enemies.stunLeft[es] = 30f;   // they hold still
                mine.Add(id);
            }
            var hit = new HashSet<int>(); bool fired = false; int after = 0;
            for (int t = 0; t < 20 * 20 && after < 20; t++)
            {
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type == CoreEvents.ShotFired && ev.Id == tw.Id) { if (fired) after = 99; fired = true; }
                    if (ev.Type == CoreEvents.Hit && ev.Other == tw.Id && mine.Contains(ev.Id) && ev.Amount > 0) hit.Add(ev.Id);
                }
                if (fired) after++;
            }
            output.WriteLine($"rules {rules}, a bolt at 5 {kind}s in a file: {hit.Count} hit");
            return hit.Count;
        }

        [Fact]
        public void On_the_ground_one_bolt_hits_one()
        {
            Assert.True(FirstBoltHits(World.RulesPierceAir - 1, "runner") > 1, "before, it went through");
            Assert.Equal(1, FirstBoltHits(World.RulesNow, "runner"));
        }

        [Fact]
        public void In_the_air_one_bolt_impales_the_line()
        {
            Assert.Equal(5, FirstBoltHits(World.RulesNow, "bat"));
        }
    }
}
