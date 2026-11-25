#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov (card two-faults, his 18:23 game): after night 8 was tried again, every building card threw (State.Boosts, 2,219 times) and a belt
    /// order threw in World.LineBlockers. Both read a [NotSaved] scratch list made by a field initializer, and a restore builds objects without
    /// running initializers, so the list was null. The restore now gives every [NotSaved] field the value of the object it replaces.
    /// </summary>
    public class RestoredScratchTests
    {
        readonly ITestOutputHelper output;
        public RestoredScratchTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void A_restored_game_fills_a_building_card_and_checks_a_belt_line()
        {
            var sim = SnapshotTests.Played(out _);
            var back = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), sim.SaveState(), SnapshotTests.Keep);
            int id = back.State.Buildings.items.Take(back.State.Buildings.Count).First().Id;
            Assert.True(back.State.FillBuildingCard(id, new BuildingCard()));
            var h = back.State.Hearthfire.Pos;
            back.BeltBlockers(new[] { h + new Vec2(3, 3), h + new Vec2(9, 3) }, false);
        }

        [Fact]
        public void Every_not_saved_field_a_new_game_fills_is_filled_after_a_restore()
        {
            var sim = SnapshotTests.Played(out _);
            var back = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), sim.SaveState(), SnapshotTests.Keep);
            var fresh = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7, SnapshotTests.Keep);
            var empty = new List<string>();
            Walk(back, fresh, new HashSet<object>(ReferenceEqualityComparer.Instance), empty, 0);
            foreach (var e in empty) output.WriteLine(e);
            Assert.Empty(empty);
        }

        /// <summary>The restored object beside a new game's, field by field into the game's own classes (not into lists: their elements are saved).</summary>
        static void Walk(object back, object fresh, HashSet<object> seen, List<string> empty, int depth)
        {
            if (depth > 4 || !seen.Add(back)) return;
            for (var t = back.GetType(); t != null && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.FieldType.IsValueType || typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                    object? b = f.GetValue(back), n = f.GetValue(fresh);
                    if (f.GetCustomAttribute<NotSavedAttribute>() != null)
                    {
                        if (n != null && b == null) empty.Add($"{t.Name}.{f.Name} is null after a restore");
                        continue;
                    }
                    if (b != null && n != null && b.GetType() == n.GetType() && Ours(b.GetType())) Walk(b, n, seen, empty, depth + 1);
                }
        }

        static bool Ours(Type t) => t.IsClass && !t.IsArray && t.Namespace != null && t.Namespace.StartsWith("Hollowtide", StringComparison.Ordinal);
    }
}
