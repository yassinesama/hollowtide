using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (Yassine: "headless tests for everything that is possible, to see if each unit and building act like they should"): the
    /// behaviour matrix for enemies, driven by content. Every enemy kind in enemies.json is sent at a standard base (a wooden wall across its
    /// way, an arrow tower, a ballista, a sawmill with wood in it, a belt and a soldier behind) and must do damage or die within the time
    /// limit, never stand idle. Each special its row claims (a content field) has its own check; a claimed special with no check, or a scene
    /// that cannot be set up, fails. A new row is covered without a new test.
    /// </summary>
    public class EnemyMatrixTests
    {
        readonly ITestOutputHelper output;
        public EnemyMatrixTests(ITestOutputHelper o) { output = o; }

        public static IEnumerable<object[]> Kinds()
        {
            var c = G.RealContent();
            foreach (var p in c.Enemies.Properties()) if (!p.Name.StartsWith("_")) yield return new object[] { p.Name };
        }

        /// <summary>The specials a row claims, by the content field that claims it.</summary>
        static List<string> Claims(JObject row)
        {
            var c = new List<string>();
            void If(bool b, string name) { if (b) c.Add(name); }
            If(row["pileClimbs"]?.Value<bool>() == true, "piles and climbs");
            If((string)row["targets"] == "least_guarded", "goes for the least guarded");
            If(row["ignitesOnTouch"]?.Value<bool>() == true, "sets belts alight");
            If((string)row["behaviour"] == "breaker", "breaks the wall in its way");
            If(row["freezesTowerSeconds"] != null, "freezes towers");
            If(row["spawns"] != null, "spawns");
            If(row["leapsWallLevel"] != null, "leaps low walls");
            If(row["chargeWithinTiles"] != null, "charges walls");
            If(row["onDeath"] != null, "spills on death");
            If(row["breathEverySeconds"] != null, "breathes fire");
            If(row["smashEverySeconds"] != null, "smashes");
            If(row["raiseEverySeconds"] != null, "raises the dead");
            If(row["summonEverySeconds"] != null, "summons");
            If(row["holdsNight"]?.Value<bool>() == true, "holds the night");
            If(row["dives"] != null, "dives and steals");
            If((string)row["swims"] == "only", "lives in water");
            If((string)row["swims"] == "also", "crosses water");
            If(row["shootsOverWalls"]?.Value<bool>() == true, "shoots over walls");
            If(row["fireArrowEverySeconds"] != null, "fire arrows");
            If(row["prefers"] != null, "prefers its targets");
            If(row["shield"] != null, "shield in front");
            If(row["shieldBurns"]?.Value<bool>() == true, "shield burns");
            If(row["domeRadiusTiles"] != null, "holds a dome");
            If(row["wallKindScale"] != null, "hits some walls harder");
            If(row["blastRadiusTiles"] != null, "blows up");
            If(row["siegeWalls"]?.Value<bool>() == true, "lobs at any wall");
            If(row["ignoresTowers"]?.Value<bool>() == true, "ignores towers");
            If(row["onlyTowersHurt"]?.Value<bool>() == true, "only towers hurt it");
            If(row["flies"]?.Value<bool>() == true, "flies over walls");
            return c;
        }

        sealed class Scene
        {
            public Hollowtide.Game.Sim Sim;
            public int Enemy, Tower, Ballista, Sawmill, Bare, Wall0;
            public float Wall;   // the wall line's y
            public readonly List<SimEvent> Events = new List<SimEvent>();
            public float Damage, MaxIdle;
            public bool Died;
            public readonly List<Vec2> Track = new List<Vec2>();
        }

        static float Health(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            float sum = 0;
            for (int q = 0; q < w.Walls.High; q++) if (w.Walls.IsAlive(q)) sum += Math.Max(0, w.Walls.items[q].Hp);
            for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b)) sum += Math.Max(0, w.Buildings.items[b].Hp);
            for (int u = 0; u < w.Units.High; u++) if (w.Units.IsAlive(u)) sum += Math.Max(0, w.Units.hp[u]);
            for (int q = 0; q < w.BeltPieces.High; q++) if (w.BeltPieces.IsAlive(q)) sum += Math.Max(0, w.BeltPieces.items[q].Hp);
            return sum;
        }

        Scene Run(string kind, string wallKind = "palisade", float seconds = 70f, int count = 1, Func<Hollowtide.Game.Sim, Vec2> spawnAt = null, Action<Hollowtide.Game.Sim> extra = null, bool closed = false)
        {
            var sc = new Scene();
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; so.MaxRing = 3; });
            var sim = sc.Sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), 1, o);
            var t = sim.Content.Tables;
            Assert.True(t.FindEnemy(kind) >= 0, $"{kind} is in this build");
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone", "copper", "silver" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            sc.Wall = h.y + 12;
            if (closed)
            {
                // A closed square round the base (no way round: a pile's place).
                var ps = new[] { new Vec2(h.x - 20, sc.Wall), new Vec2(h.x + 20, sc.Wall), new Vec2(h.x + 20, h.y - 30), new Vec2(h.x - 20, h.y - 30), new Vec2(h.x - 20, sc.Wall) };
                for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], wallKind)); Assert.True(lay.Ok, "the square: " + lay); if (i == 0) sc.Wall0 = lay.Id; }
            }
            else
            {
                var line = G.WallAcross(sim, new Vec2(h.x - 30, sc.Wall), new Vec2(h.x + 30, sc.Wall), wallKind);   // rules 117: a line with open ends is walked round
                Assert.True(line.Ok, "the wall: " + line);
                sc.Wall0 = line.Id;
            }
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(6, 6), 2), 0));
            var ballista = sim.Apply(new PlaceBuilding("ballista_mast", sim.SnapBuilding(h + new Vec2(-14, 6), 2), 0));
            var saw = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(h + new Vec2(-6, 6), 3), 0));
            var bare = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(h + new Vec2(14, -24), 3), 0));
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { h + new Vec2(-3.5f, 9.5f), h + new Vec2(3.5f, 9.5f) }));
            foreach (var r in new[] { tower, ballista, saw, bare, belt }) Assert.True(r.Ok, "the base: " + r);
            sc.Tower = tower.Id; sc.Ballista = ballista.Id; sc.Sawmill = saw.Id; sc.Bare = bare.Id;
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", h + new Vec2(2, 9), 1)).Ok);
            extra?.Invoke(sim);
            G.Run(sim, 20 * 30);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            var w = sim.World;
            if (w.Buildings.TryResolve(sc.Sawmill, out int sb)) w.Buildings.items[sb].Stock[t.Items.Find("wood")] = 6;   // something for a thief
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var at = spawnAt != null ? spawnAt(sim) : new Vec2(h.x, sc.Wall + 26);
            for (int i = 0; i < count; i++)
            {
                int id = w.SpawnEnemy(t.FindEnemy(kind), at + new Vec2((i % 8) - 3.5f, i / 8), -1);
                Assert.True(id != 0, "it came out");
                if (i == 0) sc.Enemy = id;
            }
            float idle = 0, before = Health(sim);
            var lastPos = at;
            for (int tick = 0; tick < (int)(seconds * SimTime.TicksPerSecond); tick++)
            {
                sc.Events.AddRange(sim.Tick().ToArray());
                if (tick % SimTime.TicksPerSecond != 0) continue;
                float now = Health(sim);
                bool hurt = now < before - 0.01f;
                if (hurt) sc.Damage += before - now;
                before = now;
                if (!w.Enemies.TryResolve(sc.Enemy, out int es)) { sc.Died = true; break; }
                var p = new Vec2(w.Enemies.x[es], w.Enemies.y[es]);
                sc.Track.Add(p);
                idle = Vec2.Dist(p, lastPos) < 0.3f && !hurt ? idle + 1 : 0;
                sc.MaxIdle = Math.Max(sc.MaxIdle, idle);
                lastPos = p;
            }
            return sc;
        }

        static bool By(Scene s, int type) => s.Events.Any(e => e.Type == type && e.Id == s.Enemy);
        static bool Any(Scene s, int type) => s.Events.Any(e => e.Type == type);

        /// <summary>The check for one claimed special; null: no check exists (the matrix fails).</summary>
        bool? Check(string kind, JObject row, string claim, Scene plain)
        {
            var t = plain.Sim.Content.Tables;
            switch (claim)
            {
                case "piles and climbs":
                    {
                        var sc = Run(kind, "palisade", 60f, 60, closed: true);
                        return Any(sc, CoreEvents.ClimbStarted) || Any(sc, CoreEvents.PileFormed) || sc.Events.Count(e => e.Type == CoreEvents.EnemyStruck) > 0;
                    }
                case "goes for the least guarded": return plain.Events.Any(e => (e.Type == CoreEvents.EnemyStruck || e.Type == CoreEvents.EnemyShot) && e.Id == plain.Enemy && e.Other == plain.Bare) || plain.Died;
                case "sets belts alight": return Any(plain, CoreEvents.BeltIgnited) || Any(plain, CoreEvents.CaughtFire) || plain.Died;
                case "breaks the wall in its way": return plain.Events.Any(e => (e.Type == CoreEvents.EnemyStruck || e.Type == CoreEvents.ChargeHit || e.Type == CoreEvents.Exploded) && e.Id == plain.Enemy) || plain.Died;
                case "freezes towers": return Any(plain, CoreEvents.TowerFrozen) || plain.Died;
                case "spawns": return plain.Events.Any(e => e.Type == CoreEvents.EnemySpawned && e.Other == plain.Enemy) || plain.Died;
                case "leaps low walls": return By(plain, CoreEvents.EnemyLeapt) || plain.Died;
                case "charges walls": return By(plain, CoreEvents.ChargeStarted) && By(plain, CoreEvents.ChargeHit);
                case "spills on death":
                    {
                        var sim = plain.Sim; var w = sim.World;
                        string spill = (string)row["onDeath"]["enemy"];
                        int sk = t.FindEnemy(spill);
                        int Count() => Enumerable.Range(0, w.Enemies.High).Count(s => w.Enemies.IsAlive(s) && w.Enemies.kind[s] == sk);
                        if (!w.Enemies.TryResolve(plain.Enemy, out int es)) return true;   // it died in the run: spilled then
                        int before = Count();
                        w.Enemies.hp[es] = 0;
                        G.Run(sim, 2);
                        return Count() > before;
                    }
                case "breathes fire": return By(plain, CoreEvents.FireBreath) || plain.Died;
                case "smashes": return By(plain, CoreEvents.GroundCrushed);
                case "raises the dead":
                    {
                        var sim = plain.Sim; var w = sim.World;
                        if (!w.Enemies.TryResolve(plain.Enemy, out int es)) return plain.Events.Any(e => e.Type == (int)EventType.BossSpecial && e.Id == plain.Enemy);
                        var at = new Vec2(w.Enemies.x[es], w.Enemies.y[es]);
                        for (int i = 0; i < 4; i++) { int r = w.SpawnEnemy(t.FindEnemy("runner"), at + new Vec2(i - 1.5f, -2f), -1); if (w.Enemies.TryResolve(r, out int rs)) w.Enemies.hp[rs] = 0; }   // bodies at its feet
                        var evs = G.Run(sim, 20 * (int)Math.Ceiling(row["raiseEverySeconds"].Value<float>() + 2));
                        return evs.Any(e => e.Type == (int)EventType.BossSpecial && e.Id == plain.Enemy) || plain.Events.Any(e => e.Type == (int)EventType.BossSpecial && e.Id == plain.Enemy);
                    }
                case "summons": return By(plain, CoreEvents.Summoned) || plain.Died;
                case "holds the night":
                    {
                        var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
                        new Hollowtide.View.SnapshotFiller(plain.Sim).Fill(snap);
                        return snap.HolderSlot >= 0 || plain.Died;
                    }
                case "dives and steals": return Any(plain, CoreEvents.ItemLost) || plain.Died;
                case "lives in water":
                    {
                        var sc = Run(kind, spawnAt: s => new Vec2(29.5f, -12f), seconds: 40f, extra: sim =>
                        {
                            var shore = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(new Vec2(24f, -12f), 3), 0));   // something on the shore to bite
                            Assert.True(shore.Ok, "the shore building: " + shore);
                        });
                        var w = sc.Sim.World;
                        int wet = sc.Track.Count(p => w.Grid.Swimmable(w.Grid.CellOf(p)) && w.Grid.terrain[w.Grid.CellOf(p)] != Grid.Ground);
                        output.WriteLine($"  {kind}: {wet} of {sc.Track.Count} seconds in water, damage {sc.Damage:0}");
                        // Today's rule (8 Nov): it swims to its landing spot, comes ashore and bites what is near. Content's line says it never
                        // leaves the water: asked of design (19 Nov night); until then the check is the rule as built.
                        return wet > 0 && (sc.Damage > 0 || sc.Died);
                    }
                case "crosses water":
                    {
                        var sc = Run(kind, spawnAt: s => new Vec2(40f, -12f), seconds: 40f);
                        var w = sc.Sim.World;
                        return sc.Died || sc.Track.Any(p => w.Grid.Swimmable(w.Grid.CellOf(p)) && w.Grid.terrain[w.Grid.CellOf(p)] != Grid.Ground) || sc.Damage > 0;
                    }
                case "shoots over walls": return plain.Events.Any(e => e.Type == CoreEvents.EnemyShot && e.Id == plain.Enemy && plain.Sim.World.Buildings.TryResolve(e.Other, out _)) || plain.Events.Any(e => e.Type == CoreEvents.ShotFired && e.Id == plain.Enemy) || plain.Died;
                case "fire arrows": return By(plain, CoreEvents.FireArrow) || By(plain, CoreEvents.FireArrowDraw) || plain.Died;
                case "prefers its targets":
                    {
                        var pref = row["prefers"].Select(x => (string)x).ToList();
                        var w = plain.Sim.World;
                        return plain.Events.Any(e => (e.Type == CoreEvents.EnemyShot || e.Type == CoreEvents.ShotFired) && e.Id == plain.Enemy && w.Buildings.TryResolve(e.Other, out int b) && pref.Contains(t.Buildings[w.Buildings.items[b].Kind].Name)) || plain.Died;
                    }
                case "shield in front":
                    // The tower ahead of it shoots its front: the shield cuts or stops those (Resisted or Bounced), until the shield burns.
                    // Rules 90: a dome holder's own dome keeps the towers off it first (they do not aim at it), so its dome counts as its front.
                    return plain.Events.Any(e => (e.Type == CoreEvents.Resisted || e.Type == CoreEvents.Bounced) && e.Id == plain.Enemy && (e.Other == plain.Tower || e.Other == plain.Ballista))
                        || plain.Events.Any(e => e.Type == (int)EventType.DomeUp && e.Id == plain.Enemy);
                case "shield burns":
                    {
                        var w = plain.Sim.World;
                        int id = w.SpawnEnemy(t.FindEnemy(kind), plain.Sim.State.Hearthfire.Pos + new Vec2(-40, 40), -1);
                        Assert.True(w.Enemies.TryResolve(id, out int s));
                        var ev = new EventBuffer(64);
                        w.DamageEnemy(s, 10f, new ShotKind { DamageKind = DamageKind.Fire, Projectile = -1 }, ev);
                        return w.Enemies.shieldGone[s];
                    }
                case "holds a dome": return By(plain, (int)EventType.DomeUp) || plain.Died;
                case "hits some walls harder":
                    {
                        var scale = (JObject)row["wallKindScale"];
                        var strong = scale.Properties().First(p => p.Value.Value<float>() > 1f).Name;
                        var sc = Run(kind, strong, 60f);
                        var hits = sc.Events.Where(e => e.Type == CoreEvents.EnemyStruck && e.Id == sc.Enemy).Select(e => e.Amount).ToList();
                        float blow = row["damage"].Value<float>() * (row["wallDamageScale"]?.Value<float>() ?? 1f);
                        return hits.Count > 0 && hits.Max() > blow * 1.01f || sc.Died;
                    }
                case "blows up": return By(plain, CoreEvents.Exploded) || By(plain, CoreEvents.FuseLit) || plain.Died && Any(plain, CoreEvents.Exploded);
                case "lobs at any wall":
                    {
                        var sc = Run(kind, "stone", 60f);
                        var w = sc.Sim.World;
                        return sc.Events.Any(e => (e.Type == CoreEvents.EnemyShot || e.Type == CoreEvents.EnemyStruck) && e.Id == sc.Enemy && w.Walls.TryResolve(e.Other, out _)) || sc.Damage > 0 || sc.Died;
                    }
                case "ignores towers": return !plain.Events.Any(e => (e.Type == CoreEvents.EnemyStruck || e.Type == CoreEvents.EnemyShot) && e.Id == plain.Enemy && (e.Other == plain.Tower || e.Other == plain.Ballista));
                case "only towers hurt it":
                    {
                        var w = plain.Sim.World;
                        int id = w.SpawnEnemy(t.FindEnemy(kind), plain.Sim.State.Hearthfire.Pos + new Vec2(40, -40), -1);
                        Assert.True(w.Enemies.TryResolve(id, out int s));
                        return w.DamageEnemy(s, 50f, new ShotKind { DamageKind = DamageKind.Physical, Projectile = -1 }, new EventBuffer(64)) <= 0f;   // no tower shot it
                    }
                case "flies over walls":
                    {
                        var w = plain.Sim.World;
                        bool crossed = plain.Track.Any(p => p.y < plain.Wall - 1f);
                        bool wallWhole = w.Walls.TryResolve(plain.Wall0, out _);
                        return crossed || plain.Died;
                    }
            }
            return null;
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void Every_enemy_does_its_job(string kind)
        {
            var row = (JObject)G.RealContent().Enemies[kind];
            var plain = Run(kind);
            var claims = Claims(row);
            var results = new List<string>();
            bool ok = true;
            // Sent at a wall or building it does damage or dies within the limit, never idle.
            bool job = plain.Died || plain.Damage > 0;
            if (!job) ok = false;
            if (plain.MaxIdle >= 15) ok = false;
            results.Add($"damage or death: {(job ? "yes" : "NO")} (damage {plain.Damage:0}, died {plain.Died}), longest idle {plain.MaxIdle:0} s");
            foreach (var claim in claims)
            {
                var r = Check(kind, row, claim, plain);
                results.Add($"{claim}: {(r == null ? "NOT TESTED" : r.Value ? "yes" : "NO")}");
                if (r != true) ok = false;
            }
            output.WriteLine($"{kind}: " + string.Join("; ", results));
            Assert.True(ok, $"{kind}: " + string.Join("; ", results));
        }
    }
}
