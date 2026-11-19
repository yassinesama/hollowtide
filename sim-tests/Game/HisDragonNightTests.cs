using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (Yassine, his abbey at 15:48, night 4: "the dragon is too big, make it 2, 3x smaller and also he didn't do anything"):
    /// replayed from his dusk save (day 4, the content of his build frozen beside it), hero idle. At design's new size (1.5) the bone dragon
    /// burns his wood (the plank wall's pieces, a wooden tower), never stands still 3 s while not attacking, and deals damage or dies within
    /// 60 s of coming onto the map (the matrix rule: every kind sent deals damage or dies).
    /// </summary>
    public class HisDragonNightTests
    {
        readonly ITestOutputHelper output;
        public HisDragonNightTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void On_his_night_4_the_dragon_burns_wood_and_never_idles()
        {
            var sim = NightReport.Resume("2026-11-19-155328-abbey", "17054", true, World.RulesNow, "2026-11-19-155328-abbey-content",
                c => ((Newtonsoft.Json.Linq.JObject)c.Enemies["bone_dragon"])["size"] = 1.5f);
            var w = sim.World; var t = sim.Content.Tables;
            int dragon = t.FindEnemy("bone_dragon");
            int id = 0, came = 0, breaths = 0, woodDown = 0, firstHarm = -1, idleTicks = 0, worstIdle = 0;
            bool night = false;
            for (int g = 0; g < 20 * 60 * 20; g++)
            {
                if (sim.State.Clock.Phase == Phase.Night) night = true; else if (night) break;
                int was = sim.TickCount;
                var evs = sim.Tick().ToArray();
                if (sim.TickCount == was) break;
                if (id == 0) for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && w.Enemies.kind[s] == dragon) { id = w.Enemies.IdOf(s); came = g; }
                if (id == 0) continue;
                foreach (var e in evs)
                {
                    if (e.Type == CoreEvents.FireBreath && e.Id == id) breaths++;
                    if ((e.Type == CoreEvents.WallDestroyed || e.Type == CoreEvents.BuildingDestroyed) && e.Other == 1) woodDown++;   // burnt down
                    if (firstHarm < 0 && ((e.Type == CoreEvents.EnemyStruck && e.Id == id && e.Amount > 0) || ((e.Type == CoreEvents.WallDestroyed || e.Type == CoreEvents.BuildingDestroyed) && e.Other == 1))) firstHarm = g;
                }
                if (w.Enemies.TryResolve(id, out int ds) && w.Enemies.hp[ds] > 0)
                {
                    bool idle = w.Enemies.state[ds] != (byte)EnemyState.Attacking && w.Enemies.stillFor[ds] > 0.5f;
                    idleTicks = idle ? idleTicks + 1 : 0;
                    worstIdle = System.Math.Max(worstIdle, idleTicks);
                }
                else if (firstHarm < 0) firstHarm = g;   // died: counts for the rule too
            }
            output.WriteLine($"dragon on at {came / 20} s: breaths {breaths}, wood burnt down {woodDown}, first harm {(firstHarm - came) / 20f:0.0} s after it came, longest still {worstIdle / 20f:0.0} s");
            Assert.NotEqual(0, id);
            Assert.True(breaths >= 1, "it breathed");
            Assert.True(woodDown >= 3, $"{woodDown} wooden pieces burnt down");
            Assert.True(firstHarm >= 0 && firstHarm - came <= 20 * 60, "it dealt damage or died within 60 s");
            Assert.True(worstIdle < 20 * 3, $"stood still {worstIdle / 20f:0.0} s without attacking");
        }
    }
}
