#nullable enable

namespace Hollowtide.Core
{
    // 28 Nov, rules 154, FTT-423 (the bots on the abbey test map: a forge with one entry, ore and coal on one belt through a junction; the ore
    // store filled, the belt before it filled with ore, the coal could never reach the entry, and the forge waited for coal forever while both
    // mines stood full). The lead's rule of 28 Nov: a refiner never blocks its entry belt. A thing it cannot take now (its store for that thing
    // is full, or it uses no such thing) rides through the building and leaves by its exit like a product, so the other input always arrives.
    // It joins the building's output, waits for the row's hand-over like a made thing, and counts against the output cap, so a blocked exit
    // still backs the belt up. A belt's end at the entry passes things on, and so does a junction (a fork, or a plain belt junction) standing on the entry tile (the guided game
    // puts one there where two lines meet), but only when none of its other ways takes the thing now, so a junction still splits as before.
    // A building giving into it and a carried hand-in are refused as before; gates, filters and switches keep their own way. Lane two of a laned refiner keeps its own rule.
    // 28 Nov evening, rules 157, FTT-486 (his play: a mason full of stone sent stone out of its exit with its blocks). He overruled the
    // pass-through: "It blocks and that's it. We have filters to avoid clogging." From rules 157 nothing rides through a refiner: a thing it
    // cannot take now (its own input while full, or a kind it never takes) stays on the entry belt and the belt waits, as before rules 154.
    // The junction part of 154 (World.NoDeadEnd.cs) and rules 155 stay.
    public sealed partial class World
    {
        public const int RulesRefinerPass = 154, RulesRefinerWaits = 157;

        /// <summary>
        /// From rules 154: the refiner at the end of this belt refused the item; it rides through to its exit when the building has a way out and
        /// room in its output. ItemArrived says so with Other 1 (the picture: it goes straight through). False: the belt waits, as before.
        /// </summary>
        bool PassOn(ref Building b, int item, EventBuffer events, Vec2 from)
        {
            if (!CanPass(b, item, from)) return false;
            var k = Tables.Buildings[b.Kind];
            b.Out[item]++;
            b.OutTotal++;
            if (Rules >= RulesHandover && k.HandoverSeconds > 0f) Hold(b.Id, item, Tick + (int)System.Math.Ceiling(k.HandoverSeconds * SimTime.TicksPerSecond - 1e-4f));
            events.Add(CoreEvents.ItemArrived, b.Id, item, 1, 1, from);
            return true;
        }

        /// <summary>From rules 154: would this refiner let the item ride through from there (a belt tile or a junction at its entry) now.</summary>
        bool CanPass(in Building b, int item, Vec2 from)
        {
            if (Rules < RulesRefinerPass || Rules >= RulesRefinerWaits || b.Wrecked || b.Rising || b.Paused || b.OutWayCount == 0) return false;
            var k = Tables.Buildings[b.Kind];
            if (k.Role != BuildingRole.Refiner || k.Garrison || Hooks.NothingTakes(this, item) || LaneOf(b, Grid.CellOf(from)) != 0) return false;
            return CountedOut(b) < k.OutputCap;
        }

        /// <summary>From rules 154, for a fork none of whose ways takes the item now: its first way into a refiner that lets it ride through, -1 none.</summary>
        int PassWay(ref Splitter sp, int item)
        {
            if (Rules < RulesRefinerPass) return -1;
            for (int i = 0; i < sp.IntoCount; i++)
                if (Buildings.IsAlive(sp.Into[i]) && CanPass(Buildings.items[sp.Into[i]], item, sp.Pos)) return sp.OutCount + i;
            return -1;
        }

        /// <summary>A plain junction: a merge that is not a gate, a filter or a switch (those choose their way by their own rule).</summary>
        bool PlainJunction(in Building m)
        {
            var k = Tables.Buildings[m.Kind];
            return k.Role == BuildingRole.Merge && !k.BeltGate && !k.BeltFilter && !k.Switch;
        }

        /// <summary>From rules 154, for a plain junction none of whose ways takes the item now: its first way into a refiner that lets it ride through, -1 none.</summary>
        int PassWay(ref Building m, int item)
        {
            if (Rules < RulesRefinerPass || !PlainJunction(m)) return -1;
            for (int w = 0; w < m.OutWayCount; w++)
            {
                var way = m.OutWays[w];
                if (way.Kind == OutWayKind.Building && !IntoJunction(way) && Working(way.Slot) && CanPass(Buildings.items[way.Slot], item, m.Pos)) return w;
            }
            return -1;
        }

        /// <summary>From rules 154: a plain junction at giver hands a refiner the item it refused, when none of the junction's own ways takes it now.</summary>
        bool JunctionPass(int into, int item, Vec2 giver, float spacing, EventBuffer events)
        {
            if (Rules < RulesRefinerPass) return false;
            int cell = Grid.CellOf(giver);
            if (cell < 0 || buildingAt[cell] <= 0) return false;
            ref Building m = ref Buildings.items[buildingAt[cell] - 1];
            if (!PlainJunction(m) || OwnOpenWay(ref m, item, spacing, true) >= 0) return false;
            return PassOn(ref Buildings.items[into], item, events, giver);
        }
    }
}
