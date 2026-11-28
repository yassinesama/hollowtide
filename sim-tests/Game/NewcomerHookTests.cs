using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, the newcomer bot (shift-ui): a fresh valley start, what is unlocked, and a fallback Bot that keeps the player's build circle.
    public class NewcomerHookTests
    {
        static Hollowtide.Game.Sim Valley()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            return Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, TestGame.Options(so => { so.Profile = "desktop"; so.CrowdSpacingScale = 1f; }));   // as the game starts it (RealSim.Create): the ring is the map's
        }

        [Fact]
        public void Unlocked_lists_what_places_and_leaves_out_what_is_refused_locked()
        {
            var sim = Valley();
            var open = sim.State.Unlocked();
            Assert.NotEmpty(open);
            Assert.DoesNotContain(sim.Content.Tables.Buildings[sim.Content.HearthfireKind].Name, open);
            foreach (var name in sim.State.LoadedBuildings)
            {
                if (name == sim.Content.Tables.Buildings[sim.Content.HearthfireKind].Name) continue;
                var r = sim.Check(new PlaceBuilding(name, sim.Map.Hearthfire + new Vec2(6, 6), 0));
                if (!open.Contains(name)) Assert.StartsWith(Reasons.Locked, r.Reason);
                else Assert.False(r.Reason != null && r.Reason.StartsWith(Reasons.Locked), $"{name} listed open but refused {r.Reason}");
            }
        }

        [Fact]
        public void A_bot_asked_for_a_step_can_keep_the_players_build_circle()
        {
            var sim = Valley();
            float before = sim.State.BuildRadius;
            var bot = new Bot(sim, newcomer: true, keepBuildCircle: true);
            for (int i = 0; i < 20 * 30; i++) { bot.Step(); sim.Tick(); }
            Assert.Equal(before, sim.State.BuildRadius);
            Assert.Equal(Outcome.Running, sim.Outcome);
        }
    }
}
