using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov, Yassine: "I trust you to take note of all the build I try to do ... see them fail to create in one go what i want and in future
    // version, see them work fine". Each case is one gesture of his, from his own game, with the result he wanted. A case runs twice where it can:
    // under the rules his game had at the 11:55 build (sim c7d278a, rules level 6), where it shows what he got, and under today's rules.
    // His game: docs/playtest/replays/2026-11-14-camp-combiner-hearthfire-valley.jsonl (valley seed 4, day 1, no enemies yet).
    // Still to come: the gesture itself (press, mouse path, release) through ui's PathPlan once it is plain code under sim/View; until then a case
    // starts from the command ui sent, or from the route ui now asks the sim for.
    [Trait("speed", "slow")]
    public class HisBuildsTests
    {
        // 16 Nov: these cases were written when lines joined each other by themselves; since rules 18 they never do (HisAbbeyTests case 30), so
        // their "today" rows play level 17, the last with side joins.
        /// <summary>His games were played with planks and sawmills: they replay on the content of that day (15 Nov, wood merged after).</summary>
        public HisBuildsTests() => Fixtures.UsePlanks();

        const int Camp = 1310727, Mill = 1310734, Combiner = 1310735, Hearthfire = 1310720;
        const int North = 0, South = 2, West = 3;

        static readonly System.Collections.Generic.List<string> Refused = new System.Collections.Generic.List<string>();

        const string Valley4 = "2026-11-14-camp-combiner-hearthfire-valley.jsonl", Valley2 = "2026-11-14-mine-corner-valley.jsonl", ArrowsLog = "2026-11-14-arrows-stuck-valley.jsonl";
        static CommandLog.Log Log(string file = Valley4) => CommandLog.Read(File.ReadAllLines(Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", file)));

        /// <summary>His game up to (not including) this tick, then the rules level given (his build had 6).</summary>
        static Hollowtide.Game.Sim Play(int beforeTick, int rules) => Play(beforeTick, rules, beforeTick);

        /// <summary>The same, with the rules level given from tick rulesFrom on (his layout built under today's rules from there).</summary>
        static Hollowtide.Game.Sim Play(int beforeTick, int rules, int rulesFrom, string file = Valley4, int noCircleFrom = -1)
        {
            var log = Log(file);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", Path.GetFileName(log.Map)));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), log.Seed, TestGame.Options(so => { so.MaxRing = log.Ring; so.CrowdSpacingScale = 1f; so.FireCannotGoOut = true; }));   // past tick 12048 a replay drifts from his game (enemies): the fire stays lit so the layout keeps building
            log.RulesOn(sim);
            // His layout, not his fights: no waves (a replay's enemies part from his game's at night 1 and break other belts than his did).
            Assert.True(sim.Apply(new DebugWaveMultiplier(0)).Ok);
            // A layout past where his hero's walks part from the rebuild: the hero kept alive, the build circle off from this tick (his own game
            // refused nothing there for distance).
            if (noCircleFrom >= 0) Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            foreach (var (tick, cmd) in log.Commands)
            {
                if (tick >= beforeTick) break;
                if (tick >= rulesFrom) sim.World.Rules = rules;
                if (noCircleFrom >= 0 && tick >= noCircleFrom) { sim.Apply(new DebugBuildRadius(0)); noCircleFrom = int.MaxValue; }
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                var applied = sim.Apply(cmd);
                if (!applied.Ok) Refused.Add($"{tick} {cmd.GetType().Name} {applied.Reason}");
            }
            while (sim.TickCount < beforeTick - 1 && sim.Outcome == Outcome.Running) sim.Tick();
            Assert.Equal(Outcome.Running, sim.Outcome);
            sim.World.Rules = rules;
            return sim;
        }

        static Vec2 T(int x, int y) => G.T(x, y);
        static System.Collections.Generic.List<Vec2> L(params Vec2[] p) => new System.Collections.Generic.List<Vec2>(p);

        static Command Sent(int tick, string file = Valley4) => Log(file).Commands.First(c => c.tick == tick).cmd;
        static BeltTile Tile(Hollowtide.Game.Sim sim, float x, float y) => sim.State.BeltTiles.Last(t => Vec2.DistSq(t.Pos, new Vec2(x, y)) < 0.01f && !t.Bridge);
        static bool HasTile(Hollowtide.Game.Sim sim, float x, float y) => sim.State.BeltTiles.Any(t => Vec2.DistSq(t.Pos, new Vec2(x, y)) < 0.01f);

        static int Arrows(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return sim.State.Arrows(sim.World.Buildings.Items[s]); }

        [Fact]
        public void A_router_goes_on_a_crossing()
        {
            var sim = G.Rich(map: G.Treeless());
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 5), T(9, 5))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 8), T(5, 2))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // straight across: a bridge
            G.Run(sim, 2);
            Assert.True(sim.World.Pinned(sim.World.Grid.CellOf(T(5, 5))));
            var r = sim.Apply(new PlaceBuilding(CommandLog.Junction, T(5, 5), 0) { ByPlayer = true });
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 20 * 3);
            Assert.False(sim.World.Pinned(sim.World.Grid.CellOf(T(5, 5))));
            Assert.Equal(4, sim.BuildingLinks(r.Id).Count());                                    // in from west and north, out east and south
        }

        static System.Collections.Generic.IEnumerable<string> Unjoined(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            var g = w.Grid;
            var cells = new System.Collections.Generic.List<int>();
            bool Touch(int idA, int cellB)
            {
                cells.Clear();
                if (!w.TilesOfThing(idA, cells)) return false;
                foreach (int c in cells) for (int s = 0; s < 4; s++) if (w.Neighbour(c, s) == cellB) return true;
                return false;
            }
            for (int b = 0; b < w.Buildings.High; b++)
            {
                if (!w.Buildings.IsAlive(b)) continue;
                var x = w.Buildings.Items[b];
                for (int i = 0; i < x.OutWayCount; i++)
                {
                    var way = x.OutWays[i];
                    int cell = way.Kind == OutWayKind.BeltStart ? w.BeltPieces.Items[way.Slot].Cell : way.Kind == OutWayKind.Fork ? w.Splitters.Items[way.Slot].Cell : -1;
                    bool ok;
                    if (cell >= 0) ok = Touch(x.Id, cell);
                    else { cells.Clear(); w.TilesOfThing(w.Buildings.Items[way.Slot].Id, cells); var theirs = new System.Collections.Generic.List<int>(cells); ok = theirs.Exists(c => Touch(x.Id, c)); }
                    if (!ok) yield return $"{sim.Content.Tables.Buildings[x.Kind].Name} {x.Id} at {x.Pos} gives to {way.Kind} slot {way.Slot} that does not touch it";
                }
            }
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                if (q.NextType == BeltNext.Piece && w.BeltPieces.IsAlive(q.NextSlot))
                {
                    int nc = w.BeltPieces.Items[q.NextSlot].Cell;
                    if (nc != q.Cell && System.Math.Abs(nc % g.Width - q.Cell % g.Width) + System.Math.Abs(nc / g.Width - q.Cell / g.Width) != 1) yield return $"belt {q.Id} at {q.Pos} gives to belt {w.BeltPieces.Items[q.NextSlot].Id} at {w.BeltPieces.Items[q.NextSlot].Pos}";
                }
                else if (q.NextType == BeltNext.Building && w.Buildings.IsAlive(q.NextSlot) && !Touch(w.Buildings.Items[q.NextSlot].Id, q.Cell))
                    yield return $"belt {q.Id} at {q.Pos} gives to {sim.Content.Tables.Buildings[w.Buildings.Items[q.NextSlot].Kind].Name} at {w.Buildings.Items[q.NextSlot].Pos}";
            }
        }
    }
}
