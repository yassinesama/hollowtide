using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 9 Nov, his wrecked forward base (8 ruined arrow towers, 4 ruined junctions; a belt drag said "No way through"): a belt line runs through a
    // ruined junction and rebuilds it; any other ruin is in the way, named; a box of ruins is rebuilt in one command. Open ground east of the fire.
    public class RuinBeltTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Rich()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(5, map: map);
        }

        /// <summary>Places a building, lets it stand, then knocks it down to a ruin. Its id.</summary>
        static int Ruin(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var r = sim.Apply(new PlaceBuilding(kind, at, 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 30);
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int s));
            sim.World.Buildings.items[s].Hp = 0;
            G.Run(sim, 2);
            Assert.True(sim.World.Buildings.Items[s].Wrecked, kind + " is a ruin");
            return r.Id;
        }

        static bool Wrecked(Hollowtide.Game.Sim sim, int id) => sim.World.Buildings.TryResolve(id, out int s) && sim.World.Buildings.Items[s].Wrecked;

        [Fact]
        public void A_belt_drawn_through_a_ruined_junction_rebuilds_it_and_carries_on()
        {
            var sim = Rich();
            int junction = Ruin(sim, "belt_junction", T(7, 6));
            var check = sim.Check(new PlaceBelt(L(T(3, 6), T(11, 6))));
            Assert.True(check.Ok, check.ToString());
            var r = sim.Apply(new PlaceBelt(L(T(3, 6), T(11, 6))));
            Assert.True(r.Ok, r.ToString());
            Assert.False(Wrecked(sim, junction), "the junction came back");
            G.Run(sim, 20 * 5);
            var w = sim.World;
            int first = -1, last = -1;
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p))
                {
                    if (w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(T(3, 6))) first = p;
                    if (w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(T(11, 6))) last = p;
                }
            Assert.True(first >= 0 && last >= 0);
            int wood = sim.State.ItemIndex("wood");
            bool arrived = false;
            for (int t = 0; t < 20 * 30 && !arrived; t++) { if (t % 20 == 0) w.AppendItem(first, wood, 0f); sim.Tick(); arrived = w.BeltPieces.Items[last].ItemCount > 0; }
            Assert.True(arrived, "items pass through the rebuilt junction");
        }

        [Fact]
        public void The_route_runs_through_a_ruined_junction()
        {
            var sim = Rich();
            Ruin(sim, "belt_junction", T(7, 6));
            var path = sim.World.RouteBeltPoints(T(3, 6), T(11, 6), out string why);
            Assert.True(path != null, why);
            Assert.Equal(2, path.Count);                                                        // straight through, no detour
        }

        [Fact]
        public void A_ruined_tower_in_the_way_is_named()
        {
            var sim = Rich();
            Ruin(sim, "arrow_tower", G.Foot(6, 5, 2));
            var check = sim.Check(new PlaceBelt(L(T(3, 6), T(11, 6))));
            Assert.False(check.Ok);
            Assert.Equal("ruin_in_the_way_arrow_tower", check.Reason);
        }

        [Fact]
        public void RebuildAll_rebuilds_a_box_of_ruins_and_answers_per_ruin()
        {
            var sim = Rich();
            var ids = new List<int> { Ruin(sim, "arrow_tower", G.Foot(4, 2, 2)), Ruin(sim, "arrow_tower", G.Foot(8, 2, 2)), Ruin(sim, "belt_junction", T(12, 3)) };
            int standing = sim.State.Buildings.Count;
            var check = sim.Check(new RebuildAll(ids));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(3, check.PerUnit.Count);
            Assert.All(check.PerUnit, a => Assert.Null(a.Reason));
            var r = sim.Apply(new RebuildAll(ids));
            Assert.True(r.Ok, r.ToString());
            Assert.All(ids, id => Assert.False(Wrecked(sim, id)));
            var again = sim.Apply(new RebuildAll(ids));
            Assert.False(again.Ok);
            Assert.All(again.PerUnit, a => Assert.Equal("not_a_ruin", a.Reason));
        }

        [Fact]
        public void RebuildAll_says_which_ruins_the_pile_cannot_pay_for_after_the_others()
        {
            var sim = Rich();
            var ids = new List<int> { Ruin(sim, "arrow_tower", G.Foot(4, 2, 2)), Ruin(sim, "arrow_tower", G.Foot(8, 2, 2)) };
            var cost = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("arrow_tower")].Cost;
            // Leave just enough for one: take everything of each costed item above one rebuild's half price.
            for (int i = 0; i < cost.Items.Length; i++)
            {
                string name = sim.Content.Tables.Items[cost.Items[i]];
                int have = sim.State.Pile.TryGetValue(name, out int n) ? n : 0, half = (int)System.Math.Ceiling(cost.Counts[i] * 0.5f);
                sim.Apply(new DebugGive(name, half - have));
                if (name == "wood") { int planks = sim.State.Pile.TryGetValue("plank", out int pl) ? pl : 0; sim.Apply(new DebugGive("plank", -planks)); }
            }
            var check = sim.Check(new RebuildAll(ids));
            Assert.True(check.Ok, check.ToString());
            Assert.Null(check.PerUnit[0].Reason);
            Assert.StartsWith("not_enough_", check.PerUnit[1].Reason);
        }

        [Fact]
        public void The_hero_loads_stone_arrows_from_a_storehouse_and_a_tower_shoots_them()
        {
            // His 09:37 game: 220 stone arrows in the pile, none ever loaded. The sim side of the round trip.
            var sim = Rich();
            var w = sim.World;
            var store = sim.Apply(new PlaceBuilding("storehouse", G.Foot(4, 2, 4), 0));
            Assert.True(store.Ok, store.ToString());
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(12, 2, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 30);
            sim.Apply(new DebugGive("stone_arrow", 30));
            var load = sim.Apply(new HeroLoad(store.Id, "stone_arrow"));
            Assert.True(load.Ok, load.ToString());
            G.Run(sim, 20 * 20);
            int stoneArrow = sim.State.ItemIndex("stone_arrow"), carried = 0;
            for (int k = 0; k < 2; k++) if (sim.State.Hero.StackItems[k] == stoneArrow) carried += sim.State.Hero.StackCounts[k];
            Assert.True(carried >= 10, $"carries {carried} stone arrows");
            var unload = sim.Apply(new HeroUnload(tower.Id));
            Assert.True(unload.Ok, unload.ToString());
            G.Run(sim, 20 * 10);
            sim.Apply(new DebugSetPhase("night"));
            w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), G.Foot(12, 2, 2) + new Vec2(5, 0), -1);
            G.Run(sim, 20 * 5);
            Assert.True(w.Buildings.TryResolve(tower.Id, out int ts));
            Assert.Equal(sim.State.ItemIndex("stone_arrow"), w.Buildings.Items[ts].LastShotItem);
        }
    }
}
