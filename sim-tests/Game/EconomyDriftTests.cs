#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov (BRIEF-next-build C0, his words: "make sure that the calculator gets values from the source of truth ... so that if we change a
    /// number, the calculator still nails it"): the economy calculator (content/economy.py) copies four rules of the game in Python. This test
    /// asks the calculator for its figures on the same content the tests read (economy.py --drift) and plays each case in the rules:
    /// a tower's hit on every plain monster (vs, armour and its floor), a rock growing back in the slowest season, what a mine digs in a
    /// minute, and a belt's speed in every season. A rule that changes in one and not the other turns this red: fix the copy that drifted.
    /// Needs python3 on the PATH (the calculator is Python).
    /// </summary>
    public class EconomyDriftTests
    {
        readonly ITestOutputHelper output;
        public EconomyDriftTests(ITestOutputHelper o) { output = o; }

        static JObject Figures()
        {
            var script = Path.Combine(Fixtures.RepoRoot, "content", "economy.py");
            var psi = new ProcessStartInfo("python3") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in new[] { "-I", script, "--content", Fixtures.ContentDir, "--map", "first", "--drift" }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            string text = p.StandardOutput.ReadToEnd(), err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == 0, "economy.py --drift failed: " + err);
            return JObject.Parse(text);
        }

        static Hollowtide.Game.Sim Make(Action<ContentSet>? edit = null)
        {
            var c = G.Content();
            edit?.Invoke(c);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "plank", "stone", "block", "iron" }) sim.Apply(new DebugGive(item, 5000));
            return sim;
        }

        /// <summary>
        /// Makes the hits that follow come from a standing tower, as a tower's shot does (World.Fire sets the shooter): a monster's "takes" and
        /// "onlyTowersHurt" read who shot. The shooter is a private field of the world; a test sets it by name rather than fly a projectile.
        /// </summary>
        static void AsATower(Hollowtide.Game.Sim sim)
        {
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(sim.State.Hearthfire.Pos + new Vec2(0, 10), 2), 0));
            Assert.True(r.Ok, r.ToString());
            var field = typeof(World).GetField("hitSource", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.NotNull(field);
            field!.SetValue(sim.World, r.Id);
        }

        /// <summary>The rules' hit of this tower's feed on this monster, or null when the rules have no such tower, feed or monster.</summary>
        static float? Hit(Hollowtide.Game.Sim sim, Dictionary<int, int> spawned, string tower, string item, string enemy)
        {
            var t = sim.Content.Tables;
            int bk = t.FindBuilding(tower), it = t.Items.Find(item), ek = t.FindEnemy(enemy);
            if (bk < 0 || it < 0 || ek < 0) return null;
            var shot = t.Buildings[bk].FeedByItem?[it];
            if (shot == null) return null;
            var w = sim.World;
            if (!spawned.TryGetValue(ek, out int id)) spawned[ek] = id = w.SpawnEnemy(ek, sim.State.Hearthfire.Pos + new Vec2(0, 60), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f;
            return w.DamageEnemy(s, shot.Damage, shot, new EventBuffer(64));
        }

        void SameHits(Hollowtide.Game.Sim sim, IEnumerable<JToken> cases, string enemyOverride = "")
        {
            var spawned = new Dictionary<int, int>();
            AsATower(sim);
            int compared = 0;
            var wrong = new List<string>();
            foreach (var c in cases)
            {
                string tower = (string)c["tower"]!, item = (string)c["item"]!, enemy = enemyOverride.Length > 0 ? enemyOverride : (string)c["enemy"]!;
                float calc = (float)c["hit"]!;
                var rules = Hit(sim, spawned, tower, item, enemy);
                if (rules == null) continue;
                compared++;
                if (Math.Abs(rules.Value - calc) > 1e-3f + 1e-4f * Math.Abs(calc)) wrong.Add($"{tower} + {item} on {enemy}: rules {rules.Value}, calculator {calc}");
            }
            output.WriteLine($"{compared} hits compared");
            foreach (var w in wrong) output.WriteLine(w);
            Assert.True(compared > 0, "no hit case found in the rules");
            Assert.Empty(wrong);
        }

        [Fact]
        public void A_hit_is_the_same_in_the_rules_and_the_calculator()
        {
            SameHits(Make(), Figures()["hits"]!);
        }

        [Fact]
        public void Armour_and_its_floor_are_the_same_in_the_rules_and_the_calculator()
        {
            var a = Figures()["armour"];
            Assert.True(a != null && a.Type == JTokenType.Object, "the calculator found no monster without armour");
            string enemy = (string)a!["enemy"]!;
            var sim = Make(c => ((JObject)c.Enemies[enemy]!)["armor"] = (float)a["armor"]!);
            SameHits(sim, a["hits"]!, enemy);
        }

        [Fact]
        public void A_rock_grows_back_as_the_calculator_says()
        {
            var f = Figures();
            var r = f["regrow"]!;
            int seconds = (int)f["seconds"]!;
            var sim = Make(c => c.Limits["depositsUnlimited"] = false);
            Assert.True(sim.Apply(new DebugSetSeason((string)r["season"]!)).Ok);
            var w = sim.World;
            int kind = sim.Content.Tables.NodeKinds.Find((string)r["node"]!);
            int slot = -1;
            for (int s = 0; s < w.Nodes.High && slot < 0; s++) if (w.Nodes.IsAlive(s) && w.Nodes.items[s].Kind == kind) slot = s;
            Assert.True(slot >= 0, "no " + r["node"] + " on the first map");
            w.Nodes.items[slot].Remaining = (float)r["start"]!;
            G.Run(sim, seconds * SimTime.TicksPerSecond);
            float got = w.Nodes.items[slot].Remaining, want = (float)r["expected"]!, step = (float)r["perSecond"]!;
            output.WriteLine($"{r["node"]} in {r["season"]}: rules {got}, calculator {want} after {seconds} s");
            Assert.InRange(got, want - step - 1e-3f, want + step + 1e-3f);   // one second's growth either way: where the second falls
        }

        [Fact]
        public void A_mine_digs_what_the_calculator_says()
        {
            var f = Figures();
            var m = f["mine"]!;
            int seconds = (int)f["seconds"]!;
            var sim = Make();
            var w = sim.World;
            var t = sim.Content.Tables;
            int kind = t.NodeKinds.Find((string)m["node"]!);
            int placed = 0;
            for (int s = 0; s < w.Nodes.High && placed == 0; s++)
            {
                if (!w.Nodes.IsAlive(s) || w.Nodes.items[s].Kind != kind) continue;
                var at = w.Nodes.items[s].Pos;
                // FTT-371: on the node itself first (from rules 146 a mine stands on top of its node); beside it as before
                foreach (var d in new[] { Vec2.Zero, new Vec2(3, 0), new Vec2(-3, 0), new Vec2(0, 3), new Vec2(0, -3), new Vec2(4, 0), new Vec2(-4, 0), new Vec2(0, 4), new Vec2(0, -4) })
                {
                    var r = sim.Apply(new PlaceBuilding((string)m["building"]!, sim.SnapBuilding(at + d, 2), 0));
                    if (r.Ok) { placed = r.Id; break; }
                }
            }
            Assert.True(placed != 0, "no spot for a " + m["building"] + " by a " + m["node"]);
            G.Run(sim, SimTime.TicksPerSecond);
            Assert.True(w.Buildings.TryResolve(placed, out int b));
            int node = w.Buildings.items[b].NodeSlot;
            Assert.True(node >= 0 && w.Nodes.items[node].Kind == kind, "the mine works another kind of node");
            float purity = w.Nodes.items[node].Purity;
            int dug = 0;
            for (int i = 0; i < seconds * SimTime.TicksPerSecond; i++)
            {
                sim.Tick();
                ref var bb = ref w.Buildings.items[b];
                dug += bb.OutTotal;
                Array.Clear(bb.Out, 0, bb.Out.Length);   // a belt takes every item at once
                bb.OutTotal = 0;
            }
            float want = (float)m["perPurity"]! * purity;
            output.WriteLine($"{m["building"]} on {m["node"]} (purity {purity}): rules {dug}, calculator {want} in {seconds} s");
            Assert.InRange(dug, want - 1.001f, want + 1.001f);   // one item either way: where the first one falls
        }

        [Fact]
        public void A_belt_runs_at_the_calculator_speed_in_every_season()
        {
            var sim = Make();
            var t = sim.Content.Tables;
            foreach (var s in Figures()["belt"]!)
            {
                Assert.True(sim.Apply(new DebugSetSeason((string)s["season"]!)).Ok);
                float mps = t.Belt.Speed * sim.World.BeltSpeedScale;
                output.WriteLine($"{s["season"]}: rules {mps} m/s, {mps / t.Belt.Spacing} items/s; calculator {s["metresPerSecond"]}, {s["itemsPerSecond"]}");
                Assert.Equal((float)s["metresPerSecond"]!, mps, 3);
                Assert.Equal((float)s["itemsPerSecond"]!, mps / t.Belt.Spacing, 3);
            }
        }
    }
}
