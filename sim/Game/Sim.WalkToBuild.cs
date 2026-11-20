#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 17 Nov, rules 25 (Yassine: "I thought the hero would run to get closer and build things"): a building, a wall line or a repair ordered
    // outside the hero's build range is taken as an order. The hero walks until it is in range, then it is done. Several wait in order; a move
    // of his own stops the walk and leaves them waiting as ghosts, done whenever he comes within range. The orders are kept in the sim, so a
    // replay holds them.
    public sealed partial class Sim
    {
        /// <summary>The orders waiting for the hero to come within range, as command log lines, oldest first.</summary>
        [SaveAdded(9)] List<string> buildQueue;
        /// <summary>He walks to the first of them (false: they wait as ghosts).</summary>
        [SaveAdded(9)] bool walkingToBuild;
        /// <summary>A check run with the build range ignored: would it go if he stood in range?</summary>
        [NotSaved] bool ignoreBuildRange;

        /// <summary>One order waiting: what it is and where (for the ghost and the walk).</summary>
        public readonly struct QueuedBuild
        {
            public readonly Command Command;
            public readonly Vec2 Pos;
            public QueuedBuild(Command c, Vec2 p) { Command = c; Pos = p; }
        }

        static bool WalksToBuild(Command c) => c is PlaceBuilding || c is PlaceWall || c is RepairWall || c is PlaceTrap;

        static bool Far(string reason) => reason == Reasons.TooFar || reason == Reasons.TooFarAtNight || reason == Reasons.TooFarInWinter;

        /// <summary>Where the hero must come within range of for this order: the building's spot, the wall line's middle, the wall piece's middle.</summary>
        Vec2 BuildSpot(Command c)
        {
            switch (c)
            {
                case PlaceBuilding pb: return pb.Pos;
                case PlaceWall pw: return (pw.From + pw.To) * 0.5f;
                case PlaceTrap pt: return (pt.From + pt.To) * 0.5f;
                case PlaceBelt pl:   // the first tile still out of range: he walks along the line
                    foreach (var p in pl.Points) if (!InBuildCircle(p)) return p;
                    return pl.Points.Count > 0 ? pl.Points[pl.Points.Count - 1] : BuildCentre;
                case RepairWall rw: return World.Walls.TryResolve(rw.Id, out int ws) ? (World.Walls.items[ws].From + World.Walls.items[ws].To) * 0.5f : BuildCentre;
                default: return BuildCentre;
            }
        }

        /// <summary>
        /// Run's answer for an order refused only for the range: ok with "walk_to_build" when it would go with him in range (and, applied, it
        /// is queued and he sets off). Anything else: the answer as it was.
        /// </summary>
        Result WalkInstead(Command command, bool apply, Result r)
        {
            if (r.Ok || !Far(r.Reason) || World.Rules < World.RulesWalkToBuild || !WalksToBuild(command) || !HeroAlive) return r;
            var inRange = CheckAsIfInRange(command);
            if (!inRange.Ok) return r;
            if (apply)
            {
                (buildQueue = buildQueue ?? new List<string>()).Add(CommandLog.Line(TickCount, command));
                walkingToBuild = true;
                WalkToFirst();
                events.Add((int)EventType.BuildQueued, 0, buildQueue.Count, 0, 0, BuildSpot(command));
            }
            return new Result(true, Reasons.WalkToBuild) { Cost = inRange.Cost };
        }

        /// <summary>The order checked (not applied) as if the hero stood in range: what it would answer there. Walk to build asks it; tests too.</summary>
        internal Result CheckAsIfInRange(Command command)
        {
            ignoreBuildRange = true;
            try { return RunCommand(command, false); }
            finally { ignoreBuildRange = false; }
        }

        void WalkToFirst()
        {
            if (!walkingToBuild || buildQueue == null || buildQueue.Count == 0 || !HeroAlive) return;
            var spot = BuildSpot(Parse(buildQueue[0]));
            task = HeroTask.Move;
            taskPos = World.ClosestReachable(heroPos, spot);
            Order(taskPos);
        }

        static Command Parse(string line) => CommandLog.Read(new[] { line }).Commands[0].cmd;

        /// <summary>A command of his own that moves the hero ends the walk; the orders stay, as ghosts.</summary>
        void StopWalkToBuild(Command c)
        {
            if (pullLever != 0 && (c is HeroMove || c is HeroGather || c is HeroLoad || c is HeroUnload || c is HeroSteer || c is RecallHero)) { pullLever = 0; pullLeft = 0; }   // 17 Nov: his own move ends the walk to the lever
            if (walkingToBuild && (c is HeroMove || c is HeroGather || c is HeroLoad || c is HeroUnload || c is HeroSteer || c is RecallHero)) walkingToBuild = false;
        }

        /// <summary>
        /// 17 Nov, rules 27 (design: belts are what he draws most, never cut silently): a belt line not all in range is queued whole, its points
        /// as every tile's centre; the walk lays it as it comes in range (BeltStep). Null: not such a belt, Run goes on as before.
        /// </summary>
        Result? BeltWalkInstead(Command command, bool apply)
        {
            if (!(command is PlaceBelt pb) || World.Rules < World.RulesBeltWalk || buildRadius <= 0 || !HeroAlive || ignoreBuildRange) return null;
            var cells = new List<int>();
            if (!World.BeltCells(pb.Points, cells) || cells.Count == 0) return null;
            bool all = true;
            foreach (int c in cells) if (!InBuildCircle(World.Grid.CellCentre(c))) { all = false; break; }
            if (all) return null;
            ignoreBuildRange = true;
            Result inRange;
            try { inRange = RunCommand(command, false); }
            finally { ignoreBuildRange = false; }
            if (!inRange.Ok) return inRange;
            if (apply)
            {
                var tiles = new List<Vec2>(cells.Count);
                foreach (int c in cells) tiles.Add(World.Grid.CellCentre(c));
                var queued = pb with { Points = tiles };
                (buildQueue = buildQueue ?? new List<string>()).Add(CommandLog.Line(TickCount, queued));
                walkingToBuild = true;
                WalkToFirst();
                events.Add((int)EventType.BuildQueued, 0, buildQueue.Count, 0, 0, tiles[0]);
            }
            return new Result(true, Reasons.WalkToBuild) { Cost = inRange.Cost };
        }

        /// <summary>
        /// A queued belt: the stretch from its first tile still to lay to the last one in range now is laid as a line (from the second stretch
        /// on, starting on the last tile laid, so the line runs on as one); the rest waits. True: all of it is down.
        /// </summary>
        bool BeltStep(int i, PlaceBelt pb, out bool laid)
        {
            laid = false;
            var pts = pb.Points;
            int k = 0;
            while (k < pts.Count && InBuildCircle(pts[k])) k++;
            bool resumed = pb.PressedOn == -1;                                                  // a later stretch: its first tile is down already
            if (k < pts.Count && k < 2) return false;                                           // not two tiles in range yet: walk on
            bool last = k == pts.Count;
            var chunk = pb with { Points = Corners(pts, 0, k), PressedOn = resumed ? 0 : pb.PressedOn, ReleasedOn = last ? pb.ReleasedOn : 0 };
            var r = Run(chunk, true);
            laid = r.Ok;
            if (!r.Ok) { buildQueue.RemoveAt(i); events.Add((int)EventType.BuildQueueDropped, 0, 0, 0, 0, pts[0]); lastQueueDropReason = r.Reason; return true; }
            events.Add((int)EventType.BuildQueueDone, r.Id, 1, 0, 0, pts[0]);
            if (last) { buildQueue.RemoveAt(i); return true; }
            var rest = pts.GetRange(k - 1, pts.Count - (k - 1));
            buildQueue[i] = CommandLog.Line(TickCount, pb with { Points = rest, PressedOn = -1 });
            return false;
        }

        /// <summary>The points from..to (exclusive) as a line: the ends and the turns only.</summary>
        static List<Vec2> Corners(List<Vec2> p, int from, int to)
        {
            var c = new List<Vec2> { p[from] };
            for (int i = from + 1; i < to - 1; i++)
            {
                var a = p[i] - p[i - 1]; var b = p[i + 1] - p[i];
                if (System.Math.Abs(a.x - b.x) > 1e-3f || System.Math.Abs(a.y - b.y) > 1e-3f) c.Add(p[i]);
            }
            if (to - 1 > from) c.Add(p[to - 1]);
            return c;
        }

        /// <summary>Each tick: every waiting order now in range is done (or dropped, said why, when it no longer can be); the walk goes on to the next.</summary>
        void BuildQueueStep()
        {
            if (buildQueue == null || buildQueue.Count == 0) return;
            bool did = false;
            for (int i = 0; i < buildQueue.Count; i++)
            {
                var c = Parse(buildQueue[i]);
                if (c is PlaceBelt qb)
                {
                    int before = buildQueue.Count;
                    bool gone = BeltStep(i, qb, out bool laid);
                    if (laid || buildQueue.Count != before) did = true;
                    if (gone) i--;
                    continue;
                }
                var check = RunCommand(c, false);
                bool whole = !(c is PlaceWall) || check.Plan == null || !AnyFar(check.Plan);
                if (check.Ok && whole)
                {
                    var r = Run(c, true);
                    buildQueue.RemoveAt(i--);
                    did = true;
                    events.Add((int)EventType.BuildQueueDone, r.Id, r.Ok ? 1 : 0, 0, 0, BuildSpot(c));
                    continue;
                }
                if (check.Ok || Far(check.Reason)) continue;                                   // still out of range: it waits
                buildQueue.RemoveAt(i--);                                                      // it can no longer go (paid away, the spot taken)
                did = true;
                events.Add((int)EventType.BuildQueueDropped, 0, 0, 0, 0, BuildSpot(c));
                lastQueueDropReason = check.Reason;
            }
            if (buildQueue.Count == 0) { walkingToBuild = false; if (did && task == HeroTask.Move) { task = HeroTask.None; Order(heroPos); } }
            else if (did) WalkToFirst();
        }

        static bool AnyFar(IReadOnlyList<WallPiece> plan)
        {
            for (int i = 0; i < plan.Count; i++) if (Far(plan[i].Reason)) return true;
            return false;
        }

        [NotSaved] string lastQueueDropReason;

        /// <summary>The orders waiting, oldest first, for the ghosts (State.BuildQueue).</summary>
        internal List<QueuedBuild> QueuedBuilds()
        {
            var list = new List<QueuedBuild>();
            if (buildQueue == null) return list;
            foreach (var line in buildQueue) { var c = Parse(line); list.Add(new QueuedBuild(c, BuildSpot(c))); }
            return list;
        }

        internal bool WalkingToBuild => walkingToBuild;
        internal string LastQueueDropReason => lastQueueDropReason;
    }
}
