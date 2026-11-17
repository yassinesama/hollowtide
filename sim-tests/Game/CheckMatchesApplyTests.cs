using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, the night's mistakes: the ghost read a Check that judged another line than the one dragged (the guided pinned line), and a
    // refusal that left the ghost's fields empty. Check(cmd) and Apply(cmd) on the same state must give the same answer, for every kind of
    // command, on random inputs; and a refused PlaceBuilding or PlaceBelt still carries what the ghost prints.
    public class CheckMatchesApplyTests
    {
        readonly ITestOutputHelper output;
        public CheckMatchesApplyTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Valley(bool rich)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 7, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetCoreLevel(5));
            if (rich) foreach (var item in new[] { "wood", "plank", "stone", "block", "iron" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        static int AnyId(Hollowtide.Game.Sim sim, Random rng)
        {
            var b = sim.World.Buildings;
            var ids = new List<int>();
            for (int i = 0; i < b.High; i++) if (b.IsAlive(i)) ids.Add(b.Items[i].Id);
            return ids.Count == 0 ? 0 : ids[rng.Next(ids.Count)];
        }

        static int AnyNode(Hollowtide.Game.Sim sim, Random rng)
        {
            var n = sim.World.Nodes;
            var ids = new List<int>();
            for (int i = 0; i < n.High; i++) if (n.IsAlive(i) && Vec2.Dist(n.Items[i].Pos, sim.Map.Hearthfire) < 30) ids.Add(n.Items[i].Id);
            return ids.Count == 0 ? 0 : ids[rng.Next(ids.Count)];
        }

        static Command Random(Hollowtide.Game.Sim sim, Random rng)
        {
            var kinds = new List<string>(sim.State.LoadedBuildings);
            Vec2 near(float r) => sim.Map.Hearthfire + new Vec2((float)(rng.NextDouble() * 2 - 1) * r, (float)(rng.NextDouble() * 2 - 1) * r);
            Vec2 tile(float r) { var p = near(r); return new Vec2((float)Math.Floor(p.x) + 0.5f, (float)Math.Floor(p.y) + 0.5f); }
            switch (rng.Next(12))
            {
                case 0: case 1: case 2:
                    {
                        var p = near(18);
                        return new PlaceBuilding(kinds[rng.Next(kinds.Count)], new Vec2((float)Math.Round(p.x * 2) / 2, (float)Math.Round(p.y * 2) / 2), rng.Next(4));
                    }
                case 3: case 4:
                    {
                        var a = tile(16);
                        var b = rng.Next(2) == 0 ? new Vec2(a.x + rng.Next(-8, 9), a.y) : new Vec2(a.x, a.y + rng.Next(-8, 9));
                        var c = rng.Next(2) == 0 ? new Vec2(b.x, b.y + rng.Next(-8, 9)) : new Vec2(b.x + rng.Next(-8, 9), b.y);
                        return new PlaceBelt(new List<Vec2> { a, b, c });
                    }
                case 5: return new PlaceSplitter(tile(16), rng.Next(4));
                case 6:
                    {
                        var a = near(16);
                        return new PlaceWall(new Vec2((float)Math.Round(a.x), (float)Math.Round(a.y)), new Vec2((float)Math.Round(a.x) + rng.Next(-6, 7), (float)Math.Round(a.y)), "palisade");
                    }
                case 7: return new Remove(AnyId(sim, rng));
                case 8: return new UpgradeBuilding(AnyId(sim, rng));
                case 9: return new HeroGather(AnyNode(sim, rng));
                case 10: return new MoveBuilding(AnyId(sim, rng), near(16), rng.Next(4));
                default: return new GrowHearthfire();
            }
        }

        [Theory]
        [InlineData(true, 11)]
        [InlineData(false, 12)]
        public void Check_and_apply_give_the_same_answer_on_random_commands(bool rich, int seed)
        {
            var sim = Valley(rich);
            var rng = new Random(seed);
            int ok = 0, refused = 0;
            var why = new Dictionary<string, int>();
            for (int i = 0; i < 600; i++)
            {
                var cmd = Random(sim, rng);
                var check = sim.Check(cmd);
                var done = sim.Apply(cmd);
                Assert.True(check.Ok == done.Ok && check.Reason == done.Reason, $"#{i} {cmd}: Check said {(check.Ok ? "ok" : check.Reason)}, Apply said {(done.Ok ? "ok" : done.Reason)}");
                if (done.Ok) ok++; else { refused++; why[done.Reason] = why.TryGetValue(done.Reason, out int n) ? n + 1 : 1; }
                if (i % 5 == 0) sim.Tick();
            }
            output.WriteLine($"{ok} done, {refused} refused: {string.Join(", ", why)}");
            Assert.True(ok > 30, "too few commands went through to prove anything");
        }

        [Fact]
        public void A_refused_camp_still_says_its_trees_and_a_refused_belt_still_says_its_line_and_tile()
        {
            var sim = Valley(false);
            var n = sim.World.Nodes;
            Vec2 tree = default;
            for (int i = 0; i < n.High; i++) if (n.IsAlive(i) && sim.State.NodeKindName(n.Items[i].Kind) == "woods" && Vec2.Dist(n.Items[i].Pos, sim.Map.Hearthfire) < 25) { tree = n.Items[i].Pos; break; }
            var camp = new Vec2((float)Math.Round(tree.x), (float)Math.Round(tree.y));
            // Empty the pile: the camp is refused for wood, yet its trees and what it lacks are said.
            foreach (var item in new[] { "wood", "plank" }) sim.Apply(new DebugGive(item, -100000));
            var r = sim.Check(new PlaceBuilding("lumber_camp", camp + new Vec2(0, -3), 0));
            output.WriteLine($"camp: {r.Reason}, in reach {r.InReach}, needed {r.Needed}, missing {(r.Missing == null ? "-" : string.Join(",", r.Missing))}");
            Assert.False(r.Ok);
            Assert.True(r.InReach > 0);
            if (r.Reason.StartsWith("not_enough")) Assert.NotNull(r.Missing);
            // A belt through the trees: refused forest, the line drawn and the tree tile named.
            var a = new Vec2((float)Math.Floor(tree.x) + 0.5f, (float)Math.Floor(tree.y) + 6.5f);
            var belt = sim.Check(new PlaceBelt(new List<Vec2> { a, new Vec2(a.x, a.y - 12) }));
            output.WriteLine($"belt: {belt.Reason} at {belt.RefusedAt}, {belt.Points?.Count} points");
            if (belt.Reason == "forest")
            {
                Assert.NotNull(belt.RefusedAt);
                Assert.NotNull(belt.Points);
            }
        }

        [Fact]
        public void The_bar_and_a_row_read_what_the_pile_pays_from_the_sim()
        {
            var sim = Valley(false);
            foreach (var item in new[] { "wood", "plank" }) sim.Apply(new DebugGive(item, -100000));
            int campWood = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("lumber_camp")].Cost.Count(sim.State.ItemIndex("wood"));   // content tunes it (1af2463: 45)
            int have = 2 * campWood + campWood / 2;                                            // two camps and a half
            sim.Apply(new DebugGive("wood", have));
            var bill = sim.Bill("lumber_camp");
            Assert.Null(bill.Short);
            Assert.Equal(campWood, bill.Pays["wood"]);
            var row = sim.PaysInOrder(new[] { "lumber_camp", "lumber_camp", "lumber_camp" });
            output.WriteLine(string.Join(", ", row));
            Assert.Null(row[0]); Assert.Null(row[1]);
            Assert.Equal("not_enough_wood", row[2]);                                            // the third finds half a camp left
            Assert.Equal(have, sim.World.PileOf(sim.State.ItemIndex("wood")));                  // nothing taken
            sim.Apply(new DebugGive("wood", -100000));
            Assert.Equal(sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("arrow_tower")].Range + sim.World.TowerRangeAdd, sim.GhostRange("arrow_tower"));
            Assert.Equal(0f, sim.GhostRange("lumber_camp"));
            var none = sim.Bill("lumber_camp");
            Assert.Equal("not_enough_wood", none.Short);
            Assert.Equal(campWood, none.Missing["wood"]);
        }

        /// <summary>Every route the sim proposes between standing pieces is one PlaceBelt takes, or the router says why not.</summary>
        public static void RoutesHold(Hollowtide.Game.Sim sim, System.Random rng, int pairs, ITestOutputHelper output)
        {
            var b = sim.World.Buildings;
            var ids = new List<int>();
            for (int i = 0; i < b.High; i++) if (b.IsAlive(i) && !b.Items[i].Wrecked) ids.Add(b.Items[i].Id);
            int ok = 0, no = 0;
            var why = new Dictionary<string, int>();
            bool all = ids.Count * (ids.Count - 1) <= pairs;                                     // few pieces: every pair, both ways
            int total = all ? ids.Count * ids.Count : pairs;
            for (int n = 0; n < total && ids.Count > 1; n++)
            {
                int a = all ? ids[n / ids.Count] : ids[rng.Next(ids.Count)], c = all ? ids[n % ids.Count] : ids[rng.Next(ids.Count)];
                if (a == c) continue;
                var r = sim.RouteBelt(a, c);
                if (!r.Ok) { no++; why[r.Reason] = why.TryGetValue(r.Reason, out int k) ? k + 1 : 1; continue; }
                var check = sim.Check(new PlaceBelt(new List<Vec2>(r.Points)));
                Assert.True(check.Ok, $"route {sim.State.BuildingKindName(B(sim, a).Kind)} to {sim.State.BuildingKindName(B(sim, c).Kind)} {string.Join(" ", r.Points)} refused {check.Reason}");
                ok++;
            }
            output.WriteLine($"routes: {ok} laid, {no} said no ({string.Join(", ", why)})");
        }

        static Building B(Hollowtide.Game.Sim sim, int id) { sim.World.Buildings.TryResolve(id, out int s); return sim.World.Buildings.Items[s]; }

        [Theory]
        [InlineData(true, 21)]
        [InlineData(false, 22)]
        public void A_route_the_sim_proposes_is_one_place_belt_takes(bool rich, int seed)
        {
            var sim = Valley(rich);
            sim.Apply(new DebugBuildRadius(60));
            var rng = new Random(seed);
            for (int i = 0; i < 400; i++) { var cmd = Random(sim, rng); if (cmd is PlaceBuilding || cmd is PlaceBelt || cmd is PlaceSplitter) sim.Apply(cmd); if (i % 10 == 0) sim.Tick(); }
            RoutesHold(sim, rng, 200, output);
        }
    }
}
