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
        };
    }
}
