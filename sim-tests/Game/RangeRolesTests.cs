using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (him, after going through the whole Range: "the ballista is the one that really destroys bosses and tanks. Turret arrow is
    /// good against boss but excellent against single target. Volley is terrible unless there is a big group of runners I suppose that would
    /// overwhelm a wall."): today's balance locked as ROLES, not numbers. On content's maps/range, each of the three towers alone beside every
    /// A lane, and beside the runner lane held at its wall (B), for two spawn periods with endless ammo. The roles are asserted. The
    /// numbers are written to sim-tests/out/range-roles.txt and COMPARED with the tracked sim-tests/fixtures/range-roles-baseline.txt
    /// (20 Nov: a test never writes into a tracked folder): a changed row is a red test with its diff, and the baseline is written again
    /// on purpose with HT_NET_WRITE=1, as the other golden files are.
    /// </summary>
    public class RangeRolesTests
    {
        readonly ITestOutputHelper output;
        public RangeRolesTests(ITestOutputHelper output) { this.output = output; }

        static readonly string[] Towers = { "arrow_tower", "volley_tower", "ballista_mast" };
        const string HeldRow = "runner_B";   // the runner group held at a wall that holds: the dense crowd

        sealed class Cell { public float Damage; public int Kills; public bool Placed; }

        [Fact, Trait("speed", "slow")]
        public void Each_tower_keeps_his_role_on_the_range()
        {
            var table = new Dictionary<string, Dictionary<string, Cell>>();   // row (lane id) to tower to its numbers
            var rowKind = new Dictionary<string, EnemyKind>();
            var rowCount = new Dictionary<string, int>();
            int periods = 2;
            float every = 20;
            foreach (var tower in Towers)
            {
                var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "range.json"));
                map.Prebuilt?.Buildings.Clear();   // his strips' own towers out: one tower of a kind per row
                map.Prebuilt?.Fill.Clear();
                var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent()), 1, TestGame.Options());
                var t = sim.Content.Tables;
                var k = t.Buildings[t.FindBuilding(tower)];
                var rows = new List<int>();
                for (int i = 0; i < sim.World.Lanes.Count; i++)
                {
                    string id = map.Lanes[i].Id;
                    if (id.EndsWith("_A") || id == HeldRow) rows.Add(i);
                }
                var placedBy = new Dictionary<int, int>();   // lane to tower id
                foreach (int li in rows)
                {
                    var ln = sim.World.Lanes[li];
                    string id = map.Lanes[li].Id;
                    every = ln.Every;
                    rowKind[id] = t.Enemies[ln.Kind];
                    rowCount[id] = ln.Count;
                    if (!table.TryGetValue(id, out var byTower)) table[id] = byTower = new Dictionary<string, Cell>();
                    byTower[tower] = new Cell();
                    var along = (ln.To - ln.From).Normalized;
                    var side = new Vec2(-along.y, along.x);
                    // the held row: just short of its wall; the others a little way in from where they come out
                    float into = id == HeldRow ? HeldSpot(sim, ln) : Math.Max(6f, k.Range * 0.6f);
                    int placed = 0;
                    foreach (float off in new[] { 5f, -5f, 7f, -7f, 4f, -4f, 9f, -9f })
                        foreach (float slide in new[] { 0f, -3f, 3f, -6f, 6f })
                        {
                            if (placed != 0 || Math.Abs(off) > k.Range - 1f) continue;
                            var r = sim.Apply(new PlaceBuilding(tower, sim.SnapBuilding(ln.From + along * (into + slide) + side * off, (int)Math.Round(k.Size)), 0) { ByPlayer = true });
                            if (r.Ok) placed = r.Id;
                        }
                    if (placed != 0) { placedBy[li] = placed; byTower[tower].Placed = true; }
                }
                G.Run(sim, (int)(20 * every * periods) + 20);
                var lanes = sim.LaneCounts();
                foreach (var (li, tid) in placedBy)
                {
                    string id = map.Lanes[li].Id;
                    var c = table[id][tower];
                    foreach (var tc in sim.TowerCounts().Where(x => x.Tower == tid)) { c.Damage += tc.Damage; c.Kills += tc.Kills; }
                    c.Damage /= periods;
                }
            }

            // the numbers, compared with the tracked baseline after the roles
            var sb = new StringBuilder();
            sb.AppendLine($"# Range roles baseline: damage and kills per spawn period ({every:0} s), one tower beside the row, two periods, endless ammo.");
            sb.AppendLine($"# rules {World.RulesNow}, the tests' frozen content. A row is a lane: <kind>_A, and {HeldRow} (runners held at a wall that holds).");
            sb.AppendLine("row\tkind\tcount\t" + string.Join("\t", Towers.Select(x => x + " dmg\t" + x + " kills")));
            foreach (var row in table.Keys.OrderBy(x => x))
                sb.AppendLine($"{row}\t{rowKind[row].Name}\t{rowCount[row]}\t" + string.Join("\t", Towers.Select(x => table[row].TryGetValue(x, out var c) && c.Placed ? $"{c.Damage:0}\t{c.Kills / (float)periods:0.#}" : "-\t-")));
            string text = sb.ToString().Replace("\r\n", "\n");
            string outDir = Path.Combine(Fixtures.RepoRoot, "sim-tests", "out");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "range-roles.txt"), text);
            output.WriteLine(text);

            // his roles
            var broke = new List<string>();
            var t2 = GameContent.Build(G.RealContent()).Tables;
            string ClassOf(EnemyKind ek) => ek.Class >= 0 && ek.Class < t2.EnemyClasses.Count ? t2.EnemyClasses[ek.Class] : "";
            float D(string row, string tower) => table[row].TryGetValue(tower, out var c) && c.Placed ? c.Damage : -1f;
            bool CanHurt(string tower, EnemyKind ek)
            {
                var bk = t2.Buildings[t2.FindBuilding(tower)];
                if (ek.Flies ? !bk.HitsAir : !bk.HitsGround) return false;
                if (((GameEnemyKind)ek).DomeRadius > 0 && !((GameBuildingKind)bk).PiercesDome) return false;   // rules 90
                return true;
            }
            var wins = Towers.ToDictionary(x => x, x => 0);
            foreach (var row in table.Keys)
            {
                var ek = rowKind[row];
                string cls = ClassOf(ek);
                bool tank = ((GameEnemyKind)ek).Boss || cls == "armoured" || cls == "giant" || cls == "shielded" || cls == "siege";
                bool single = ((GameEnemyKind)ek).Boss || rowCount[row] == 1;
                bool dense = row == HeldRow;
                float a = D(row, "arrow_tower"), v = D(row, "volley_tower"), b = D(row, "ballista_mast");
                // (5) every tower deals damage on every row it should be able to hurt
                foreach (var tw in Towers)
                    if (CanHurt(tw, ek) && D(row, tw) <= 0) broke.Add($"(5) {tw} dealt no damage on {row} ({D(row, tw):0})");
                var hurtable = Towers.Where(tw => CanHurt(tw, ek) && D(row, tw) >= 0).ToList();
                if (hurtable.Count > 0) wins[hurtable.OrderByDescending(tw => D(row, tw)).First()]++;
                // (1) the ballista deals the most to every boss and tank
                if (tank && CanHurt("ballista_mast", ek) && hurtable.Any(tw => tw != "ballista_mast" && D(row, tw) > b)) broke.Add($"(1) on {row} ({cls}{(((GameEnemyKind)ek).Boss ? ", boss" : "")}) the ballista ({b:0}) is not the best");
                // (2) the arrow tower beats the volley on single targets and bosses, and is second to the ballista on bosses
                if (single && CanHurt("arrow_tower", ek) && CanHurt("volley_tower", ek) && a <= v) broke.Add($"(2) on {row} (single{(((GameEnemyKind)ek).Boss ? ", boss" : "")}) the arrow tower ({a:0}) does not beat the volley ({v:0})");
                if (((GameEnemyKind)ek).Boss && CanHurt("arrow_tower", ek) && CanHurt("ballista_mast", ek) && !(b > a && a > v)) broke.Add($"(2) on {row} (boss) not ballista > arrow > volley ({b:0}, {a:0}, {v:0})");
                // (3) "Volley is terrible unless there is a big group": the worst on every single target or boss row, the best on the held crowd.
                // A row of 10 walking free is a group too: there it may beat one or both (measured 19 Nov on runners, archers, exploders and
                // siege skeletons), so no claim is made on those rows; the baseline file keeps their numbers.
                if (CanHurt("volley_tower", ek) && hurtable.Count == 3)
                {
                    bool worst = v <= a && v <= b;
                    // 23 Nov (his "the tower bench must time things"): on the held crowd the role is the time to clear it and the wall's loss,
                    // not the total damage: Volley_clears_a_held_crowd_fastest_and_the_ballista_the_big_ones below.
                    if (single && !dense && !worst) broke.Add($"(3) on {row} (single{(((GameEnemyKind)ek).Boss ? ", boss" : "")}) the volley ({v:0}) is not the worst ({a:0} arrow, {b:0} ballista)");
                }
            }
            // (4) no tower is best on every row
            foreach (var (tw, n) in wins) if (n == table.Count) broke.Add($"(4) {tw} is the best on every row");
            Assert.True(broke.Count == 0, $"{broke.Count} roles broken:\n" + string.Join("\n", broke) + "\n\n" + text);

            // the numbers against the tracked baseline, which holds the frozen content's numbers (on the live content, the roles above are the check)
            if (Fixtures.ContentDir != Fixtures.FrozenContentDir) return;
            string baseline = Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "range-roles-baseline.txt");
            if (!File.Exists(baseline) || Environment.GetEnvironmentVariable("HT_NET_WRITE") == "1") { File.WriteAllText(baseline, text); output.WriteLine("baseline written"); return; }
            var was = File.ReadAllText(baseline).Replace("\r\n", "\n").Split('\n'); var now = text.Split('\n');
            var diff = new List<string>();
            for (int i = 0; i < Math.Max(was.Length, now.Length); i++)
            {
                string x = i < was.Length ? was[i] : "(no line)", y = i < now.Length ? now[i] : "(no line)";
                if (x != y) diff.Add($"line {i + 1}\n   was: {x}\n   now: {y}");
            }
            Assert.True(diff.Count == 0, "range-roles-baseline.txt: the Range's numbers changed (sim-tests/out/range-roles.txt holds today's; HT_NET_WRITE=1 writes the baseline again on purpose):\n" + string.Join("\n", diff));
        }

        /// <summary>How far along the lane its wall stands, less a few metres: where the held crowd waits. Its middle when it has no wall.</summary>
        static float HeldSpot(Hollowtide.Game.Sim sim, World.Lane ln)
        {
            var dir = (ln.To - ln.From).Normalized;
            float len = Vec2.Dist(ln.From, ln.To);
            for (float d = 2f; d < len; d += 0.5f)
            {
                var p = ln.From + dir * d;
                int a = sim.World.Grid.CellOf(p), b = sim.World.Grid.CellOf(p + dir * 0.5f);
                if (a >= 0 && b >= 0 && a != b && sim.World.Grid.EdgeWall(a, b) != 0) return Math.Max(4f, d - 3f);
            }
            return len * 0.5f;
        }

        /// <summary>
        /// 23 Nov (his decision, "The tower bench must time things": towers are compared by how fast they clear a held crowd and how much the wall
        /// takes meanwhile, not by total damage): two towers of a kind, endless ammo, beside a stone wall that holds a group come at the fire.
        /// Seconds until the whole group is dead (or the cap), and the wall's loss. Content's own numbers.
        /// </summary>
        (float seconds, float wallLost) Clear(string tower, string enemy, int count, float cap = 120f)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.CrowdSpacingScale = 1f; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 9000));
            var w = sim.World;
            w.InfiniteAmmo = true;
            var h = sim.State.Hearthfire.Pos;
            float r = 14f;
            var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) Assert.True(sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")).Ok);
            var k = w.Tables.Buildings[w.Tables.FindBuilding(tower)];
            var towerIds = new List<int>();
            foreach (float x in new[] { -4f, 4f })
            {
                var t = sim.Apply(new PlaceBuilding(tower, sim.SnapBuilding(h + new Vec2(x, r - 2f - k.Size), (int)System.Math.Round(k.Size)), 0));
                Assert.True(t.Ok, $"{tower}: {t}");
                towerIds.Add(t.Id);
            }
            G.Run(sim, 20 * 12);
            foreach (int id in towerIds) w.FillTower(id, 1f);   // its plain ammo (FillTower loads the last of its feed order), endless
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s)) w.Buildings.items[s].Protected = true;
            float wallHp = 0; for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) { w.Walls.items[s].Hp = w.Walls.items[s].MaxHp = 1e6f; wallHp += 1e6f; }
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(0, -8))).Ok);   // the hero inside, away from the fight
            int kind = w.Tables.FindEnemy(enemy);
            var ids = new List<int>();
            for (int i = 0; i < count; i++) ids.Add(w.SpawnEnemy(kind, h + new Vec2(-3 + (i % 5) * 1.5f, r + 10 + (i / 5) * 1.5f), -1));
            int ticks = 0;
            for (; ticks < (int)(cap * 20) && ids.Any(id => w.Enemies.TryResolve(id, out int es) && w.Enemies.hp[es] > 0); ticks++) sim.Tick();
            float now = 0; for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) now += w.Walls.items[s].Hp;
            output.WriteLine($"two {tower} on {count} {enemy} held at a stone wall: cleared in {ticks / 20f:0.0} s, the wall lost {wallHp - now:0}");
            return (ticks / 20f, wallHp - now);
        }

        [Fact, Trait("speed", "slow")]
        public void Timed_the_volley_beats_the_arrow_on_a_held_crowd_and_the_ballista_clears_the_big_ones()
        {
            var crowd = Towers.ToDictionary(t => t, t => Clear(t, "runner", 10));
            // the held runners: the volley clears them faster than the arrow tower and the wall loses less (23 Nov: in this scene the ballista
            // is as fast or faster, the bots' abbey bench has the volley first; which scene speaks for the role is his call, asked through design)
            Assert.True(crowd["volley_tower"].seconds < crowd["arrow_tower"].seconds, "the volley clears the held runners faster than the arrow tower");
            Assert.True(crowd["volley_tower"].wallLost < crowd["arrow_tower"].wallLost, "and the wall loses less");
            // the big ones: the ballista clears them fastest; the volley does not clear them in two minutes
            var big = Towers.ToDictionary(t => t, t => Clear(t, "husk", 3));
            Assert.True(Towers.All(t => t == "ballista_mast" || big["ballista_mast"].seconds < big[t].seconds), "the ballista clears the big ones fastest");
            Assert.True(big["volley_tower"].seconds >= 119f, "the volley does not clear the big ones");
        }
    }
}
