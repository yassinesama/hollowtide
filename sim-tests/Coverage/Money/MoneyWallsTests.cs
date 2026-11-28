#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;
using M = Hollowtide.Sim.Tests.Game.BuildingMatrixTests;
using G = Hollowtide.Sim.Tests.Game.G;

namespace Hollowtide.Sim.Tests.Coverage.Money
{
    /// <summary>
    /// 28 Nov, FTT-457: the money matrix for what is not in the buildings table: every wall kind, every gate kind and every trap kind of the
    /// content, from the player's commands. A wall: a line of three pieces takes its price per piece; a repair takes one repair item per
    /// repairPerItem of life lost, rounded up; the next kind of its chain takes that kind's upgradeCost; taking a piece down gives its price
    /// back; a ruin is put back for its ruinCost and cleared for nothing (rules 40). A gate: made from a wall line for the gate's whole price;
    /// each piece's own price is its share of it (rules 47); turned back into a wall for free; repair, upgrade, ruin and take down as a wall.
    /// A trap: a strip takes its price per tile, and taken down whole (no charge spent) gives it all back.
    /// </summary>
    public class MoneyWallsTests
    {
        readonly ITestOutputHelper output;
        public MoneyWallsTests(ITestOutputHelper output) { this.output = output; }

        public static IEnumerable<object[]> WallNames() => M.New().Content.Tables.Walls.Where(w => !w.Retired && !w.BeltsCross).Select(w => new object[] { w.Name });
        public static IEnumerable<object[]> GateNames() => M.New().Content.Tables.Walls.Where(w => !w.Retired && w.BeltsCross).Select(w => new object[] { w.Name });
        public static IEnumerable<object[]> TrapNames() => M.New().Content.Tables.Traps.Select(k => new object[] { k.Name });

        [Fact]
        public void The_matrix_covers_every_wall_gate_and_trap_kind_in_the_content()
        {
            int walls = WallNames().Count(), gates = GateNames().Count(), traps = TrapNames().Count();
            output.WriteLine($"money matrix: {walls} wall kinds, {gates} gate kinds, {traps} trap kinds");
            Assert.True(walls > 0 && gates > 0 && traps > 0, $"walls {walls}, gates {gates}, traps {traps} read from the content");
        }

        [Theory, MemberData(nameof(WallNames))]
        public void Every_money_moment_of_a_wall_moves_exactly_its_price(string name) => Money.Report(output, name, WallRow(name));

        [Theory, MemberData(nameof(GateNames))]
        public void Every_money_moment_of_a_gate_moves_exactly_its_price(string name) => Money.Report(output, name, GateRow(name));

        [Theory, MemberData(nameof(TrapNames))]
        public void Every_money_moment_of_a_trap_moves_exactly_its_price(string name) => Money.Report(output, name, TrapRow(name));

        static List<string> WallRow(string name)
        {
            var miss = new List<string>();
            var sim = M.New();
            var t = sim.Content.Tables;
            int kind = t.FindWall(name);
            Money.Plentiful(sim);
            var line = Lay(sim, kind, 3, miss, "lay a line of 3 pieces", check: true);
            if (line.Count < 3) return miss;
            Pieces(sim, miss, kind, line[0], line[1], line[2]);
            return miss;
        }

        static List<string> GateRow(string name)
        {
            var miss = new List<string>();
            var sim = M.New();
            var t = sim.Content.Tables;
            int gate = t.FindWall(name);
            var gk = t.Walls[gate];
            int width = Math.Max(1, (int)Math.Round(gk.FixedLength));
            int wall = WallMaking(t, gate);
            if (wall < 0) { miss.Add("no wall kind makes this gate"); return miss; }
            Money.Plentiful(sim);
            var line = Lay(sim, wall, width + 2, miss, $"lay a {t.Walls[wall].Name} line", check: false);
            if (line.Count < width + 2) return miss;
            var gatePrice = gk.FixedCost.IsFree ? gk.CostPerTile : gk.FixedCost;
            if (!Money.Expect(sim, miss, "make the gate", () => sim.Apply(new MakeGate(line[1])), gatePrice, -1f)) return miss;
            var made = Of(sim, gate);
            if (made.Count != width) { miss.Add($"make the gate: {made.Count} gate pieces, its width is {width}"); return miss; }
            Money.Expect(sim, miss, "turn the gate back into a wall", () => sim.Apply(new GateToWall(made[0])), gatePrice, 0f);
            var again = Of(sim, wall);   // the pieces turned back are new pieces with new ids
            if (again.Count < 2) { miss.Add("turn the gate back into a wall: the wall line is not whole"); return miss; }
            if (!Money.Expect(sim, miss, "make the gate again", () => sim.Apply(new MakeGate(again[1])), gatePrice, -1f)) return miss;
            made = Of(sim, gate);
            if (made.Count == 0) { miss.Add("make the gate again: no gate piece"); return miss; }
            Pieces(sim, miss, gate, made[0], made[made.Count - 1], made[0]);
            return miss;
        }

