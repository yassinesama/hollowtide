using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (design's queue, his building and tower behaviour matrix, a test table only): one row per building kind in content, each column
    /// a behaviour that fails loudly. One line per kind that misses anything, then the test fails naming them all.
    /// </summary>
    public class BuildingMatrixTests
    {
        readonly ITestOutputHelper output;
        public BuildingMatrixTests(ITestOutputHelper output) { this.output = output; }

        internal static Hollowtide.Game.Sim New(MapData map = null)
        {
            var o = TestGame.Options(so => { so.StartLevel = 99; so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; });
            var sim = Hollowtide.Game.Sim.Create(map ?? G.Map(), G.Content(), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            return sim;
        }

        internal static IEnumerable<BuildingKind> Kinds(Hollowtide.Game.Sim sim)
            => sim.Content.Tables.Buildings.Where(k => !k.Retired && k.Name != "hearthfire" && k.Removable);

        internal static void EmptyPile(Hollowtide.Game.Sim sim)
        {
            for (int i = 0; i < sim.Content.Tables.Items.Count; i++) { int n = sim.World.PileOf(i); if (n > 0) sim.World.AddToPile(i, -n); }
        }

        internal static void GivePrice(Hollowtide.Game.Sim sim, Cost c)
        {
            for (int i = 0; c != null && i < c.Items.Length; i++) sim.World.AddToPile(c.Items[i], (int)Math.Ceiling(c.Counts[i]));
        }

        /// <summary>A place the kind can stand: beside a node it works for an extractor, else a ring round the fire. The first Check that passes.</summary>
        internal static Vec2? Spot(Hollowtide.Game.Sim sim, BuildingKind k, int rotation, out string why)
        {
            why = "no spot";
            var cands = new List<Vec2>();
            var h = sim.State.Hearthfire.Pos;
            int tiles = (int)Math.Round(k.Size);
            if (k.Role == BuildingRole.Extractor)
            {
                foreach (var n in sim.Map.Nodes)
                {
                    int nk = sim.Content.Tables.NodeKinds.Find(n.Kind);
                    if (nk < 0 || !k.Works(nk)) continue;
                    for (float r = 2f; r <= 6f; r += 1f)
                        for (int a = 0; a < 12; a++) cands.Add(n.Pos + new Vec2((float)Math.Cos(a * Math.PI / 6) * r, (float)Math.Sin(a * Math.PI / 6) * r));
                }
            }
            else if (k.Role == BuildingRole.Unloader)
            {
                for (float r = 3f; r <= 6f; r += 0.5f)
                    for (int a = 0; a < 32; a++) cands.Add(h + new Vec2((float)Math.Cos(a * Math.PI / 16) * r, (float)Math.Sin(a * Math.PI / 16) * r));   // touching the fire, a store
            }
            else
                for (float r = 9f; r <= 30f; r += 2f)
                    for (int a = 0; a < 16; a++) cands.Add(h + new Vec2((float)Math.Cos(a * Math.PI / 8) * r, (float)Math.Sin(a * Math.PI / 8) * r));
            foreach (var c in cands)
            {
                var at = tiles > 1 ? sim.SnapBuilding(c, tiles) : sim.World.Grid.CellCentre(sim.World.Grid.CellOf(c));
                var r = sim.Check(new PlaceBuilding(k.Name, at, rotation) { ByPlayer = true });
                if (r.Ok) return at;
                if (r.Reason != null && !r.Reason.StartsWith("not_enough_")) why = r.Reason;
                else if (r.Reason != null) { why = r.Reason; return null; }
            }
            return null;
        }

        internal static ref Building B(Hollowtide.Game.Sim sim, int id) { sim.World.Buildings.TryResolve(id, out int s); return ref sim.World.Buildings.items[s]; }

        internal static bool Finish(Hollowtide.Game.Sim sim, int id, int seconds = 90)
        {
            for (int t = 0; t < 20 * seconds; t++)
            {
                if (!sim.World.Buildings.TryResolve(id, out int s)) return false;
                if (!sim.World.Buildings.items[s].Rising && !sim.World.OnSite(id)) return true;
                sim.Tick();
            }
            return false;
        }

        /// <summary>An item no recipe, feed or sink of this kind takes (not junk), or -1.</summary>
        static int Unrelated(Hollowtide.Game.Sim sim, BuildingKind k)
        {
            var t = sim.Content.Tables;
            for (int i = 0; i < t.Items.Count; i++)
            {
                if (sim.Hooks.IsJunk(sim.World, i) || i == sim.World.WoodItem) continue;
                if (k.Role == BuildingRole.Tower && k.FeedByItem[i] != null) continue;
                if ((k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Barracks) && k.Recipes.Any(r => r.Uses(i))) continue;
                if (k.Role == BuildingRole.Sink && k.Accepts.Contains(i)) continue;
                return i;
            }
            return -1;
        }

        [Fact, Trait("speed", "slow")]
        public void Every_building_kind_does_what_its_row_says()
        {
            var lines = new List<string>();
            var names = Kinds(New()).Select(k => k.Name).ToList();
            foreach (var name in names)
            {
                var miss = Row(name);
                string line = $"{name}: " + (miss.Count == 0 ? "ok" : string.Join("; ", miss));
                output.WriteLine(line);
                if (miss.Count > 0) lines.Add(line);
            }
            Assert.True(lines.Count == 0, $"{lines.Count} kinds miss something:\n" + string.Join("\n", lines));
        }

        /// <summary>A new game where this kind can stand, and its row. 27 Nov, FTT-313: a gather building whose node kind the first map does not
        /// have (the fishing machine's pond is on the abbey only) is tried on the abbey, which has every node kind.</summary>
        internal static Hollowtide.Game.Sim NewFor(string name, out BuildingKind k)
        {
            var sim = New();
            var t = sim.Content.Tables;
            k = t.Buildings[t.FindBuilding(name)];
            var kk = k;
            if (k.Role == BuildingRole.Extractor && !sim.Map.Nodes.Any(n => { int nk = t.NodeKinds.Find(n.Kind); return nk >= 0 && kk.Works(nk); }))
            {
                sim = New(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")));
                k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(name)];
            }
            return sim;
        }

        List<string> Row(string name)
        {
            var miss = new List<string>();
            var sim = NewFor(name, out var k);
            var t = sim.Content.Tables;
            // 1. placed from an empty pile plus its price, which it takes exactly
            EmptyPile(sim);
            GivePrice(sim, k.Cost);
            var at = Spot(sim, k, 0, out string why);
            if (at == null) { miss.Add($"cannot be placed ({why})"); return miss; }
            var placed = sim.Apply(new PlaceBuilding(name, at.Value, 0) { ByPlayer = true });
            if (!placed.Ok) { miss.Add($"cannot be placed ({placed.Reason})"); return miss; }
            int id = placed.Id;
            for (int i = 0; k.Cost != null && i < k.Cost.Items.Length; i++)
                if (sim.World.PileOf(k.Cost.Items[i]) != 0) miss.Add($"price not taken exactly ({t.Items[k.Cost.Items[i]]} left {sim.World.PileOf(k.Cost.Items[i])})");
            if (!Finish(sim, id)) { miss.Add("never finished building"); return miss; }
            for (int i = 0; i < t.Items.Count; i++) sim.World.AddToPile(i, 2000);   // from here on, plenty

            // 2. takes each input it lists and refuses others
            int other = Unrelated(sim, k);
            {
                ref Building b = ref B(sim, id);
                var ins = new List<int>();
                if (k.Role == BuildingRole.Tower) for (int i = 0; i < k.FeedByItem.Length; i++) { if (k.FeedByItem[i] != null && sim.World.ItemOpen(i)) ins.Add(i); }
                if (k.Role == BuildingRole.Refiner) foreach (var r in k.Recipes) foreach (int i in r.In) ins.Add(i);
                if (k.Role == BuildingRole.Sink) ins.AddRange(k.Accepts);
                foreach (int i in ins.Distinct()) if (!sim.World.Accepts(b, i)) miss.Add($"refuses its input {t.Items[i]}");
                bool takesAny = k.Role == BuildingRole.Tower || k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Barracks || k.Role == BuildingRole.Sink;
                if (takesAny && other >= 0 && sim.World.Accepts(b, other)) miss.Add($"takes {t.Items[other]}, which it does not list");
            }

            // 3. idle with a reason: a new one with nothing to do names why
            if (k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Tower)
            {
                G.Run(sim, 20 * 2);
                var s = Snap(sim);
                int bi = Array.IndexOf(s.BuildingId, id, 0, s.BuildingCount);
                if (bi < 0) miss.Add("not in the snapshot");
                else if (s.BuildingIdle[bi] == 0) miss.Add("idle with no reason shown");
            }

            // 4. a refiner makes what its recipe says at its rate, stops when full, resumes when a belt takes it, out of each out side
            if (k.Role == BuildingRole.Refiner && k.Recipes.Length > 0) Refines(sim, k, id, miss);

            // 5. a tower takes every ammo it lists and hurts each class it should
            if (k.Role == BuildingRole.Tower) Shoots(sim, k, id, miss);

            // 6. upgrade, repair, rebuild
            // Its ladder, step by step, up to and with the stone step (iron needs a later fire level than this scene has).
            if (k.Tiers != null)
                for (int ti = 0; ti < k.Tiers.Length && k.Tiers[ti].Material <= Materials.Stone; ti++)
                {
                    var up = sim.Apply(new UpgradeBuilding(id));
                    if (!up.Ok || sim.World.TierCount(id) != ti + 1) { miss.Add($"the {k.Tiers[ti].Name} step of its ladder failed ({up.Reason})"); break; }
                    if (k.Tiers[ti].Material > 0) { Finish(sim, id, 60); if (B(sim, id).Material < 1) miss.Add("stone upgrade never landed"); }
                }
            {
                float max = B(sim, id).MaxHp;
                sim.Apply(new DebugHit(id, max * 0.5f));
                G.Run(sim, 2);
                var rep = sim.Apply(new RepairBuilding(id));
                if (!rep.Ok) miss.Add($"repair refused ({rep.Reason})");
                else
                {
                    for (int i = 0; i < 20 * 60 && B(sim, id).Hp < max - 0.5f; i++) sim.Tick();
                    if (B(sim, id).Hp < max - 0.5f) miss.Add($"repair never finished ({B(sim, id).Hp:0}/{max:0})");
                }
                sim.Apply(new DebugHit(id, max * 2f));
                G.Run(sim, 5);
                if (!sim.World.Buildings.TryResolve(id, out int ws) || !sim.World.Buildings.items[ws].Wrecked) miss.Add("not a ruin after losing its life");
                else
                {
                    var rb = sim.Apply(new Rebuild(id));
                    if (!rb.Ok) miss.Add($"rebuild refused ({rb.Reason})");
                    else if (!Finish(sim, rb.Id != 0 ? rb.Id : id, 90) || B(sim, rb.Id != 0 ? rb.Id : id).Wrecked) miss.Add("rebuild never finished");
                }
            }

            // 7. survives save and load (its own game of commands only: the columns above set state by hand, which no save replays)
            SavesAndLoads(name, miss);
            return miss;
        }

        static void SavesAndLoads(string name, List<string> miss)
        {
            var sim = New();
            var t = sim.Content.Tables;
            var k = t.Buildings[t.FindBuilding(name)];
            for (int i = 0; i < t.Items.Count; i++) sim.Apply(new DebugGive(t.Items[i], 500));
            var at = Spot(sim, k, 0, out _);
            if (at == null) return;
            var r = sim.Apply(new PlaceBuilding(name, at.Value, 0) { ByPlayer = true });
            if (!r.Ok) return;
            G.Run(sim, 20 * 20);
            if (k.Role == BuildingRole.Tower) sim.Apply(new DebugFillHoppers());
            G.Run(sim, 20 * 5);
            var opts = TestGame.Options(so => { so.StartLevel = 99; so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; });
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), sim.SaveText(), opts);
            if (back.ResumeDiffers) { miss.Add("save and load play differently"); return; }
            for (int i = 0; i < 100; i++) { sim.Tick(); back.Tick(); }
            if (sim.Hash() != back.Hash()) miss.Add("save and load drift apart");
        }

        static Hollowtide.Bridge.RenderSnapshot Snap(Hollowtide.Game.Sim sim)
        {
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            return s;
        }

        void Refines(Hollowtide.Game.Sim sim, BuildingKind k, int id, List<string> miss)
        {
            var t = sim.Content.Tables;
            int r0 = Array.FindIndex(k.Recipes, r => r.Out.Length > 0 && sim.World.RecipeOpen(r));
            if (r0 < 0) return;
            var rec = k.Recipes[r0];
            ref Building b = ref B(sim, id);
            for (int i = 0; i < rec.In.Length; i++) { b.Stock[rec.In[i]] += rec.InCount[i] * 20; b.StockTotal += rec.InCount[i] * 20; }
            int made0 = B(sim, id).OutTotal;
            G.Run(sim, (int)(20 * (rec.Seconds * 1.5f + 2)));
            int made = B(sim, id).OutTotal - made0;
            if (made <= 0) miss.Add($"made nothing in {rec.Seconds * 1.5f + 2:0} s (stall {B(sim, id).Stall})");
            // stops when nothing takes its output
            G.Run(sim, (int)(20 * (rec.Seconds * 30 + 5)));
            if (B(sim, id).Stall != StallReason.OutputFull) miss.Add($"never stops when full (stall {B(sim, id).Stall}, out {B(sim, id).OutTotal})");
            // a belt out of each out side carries; then it resumes
            int outs = Sides.Rotate(sim.World.OutSidesOf(B(sim, id).Kind), B(sim, id).Rotation);
            var bpos = B(sim, id).Pos; float half = B(sim, id).Half;
            int laid = 0;
            var dirs = new[] { new Vec2(0, 1), new Vec2(1, 0), new Vec2(0, -1), new Vec2(-1, 0) };   // north, east, south, west (Sides bits 1, 2, 4, 8)
            var belts = new List<(int side, int id)>();
            for (int side = 0; side < 4; side++)
            {
                if ((outs & (1 << side)) == 0) continue;
                var d = dirs[side];
                var a = bpos + d * (half + 0.5f);
                var e = bpos + d * (half + 4.5f);
                var r = sim.Apply(new PlaceBelt(new List<Vec2> { sim.World.Grid.CellCentre(sim.World.Grid.CellOf(a)), sim.World.Grid.CellCentre(sim.World.Grid.CellOf(e)) }));
                if (r.Ok) { laid++; belts.Add((side, r.Id)); }
            }
            if (laid == 0) { miss.Add("no belt could be laid off any out side"); return; }
            G.Run(sim, (int)(20 * (rec.Seconds * 4 + 6)));
            if (B(sim, id).Stall == StallReason.OutputFull && B(sim, id).OutTotal > 0 && belts.All(x => ItemsOn(sim, x.id) == 0)) miss.Add("does not resume when a belt takes its output");
            foreach (var (side, bid) in belts)
                if (ItemsOn(sim, bid) == 0) miss.Add($"nothing out of its {"NESW"[side]} side");
        }

        static int ItemsOn(Hollowtide.Game.Sim sim, int beltId)
        {
            // the line from this piece on
            if (!sim.World.BeltPieces.TryResolve(beltId, out int p)) return 0;
            int n = 0;
            for (int hop = 0; hop < 20 && p >= 0; hop++)
            {
                ref readonly BeltPiece bp = ref sim.World.BeltPieces.Items[p];
                n += bp.ItemCount;
                int c = sim.World.Neighbour(bp.Cell, bp.Out);
                int next = c >= 0 ? sim.World.BeltOn(c) : -1;
                if (next < 0 || sim.World.BeltPieces.Items[next].In != World.Opposite(bp.Out)) break;
                p = next;
            }
            return n;
        }

        void Shoots(Hollowtide.Game.Sim sim, BuildingKind k, int id, List<string> miss)
        {
            var t = sim.Content.Tables;
            // one enemy kind per class, plain ones first (no boss), for the targets
            var byClass = new Dictionary<int, int>();
            for (int e = 0; e < t.Enemies.Count; e++)
            {
                var ek = t.Enemies[e];
                if (ek.Class < 0 || ((GameEnemyKind)ek).Boss) continue;
                if (!byClass.ContainsKey(ek.Class)) byClass[ek.Class] = e;
            }
            for (int item = 0; item < k.FeedByItem.Length; item++)
            {
                var shot = k.FeedByItem[item];
                if (shot == null || !sim.World.ItemOpen(item)) continue;
                foreach (var (cls, ek) in byClass)
                {
                    var kind = t.Enemies[ek];
                    if (shot.Vs != null && cls < shot.Vs.Length && shot.Vs[cls] <= 0) continue;
                    if (kind.Flies ? !k.HitsAir : !k.HitsGround) continue;
                    if (kind.Ethereal) continue;   // ghosts: their own rule
                    if (((GameEnemyKind)kind).DomeRadius > 0 && !((GameBuildingKind)k).PiercesDome) continue;   // rules 90: a dome holder is safe from towers that do not pierce it
                    float dmg = Fight(sim, k, id, item, ek);
                    if (dmg <= 0) miss.Add($"{t.Items[item]} never hurt a {t.EnemyClasses[cls]} ({kind.Name})");
                }
            }
        }

        /// <summary>Damage this tower deals, fed only this item, to one enemy of this kind standing in its reach, over 12 s.</summary>
        static float Fight(Hollowtide.Game.Sim sim, BuildingKind k, int id, int item, int enemyKind)
        {
            ref Building b = ref B(sim, id);
            for (int i = 0; i < b.Stock.Length; i++) { b.Stock[i] = 0; if (b.Shots != null) b.Shots[i] = 0; }
            b.StockTotal = 0;
            b.Stock[item] = k.HopperMax; b.StockTotal = k.HopperMax;
            if (k.FeedByItem[item].StoreMax > 0) { b.Stock[item] = 0; b.StockTotal = 0; b.Shots[item] = k.FeedByItem[item].StoreMax; }
            float reach = Math.Max(k.MinRange + 1.5f, Math.Min(k.Range * 0.6f, k.Range - 1f));
            var at = b.Pos + new Vec2(reach, 0);
            int e = sim.World.SpawnEnemy(enemyKind, at, 0);
            if (e == 0) return 0;
            float dmg = 0;
            for (int i = 0; i < 20 * 12; i++)
            {
                foreach (var ev in sim.Tick()) if (ev.Type == CoreEvents.Hit && ev.Id == e && ev.Other == id) dmg += ev.Amount;
                ref Building keep = ref B(sim, id); keep.Hp = keep.MaxHp; keep.BurnLeft = 0;   // the target may shoot back: this column is about the tower's shots
                if (sim.World.Enemies.TryResolve(e, out int held)) { sim.World.Enemies.x[held] = at.x; sim.World.Enemies.y[held] = at.y; sim.World.Enemies.freezeLeft[held] = 1f; }   // held in its reach: can it hurt it, not can it catch it
                if (!sim.World.Enemies.TryResolve(e, out _)) break;
            }
            if (sim.World.Enemies.TryResolve(e, out int es)) sim.World.Enemies.hp[es] = 0;
            G.Run(sim, 2);
            return dmg;
        }

        [Fact, Trait("speed", "slow")]
        public void On_the_range_every_tower_deals_damage_within_20_seconds_with_endless_ammo()
        {
            // 20 Nov (rules 95: from its plateau the tesla reaches 10 percent further and cleared the runner lane before the volley's lob landed):
            // each tower alone on a fresh Range, so what is judged is that tower's own damage, not who took the kills on a shared lane.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "range.json"));
            var t = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent()), 1, TestGame.Options()).Content.Tables;
            var lines = new List<string>();
            var towers = t.Buildings.Where(k => k.Role == BuildingRole.Tower && !k.Retired).ToList();
            int n = 0;
            foreach (var k in towers)
            {
                var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "range.json")), GameContent.Build(G.RealContent()), 1, TestGame.Options());
                var placed = new List<(string name, int id)>();
                var laneOf = new Dictionary<int, int>();
                // the lane its first ammo hits hardest, of a kind it can reach (no boss)
                int ammo = k.FeedPriority.Length > 0 ? k.FeedPriority[0] : Array.FindIndex(k.FeedByItem, f => f != null);
                var shot0 = ammo >= 0 ? k.FeedByItem[ammo] : null;
                int li = -1; float best = -1;
                for (int i = 0; i < sim.World.Lanes.Count; i++)
                {
                    var ek = t.Enemies[sim.World.Lanes[i].Kind];
                    if (((GameEnemyKind)ek).Boss || (ek.Flies ? !k.HitsAir : !k.HitsGround)) continue;
                    float v = shot0?.Vs != null && ek.Class >= 0 && ek.Class < shot0.Vs.Length ? shot0.Vs[ek.Class] : 1f;
                    if (v > best) { best = v; li = i; }
                }
                if (li < 0) { lines.Add($"{k.Name}: no lane it can shoot"); continue; }
                var ln = sim.World.Lanes[li];
                var along = (ln.To - ln.From).Normalized;
                var side = new Vec2(-along.y, along.x);
                var mid = ln.From + along * Math.Max(4f, k.Range * 0.5f);   // near the lane's start: its line is in reach from the first seconds
                n++;
                int id = 0; string why = "";
                float o0 = Math.Max(5f, k.MinRange + 4f);   // past its minimum reach
                foreach (float off in new[] { o0, -o0, o0 + 2, -(o0 + 2), o0 - 1, -(o0 - 1), o0 + 4, -(o0 + 4) })
                    foreach (float slide in new[] { 0f, 3f, -3f, 6f, -6f })
                    {
                        if (id != 0) break;
                        if (k.Range < Math.Abs(off) + 1f) continue;
                        var r = sim.Apply(new PlaceBuilding(k.Name, sim.SnapBuilding(mid + side * off + along * slide, (int)Math.Round(k.Size)), 0) { ByPlayer = true });
                        if (r.Ok) id = r.Id; else why = r.Reason;
                    }
                if (id == 0) { lines.Add($"{k.Name}: cannot be placed beside a lane ({why})"); continue; }
                placed.Add((k.Name, id)); laneOf[id] = li;
                G.Run(sim, 20 * 20);
                foreach (var (name, id0) in placed)
                {
                    int id1 = id0;
                    float dmg = sim.TowerCounts().Where(c => c.Tower == id1).Sum(c => c.Damage);
                    int shots = sim.TowerCounts().Where(c => c.Tower == id1).Sum(c => c.Shots);
                    sim.World.Buildings.TryResolve(id1, out int ts);
                    output.WriteLine($"{name} on {t.Enemies[sim.World.Lanes[laneOf[id1]].Kind].Name}: {dmg:0} damage in 20 s, {shots} shots, idle {sim.World.Buildings.Items[ts].Idle}, stall {sim.World.Buildings.Items[ts].Stall}, ammo {sim.World.Buildings.Items[ts].Ammo}");
                    if (dmg <= 0) lines.Add($"{name}: no damage within 20 s with endless ammo");
                }
            }
            Assert.True(lines.Count == 0, string.Join("\n", lines));
        }

        /// <summary>
        /// Rules 87 (design's pick (a): "no tower fires at where a target was"): every tower, every ammo it takes, against a lane of runners (the
        /// fastest walker) and a lane of bats (a flyer) it can reach, on a flat range: some damage within 20 s. Before 87 the catapult misses.
        /// </summary>
        [Theory, Trait("speed", "slow")]
        [InlineData(World.RulesLeadAll - 1, false)]
        [InlineData(World.RulesLeadAll, true)]
        public void Every_tower_and_ammo_hurts_a_walking_and_a_flying_target(int rules, bool allHit)
        {
            var names = Kinds(New()).Where(k => k.Role == BuildingRole.Tower).Select(k => k.Name).ToList();
            var misses = new List<string>();
            foreach (var name in names)
                foreach (var (enemy, flies) in new[] { ("runner", false), ("bat", true) })
                {
                    var probe = Range(enemy, rules);
                    var k = probe.Content.Tables.Buildings[probe.Content.Tables.FindBuilding(name)];
                    if (flies ? !k.HitsAir : !k.HitsGround) continue;
                    for (int item = 0; item < k.FeedByItem.Length; item++)
                    {
                        if (k.FeedByItem[item] == null || !probe.World.ItemOpen(item)) continue;
                        var sim = Range(enemy, rules);
                        var r = PlaceBeside(sim, k);
                        if (r == 0) { misses.Add($"{name}: no place beside the {enemy} lane"); break; }
                        Assert.True(sim.Apply(new SetTowerAmmo(r, sim.Content.Tables.Items[item])).Ok);
                        G.Run(sim, 20 * 20);
                        float dmg = sim.TowerCounts().Where(c => c.Tower == r).Sum(c => c.Damage);
                        output.WriteLine($"rules {rules}: {name} {sim.Content.Tables.Items[item]} on {enemy}: {dmg:0}");
                        if (dmg <= 0) misses.Add($"{name} {sim.Content.Tables.Items[item]} on {enemy}");
                    }
                }
            if (allHit) Assert.True(misses.Count == 0, "no damage: " + string.Join(", ", misses));
            else Assert.Contains(misses, m => m.StartsWith("catapult"));
        }

        static Hollowtide.Game.Sim Range(string enemy, int rules)
        {
            var j = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new Newtonsoft.Json.Linq.JArray();
            j["range"] = Newtonsoft.Json.Linq.JObject.Parse(@"{""lanes"": [{""id"": ""lane"", ""enemy"": """ + enemy + @""", ""count"": 3, ""everySeconds"": 6, ""from"": [-28, 20], ""to"": [28, 20], ""width"": 3}],
                ""endlessPile"": true, ""allUnlocked"": true, ""buildAnywhere"": true, ""noNight"": true, ""noLose"": true, ""endlessAmmo"": true}");
            return Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/test-range"), G.Content(), 1, TestGame.Options(so => so.Rules = rules));
        }

        /// <summary>A tower beside the lane, past its minimum reach, a little way in from where they come out. Its id, or 0.</summary>
        static int PlaceBeside(Hollowtide.Game.Sim sim, BuildingKind k)
        {
            var ln = sim.World.Lanes[0];
            var along = (ln.To - ln.From).Normalized;
            float o0 = Math.Max(4f, Math.Min(k.MinRange + 3f, k.Range - 2f));
            foreach (float off in new[] { -o0, -(o0 + 2), -(o0 - 1) })
                foreach (float slide in new[] { 0f, 3f, -3f })
                {
                    var at = ln.From + along * Math.Max(6f, k.Range * 0.6f + slide) + new Vec2(0, off);
                    var r = sim.Apply(new PlaceBuilding(k.Name, sim.SnapBuilding(at, (int)Math.Round(k.Size)), 0) { ByPlayer = true });
                    if (r.Ok) return r.Id;
                }
            return 0;
        }

    }
}
