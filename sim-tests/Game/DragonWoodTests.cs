using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 64 (Yassine: "The dragon is terrible, it should really easily burn all wooden walls in 10 sec and also the trap,
    /// anything made of wood!"): every construction has a material; anything of wood the flame catches burns down in burnSecondsWood (10 s),
    /// traps included; stone and iron do not burn.
    /// </summary>
    public class DragonWoodTests
    {
        readonly ITestOutputHelper output;
        public DragonWoodTests(ITestOutputHelper o) { output = o; }

        (int wallsLeft, int trapsLeft, float firstWallGone) Night(int rules, string wall, float seconds = 45f)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var c = G.Content();
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 12;
            // A closed square: the drake has to come through this north face; the traps lie just inside it, on its way.
            var ps = new[] { new Vec2(h.x - 5, y), new Vec2(h.x + 5, y), new Vec2(h.x + 5, h.y - 30), new Vec2(h.x - 5, h.y - 30), new Vec2(h.x - 5, y) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], wall)); Assert.True(lay.Ok, lay.ToString()); }
            for (int i = 0; i < 4; i++) { var tr = sim.Apply(new PlaceTrap("stake_trap", new Vec2(h.x - 4 + 2 * i, y - 3), new Vec2(h.x - 3 + 2 * i, y - 3))); Assert.True(tr.Ok, "a trap: " + tr); }
            G.Run(sim, 20 * 40);
            var w = sim.World;
            bool North(in Wall p) => System.Math.Abs(p.From.y - y) < 0.01f && System.Math.Abs(p.To.y - y) < 0.01f;
            int northIds = Enumerable.Range(0, w.Walls.High).Count(q => w.Walls.IsAlive(q) && North(w.Walls.items[q]));
            Assert.Equal(10, northIds);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int drake = w.SpawnEnemy(sim.Content.Tables.FindEnemy("ember_drake"), new Vec2(h.x, y + 5), -1);
            Assert.True(w.Enemies.TryResolve(drake, out int ds));
            w.Enemies.hp[ds] = w.Enemies.maxHp[ds] = 1e6f;   // it lives through its pass
            float first = -1;
            for (int t = 0; t < (int)(seconds * 20); t++)
            {
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.WallDestroyed && first < 0) first = t / 20f;
            }
            int walls = Enumerable.Range(0, w.Walls.High).Count(q => w.Walls.IsAlive(q) && North(w.Walls.items[q]));
            int traps = Enumerable.Range(0, w.Traps.High).Count(q => w.Traps.IsAlive(q));
            output.WriteLine($"rules {rules}, a drake at a 10 piece {wall} face with 4 stake traps, {seconds} s: wall pieces left {walls}, traps left {traps}, first piece down at {first:0.0} s");
            return (walls, traps, first);
        }

        [Fact]
        public void The_drake_burns_wood_down_and_leaves_stone()
        {
            var before = Night(World.RulesMaterials - 1, "palisade");
            Assert.True(before.trapsLeft == 4, "before, traps did not burn");
            var now = Night(World.RulesNow, "palisade");
            Assert.Equal(0, now.trapsLeft);
            Assert.True(now.wallsLeft <= 2, $"{now.wallsLeft} wooden pieces still standing");
            var stone = Night(World.RulesNow, "stone");
            Assert.True(stone.wallsLeft >= 9, $"{stone.wallsLeft} stone pieces left");
        }
    
        /// <summary>
        /// World's scene (19 Nov night, design: "1 piece lit by the first breath"): a straight 10 piece palisade in open ground, the drake with
        /// content's own row walking up to its middle from 15 m out. Pieces alight after its first breath, and standing after 15 s.
        /// </summary>
        (int litFirst, int standing) Face(int rules)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 12;
            Assert.True(G.WallAcross(sim, new Vec2(h.x - 5, y), new Vec2(h.x + 5, y), "palisade").Ok);   // rules 117: a short line in open ground is walked round
            G.Run(sim, 20 * 40);
            var w = sim.World;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int drake = w.SpawnEnemy(sim.Content.Tables.FindEnemy("ember_drake"), new Vec2(h.x, y + 15), -1);
            Assert.True(w.Enemies.TryResolve(drake, out int ds));
            w.Enemies.hp[ds] = w.Enemies.maxHp[ds] = 1e6f;
            int breaths = 0, litFirst = 0, standing = 0;
            for (int t = 0; t < 20 * 40; t++)
            {
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type == CoreEvents.FireBreath && ev.Id == drake) breaths++;
                    if (ev.Type == CoreEvents.CaughtFire && ev.Kind == 0 && breaths == 1) litFirst++;
                }
            }
            standing = Enumerable.Range(0, w.Walls.High).Count(q => w.Walls.IsAlive(q) && System.Math.Abs(w.Walls.items[q].From.y - y) < 0.01f && System.Math.Abs(w.Walls.items[q].To.y - y) < 0.01f);   // the face's
            output.WriteLine($"rules {rules}, world's scene, content's drake row: pieces lit by the first breath {litFirst} of 10, breaths {breaths}, standing after 40 s {standing}");
            return (litFirst, standing);
        }

        [Fact]
        public void One_breath_lights_the_whole_face_in_front()
        {
            var before = Face(World.RulesFlameAlong - 1);
            Assert.True(before.litFirst < 10, $"before, {before.litFirst} lit");
            var now = Face(World.RulesNow);
            Assert.Equal(10, now.litFirst);
            Assert.Equal(0, now.standing);
        }
    }
}
