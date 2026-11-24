#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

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
        /// <summary>A wood belt into a sawmill and its planks' belt out: both its ends matter, so a wrong turn shows.</summary>
        static List<PlanBot.LayoutPiece> MillLane() => new List<PlanBot.LayoutPiece>
        {
            PlanBot.LayoutPiece.Building("sawmill", new Vec2(4, 0), 270),                       // its out side faces east
            PlanBot.LayoutPiece.Belt(new Vec2(0, 0), new Vec2(2, 0)),
            PlanBot.LayoutPiece.Belt(new Vec2(6, 0), new Vec2(9, 0)),
            PlanBot.LayoutPiece.Building("arrow_tower", new Vec2(0.5f, 1.5f)),
            PlanBot.LayoutPiece.Keep(new Vec2(4, 3)),
        };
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

        static readonly (string Name, Func<ContentSet, string?> Run)[] LayoutTests =
        {
            // Every turn and mirror is laid whole, each piece where it should be, and works: the mill's out side meets its belt.
            ("layout every-turn-is-laid-and-works", set =>
            {
                for (int turn = 0; turn < 8; turn++)
                {
                    var (sim, bot) = Ground(set, 600, 20);
                    var t = bot.TryLayout(MillLane(), new Vec2(-19.5f, 10.5f), turn & 3, turn >= 4);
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
                var t = bot.TryLayout(MillLane(), head, 0, false);
                if (t.Ok) return "Ok on three towers";
                // the first leg by one tower, the out leg by two: both legs refused, the second naming both towers
                if (t.Refused.Count != 2 || !t.Refused.Any(r => r.why.Split(" and ").Length == 2)) return "only " + string.Join("; ", t.Refused.Select(r => $"{r.piece}: {r.why}"));
                return Standing(sim, "arrow_tower").Count() == before && Standing(sim, "sawmill").Count() == 0 && SenseRules.BeltLines(sim).pieces == belts ? null : "something was laid";
            }),
            // Laid in order as the pile pays: short of wood it waits and says so, and lays on when the wood is there.
            ("layout waits-for-the-pile", set =>
            {
                var (sim, bot) = Ground(set, 61, 0);
                var t = bot.TryLayout(MillLane(), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok) return "refused for its price: " + string.Join("; ", t.Refused.Select(r => r.why));
                int wood = sim.State.ItemIndex("wood");
                if (Math.Abs(t.Price[wood] - 101.75f) > 0.01f) return $"price {t.Price[wood]} wood, not 60 and 40 and 7 tiles of belt at a quarter";
                string why = "";
                for (int i = 0; i < 200; i++) { bot.LayNext(t, "belts", out why); sim.Tick(); }
                if (t.Next >= t.Pieces.Count - 1) return "the tower was laid with no wood for it";
                if (!why.Contains("not_enough")) return "waits without saying why: " + why;
                return null;
            }),
            // Reserved ground refuses another owner's layout and not its own.
            ("layout reserved-ground", set =>
            {
                var (_, bot) = Ground(set, 600, 20); var head = new Vec2(-19.5f, 10.5f);
                var t = bot.TryLayout(MillLane(), head, 0, false, "a"); bot.Reserve("a", t);
                if (bot.TryLayout(MillLane(), head, 0, false, "b").Ok) return "b lies on a's ground";
                if (!bot.TryLayout(MillLane(), head, 0, false, "a").Ok) return "a is refused its own ground";
                if (!bot.Reserved(new Vec2(-15, 10), 2, "b") || bot.Reserved(new Vec2(-15, 10), 2, "a")) return "Reserved is wrong";
                bot.Release("a");
                return bot.TryLayout(MillLane(), head, 0, false, "b").Ok ? null : "released ground still refuses";
            }),
            // A tree in the way comes down, then the piece goes up; one a camp needs refuses the try.
            ("layout fells-a-free-tree", set =>
            {
                var (sim, bot) = Ground(set, 600, 20, new[] { new Vec2(-15.5f, 10.5f) });
                var t = bot.TryLayout(MillLane(), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok || t.Trees.Count != 1) return $"ok {t.Ok}, {t.Trees.Count} trees: " + string.Join("; ", t.Refused.Select(r => r.why));
                return LayAll(sim, bot, t, 90);
            }),
            // A tree that was not there at the try (bots, ecb06a35: one grown since stopped a piece for good) comes down too.
            ("layout fells-a-tree-grown-since-the-try", set =>
            {
                var (sim, bot) = Ground(set, 600, 20, new[] { new Vec2(-15.5f, 10.5f) });
                var t = bot.TryLayout(MillLane(), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok || t.Trees.Count != 1) return $"ok {t.Ok}, {t.Trees.Count} trees";
                t.Trees.Clear();   // as if it had grown after the try
                return LayAll(sim, bot, t, 90);
            }),
            // A camp put up after the try that needs the tree: the tree stays, the piece is refused and says why.
            ("layout keeps-a-tree-a-camp-needs", set =>
            {
                var near = new[] { new Vec2(-15.5f, 10.5f), new Vec2(-15.5f, 15.5f), new Vec2(-13.5f, 15.5f), new Vec2(-17.5f, 15.5f) };
                var (sim, bot) = Ground(set, 600, 20, near);
                var t = bot.TryLayout(MillLane(), new Vec2(-19.5f, 10.5f), 0, false);
                if (!t.Ok || t.Trees.Count != 1) return $"ok {t.Ok}, {t.Trees.Count} trees before the camp: " + string.Join("; ", t.Refused.Select(r => r.why));
                var put = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-14, 18), 0));
                if (!put.Ok) return "the camp: " + put.Reason;
                for (int i = 0; i < 400; i++) { bot.Step(); sim.Tick(); }
                var step = bot.LayNext(t, "belts", out string why);
                if (step != PlanBot.LayoutStep.Refused || !why.Contains("camp")) return $"{step}: {why}";
                return bot.TryLayout(MillLane(), new Vec2(-19.5f, 10.5f), 0, false).Ok ? "a new try still counts the tree as free" : null;
            }),
            // A leg that ends beside a building names it; one that ends on free ground names none.
            ("layout taker-after-a-leg", set =>
            {
                var (sim, bot) = Ground(set, 600, 20);
                var t = bot.TryLayout(MillLane(), new Vec2(-19.5f, 10.5f), 1, false);
                if (LayAll(sim, bot, t, 60) is string bad) return bad;
                for (int i = 0; i < 400; i++) sim.Tick();
                int mill = Standing(sim, "sawmill").First().id;
                if (bot.TakerAfter(t.Pieces[1]) != mill) return "the wood leg does not name the mill";
                return bot.TakerAfter(t.Pieces[2]) == 0 ? null : "the planks' leg names something on free ground";
            }),
            // Bots, 24 Nov: the rules lay a belt from what gives to what takes, so a leg whose last tile lies beside another maker came out backwards with Ok.
            ("layout refuses-a-leg-laid-backwards", set =>
            {
                var (sim, bot) = Ground(set, 600, 20, new[] { new Vec2(-11.5f, 6.5f), new Vec2(-13.5f, 6.5f), new Vec2(-9.5f, 6.5f), new Vec2(-11.5f, 4.5f) });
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
        };
    }
}
