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

        static bool WalksToBuild(Command c) => c is PlaceBuilding || c is PlaceWall || c is RepairWall;

        static bool Far(string reason) => reason == Reasons.TooFar || reason == Reasons.TooFarAtNight || reason == Reasons.TooFarInWinter;

        /// <summary>Where the hero must come within range of for this order: the building's spot, the wall line's middle, the wall piece's middle.</summary>
        Vec2 BuildSpot(Command c)
        {
            switch (c)
            {
                case PlaceBuilding pb: return pb.Pos;
                case PlaceWall pw: return (pw.From + pw.To) * 0.5f;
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
            ignoreBuildRange = true;
            Result inRange;
            try { inRange = RunCommand(command, false); }
            finally { ignoreBuildRange = false; }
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
            if (walkingToBuild && (c is HeroMove || c is HeroGather || c is HeroLoad || c is HeroUnload || c is HeroSteer || c is RecallHero)) walkingToBuild = false;
        }

        /// <summary>Each tick: every waiting order now in range is done (or dropped, said why, when it no longer can be); the walk goes on to the next.</summary>
        void BuildQueueStep()
        {
            if (buildQueue == null || buildQueue.Count == 0) return;
            bool did = false;
            for (int i = 0; i < buildQueue.Count; i++)
            {
                var c = Parse(buildQueue[i]);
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
