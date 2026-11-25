using Hollowtide.Core;

namespace Hollowtide.Sim.Tests.Core
{
    /// <summary>
    /// A tiny made up game built only from Core, with no Hollowtide content: two items (ore, bolt),
    /// two enemy kinds (walker, flier), one tower kind, a mine, a press (ore to bolts), a store, a goal, one wall kind and one unit kind.
    /// </summary>
    public static class TinyGame
    {
        /// <summary>A straight wall from corner to corner, one piece per tile edge. Returns their ids.</summary>
        public static int[] Line(this World w, int kind, Vec2 a, Vec2 b)
        {
            int edges = (int)System.Math.Round(Vec2.Dist(a, b) / w.Grid.CellSize);
            var step = (b - a) * (1f / edges);
            var ids = new int[edges];
            for (int i = 0; i < edges; i++) ids[i] = w.AddWall(kind, a + step * i, a + step * (i + 1));
            return ids;
        }

        public const int Ore = 0, Bolt = 1;
        public const int Walker = 0, Flier = 1;
        public const int Tower = 0, Mine = 1, Press = 2, Store = 3, Goal = 4;
        public const int Fence = 0;
        public const int Guard = 0;

        public static Tables MakeTables(Limits limits = null)
        {
            var t = new Tables();
            // 25 Nov: the game-wide numbers a content's limits give (they were typed in the rules then)
            t.BeltBurnSeconds = 5; t.CorpseSeconds = 60; t.BreakerSight = 4; t.RoamSight = 8; t.ShelterLeash = 6; t.RoamWanderSeconds = 8; t.RoamStrollShare = 0.6f;
            t.Items.Add("ore");
            t.Items.Add("bolt");
            t.Projectiles.Add("dart");
            t.NodeKinds.Add("rock");

            t.Enemies.Add(new EnemyKind { Name = "walker", Hp = 30, Speed = 4, Damage = 5, AttacksPerSecond = 1 });
            var flier = new EnemyKind { Name = "flier", Hp = 20, Speed = 5, Damage = 2, AttacksPerSecond = 1, Flies = true };
            flier.DamageMultiplier[(int)DamageKind.Rock] = 0f;
            t.Enemies.Add(flier);

            var tower = new BuildingKind { Name = "tower", Role = BuildingRole.Tower, Hp = 200, Size = 2, HopperMax = 10, Range = 9, HitsAir = true };
            tower.FeedByItem = new ShotKind[2];
            tower.FeedByItem[Bolt] = new ShotKind { Projectile = 0, Damage = 10, ShotsPerSecond = 2, DamageKind = DamageKind.Physical, ProjectileSpeed = 30 };
            t.Buildings.Add(tower);
            t.Buildings.Add(new BuildingKind { Name = "mine", Role = BuildingRole.Extractor, Hp = 100, Size = 2, SecondsPerItem = 0.5f, OutSides = Sides.East });
            t.Buildings.Add(new BuildingKind
            {
                Name = "press", Role = BuildingRole.Refiner, Hp = 100, Size = 2, InSides = Sides.West, OutSides = Sides.East, InputCap = 10, OutputCap = 10,
                Recipes = new[] { new Recipe { In = new[] { Ore }, InCount = new[] { 1 }, Out = new[] { Bolt }, OutCount = new[] { 2 }, Seconds = 0.5f } },
            });
            t.Buildings.Add(new BuildingKind { Name = "store", Role = BuildingRole.Storehouse, Hp = 100, Size = 2 });
            t.Buildings.Add(new BuildingKind { Name = "goal", Role = BuildingRole.Sink, Hp = 300, Size = 2, Removable = false, Accepts = new[] { Ore } });

            t.Walls.Add(new WallKind { Name = "fence", Hp = 100, CostPerTile = new Cost(new[] { Ore }, new[] { 1 }) });
            t.Units.Add(new UnitKind { Name = "guard", Hp = 50, Speed = 3, Range = 6, Shot = new ShotKind { Projectile = 0, Damage = 5, ShotsPerSecond = 1 } });

            t.Belt = new BeltSpec { Speed = 2f, Spacing = 0.5f, CostPerTile = Cost.Free };
            t.Limits = limits ?? new Limits { MaxEnemies = 512, MaxProjectiles = 512, MaxBeltItems = 512, MaxUnits = 64 };
            return t;
        }

        /// <summary>A 64 by 64 metre map, origin at the lower left, all revealed, goal in the middle.</summary>
        public static World MakeWorld(Limits limits = null, ulong seed = 7, bool seeksWeakSpot = false)
        {
            var t = MakeTables(limits);
            t.Enemies[Walker].SeeksWeakSpot = seeksWeakSpot;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = seed });
            w.Fog.RevealAll();
            int goal = w.AddBuilding(Goal, new Vec2(32, 32), 0, -1);
            w.SetGoal(goal);
            return w;
        }

        public static void Run(World w, int ticks, EventBuffer ev = null)
        {
            ev = ev ?? new EventBuffer(4096);
            for (int i = 0; i < ticks; i++) { ev.Clear(); w.Step(ev); }
        }

        public static int Alive<T>(StructStore<T> s) where T : struct => s.Count;
    }
}
