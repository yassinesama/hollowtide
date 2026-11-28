#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Putting a building down and moving it (checked first, paid first). They run when a command arrives, not every tick.
    public sealed partial class World
    {
        /// <summary>Puts a building on the map without checks or payment (use CheckBuilding and Pay first). Returns its id.</summary>
        public int AddBuilding(int kind, Vec2 pos, int rotation, int nodeSlot)
        {
            if (!Buildings.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many buildings");
            var k = Tables.Buildings[kind];
            int items = Tables.Items.Count;
            Buildings.items[slot] = new Building
            {
                Id = id, Kind = kind, Pos = pos, Rotation = rotation,
                Hp = k.Hp, MaxHp = k.Hp, Half = k.Size * 0.5f,
                Stock = new int[items], Out = new int[items], Shots = new int[items], RecipeStartedAt = new int[k.Recipes?.Length ?? 0],
                Ammo = -1, LastShotItem = -1, Recipe = -1, Rule = TargetRule.ClosestToGoal, Rally = pos,
                RateScale = 1f, OutWays = new OutWay[8], InPieces = new int[4], NodeSlot = nodeSlot, InFrom = new int[4], InForks = new int[4],
                FedDelivered = new float[FedBuckets], FedPossible = new float[FedBuckets],
                Protected = !k.Removable,
                LightReason = LightReason.NotLit, LastOutSide = 255, StoodTick = Tick, ArrivedTick = Tick - LightWindowTicks - 1, WorkBits = new ulong[(LightWindowTicks + 63) / 64],
            };
            Buildings.items[slot].NodeKind = -1;
            Buildings.items[slot].UnloaderItem = -1;
            if (k.Role == BuildingRole.Barracks)
            {
                // Its units gather just outside its front (south at rotation 0), not on its own centre where the building hides them (9 Nov, his
                // 13:27 game: two pyromancers he never saw). A rally set by the player or the map replaces it.
                int front = Sides.FirstSide(Sides.Rotate(Sides.South, rotation));
                var dir = front == 0 ? new Vec2(0, 1) : front == 1 ? new Vec2(1, 0) : front == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
                var spot = pos + dir * (FootHalfTo(kind, rotation, front) + Grid.CellSize * 1.5f);
                if (Grid.InMap(spot) && !Grid.Solid(Grid.CellOf(spot), lakesFrozen)) Buildings.items[slot].Rally = spot;
            }
            if (k.Role == BuildingRole.Merge) Buildings.items[slot].Crossing = NewCrossing();
            if (k.Role == BuildingRole.Extractor && k.WorkRadius > 0 && nodeSlot >= 0 && !OnNodeNow(k))
            {
                // A camp put down in a grove: the trees under it are cleared away; it works the others in its circle.
                int nk = Nodes.items[nodeSlot].Kind;
                Buildings.items[slot].NodeKind = nk;
                var h = FootHalf(kind, rotation);
                if (Blocks(nk))
                    for (int s = 0; s < Nodes.High; s++)
                        if (Nodes.IsAlive(s) && Nodes.items[s].Kind == nk && Math.Abs(Nodes.items[s].Pos.x - pos.x) <= h.x && Math.Abs(Nodes.items[s].Pos.y - pos.y) <= h.y)
                        {
                            clearedNodes.Add((Nodes.items[s].Id, Nodes.items[s].Item, Nodes.items[s].Pos));
                            Nodes.slots.Free(s);
                        }
            }
            else if (nodeSlot >= 0) { Nodes.items[nodeSlot].OccupiedBy = id; if (OnNodeNow(k)) HoldNodeUnder(slot, nodeSlot); }
            StructureChanged(); FillBeltRuinsUnder(Buildings.items[slot]);   // rules 142: it takes the belt ruins' place under it
            TurnOpenEndsInto(slot);
            return id;
        }

        /// <summary>The nodes in reach found by the last CheckBuilding of an extractor working a circle (0 otherwise).</summary>
        public int lastInReach;

        /// <summary>
        /// Moves a building (checked first): new place and rotation, everything inside it kept. Belts that touched its old sockets are
        /// cut there (they become open ends); an extractor leaves its old node for the new one.
        /// </summary>
        public void MoveBuilding(int id, Vec2 pos, int rotation, int nodeSlot)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            if (b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot) && Nodes.items[b.NodeSlot].OccupiedBy == id) Nodes.items[b.NodeSlot].OccupiedBy = 0;
            b.Pos = pos;
            b.Rotation = rotation;
            b.Rally = pos;
            b.NodeSlot = nodeSlot;
            if (nodeSlot >= 0) Nodes.items[nodeSlot].OccupiedBy = id;
            StructureChanged();
            TurnOpenEndsInto(s);
        }
    }
}
