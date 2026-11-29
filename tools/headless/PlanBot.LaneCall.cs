#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// need:damage for a kind whose shots no line of wood brings (design and belts, 24 Nov: the catapult that opens the husks' domes): the coverage says the
    /// kind and how many, bots' StoneSources gives a mine for its stone, belts' PlanTowerLane the places. The mine first, then the lane piece by piece.
    /// </summary>
    public sealed partial class PlanBot
    {
        const string LaneOwner = "need:damage:lane";
        LayoutTry? laneTry; string laneKind = "", laneWhy = ""; int laneGives; long laneAskedAt = -1; int laneAskedKind = -1, laneAskedCount; (StoneSource source, TowerLanePlan plan, int count)? laneAnswer;

        /// <summary>The item a kind shoots that a mine's stone is: its row has it, and no standing line gives the kind anything. -1: not a kind for the lane.</summary>
        int LaneItem(int kind)
        {
            var k = T.Buildings[kind]; int stone = T.Items.Find("stone");
            if (stone < 0 || k.FeedByItem == null || stone >= k.FeedByItem.Length || k.FeedByItem[stone] == null) return -1;
            return LinesOf(sim).Any(l => Usable(l, k) > 0) ? -1 : stone;
        }

        /// <summary>What the pile must keep: all that is not left over (PlanBot.Upgrade.cs).</summary>
        Dictionary<int, int> LaneKeep()
        {
            var tonight = CoverNight(0); var keep = new Dictionary<int, int>();
            for (int i = 0; i < T.Items.Count; i++) { int at = St.ItemIndex(T.Items[i].ToString()); if (at >= 0) keep[i] = Math.Max(0, St.PileByItem[at] - Math.Max(0, LeftOver(i, tonight))); }
            return keep;
        }

        /// <summary>The lane the coverage's answer would lay, asked every 5 s: its mine and its plan, or null with laneWhy. One already begun is kept.</summary>
        (StoneSource source, TowerLanePlan plan, int count)? LaneFor(int kind, int count)
        {
            if (laneAskedAt >= 0 && laneAskedKind == kind && laneAskedCount == count && sim.TickCount - laneAskedAt < 5 * SimTime.TicksPerSecond) return laneAnswer;
            laneAskedAt = sim.TickCount; laneAskedKind = kind; laneAskedCount = count; laneAnswer = null; laneWhy = "";
            int item = LaneItem(kind); if (item < 0) return null;
            var points = Ways().SelectMany(w => w.Hold.Count > 0 ? w.Hold.AsEnumerable().Reverse() : w.Walk.AsEnumerable().Reverse().Take(1)).ToList();
            if (points.Count == 0) { laneWhy = "no place where the monsters are held"; return null; }
            var keep = LaneKeep(); var mid = points[points.Count / 2];
            (StoneSource, TowerLanePlan, int)? best = null;
            foreach (var s in StoneSources(mid, 4))
            {
                // the mine's own price beside the lane's
                var also = keep.ToDictionary(x => x.Key, x => x.Value + (int)Math.Ceiling(s.Price.GetValueOrDefault(x.Key)));
                var plan = PlanTowerLane(kind, count, s.From, s.Along, item, s.Rate, points, SecondsToNight(), also, LaneOwner, s.Touch);
                if (plan.Try == null || plan.Count == 0) { if (laneWhy == "") laneWhy = $"{plan.Why} ({plan.Has:0} of {plan.Needs:0})"; continue; }
                if (best == null || plan.Count > best.Value.Item2.Count) best = (s, plan, plan.Count);
            }
            if (best == null && laneWhy == "") laneWhy = "no mine's stone reaches: " + LastStoneWhy;
            return laneAnswer = best;
        }

        /// <summary>How many more of this kind the lane could place now (0 with the reason in laneWhy): what spots:damage reads for a kind of the lane.</summary>
        int LaneRoom(int kind)
        {
            if (laneTry != null) return 1;
            if (LaneFor(kind, LaneCount(kind)) is var (_, _, n)) return n;
            Blocked("need:damage", $"{Words(T.Buildings[kind].Name)}: {laneWhy}");
            return 0;
        }
        /// <summary>How many of a kind close tonight's (else tomorrow's) gap, at least one.</summary>
        int LaneCount(int kind)
        {
            foreach (var cv in new[] { CoverNight(0, true), CoverNight(1, true) })
                if (WidestGap(cv) is string dk && BestFor(T, cv, dk, new List<int> { kind }) is var (k, n) && k >= 0) return Math.Max(1, n);
            return 1;
        }

        /// <summary>Lays the lane's next piece; true when something was laid.</summary>
        bool LaneNeed(string need, int kind, int count)
        {
            if (laneTry == null)
            {
                if (LaneFor(kind, Math.Max(1, count)) is not var (source, plan, _) || plan.Try == null) { Blocked(need, $"{Words(T.Buildings[kind].Name)}: {laneWhy}"); return false; }
                int mine = Enumerable.Range(0, T.Buildings.Count).First(i => !T.Buildings[i].Retired && T.Buildings[i].Role == BuildingRole.Extractor && GroundGives(sim, T.Buildings[i], LaneItem(kind)) > 0);
                var r = sim.Apply(new PlaceBuilding(T.Buildings[mine].Name, source.Mine, source.Rotation));
                if (!r.Ok) { Blocked(need, $"{Words(T.Buildings[mine].Name)} for the lane: {r.Reason}"); laneAskedAt = -1; return false; }
                string key = need + "#" + extras.Count; extras.Add((key, T.Buildings[mine].Name, source.Mine)); if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                laneTry = plan.Try; laneKind = T.Buildings[kind].Name; Reserve(LaneOwner, laneTry);
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(T.Buildings[mine].Name)} at ({source.Mine.x:0.#},{source.Mine.y:0.#}) for {plan.Count} {Words(laneKind)} ({plan.Gives:0} a minute, they use {plan.TowersUse:0})");
                return true;
            }
            var step = LayNext(laneTry, need, out var why);
            if (step == LayoutStep.Laid) return true;
            if (step == LayoutStep.Waiting) { Blocked(need, $"the {Words(laneKind)} lane waits: {why}"); return false; }
            // done, or the ground changed: the rest is planned again when the gap still asks
            Release(LaneOwner); laneTry = null; laneAskedAt = -1;
            if (step == LayoutStep.Refused) Blocked(need, $"the {Words(laneKind)} lane is planned again: {why}");
            return step == LayoutStep.Done;
        }
    }
}
