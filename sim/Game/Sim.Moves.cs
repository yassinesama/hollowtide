#nullable enable
using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // Moving buildings (one, or a group) and rebuilding ruins; onto a ramp each pays the slope extra in stone, off one it gets it back (rules 92).
    public sealed partial class Sim
    {
        /// <summary>
        /// 20 Nov, rules 92 (his pick B, stone only): why a building of this kind cannot stand at pos yet: over a ramp its slope extra is paid in
        /// the slope item (Tables.RampSurchargeItem, stone), refused until that item's level is reached: slope_needs_&lt;item&gt;_&lt;level&gt;
        /// (slope_needs_stone_2). Null on flat ground or once the level is reached.
        /// </summary>
        public string? SlopeWhy(int kind, Vec2 pos, int rotation = 0)
        {
            var extra = World.SlopeExtra(kind, pos, rotation);
            if (extra.IsFree) return null;
            int item = extra.Items[0];
            var t = Content.Tables;
            int level = item < t.ItemLevel.Length ? t.ItemLevel[item] : 1;
            return LevelReached(level) ? null : Reasons.SlopeNeeds(t.Items[item], level);
        }

        Result DoMoveBuilding(MoveBuilding c, bool apply)
        {
            int rot = Rotation(c.Rotation);
            string? why = World.CheckMove(c.Id, c.Pos, out var spot, rot);
            if (why != null) return Result.Fail(why);
            int moveNode = spot.NodeSlot;
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (!InBuildCircle(c.Pos)) return Result.Fail(FarWhy(c.Pos));
            // Rules 92: onto a ramp it pays the slope extra, off one it gets it back, so what taking it down gives back is what was paid. A pile
            // short of the extra refuses it, not_enough_<item>, as a placing does; before the slope item's level, slope_needs_<item>_<level>.
            World.Buildings.TryResolve(c.Id, out int fromSlot);
            int moveKind = World.Buildings.items[fromSlot].Kind;
            var fromPos = World.Buildings.items[fromSlot].Pos;
            var pay = World.SlopeExtra(moveKind, c.Pos, rot);
            var back = World.SlopeExtra(moveKind, fromPos, World.Buildings.items[fromSlot].Rotation);
            bool onSlope = !pay.IsFree;
            if (onSlope && back.IsFree)
            {
                if (SlopeWhy(moveKind, c.Pos, rot) is string needs) return new Result(false, needs) { OnSlope = true };
                if (World.MissingReason(pay) is string lack) return new Result(false, lack) { Missing = World.MissingOf(pay), Pays = PaysFor(pay), OnSlope = true };
            }
            // FTT-288: over belts it takes their place as a new one does (World.CheckSpot, World.TakeSpot): the tiles under it come back to the
            // pile, a junction on a belt tile stands in that tile's place, turned to fit it.
            string? warning = spot.NotTaken >= 0 ? "belt_item_not_taken_" + Content.Tables.Items[spot.NotTaken] : null;
            if (spot.OnBelt && !Content.Tables.Buildings[moveKind].Overflow) rot = spot.MergeRotation;
            if (!apply) return new Result(true, null, BeltsBack(moveKind, c.Pos, rot, spot.Replaced)) { Pays = onSlope && back.IsFree ? PaysFor(pay) : null, OnSlope = onSlope, Replaced = spot.Replaced, Warning = warning };
            if (onSlope && back.IsFree) World.Pay(pay, 1f, c.Id, c.Pos);
            else if (!onSlope && !back.IsFree) World.Refund(back, 1f, c.Id, fromPos);
            var before = World.Pile.ToArray();
            int ways = World.TakeSpot(moveKind, c.Pos, rot, spot, events);
            World.MoveBuilding(c.Id, c.Pos, rot, moveNode);
            if (spot.OnBelt) World.KeepWays(c.Id, ways);
            World.Buildings.TryResolve(c.Id, out int mvs);
            events.Add((int)EventType.BuildingMoved, c.Id, World.Buildings.items[mvs].Kind, rot, 0, c.Pos);
            UpdateSight();
            return new Result(true, null, spot.Replaced > 0 || spot.OnBelt ? PileChange(before) : null, c.Id) { OnSlope = onSlope, Replaced = spot.Replaced, Warning = warning };
        }

        /// <summary>FTT-288: what the belt pieces a building would stand on give back, by item name (the ghost's "M wood back"), or null for none.</summary>
        Dictionary<string, int>? BeltsBack(int kind, Vec2 pos, int rotation, int replaced)
        {
            if (replaced == 0) return null;
            var back = new int[Content.Tables.Items.Count];
            World.BeltsUnderRefund(kind, pos, back, rotation);
            var preview = new Dictionary<string, int>();
            for (int i = 0; i < back.Length; i++) if (back[i] > 0) preview[Content.Tables.Items[i]] = back[i];
            return preview;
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
            // Rules 92: each building pays or gets back its slope extra, as a single move does; the check adds up what is paid.
            var pays = new Cost[groupBuildings.Count];
            var backs = new Cost[groupBuildings.Count];
            var owed = new int[Content.Tables.Items.Count];
            for (int i = 0; i < groupBuildings.Count; i++)
            {
                ref readonly var b = ref World.Buildings.items[groupBuildings[i].Slot];
                pays[i] = World.SlopeExtra(b.Kind, groupBuildings[i].Pos, groupBuildings[i].Rotation);
                backs[i] = World.SlopeExtra(b.Kind, b.Pos, b.Rotation);
                if (!pays[i].IsFree && !backs[i].IsFree) { pays[i] = backs[i] = Cost.Free; continue; }   // from one ramp to another: nothing changes hands
                if (pays[i].IsFree) continue;
                if (SlopeWhy(b.Kind, groupBuildings[i].Pos, groupBuildings[i].Rotation) is string needs) return Result.Fail(needs);
                if (World.MissingReasonAfter(pays[i], 1f, owed) is string lack) return Result.Fail(lack);
            }
            if (!apply) return Result.Success;
            for (int i = 0; i < groupBuildings.Count; i++)
            {
                ref readonly var b = ref World.Buildings.items[groupBuildings[i].Slot];
                if (!pays[i].IsFree) World.Pay(pays[i], 1f, b.Id, groupBuildings[i].Pos);
                else if (!backs[i].IsFree) World.Refund(backs[i], 1f, b.Id, b.Pos);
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

        Result DoRebuild(Rebuild c, bool apply)
        {
            if (World.BeltRuinOf(c.Id) is int g && g >= 0) return DoRebuildBelt(c.Id, g, apply);
            string why = World.CheckRebuild(c.Id);
            if (why != null) return Result.Fail(why);
            World.Buildings.TryResolve(c.Id, out int rs);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (Content.Tables.Buildings[World.Buildings.items[rs].Kind].Retired && World.Rules >= World.RulesOneWood) return Result.Fail(Reasons.UnknownKind); // 15 Nov: a sawmill ruin is only taken down
            // Rebuilding a ruin on the spot costs half the building's price (rounded up); rules 92: over a ramp, half its price with the slope
            // extra, and not before the slope item's level. Every answer from here carries the price, too_far included.
            int kind = World.Buildings.items[rs].Kind;
            var at = World.Buildings.items[rs].Pos;
            int turn = World.Buildings.items[rs].Rotation;
            var cost = World.PriceAt(kind, at, turn);
            bool slope = !World.SlopeExtra(kind, at, turn).IsFree;
            var price = PriceOf(cost, 0.5f);
            if (!InBuildCircle(at)) return new Result(false, FarWhy(at)) { Cost = price, Pays = PaysFor(cost, 0.5f), OnSlope = slope };
            if (SlopeWhy(kind, at, turn) is string needs) return new Result(false, needs) { Cost = price, OnSlope = true };
            why = World.MissingReason(cost, 0.5f);
            if (why != null) return new Result(false, why) { Cost = price, Missing = World.MissingOf(cost, 0.5f), OnSlope = slope };
            if (!apply) return new Result(true, null) { Cost = price, Pays = PaysFor(cost, 0.5f), OnSlope = slope };
            World.Pay(cost, 0.5f, c.Id, at);
            World.Rebuild(c.Id);
            World.RebuildRising(c.Id, events);   // rules 101: at night it rises slowly
            events.Add((int)EventType.BuildingPlaced, c.Id, kind, 1, 0, at);
            var rebuilt = Result.Made(c.Id);
            rebuilt.OnSlope = slope;
            return rebuilt;
        }

        /// <summary>
        /// 26 Nov, rules 142 (FTT-304): a belt tile's or splitter's ruin (World.BeltRuins.cs) is rebuilt by the building ruins' rule: where it lies,
        /// for half what it was worth (its steps counted), refused under_attack, too_far, not_enough_*, or blocked (its tile taken); at night it rises
        /// slowly. Paid like belt tiles, so a quarter wood a tile adds up exactly. RuinRestored: Id the new piece, Other the ruin's id.
        /// </summary>
        Result DoRebuildBelt(int id, int g, bool apply)
        {
            string? why = World.CheckBeltRuin(g);
            if (why != null) return Result.Fail(why);
            var r = World.BeltGaps[g];
            var worth = World.BeltRuinWorth(r);
            var price = PriceOf(worth, 0.5f);
            if (!InBuildCircle(r.Pos)) return new Result(false, FarWhy(r.Pos)) { Cost = price, Pays = PaysFor(worth, 0.5f) };
            why = World.MissingForTiles(0.5f, 0, worth);
            if (why != null) return new Result(false, why) { Cost = price, Missing = World.MissingOf(worth, 0.5f) };
            if (!apply) return new Result(true, null) { Cost = price, Pays = PaysFor(worth, 0.5f) };
            World.PayTiles(0.5f, id, r.Pos, worth);
            int made = World.RestoreBeltRuin(g);
            World.RebuildRising(made, events);   // rules 101: at night it rises slowly
            events.Add(CoreEvents.RuinRestored, made, r.Splitter ? 1 : 0, id, 0, r.Pos);
            return Result.Made(made);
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
                        int bg = World.BeltRuinOf(id);
                        World.Buildings.TryResolve(id, out int rs);
                        why = World.MissingReasonAfter(bg >= 0 ? World.BeltRuinWorth(World.BeltGaps[bg]) : World.PriceAt(World.Buildings.items[rs].Kind, World.Buildings.items[rs].Pos), 0.5f, owed);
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
