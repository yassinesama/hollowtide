using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov, rules 37 (his abbey run 2026-11-18-202145): a stake trap row drawn over his own trap was refused whole as "something is in the
    /// way". Now the free tiles are laid and the others skipped, each named; and the stakes face the way he picks.
    /// </summary>
    public class TrapRowTests
    {
        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        static (Hollowtide.Game.Sim sim, MapData map, ContentSet content) AtHisSecondRow(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-202145-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var set = ContentSet.FromDirectory(content);
            var sim = Hollowtide.Game.Sim.ResumeState(map, set, File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-202145-abbey.4659.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-202145-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            while (sim.TickCount < 7562)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                sim.Tick();
            }
            Assert.Equal(2, Enumerable.Range(0, sim.World.Traps.High).Count(sim.World.Traps.IsAlive));   // his rows at y -31.5 and -30.5, x 16.5 to 23.5
            sim.Apply(new DebugGive("plank", 200));
            sim.Apply(new DebugGive("wood", 400));
            return (sim, map, set);
        }

        [Fact]
        public void A_six_tile_drag_on_free_ground_covers_six_tiles()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("plank", 500)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 500)).Ok);
            var g = sim.World.Grid;
            var h = g.CellCentre(g.CellOf(sim.Map.Hearthfire));
            var a = h + new Vec2(-3, -10);
            var r = sim.Apply(new PlaceTrap("stake_trap", a, a + new Vec2(5, 0)) { Facing = 2 });   // his 21:56 drag: from his newest abbey run, a facing given
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 5);
            for (int i = 0; i < 6; i++) Assert.True(sim.World.TrapOn(g.CellOf(a + new Vec2(i, 0))) >= 0, $"tile {i} has no trap");
            var w = sim.World;
            Assert.Equal(6, Enumerable.Range(0, w.Traps.High).Where(w.Traps.IsAlive).Sum(s => w.Traps.items[s].Tiles));
            // 18 Nov, rules 42 (design: he pays per tile): 8 uses a tile, 48 for the row; before, 8 for the whole row.
            int perTile = sim.Content.Tables.Traps[sim.Content.Tables.FindTrap("stake_trap")].Charges;
            Assert.True(w.Traps.TryResolve(r.Id, out int ts));
            Assert.Equal(perTile * 6, w.Traps.items[ts].Charges);
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            Assert.Equal(perTile * 6, snap.TrapChargesMax[System.Array.IndexOf(snap.TrapId, r.Id)]);
            w.Rules = World.RulesTrapPerTile - 1;
            Assert.Equal(perTile, w.TrapCharges(sim.Content.Tables.Traps[w.Traps.items[ts].Kind], 6));
        }

        [Fact]
        public void A_row_over_his_own_trap_lays_the_free_tiles_and_names_the_rest()
        {
            var old = AtHisSecondRow(World.RulesTrapSkip - 1).sim;
            var drag = new PlaceTrap("stake_trap", new Vec2(26.5f, -30.5f), new Vec2(16.5f, -30.5f));
            Assert.Equal(Reasons.Blocked, old.Check(drag).Reason);                                   // before: the whole row refused

            var (sim, map, set) = AtHisSecondRow(World.RulesNow);
            var r = sim.Apply(drag);
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(11, r.LineTiles.Count);
            Assert.Equal(3, r.LineTiles.Count(t => t.Status == "new"));                             // 26.5, 25.5, 24.5
            Assert.Equal(8, r.LineTiles.Count(t => t.Status == Reasons.TrapHere));
            var w = sim.World;
            Assert.True(w.Traps.TryResolve(r.Id, out int s));
            Assert.Equal(3, w.Traps.items[s].Tiles);
            Assert.Equal(2, w.TrapFacing(r.Id));                                                    // south of the base: points south

            // Wholly on his trap: refused, named.
            var on = sim.Check(new PlaceTrap("stake_trap", new Vec2(22.5f, -31.5f), new Vec2(19.5f, -31.5f)));
            Assert.Equal(Reasons.TrapHere, on.Reason);

            // Across both his rows: two free tiles beyond them, one trap of 2, facing as asked.
            var across = sim.Apply(new PlaceTrap("stake_trap", new Vec2(18.5f, -31.5f), new Vec2(18.5f, -28.5f)) { Facing = 1 });
            Assert.True(across.Ok, across.ToString());
            Assert.True(w.Traps.TryResolve(across.Id, out int a));
            Assert.Equal(2, w.Traps.items[a].Tiles);
            Assert.Equal(1, w.TrapFacing(across.Id));

            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            int i = System.Array.IndexOf(snap.TrapId, across.Id);
            Assert.Equal(1, snap.TrapFacing[i]);

            var back = Hollowtide.Game.Sim.ResumeState(map, set, sim.SaveState(), new SimOptions { CrowdSpacingScale = 1f });
            Assert.Equal(1, back.World.TrapFacing(across.Id));
            Assert.Equal(2, back.World.TrapFacing(r.Id));
        }
    }
}
