#nullable enable
using System;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 24 Nov (his words: "the exploder go explode on walls already opened ... Once the wall is broke enough for giant to pass, monster shouldn't
    /// focus at all on walls that don't block them and go to the next"; the same for runners on 19 Nov): one rule for every monster that hits
    /// walls. A wall piece is a target only when it stands on that monster's own road (its body's road: a hole it fits through is walked, never
    /// the piece beside it); a hole too narrow for it is widened there. Scenes: a stone ring round the fire with a hole on the north side.
    /// </summary>
    public class WallHoleTests
    {
        readonly ITestOutputHelper output;
        public WallHoleTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;
        const float R = 18f;

        public sealed class Run
        {
            public int Inside, Count, WallHits, FusesAtWall, StillSeconds; public string? Stuck;
            public float WallDamage, FirstHitFromHole = -1f;
            public override string ToString() => $"{Inside}/{Count} inside, wall hits {WallHits} ({WallDamage:0} life), fuses lit at the wall {FusesAtWall}{(Stuck != null ? ", STUCK " + Stuck : "")}, first hit {FirstHitFromHole:0.0} m from the hole, seconds stood still by the wall {StillSeconds}";
        }

        /// <summary>
        /// Six of a kind from the north at a stone ring of radius R round the fire, its north side open over holeTiles tiles in the middle (0: shut).
        /// unbreakable: the walls hold whatever hits them (the test is what is hit). A second ring 6 m inside when twoWalls.
        /// </summary>
        public static Run Play(string kind, int holeTiles, bool unbreakable = true, int rules = World.RulesNow, int seconds = 60, bool twoWalls = false, ITestOutputHelper? output = null)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 90000)).Ok);
            var w = sim.World;
            var h = sim.State.Hearthfire.Pos;
            float cell = w.Grid.CellSize, half = holeTiles * cell * 0.5f;
            void Ring(float r, float hole)
            {
                var ps = hole > 0
                    ? new[] { (h + new Vec2(hole, r), h + new Vec2(r, r)), (h + new Vec2(r, r), h + new Vec2(r, -r)), (h + new Vec2(r, -r), h + new Vec2(-r, -r)), (h + new Vec2(-r, -r), h + new Vec2(-r, r)), (h + new Vec2(-r, r), h + new Vec2(-hole, r)) }
                    : new[] { (h + new Vec2(-r, r), h + new Vec2(r, r)), (h + new Vec2(r, r), h + new Vec2(r, -r)), (h + new Vec2(r, -r), h + new Vec2(-r, -r)), (h + new Vec2(-r, -r), h + new Vec2(-r, r)) };
                foreach (var (a, b) in ps) { var lay = sim.Apply(new PlaceWall(a, b, "stone")); Assert.True(lay.Ok, lay.ToString()); }
            }
            Ring(R, half);
            if (twoWalls) Ring(R - 6f, 0f);
            G.Run(sim, Ticks * 4);
            if (unbreakable) for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = w.Walls.items[s].MaxHp = 1e7f;
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(0, -R + 3))).Ok);   // out of the way, inside at the back
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int k = sim.Content.Tables.FindEnemy(kind);
            var ids = Enumerable.Range(0, 6).Select(i => w.SpawnEnemy(k, h + new Vec2((i - 2.5f) * 2.5f, R + 22), -1)).ToArray();
            foreach (int id in ids) { w.Enemies.TryResolve(id, out int s); w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e7f; }
            var run = new Run { Count = ids.Length };
            var holeAt = h + new Vec2(0, R);
            var last = new Vec2[ids.Length]; var stillFor = new int[ids.Length];
            for (int t = 0; t < Ticks * seconds; t++)
            {
                SimEvent[] evs;
                try { evs = sim.Tick().ToArray(); }
                catch (InvalidOperationException x) when (x.Message.StartsWith("stuck watch")) { run.Stuck = x.Message.Substring(13, 60); break; }
                foreach (var ev in evs)
                {
                    if (ev.Type == CoreEvents.Hit && ids.Contains(ev.Other) && w.Walls.TryResolve(ev.Id, out int ws))
                    {
                        run.WallHits++; run.WallDamage += ev.Amount;
                        if (run.FirstHitFromHole < 0) { run.FirstHitFromHole = Vec2.Dist(World.ClosestOnSegment(holeAt, w.Walls.items[ws].From, w.Walls.items[ws].To), holeAt); }
                    }
                    if (ev.Type == CoreEvents.FuseLit && Math.Abs(ev.Pos.y - (h.y + R)) < 3f) run.FusesAtWall++;
                }
                if (t % Ticks != 0) continue;
                for (int i = 0; i < ids.Length; i++)
                {
                    if (!w.Enemies.TryResolve(ids[i], out int s)) continue;
                    var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                    if (Vec2.Dist(p, last[i]) < 0.1f && Math.Abs(p.y - (h.y + R)) < 4f && w.Enemies.state[s] != (byte)EnemyState.Attacking) run.StillSeconds++;
                    last[i] = p;
                }
            }
            foreach (int id in ids)
                if (!w.Enemies.TryResolve(id, out int s) || (Math.Abs(w.Enemies.x[s] - h.x) < R - 1 && Math.Abs(w.Enemies.y[s] - h.y) < R - 1)) run.Inside++;   // in, or gone (blew up, reached the fire)
            output?.WriteLine($"rules {rules}, {kind}, hole {holeTiles} tiles ({holeTiles * cell:0.#} m){(twoWalls ? ", two walls" : "")}: {run}");
            return run;
        }

        public static readonly string[] Kinds = { "runner", "husk", "golem", "shield_husk", "ram_carrier", "exploder", "rift_ox", "bone_hound", "bone_clogger" };

        /// <summary>A hole its body fits (4 tiles; 2 for all but the ox and the hound): it walks through, hits no piece, lights no fuse at the wall, never stands by it.</summary>
        [Theory]
        [InlineData("runner", 2)] [InlineData("husk", 2)] [InlineData("golem", 2)] [InlineData("shield_husk", 2)] [InlineData("ram_carrier", 2)] [InlineData("exploder", 2)] [InlineData("bone_clogger", 2)]
        [InlineData("runner", 4)] [InlineData("husk", 4)] [InlineData("golem", 4)] [InlineData("shield_husk", 4)] [InlineData("ram_carrier", 4)] [InlineData("exploder", 4)] [InlineData("bone_clogger", 4)] [InlineData("rift_ox", 4)] [InlineData("bone_hound", 4)]
        public void Through_a_hole_it_fits_nobody_hits_the_wall_beside_it(string kind, int hole)
        {
            var r = Play(kind, hole, output: output);
            Assert.Null(r.Stuck);
            Assert.Equal(0, r.WallHits);
            Assert.Equal(0, r.FusesAtWall);
            Assert.Equal(r.Count, r.Inside);
        }

        [Fact]
        public void The_wall_damage_of_a_wave_with_a_hole_falls()
        {
            float before = 0, now = 0;
            foreach (var kind in Kinds)
            {
                before += Play(kind, 4, rules: World.RulesOwnWay - 1, output: output).WallDamage;
                now += Play(kind, 4, output: output).WallDamage;
            }
            output.WriteLine($"wall damage through a 4 tile hole, every kind: {before:0} before rules 117, {now:0} now");
            Assert.True(now < before * 0.1f);
        }

        [Fact]
        public void With_no_hole_they_still_break_in()
        {
            foreach (var kind in new[] { "runner", "husk", "golem" })
                Assert.True(Play(kind, 0, output: output).WallHits > 0, kind + " breaks a shut ring");
            Assert.True(Play("exploder", 0, output: output).FusesAtWall > 0, "an exploder blows a shut ring");
        }

        [Fact]
        public void Exploders_pass_an_opened_outer_wall_and_blow_the_inner_one()
        {
            var r = Play("exploder", 4, twoWalls: true, output: output);
            Assert.Equal(0, r.FusesAtWall);   // none lit at the opened outer line
            Assert.Equal(r.Count, r.Inside);  // all went on (and blew at the inner line or beyond)
        }

        /// <summary>Probe, not a check: every kind against every hole, before and after rules 117 (a hole narrower than the ox or the hound is widened, but not yet where the hole is).</summary>
        [Theory(Skip = "probe: run by hand")]
        [InlineData("all")]
        public void Probe(string _)
        {
            foreach (var kind in Kinds) foreach (int rules in new[] { World.RulesOwnWay - 1, World.RulesOwnWay }) foreach (int hole in new[] { 0, 2, 4, 6 }) Play(kind, hole, rules: rules, output: output);
        }
    }
}