        static List<string> TrapRow(string name)
        {
            var miss = new List<string>();
            var sim = M.New();
            var k = sim.Content.Tables.Traps.First(x => x.Name == name);
            int id = Strip(sim, k, 2, miss, "place a strip of 2 tiles");
            if (id != 0) Money.TakeDown(sim, id, miss, "take down a whole strip", k.Cost, 2f);
            Strip(sim, k, 1, miss, "place a single trap");
            // FTT-460: a game begun before rules 37 lays a strip whole on its own path; it pays through the same one place
            var old = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, TestGame.Options(so => { so.StartLevel = 99; so.Rules = World.RulesTrapSkip - 1; }));
            Assert.True(old.Apply(new DebugBuildRadius(0)).Ok);
            Strip(old, k, 2, miss, "place a strip of 2 tiles under the rules before 37");
            return miss;
        }

        /// <summary>A strip of n tiles east from a free spot near the fire, by the player's command; it must take its price per tile once. Its id, or 0.</summary>
        static int Strip(Hollowtide.Game.Sim sim, TrapKind k, int n, List<string> miss, string moment)
        {
            Money.Plentiful(sim);
            var h = sim.State.Hearthfire.Pos;
            var grid = sim.World.Grid;
            foreach (var off in Offsets())
            {
                var from = grid.CellCentre(grid.CellOf(h + off));
                var to = grid.CellCentre(grid.CellOf(from + new Vec2(n - 1, 0f)));
                var place = new PlaceTrap(k.Name, from, to);
                if (!sim.Check(place).Ok) continue;
                int id = 0;
                Money.Expect(sim, miss, moment, () => { var r = sim.Apply(place); id = r.Ok ? r.Id : 0; return r; }, k.Cost, -n);
                return id;
            }
            miss.Add($"{moment}: no free place near the fire");
            return 0;
        }

        /// <summary>The moments every wall or gate piece has: repair one, ruin and put back one, the next kind of its chain on one, take one down.</summary>
        static void Pieces(Hollowtide.Game.Sim sim, List<string> miss, int kind, int repairId, int upgradeId, int ruinId)
        {
            var t = sim.Content.Tables;
            var k = t.Walls[kind];
            // repair at half life: one repair item per repairPerItem of life lost, rounded up
            if (k.RepairItem >= 0)
            {
                sim.World.Walls.TryResolve(repairId, out int rs);
                sim.Apply(new DebugHit(repairId, sim.World.Walls.items[rs].MaxHp * 0.5f));
                G.Run(sim, 2);
                sim.World.Walls.TryResolve(repairId, out rs);
                float lost = sim.World.Walls.items[rs].MaxHp - sim.World.Walls.items[rs].Hp;
                int need = (int)Math.Ceiling(lost / Math.Max(1f, k.RepairPerItem));
                Money.Expect(sim, miss, $"repair {lost:0} life lost", () => sim.Apply(new RepairWall(repairId)), new Cost(new[] { k.RepairItem }, new[] { need }), -1f);
            }
            // the next kind of its chain: that kind's upgradeCost, else its own piece price
            if (k.UpgradeTo >= 0)
            {
                var next = t.Walls[k.UpgradeTo];
                Money.Expect(sim, miss, $"upgrade to {next.Name}", () => sim.Apply(new UpgradeBuilding(upgradeId)), next.UpgradeCost ?? PiecePrice(next, out _), next.UpgradeCost != null ? -1f : -Share(next));
            }
            // a ruin: put back for its ruinCost (else its piece price), cleared for nothing
            var ruin = k.RuinCost != null && !k.RuinCost.IsFree ? k.RuinCost : PiecePrice(k, out _);
            float ruinShare = k.RuinCost != null && !k.RuinCost.IsFree ? -1f : -Share(k);
            if (!Wreck(sim, ruinId)) miss.Add("not a ruin after losing its life");
            else
            {
                int back = 0;
                if (Money.Expect(sim, miss, "put a ruin back", () => { var r = sim.Apply(new RestoreWall(ruinId)); back = r.Ok ? r.Id : 0; return r; }, ruin, ruinShare) && back != 0)
                {
                    G.Run(sim, 20 * 5);
                    if (!Wreck(sim, back)) miss.Add("not a ruin after losing its life again");
                    else Money.TakeDown(sim, back, miss, "clear a ruin", PiecePrice(k, out _), 0f);
                }
            }
            // take a whole piece down: its piece price back (a gate piece: its share of the gate)
            var left = Of(sim, kind);
            if (left.Count == 0) miss.Add("take down a piece: none of its kind left");
            else Money.TakeDown(sim, left[0], miss, "take down a piece", PiecePrice(k, out _), Share(k));
        }

