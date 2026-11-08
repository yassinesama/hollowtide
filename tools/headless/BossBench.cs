using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The boss bench (DESIGN.md, 8 Nov, "Each boss breaks a basic base its own way"): each boss alone against two scripted defences on an empty
    /// field, and how long until the core is broken or the boss is dead, with the walls and towers it cost. No waves, towers kept fed.
    ///   basic: a wooden palisade ring 18 tiles across with a gate on the far side, two arrow towers on wood, two knights, two archers and the hero at the core.
    ///   late:  the same ring in stone, the two arrow towers in stone on iron arrows, a frost tower on frost crystals and a tesla tower on silver, same units.
    /// specials: how often the boss used its own move (a leap, a charge started, a breath, a crush). The boss walks in from 30 tiles south. Deterministic: same content, same numbers; the last line is a hash of all of them.
    /// </summary>
    public static class BossBench
    {
        static readonly string[] Bosses = { "bone_hound", "rift_ox", "bone_dragon", "skull_colossus" };
        const int MaxSeconds = 600;
        const int CoreLevel = 3;
        static readonly bool Trace = Environment.GetEnvironmentVariable("BOSS_TRACE") == "1";

        public static int Run(string contentDir)
        {
            Console.WriteLine($"boss bench, at night: each boss alone from 30 tiles south, core level {CoreLevel}, towers kept fed, cut at {MaxSeconds} s");
            Console.WriteLine($"{"boss",-16}{"base",-7}{"result",-24}{"walls lost",-12}{"towers lost",-13}{"units lost",-12}{"core hp",-9}specials");
            ulong hash = 1469598103934665603UL;
            foreach (var boss in Bosses)
                foreach (bool late in new[] { false, true })
                {
                    var r = One(contentDir, boss, late);
                    Console.WriteLine($"{boss,-16}{(late ? "late" : "basic"),-7}{r.Line,-24}{r.WallsLost + " of " + r.Walls,-12}{r.TowersLost + " of " + r.Towers,-13}{r.UnitsLost + " of " + r.Units,-12}{r.CoreHp,-9:0}{r.Specials}");
                    foreach (var v in new long[] { r.Ticks, r.Outcome, r.WallsLost, r.TowersLost, r.UnitsLost, (long)(r.CoreHp * 100), r.Specials }) hash = (hash ^ (ulong)v) * 1099511628211UL;
                }
            Console.WriteLine($"bench hash {hash:x16}");
            return 0;
        }

        sealed class Fight
        {
            public int Ticks, Outcome, Walls, WallsLost, Towers, TowersLost, Units, UnitsLost, Specials;
            public float CoreHp;
            public string Line => Outcome == 1 ? $"core broken at {Ticks / 20f:0} s" : Outcome == 2 ? $"boss dead at {Ticks / 20f:0} s" : $"held {MaxSeconds} s";
        }

        static string MapJson() => "{\"lengthsIn\": \"tiles\", \"tileMetres\": 1, \"name\": \"Boss bench\", \"width\": 80, \"height\": 90, \"origin\": \"centre\", " +
            "\"hearthfire\": {\"pos\": [0, 0]}, \"startRevealRadius\": 60, \"startPile\": {}, \"riftsAlwaysVisible\": true, \"nodes\": [], \"water\": [], \"mountains\": [], " +
            "\"rifts\": [{\"id\": \"rift_south\", \"pos\": [0, -40]}], \"ruins\": []}";

        static Hollowtide.Game.Sim Make(string contentDir)
        {
            var c = ContentSet.FromDirectory(contentDir);
            foreach (var row in c.Buildings.Properties()) (row.Value as JObject)?.Remove("buildSeconds");
            if (c.Buildings["walls"] is JObject walls) foreach (var row in walls.Properties()) (row.Value as JObject)?.Remove("buildSeconds");
            c.Hero.Remove("buildRadius");
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(MapJson(), "maps/boss_bench"), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron", "lapis", "copper", "silver", "frost_crystal" }) sim.Apply(new DebugGive(item, 5000));
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("Night")); // bosses come at night: the core does not heal (by day a hit to 0 is healed before it counts)
            sim.Apply(new DebugBuildRadius(0));
            return sim;
        }

        static void Must(Hollowtide.Game.Sim sim, Command c)
        {
            var r = sim.Apply(c);
            if (!r.Ok) throw new Exception($"boss bench: {c} refused: {r}");
        }

        static int Build(Hollowtide.Game.Sim sim, string kind, Vec2 at, bool stone)
        {
            var r = sim.Apply(new PlaceBuilding(kind, at, 0));
            if (!r.Ok) throw new Exception($"boss bench: {kind} at {at} refused: {r}");
            if (stone) Must(sim, new UpgradeBuilding(r.Id));
            return r.Id;
        }

        static void Feed(Hollowtide.Game.Sim sim, bool late)
        {
            sim.Apply(new DebugFillHoppers()); // full of the first feed; DebugFeed then turns that stock into the bench's ammo
            sim.Apply(new DebugFeed("arrow_tower", late ? "iron_arrow" : "wood", false));
            if (!late) return;
            sim.Apply(new DebugFeed("frost_tower", "frost_crystal", false));
            sim.Apply(new DebugFeed("tesla_tower", "silver", false));
        }

        static Fight One(string contentDir, string boss, bool late)
        {
            var sim = Make(contentDir);
            string wall = late ? "stone" : "palisade";
            // The ring: corners at 9 tiles, the gate centred on the north side, away from the boss.
            Must(sim, new PlaceWall(new Vec2(-9, -9), new Vec2(9, -9), wall));
            Must(sim, new PlaceWall(new Vec2(9, -9), new Vec2(9, 9), wall));
            Must(sim, new PlaceWall(new Vec2(-9, 9), new Vec2(-9, -9), wall));
            Must(sim, new PlaceWall(new Vec2(9, 9), new Vec2(2, 9), wall));
            Must(sim, new PlaceWall(new Vec2(-1, 9), new Vec2(-9, 9), wall));
            Must(sim, new PlaceWall(new Vec2(0, 9), new Vec2(0, 9), "gate"));
            Build(sim, "arrow_tower", new Vec2(-5, -5), late);
            Build(sim, "arrow_tower", new Vec2(5, -5), late);
            if (late)
            {
                Build(sim, "frost_tower", new Vec2(0, -6), false);
                Build(sim, "tesla_tower", new Vec2(-5, 5), false);
            }
            Must(sim, new DebugSetCoreLevel(CoreLevel));
            Must(sim, new DebugSpawnUnit("knight", new Vec2(0, -4), 2));
            Must(sim, new DebugSpawnUnit("archer", new Vec2(4, 2), 2));
            sim.Apply(new HeroMove(new Vec2(-3, 3))); // the hero stands at the core with the others
            Feed(sim, late);

            var w = sim.World;
            var r = new Fight { Walls = w.Walls.Count, Towers = Towers(sim), Units = w.Units.Count };
            int bossId = w.SpawnEnemy(sim.Content.Tables.FindEnemy(boss), new Vec2(0, -30), -1);
            if (bossId == 0) throw new Exception($"boss bench: {boss} did not spawn");
            for (int t = 1; t <= MaxSeconds * 20; t++)
            {
                foreach (var e in sim.Tick())
                {
                    if (e.Type == (int)EventType.HearthfireOut || e.Type == (int)EventType.RunLost) r.Outcome = 1;
                    if (e.Type == (int)EventType.Died && e.Other >= 2) r.UnitsLost++; // one of ours or the hero (counted again if it falls again)
                    if (e.Id == bossId && (e.Type == (int)EventType.FireBreath || e.Type == (int)EventType.ChargeStarted || e.Type == (int)EventType.GroundCrushed || e.Type == (int)EventType.EnemyLeapt)) r.Specials++;
                }
                if (r.Outcome == 0 && !w.Enemies.TryResolve(bossId, out _)) r.Outcome = 2;
                if (t % 20 == 0) Feed(sim, late);
                if (sim.State.Clock.Phase != Phase.Night && r.Outcome == 0) sim.Apply(new DebugSetPhase("Night")); // a long fight stays in the night
                if (Trace && t % (Environment.GetEnvironmentVariable("BOSS_TRACE_TICKS") is string tt ? int.Parse(tt) : 200) == 0 && w.Enemies.TryResolve(bossId, out int bs))
                    Console.WriteLine($"  {boss} {(late ? "late" : "basic")} t={t / 20}s at ({w.Enemies.x[bs]:0.0}, {w.Enemies.y[bs]:0.0}) hp {w.Enemies.Hp[bs]:0} state {w.Enemies.state[bs]} facing {w.Enemies.Facing[bs]:0} core {sim.State.Hearthfire.Hp:0} walls {w.Walls.Count} units {w.Units.Count}");
                r.Ticks = t;
                if (r.Outcome != 0) break;
            }
            r.WallsLost = r.Walls - w.Walls.Count;
            r.TowersLost = r.Towers - Towers(sim);
            r.CoreHp = sim.State.Hearthfire.Hp;
            return r;
        }

        /// <summary>
        /// boss-trace map boss [seconds]: one boss from the map's first rift at night (no waves, the fire cannot go out), its place, state,
        /// heading and the road it walks by every second. For a boss seen stuck in a real game.
        /// </summary>
        public static int TraceOne(string contentDir, string mapName, string boss, int seconds)
        {
            var c = ContentSet.FromDirectory(contentDir);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var map = MapData.FromFile(System.IO.Path.Combine(contentDir, "maps", mapName.EndsWith(".json") ? mapName : mapName + ".json"));
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("Night"));
            var r = sim.Apply(new DebugSpawnEnemy(boss, 0, 1));
            if (!r.Ok) { Console.WriteLine("spawn refused: " + r); return 1; }
            var w = sim.World;
            int kind = sim.Content.Tables.FindEnemy(boss);
            Vec2 last = default;
            int still = 0;
            for (int t = 1; t <= seconds * 20; t++)
            {
                int trampled = 0;
                foreach (var e in sim.Tick()) if (e.Type == CoreEvents.TreeTrampled) trampled++;
                if (sim.State.Clock.Phase != Phase.Night) sim.Apply(new DebugSetPhase("Night"));
                if (t % 20 != 0) continue;
                int s = -1;
                for (int i = 0; i < w.Enemies.High; i++) if (w.Enemies.IsAlive(i) && w.Enemies.Kind[i] == kind) { s = i; break; }
                if (s < 0) { Console.WriteLine($"t={t / 20}s the boss is gone"); break; }
                var pos = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                int cell = w.Grid.CellOf(pos);
                var field = w.FieldAt(kind, cell);
                bool wide = field == w.FieldFor(kind) && field.Fallback != null;
                still = Vec2.Dist(pos, last) < 0.05f ? still + 1 : 0;
                last = pos;
                Console.WriteLine($"t={t / 20,3}s at ({pos.x:0.0}, {pos.y:0.0}) state {w.Enemies.state[s]} facing {w.Enemies.Facing[s]:0} road {(wide ? "wide" : "point")} dist {(field.Distance[cell] == FlowField.Unreachable ? "none" : field.Distance[cell].ToString())} next {field.NextCell(cell)} terrain {w.Grid.terrain[cell]} tree {(w.Grid.tree[cell] ? 1 : 0)}{(still > 0 ? $" STILL {still}s" : "")}{Why(w, cell, field.NextCell(cell))}");
            }
            return 0;
        }

        static string Why(World w, int cell, int next)
        {
            if (next < 0) return "";
            int south = cell - w.Grid.Width;
            return $" | south: terrain {w.Grid.terrain[south]} tree {(w.Grid.tree[south] ? 1 : 0)} solid {(w.Grid.Solid(south, false) ? 1 : 0)} cliff {(w.Grid.CliffBetween(cell, south) ? 1 : 0)} | next: terrain {w.Grid.terrain[next]} tree {(w.Grid.tree[next] ? 1 : 0)} cliff {(w.Grid.CliffBetween(cell, next) ? 1 : 0)} wall {w.Grid.WallBetween(cell, next)} blocker {w.Grid.blocker[next]}";
        }

        static int Towers(Hollowtide.Game.Sim sim)
        {
            var b = sim.World.Buildings;
            int n = 0;
            for (int s = 0; s < b.High; s++)
                if (b.IsAlive(s) && sim.Content.Tables.Buildings[b.items[s].Kind].Role == BuildingRole.Tower && !b.items[s].Wrecked) n++;
            return n;
        }
    }
}
