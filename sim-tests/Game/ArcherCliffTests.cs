using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 69 (his night 6: archers stood under his tower plateau, 3 m from the towers, and never shot; the towers shot down at
    /// them): an arrow goes up a cliff onto higher ground toward its target, over the cliff's rock face. Rock on flat ground still stops it.
    /// </summary>
    public class ArcherCliffTests
    {
        readonly ITestOutputHelper output;
        public ArcherCliffTests(ITestOutputHelper o) { output = o; }

        int Shots(int rules, bool plateau)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var content = G.Content();
            ((Newtonsoft.Json.Linq.JObject)content.Limits)["rocks"] = Newtonsoft.Json.Linq.JObject.Parse("{\"floorMetres\": 99, \"blockMetres\": 2, \"ridgeMetres\": 24, \"peakEveryBlocks\": 3, \"peakWideBlocks\": 0, \"peakMinDepthBlocks\": 2, \"peakMaxDepthBlocks\": 8, \"peakTallPerWide\": 0.75, \"peakTall\": 0.9, \"peakTallPerDepth\": 0.15, \"peakTallSpread\": 0.3}");   // rules 122: rock taller than any flight (a low floor is flown over, RockFlightTests)
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(content, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 9000)).Ok);
            Assert.True(sim.Apply(new DebugGive("stone", 9000)).Ok);
            var h = sim.State.Hearthfire.Pos + new Vec2(18, 20);   // away from the hero, who would be shot first
            var at = sim.SnapBuilding(h + new Vec2(0, 10), 2);
            var g = sim.World.Grid;
            // The tower's ground: a plateau (level 1) from y+7 up, its south face two cells of rock; or (plateau false) the same rock on flat ground.
            for (float x = h.x - 30; x <= h.x + 30; x += 0.5f)   // wider than any archer's reach, so it cannot shoot past the band's ends
                for (float y = h.y + 5; y <= h.y + 20; y += 0.5f)
                {
                    int c = g.CellOf(new Vec2(x, y));
                    if (c < 0) continue;
                    if (y < h.y + 7) g.terrain[c] = Grid.Mountain;
                    else if (plateau) g.level[c] = 1;
                }
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", at, 0));
            Assert.True(tower.Ok, tower.ToString());
            sim.World.MarkFlowDirty();
            G.Run(sim, 20 * 10);
            var w = sim.World;
            w.Buildings.TryResolve(tower.Id, out int tb); w.Buildings.items[tb].Protected = true;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int archer = w.SpawnEnemy(sim.Content.Tables.FindEnemy("bone_archer"), new Vec2(w.Buildings.items[tb].Pos.x + 1, h.y + 2), -1);
            w.Enemies.TryResolve(archer, out int a); w.Enemies.hp[a] = w.Enemies.maxHp[a] = 1e6f;
            int shots = 0;
            for (int t = 0; t < 20 * 20; t++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Id == archer && (ev.Type == CoreEvents.EnemyShot || ev.Type == CoreEvents.FireArrow || ev.Type == CoreEvents.ShotFired || ev.Type == CoreEvents.FireArrowDraw) && ev.Other == tower.Id) shots++;
            output.WriteLine($"rules {rules}, {(plateau ? "tower on a rock-faced plateau" : "rock on flat ground between")}: archer's shots at the tower in 20 s {shots}");
            return shots;
        }

        /// <summary>23 Nov: rules 111 stopped every arrow at a cliff; rules 112 (his correction: "you can shoot an arrow towards a tower you can see or
        /// a curved shoot can reach ... Just not through it") lets the arrow's flight decide. From the foot of this 6 m face, 3 m from a tower set
        /// back on top, the flight would go through the rock: no shot (MeleeHeightTests has the tower near the edge its flight reaches).</summary>
        [Fact]
        public void From_the_foot_of_the_face_the_tower_set_back_is_not_shot_through_the_rock()
        {
            Assert.Equal(0, Shots(World.RulesShootUp - 1, true));
            Assert.True(Shots(World.RulesShotNoCliff - 1, true) > 0, "rules 69 to 110: it shot up through the face");
            Assert.Equal(0, Shots(World.RulesNow, true));
        }

        [Fact]
        public void Rock_on_flat_ground_still_stops_the_arrow()
        {
            Assert.Equal(0, Shots(World.RulesNow, false));
        }
    }
}
