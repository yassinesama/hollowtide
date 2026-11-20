using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The counter bench (16 Nov, for content's wave designer, content/counters-page.json "needsSim"): one defender alone against a swarm of 10
    /// (one for a boss) walking in from the south on an empty field at night. A tower is kept full of the one ammo named and shoots only that;
    /// a unit or the hero fights with what it has. Measured: seconds until every enemy is dead (cut at 120 s), shots, hits on enemies, ammo used
    /// (shots over the feed's shots per item), whether the defender fell, and how many enemies reached the core. Deterministic: seed 1.
    /// Usage: counters [out.json]
    /// </summary>
    public static class CounterBench
    {
        const int MaxSeconds = 120;
        static readonly Vec2 DefenderAt = new Vec2(0, -4);

        public sealed class Result
        {
            public string Enemy, Defender, Note;
            public int Count, Killed, Shots, Hits, CoreHits;
            public float Seconds, AmmoUsed;
            public bool AllDead, DefenderFell;
        }

        public static int Run(string contentDir, string outPath)
        {
            var page = JObject.Parse(File.ReadAllText(Path.Combine(contentDir, "counters-page.json")));
            var results = new List<Result>();
            Console.WriteLine($"counter bench: one defender, a swarm of 10 (a boss alone) from the south, at night, ammo kept full, cut at {MaxSeconds} s");
            Console.WriteLine($"{"enemy",-14}{"defender",-28}{"result",-26}{"shots",-7}{"hits",-7}{"ammo",-7}{"reached core",-14}note");
            // 17 Nov (content: the old shield fight stayed in the file): every fight already in the out file is run again, then the page's new ones.
            var todo = new List<(string enemy, string defender)>();
            if (outPath != null && File.Exists(outPath) && JObject.Parse(File.ReadAllText(outPath))["fights"] is JArray old)
                foreach (var f in old) todo.Add(((string)f["enemy"], (string)f["defender"]));
            foreach (var p in page.Properties())
                if (p.Value is JObject row && row["needsSim"] is JArray pairs)
                    foreach (var pair in pairs) if (!todo.Contains((p.Name, (string)pair))) todo.Add((p.Name, (string)pair));
            var cs = ContentSet.FromDirectory(contentDir);
            foreach (var (enemy, defender) in todo)
            {
                {
                    if (cs.Enemies[enemy] == null) { Console.WriteLine($"{enemy,-14}{defender,-28}dropped: no such enemy now"); continue; }
                    Result r;
                    try { r = One(contentDir, enemy, defender); }
                    catch (Exception e) { Console.WriteLine($"{enemy,-14}{defender,-28}dropped: {e.Message}"); continue; }
                    results.Add(r);
                    string res = r.Note != null && r.Count == 0 ? "not measured" : r.AllDead ? $"all {r.Count} dead in {r.Seconds:0.0} s" : $"{r.Killed} of {r.Count} dead in {MaxSeconds} s";
                    Console.WriteLine($"{r.Enemy,-14}{r.Defender,-28}{res,-26}{r.Shots,-7}{r.Hits,-7}{r.AmmoUsed,-7:0.#}{r.CoreHits,-14}{(r.DefenderFell ? "defender fell; " : "")}{r.Note}");
                }
            }
            if (outPath != null)
            {
                var arr = new JArray();
                foreach (var r in results)
                    arr.Add(new JObject
                    {
                        ["enemy"] = r.Enemy, ["defender"] = r.Defender, ["count"] = r.Count, ["killed"] = r.Killed, ["allDead"] = r.AllDead,
                        ["seconds"] = Math.Round(r.Seconds, 1), ["shots"] = r.Shots, ["hits"] = r.Hits, ["ammoUsed"] = Math.Round(r.AmmoUsed, 1),
                        ["reachedCore"] = r.CoreHits, ["defenderFell"] = r.DefenderFell, ["note"] = r.Note,
                    });
                var o = new JObject { ["_about"] = $"counter bench (tools/headless CounterBench, 16 Nov): one defender against a swarm of 10 or one boss from the south at night, ammo kept full, cut at {MaxSeconds} s", ["fights"] = arr };
                File.WriteAllText(outPath, o.ToString());
                Console.WriteLine($"written {outPath}");
            }
            return 0;
        }

        static string MapJson() => "{\"lengthsIn\": \"tiles\", \"tileMetres\": 1, \"name\": \"Counter bench\", \"width\": 80, \"height\": 100, \"origin\": \"centre\", " +
            "\"hearthfire\": {\"pos\": [0, 6]}, \"startRevealRadius\": 70, \"startPile\": {}, \"riftsAlwaysVisible\": true, \"nodes\": [], \"water\": [], \"mountains\": [], " +
            "\"rifts\": [{\"id\": \"rift_south\", \"pos\": [0, -46]}], \"ruins\": []}";

        static Hollowtide.Game.Sim Make(string contentDir)
        {
            var c = ContentSet.FromDirectory(contentDir);
            foreach (var row in c.Buildings.Properties()) (row.Value as JObject)?.Remove("buildSeconds");
            if (c.Buildings["walls"] is JObject walls) foreach (var row in walls.Properties()) (row.Value as JObject)?.Remove("buildSeconds");
            c.Hero.Remove("buildRadius");
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(MapJson(), "maps/counter_bench"), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in sim.Content.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("Night"));
            sim.Apply(new DebugBuildRadius(0));
            sim.Apply(new DebugFireImmortal(true));
            return sim;
        }

        static Result One(string contentDir, string enemy, string pair)
        {
            var r = new Result { Enemy = enemy, Defender = pair };
            var sim = Make(contentDir);
            var t = sim.Content.Tables;
            int ek = t.FindEnemy(enemy);
            if (ek < 0) { r.Note = "unknown enemy"; return r; }
            var kind = t.Enemies[ek];
            if (kind.Swims == 2) { r.Note = "swims only: needs water, not measured on the open field"; return r; }

            int defender = 0, towerItem = -1;
            ShotKind feed = null;
            float reach = 10f;
            var w = sim.World;
            if (pair.StartsWith("hero:"))
            {
                var want = pair.EndsWith("sword") ? Weapon.Sword : Weapon.Bow;
                if (sim.State.Hero.Weapon != want) { sim.Apply(new HeroToggleWeapon()); sim.Tick(); }
                if (sim.State.Hero.Weapon != want) { r.Note = "the hero has no " + pair.Substring(5); return r; }
                sim.Apply(new HeroMove(DefenderAt));
                for (int i = 0; i < 20 * 5; i++) sim.Tick();
                defender = sim.State.Hero.Id;
            }
            else
            {
                // Alone: the hero leaves the field (taken down, no coming back), so only the defender named fights.
                sim.Apply(new DebugKill(sim.State.Hero.Id));
                sim.heroRespawnTicks = int.MaxValue;
                sim.Tick();
            }
            if (pair.StartsWith("unit:"))
            {
                var u = sim.Apply(new DebugSpawnUnit(pair.Substring(5), DefenderAt, 1));
                if (!u.Ok) { r.Note = "unit refused: " + u.Reason; return r; }
                for (int s = 0; s < w.Units.High; s++) if (w.Units.IsAlive(s) && t.Units[w.Units.Kind[s]].Name == pair.Substring(5)) defender = w.Units.IdOf(s);
            }
            else if (!pair.StartsWith("hero:"))
            {
                var parts = pair.Split('+');
                int bk = t.FindBuilding(parts[0]);
                towerItem = t.Items.Find(parts[1]);
                if (bk < 0 || towerItem < 0) { r.Note = "unknown tower or ammo"; return r; }
                feed = t.Buildings[bk].FeedByItem[towerItem];
                if (feed == null) { r.Note = "that tower does not take that ammo"; return r; }
                var b = sim.Apply(new PlaceBuilding(parts[0], DefenderAt, 0));
                if (!b.Ok) { r.Note = "tower refused: " + b.Reason; return r; }
                defender = b.Id;
                reach = t.Buildings[bk].Range;
            }

            // The swarm: a block 1.25 m apart (content's crowd spacing), its front this far south of the defender.
            r.Count = ((GameEnemyKind)kind).Boss ? 1 : 10;
            float front = Math.Min(40f, Math.Max(reach + 8f, 20f));
            var ids = new List<int>();
            for (int i = 0; i < r.Count; i++)
            {
                var at = new Vec2(DefenderAt.x + (i % 5 - 2) * 1.25f, DefenderAt.y - front - (i / 5) * 1.25f);
                int id = w.SpawnEnemy(ek, at, -1);
                if (id != 0) ids.Add(id);
            }
            r.Count = ids.Count;
            var alive = new HashSet<int>(ids);
            for (int tick = 1; tick <= MaxSeconds * 20 && alive.Count > 0; tick++)
            {
                if (towerItem >= 0 && w.Buildings.TryResolve(defender, out int bs)) Fill(ref w.Buildings.items[bs], towerItem, feed, t);
                foreach (var e in sim.Tick())
                {
                    if (e.Type == CoreEvents.ShotFired && e.Id == defender) r.Shots++;
                    if (e.Type == CoreEvents.Hit && e.Other == defender && alive.Contains(e.Id)) r.Hits++;
                    if (e.Type == (int)EventType.Died && e.Id == defender) r.DefenderFell = true;
                    if (e.Type == CoreEvents.Hit && e.Id == sim.State.Hearthfire.Id && alive.Contains(e.Other)) r.CoreHits++;
                }
                if (towerItem >= 0 && (!w.Buildings.TryResolve(defender, out int still) || w.Buildings.items[still].Wrecked)) r.DefenderFell = true;
                alive.RemoveWhere(id => !w.Enemies.TryResolve(id, out _));
                if (sim.State.Clock.Phase != Phase.Night) sim.Apply(new DebugSetPhase("Night"));
                r.Seconds = tick / 20f;
            }
            r.Killed = r.Count - alive.Count;
            r.AllDead = alive.Count == 0;
            if (feed != null) r.AmmoUsed = r.Shots / (float)Math.Max(1, feed.ShotsPerItem);
            if (r.Hits > 0 && r.Shots > r.Hits * 2 && towerItem >= 0) r.Note = $"{100 * r.Hits / Math.Max(1, r.Shots)} hits per 100 shots";
            return r;
        }

        /// <summary>The tower holds only the named ammo, full: its hopper (or its store of shots) topped up every tick.</summary>
        static void Fill(ref Building b, int item, ShotKind feed, Tables t)
        {
            if (b.Stock == null) return;
            for (int i = 0; i < b.Stock.Length; i++) if (i != item) { b.StockTotal -= b.Stock[i]; b.Stock[i] = 0; if (b.Shots != null) b.Shots[i] = 0; }
            if (feed.StoreMax > 0) b.Shots[item] = feed.StoreMax;
            else { int hop = t.Buildings[b.Kind].HopperMax; b.StockTotal += hop - b.Stock[item]; b.Stock[item] = hop; }
            b.Ammo = item;
        }
    }
}
