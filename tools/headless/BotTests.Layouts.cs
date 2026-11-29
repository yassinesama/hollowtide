#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>The tests of the layouts (feed-the-towers-belts): what the bot draws on the ground, piece by piece.</summary>
    public static partial class BotTests
    {
        /// <summary>An empty flat place far from the start set: the fire, the road, no buildings but what a test adds.</summary>
        static (Sim sim, PlanBot bot) Ground(ContentSet set, int wood, int plank = 0, Vec2[]? trees = null)
        {
            var s = new Scene(); s.Pile["wood"] = wood; s.Pile["plank"] = plank; foreach (var t in trees ?? new Vec2[0]) s.Trees.Add(t);
            var sim = s.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
            for (int i = 0; i < 40; i++) { bot.Step(); sim.Tick(); }
            return (sim, bot);
        }
        /// <summary>
        /// A wood belt into a sawmill and its planks' belt out: both its ends matter, so a wrong turn shows. FTT-389: the mill's width and depth are
        /// its row's (the rules' FootHalf, turned): its east face stays where the planks' belt starts, the wood belt runs up to its west face, and
        /// a mill of an even width sits half a tile aside so the belt row meets its faces (a 3 by 3 mill lies as it always did).
        /// </summary>
        static List<PlanBot.LayoutPiece> MillLane(Sim sim)
        {
            var h = sim.World.FootHalf(sim.Content.Tables.FindBuilding("sawmill"), 270);
            float cx = 5.5f - h.x, shift = ((int)Math.Round(h.y * 2)) % 2 == 0 ? 0.5f : 0f;
            return new List<PlanBot.LayoutPiece>
            {
                PlanBot.LayoutPiece.Building("sawmill", new Vec2(cx, shift), 270),                  // its out side faces east
                PlanBot.LayoutPiece.Belt(new Vec2(0, 0), new Vec2(cx - h.x - 0.5f, 0)),
                PlanBot.LayoutPiece.Belt(new Vec2(6, 0), new Vec2(9, 0)),
                PlanBot.LayoutPiece.Building("arrow_tower", new Vec2(0.5f, 1.5f)),
                PlanBot.LayoutPiece.Keep(new Vec2(4, 3)),
            };
        }
        static string? LayAll(Sim sim, PlanBot bot, PlanBot.LayoutTry t, int seconds)
        {
            string why = "";
            for (int i = 0; i < seconds * SimTime.TicksPerSecond; i++)
            {
                if (i % 20 == 0) { var s = bot.LayNext(t, "belts", out why); if (s == PlanBot.LayoutStep.Done) return null; if (s == PlanBot.LayoutStep.Refused) return "refused: " + why; }
                sim.Tick();
            }
            return "not done: " + why;
        }

        /// <summary>The lane's scene: a quarry to the west (3 west of the mine's spot: beside it, rules 156), open ground, the road north along x 2; wood, planks and blocks in the pile.</summary>
        static readonly Vec2 LaneMine = new Vec2(-30, -20), LaneFrom = new Vec2(-29.5f, -19.5f), LaneAlong = new Vec2(1, 0);
        static (Sim sim, PlanBot bot) LaneGround(ContentSet set)
        {
            var s = new Scene(); s.Pile["wood"] = 2000; s.Pile["plank"] = 400; s.Pile["block"] = 400; s.Quarries.Add(LaneMine + new Vec2(-3, 0));
            var sim = s.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
            for (int i = 0; i < 60; i++) { bot.Step(); sim.Tick(); }
            return (sim, bot);
        }

        static readonly (string Name, Func<ContentSet, string?> Run)[] LayoutTests =
        {
            // Every turn and mirror is laid whole, each piece where it should be, and works: the mill's out side meets its belt.
            ("layout every-turn-is-laid-and-works", set =>
            {
                for (int turn = 0; turn < 8; turn++)
                {
                    var (sim, bot) = Ground(set, 600, 20);
                    var t = bot.TryLayout(MillLane(sim), new Vec2(-19.5f, 10.5f), turn & 3, turn >= 4);
                    string name = $"turn {turn & 3}{(turn >= 4 ? " mirrored" : "")}";
                    if (!t.Ok) return name + " refused: " + string.Join("; ", t.Refused.Select(r => $"{r.piece}: {r.why}"));
                    if (LayAll(sim, bot, t, 60) is string bad) return name + " " + bad;
                    for (int i = 0; i < 20 * SimTime.TicksPerSecond; i++) sim.Tick();
                    foreach (var p in t.Pieces.Where(p => p.What == PlanBot.PieceWhat.Building))
                        if (!Standing(sim, p.Kind).Any(b => Vec2.Dist(b.at, p.At) < 0.1f)) return $"{name}: no {p}";
                    foreach (var p in t.Pieces.Where(p => p.What == PlanBot.PieceWhat.Belt))
                        for (float d = 0; d <= Vec2.Dist(p.At, p.To); d++)
                            if (sim.World.BeltOn(sim.World.Grid.CellOf(p.At + (p.To - p.At) * (d / Vec2.Dist(p.At, p.To)))) < 0) return $"{name}: a tile of the {p} is not laid";
                    var mill = Standing(sim, "sawmill").First(); var js = new List<int>(); var cells = new List<int>(); sim.World.OutputNetwork(mill.id, js, cells);
                    var outLeg = t.Pieces[2];
                    if (!cells.Contains(sim.World.Grid.CellOf(outLeg.At))) return $"{name}: the mill's planks do not go out on the {outLeg}";
                }
                return null;
            }),
            // Nothing is laid by trying; a blocked try names every blocker, not the first.
            ("layout a-try-names-all-and-lays-nothing", set =>
            {
                var (sim, bot) = Ground(set, 600, 20);
                var head = new Vec2(-19.5f, 10.5f);
                sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-19, 10), 0)); sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-13, 10), 0)); sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-11, 10), 0));
                for (int i = 0; i < 400; i++) { bot.Step(); sim.Tick(); }
                int before = Standing(sim, "arrow_tower").Count(), belts = SenseRules.BeltLines(sim).pieces;
                if (before != 3) return $"the scene has {before} towers, not 3";
                var t = bot.TryLayout(MillLane(sim), head, 0, false);
                if (t.Ok) return "Ok on three towers";
                // the first leg by one tower, the out leg by two: both legs refused, the second naming both towers
                if (t.Refused.Count != 2 || !t.Refused.Any(r => r.why.Split(" and ").Length == 2)) return "only " + string.Join("; ", t.Refused.Select(r => $"{r.piece}: {r.why}"));
                return Standing(sim, "arrow_tower").Count() == before && Standing(sim, "sawmill").Count() == 0 && SenseRules.BeltLines(sim).pieces == belts ? null : "something was laid";
            }),
            // Laid in order as the pile pays: short of wood it waits and says so, and lays on when the wood is there.
            ("layout waits-for-the-pile", set =>
            {
                var (sim, bot) = Ground(set, 61, 0);
                var t = bot.TryLayout(MillLane(sim), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok) return "refused for its price: " + string.Join("; ", t.Refused.Select(r => r.why));
                int wood = sim.State.ItemIndex("wood");
                // 26 Nov (FTT-168): the prices are read from the rows (the sawmill went 60 to 45 and the typed 101.75 went stale)
                var T = sim.Content.Tables;
                float WoodOf(Cost c) { for (int i = 0; i < c.Items.Length; i++) if (c.Items[i] == wood) return c.Counts[i]; return 0; }
                float mill = WoodOf(T.Buildings[T.FindBuilding("sawmill")].Cost), tower = WoodOf(T.Buildings[T.FindBuilding("arrow_tower")].Cost), tile = WoodOf(T.Belt.CostPerTile);
                int tiles = t.Pieces.Where(p => p.What == PlanBot.PieceWhat.Belt).Sum(p => (int)Math.Round(Vec2.Dist(p.At, p.To)) + 1);   // FTT-389: the lane's belts follow the mill's size
                if (Math.Abs(t.Price[wood] - (mill + tower + tiles * tile)) > 0.01f) return $"price {t.Price[wood]} wood, not {mill} and {tower} and {tiles} tiles of belt at {tile}";
                string why = "";
                for (int i = 0; i < 200; i++) { bot.LayNext(t, "belts", out why); sim.Tick(); }
                if (t.Next >= t.Pieces.Count - 1) return "the tower was laid with no wood for it";
                if (!why.Contains("not_enough")) return "waits without saying why: " + why;
                return null;
            }),
            // Reserved ground refuses another owner's layout and not its own.
            ("layout reserved-ground", set =>
            {
                var (sim, bot) = Ground(set, 600, 20); var head = new Vec2(-19.5f, 10.5f);
                var t = bot.TryLayout(MillLane(sim), head, 0, false, "a"); bot.Reserve("a", t);
                if (bot.TryLayout(MillLane(sim), head, 0, false, "b").Ok) return "b lies on a's ground";
                if (!bot.TryLayout(MillLane(sim), head, 0, false, "a").Ok) return "a is refused its own ground";
                if (!bot.Reserved(new Vec2(-15, 10), 2, "b") || bot.Reserved(new Vec2(-15, 10), 2, "a")) return "Reserved is wrong";
                bot.Release("a");
                return bot.TryLayout(MillLane(sim), head, 0, false, "b").Ok ? null : "released ground still refuses";
            }),
            // A tree in the way comes down, then the piece goes up; one a camp needs refuses the try.
            ("layout fells-a-free-tree", set =>
            {
                var (sim, bot) = Ground(set, 600, 20, new[] { new Vec2(-15.5f, 10.5f) });
                var t = bot.TryLayout(MillLane(sim), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok || t.Trees.Count != 1) return $"ok {t.Ok}, {t.Trees.Count} trees: " + string.Join("; ", t.Refused.Select(r => r.why));
                return LayAll(sim, bot, t, 90);
            }),
            // A tree that was not there at the try (bots, ecb06a35: one grown since stopped a piece for good) comes down too.
            ("layout fells-a-tree-grown-since-the-try", set =>
            {
                var (sim, bot) = Ground(set, 600, 20, new[] { new Vec2(-15.5f, 10.5f) });
                var t = bot.TryLayout(MillLane(sim), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok || t.Trees.Count != 1) return $"ok {t.Ok}, {t.Trees.Count} trees";
                t.Trees.Clear();   // as if it had grown after the try
                return LayAll(sim, bot, t, 90);
            }),
            // A camp put up after the try that needs the tree: the tree stays, the piece is refused and says why.
            // FTT-397: the spots the bot offers a camp around a tree are spots the rules take (rules 146 on top; FTT-408's nodeReachTiles beside it,
            // never across a corner): with no reach all cover the tree; with a reach of 2 more come, beside it, and every one is taken.
            ("layout on-node-spots-the-rules-take", set =>
            {
                foreach (int reach in new[] { 0, 2 })
                {
                    var c = ContentSet.FromDirectory(FindContentDir());
                    if (c.Buildings["lumber_camp"] is not JObject row) return "no lumber camp row";
                    row["onNode"] = true; row["nodeReachTiles"] = reach;
                    var tree = new Vec2(-20, 20);
                    // FTT-504: on-node spots are the rules of games begun before rules 156 (replays, old saves); from 156 a camp stands beside
                    var s = new Scene { Options = new SimOptions { Rules = World.RulesBeside - 1 } }; s.Pile["wood"] = 600; s.Pile["plank"] = 20; s.Trees.Add(tree);
                    var sim = s.Make(c); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                    for (int i = 0; i < 40; i++) { bot.Step(); sim.Tick(); }
                    int k = sim.Content.Tables.FindBuilding("lumber_camp"); var h = sim.World.FootHalf(k, 0);
                    var spots = bot.OnNodeSpots(k, tree, 0).ToList();
                    int beside = spots.Count(p => Math.Abs(tree.x - p.x) > h.x || Math.Abs(tree.y - p.y) > h.y);
                    if (spots.Distinct().Count() != spots.Count) return $"reach {reach}: a spot twice";
                    foreach (var p in spots) { string? why = sim.World.CheckBuilding(k, p, out int slot); if (why != null || slot < 0) return $"reach {reach}: the rules refuse the spot ({p.x},{p.y}): {why ?? "no node"}"; }
                    if (reach == 0 && (beside != 0 || spots.Count < 1)) return $"reach 0: {spots.Count} spots, {beside} beside the tree";
                    if (reach == 2 && beside < 8) return $"reach 2: only {beside} spots beside the tree";
                }
                return null;
            }),
            ("layout keeps-a-tree-a-camp-needs", set =>
            {
                var near = new[] { new Vec2(-15.5f, 10.5f), new Vec2(-15.5f, 15.5f), new Vec2(-13.5f, 15.5f), new Vec2(-17.5f, 15.5f) };
                var (sim, bot) = Ground(set, 600, 20, near);
                var t = bot.TryLayout(MillLane(sim), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok || t.Trees.Count != 1) return $"ok {t.Ok}, {t.Trees.Count} trees before the camp: " + string.Join("; ", t.Refused.Select(r => r.why));
                var put = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-15, 18), 0));   // FTT-504: beside the tree at (-15.5,15.5) (rules 156), the lane's tree in its work radius
                if (!put.Ok) return "the camp: " + put.Reason;
                for (int i = 0; i < 400; i++) { bot.Step(); sim.Tick(); }
                var step = bot.LayNext(t, "belts", out string why);
                if (step != PlanBot.LayoutStep.Refused || !why.Contains("camp")) return $"{step}: {why}";
                return bot.TryLayout(MillLane(sim), new Vec2(-19.5f, 10.5f), 0, false).Ok ? "a new try still counts the tree as free" : null;
            }),
            // A leg that ends beside a building names it; one that ends on free ground names none.
            ("layout taker-after-a-leg", set =>
            {
                var (sim, bot) = Ground(set, 600, 20);
                var t = bot.TryLayout(MillLane(sim), new Vec2(-19.5f, 10.5f), 1, false);
                if (LayAll(sim, bot, t, 60) is string bad) return bad;
                for (int i = 0; i < 400; i++) sim.Tick();
                int mill = Standing(sim, "sawmill").First().id;
                if (bot.TakerAfter(t.Pieces[1]) != mill) return "the wood leg does not name the mill";
                return bot.TakerAfter(t.Pieces[2]) == 0 ? null : "the planks' leg names something on free ground";
            }),
            // Bots, 24 Nov: the rules lay a belt from what gives to what takes, so a leg whose last tile lies beside another maker came out backwards with Ok.
            ("layout refuses-a-leg-laid-backwards", set =>
            {
                var (sim, bot) = Ground(set, 600, 20, new[] { new Vec2(-11.5f, 6.5f), new Vec2(-13.5f, 6.5f), new Vec2(-9.5f, 6.5f), new Vec2(-11.5f, 4.5f) });   // FTT-504: rules 156, the camp stands beside its trees, none under it
                var put = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-10, 10), 0));
                if (!put.Ok) return "the camp: " + put.Reason;
                for (int i = 0; i < 400; i++) { bot.Step(); sim.Tick(); }
                var leg = new[] { PlanBot.LayoutPiece.Belt(new Vec2(0, 0), new Vec2(6, 0)) };
                var raw = sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(-17.5f, 10.5f), new Vec2(-11.5f, 10.5f) }));
                if (!raw.Ok || !raw.Reversed) return $"the scene shows nothing: ok {raw.Ok} reversed {raw.Reversed} {raw.Reason}";
                var t = bot.TryLayout(leg, new Vec2(-17.5f, 10.5f), 0, false);
                if (t.Ok) return "the try says Ok to a leg the rules lay backwards";
                // a camp that came after the try: LayNext refuses it too
                t.Refused.Clear();
                return bot.LayNext(t, "belts", out string why) == PlanBot.LayoutStep.Refused && why.Contains("other way round") ? null : "laid: " + why;
            }),
            // Bots, 24 Nov: a way with a jog of one tile cannot be laid as legs (a leg is two tiles or more). minRun 2: every straight run is, no tile twice, the rules take it;
            // without it nothing changes.
            ("layout way-without-a-one-tile-jog", set =>
            {
                var (sim, bot) = Ground(set, 600, 20); var from = new Vec2(-19.5f, 10.5f); var to = new Vec2(-9.5f, 11.5f);
                // the way as steps from tile to tile, "from" first
                List<Vec2> Tiles(List<Vec2> corners)
                {
                    var l = new List<Vec2> { from };
                    foreach (var c in corners) while (Vec2.Dist(l[^1], c) > 0.1f) { var d = c - l[^1]; l.Add(l[^1] + new Vec2(Math.Sign(d.x), d.x != 0 ? 0 : Math.Sign(d.y))); }
                    return l;
                }
                List<int> Runs(List<Vec2> tiles)
                {
                    var runs = new List<int>(); Vec2 last = new Vec2(9, 9);
                    for (int i = 1; i < tiles.Count; i++) { var d = tiles[i] - tiles[i - 1]; if (Vec2.Dist(d, last) < 0.1f) runs[^1]++; else runs.Add(1); last = d; }
                    return runs;
                }
                var plain = bot.BeltWay(from, to); if (plain == null) return "no way at all";
                if (Runs(Tiles(plain)).All(r => r >= 2)) return "the scene shows nothing: the plain way has no jog";
                foreach (var along in new Vec2?[] { null, new Vec2(1, 0), new Vec2(0, 1) })
                {
                    var way = bot.BeltWay(from, to, along: along, minRun: 2); if (way == null) return $"no way with runs of two (along {along})";
                    var tiles = Tiles(way);
                    if (Runs(tiles).Any(r => r < 2)) return $"a run of one tile (along {along}): " + string.Join(" ", way.Select(p => $"({p.x},{p.y})"));
                    if (tiles.Select(p => sim.World.Grid.CellOf(p)).Distinct().Count() != tiles.Count) return "a tile twice: " + string.Join(" ", way.Select(p => $"({p.x},{p.y})"));
                    if (Vec2.Dist(tiles[^1], to) > 0.1f) return "ends elsewhere";
                    if (along is Vec2 a && Vec2.Dist(tiles[1] - tiles[0], a) > 0.1f) return "does not go along";
                    var chk = sim.Check(new PlaceBelt(way)); if (!chk.Ok) return $"the rules refuse it: {chk.Reason}";
                }
                return plain.SequenceEqual(bot.BeltWay(from, to, minRun: 1)!) ? null : "minRun 1 is not the way before";
            }),
            // Bots, 24 Nov: the rules bend a leg's last tile into a taker beside it (Ok true, not reversed), and the leg after it is cut off. Such a leg is refused, by the try and
            // by LayNext when the tower came after it; a leg that ends straight in front of its taker is not.
            ("layout refuses-a-leg-bent-into-a-tower", set =>
            {
                var leg = new[] { PlanBot.LayoutPiece.Belt(new Vec2(0, 0), new Vec2(6, 0)) }; var head = new Vec2(-19.5f, 10.5f);
                var (sim, bot) = Ground(set, 600, 20); var early = bot.TryLayout(leg, head, 0, false);
                if (!early.Ok) return "refused on open ground: " + early.Refused[0].why;
                if (!sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-13, 12), 0)).Ok) return "no tower"; for (int i = 0; i < 400; i++) { bot.Step(); sim.Tick(); }
                var raw = sim.Check(new PlaceBelt(new List<Vec2> { head, head + new Vec2(6, 0) }));
                if (!raw.Ok || raw.Reversed || raw.Points == null || Vec2.Dist(raw.Points[^1], head + new Vec2(6, 0)) < 0.1f) return $"the scene shows nothing: ok {raw.Ok} reversed {raw.Reversed} points {(raw.Points == null ? "none" : string.Join(" ", raw.Points))}";
                if (bot.TryLayout(leg, head, 0, false).Ok) return "the try says Ok to a leg the rules bend";
                if (bot.LayNext(early, "belts", out string why) != PlanBot.LayoutStep.Refused || !why.Contains("bend")) return "laid: " + why;
                var (sim2, bot2) = Ground(set, 600, 20); if (!sim2.Apply(new PlaceBuilding("arrow_tower", new Vec2(-12, 11), 0)).Ok) return "no tower ahead"; for (int i = 0; i < 400; i++) { bot2.Step(); sim2.Tick(); }
                var ahead = bot2.TryLayout(leg, head, 0, false); if (!ahead.Ok) return "a leg straight into its tower is refused: " + ahead.Refused[0].why;
                return LayAll(sim2, bot2, ahead, 30);
            }),
            // After a leg the way goes straight on: "along" leaves only the leg's own way for its first two tiles.
            ("layout way-goes-straight-on", set =>
            {
                var (sim, bot) = Ground(set, 600, 20);
                var from = new Vec2(-19.5f, 10.5f); var to = new Vec2(-19.5f, 20.5f);   // the shortest way turns left at once
                var way = bot.BeltWay(from, to, along: new Vec2(1, 0));
                if (way == null) return "no way";
                return Math.Abs(way[0].x - (from.x + 1)) < 0.1f && Math.Abs(way[0].y - from.y) < 0.1f && way[1].x >= from.x + 2 - 0.1f && Math.Abs(way[1].y - from.y) < 0.1f ? null : "turns at once: " + string.Join(" ", way.Select(p => $"({p.x},{p.y})"));
            }),
            // A belt's way goes round what stands there, straight for its first two tiles, over free tiles only.
            ("layout way-goes-round", set =>
            {
                var (sim, bot) = Ground(set, 600, 20);
                sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-15, 10), 0)); sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-15, 12), 0));
                for (int i = 0; i < 400; i++) sim.Tick();
                var way = bot.BeltWay(new Vec2(-19.5f, 10.5f), new Vec2(-10.5f, 10.5f));
                if (way == null) return "no way";
                if (!sim.Check(new PlaceBelt(way)).Ok) return "the rules refuse it: " + sim.Check(new PlaceBelt(way)).Reason;
                if (Vec2.Dist(way[0], way[1]) < 0.9f) return "turns on its first tile";
                return bot.BeltWay(new Vec2(-19.5f, 10.5f), new Vec2(-10.5f, 10.5f), null, 5) == null ? null : "longer than its limit";
            }),
            // Design, 24 Nov: a chain that ends at towers. The plan reads only, every place reaches the point, the same state gives the same plan.
            ("lane plan-reads-only-and-reaches", set =>
            {
                var (sim, bot) = LaneGround(set); int kind = sim.Content.Tables.FindBuilding("catapult"), stone = sim.State.ItemIndex("stone"); var point = new Vec2(2, -30);
                int belts = SenseRules.BeltLines(sim).pieces, trees = SenseRules.Trees(sim).Count; var pile = sim.State.PileByItem.ToArray();
                var a = bot.PlanTowerLane(kind, 3, LaneFrom, LaneAlong, stone, 20, new[] { point }); var b = bot.PlanTowerLane(kind, 3, LaneFrom, LaneAlong, stone, 20, new[] { point });
                if (a.Try == null || a.Count != 3) return $"{a.Count} of 3: {a.Why} {a.Has} of {a.Needs}";
                // three tiles kept free straight on from its last tile, for the outlet (bots, 8062918f)
                var end = a.Try.Pieces.Last(p => p.What == PlanBot.PieceWhat.Building && p.Kind == CommandLog.Junction).At; var kept = a.Try.Pieces.Where(p => p.What == PlanBot.PieceWhat.Keep).Select(p => p.At).ToList();
                if (kept.Count != 3 || kept.Any(p => !sim.World.TileEmpty(sim.World.Grid.CellOf(p))) || kept.Select((p, i) => Vec2.Dist(p, end) - (i + 1)).Any(d => Math.Abs(d) > 0.1f)) return $"{kept.Count} tiles kept past ({end.x},{end.y})";
                if (Standing(sim, "catapult").Any() || SenseRules.BeltLines(sim).pieces != belts || SenseRules.Trees(sim).Count != trees || Enumerable.Range(0, pile.Length).Any(i => pile[i] != sim.State.PileByItem[i])) return "the plan changed the game";
                if (!a.Pieces.SequenceEqual(b.Pieces)) return "two plans differ";
                var k = sim.Content.Tables.Buildings[kind];
                foreach (var p in a.Places)
                {
                    var probe = new Building { Kind = kind, Pos = p }; float d = Vec2.Dist(p, point);
                    if (d < k.MinRange || d > sim.World.ReachAt(probe, sim.World.TowerReach(probe), point) || !sim.World.InSightAt(probe, point)) return $"the place ({p.x},{p.y}) does not reach ({point.x},{point.y}): {d:0.#} m";
                }
                if (Math.Abs(a.TowersUse - 3 * PlanBot.UsesOf(k, stone)) > 0.01f || Math.Abs(a.LeavesFire - (20 - a.TowersUse)) > 0.01f) return $"uses {a.TowersUse} leaves {a.LeavesFire}";
                return null;
            }),
            // ... and laid piece by piece it is exactly that, and stone put on its first tile reaches all three towers.
            ("lane laid-it-feeds-every-tower", set =>
            {
                var (sim, bot) = LaneGround(set); int kind = sim.Content.Tables.FindBuilding("catapult"), stone = sim.State.ItemIndex("stone");
                var put = sim.Apply(new PlaceBuilding("mine", LaneMine, 0)); if (!put.Ok) return "the mine: " + put.Reason;
                for (int i = 0; i < 400; i++) { bot.Step(); sim.Tick(); }
                var plan = bot.PlanTowerLane(kind, 3, LaneFrom, LaneAlong, stone, 20, new[] { new Vec2(2, -30) });
                if (plan.Try == null) return $"no plan: {plan.Why} {plan.Has} of {plan.Needs}";
                if (LayAll(sim, bot, plan.Try, 200) is string bad) return bad + " | " + string.Join("; ", plan.Pieces);
                foreach (var p in plan.Places) if (!Standing(sim, "catapult").Any(c => Vec2.Dist(c.at, p) < 0.1f)) return $"no catapult at ({p.x},{p.y})";
                for (int i = 0; i < 400 * SimTime.TicksPerSecond; i++) sim.Tick();
                var dry = Standing(sim, "catapult").Where(c => sim.World.Buildings.TryResolve(c.id, out int s) && (sim.World.Buildings.items[s].Shots?.Sum() ?? 0) == 0).ToList();
                return dry.Count == 0 ? null : "no stone at " + At(dry) + ": " + string.Join("; ", plan.Pieces);
            }),
            // A lane with a lead: wood from a camp far off to four arrow towers, each way the goods can leave the camp. All four shoot wood, and the outlet finds the lane's end.
            ("lane with-a-lead-and-an-outlet", set =>
            {
                var notes = new List<string>(); int withLead = 0, outlets = 0;
                foreach (var (edge, along) in new[] { (new Vec2(-29.5f, -19.5f), new Vec2(1, 0)), (new Vec2(-30.5f, -20.5f), new Vec2(0, -1)), (new Vec2(-29.5f, -19.5f), new Vec2(0, 1)) })
                {
                    var s = new Scene(); s.Grove(new Vec2(-38, -24), 4); s.Pile["wood"] = 2000; s.Pile["plank"] = 400; s.Buildings.Add(("lumber_camp", LaneMine, 0));
                    var sim = s.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }); for (int i = 0; i < 60; i++) { bot.Step(); sim.Tick(); }
                    int kind = sim.Content.Tables.FindBuilding("arrow_tower"), wood = sim.State.ItemIndex("wood");
                    var plan = bot.PlanTowerLane(kind, 4, edge, along, wood, 120, new[] { new Vec2(2, -18) });
                    string way = $"way ({along.x},{along.y})";
                    if (plan.Try == null || plan.Count != 4) return $"{way}: {plan.Count} of 4, {plan.Why} {plan.Has} of {plan.Needs}";
                    if (plan.Try.Pieces.Count(p => p.What == PlanBot.PieceWhat.Belt) > 1) withLead++;
                    if (LayAll(sim, bot, plan.Try, 300) is string bad) return $"{way}: {bad}: " + string.Join("; ", plan.Pieces);
                    for (int i = 0; i < 300 * SimTime.TicksPerSecond; i++) sim.Tick();
                    var dry = Standing(sim, "arrow_tower").Where(c => sim.World.Buildings.TryResolve(c.id, out int x) && (sim.World.Buildings.items[x].Shots?.Sum() ?? 0) == 0).ToList();
                    if (dry.Count > 0 || Standing(sim, "arrow_tower").Count() != 4) return $"{way}: no wood at {At(dry)} of {Standing(sim, "arrow_tower").Count()}: " + string.Join("; ", plan.Pieces);
                    var line = PlanBot.LinesOf(sim).FirstOrDefault(l => l.Towers.Count == 4); if (line == null) return $"{way}: the lines do not see its four towers";
                    if (bot.PlanOutlet(line, "outlet") != null) outlets++; else notes.Add($"{way}: {bot.LastOutletWhy}");
                }
                if (withLead == 0) return "no lane had a corner: the scene shows nothing";
                return outlets == 3 ? null : $"{outlets} of 3 outlets: " + string.Join("; ", notes);
            }),
            // Asked every 5 s by fight: what one plan costs on the abbey, from its quarries (printed; the bound only catches a blow up, 1.1 s at first).
            ("lane cost-on-the-abbey", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"))); mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 400, ["block"] = 400 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }); for (int i = 0; i < 100; i++) { bot.Step(); sim.Tick(); }
                int kind = sim.Content.Tables.FindBuilding("catapult"), stone = sim.State.ItemIndex("stone"); var sb = new List<string>(); double most = 0;
                foreach (var (from, along) in new[] { (new Vec2(-15.5f, -10.5f), new Vec2(1, 0)), (new Vec2(20.5f, 0.5f), new Vec2(-1, 0)), (new Vec2(22.5f, 4.5f), new Vec2(-1, 0)) })
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew(); var p = bot.PlanTowerLane(kind, 3, from, along, stone, 20, new[] { new Vec2(2.5f, -18) }); double ms = sw.Elapsed.TotalMilliseconds; most = Math.Max(most, ms);
                    sb.Add($"from ({from.x},{from.y}): {p.Count} of 3 {p.Why} {p.Has:0} of {p.Needs:0}, {ms:0} ms, belt {p.Try?.BeltTiles}");
                }
                Console.WriteLine("     " + string.Join("; ", sb));
                return most < 1000 ? null : $"{most:0} ms for one plan";
            }),
            // It says why not, with the number: too little comes down, the pile (after what must stay), the time, no ground.
            ("lane says-why-not", set =>
            {
                var (sim, bot) = LaneGround(set); int kind = sim.Content.Tables.FindBuilding("catapult"), stone = sim.State.ItemIndex("stone"), block = sim.State.ItemIndex("block"); var pt = new[] { new Vec2(2, -30) };
                var few = bot.PlanTowerLane(kind, 6, LaneFrom, LaneAlong, stone, 20, pt);
                if (few.Count != 3 || few.Why != "gives_too_little" || Math.Abs(few.Needs - 6 * 6) > 0.01f) return $"20 a minute for 6: {few.Count} {few.Why} {few.Has} of {few.Needs}";
                var none = bot.PlanTowerLane(kind, 1, LaneFrom, LaneAlong, stone, 2, pt); if (none.Try != null || none.Why != "gives_too_little") return $"2 a minute: {none.Count} {none.Why}";
                var keep = new Dictionary<int, int> { [block] = sim.State.PileByItem[block] - 12 };
                var poor = bot.PlanTowerLane(kind, 3, LaneFrom, LaneAlong, stone, 20, pt, keep: keep); if (poor.Count != 1 || !poor.Why.StartsWith("not_enough_")) return $"blocks for one: {poor.Count} {poor.Why} {poor.Has} of {poor.Needs}";
                var late = bot.PlanTowerLane(kind, 1, LaneFrom, LaneAlong, stone, 20, pt, 1); if (late.Try != null || late.Why != "not_enough_time" || late.Needs <= 1) return $"one second left: {late.Count} {late.Why} {late.Has} of {late.Needs}";
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"))); var young = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1);
                var shut = new PlanBot(young, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }).PlanTowerLane(kind, 1, LaneFrom, LaneAlong, stone, 20, pt); if (shut.Try != null || shut.Why != "locked" || shut.Has != 1 || shut.Needs != 2) return $"fire level 1: {shut.Count} {shut.Why} {shut.Has} of {shut.Needs}";
                var far = bot.PlanTowerLane(kind, 1, LaneFrom, LaneAlong, stone, 20, new[] { new Vec2(400, 400) }); if (far.Try != null || far.Why != "no_ground") return $"a point off the map: {far.Count} {far.Why}";
                return null;
            }),
        };
    }
}
