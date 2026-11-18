using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 17 Nov (Yassine: "The hero should come and click the lever yes"): a click on a lever sends the hero to it; beside it he pulls for the kind's
    // PullSeconds and the lever swings; every switch tied to it by a rope sends its items the other way (World.OpenWay for the switch).
    public sealed partial class Sim
    {
        /// <summary>The lever he is sent to pull (0 none) and the seconds of the pull left once he is beside it (0: not begun).</summary>
        [SaveAdded(11)] int pullLever;
        [SaveAdded(11)] float pullLeft;

        const float LeverReach = 1.5f;   // metres from the lever's edge he pulls from

        bool IsLever(int id, out int slot) => World.Buildings.TryResolve(id, out slot) && !World.Buildings.items[slot].Wrecked && !World.Buildings.items[slot].Rising && Content.Tables.Buildings[World.Buildings.items[slot].Kind].Lever;

        bool IsSwitch(int id, out int slot) => World.Buildings.TryResolve(id, out slot) && Content.Tables.Buildings[World.Buildings.items[slot].Kind].Switch;

        Result DoFlipGate(FlipGate c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.Id, out int s) || !Content.Tables.Buildings[World.Buildings.items[s].Kind].BeltGate) return Result.Fail(Reasons.NotAGate);
            if (!apply) return Result.Success;
            bool open = !World.GateOpen(c.Id);
            World.SetGate(c.Id, open);
            events.Add((int)EventType.GateFlipped, c.Id, open ? 1 : 0, 0, 0, World.Buildings.items[s].Pos);
            return Result.Success;
        }

        Result DoSetFilter(SetFilter c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.Id, out int s) || !Content.Tables.Buildings[World.Buildings.items[s].Kind].BeltFilter) return Result.Fail(Reasons.NotAFilter);
            int item = string.IsNullOrEmpty(c.Item) ? -1 : Content.Tables.Items.Find(c.Item);
            if (!string.IsNullOrEmpty(c.Item) && item < 0) return Result.Fail(Reasons.UnknownKind);
            if (!apply) return Result.Success;
            World.SetFilter(c.Id, item);
            events.Add((int)EventType.FilterSet, c.Id, item, 0, 0, World.Buildings.items[s].Pos);
            return Result.Success;
        }

        Result DoPullLever(PullLever c, bool apply)
        {
            if (!IsLever(c.LeverId, out int ls)) return Result.Fail(Reasons.NotALever);
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!apply) return Result.Success;
            pullLever = c.LeverId;
            pullLeft = 0;
            walkingToBuild = false;
            if (!Beside(ls)) { task = HeroTask.Move; taskPos = World.ClosestReachable(heroPos, World.Buildings.items[ls].Pos); Order(taskPos); }
            return Result.Success;
        }

        bool Beside(int slot)
        {
            ref readonly Building b = ref World.Buildings.items[slot];
            float half = Content.Tables.Buildings[b.Kind].Size * 0.5f + LeverReach;
            return System.Math.Abs(heroPos.x - b.Pos.x) <= half && System.Math.Abs(heroPos.y - b.Pos.y) <= half;
        }

        void LeverStep()
        {
            if (pullLever == 0) return;
            if (!HeroAlive || !IsLever(pullLever, out int ls)) { pullLever = 0; pullLeft = 0; return; }
            if (!Beside(ls)) return;   // still on his way
            ref Building lever = ref World.Buildings.items[ls];
            var k = Content.Tables.Buildings[lever.Kind];
            if (pullLeft <= 0)
            {
                pullLeft = System.Math.Max(SimTime.Dt, k.PullSeconds);
                if (task == HeroTask.Move) { task = HeroTask.None; Order(heroPos); }
                events.Add((int)EventType.LeverPullStarted, lever.Id, 0, 0, pullLeft, lever.Pos);
            }
            pullLeft -= SimTime.Dt;
            if (pullLeft > 1e-4f) return;
            bool down = World.FlipLever(lever.Id);
            events.Add((int)EventType.LeverPulled, lever.Id, down ? 1 : 0, 0, 0, lever.Pos);
            var b = World.Buildings;
            for (int s = 0; s < b.High; s++)
                if (b.IsAlive(s) && World.LeverOf(b.items[s].Id) == lever.Id && Content.Tables.Buildings[b.items[s].Kind].Switch)
                    events.Add((int)EventType.SwitchFlipped, b.items[s].Id, World.SwitchLiveSide(b.items[s]), lever.Id, 0, b.items[s].Pos);
            pullLever = 0; pullLeft = 0;
        }

        Result DoLinkLever(LinkLever c, bool apply)
        {
            if (!IsLever(c.LeverId, out _)) return Result.Fail(Reasons.NotALever);
            if (!IsSwitch(c.SwitchId, out int ss)) return Result.Fail(Reasons.NotASwitch);
            if (!apply) return Result.Success;
            World.SetLever(c.SwitchId, c.LeverId);
            events.Add((int)EventType.LeverLinked, c.LeverId, 0, c.SwitchId, 0, World.Buildings.items[ss].Pos);
            events.Add((int)EventType.SwitchFlipped, c.SwitchId, World.SwitchLiveSide(World.Buildings.items[ss]), c.LeverId, 0, World.Buildings.items[ss].Pos);
            return Result.Success;
        }

        Result DoUnlinkLever(UnlinkLever c, bool apply)
        {
            if (!IsSwitch(c.SwitchId, out int ss)) return Result.Fail(Reasons.NotASwitch);
            if (!apply) return Result.Success;
            World.SetLever(c.SwitchId, 0);
            events.Add((int)EventType.LeverLinked, 0, 0, c.SwitchId, 0, World.Buildings.items[ss].Pos);
            events.Add((int)EventType.SwitchFlipped, c.SwitchId, World.SwitchLiveSide(World.Buildings.items[ss]), 0, 0, World.Buildings.items[ss].Pos);
            return Result.Success;
        }

        /// <summary>The lever he is on his way to or pulling (0 none), for the screen.</summary>
        internal int PullingLever => pullLever;
    }
}