        /// <summary>A piece's price as the rules read the row: costPerTile, or a gate's whole cost (each piece pays Share of it).</summary>
        static Cost PiecePrice(WallKind k, out float share) { share = Share(k); return k.FixedCost.IsFree ? k.CostPerTile : k.FixedCost; }
        static float Share(WallKind k) => k.FixedCost.IsFree ? 1f : 1f / Math.Max(1, (int)Math.Round(k.FixedLength));

        /// <summary>The wall kind whose line MakeGate turns into this gate: the one naming it as its gate, or for the plain gate (named by none) a wall naming none.</summary>
        static int WallMaking(Tables t, int gate)
        {
            for (int i = 0; i < t.Walls.Count; i++) if (!t.Walls[i].Retired && !t.Walls[i].BeltsCross && t.Walls[i].GateKind == gate) return i;
            bool named = Enumerable.Range(0, t.Walls.Count).Any(i => t.Walls[i].GateKind == gate);
            for (int i = 0; !named && i < t.Walls.Count; i++) if (!t.Walls[i].Retired && !t.Walls[i].BeltsCross && t.Walls[i].GateKind < 0) return i;
            return -1;
        }

        /// <summary>A straight line of n pieces east from a free spot near the fire; its piece ids west to east. check: the price is a moment.</summary>
        static List<int> Lay(Hollowtide.Game.Sim sim, int kind, int n, List<string> miss, string moment, bool check)
        {
            var k = sim.Content.Tables.Walls[kind];
            var h = sim.State.Hearthfire.Pos;
            foreach (var off in Offsets())
            {
                var from = sim.World.Grid.SnapCorner(h + off);
                var place = new PlaceWall(from, from + new Vec2(n, 0f), k.Name);
                var c = sim.Check(place);
                if (!c.Ok || c.Plan == null || c.Plan.Count(p => WallPieces.Lays(p.Status)) != n) continue;
                var before = Ids(sim);
                var price = new Cost(k.CostPerTile.Items, k.CostPerTile.Counts.Select(x => (float)(n * Cost.Charge(x, 1f))).ToArray());   // each piece rounds its own price
                if (check) Money.Expect(sim, miss, moment, () => sim.Apply(place), price, -1f);
                else { var r = sim.Apply(place); if (!r.Ok) { miss.Add($"{moment}: refused ({r.Reason})"); return new List<int>(); } Money.Plentiful(sim); }
                G.Run(sim, 20 * 5);
                return Of(sim, kind).Where(id => !before.Contains(id)).ToList();
            }
            miss.Add($"{moment}: no free straight line of {n} near the fire");
            return new List<int>();
        }

        static IEnumerable<Vec2> Offsets()
        {
            for (float r = 8f; r <= 20f; r += 3f)
                for (int a = 0; a < 8; a++) yield return new Vec2((float)Math.Cos(a * Math.PI / 4) * r, (float)Math.Sin(a * Math.PI / 4) * r);
        }

        /// <summary>The standing pieces of one wall kind, west to east (then south to north).</summary>
        static List<int> Of(Hollowtide.Game.Sim sim, int kind)
        {
            var w = sim.World.Walls;
            var ids = new List<(float x, float y, int id)>();
            for (int s = 0; s < w.High; s++) if (w.IsAlive(s) && w.items[s].Kind == kind) ids.Add((w.items[s].From.x + w.items[s].To.x, w.items[s].From.y + w.items[s].To.y, w.items[s].Id));
            return ids.OrderBy(x => x.x).ThenBy(x => x.y).Select(x => x.id).ToList();
        }

        static HashSet<int> Ids(Hollowtide.Game.Sim sim)
        {
            var set = new HashSet<int>();
            for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) set.Add(sim.World.Walls.items[s].Id);
            for (int s = 0; s < sim.World.Traps.High; s++) if (sim.World.Traps.IsAlive(s)) set.Add(sim.World.Traps.items[s].Id);
            return set;
        }

        static bool Wreck(Hollowtide.Game.Sim sim, int id)
        {
            if (!sim.World.Walls.TryResolve(id, out int s)) return false;
            sim.Apply(new DebugHit(id, sim.World.Walls.items[s].MaxHp * 2f));
            G.Run(sim, 5);
            return sim.World.RuinOf(id) != null;
        }
    }
}
