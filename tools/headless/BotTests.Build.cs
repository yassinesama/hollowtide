#nullable enable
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
    /// The bot tests of build and line: a building asked by name.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] BuildTests =
        {
            // His "one belt should feed many towers" (23 Nov), and the concept learner's fault A (towers with no belt, no shots on night 1).
            ("build:arrow_tower two-on-one-line", set =>
            {
                var scene = OpenLine(200);
                int piecesBefore = SenseRules.BeltLines(scene.Make(set)).pieces;
                var (sim, bot) = Play(set, scene, Times("build:arrow_tower", 2), 120);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 2) return $"{fresh.Count} new towers, not 2: " + string.Join("; ", bot.Skipped.TakeLast(3));
                var js = Standing(sim, "belt_junction").ToList();
                var off = fresh.Where(t => !js.Any(j => Math.Abs(j.at.x - t.at.x) <= 1.6f && Math.Abs(j.at.y - t.at.y) <= 1.6f)).ToList();
                if (off.Count > 0) return "towers not beside a junction of the line: " + At(off);
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                if (hungry.Count > 0) return "unfed after 120 s: " + At(hungry);
                int pieces = SenseRules.BeltLines(sim).pieces;
                return pieces > piecesBefore ? $"laid belt of its own: {pieces - piecesBefore} more pieces" : null;
            }),
            // A line with no flow to spare takes no tower: the start line (one camp, 60 a minute) with the start tower (30) has room for one arrow tower.
            ("build:arrow_tower full-line-takes-none", set =>
            {
                var (sim, bot) = Play(set, Scene.Start(400), Only("build:arrow_tower"), 90);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} new towers on a line with room for 1: " + At(fresh);
                return bot.Skipped.Any(l => l.Contains("no line with flow to spare")) ? null : "never said the line is full: " + string.Join("; ", bot.Skipped.TakeLast(2));
            }),
            // Concept learner, 23 Nov, fault B: a camp 11 m from the road south of the wall while a safe grove was free.
            ("build:lumber_camp out-of-archer-shot", set =>
            {
                var (sim, bot) = Play(set, Scene.Start(45), Only("build:lumber_camp"), 60);
                var open = SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), null);
                float reach = SenseRules.ArcherReach(sim);
                var fresh = New(sim, "lumber_camp", StartCamp);
                if (fresh.Count == 0) return "no new camp in 60 s: " + string.Join("; ", bot.Skipped.TakeLast(3));
                var bad = fresh.Where(c => !SenseRules.CampSafe(c.at, open, reach)).ToList();
                return bad.Count == 0 ? null : "camp in an archer's shot of the open road at " + At(bad);
            }),
            // Combined: a line whose towers use all it gives gets a maker before the next tower (his "multiple lumberjack at their input").
            ("line:maker+build:arrow_tower starved-line-gets-maker", set =>
            {
                var scene = FullLine(400); scene.TreeAmount = 200;   // FTT-397: the grove lasts the 100 s (rules 146 takes a cut tree away; the camps cut 60 a minute)
                var (sim, bot) = Play(set, scene, Only("build:arrow_tower", "line:maker"), 100);   // day 1 only: the small grove runs bare after that
                var old = new[] { new Vec2(-3, -9), new Vec2(-3, -13) };
                var fresh = Standing(sim, "arrow_tower").Where(t => old.All(o => Vec2.Dist(t.at, o) > 0.5f)).ToList();
                // the new camp's goods reach the start line: its output network meets the start camp's
                var camps = Standing(sim, "lumber_camp").ToList();
                var start = camps.FirstOrDefault(c => Vec2.Dist(c.at, StartCamp) < 0.5f);
                var (sj, sc) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(start.id, sj, sc);
                var joined = camps.Where(c => c.id != start.id).Where(c => { var (j2, c2) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(c.id, j2, c2); return j2.Intersect(sj).Any() || c2.Intersect(sc).Any(); }).ToList();
                if (joined.Count == 0) return $"no new camp joined to the full line (camps {At(camps)}): " + string.Join("; ", bot.Skipped);
                if (fresh.Count == 0) return "the line got a maker but no third tower: " + string.Join("; ", bot.Skipped);
                // the line's balance: its towers use no more than its makers give (a camp 60 a minute, an arrow tower 30)
                var over = PlanBot.LinesOf(sim).Where(l => l.Used > l.Given + 0.1f).ToList();
                if (over.Count > 0) return "a line uses more than it gets: " + string.Join(", ", over.Select(l => $"{l.Used:0} of {l.Given:0}"));
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                return hungry.Count == 0 ? null : "new towers unfed: " + At(hungry);
            }),
            // Combined (map, 23 Nov: the rules bot's day 1 wood went before the first camp): with no camp and wood for one, a tower said yes
            // to first must not leave the first camp unpaid.
            ("build:arrow_tower+build:lumber_camp opening-keeps-camp-wood", set =>
            {
                var scene = Scene.Start(60);
                scene.Buildings.RemoveAll(b => b.kind == "lumber_camp");
                scene.Belts.RemoveAt(0);
                var (sim, bot) = Play(set, scene, Only("build:arrow_tower", "build:lumber_camp"), 60);
                return Standing(sim, "lumber_camp").Any() ? null : "no lumber camp after 60 s; pile wood " + sim.State.PileByItem[sim.State.ItemIndex("wood")] + "; " + string.Join("; ", bot.Log.TakeLast(3));
            }),
        };
    }
}
