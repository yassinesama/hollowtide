#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 22 Nov (his design, docs/briefs/BRIEF-rules-bot.md): a bot made of rules that read the map and the waves, so it plays any map.
    /// Its numbers are dials in a plan file ("rules": {...}, bots/rules.json); at the start of each game the rules read the map (trees,
    /// roads, wall lines, the spots towers see the road from) and every wave of the game, and write the moves the plan bot then plays
    /// (PlanBot: paid moves, walks to build, feeds and mends). The search (plan-search) tunes the dials, never positions.
    ///   Economy   lumber camps on the richest stands of trees, some with a sawmill in front, all into the fire.
    ///   Defence   for each night, from exactly what it sends: how many towers (its strength), which kinds (each tower's own counters,
    ///             the "vs" of its row, archers weighed heavier), where (the most road in reach, overlapping), wall lines across the
    ///             road, extra wooden lines before a charger (the ox) comes.
    ///   Stone     from a night on: mines into masons into the fire, the wall lines to stone, the towers nearest them to stone.
    ///   Ammo      after stone: a combiner of wood and stone feeds the towers stone arrows (PlanBot's depot feeds them from the pile).
    ///   Hero      at night (Live): keeps his distance, focuses archers when any are near, else the boss; meets the boss at the last wall.
    /// Nothing here names a monster: a kind is read by its row (class, boss, charge).
    /// </summary>
    public static class RulesBot
    {
        public sealed class Dials
        {
            public int Camps = 6, TreesPerCamp = 4, Saws = 3, CampSpacing = 6;
            /// <summary>Camps made before the first tower (the rest after night 1's defence).</summary>
            public int EarlyCamps = 2;
            /// <summary>More camps after each night's defence (his "pump as much wood as it can, unless defence work has priority").</summary>
            public int CampsPerNight = 2;
            /// <summary>The share of a crowd's life given to the tower that aims at the thickest group (its row's "aim": "densest", the volley
            /// tower), placed by the walls where the crowd piles up.</summary>
            public float SplashShare = 0.4f;
            /// <summary>A camp stands at least this far from the road (the crowd and the archers break what is beside it).</summary>
            public float CampGap = 6;
            /// <summary>Towers for a night: Base plus PerK for every 1000 life the night sends (archers weighed by ArcherWeight).</summary>
            public float TowersBase = 2, TowersPerK = 0.5f, ArcherWeight = 3;
            /// <summary>The strength counts to this power (above 1: a strong night wants more than its share of towers, as the waves grow).</summary>
            public float TowersPower = 1f;
            /// <summary>A spot on high ground (it reaches further, and the low road is where flames pass) counts 1 plus this.</summary>
            public float HighWeight = 0f;
            /// <summary>How much a road point already in reach of a tower counts again for the next one (overlap), and the road nearest
            /// the walls (where monsters stop) against the rest.</summary>
            public float Overlap = 0.6f, WallWeight = 3;
            /// <summary>Road near the fire counts more (every monster of every rift passes there): 1 plus this times how near, at the fire.</summary>
            public float FireWeight = 2;
            /// <summary>A tower stands at least RoadGap metres from the road; the road counts within Reach metres of the fire.</summary>
            public float RoadGap = 3, Reach = 30;
            /// <summary>Nights ahead the defence is built for (0: the coming one).</summary>
            public int Lead = 0;
            /// <summary>1: extra arrow towers where they reach furthest up the road on archer nights (card archer-snipers); 0: the towers placed already serve.</summary>
            public int Snipers = 0;
            public int WallLines = 3, OxLayers = 2, WallFrom = 1;
            public int StoneFrom = 7, StoneMines = 2, StoneTowers = 4, Combiners = 1;
            public int GrowFrom = 1, Wait = 40, GrowWait = 40, Ahead = 4;
            /// <summary>The hero at night: his bow's reach, the distance he keeps, and how close to the last wall the boss comes before he meets it.</summary>
            public float HeroRange = 9, HeroKeep = 5, BossAtWall = 6;

            static readonly System.Reflection.FieldInfo[] Fields = typeof(Dials).GetFields().Where(f => f.FieldType == typeof(int) || f.FieldType == typeof(float)).ToArray();
            public JObject Json()
            {
                var o = new JObject();
                foreach (var f in Fields) o[Camel(f.Name)] = f.FieldType == typeof(int) ? new JValue((int)f.GetValue(this)!) : new JValue(Math.Round((float)f.GetValue(this)!, 3));
                return o;
            }
            public static Dials Parse(JObject? j)
            {
                var d = new Dials();
                if (j == null) return d;
                foreach (var f in Fields)
                    if (j[Camel(f.Name)] is JToken t) f.SetValue(d, f.FieldType == typeof(int) ? (object)(int)t : (float)t);
                return d;
            }
            public Dials Copy() => (Dials)MemberwiseClone();
            static string Camel(string s) => char.ToLowerInvariant(s[0]) + s.Substring(1);

            /// <summary>One dial a step up or down (the search's nudge), kept in its sensible range.</summary>
            public void Nudge(Random rnd)
            {
                var f = Fields[rnd.Next(Fields.Length)];
                int sign = rnd.Next(2) == 0 ? -1 : 1;
                if (f.FieldType == typeof(int))
                {
                    int v = (int)f.GetValue(this)! + sign * (f.Name is "Wait" or "GrowWait" ? 20 : 1);
                    f.SetValue(this, Math.Max(f.Name is "Lead" or "OxLayers" or "Saws" or "Combiners" or "StoneTowers" or "WallLines" ? 0 : 1, Math.Min(f.Name is "Wait" or "GrowWait" ? 240 : 16, v)));
                }
                else
                {
                    float v = (float)f.GetValue(this)!;
                    if (v < 0.05f && sign > 0) { f.SetValue(this, 0.1f + 0.3f * (float)rnd.NextDouble()); return; }   // a dial at 0 can still rise
                    f.SetValue(this, Math.Max(0f, v * (1 + sign * (0.1f + 0.3f * (float)rnd.NextDouble()))));
                }
            }
        }

        /// <summary>What a map offers, read once per map on a throwaway game (free pile, the fire at level 3: a lookup, never the played game).</summary>
        sealed class MapRead
        {
            public PlanSearch.Spots Spots = null!;
            public Vec2 Fire;
            public List<Vec2> Road = new List<Vec2>(), Woods = new List<Vec2>();
            /// <summary>Tower kind: for each tower spot, the road points it reaches and sees.</summary>
            public Dictionary<string, List<(Vec2 at, int[] covers, float gap)>> Cover = new Dictionary<string, List<(Vec2, int[], float)>>();
            /// <summary>Tower spots on high ground (the rules' HighestReach is longer there).</summary>
            public HashSet<(float, float)> High = new HashSet<(float, float)>();
            public float CampRadius;
            /// <summary>An archer's shot (SenseRules.ArcherReach): a camp further than this from the road is safe (his rule "safe").</summary>
            public float Reach;
        }

        static readonly ConcurrentDictionary<string, Lazy<MapRead>> Maps = new ConcurrentDictionary<string, Lazy<MapRead>>();

        static MapRead Read(string contentDir, ContentSet set, string mapName)
        {
            var mapFile = Path.Combine(contentDir, "maps", mapName + ".json");
            var sim = Sim.Create(MapData.FromFile(mapFile), set, 1);
            sim.Apply(new DebugBuildRadius(0));
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) sim.Apply(new DebugGive(item, 100000));
            sim.Apply(new DebugSetCoreLevel(3));
            for (int i = 0; i < 40; i++) sim.Tick();   // the roads are traced on the first ticks
            var st = sim.State; var T = sim.Content.Tables;
            var m = new MapRead { Spots = PlanSearch.Spots.Find(contentDir, mapName), Fire = st.Hearthfire.Pos, CampRadius = T.Buildings[T.FindBuilding("lumber_camp")].WorkRadius, Reach = SenseRules.ArcherReach(sim) };
            for (int i = 0; i < st.Nodes.High; i++)
                if (st.Nodes.IsAlive(i) && st.Nodes.Items[i].Kind >= 0 && st.Nodes.Items[i].Remaining >= 1 && st.NodeKindName(st.Nodes.Items[i].Kind) == "woods") m.Woods.Add(st.Nodes.Items[i].Pos);
            var live = SenseRules.LiveRifts(sim, mapFile);
            var seen = new HashSet<(int, int)>();
            foreach (var r in st.EnemyRoad)
            {
                if (live != null && !live.Contains(r.RiftId)) continue;
                for (int i = 1; i < r.Points.Count; i++)   // one point a metre along the road
                {
                    var a = r.Points[i - 1]; var b = r.Points[i];
                    int n = Math.Max(1, (int)Vec2.Dist(a, b));
                    for (int k = 0; k < n; k++)
                    {
                        var p = a + (b - a) * (k / (float)n);
                        if (Vec2.Dist(p, m.Fire) > 34 || !seen.Add(((int)Math.Round(p.x), (int)Math.Round(p.y)))) continue;
                        m.Road.Add(p);
                    }
                }
            }
            foreach (var kind in TowerKinds(sim))
            {
                int k = T.FindBuilding(kind);
                var spots = kind == "catapult" ? m.Spots.Catapults : m.Spots.Towers;
                var list = new List<(Vec2, int[], float)>();
                foreach (var at in spots)
                {
                    var probe = new Building { Kind = k, Pos = at };
                    float reach = sim.World.TowerReach(probe), min = T.Buildings[k].MinRange;
                    var cov = new List<int>(); float gap = float.MaxValue;
                    for (int i = 0; i < m.Road.Count; i++)
                    {
                        float d = Vec2.Dist(m.Road[i], at);
                        gap = Math.Min(gap, d);
                        if (d >= min && d <= sim.World.ReachAt(probe, reach, m.Road[i]) && sim.World.InSightAt(probe, m.Road[i])) cov.Add(i);
                    }
                    if (cov.Count > 0) list.Add((at, cov.ToArray(), gap));
                    if (sim.World.HighestReach(probe, reach) > reach) m.High.Add((at.x, at.y));
                }
                m.Cover[kind] = list;
            }
            return m;
        }

        /// <summary>The tower kinds the rules may use: towers paid with what the economy makes (wood, planks, stone blocks).</summary>
        static IEnumerable<string> TowerKinds(Sim sim)
        {
            var T = sim.Content.Tables;
            var made = new HashSet<int> { sim.State.ItemIndex("wood"), sim.State.ItemIndex("plank"), sim.State.ItemIndex("block") };
            for (int k = 0; k < T.Buildings.Count; k++)
            {
                var b = T.Buildings[k];
                if (b.Role != BuildingRole.Tower || b.Retired || b.Level > 2 || b.Cost.Items.Any(i => !made.Contains(i))) continue;
                yield return b.Name;
            }
        }

        /// <summary>One night's threat, read from the waves before the game starts.</summary>
        sealed class Night
        {
            public int N;
            public float Life;
            public readonly Dictionary<int, float> ByClass = new Dictionary<int, float>();
            public bool Charger, Boss;
            /// <summary>How many monsters that shoot it sends (the rules' own "ranged" focus).</summary>
            public int Archers;
        }

        static List<Night> Waves(Sim sim, int nights, float archerWeight)
        {
            var T = sim.Content.Tables; var list = new List<Night>();
            int archer = T.EnemyClasses.IndexOf("archer");
            for (int n = 1; n <= nights; n++)
            {
                var night = new Night { N = n };
                var rows = sim.ComingWave(n, out int boss).Select(r => (r.Enemy, r.Count)).ToList();
                if (boss >= 0) rows.Add((boss, 1));
                foreach (var (e, count) in rows)
                {
                    if (e < 0 || count <= 0) continue;
                    var k = (GameEnemyKind)T.Enemies[e];
                    float life = k.Hp * count * (k.Class == archer ? archerWeight : 1);
                    night.Life += life;
                    night.ByClass[k.Class] = night.ByClass.GetValueOrDefault(k.Class) + life;
                    if (k.ChargeWithin > 0 && k.ChargeDamage > 0) night.Charger = true;
                    if (k.Boss) night.Boss = true;
                    if (sim.World.FocusMatches(World.FocusRanged, e)) night.Archers += count;
                }
                list.Add(night);
            }
            return list;
        }

        /// <summary>The plan a rules plan plays on this map and seed: its dials read the map and the waves into moves.</summary>
        public static PlanBot.Plan Expand(string contentDir, ContentSet set, string mapName, ulong seed, int nights, PlanBot.Plan rules)
        {
            var d = Dials.Parse(rules.Rules);
            var map = Maps.GetOrAdd(contentDir + "|" + mapName, _ => new Lazy<MapRead>(() => Read(contentDir, set, mapName))).Value;
            var probe = Sim.Create(MapData.FromFile(Path.Combine(contentDir, "maps", mapName + ".json")), set, seed);
            // 22 Nov (his rule "stone", SenseRules): the walls and towers go stone the day before the first night a monster that burns wood comes
            d.StoneFrom = Math.Min(d.StoneFrom, SenseRules.BurnNight(probe) - 1);
            var w = new Writer(probe, map, d);
            w.Write(Waves(probe, nights, d.ArcherWeight));
            var p = rules.Copy();
            p.Moves = w.Moves; p.GrowFrom = d.GrowFrom; p.Wait = d.Wait; p.GrowWait = d.GrowWait; p.Ahead = d.Ahead; p.Smart = true;
            return p;
        }

        /// <summary>Writes the moves, night by night, in the order a player would make them.</summary>
        sealed class Writer
        {
            readonly Sim sim; readonly MapRead map; readonly Dials d;
            Tables T => sim.Content.Tables;
            public readonly List<PlanBot.Move> Moves = new List<PlanBot.Move>();
            readonly List<Vec2> used = new List<Vec2>();
            readonly List<(string id, string kind, Vec2 at)> towers = new List<(string, string, Vec2)>();
            readonly List<(Vec2 a, Vec2 b)> walls = new List<(Vec2, Vec2)>();
            readonly int[] covered;
            int n;
            public Writer(Sim sim, MapRead map, Dials d) { this.sim = sim; this.map = map; this.d = d; covered = new int[map.Road.Count]; }

            string Id(string p) => p + (n++);
            void Build(string id, string kind, Vec2 at) { Moves.Add(new PlanBot.Move { Do = "build", Id = id, Kind = kind, At = at }); used.Add(at); if (kind == "lumber_camp") campsAt.Add(at); }
            readonly List<Vec2> campsAt = new List<Vec2>();
            /// <summary>His grove rule (22 Nov): a camp here would have this many trees of its own among the camps planned (and these).</summary>
            float Share(Vec2 at, IEnumerable<Vec2>? more = null) => SenseRules.GroveShare(at, map.Woods, campsAt.Concat(more ?? Enumerable.Empty<Vec2>()).Where(c => Vec2.Dist(c, at) > 0.5f).ToList(), map.CampRadius);
            bool Rich(Vec2 at, IEnumerable<Vec2>? more = null) => Share(at, more) >= SenseRules.TreesPerCamp - 0.01f;
            void Link(string a, string b) => Moves.Add(new PlanBot.Move { Do = "link", From = a, To = b });
            bool Free(Vec2 at, float r) => used.All(u => Vec2.Dist(u, at) >= r);
            int Trees(Vec2 at) => map.Woods.Count(t => Vec2.Dist(t, at) <= map.CampRadius);
            bool OffRoad(Vec2 at) => map.Road.All(r => Vec2.Dist(r, at) >= d.CampGap);
            // 22 Nov (his rule "safe"): a camp out of an archer's shot of every road point near the base comes first; only then the others
            // (the check's own measure: a safe spot counts when it has 3 trees or more, so a bare safe spot does not beat a rich one)
            int Exposed(Vec2 at) => Trees(at) >= 3 && map.Road.All(r => Vec2.Dist(r, at) > map.Reach) ? 0 : 1;

            public void Write(List<Night> nights)
            {
                // Economy: the richest stands of trees, nearest the fire first; every other one (up to Saws) with a sawmill in front.
                var camps = new List<Vec2>();
                int total = d.Camps + d.CampsPerNight * nights.Count;
                foreach (var at in map.Spots.Camps.Select(c => (c, t: Trees(c))).Where(x => x.t >= d.TreesPerCamp && OffRoad(x.c)).OrderBy(x => Exposed(x.c)).ThenByDescending(x => x.t).ThenBy(x => Vec2.Dist(x.c, map.Fire)).Select(x => x.c))
                {
                    if (camps.Count >= total) break;
                    if (camps.All(c => Vec2.Dist(c, at) >= d.CampSpacing) && Rich(at, camps)) camps.Add(at);
                }
                var later = camps.Skip(d.Camps).ToList();   // the richest first, then nearest the fire
                camps = camps.Take(d.Camps).OrderBy(c => Vec2.Dist(c, map.Fire)).ToList();
                int saws = 0;
                void Camp(Vec2 at)
                {
                    var c = Id("camp"); Build(c, "lumber_camp", at);
                    var mill = saws < d.Saws ? map.Spots.Mills.Where(m => Vec2.Dist(m, at) <= 7 && Vec2.Dist(m, map.Fire) < Vec2.Dist(at, map.Fire) && Free(m, 3)).OrderBy(m => Vec2.Dist(m, at)).Cast<Vec2?>().FirstOrDefault() : null;
                    if (mill is Vec2 mv) { saws++; var s = Id("saw"); Build(s, "sawmill", mv); Link(c, s); Link(s, "fire"); }
                    else Link(c, "fire");
                }
                int early = Math.Min(d.EarlyCamps, camps.Count);
                for (int i = 0; i < early; i++) Camp(camps[i]);
                foreach (var night in nights)
                {
                    int ahead = Math.Min(nights.Count, night.N + d.Lead);
                    var want = nights.Where(x => x.N >= night.N && x.N <= ahead).ToList();
                    if (night.N >= d.StoneFrom - 1 && night.N == d.StoneFrom - 1) Stone();
                    Defend(want, night.N);
                    if (night.N == 1) for (int i = early; i < camps.Count; i++) Camp(camps[i]);
                    for (int i = 0; i < d.CampsPerNight && later.Count > 0; i++) { Camp(later[0]); later.RemoveAt(0); }
                    if (night.N == d.StoneFrom) StoneUp();
                }
            }

            /// <summary>Towers up to what the nights ahead need, the kinds by their counters; walls once the towers stand.</summary>
            void Defend(List<Night> ahead, int n)
            {
                var classes = new Dictionary<int, float>();
                foreach (var night in ahead) foreach (var kv in night.ByClass) classes[kv.Key] = Math.Max(classes.GetValueOrDefault(kv.Key), kv.Value);
                float life = ahead.Max(x => x.Life);
                int target = (int)Math.Ceiling(d.TowersBase + d.TowersPerK * Math.Pow(life / 1000f, d.TowersPower));
                // each class to the kind that hurts it most (its row's "vs"); a kind's share is the life it answers
                var kinds = map.Cover.Keys.Where(k => map.Cover[k].Count > 0 && (T.Buildings[T.FindBuilding(k)].Level <= 1 || n >= d.StoneFrom)).ToList();
                if (kinds.Count == 0) return;
                var share = kinds.ToDictionary(k => k, _ => 0f);
                var splash = kinds.FirstOrDefault(k => T.Buildings[T.FindBuilding(k)].AimDensest);
                foreach (var kv in classes.ToList())
                {
                    // a class only one kind hurts well (shields, giants) counts for more: its best "vs" over the kinds' mean
                    float mean = kinds.Average(k => Vs(k, kv.Key));
                    classes[kv.Key] = kv.Value * Math.Max(1f, kinds.Max(k => Vs(k, kv.Key)) / Math.Max(0.05f, mean));
                }
                foreach (var kv in classes)
                {
                    var best = kinds.OrderByDescending(k => Worth(k, kv.Key)).First();
                    float toSplash = splash != null && splash != best && Vs(splash, kv.Key) > 1 ? kv.Value * Math.Min(1, d.SplashShare) : 0;
                    share[best] += kv.Value - toSplash;
                    if (splash != null) share[splash] += toSplash;
                }
                if (Debug) Console.Error.WriteLine($"rules night {n}: life {life:0}, towers {target}, shares " + string.Join(", ", share.Select(kv => $"{kv.Key} {kv.Value:0}")));
                float all = Math.Max(1f, share.Values.Sum());
                while (towers.Count < target)
                {
                    // the kind furthest under its share
                    var kind = kinds.OrderByDescending(k => share[k] / all * (towers.Count + 1) - towers.Count(t => t.kind == k)).First();
                    if (!PlaceTower(kind)) { kinds.Remove(kind); if (kinds.Count == 0) break; }
                }
                // his "for archer just have more of the arrow turret ahead to snipe them with the focus on archer" (22 Nov, card
                // archer-snipers; SenseRules "snipe"): extra arrow towers where they reach furthest up the road, the plan bot aims them at archers
                int archers = ahead.Max(x => x.Archers);
                int snipersWanted = archers == 0 ? 0 : Math.Min(SenseRules.SnipersAtMost, SenseRules.SnipersAtLeast + archers / SenseRules.ArchersPerSniper);
                while (d.Snipers > 0 && snipers < snipersWanted && map.Cover.ContainsKey(Sniper) && PlaceTower(Sniper, ahead: true)) snipers++;
                // wall lines across the road where the towers reach most (the crowd stops there), from WallFrom on; more before a charger
                int lines = n >= d.WallFrom ? d.WallLines + (ahead.Any(x => x.Charger) ? d.OxLayers : 0) : 0;
                foreach (var w in map.Spots.RoadWalls.OrderByDescending(WallCover))
                {
                    if (walls.Count >= lines) break;
                    if (walls.Any(x => Vec2.Dist((x.a + x.b) * 0.5f, (w.a + w.b) * 0.5f) < 2.5f)) continue;
                    walls.Add(w);
                    Moves.Add(new PlanBot.Move { Do = "wall", Kind = "palisade", A = w.a, B = w.b });
                }
            }

            /// <summary>What a kind is worth against a class: its "vs" times its reach, for what it costs (in wood; a plank is three, a block six).</summary>
            float Worth(string kind, int cls)
            {
                var b = T.Buildings[T.FindBuilding(kind)];
                float cost = 0;
                for (int i = 0; i < b.Cost.Items.Length; i++) { var it = sim.State.ItemName(b.Cost.Items[i]); cost += b.Cost.Counts[i] * (it == "plank" ? 3 : it == "block" ? 6 : 1); }
                return Vs(kind, cls) * b.Range / Math.Max(1f, cost);
            }
            static readonly bool Debug = Environment.GetEnvironmentVariable("RULES_DEBUG") == "1";

            float Vs(string kind, int cls)
            {
                var b = (GameBuildingKind)T.Buildings[T.FindBuilding(kind)];
                return b.Vs != null && cls >= 0 && cls < b.Vs.Length ? b.Vs[cls] : 1f;
            }

            /// <summary>How much of the road beside a wall line the towers placed so far reach.</summary>
            float WallCover((Vec2 a, Vec2 b) w)
            {
                var mid = (w.a + w.b) * 0.5f; float s = 0;
                for (int i = 0; i < map.Road.Count; i++) if (Vec2.Dist(map.Road[i], mid) <= 4) s += covered[i];
                return s - Vec2.Dist(mid, map.Fire) * 0.01f;
            }

            /// <summary>The free spot that reaches the most road (points others reach count Overlap more each; the road beside the walls
            /// WallWeight times), RoadGap metres or more off the road; a camp of its own on the nearest trees, belted to it.</summary>
            const string Sniper = "arrow_tower";
            int snipers;

            /// <summary>ahead (a sniper): the free spot that reaches the road furthest from the fire instead (then the most road).</summary>
            bool PlaceTower(string kind, bool ahead = false)
            {
                (Vec2 at, int[] covers, float gap)? best = null; float bs = 0;
                var wallMids = walls.Select(w => (w.a + w.b) * 0.5f).ToList();
                foreach (var c in map.Cover[kind])
                {
                    if (c.gap < d.RoadGap || !Free(c.at, 3) || Vec2.Dist(c.at, map.Fire) > d.Reach) continue;
                    float s = 0;
                    foreach (int i in c.covers)
                        s += (1 + d.Overlap * covered[i]) * (wallMids.Any(m => Vec2.Dist(m, map.Road[i]) <= 5) ? d.WallWeight : 1)
                             * (1 + d.FireWeight * Math.Max(0, 1 - Vec2.Dist(map.Road[i], map.Fire) / d.Reach));
                    if (map.High.Contains((c.at.x, c.at.y))) s *= 1 + d.HighWeight;
                    if (ahead) s = c.covers.Max(i => Vec2.Dist(map.Road[i], map.Fire)) * 1000 + c.covers.Length;
                    if (s > bs) { bs = s; best = c; }
                }
                if (best is not { } b) return false;
                foreach (int i in b.covers) covered[i]++;
                var t = Id("tower");
                var camp = map.Spots.Camps.Where(c => Vec2.Dist(c, b.at) <= 12 && Free(c, 3) && Rich(c) && OffRoad(c)).OrderBy(c => Exposed(c)).ThenBy(c => Vec2.Dist(c, b.at)).Cast<Vec2?>().FirstOrDefault();
                if (camp is Vec2 cv) { var c = Id("camp"); Build(c, "lumber_camp", cv); Build(t, kind, b.at); Link(c, t); }
                else Build(t, kind, b.at);
                towers.Add((t, kind, b.at));
                return true;
            }

            /// <summary>Stone: mines on the quarry into masons into the fire (blocks), the fire grown for them.</summary>
            void Stone()
            {
                Moves.Add(new PlanBot.Move { Do = "grow" });
                var mines = map.Spots.Mines.OrderBy(m => Vec2.Dist(m, map.Fire)).ToList();
                for (int i = 0, made = 0; i < mines.Count && made < d.StoneMines; i++)
                {
                    if (!Free(mines[i], 4)) continue;
                    var mason = map.Spots.Mills.Where(m => Vec2.Dist(m, mines[i]) <= 7 && Free(m, 3)).OrderBy(m => Vec2.Dist(m, map.Fire)).Cast<Vec2?>().FirstOrDefault();
                    if (mason is not Vec2 mv) continue;
                    var mi = Id("mine"); var ma = Id("mason");
                    Build(mi, "mine", mines[i]); Build(ma, "mason", mv); Link(mi, ma); Link(ma, "fire");
                    made++;
                }
            }

            /// <summary>The wall lines to stone, then the towers nearest them up a tier; then stone arrows from a combiner.</summary>
            void StoneUp()
            {
                foreach (var k in new[] { "plank", "stone" })   // a wall goes up one step at a time
                    foreach (var w in walls) Moves.Add(new PlanBot.Move { Do = "wall", Kind = k, A = w.a, B = w.b });
                var mids = walls.Select(w => (w.a + w.b) * 0.5f).ToList();
                foreach (var t in towers.OrderBy(t => mids.Count == 0 ? Vec2.Dist(t.at, map.Fire) : mids.Min(m => Vec2.Dist(m, t.at))).Take(Math.Max(d.StoneTowers, (towers.Count + 1) / 2)))   // his rule "stone": half the towers at least
                    Moves.Add(new PlanBot.Move { Do = "upgrade", From = t.id });
                for (int k = 0; k < d.Combiners && k < towers.Count; k++) Combiner(towers[k]);
            }

            /// <summary>A camp and a mine into a combiner beside a tower, the combiner into that tower (stone arrows, three for two wood and a stone).</summary>
            void Combiner((string id, string kind, Vec2 at) tower)
            {
                var at = map.Spots.Mills.Where(m => Vec2.Dist(m, tower.at) <= 8 && Free(m, 3)).OrderBy(m => Vec2.Dist(m, tower.at)).Cast<Vec2?>().FirstOrDefault();
                var mine = map.Spots.Mines.Where(m => Free(m, 4)).OrderBy(m => Vec2.Dist(m, tower.at)).Cast<Vec2?>().FirstOrDefault();
                var camp = map.Spots.Camps.Where(c => Free(c, 3) && Rich(c)).OrderBy(c => Vec2.Dist(c, tower.at)).Cast<Vec2?>().FirstOrDefault();
                if (at is not Vec2 a || mine is not Vec2 mi || camp is not Vec2 ca) return;
                var co = Id("comb"); var c = Id("camp"); var m = Id("mine");
                Build(c, "lumber_camp", ca); Build(m, "mine", mi); Build(co, "combiner", a);
                Link(c, co); Link(m, co); Link(co, tower.id);
            }
        }

        /// <summary>
        /// The hero at night, by his rules: stays at bow range from the monsters but keeps his distance; focuses archers when any are in
        /// reach, else the boss. When the boss is within BossAtWall metres of the innermost wall he meets it with the sword until his life is
        /// low, then goes back to his bow at a distance.
        /// </summary>
        public sealed class Live
        {
            readonly Sim sim; readonly Dials d; readonly List<string> log;
            int lastTarget; bool melee;
            public Live(Sim sim, PlanBot.Plan plan, List<string> log) { this.sim = sim; d = Dials.Parse(plan.Rules); this.log = log; }

            public void Step()
            {
                var st = sim.State;
                if (sim.TickCount % SimTime.TicksPerSecond != 0 || st.Clock.Phase != Phase.Night || st.Hero.Hp <= 0 || st.BuildQueue.Count > 0) { if (st.Clock.Phase != Phase.Night) { lastTarget = 0; melee = false; } return; }
                var T = sim.Content.Tables; var h = st.Hero; var E = st.Enemies;
                int archer = T.EnemyClasses.IndexOf("archer");
                int target = 0, boss = 0; float td = float.MaxValue, nearest = float.MaxValue; Vec2 near = default, bossAt = default;
                for (int s = 0; s < E.High; s++)
                {
                    if (!E.IsAlive(s)) continue;
                    var at = new Vec2(E.X[s], E.Y[s]);
                    var k = (GameEnemyKind)T.Enemies[E.Kind[s]];
                    float dist = Vec2.Dist(at, h.Pos);
                    if (dist < nearest) { nearest = dist; near = at; }
                    if (k.Boss) { boss = E.IdOf(s); bossAt = at; }
                    if (k.Class == archer && dist <= d.HeroRange * 1.5f && dist < td) { td = dist; target = E.IdOf(s); }
                }
                if (target == 0) target = boss;
                // the boss at the last wall: he comes in with the sword, and goes back to his bow before his life runs out
                float lastWall = boss != 0 ? InnerWallGap(bossAt) : float.MaxValue;
                bool meet = boss != 0 && lastWall <= d.BossAtWall && h.Hp > h.MaxHp * 0.4f;
                if (meet != melee)
                {
                    melee = meet;
                    if (h.Weapon != (meet ? Weapon.Sword : Weapon.Bow)) sim.Apply(new HeroToggleWeapon());
                    log.Add($"day {st.Clock.Day} t={st.Clock.Tick / 20}s rules hero: {(meet ? "meets the boss at the last wall with the sword" : "back to the bow")}");
                    if (meet) { sim.Apply(new AttackTarget(new List<int> { h.Id }, boss)); lastTarget = boss; return; }
                }
                if (melee) return;
                if (h.Weapon != Weapon.Bow) sim.Apply(new HeroToggleWeapon());
                // too close: a step back toward the fire
                if (nearest < d.HeroKeep)
                {
                    var away = h.Pos - near; float len = Math.Max(0.1f, Vec2.Dist(h.Pos, near));
                    var to = h.Pos + away * (3f / len);
                    if (Vec2.Dist(to, st.Hearthfire.Pos) > 14) to = h.Pos + (st.Hearthfire.Pos - h.Pos) * 0.3f;
                    if (sim.Apply(new HeroMove(to)).Ok) lastTarget = 0;
                    return;
                }
                if (target != 0 && target != lastTarget && sim.Apply(new AttackTarget(new List<int> { h.Id }, target)).Ok) lastTarget = target;
            }

            /// <summary>Metres from a point to the nearest wall piece standing.</summary>
            float InnerWallGap(Vec2 at)
            {
                var w = sim.World; float best = float.MaxValue;
                for (int s = 0; s < w.Walls.High; s++)
                    if (w.Walls.IsAlive(s)) best = Math.Min(best, Vec2.Dist((w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f, at));
                return best;
            }
        }
    }
}
