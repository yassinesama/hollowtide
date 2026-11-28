using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 19 Nov night, rules 90 (him: "The giant shielding should be shielded too. The ballista should focus them." and "Ok for the catapult, but
    // only for a moment. It cracks it for like 3 seconds."): a dome holder is safe from towers that do not pierce domes; the ballista goes for
    // the holders first; a rock that cracks domes puts one down for its crack time.
    public class DomeHolderTests
    {
        readonly ITestOutputHelper output;
        public DomeHolderTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Range(int rules, string lanes, System.Action<ContentSet> tweak = null)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray();
            j["range"] = JObject.Parse(@"{""lanes"": " + lanes + @", ""endlessPile"": true, ""noNight"": true, ""noLose"": true, ""buildAnywhere"": true, ""endlessAmmo"": true}");
            var c = G.Content();
            tweak?.Invoke(c);
            return Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/test-range"), c, 1, TestGame.Options(so => so.Rules = rules));
        }

        const string Giants = @"[{""id"": ""giants"", ""enemy"": ""shield_husk"", ""count"": 4, ""everySeconds"": 30, ""from"": [-26, 20], ""to"": [26, 20], ""width"": 6}]";

        static int Kills(Hollowtide.Game.Sim sim, string kind, int seconds)
        {
            int k = sim.Content.Tables.FindEnemy(kind), n = 0;
            for (int t = 0; t < 20 * seconds; t++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.Died && e.Other == 1 && e.Kind == k) n++;
            return n;
        }

        [Theory]
        [InlineData(GameRules.RulesDomeHolder - 1)]
        [InlineData(GameRules.RulesDomeHolder)]
        public void Arrow_towers_alone_never_kill_a_giant_under_its_own_dome(int rules)
        {
            // 27 Nov, FTT-327: the giant of FTT-294 has 1800 life; four arrow towers do not kill one in a minute even with no dome (rules 89),
            // so the "before" half proved nothing. The scene is about the dome, drawn for its old 600.
            var sim = Range(rules, Giants, c => ((JObject)c.Enemies["shield_husk"])["hp"] = 600);
            foreach (int x in new[] { -16, -8, 0, 8 }) Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(x, 14), 2), 0)).Ok);
            int kills = Kills(sim, "shield_husk", 60);
            output.WriteLine($"rules {rules}: {kills} giants killed by arrows");
            if (rules < GameRules.RulesDomeHolder) Assert.True(kills > 0, "arrows killed none before either: the test proves nothing");
            else Assert.Equal(0, kills);
        }

        [Theory]
        [InlineData(GameRules.RulesDomeHolder - 1)]
        [InlineData(GameRules.RulesDomeHolder)]
        public void The_ballista_goes_for_the_giant_first(int rules)
        {
            var sim = Range(rules, @"[{""id"": ""giant"", ""enemy"": ""shield_husk"", ""count"": 1, ""everySeconds"": 60, ""from"": [-26, 20], ""to"": [26, 20]},
                {""id"": ""golem"", ""enemy"": ""golem"", ""count"": 1, ""everySeconds"": 60, ""from"": [-21, 17], ""to"": [26, 17]}]");   // nearer the ballista than the giant, and tougher
            var b = sim.Apply(new PlaceBuilding("ballista_mast", sim.SnapBuilding(new Vec2(-20, 14), 2), 0));
            Assert.True(b.Ok, b.ToString());
            Assert.True(sim.Apply(new SetTargetRule(b.Id, Hollowtide.Game.TargetRule.Nearest)).Ok);   // its rule alone would pick the nearer golem
            int giant = sim.Content.Tables.FindEnemy("shield_husk"), first = -1;
            for (int t = 0; t < 20 * 20 && first < 0; t++)
                foreach (var e in sim.Tick())
                    if (e.Type == CoreEvents.ShotFired && e.Id == b.Id && sim.World.Enemies.TryResolve(e.Other, out int es)) { first = sim.World.Enemies.kind[es]; break; }
            output.WriteLine($"rules {rules}: first bolt at {(first >= 0 ? sim.Content.Tables.Enemies[first].Name : "nothing")}");
            if (rules < GameRules.RulesDomeHolder) Assert.NotEqual(giant, first);
            else Assert.Equal(giant, first);
        }

        [Fact]
        public void A_cracking_rock_opens_the_dome_for_its_crack_time_and_a_second_rock_starts_it_over()
        {
            var sim = Range(GameRules.RulesDomeHolder, Giants, c =>
            {
                foreach (var f in ((JObject)c.Buildings["catapult"]["feeds"]).Properties()) ((JObject)f.Value)["cracksDome"] = true;
                ((JObject)c.Enemies["shield_husk"])["domeCrackSeconds"] = 3;
            });
            var arrows = new List<int>();
            foreach (int x in new[] { -16, -8, 0, 8 }) { var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(x, 14), 2), 0)); Assert.True(r.Ok); arrows.Add(r.Id); }
            var cat = sim.Apply(new PlaceBuilding("catapult", sim.SnapBuilding(new Vec2(-4, 4), 3), 0));
            Assert.True(cat.Ok, cat.ToString());
            int giant = sim.Content.Tables.FindEnemy("shield_husk");
            var openSince = new Dictionary<int, int>();   // holder id to the tick its crack last began
            int cracks = 0, restarts = 0, arrowHitsOpen = 0, arrowHitsClosed = 0, kills = 0;
            for (int t = 0; t < 20 * 60; t++)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == (int)EventType.DomeCracked) { cracks++; if (openSince.ContainsKey(e.Id)) restarts++; openSince[e.Id] = sim.TickCount; }
                    if (e.Type == (int)EventType.DomeRestored)
                    {
                        Assert.True(openSince.TryGetValue(e.Id, out int since), "restored with no crack");
                        Assert.InRange(sim.TickCount - since, 3 * 20 - 1, 3 * 20 + 1);   // three seconds after the LAST rock
                        openSince.Remove(e.Id);
                    }
                    if (e.Type == CoreEvents.Hit && arrows.Contains(e.Other) && sim.World.Enemies.TryResolve(e.Id, out int hs) && sim.World.Enemies.kind[hs] == giant)
                    {
                        if (e.Amount > 0) { if (openSince.ContainsKey(e.Id)) arrowHitsOpen++; else arrowHitsClosed++; }
                    }
                    if (e.Type == CoreEvents.Died && e.Other == 1 && e.Kind == giant) { kills++; openSince.Remove(e.Id); }
                }
            output.WriteLine($"{cracks} cracks ({restarts} started over), arrow hits on giants: {arrowHitsOpen} while cracked, {arrowHitsClosed} while whole; {kills} giants killed");
            Assert.True(cracks > 0, "no rock cracked a dome");
            Assert.True(arrowHitsOpen > 0, "arrows never got through a cracked dome");
            Assert.Equal(0, arrowHitsClosed);
        }
    }
}
