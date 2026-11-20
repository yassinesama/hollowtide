#nullable enable
using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // Moving buildings (one, or a group) and rebuilding ruins; on a ramp each pays or gives back its slope difference (rules 92).
    public sealed partial class Sim
    {
        Result DoMoveBuilding(MoveBuilding c, bool apply)
        {
            string why = World.CheckMove(c.Id, c.Pos, out int moveNode);
            if (why != null) return Result.Fail(why);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (!InBuildCircle(c.Pos)) return Result.Fail(FarWhy(c.Pos));
            // Rules 92: onto a ramp it pays the slope surcharge, off one it gets it back (the difference of SlopeScale, times the price), so
            // what taking it down gives back is what was paid. A pile short of the difference refuses it, not_enough_<item>, as a placing does.
            World.Buildings.TryResolve(c.Id, out int fromSlot);
            int moveKind = World.Buildings.items[fromSlot].Kind;
            var moveCost = Content.Tables.Buildings[moveKind].Cost;
            float diff = World.SlopeScale(moveKind, c.Pos) - World.SlopeScale(moveKind, World.Buildings.items[fromSlot].Pos);
            bool onSlope = World.SlopeScale(moveKind, c.Pos) > 1f;
            if (diff > 0f && World.MissingReason(moveCost, diff) is string lack) return new Result(false, lack) { Missing = World.MissingOf(moveCost, diff), Pays = PaysFor(moveCost, diff), OnSlope = onSlope };
            if (!apply) return new Result(true, null) { Pays = diff > 0f ? PaysFor(moveCost, diff) : null, OnSlope = onSlope };
            if (diff > 0f) World.Pay(moveCost, diff, c.Id, c.Pos);
            else if (diff < 0f) World.Refund(moveCost, -diff, c.Id, World.Buildings.items[fromSlot].Pos);
            int rot = Rotation(c.Rotation);
            World.MoveBuilding(c.Id, c.Pos, rot, moveNode);
            World.Buildings.TryResolve(c.Id, out int mvs);
            events.Add((int)EventType.BuildingMoved, c.Id, World.Buildings.items[mvs].Kind, rot, 0, c.Pos);
            UpdateSight();
            var moved = Result.Made(c.Id);
            moved.OnSlope = onSlope;
            return moved;
        }

        Result DoMoveGroup(MoveGroup c, bool apply)
        {
            var groupBuildings = new List<World.GroupPlace>(); var groupBelts = new List<World.GroupPlace>();   // locals: a field would be saved state
            string why = World.CheckMoveGroup(c.BuildingIds, c.BeltIds, c.Dx, c.Dy, c.Turns, c.BoxX, c.BoxY, c.BoxW, c.BoxH, groupBuildings, groupBelts);
            if (why != null) return Result.Fail(why);
            foreach (var g in groupBuildings)
            {
                if (World.OnSite(World.Buildings.items[g.Slot].Id)) return Result.Fail(Reasons.Busy);
                if (!InBuildCircle(g.Pos)) return Result.Fail(FarWhy(g.Pos));
            }
            foreach (var g in groupBelts) if (!InBuildCircle(g.Pos)) return Result.Fail(FarWhy(g.Pos));
            // Rules 92: each building pays or gets back its slope difference, as a single move does; the check adds up what is paid.
            var diffs = new float[groupBuildings.Count];
            var owed = new int[Content.Tables.Items.Count];
            for (int i = 0; i < groupBuildings.Count; i++)
            {
                ref readonly var b = ref World.Buildings.items[groupBuildings[i].Slot];
                diffs[i] = World.SlopeScale(b.Kind, groupBuildings[i].Pos) - World.SlopeScale(b.Kind, b.Pos);
                if (diffs[i] > 0f && World.MissingReasonAfter(Content.Tables.Buildings[b.Kind].Cost, diffs[i], owed) is string lack) return Result.Fail(lack);
            }
            if (!apply) return Result.Success;
            for (int i = 0; i < groupBuildings.Count; i++)
            {
                ref readonly var b = ref World.Buildings.items[groupBuildings[i].Slot];
                var groupCost = Content.Tables.Buildings[b.Kind].Cost;
                if (diffs[i] > 0f) World.Pay(groupCost, diffs[i], b.Id, groupBuildings[i].Pos);
                else if (diffs[i] < 0f) World.Refund(groupCost, -diffs[i], b.Id, b.Pos);
            }
            World.MoveGroup(groupBuildings, groupBelts, c.Dx, c.Dy, c.Turns, c.BoxX, c.BoxY, c.BoxW, c.BoxH);
            foreach (var g in groupBuildings)
            {
                ref readonly var b = ref World.Buildings.items[g.Slot];
                events.Add((int)EventType.BuildingMoved, b.Id, b.Kind, b.Rotation, 0, b.Pos);
            }
            UpdateSight();
            return Result.Success;
        }

        /// <summary>A ruin's rebuild, times its building's price: half, of the slope price over a ramp (rules 92).</summary>
        float RebuildScale(int id) => World.Buildings.TryResolve(id, out int s) ? 0.5f * World.SlopeScale(World.Buildings.items[s].Kind, World.Buildings.items[s].Pos) : 0.5f;

        Result DoRebuild(Rebuild c, bool apply)
        {
            string why = World.CheckRebuild(c.Id);
            if (why != null) return Result.Fail(why);
            World.Buildings.TryResolve(c.Id, out int rs);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (Content.Tables.Buildings[World.Buildings.items[rs].Kind].Retired && World.Rules >= World.RulesOneWood) return Result.Fail(Reasons.UnknownKind); // 15 Nov: a sawmill ruin is only taken down
            // Rebuilding a ruin on the spot costs half the building's price (rounded up); rules 92: half the slope price over a ramp. Every answer
            // from here carries the price, too_far included.
            var cost = Content.Tables.Buildings[World.Buildings.items[rs].Kind].Cost;
            float half = RebuildScale(c.Id);
            bool slope = half > 0.5f;
            var price = PriceOf(cost, half);
            if (!InBuildCircle(World.Buildings.items[rs].Pos)) return new Result(false, FarWhy(World.Buildings.items[rs].Pos)) { Cost = price, Pays = PaysFor(cost, half), OnSlope = slope };
            why = World.MissingReason(cost, half);
            if (why != null) return new Result(false, why) { Cost = price, Missing = World.MissingOf(cost, half), OnSlope = slope };
            if (!apply) return new Result(true, null) { Cost = price, Pays = PaysFor(cost, half), OnSlope = slope };
            World.Pay(cost, half, c.Id, World.Buildings.items[rs].Pos);
            World.Rebuild(c.Id);
            events.Add((int)EventType.BuildingPlaced, c.Id, World.Buildings.items[rs].Kind, 1, 0, World.Buildings.items[rs].Pos);
            var rebuilt = Result.Made(c.Id);
            rebuilt.OnSlope = slope;
            return rebuilt;
        }

        /// <summary>
        /// Rebuilds every ruin of the selection in turn (9 Nov). Each answers as Rebuild would: null when rebuilt, else not_a_ruin, under_attack (an
        /// enemy on it), busy, too_far or not_enough_<item>. A check adds up the prices, so a ruin the pile could not pay after the ones before it says so.
        /// </summary>
        Result DoRebuildAll(RebuildAll c, bool apply)
        {
            var answers = new List<UnitAnswer>(c.Ids == null ? 0 : c.Ids.Count);
            int done = 0;
            var owed = new int[Content.Tables.Items.Count];
            if (c.Ids != null)
                foreach (int id in c.Ids)
                {
                    var r = DoRebuild(new Rebuild(id), apply);
                    string? why = r.Ok ? null : r.Reason;
                    if (why == null && !apply)
                    {
                        // Not applied: add this one's price to the ones before it and see whether the pile still covers them all.
                        World.Buildings.TryResolve(id, out int rs);
                        var cost = Content.Tables.Buildings[World.Buildings.items[rs].Kind].Cost;
                        why = World.MissingReasonAfter(cost, RebuildScale(id), owed);
                    }
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why == null) done++;
                }
            var result = done > 0 ? new Result(true, null) : Result.Fail(answers.Count > 0 ? answers[0].Reason : Reasons.NoTarget);
            result.PerUnit = answers;
            return result;
        }
    }
}
