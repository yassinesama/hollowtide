using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    static class G
    {
        /// <summary>The content as it ships, build circle and build times in force: BuildCircleTests and FrameTests use this.</summary>
        public static ContentSet RealContent() => ContentSet.FromDirectory(Fixtures.ContentDir);

        /// <summary>The content with no build circle and no build times: a test about a tower or a belt places what it needs and it stands at once, anywhere.</summary>
        /// <summary>
        /// 19 Nov night: content took the ice and fire elementals out (b499a514); the freeze and the touch fire stay rules of any row that has them.
        /// These are the rows as they last stood, for the tests of those rules.
        /// </summary>
        public static ContentSet WithElementals(ContentSet c)
        {
            c.Enemies["ice_elemental"] = Newtonsoft.Json.Linq.JObject.Parse("{\"behaviour\": \"walker\", \"class\": \"swarm\", \"ring\": 1, \"hp\": 160, \"speed\": 2.5, \"size\": 1, \"range\": 0.25, \"damage\": 8, \"attacksPerSecond\": 1.0, \"windupSeconds\": 0.6, \"targets\": \"hearthfire\", \"freezesTowerSeconds\": 5, \"freezeAuraRadius\": 3, \"freezeOncePerTower\": true}");
            c.Enemies["fire_elemental"] = Newtonsoft.Json.Linq.JObject.Parse("{\"behaviour\": \"walker\", \"class\": \"swarm\", \"ring\": 1, \"hp\": 120, \"speed\": 2.5, \"size\": 1, \"range\": 0.25, \"damage\": 8, \"attacksPerSecond\": 1.0, \"windupSeconds\": 0.6, \"targets\": \"hearthfire\", \"ignitesOnTouch\": true, \"burnPerSecondOnBuildings\": 10, \"touchBurnSeconds\": 5}");
            return c;
        }

        /// <summary>
        /// 20 Nov: the content with the walkers' road preference off (limits.json "trackStepPct" 100): monsters take the shortest walk. For the
        /// staged scenes that place a monster so its walk to the fire passes a given spot (the hero, a tower, a wall): what they test is the
        /// fight there, not which road it takes, so the map's dirt roads (live content: trackStepPct 60) must not pull it off that line.
        /// </summary>
        public static ContentSet ShortestWalk(ContentSet c)
        {
            c.Limits ??= new Newtonsoft.Json.Linq.JObject();
            c.Limits["trackStepPct"] = 100;
            return c;
        }

        /// <summary>
        /// 26 Nov, rules 124: limits.json shotFlights holding these rows and, for every other shot a building of c fires, a flat row (0, 0): once
        /// the block is there a tower shot without its row is a load error. For the flight tests that write the one row they test.
        /// </summary>
        public static Newtonsoft.Json.Linq.JObject Flights(ContentSet c, Newtonsoft.Json.Linq.JObject rows)
        {
            foreach (var v in c.Buildings.Descendants().OfType<Newtonsoft.Json.Linq.JProperty>())
                if (v.Name == "projectile" && v.Value.Type == Newtonsoft.Json.Linq.JTokenType.String && rows[(string)v.Value] == null)
                    rows[(string)v.Value] = new Newtonsoft.Json.Linq.JObject { ["arcPerMetre"] = 0, ["arcMaxMetres"] = 0 };
            return rows;
        }

        public static ContentSet Content()
        {
            var c = RealContent();
            foreach (var row in c.Buildings.Properties()) Instant(row.Value as Newtonsoft.Json.Linq.JObject);
            if (c.Buildings["walls"] is Newtonsoft.Json.Linq.JObject walls) foreach (var row in walls.Properties()) Instant(row.Value as Newtonsoft.Json.Linq.JObject);
            foreach (var row in c.Nodes.Properties()) (row.Value as Newtonsoft.Json.Linq.JObject)?.Remove("cutSeconds");
            c.Hero.Remove("buildRadius");
            c.Limits?.Remove("enemyForms");   // 16 Nov: the day and moon forms change every blow and step by day; tests of a blow or a walk keep their numbers (FormsTests read the real ones)
            EndlessSink(c);
            return c;
        }

        /// <summary>
        /// 26 Nov, rules 123: the belt scenes end their belts in a storehouse that takes anything, drawn 4 tiles wide. The live storehouse holds
        /// one kind up to its storeMax on 2 tiles; here it stays the endless sink those scenes were drawn for. StoreStockTests write their own.
        /// </summary>
        public static void EndlessSink(ContentSet c)
        {
            if (c.Buildings["storehouse"] is not Newtonsoft.Json.Linq.JObject row || row["storeMax"] == null) return;
            row.Remove("storeMax");
            row["tiles"] = 4;
            if (row["tiers"] is Newtonsoft.Json.Linq.JArray tiers) foreach (var t in tiers) (t as Newtonsoft.Json.Linq.JObject)?.Remove("storeMax");
        }

        /// <summary>
        /// 27 Nov, FTT-308: the live barracks keeps a garrison (rows "garrison", "fed", maxByLevel). The tests of the OLD barracks (recipes
        /// made from items on a belt, a rally point, one per map, a ring 2 pyromancer) write that old row for themselves: it is still read.
        /// </summary>
        public static void OldBarracks(ContentSet c)
        {
            if (c.Buildings["barracks"] is not Newtonsoft.Json.Linq.JObject row) return;
            foreach (var key in new[] { "garrison", "fed", "maxByLevel", "alertTiles", "leashTiles", "strollTiles", "warriorsPerMonster", "tiers" }) row.Remove(key);
            row["level"] = 3; row["ring"] = 2; row["outputCap"] = 10; row["queueMax"] = 5; row["maxPerMap"] = 1;
            row["cost"] = Newtonsoft.Json.Linq.JObject.Parse("{\"wood\": 70, \"block\": 18, \"iron\": 5}");
            row["recipes"] = Newtonsoft.Json.Linq.JArray.Parse("[{\"in\": {\"wood\": 5, \"iron\": 5}, \"unit\": \"archer\", \"seconds\": 20}, {\"in\": {\"iron\": 5, \"stone\": 5}, \"unit\": \"knight\", \"seconds\": 20}, {\"in\": {\"coal\": 10}, \"unit\": \"pyromancer\", \"seconds\": 20}]");
        }

        /// <summary>
        /// 26 Nov, rules 139: an enemy row calls by the clock ("summons", "summonEverySeconds") or by its life ("summonsAtLife", with
        /// "summonsWhenIdle"), never both (a load error). The live necromancer calls by life; a test of something else takes every call off.
        /// </summary>
        public static void NoSummons(Newtonsoft.Json.Linq.JObject row)
        {
            foreach (var key in new[] { "summons", "summonEverySeconds", "summonsAtLife", "summonsWhenIdle" }) row.Remove(key);
        }

        /// <summary>A test of the clock summons writes its own list and pace, whatever the row calls by.</summary>
        public static void ClockSummons(Newtonsoft.Json.Linq.JObject row, Newtonsoft.Json.Linq.JArray list, float everySeconds)
        {
            NoSummons(row);
            row["summons"] = list;
            row["summonEverySeconds"] = everySeconds;
        }

        static void Instant(Newtonsoft.Json.Linq.JObject row) => row?.Remove("buildSeconds");

        /// <summary>19 Nov night: the test content with the "first-night" guided game (dropped from content, frozen in sim-tests/fixtures) among its games.</summary>
        public static ContentSet ContentWithFirstNight()
        {
            var c = Content();
            var games = c.Tutorial?["games"] as Newtonsoft.Json.Linq.JArray;
            if (games == null) { games = new Newtonsoft.Json.Linq.JArray(); c.Tutorial = new Newtonsoft.Json.Linq.JObject { ["games"] = games }; }
            foreach (var g in games.ToList()) if ((string)g["id"] == "first-night") games.Remove(g);
            games.Add(Fixtures.FirstNightGame());
            return c;
        }

        /// <summary>The centre of tile (x, y): a tile is GameContent.TileSize (one metre) and tile (0, 0) starts at the world's (0, 0).</summary>
        public static Vec2 T(int x, int y) => new Vec2((x + 0.5f) * GameContent.TileSize, (y + 0.5f) * GameContent.TileSize);

        /// <summary>Where a building n tiles square stands when its lower left tile is (x, y): an even side on a tile corner, an odd one on a tile centre.</summary>
        public static Vec2 Foot(int x, int y, int n) => new Vec2((x + n * 0.5f) * GameContent.TileSize, (y + n * 0.5f) * GameContent.TileSize);
        /// <summary>
        /// The first map as the older tests know it: the wave comes out of the rift at night. Its dead soil (10 Nov: the wave gathers there by day) is
        /// left out here; DeadSoilTests play it on Mountain hold.
        /// </summary>
        public static MapData Map()
        {
            var m = MapData.FromJson(File.ReadAllText(Fixtures.FirstMap), "maps/first");   // FTT-318: under its own key, so ring patches and saves know it
            m.DeadSoil.Clear();
            m.StartPile["wood"] = StartWood;   // 17 Nov: content's prices (c6fec11e) put a tower at 100 wood; the old 40 paid for one, the tests still place one or two
            foreach (var item in new[] { "plank", "iron", "block", "copper" }) m.StartPile[item] = StartWood;   // 19 Nov night: content's material ladder (2695da41) prices most buildings in planks and iron too
            return m;
        }

        /// <summary>The first map's wood as the tests start it: enough for two towers at today's prices.</summary>
        public const int StartWood = 400;

        /// <summary>The first map without a tree: for a test about belts, where the groves are not the point and move with every layout.</summary>
        public static MapData Treeless() { var m = Map(); m.Nodes.RemoveAll(n => n.Kind == "woods"); return m; }

        public static Hollowtide.Game.Sim New(ulong seed = 1, SimOptions o = null, Action<GameContent> tweak = null, MapData map = null)
        {
            o = o ?? TestGame.Options();
            if (o.StartLevel == 0) o.StartLevel = 5; // tests see every building and item open, unless they ask for a level
            var gc = GameContent.Build(Content(), o?.MaxRing ?? 3, o?.Profile ?? "desktop");
            tweak?.Invoke(gc);
            return Hollowtide.Game.Sim.Create(map ?? Map(), gc, seed, o);
        }

        /// <summary>What this building costs of this item: a test reads the price, so a rebalance breaks no rule.</summary>
        public static int Price(Hollowtide.Game.Sim sim, string building, string item)
            => sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(building)].Cost.Count(sim.Content.Tables.Items.Find(item));

        static readonly string[] RichItems = { "wood", "stone", "iron", "plank", "block", "coal", "arrow", "iron_arrow" };   // 17 Nov: lapis and fire arrows gone (content)

        /// <summary>The one rich sim of the tests: fog off, everything open at this level, 500 of every item a build asks for.</summary>
        public static Hollowtide.Game.Sim Rich(int level = 5, Action<GameContent> tweak = null, MapData map = null, int rules = World.RulesNow, Action<ContentSet> edit = null)
        {
            var o = TestGame.Options(so => { so.StartLevel = level; so.Rules = rules; });
            var cs = Content();
            edit?.Invoke(cs);
            var gc = GameContent.Build(cs, o.MaxRing, o.Profile);
            tweak?.Invoke(gc);
            var sim = Hollowtide.Game.Sim.Create(map ?? Map(), gc, 1, o);
            foreach (var item in RichItems) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        /// <summary>
        /// 24 Nov, rules 117 (a wall is in a monster's way only when no way round of up to 30 tiles is open): the wall line from a to b, closed
        /// into a box round the fire (its far side as far past the fire as the line is before it), so it stands across every way in. The line's
        /// Result (its id is its first piece).
        /// </summary>
        public static Result WallAcross(Hollowtide.Game.Sim sim, Vec2 a, Vec2 b, string kind)
        {
            var h = sim.State.Hearthfire.Pos;
            float far = 2 * h.y - a.y - 20f;   // well behind the fire, clear of what a scene puts round it
            var line = sim.Apply(new PlaceWall(a, b, kind));
            // the other three sides: a piece something already stands on (a rock, a building) is skipped, and what stands there closes the gap
            foreach (var (p, q) in new[] { (b, new Vec2(b.x, far)), (new Vec2(b.x, far), new Vec2(a.x, far)), (new Vec2(a.x, far), a) }) sim.Apply(new PlaceWall(p, q, kind));
            return line;
        }

        public static List<SimEvent> Run(Hollowtide.Game.Sim sim, int ticks)
        {
            var all = new List<SimEvent>();
            for (int i = 0; i < ticks; i++) all.AddRange(sim.Tick().ToArray());
            return all;
        }

        public static int NodeId(Hollowtide.Game.Sim sim, string name)
        {
            int i = sim.Map.Nodes.FindIndex(n => n.Name == name);
            var nodes = sim.State.Nodes;
            int seen = 0;
            for (int s = 0; s < nodes.High; s++)
            {
                if (!nodes.IsAlive(s) || nodes.Items[s].Kind < 0) continue;
                if (seen++ == i) return nodes.Items[s].Id;
            }
            throw new Exception("node not found " + name);
        }

        /// <summary>The nearest spot to p where this building is accepted now: p itself, else (from rules 156 a camp or mine stands BESIDE its node) round it. Null: none.</summary>
        public static Vec2? SpotAt(Hollowtide.Game.Sim sim, string building, Vec2 p, int rotation = 0)
        {
            if (sim.Check(new PlaceBuilding(building, p, rotation)).Ok) return p;
            for (float r = 1.5f; r <= 6f; r += 0.5f)
                foreach (var d in Beside(r))
                    if (sim.Check(new PlaceBuilding(building, p + d, rotation)).Ok) return p + d;
            return null;
        }

        /// <summary>From rules 156 a camp or mine stands beside its nodes: the trees or rocks under a typed spot are left out, as the map makers do for a prebuilt one.</summary>
        public static void ClearBeneath(Hollowtide.Game.Sim sim, string building, Vec2 pos) => sim.World.LeaveOutNodesBeneath(sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(building)], pos);

        /// <summary>The eight steps of length r round a point: the four sides, then the four corners.</summary>
        static IEnumerable<Vec2> Beside(float r) => new[] { new Vec2(r, 0), new Vec2(-r, 0), new Vec2(0, r), new Vec2(0, -r), new Vec2(r, r), new Vec2(-r, r), new Vec2(r, -r), new Vec2(-r, -r) };

        public static Vec2 NodePos(Hollowtide.Game.Sim sim, string name) => sim.Map.Nodes.First(n => n.Name == name).Pos;

        /// <summary>
        /// FTT-371 (from rules 146 a camp or mine stands on top of its node): the position of the node of this kind nearest near where this
        /// building is accepted now, read from the map as it stands, never typed. Also right before rules 146 (a spot on a tree is a camp spot).
        /// </summary>
        public static Vec2 OnNode(Hollowtide.Game.Sim sim, string building, string nodeKind, Vec2 near, int rotation = 0)
        {
            var st = sim.State; var nodes = st.Nodes;
            var spots = new List<Vec2>();
            for (int s = 0; s < nodes.High; s++)
                if (nodes.IsAlive(s) && nodes.Items[s].Kind >= 0 && nodes.Items[s].Remaining >= 1f && st.NodeKindName(nodes.Items[s].Kind) == nodeKind) spots.Add(nodes.Items[s].Pos);
            foreach (var p in spots.OrderBy(p => Vec2.Dist(p, near)))
                if (SpotAt(sim, building, p, rotation) is Vec2 at) return at;
            throw new Exception($"no {nodeKind} node takes a {building} near {near}");
        }
    }

    public class ContentSchemaTests
    {
        [Fact]
        public void Every_content_file_loads_into_tables()
        {
            var gc = GameContent.Build(G.Content());
            var t = gc.Tables;
            Assert.True(t.Items.Count >= 10);
            Assert.True(gc.HearthfireKind >= 0);
            Assert.True(gc.HearthfireLevels.Count >= 1);
            Assert.True(gc.Calendar.Seasons.Count >= 1);
            Assert.True(gc.Waves.Nights.Count >= 1);
            Assert.Equal(12, gc.Calendar.TotalNights);                                 // four seasons, twelve nights (8 Nov night)
            foreach (var b in t.Buildings)
            {
                Assert.True(b.Hp > 0, b.Name + " hp");
                Assert.True(b.Size > 0, b.Name + " size");
                if (b.Role == BuildingRole.Tower)
                {
                    Assert.True(b.FeedByItem.Any(f => f != null), b.Name + " has no feeds");
                    Assert.True(b.Range > 0, b.Name + " range");
                }
                if (b.Role == BuildingRole.Refiner) Assert.True(b.Recipes.Length > 0, b.Name + " has no recipes");
            }
            foreach (var e in t.Enemies) { Assert.True(e.Hp > 0, e.Name); Assert.True(e.Speed > 0, e.Name); }
            Assert.True(t.Belt.Speed > 0 && t.Belt.Spacing > 0);
            Assert.Contains(t.Walls, w => w.Name == "palisade");
        }

        [Fact]
        public void Every_named_thing_in_every_file_exists()
        {
            // Building the content throws ContentException on an unknown item, enemy, damage kind or effect.
            var ex = Record.Exception(() => GameContent.Build(G.Content(), 3));
            Assert.Null(ex);
            var ring1 = Record.Exception(() => GameContent.Build(G.Content(), 1, "web"));
            Assert.Null(ring1);
        }

        [Fact]
        public void The_first_map_loads_with_nodes_rifts_water_and_a_start_pile()
        {
            var m = G.Map();
            Assert.True(m.Nodes.Count > 5);
            Assert.Equal(2, m.Rifts.Count);
            Assert.True(m.Water.Count >= 1 && m.Water[0].Polygon.Length >= 3);
            Assert.True(m.StartPile.ContainsKey("wood"));
            var gc = GameContent.Build(G.Content());
            foreach (var n in m.Nodes) Assert.True(gc.NodeItem.ContainsKey(n.Kind), "node kind " + n.Kind);
            foreach (var n in m.Nodes) Assert.Contains(n.Purity, new[] { 0.5f, 1f, 2f });
        }

        [Fact]
        public void Damage_tables_match_the_design_matrix()
        {
            // 19 Nov, rules 58 to 60 (his counter matrix, content the one source): each shot's "vs" by the target's class decides.
            var t = GameContent.Build(G.Content()).Tables;
            ShotKind Feed(string tower, string item) => t.Buildings[t.FindBuilding(tower)].FeedByItem[t.Items.Find(item)];
            float V(ShotKind s, string enemy) { var k = t.Enemies[t.FindEnemy(enemy)]; return s.Vs != null && k.Class >= 0 ? s.Vs[k.Class] : 1f; }
            // 17 Nov (Yassine: "no enemy is fully immune any more, only very tanky"): no shot is 0 against any class.
            foreach (var b in t.Buildings) if (b.FeedByItem != null) foreach (var f in b.FeedByItem) if (f?.Vs != null) Assert.All(f.Vs, v => Assert.True(v > 0f, $"{b.Name}: a class it cannot hurt"));
            // 19 Nov night (content 54c3153f, his tower roles): the arrow tower's feeds carry no class table any more (each ammo's damage
            // decides); the matrix is content's, checked by its check.py. What stays a rule: no shot is 0 against any class (above).
        }
    }

    public class SimStartTests
    {
        [Fact]
        public void A_new_run_starts_on_day_one_with_the_start_pile_and_a_lit_fire()
        {
            var sim = G.New(o: TestGame.Options(so => so.StartLevel = 1));
            var st = sim.State;
            Assert.Equal(1, st.Clock.Day);
            Assert.Equal(Phase.Day, st.Clock.Phase);
            Assert.Equal("summer", st.Clock.Season);
            Assert.Equal(sim.Map.StartPile["wood"], st.Pile["wood"]);
            Assert.True(st.Hearthfire.Lit);
            Assert.Equal(1, st.Hearthfire.Level);
            Assert.Equal(8, st.Hearthfire.UnitCap);                       // 10 Nov: eight units at every level
            Assert.Equal(Outcome.Running, st.Outcome);
            Assert.True(st.Hero.Hp > 0);
            Assert.Equal(2, st.Rifts.Count);
        }

        [Fact]
        public void Day_then_dusk_then_night_then_the_next_day()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 2; c.Calendar.DuskSeconds = 1; c.Calendar.NightSeconds = 3; c.NightCapSeconds = 3; });
            var ev = G.Run(sim, 20 * 2 + 2);
            Assert.Equal(Phase.Dusk, sim.State.Clock.Phase);
            ev = G.Run(sim, 20 * 1 + 2);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            var coming = new List<WaveEntry>();
            int rifts = sim.State.Rifts.Count;
            int all = 0;
            for (int o = 0; o < rifts; o++) { sim.WaveFor(1, coming, out _, out _, o); all += coming.Sum(w => w.Count); }
            var started = ev.Where(e => e.Type == (int)EventType.WaveStarted).ToList();
            Assert.Equal(rifts, started.Count);
            Assert.Equal(all, started.Sum(e => e.Other));                                          // night 1 is a total over the rifts since 8 Nov evening
        }
    }

    public class CommandTests
    {
        [Fact]
        public void Placing_takes_the_cost_and_says_why_when_it_cannot()
        {
            var sim = G.New(o: TestGame.Options(so => so.Rules = World.RulesOnNode - 1));   // FTT-371: the circle gatherer, before rules 146 (its "no_node" refusal)
            sim.Apply(new DebugGive("stone", 20));                         // the start pile has wood only
            var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(sim.Map.StartPile["wood"] - G.Price(sim, "arrow_tower", "wood"), sim.State.Pile["wood"]);
            Assert.Equal(20, sim.State.Pile["stone"]);
            Assert.Equal("blocked", sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6.5f, -6), 0)).Reason);
            Assert.Equal("unknown_kind", sim.Apply(new PlaceBuilding("castle", new Vec2(-6, -3), 0)).Reason);
            Assert.Equal("no_node", sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(4, 0), 0)).Reason); // no node within its 6 m work circle
            sim.Apply(new DebugGive("block", 3));
            sim.World.AddToPile(sim.State.ItemIndex("iron"), -sim.State.Pile["iron"]);   // 19 Nov night: the test map now starts with iron; take it away for this refusal
            Assert.Equal("not_enough_iron", sim.Apply(new PlaceBuilding("tesla_tower", new Vec2(-6, -4), 0)).Reason); // it costs block 3 and iron 5 (17 Nov: the flame tower is gone), there is no iron
            Assert.Equal("bad_shape", sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(0, 5), new Vec2(3, 8) })).Reason);
        }

        [Fact]
        public void Check_answers_like_apply_and_changes_nothing()
        {
            var sim = G.New();
            ulong before = sim.Hash();
            var c = sim.Check(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            Assert.True(c.Ok);
            Assert.Equal(before, sim.Hash());
            Assert.Equal(sim.Map.StartPile["wood"], sim.State.Pile["wood"]);
        }

        [Fact]
        public void Remove_gives_back_the_full_cost_and_says_what()
        {
            var sim = G.New();
            var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            var rm = sim.Apply(new Remove(r.Id));
            Assert.True(rm.Ok);
            Assert.Equal(G.Price(sim, "arrow_tower", "wood"), rm.Refund["wood"]);
            Assert.False(rm.Refund.ContainsKey("stone"));                  // it cost no stone
            Assert.Equal(sim.Map.StartPile["wood"], sim.State.Pile["wood"]);
            Assert.Equal("not_removable", sim.Apply(new Remove(sim.State.Hearthfire.Id)).Reason);
            Assert.Equal("no_target", sim.Apply(new Remove(r.Id)).Reason);
        }
    }

    public class HeroTests
    {
        [Fact]
        public void Hero_gathers_wood_by_hand_and_feeds_the_fire_to_level_two()
        {
            var sim = G.New(o: TestGame.Options(so => so.StartLevel = 1));
            int woods = G.NodeId(sim, "woods_n");
            for (int trip = 0; trip < 3; trip++)
            {
                Assert.True(sim.Apply(new HeroGather(woods)).Ok);
                G.Run(sim, 20 * 14);
                Assert.Equal(10, sim.State.Hero.StackCount);
                Assert.Equal("wood", sim.State.ItemName(sim.State.Hero.StackItem));
                Assert.True(sim.Apply(new HeroUnload(sim.State.Hearthfire.Id)).Ok);
                G.Run(sim, 20 * 6);
                Assert.Equal(0, sim.State.Hero.StackCount);
            }
            G.Run(sim, 1);
            int held = sim.State.Pile["wood"];
            Assert.Equal(sim.Map.StartPile["wood"] + 30, held);            // all of it joins the pile
            int bill = sim.State.Hearthfire.Bill.Single(l => l.Item == sim.State.ItemIndex("wood")).Count;
            foreach (var line in sim.State.Hearthfire.Bill) if (line.Item >= 0 && sim.World.PileOf(line.Item) < line.Count) sim.Apply(new DebugGive(sim.State.ItemName(line.Item), line.Count - sim.World.PileOf(line.Item)));   // a7e9b92: a dearer ladder than his 30 wood
            held = sim.State.Pile["wood"];
            var grow = sim.Apply(new GrowHearthfire());
            Assert.True(grow.Ok, grow.ToString());
            G.Run(sim, 1);
            Assert.Equal(2, sim.State.Hearthfire.Level);
            Assert.Equal(8, sim.State.Hearthfire.UnitCap);
            Assert.Equal(held - bill, sim.State.Pile["wood"]);             // the bill left the pile
        }

        [Fact]
        public void Hero_loads_from_a_storehouse_and_feeds_a_tower_by_hand()
        {
            var sim = G.New();
            sim.Apply(new DebugGive("wood", 300));                                              // a storehouse costs 160 wood (one wood, 15 Nov)
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-5, -5), 0));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            Assert.True(store.Ok && tower.Ok, $"{store} {tower}");
            Assert.Equal("not_enough_arrow", sim.Apply(new HeroLoad(store.Id, "arrow")).Reason);
            sim.World.AddToPile(sim.State.ItemIndex("arrow"), 12);
            Assert.True(sim.Apply(new HeroLoad(store.Id, "arrow")).Ok);
            G.Run(sim, 20 * 5);
            Assert.Equal(10, sim.State.Hero.StackCount);
            Assert.Equal(2, sim.State.Pile["arrow"]);
            Assert.Equal("stack_full", sim.Apply(new HeroLoad(store.Id, "arrow")).Reason);
            Assert.True(sim.Check(new HeroUnload(sim.State.Hearthfire.Id)).Ok); // the fire takes anything into the pile
            Assert.True(sim.Apply(new HeroUnload(tower.Id)).Ok);
            G.Run(sim, 20 * 6);
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            Assert.Equal(10, sim.State.Buildings.Items[ts].StockTotal);
            Assert.Equal(0, sim.State.Hero.StackCount);
        }

        [Fact]
        public void Hero_dies_and_comes_back_at_the_fire()
        {
            var sim = G.New();
            sim.World.Units.TryResolve(sim.State.Hero.Id, out int us);
            sim.World.Units.hp[us] = 0;
            var ev = G.Run(sim, 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.HeroDied);
            Assert.Equal(HeroState.Dead, sim.State.Hero.State);
            Assert.Equal("hero_dead", sim.Apply(new HeroMove(new Vec2(1, 1))).Reason);
            ev = G.Run(sim, 20 * 20);
            Assert.Contains(ev, e => e.Type == (int)EventType.HeroRespawned);
            Assert.True(sim.State.Hero.Hp > 0);
        }

        [Fact]
        public void The_aura_speeds_up_towers_near_the_hero()
        {
            var sim = G.New();
            var near = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, -6), 0));
            G.Run(sim, 2);
            sim.World.Buildings.TryResolve(near.Id, out int s);
            // the content's own bonus (23 Nov: a tenth since aura-ten, half before), so the test holds on the live content too
            float bonus = sim.Content.Hero.AuraSpeedBonus;
            Assert.True(bonus > 0f);
            Assert.Equal(1f + bonus, sim.World.Buildings.Items[s].RateScale, 3);
            sim.Apply(new HeroMove(new Vec2(-15, -15)));
            G.Run(sim, 20 * 6);
            Assert.Equal(1f, sim.World.Buildings.Items[s].RateScale);
        }
    }

    public class SeasonTests
    {
        [Fact]
        public void Winter_freezes_the_lake_and_opens_a_shorter_road_from_the_east()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 0.5f; c.Calendar.DuskSeconds = 0.5f; c.Calendar.NightSeconds = 0.5f; c.NightCapSeconds = 0.5f; c.Waves.Nights.Clear(); });
            G.Run(sim, 2);
            int east = sim.World.Grid.CellOf(new Vec2(80, 0));
            int summer = sim.World.Flow.Distance[east];
            var ev = G.Run(sim, 6 * 30 + 10); // six days of 1.5 s each (summer, autumn), then into day seven: winter
            Assert.Contains(ev, e => e.Type == (int)EventType.SeasonChanged);
            Assert.Equal("winter", sim.State.Clock.Season);
            Assert.True(sim.State.LakesFrozen);
            G.Run(sim, 2);
            int winter = sim.World.Flow.Distance[east];
            Assert.True(winter < summer, $"winter road {winter} should be shorter than summer road {summer}");
        }

        [Fact]
        public void A_run_with_no_enemies_is_won_at_dawn_after_the_last_night()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 0.5f; c.Calendar.DuskSeconds = 0.5f; c.Calendar.NightSeconds = 0.5f; c.NightCapSeconds = 0.5f; c.Waves.Nights.Clear(); });
            var ev = G.Run(sim, 20 * 24);                                                             // twelve days of 1.5 s each (four seasons of three nights)
            Assert.Equal(Outcome.Won, sim.State.Outcome);
            Assert.Contains(ev, e => e.Type == (int)EventType.RunWon);
            Assert.Equal(12, sim.State.Clock.Day);
        }

        [Fact]
        public void An_undefended_fire_goes_out_and_the_run_is_lost()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 0.5f; c.Calendar.DuskSeconds = 0.5f; });
            sim.Apply(new HeroMove(new Vec2(-60, 60))); // out of the way: on his own he holds night one with the bow
            var ev = G.Run(sim, 20 * 120);
            Assert.Equal(Outcome.Lost, sim.State.Outcome);
            Assert.Contains(ev, e => e.Type == (int)EventType.HearthfireOut);
            Assert.False(sim.State.Hearthfire.Lit);
        }
    }

    [Xunit.Collection(Hollowtide.Sim.Tests.Alone.Name)] // counts its own thread's bytes: runs with nothing beside it
    public class DeterminismTests
    {
        static ulong Play(ulong seed)
        {
            var sim = G.New(seed, tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 5; c.Calendar.DuskSeconds = 1; c.Calendar.NightSeconds = 20; c.NightCapSeconds = 20; });
            sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-8, -2), 0));
            sim.Apply(new HeroGather(G.NodeId(sim, "woods_n")));
            G.Run(sim, 20 * 30);
            return sim.Hash();
        }

        [Fact]
        public void Same_seed_same_hash_different_seed_different_hash()
        {
            Assert.Equal(Play(5), Play(5));
            Assert.NotEqual(Play(5), Play(6));
        }

        [Fact]
        public void A_night_tick_allocates_nothing()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 1; c.Calendar.DuskSeconds = 1; c.Calendar.NightSeconds = 200; c.NightCapSeconds = 200; });
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-8, -2), 0));
            sim.World.AddToPile(sim.State.ItemIndex("arrow"), 10);
            G.Run(sim, 20 * 5); // into the night, waves started
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 400; i++) sim.Tick();
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(sim.State.Enemies.Count > 0);
            Assert.Equal(0, after - before);
        }
    }
}
