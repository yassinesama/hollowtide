using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Taking a thing off the map, wrecking it, rebuilding a ruin, and destroying it.
    public sealed partial class World
    {
        // ----- removing -----

        /// <summary>
        /// Takes a thing off the map. When refund is true (the player dismantles it), the full cost and anything inside go back to the pile.
        /// Returns null on success or the reason.
        /// </summary>
        public string Remove(int id, bool refund, EventBuffer events)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding:
                    {
                        if (!Buildings.TryResolve(id, out int s)) return "no_target";
                        ref Building b = ref Buildings.items[s];
                        if (b.Protected) return "not_removable";
                        if (refund)
                        {
                            // An intact building gives everything back; clearing a ruin gives back half its cost (rounded up). Rules 92: with
                            // its slope extra where it stands over a ramp, what it was paid (PriceAt). Rules 94 (his pick, refund-upgrades):
                            // and every step of its ladder it took (Worth), at the same share.
                            Refund(Rules >= RulesRefundWorth ? Worth(b) : PriceAt(b.Kind, b.Pos), b.Wrecked ? 0.5f : 1f, b.Id, b.Pos);
                            EmptyStore(ref b, keep: true); for (int i = 0; i < b.Stock.Length; i++) AddToPile(i, b.Stock[i] + b.Out[i], b.Id, b.Pos); RefundLaneTwo(b);   // rules 148: lane two's too; rules 123: a store's own stock stays in the pile, at the goal
                        }
                        if (b.Wrecked) wrecks.Remove(b.Id);
                        DestroyBuilding(s, events, false);
                        return null;
                    }
                case Ids.KindBelt:
                    {
                        if (!BeltPieces.TryResolve(id, out int s)) return "no_target";
                        var mid = BeltPieces.items[s].Pos;
                        if (refund)
                        {
                            if (RefundElevator(s, id, mid)) { } else if (BeltPieces.items[s].Bridge) Refund(Tables.Belt.BridgeCost, 1f, id, mid);
                            else if (BeltPieces.items[s].Water) Refund(Tables.Belt.WaterCost, 1f, id, mid);
                            else { RefundTiles(1, id, mid); RefundBeltSteps(s, id, mid); }   // rules 131: its steps too
                        }
                        FreeBeltTile(s, refund, id, mid);
                        return null;
                    }
                case Ids.KindSplitter:
                    {
                        if (!Splitters.TryResolve(id, out int s)) return "no_target";
                        if (refund)
                        {
                            Refund(Tables.Belt.SplitterCost, 1f, id, Splitters.items[s].Pos);
                            for (int i = 0; i < Splitters.items[s].CrossCount; i++) AddToPile(Splitters.items[s].Crossing[i].Item, 1, id, Splitters.items[s].Pos);
                        }
                        FreeForkTile(s);
                        return null;
                    }
                case Ids.KindWall:
                    {
                        if (!Walls.TryResolve(id, out int s)) return "no_target";
                        ref Wall w = ref Walls.items[s];
                        if (refund)
                        {
                            var c = WallCost(w.Kind, w.From, w.To, out float scale);
                            Refund(c, scale, id, (w.From + w.To) * 0.5f);
                        }
                        Walls.slots.Free(s);
                        StructureChanged();
                        return null;
                    }
                case Ids.KindTrap: return RemoveTrap(id, refund, events);
                default:
                    return "not_removable";
            }
        }

        /// <summary>Enemies destroyed it: it stays as a ruin on the spot (same id, kind, place, rotation) with nothing inside.</summary>
        void WreckBuilding(int slot, EventBuffer events)
        {
            ref Building b = ref Buildings.items[slot];
            int burnt = b.BurnLeft > 0 ? 1 : 0;
            b.Wrecked = true;
            b.Rising = false;
            b.Hp = 0;
            EmptyStore(ref b, keep: false); Array.Clear(b.Stock, 0, b.Stock.Length);   // rules 123: a store's own stock is lost with it
            Array.Clear(b.Shots, 0, b.Shots.Length);
            Array.Clear(b.Out, 0, b.Out.Length);
            b.StockTotal = 0; b.OutTotal = 0; b.Ammo = -1; b.Recipe = -1; b.Progress = 0; b.Cooldown = 0; b.FrozenLeft = 0; b.BurnLeft = 0; b.BurnDps = 0; b.TargetId = 0; b.HoldFire = HoldFire.None;
            b.PendingDamage = 0; b.ExtractCarry = 0; b.FedPercent = 0;
            Stats.BuildingsLost++;
            if (Tables.Buildings[b.Kind].Role == BuildingRole.Tower) Stats.TowersLost++;
            wrecks.Add(b.Id);
            events.Add(CoreEvents.BuildingDestroyed, b.Id, b.Kind, burnt, 0, b.Pos);
            StructureChanged(fell: true);
        }

        /// <summary>Null when the ruin can be rebuilt (the caller pays the normal cost), otherwise the reason.</summary>
        public string CheckRebuild(int id)
        {
            if (!Buildings.TryResolve(id, out int s)) return "no_target";
            ref readonly Building b = ref Buildings.items[s];
            if (!b.Wrecked) return "not_a_ruin";
            // Rubble can be walked on: nothing goes up on top of an enemy standing there.
            for (int e = 0; e < Enemies.High; e++)
                if (Enemies.IsAlive(e) && InFoot(b, new Vec2(Enemies.x[e], Enemies.y[e]))) return "under_attack";
            return null;
        }

        /// <summary>Puts a ruin back up at full hit points, empty, with its old settings.</summary>
        public void Rebuild(int id)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            if (!b.Wrecked) return;
            b.Wrecked = false;
            b.Hp = b.MaxHp;
            StartLight(ref b, Tick);
            Array.Clear(b.FedDelivered, 0, b.FedDelivered.Length);
            Array.Clear(b.FedPossible, 0, b.FedPossible.Length);
            wrecks.Remove(id);
            Stats.WrecksRebuilt++;
            StructureChanged();
        }

        void DestroyBuilding(int slot, EventBuffer events, bool byDamage)
        {
            ref Building b = ref Buildings.items[slot];
            if (b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot)) Nodes.items[b.NodeSlot].OccupiedBy = 0; EmptyStore(ref b, keep: false);   // rules 123: what a store still holds goes with it
            if (byDamage)
            {
                Stats.BuildingsLost++;
                events.Add(CoreEvents.BuildingDestroyed, b.Id, b.Kind, b.BurnLeft > 0 ? 1 : 0, 0, b.Pos);
            }
            Buildings.slots.Free(slot);
            StructureChanged();
        }
    }
}
