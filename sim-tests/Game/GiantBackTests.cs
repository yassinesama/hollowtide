#nullable enable
using System;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov, rules 118, card giant-back (his words: "it doesn't automatically target the hero, it first finishes what it was doing and if the
    /// hero is the closest target then it turns to him"): a kind whose row says "finishesBlow" ends the blow it is in (the wind-up, and the
    /// recovery after it lands) before it turns to one of ours, and turns only to one nearer than what it strikes. The scene: a shield giant
    /// strikes a stone line south of it; the hero is put behind it, on the open side, at a chosen moment of its blow.
    /// </summary>
    public class GiantBackTests
    {
        readonly ITestOutputHelper output;
        public GiantBackTests(ITestOutputHelper o) { output = o; }

        sealed class Scene
        {
            public Hollowtide.Game.Sim Sim = null!;
            public int Giant, WallBlows, HeroBlows;
            public int Back, Front, FirstSide;   // axe hits: on its back, on its shield; the first one's side, 1 back, -1 front
            public World W => Sim.World;
            public int Slot { get { Assert.True(W.Enemies.TryResolve(Giant, out int s)); return s; } }
            public Vec2 At => new Vec2(W.Enemies.x[Slot], W.Enemies.y[Slot]);
            public Vec2 Face => new Vec2(W.Enemies.headX[Slot], W.Enemies.headY[Slot]);

            public void PutHero(Vec2 at)
            {
                Assert.True(W.Units.TryResolve(Sim.State.Hero.Id, out int h));
                W.Units.x[h] = at.x; W.Units.y[h] = at.y; W.Units.hp[h] = 1e6f;
            }

            /// <summary>How directly the giant faces the hero: 1 straight at him, -1 its back to him.</summary>
            public float TowardHero()
            {
                Assert.True(W.Units.TryResolve(Sim.State.Hero.Id, out int h));
                var d = (new Vec2(W.Units.x[h], W.Units.y[h]) - At).Normalized;
                return d.x * Face.x + d.y * Face.y;
            }

            public void Step()
            {
                W.Enemies.hp[Slot] = W.Enemies.maxHp[Slot] = 1e6f;
                foreach (var ev in Sim.Tick().ToArray())
                {
                    if (ev.Type == CoreEvents.EnemyStruck && ev.Id == Giant) WallBlows++;
                    if (ev.Type != CoreEvents.Hit) continue;
                    if (ev.Id == Sim.State.Hero.Id && ev.Other == Giant) HeroBlows++;
                    if (ev.Id != Giant || ev.Other != Sim.State.Hero.Id) continue;
                    bool back = ev.Amount > Sim.Content.Hero.SwordDamage;   // its back takes half as much again, its shield a quarter
                    if (back) Back++; else Front++;
                    if (FirstSide == 0) FirstSide = back ? 1 : -1;
                }
            }
        }

        /// <summary>The giant at the line, just after its blow on the wall landed, the hero far off with the axe.</summary>
        static Scene AtTheWall(int rules = World.RulesNow, bool row = true)
        {
            var c = G.Content();
            ((JObject)c.Enemies["shield_husk"]!)["finishesBlow"] = row;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            Assert.True(G.WallAcross(sim, h + new Vec2(-30, 14), h + new Vec2(30, 14), "stone").Ok);
            G.Run(sim, 20 * 30);
            Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var s = new Scene { Sim = sim };
            for (int i = 0; i < sim.World.Walls.High; i++) sim.World.Walls.items[i].Hp = 1e6f;
            s.Giant = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("shield_husk"), h + new Vec2(0, 24), -1);
            for (int t = 0; t < 20 * 60 && s.WallBlows == 0; t++) { s.PutHero(h + new Vec2(0, -8)); s.Step(); }
            Assert.Equal(1, s.WallBlows);
            return s;
        }

        /// <summary>Behind it, this far from its middle.</summary>
        static Vec2 Behind(Scene s, float metres) => s.At + s.Face * -metres;

        /// <summary>How many of the arrivals, spread over the 4.2 s of its blow's cycle, whose first axe blow lands on its back.</summary>
        int FirstOnBack(int rules, out int cycle)
        {
            int good = 0; cycle = 0;
            for (int late = 0; late < 84; late += 4)
            {
                cycle++;
                var s = AtTheWall(rules);
                for (int t = 0; t < late; t++) s.Step();
                var spot = Behind(s, 2.2f); var far = Behind(s, 8f);   // he runs up, as a player does
                for (int t = 0; t < 60 && s.FirstSide == 0; t++) { s.PutHero(far + (spot - far) * Math.Min(1f, t * 0.6f / 5.8f)); s.Step(); }
                if (s.FirstSide > 0) good++;
            }
            output.WriteLine($"rules {rules}: first axe blow on the back in {good} of {cycle} arrivals spread over its blow");
            return good;
        }

        [Fact]
        public void The_first_axe_blow_from_behind_lands_on_its_back()
        {
            int before = FirstOnBack(World.RulesFinishBlow - 1, out _);
            int now = FirstOnBack(World.RulesNow, out int of);
            Assert.True(before <= of / 4, $"before {before} of {of}");
            Assert.True(now >= of - 1, $"now {now} of {of}");   // he may arrive on the very tick it ends one
        }

        [Fact]
        public void It_ends_its_blow_then_faces_the_hero_who_is_nearest()
        {
            var s = AtTheWall();
            for (int t = 0; t < 20 * 10 && s.W.Enemies.windup[s.Slot] <= 0; t++) s.Step();   // winding up at the wall
            var spot = Behind(s, 2.2f);
            int blows = s.WallBlows;
            while (s.WallBlows == blows) { s.PutHero(spot); s.Step(); Assert.True(s.TowardHero() < 0, "it turned in the middle of its blow"); }
            int turned = -1;
            for (int t = 0; t < 20 * 8 && turned < 0; t++) { s.PutHero(spot); s.Step(); if (s.TowardHero() > 0.9f) turned = t; }
            output.WriteLine($"blow landed, it faced the hero {turned / 20f:0.0} s after; axe on the back {s.Back}, on the shield {s.Front}");
            Assert.True(turned >= 0, "it never faced him");
            Assert.Equal(blows + 1, s.WallBlows);
            for (int t = 0; t < 20 * 3 && s.HeroBlows == 0; t++) { s.PutHero(spot); s.Step(); }
            Assert.True(s.HeroBlows > 0, "then it strikes him");
        }

        [Fact]
        public void It_never_turns_to_a_hero_farther_than_what_it_strikes()
        {
            var s = AtTheWall();
            float wall = s.At.y - s.W.Walls.items[0].From.y;
            var spot = Behind(s, wall + 1.05f);   // in the club's reach; he steps up to 0.6 m towards it in a tick before it looks
            int blows = s.WallBlows;
            for (int t = 0; t < 20 * 15; t++) { s.PutHero(spot); s.Step(); Assert.True(s.TowardHero() < 0, $"turned at {t / 20f:0.0} s"); }
            output.WriteLine($"wall {wall:0.0} m off, hero {wall + 1.05f:0.0} m off: {s.WallBlows - blows} blows on the wall in 15 s");
            Assert.True(s.WallBlows - blows >= 3);
            Assert.Equal(0, s.HeroBlows);
        }

        [Fact]
        public void A_kind_whose_row_does_not_say_so_turns_at_once_as_before()
        {
            var s = AtTheWall(row: false);
            var spot = Behind(s, 2.2f);
            s.PutHero(spot); s.Step(); s.PutHero(spot); s.Step();
            Assert.True(s.TowardHero() > 0.9f);
        }

        [Fact]
        public void One_only_walking_turns_to_a_hero_in_reach_and_a_hit_does_not_turn_it()
        {
            var s = AtTheWall();
            var far = s.At + new Vec2(0, 30);
            int slot = s.Slot;
            s.W.Enemies.x[slot] = far.x; s.W.Enemies.y[slot] = far.y;
            for (int t = 0; t < 20 * 6; t++) s.Step();   // its recovery over, it walks back to the line
            var road = s.Face;
            s.W.DamageEnemy(s.Slot, 10f, new ShotKind { DamageKind = DamageKind.Pierce }, new EventBuffer(64));
            s.Step();
            Assert.True(road.x * s.Face.x + road.y * s.Face.y > 0.9f, "a hit turned it");
            var ahead = Behind(s, 2.2f);
            for (int t = 0; t < 3; t++) { s.PutHero(ahead); s.Step(); }
            Assert.True(s.TowardHero() > 0.9f, "nothing to finish, he is the closest: it turns");
        }
    }
}
